using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The Iron Hearse rolling through the desert: the main menu backdrop and, between stops, the hub
/// you walk around in. Holds the scenery, the train (rebuilt from the save whenever it changes),
/// you (the walker = whoever rides out next), the crew, Smokestack Pete at the firebox and the
/// things you can use. Talking to Pete is how you get to the map and stop the train.
///
/// It asks the UI for conversations and panels through events; Main wires those up.
/// </summary>
public partial class TrainWorld : Node3D
{
    public event Action<Dialogue> DialogueRequested;
    /// <summary>Open a train panel: "map", "train" (upgrades) or "crew" (hiring).</summary>
    public event Action<string> PanelRequested;
    public event Action StopRequested;

    /// <summary>True while the UI has something open (dialogue, panel, menu): no walking or using.</summary>
    public Func<bool> Blocked = () => false;

    public HubCamera Camera { get; private set; }
    public HubWalker Walker { get; private set; }
    public Scenery Scenery { get; private set; }
    public TrainInterior.Layout Layout { get; private set; }
    public bool Walking { get; private set; }
    /// <summary>"[E] ..." text for what's in reach, or "".</summary>
    public string Prompt { get; private set; } = "";
    public IReadOnlyList<Interactable> Interactables => _interactables;
    public IReadOnlyList<CrewNpc> Crew => _crew;

    private Node3D _train;
    private readonly List<Interactable> _interactables = new();
    private readonly List<CrewNpc> _crew = new();
    private Interactable _current;
    private CpuParticles3D _smoke;
    private AudioStreamPlayer _rumble;
    private float _t, _steamTimer;
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        _rng.Randomize();
        Scenery = new Scenery { Name = "Scenery" };
        AddChild(Scenery);
        Camera = new HubCamera { Name = "HubCamera", Environment = Scenery.Environment };
        AddChild(Camera);
        Walker = new HubWalker { Name = "Walker" };
        AddChild(Walker);
        Camera.Follow = Walker;

