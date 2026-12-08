using Godot;

namespace GravedustGulch;

/// <summary>
/// Entry point (attached to scenes/Main.tscn). Builds the world, wires systems together
/// and runs the game state machine:
///   Title -> Hub (the train) -> Playing (a stop) <-> (LevelUp | Paused | Shop) -> GameOver -> Hub
///   Title -> Playing (quick run, no train) -> GameOver -> Title
/// Moving between the hub and a run reloads the scene; <see cref="Boot"/> says what to open next.
/// </summary>
public partial class Main : Node3D
{
    /// <summary>Length of a quick run. Train stops use their town's length.</summary>
    public const float QuickRunLength = 15f * 60f;
    private float _runLength = QuickRunLength;
    /// <summary>Survive this long to see the dawn.</summary>
    public float RunLength => _runLength;

    private enum State { Title, Hub, Playing, LevelUp, Paused, Shop, GameOver }
    private enum Boot { Title, QuickRun, Hub, Stop }

    /// <summary>Invulnerability after leaving the shop, so you don't step out into a free hit.</summary>
    private const float ShopExitGrace = 1.5f;

    private static Boot _boot = Boot.Title;

    private State _state;
    private Node3D _world;
    private Arena _arena;
    private Player _player;
    private CameraRig _rig;
    private EnemyManager _enemies;
    private PickupManager _pickups;
    private Spawner _spawner;
    private TraderManager _traders;
    private GameUI _ui;
    private DebugConsole _console;
    private SfxPlayer _sfx;
    private static string _pendingTest; // Almanac "Test it" commands to run once the next run starts
    private readonly RandomNumberGenerator _rng = new();

    private float _runTime;
    private int _kills;

    // Developer smoke test: run the game with `-- --smoke-test` to auto-start, auto-pick upgrades,
    // run at 4x speed and print stats until the run ends. Handy for quick checks.
    private bool _smokeTest;
    private float _smokeReport;

    // ---- Access for the debug console (scripts/Debug) ----
    public Player Player => _player;
    public EnemyManager Enemies => _enemies;
    public PickupManager Pickups => _pickups;
    public Spawner Spawner => _spawner;
    public TraderManager Traders => _traders;
    public Arena Arena => _arena;
    public Node3D World => _world;
    public GameUI UI => _ui;
    public SfxPlayer Sound => _sfx;
    public float RunTime => _runTime;
    public int Kills => _kills;
    public string StateName => _state.ToString();

    public void DebugSetRunTime(float seconds)
    {
        _runTime = Mathf.Clamp(seconds, 0f, _runLength);
        _spawner.SyncToTime(_runTime);
        _traders.SyncToTime(_runTime);
        _arena.SetTimeOfDay(_runTime / _runLength);
    }

    public void DebugEndRun(bool won)
    {
        if (_state is State.Playing or State.Paused or State.LevelUp or State.Shop) EndRun(won);
    }

    public void DebugRestart() => Reload(Campaign.InRun ? Boot.Stop : Boot.QuickRun);

    public void DebugStartRun()
    {
        if (_state == State.Title) { Campaign.CancelRun(); StartRun(); }
    }

    /// <summary>Debug: open the train screen (from anywhere; abandons a stop in progress).</summary>
    public void DebugOpenHub()
    {
        if (_state == State.Hub) { _ui.ShowHub(); return; }
        if (Campaign.InRun) Campaign.CancelRun();
        Campaign.LoadOrNew();
        Reload(Boot.Hub);
    }

    /// <summary>Debug: stop the train at the current town right now.</summary>
    public void DebugStop() => StopTrain();

    public bool IsCampaignRun => Campaign.InRun && _state is State.Playing or State.Paused or State.LevelUp or State.Shop;

