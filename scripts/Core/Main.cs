using Godot;

namespace GravedustGulch;

/// <summary>
/// Entry point (attached to scenes/Main.tscn). Builds the world, wires systems together
/// and runs the game state machine: Title -> Playing <-> (LevelUp | Paused) -> GameOver.
/// </summary>
public partial class Main : Node3D
{
    /// <summary>Length of a run. Survive this long to see the dawn.</summary>
    public const float RunLength = 15f * 60f;

    private enum State { Title, Playing, LevelUp, Paused, GameOver }

    private static bool _skipTitleOnReload;

    private State _state;
    private Node3D _world;
    private Arena _arena;
    private Player _player;
    private CameraRig _rig;
    private EnemyManager _enemies;
    private PickupManager _pickups;
    private Spawner _spawner;
    private GameUI _ui;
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
    public Arena Arena => _arena;
    public Node3D World => _world;
    public GameUI UI => _ui;
    public float RunTime => _runTime;
    public int Kills => _kills;
    public string StateName => _state.ToString();

    public void DebugSetRunTime(float seconds)
    {
        _runTime = Mathf.Clamp(seconds, 0f, RunLength);
        _spawner.SyncToTime(_runTime);
        _arena.SetTimeOfDay(_runTime / RunLength);
    }

    public void DebugEndRun(bool won)
    {
        if (_state == State.Playing || _state == State.Paused || _state == State.LevelUp) EndRun(won);
    }

    public void DebugRestart() => Reload(skipTitle: true);

    public void DebugStartRun()
    {
        if (_state == State.Title) StartRun();
    }

    public override void _Ready()
    {
        // Main keeps running while paused (to drive menus); gameplay lives under _world, which pauses.
        ProcessMode = ProcessModeEnum.Always;
        _rng.Randomize();
        GameInput.Register();
        DamageNumber.Reset();

        _world = new Node3D { Name = "World", ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_world);

        _arena = new Arena { Name = "Arena" };
        _world.AddChild(_arena);

        _player = new Player { Name = "Player", Position = new Vector3(0, 0.1f, 0) };
        _world.AddChild(_player);

        _rig = new CameraRig { Name = "CameraRig", Target = _player };
        _world.AddChild(_rig);
        _player.Rig = _rig;
        _rig.SnapToTarget();

        _enemies = new EnemyManager { Name = "Enemies", Player = _player, Arena = _arena };
        _world.AddChild(_enemies);

        _pickups = new PickupManager { Name = "Pickups", Player = _player };
        _world.AddChild(_pickups);

        _spawner = new Spawner { Name = "Spawner", Enemies = _enemies, Player = _player, RunTime = () => _runTime };
        _world.AddChild(_spawner);

        _ui = new GameUI { Name = "UI" };
        AddChild(_ui);

        // Wiring
        _enemies.EnemyKilled += OnEnemyKilled;
        _player.Died += OnPlayerDied;
        _player.Damaged += _ => _ui.FlashDamage();
        _spawner.Announce += text => _ui.Announce(text);
        _ui.StartPressed += StartRun;
        _ui.ResumePressed += Resume;
        _ui.RestartPressed += () => Reload(skipTitle: true);
        _ui.TitlePressed += () => Reload(skipTitle: false);
        _ui.QuitPressed += () => GetTree().Quit();
        _ui.UpgradeChosen += OnUpgradeChosen;

        // Debug console (F1 or `): always in the editor / debug builds; in release builds only
        // when launched with `-- --debug-console`. See docs/DEBUG.md.
        if (DebugConsole.IsAllowed)
            AddChild(new DebugConsole { Name = "DebugConsole", Main = this });

        _smokeTest = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke-test") >= 0;
        if (_smokeTest)
        {
            Engine.TimeScale = 4.0;
            CallDeferred(MethodName.StartRun);
        }
        else if (_skipTitleOnReload)
        {
            _skipTitleOnReload = false;
            CallDeferred(MethodName.StartRun);
        }
        else
        {
            EnterTitle();
        }
    }

    private void EnterTitle()
    {
        _state = State.Title;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowTitle();
    }

    private void StartRun()
    {
        _state = State.Playing;
        _runTime = 0f;
        _kills = 0;
        _player.AddWeapon(new Revolver(), _enemies, _world);
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _ui.ShowHud();
        _ui.Announce("SURVIVE TILL DAWN");
    }

    public override void _Process(double delta)
    {
        if (_state != State.Playing || GetTree().Paused) return; // paused by e.g. the debug console

        _runTime += (float)delta;
        if (_smokeTest) SmokeTestTick();
        _arena.SetTimeOfDay(_runTime / RunLength);
        _ui.UpdateHud(_player, _runTime, _kills);

        if (_runTime >= RunLength)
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

    private void OpenLevelUp()
    {
        _state = State.LevelUp;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _ui.ShowLevelUp(UpgradeDatabase.Roll(_player, _enemies, _world, _rng));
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
        _ui.ShowGameOver(won, _runTime, _player.Level, _kills);
        if (_smokeTest)
        {
            GD.Print($"[smoke] RUN OVER won={won} time={_runTime:0}s level={_player.Level} kills={_kills}");
            GetTree().Quit();
        }
    }

    private void Reload(bool skipTitle)
    {
        _skipTitleOnReload = skipTitle;
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }
}