        var loop = Sfx.Loop("wagon_loop");
        if (loop != null)
        {
            _rumble = new AudioStreamPlayer { Stream = loop, Bus = Sfx.BusAmbience, VolumeDb = -16f, PitchScale = 0.62f };
            AddChild(_rumble);
            _rumble.Play();
        }
        Rebuild();
        Walker.Position = Layout.Spawn;
        Walker.Visible = false;
        Camera.ToTitle(true);
        Camera.MakeCurrent();
    }

    // ---------------------------------------------------------------- modes
    /// <summary>Main menu: camera outside, nobody walking.</summary>
    public void ShowTitle(bool instant)
    {
        Walking = false;
        Camera.ToTitle(instant);
        SetPrompt(null);
    }

    /// <summary>Step aboard: the camera swoops into the cutaway view and you can walk.</summary>
    public void Board(bool instant)
    {
        if (!Walking)
        {
            Walker.Position = Layout.Spawn;
            Walker.Velocity = Vector3.Zero;
        }
        Walking = true;
        Walker.Visible = true;
        Camera.ToWalk(instant);
    }

    /// <summary>Full steam ahead for a few seconds (after travelling to another town).</summary>
    public void FullSteam(float seconds = 3.5f)
    {
        Scenery.TargetSpeed = 34f;
        _steamTimer = seconds;
    }

    // ---------------------------------------------------------------- building
    /// <summary>Rebuild the train, crew and stations from the save (after upgrades, hiring, a new rider...).</summary>
    public void Rebuild()
    {
        _train?.QueueFree();
        _interactables.Clear();
        _crew.Clear();
        _current = null;
        _train = new Node3D { Name = "Train" };
        AddChild(_train);
        Layout = TrainInterior.Build(_train);

        Camera.TrainFront = Layout.Front;
        Camera.TrainBack = Layout.Back;
        Camera.DeckY = TrainInterior.Deck;
        Scenery.TrainMid = (Layout.Front + Layout.Back) / 2f;

        if (Walker.Character != Campaign.Rider) Walker.SetCharacter(Campaign.Rider);
        if (Walking && (Walker.Position.X > Layout.Front || Walker.Position.X < Layout.Back)) Walker.Position = Layout.Spawn;

        BuildSmoke();
        PlaceStoker();
        PlaceCrew();
        PlaceStations();
        RefreshCutaway(true);
    }

    private void BuildSmoke()
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Disabled,
        };
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.25f, 0.23f, 0.22f, 0.75f));
        ramp.SetColor(1, new Color(0.6f, 0.55f, 0.5f, 0f));
        _smoke = new CpuParticles3D
        {
            Name = "Smoke",
            Position = Layout.SmokeStack,
            Amount = 90,
            Lifetime = 3.2f,
            Mesh = new SphereMesh { Radius = 0.45f, Height = 0.9f, RadialSegments = 8, Rings = 4, Material = mat },
            Direction = new Vector3(-0.4f, 1f, 0),
            Spread = 12f,
            InitialVelocityMin = 3f,
            InitialVelocityMax = 5f,
            Gravity = new Vector3(-9f, 1.2f, 0), // blown back by the train's speed
            DampingMin = 0.5f,
            DampingMax = 1f,
            ScaleAmountMin = 0.8f,
            ScaleAmountMax = 1.4f,
            ScaleAmountCurve = new Curve { MaxValue = 4f },
            ColorRamp = ramp,
            LocalCoords = false,
        };
        _smoke.ScaleAmountCurve.AddPoint(new Vector2(0, 0.5f));
        _smoke.ScaleAmountCurve.AddPoint(new Vector2(1, 3.2f));
        _train.AddChild(_smoke);
    }

    private void PlaceStoker()
    {
        var s = Layout.Stoker;
        var npc = new CrewNpc { Name = "Stoker", Def = CharacterDef.Stoker, RestYaw = s.Yaw, Watch = Walker, Position = s.Pos };
        _train.AddChild(npc);
        npc.Interact.Prompt = "Talk to Smokestack Pete (map, travel, stop the train)";
        npc.Interact.Use = () => TalkToStoker(npc);
        _interactables.Add(npc.Interact);
    }

    private void PlaceCrew()
    {
        var used = new Dictionary<string, int>();
        foreach (var def in Campaign.OnTrain)
        {
            var spot = TakeSpot(def.HangOut, used) ?? TakeSpot("bunk", used) ?? Layout.Spots.Keys.Select(k => TakeSpot(k, used)).FirstOrDefault(x => x != null);
            if (spot == null) continue; // more crew than places to stand (shouldn't happen)
            var npc = new CrewNpc { Name = "Crew_" + def.Id, Def = def, RestYaw = spot.Yaw, Watch = Walker, Position = spot.Pos };
            _train.AddChild(npc);
            npc.Interact.Use = () => TalkTo(npc);
            _crew.Add(npc);
            _interactables.Add(npc.Interact);
        }
    }

    private TrainInterior.Spot TakeSpot(string car, Dictionary<string, int> used)
    {
        if (car == null || !Layout.Spots.TryGetValue(car, out var list)) return null;
        used.TryGetValue(car, out int n);
        if (n >= list.Count) return null;
        used[car] = n + 1;
        return list[n];
    }

    private void Station(string key, string prompt, Action use, float reach = 1.9f)
    {
        if (!Layout.Stations.TryGetValue(key, out var pos)) return;
        var it = new Interactable { Name = "Station_" + key, Key = key, Prompt = prompt, Use = use, Reach = reach, Position = pos };
        _train.AddChild(it);
        _interactables.Add(it);
    }

    private void PlaceStations()
    {
        Station("gunrack", "Gun rack (choose your starting gun)", UseGunRack);
        Station("wanted", "Help Wanted board (hire crew)", () => PanelRequested?.Invoke("crew"));
        Station("workbench", "Workbench (upgrade the train)", () => PanelRequested?.Invoke("train"));
        Station("coal", "Check the coal", UseCoal);
        Station("logbook", "Read the logbook", UseLogbook);
        Station("armsbench", "Weapons bench", () => Say(new Dialogue("Weapons Bench", "Armory",
            $"Oiled, sighted and sorted. Every gun that leaves this car hits harder: [b]+{8 * Campaign.Car("armory")}% damage[/b] on stops." +
            (Campaign.Car("armory") < TrainCarDef.Armory.MaxLevel ? "\n\nMore racks and powder would help. (Upgrade it at the workbench in the tender.)" : "\n\nIt doesn't get better than this."))));
        Station("medicine", "Medicine cabinet", () => Say(new Dialogue("Medicine Cabinet", "Infirmary",
            $"Bandages, carbolic and a suspicious amount of laudanum. Whoever rides out starts with [b]+{15 * Campaign.Car("infirmary")} max health[/b].")));
        Station("bar", "Belly up to the bar", UseBar);
        Station("piano", "Play the piano", UsePiano);
    }

    // ---------------------------------------------------------------- conversations
    private void Say(Dialogue d) => DialogueRequested?.Invoke(d);

    private string Pick(string[] lines) => lines == null || lines.Length == 0 ? "..." : lines[_rng.RandiRange(0, lines.Length - 1)];

    private void TalkToStoker(CrewNpc pete)
    {
        pete.Model.Talk();
        var town = Campaign.Town;
        var d = new Dialogue(CharacterDef.Stoker.Name, CharacterDef.Stoker.Title,
            $"\"{Pick(CharacterDef.Stoker.Lines).Trim('"')}\"\n\nWe're sitting outside [b]{town.Name}[/b] (danger {town.Danger}). Tender's holding [b]{Campaign.Coal}/{Campaign.CoalCap}[/b] coal.",
            CharacterDef.Stoker);
        d.Option("Let's look at the map.", () => PanelRequested?.Invoke("map"));
        d.Option($"Stop the train. We fight at {town.Name}.", () => ConfirmStop(pete));
        d.Option("How's the engine holding up?", () =>
        {
            int lvl = Campaign.Car("locomotive");
            Say(new Dialogue(CharacterDef.Stoker.Name, CharacterDef.Stoker.Title,
                $"\"Locomotive's at level {lvl}. Every mile costs us [b]x{Campaign.TravelMult:0.00}[/b] coal, with the crew helping.\"\n\n" +
                (lvl < TrainCarDef.Locomotive.MaxLevel ? "\"Get me better pistons from the workbench and she'll sip coal like a lady sips tea.\"" : "\"She's purring. Don't touch nothing.\""),
                CharacterDef.Stoker).Option("Back.", () => TalkToStoker(pete)).Option("Thanks, Pete."));
        });
        d.Option("Never mind.");
        Say(d);
    }

    private void ConfirmStop(CrewNpc pete)
    {
        var town = Campaign.Town;
        var gun = Campaign.StartWeapon;
        var d = new Dialogue(CharacterDef.Stoker.Name, CharacterDef.Stoker.Title,
            $"\"Brakes it is. {town.Name}: danger {town.Danger}, {town.RunMinutes:0} minutes till dawn.\"\n\n" +
            $"Riding out: [b]{Campaign.Rider.Name}[/b] with the [b]{gun.Name}[/b].\nSurvive till dawn to bring the haul back. Die and it's lost.",
            CharacterDef.Stoker);
        d.Option("Hit the brakes. Let's ride.", () => StopRequested?.Invoke());
        d.Option("Not yet.", () => TalkToStoker(pete));
        Say(d);
    }

    private void TalkTo(CrewNpc npc)
    {
        npc.Model.Talk();
        Walker.FaceToward(npc.GlobalPosition);
        var c = npc.Def;
        var d = new Dialogue(c.Name, c.Title, Pick(c.Lines), c);
        d.Option($"You're riding out next stop, {c.Name.Split(' ')[0]}.", () =>
        {
            var err = Campaign.SetRider(c.Id);
            if (err != null) { Say(new Dialogue(c.Name, c.Title, err, c)); return; }
            if (Campaign.StartWeapon.Key != Campaign.Loadout && Campaign.Loadout != "") Campaign.SetLoadout("");
            var old = Walker.Character;
            Rebuild(); // you are now them; the old rider goes back to their spot
            Say(new Dialogue(c.Name, "Riding out next stop",
                $"You take {c.Name}'s place at the door. {old.Name} heads off to the {CarName(old.HangOut)}.\n\n[b]On a stop:[/b] {c.RunText}", c)
                .Option("Let's go."));
        });
        d.Option("What are you good for?", () => Say(new Dialogue(c.Name, c.Title,
            $"{c.Bio}\n\n[b]Riding out:[/b] {c.RunText}\n[b]Staying aboard:[/b] {c.TrainText}", c)
            .Option("Back.", () => TalkTo(npc)).Option("Good to know.")));
        if (c != CharacterDef.Drifter)
            d.Option("Pack your things. You're off the crew.", () => Say(new Dialogue(c.Name, c.Title,
                "\"You sure? Once I step off this train I ain't flagging it down again till you hire me back.\"", c)
                .Option("I'm sure. (dismiss)", () =>
                {
                    var err = Campaign.Dismiss(c.Id);
                    Rebuild();
                    Say(new Dialogue(c.Name, c.Title, err ?? $"{c.Name} jumps off at the next bend. You can hire them again from the Help Wanted board.", c));
                })
                .Option("No, stay.")));
        d.Option("See you around.");
        Say(d);
    }

    private static string CarName(string id) => TrainCarDef.Find(id)?.Name ?? "bunk car";

    private void UseGunRack()
    {
        var rider = Campaign.Rider;
        var current = Campaign.StartWeapon;
        var d = new Dialogue("Gun Rack", "Bunk Car",
            $"What does [b]{rider.Name}[/b] take on the next stop? Currently: [b]{current.Name}[/b].\n" +
            "You pick up more guns on the way as you level up. Signature guns (like Tiny's Gatling) stay with their owner.");
        foreach (var w in Campaign.LoadoutChoices)
        {
            var entry = w;
            string tag = (w.Key == rider.StartWeapon ? "  (their own)" : "") + (w == current ? "  <- loaded" : "");
            d.Option($"{w.Name}{tag}", () =>
            {
                Campaign.SetLoadout(entry.Key);
                Sfx.Ui("revolver_cock");
                UseGunRack();
            });
        }
        d.Option("Done.");
        Say(d);
    }

    private void UseCoal()
    {
        var links = TownDef.Neighbours(Campaign.TownId).Where(n => n.Town != null)
            .Select(n => $"{n.Town.Name}: {Campaign.TravelCost(n.Coal)} coal").ToList();
        Say(new Dialogue("Coal Tender", $"Level {Campaign.Car("tender")}",
            $"[b]{Campaign.Coal} / {Campaign.CoalCap}[/b] coal. Fights pay in coal; travelling eats it.\n\nFrom here: {string.Join(",  ", links)}." +
            (Campaign.Coal >= Campaign.CoalCap ? "\n\nThe tender is full: coal you bring back past this is left behind." : "")));
    }

    private void UseLogbook()
    {
        var cleared = Campaign.Cleared.Count == 0 ? "none yet" : string.Join(", ", Campaign.Cleared.Keys.Select(id => TownDef.Find(id)?.Name ?? id));
        Say(new Dialogue("The Logbook", $"Day {Campaign.Day}",
            $"Stops made: {Campaign.Stops}  ({Campaign.Wins} survived, {Campaign.Losses} dragged back)\nTowns cleared: {cleared}\n" +
            $"Crew: {Campaign.Hired.Count}/{Campaign.CrewCap}.  Silver ${Campaign.Silver}, salvage {Campaign.Salvage}.\n\n" +
            "On the last page someone has drawn a zombie wearing a top hat. It's pretty good.")
            .Option("Look at the crew roster.", () => PanelRequested?.Invoke("crew"))
            .Option("Close the book."));
    }

    private static readonly string[] BarLines =
    {
        "The whiskey tastes like it was aged in a boot. A good boot, though.",
        "Someone carved 'THE DEAD DON'T TIP' into the bar. Fair.",
        "There's a jar of pickled eggs. You decide not to find out how old they are.",
        "The mirror behind the bar is cracked in the shape of a hand.",
    };

    private static readonly string[] PianoLines =
    {
        "You plink out 'Oh My Darling, Clementine'. Badly. Somewhere a coyote howls along.",
        "Three keys are missing. You play around them. It sounds like a funeral march. It might be one.",
        "You play a jaunty tune. The whole car seems a little less haunted for a minute.",
        "The piano is out of tune and so are you. Together, you're almost music.",
    };

    private void UseBar() => Say(new Dialogue("The Bar", "Saloon Car",
        $"{Pick(BarLines)}\n\nGood company loosens purse strings: [b]+{15 * Campaign.Car("saloon")}% silver[/b] from every stop."));

    private void UsePiano() => Say(new Dialogue("The Piano", "Saloon Car", Pick(PianoLines)).Option("Play another.", UsePiano).Option("Close the lid."));

    // ---------------------------------------------------------------- per frame
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        if (_steamTimer > 0f)
        {
            _steamTimer -= dt;
            if (_steamTimer <= 0f) Scenery.TargetSpeed = 14f;
        }
        float spin = Scenery.Speed / 0.6f * dt;
        foreach (var w in Layout.Wheels) if (IsInstanceValid(w)) w.Rotation = new Vector3(0, 0, w.Rotation.Z - spin);
        foreach (var (light, energy) in Layout.Flicker)
            if (IsInstanceValid(light)) light.LightEnergy = energy * (0.88f + 0.12f * Mathf.Sin(_t * 13f + light.Position.X) * Mathf.Sin(_t * 7.3f + light.Position.Z * 3f));
        if (_smoke != null) _smoke.SpeedScale = Mathf.Lerp(0.8f, 1.6f, Mathf.Clamp((Scenery.Speed - 14f) / 20f, 0f, 1f));

        RefreshCutaway(false);
        bool blocked = Blocked();
        Walker.Locked = !Walking || blocked || !Camera.Settled;
        if (Walker.Position.Y < -3f) Walker.Position = Layout.Spawn;
        UpdateReach(blocked);
    }

    private bool _cutawayHidden;

    private void RefreshCutaway(bool force)
    {
        bool hide = Camera.Blend > 0.5f;
        if (!force && hide == _cutawayHidden) return;
        _cutawayHidden = hide;
        foreach (var n in Layout.Cutaway) if (IsInstanceValid(n)) n.Visible = !hide;
    }

    private void UpdateReach(bool blocked)
    {
        Interactable best = null;
        if (Walking && !blocked && Camera.Settled)
        {
            float bestD = float.MaxValue;
            var p = Walker.GlobalPosition;
            foreach (var it in _interactables)
            {
                if (!IsInstanceValid(it)) continue;
                var d = it.GlobalPosition - p;
                float dist = new Vector2(d.X, d.Z).Length();
                if (dist <= it.Reach && dist < bestD) { best = it; bestD = dist; }
            }
        }
        SetPrompt(best);
    }

    private void SetPrompt(Interactable it)
    {
        if (_current != null && IsInstanceValid(_current) && _current != it) _current.Highlighted = false;
        _current = it;
        if (it != null) it.Highlighted = true;
        Prompt = it == null ? "" : $"[E]  {it.Prompt}";
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Walking || _current == null || Blocked() || DebugConsole.IsOpen) return;
        if (e.IsActionPressed(GameInput.Interact))
        {
            GetViewport().SetInputAsHandled();
            Use(_current);
        }
    }

    private void Use(Interactable it)
    {
        Walker.FaceToward(it.GlobalPosition);
        it.Use?.Invoke();
    }

    // ---------------------------------------------------------------- debug helpers
    /// <summary>Debug: use something by key (a crew id, "stoker", "gunrack", "workbench"...). Returns false if there's no such thing.</summary>
    public bool DebugUse(string key)
    {
        var it = _interactables.FirstOrDefault(i => IsInstanceValid(i) && string.Equals(i.Key, key, StringComparison.OrdinalIgnoreCase));
        if (it == null) return false;
        Walker.Position = new Vector3(it.GlobalPosition.X - GlobalPosition.X, TrainInterior.Deck + 0.1f, Mathf.Clamp(it.Position.Z + 0.9f, -0.5f, 1.2f));
        Use(it);
        return true;
    }

    /// <summary>Debug: walk into a car instantly. Returns false if that car isn't built.</summary>
    public bool DebugGoTo(string carId)
    {
        var car = Layout.Car(carId);
        if (car == null) return false;
        Walker.Position = new Vector3(car.Center, TrainInterior.Deck + 0.1f, carId == "tender" ? 1.0f : 0.6f);
        Walker.Velocity = Vector3.Zero;
        return true;
    }

    /// <summary>Keys usable with DebugUse (stations, stoker, crew ids).</summary>
    public IEnumerable<string> DebugKeys => _interactables.Where(IsInstanceValid).Select(i => i.Key);
}