    public override void _Ready()
    {
        // Main keeps running while paused (to drive menus); gameplay lives under _world, which pauses.
        ProcessMode = ProcessModeEnum.Always;
        _rng.Randomize();
        GameInput.Register();
        Settings.LoadOnce();
        DamageNumber.Reset();

        _world = new Node3D { Name = "World", ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_world);

        _sfx = new SfxPlayer { Name = "Sfx" };
        _sfx.Init(_world);
        AddChild(_sfx);

        _arena = new Arena { Name = "Arena" };
        _world.AddChild(_arena);

        if (_boot != Boot.Stop) Campaign.CancelRun();
        _player = new Player { Name = "Player", Position = new Vector3(0, 0.1f, 0), Character = Campaign.InRun ? Campaign.Rider : CharacterDef.Drifter };
        _world.AddChild(_player);

        _rig = new CameraRig { Name = "CameraRig", Target = _player };
        _world.AddChild(_rig);
        _player.Rig = _rig;
        _arena.Player = _player;
        _arena.Camera = _rig.Camera;
        _rig.SnapToTarget();

        _enemies = new EnemyManager { Name = "Enemies", Player = _player, Arena = _arena };
        _world.AddChild(_enemies);

        _pickups = new PickupManager { Name = "Pickups", Player = _player };
        _world.AddChild(_pickups);

        _spawner = new Spawner { Name = "Spawner", Enemies = _enemies, Player = _player, RunTime = () => _runTime };
        _world.AddChild(_spawner);

        _traders = new TraderManager { Name = "Traders", Arena = _arena, Player = _player, World = _world, RunTime = () => _runTime };
        _world.AddChild(_traders);

        _ui = new GameUI { Name = "UI" };
        AddChild(_ui);

        // Wiring
        _enemies.EnemyKilled += OnEnemyKilled;
        _player.Died += OnPlayerDied;
        _player.Damaged += _ => _ui.FlashDamage();
        _spawner.Announce += text => _ui.Announce(text);
        _traders.Announce += text => _ui.Announce(text);
        _ui.ShopCloseRequested += CloseShop;
        _ui.StartPressed += () => { Campaign.CancelRun(); StartRun(); };
        _ui.HubPressed += GoToHub;
        _ui.NewJourneyPressed += () => { Campaign.NewGame(); GoToHub(); };
        _ui.StopPressed += StopTrain;
        _ui.ResumePressed += Resume;
        _ui.RestartPressed += () => Reload(Campaign.InRun ? Boot.Stop : Boot.QuickRun);
        _ui.TitlePressed += QuitToTitle;
        _ui.QuitPressed += () => GetTree().Quit();
        _ui.UpgradeChosen += OnUpgradeChosen;
        _ui.TestRequested += OnTestRequested;

        // Debug console (F1 or `): always in the editor / debug builds; in release builds only
        // when launched with `-- --debug-console`. See docs/DEBUG.md.
        if (DebugConsole.IsAllowed)
            AddChild(_console = new DebugConsole { Name = "DebugConsole", Main = this });

        _smokeTest = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-test") >= 0;
        if (_smokeTest)
        {
            Engine.TimeScale = 4.0;
            CallDeferred(MethodName.StartRun);
        }
        else
        {
            var boot = _boot;
            _boot = Boot.Title;
            switch (boot)
            {
                case Boot.QuickRun:
                case Boot.Stop:
                    CallDeferred(MethodName.StartRun);
                    break;
                case Boot.Hub:
                    EnterHub();
                    break;
                default:
                    EnterTitle();
                    break;
            }
        }
    }

    private void EnterTitle()
    {
        _state = State.Title;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowTitle();
    }

    // ---------------------------------------------------------------- the train (campaign)
    private void GoToHub()
    {
        Campaign.LoadOrNew();
        if (_state == State.Title) EnterHub();
        else Reload(Boot.Hub);
    }

    private void EnterHub()
    {
        Campaign.LoadOrNew();
        Campaign.CancelRun();
        _state = State.Hub;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowHub();
    }

    private void StopTrain()
    {
        Campaign.LoadOrNew();
        Campaign.BeginStop();
        Reload(Boot.Stop);
    }

    private void QuitToTitle()
    {
        // Leaving a stop early counts as not making it back: the haul is lost, then back to the train.
        if (Campaign.InRun && _state is State.Paused or State.Playing or State.LevelUp or State.Shop)
        {
            Campaign.FinishRun(false, _player);
            Reload(Boot.Hub);
            return;
        }
        Reload(Boot.Title);
    }

    private void StartRun()
    {
        _state = State.Playing;
        _runTime = 0f;
        _kills = 0;
        var town = Campaign.RunTown;
        if (town != null)
        {
            // A train stop: the town sets the length and danger; the rider, crew and cars set the bonuses.
            _runLength = town.RunSeconds;
            _spawner.HpScale = town.HpMult;
            _spawner.SpawnScale = town.SpawnMult;
            var weapon = UpgradeDatabase.FindWeapon(Campaign.Rider.StartWeapon) ?? UpgradeDatabase.WeaponFactories[0];
            UpgradeDatabase.GiveWeapon(_player, weapon, _enemies, _world);
            Campaign.ApplyRunBonuses(_player);
        }
        else
        {
            _runLength = QuickRunLength;
            _player.AddWeapon(new Revolver(), _enemies, _world);
        }
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _ui.ShowHud();
        _ui.Announce(town != null ? $"{town.Name.ToUpperInvariant()}: SURVIVE TILL DAWN" : "SURVIVE TILL DAWN");
        if (_pendingTest != null)
        {
            var cmd = _pendingTest;
            _pendingTest = null;
            CallDeferred(MethodName.RunTest, cmd);
        }
    }

    /// <summary>Almanac "Test it": start a run if needed (or resume this one) and run the commands.</summary>
    private void OnTestRequested(string commands)
    {
        if (_console == null) return;
        switch (_state)
        {
            case State.Title:
                _pendingTest = commands;
                Campaign.CancelRun();
                StartRun();
                break;
            case State.Paused:
                Resume();
                RunTest(commands);
                break;
            case State.GameOver:
                _pendingTest = commands;
                Reload(Boot.QuickRun);
                break;
            default:
                RunTest(commands);
                break;
        }
    }

    private void RunTest(string commands)
    {
        if (_console == null) return;
        _console.Print($"[color={DebugConsole.CDim}]Almanac test:[/color] {DebugConsole.Escape(commands)}");
        _console.Execute(commands);
    }

    public override void _Process(double delta)
    {
        if (_state != State.Playing || GetTree().Paused) return; // paused by e.g. the debug console

        _runTime += (float)delta;
        if (_smokeTest) SmokeTestTick();
        _arena.SetTimeOfDay(_runTime / _runLength);
        _ui.UpdateHud(_player, _runTime, _kills);
        _ui.UpdateTrader(_player, _traders.Current, _rig.Camera);

        if (_runTime >= _runLength)
        {
            EndRun(won: true);
            return;
        }
        if (_player.PendingLevelUps > 0 && !_player.IsDead)
            OpenLevelUp();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (DebugConsole.IsOpen) return;
        if (_state == State.Shop && (e.IsActionPressed(GameInput.Pause) || e.IsActionPressed(GameInput.Interact)))
        {
            CloseShop();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_state == State.Playing && e.IsActionPressed(GameInput.Interact) && TryOpenShop())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e.IsActionPressed(GameInput.Pause))
        {
            if (_state == State.Playing) Pause();
            else if (_state == State.Paused) Resume();
            GetViewport().SetInputAsHandled();
        }
        else if (_state == State.Playing && e is InputEventMouseButton { Pressed: true })
        {
            // Recapture the mouse after alt-tab
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    public override void _Notification(int what)
    {
        // Auto-pause when the window loses focus (Steam overlay, alt-tab)
        if (what == NotificationApplicationFocusOut && _state == State.Playing && !DebugConsole.IsOpen)
            Pause();
    }

    /// <summary>Open the Options or Almanac screen from the debug console.</summary>
    public void DebugOpenMenu(bool almanac)
    {
        if (_state == State.Playing) Pause();
        if (_state is not (State.Title or State.Paused)) return;
        if (almanac) _ui.OpenAlmanac(); else _ui.OpenOptions();
    }

    private void Pause()
    {
        _state = State.Paused;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowPause();
    }

    private void Resume()
    {
        if (_state != State.Paused) return;
        _state = State.Playing;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _ui.ShowHud();
    }

    private bool TryOpenShop()
    {
        var trader = _traders.Current;
        if (trader == null || !IsInstanceValid(trader) || !trader.PlayerInRange(_player.GlobalPosition) || _player.IsDead)
            return false;
        OpenShop(trader);
        return true;
    }

    /// <summary>Open Doc's shop (also used by the debug console). The game pauses while shopping.</summary>
    public void OpenShop(Trader trader)
    {
        _state = State.Shop;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowShop(trader, new ShopContext { Player = _player, Enemies = _enemies, World = _world, Rng = _rng });
    }

    private void CloseShop()
    {
        if (_state != State.Shop) return;
        _state = State.Playing;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _player.GrantInvulnerability(ShopExitGrace);
        _ui.ShowHud();
    }

    private void OpenLevelUp()
    {
        _state = State.LevelUp;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowLevelUp(UpgradeDatabase.Roll(_player, _enemies, _world, _rng));
        Sfx.Ui("level_up");
        if (_smokeTest) CallDeferred(MethodName.SmokePick);
    }

    private void SmokePick()
    {
        var options = UpgradeDatabase.Roll(_player, _enemies, _world, _rng);
        GD.Print($"[smoke] level {_player.Level}: picked {options[0].Title}");
        _ui.ShowHud();
        OnUpgradeChosen(options[0]);
    }

    private void SmokeTestTick()
    {
        _smokeReport -= (float)GetProcessDeltaTime();
        if (_smokeReport > 0f) return;
        _smokeReport = 15f;
        GD.Print($"[smoke] t={_runTime:0}s hp={_player.Health:0}/{_player.Stats.MaxHealth:0} lvl={_player.Level} " +
                 $"zombies={_enemies.Count} kills={_kills} weapons={_player.Weapons.Count} fps={Engine.GetFramesPerSecond()}");
    }

    private void OnUpgradeChosen(UpgradeOption option)
    {
        option.Apply?.Invoke();
        _player.PendingLevelUps = Mathf.Max(0, _player.PendingLevelUps - 1);
        if (_player.PendingLevelUps > 0)
        {
            _ui.ShowLevelUp(UpgradeDatabase.Roll(_player, _enemies, _world, _rng));
            return;
        }
        _state = State.Playing;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _ui.ShowHud();
    }

    private void OnEnemyKilled(Enemy e)
    {
        _kills++;
        _pickups.DropFrom(e);
        if (e.Def.IsBoss) _ui.Announce("THE UNDERTAKER IS BURIED... FOR NOW");
    }

    private void OnPlayerDied()
    {
        // Let the death sink in for a moment before the game-over screen.
        _state = State.GameOver;
        GetTree().CreateTimer(1.4, processAlways: true).Timeout += () => EndRun(won: false);
    }

    private void EndRun(bool won)
    {
        _state = State.GameOver;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        var haul = Campaign.InRun ? Campaign.FinishRun(won, _player) : null;
        _ui.ShowGameOver(won, _runTime, _player.Level, _kills, haul);
        if (_smokeTest)
        {
            GD.Print($"[smoke] RUN OVER won={won} time={_runTime:0}s level={_player.Level} kills={_kills}");
            GetTree().Quit();
        }
    }

    private void Reload(Boot boot)
    {
        _boot = boot;
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }
}
