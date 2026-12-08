using System;
using Godot;

namespace GravedustGulch;

/// <summary>Brings Doc Pettigrew's wagon in at set times (3:00, 6:00, 9:00) and picks where it parks.</summary>
public partial class TraderManager : Node
{
    public static readonly float[] VisitTimes = { 180f, 360f, 540f };

    public Arena Arena;
    public Player Player;
    public Node3D World;
    public Func<float> RunTime;
    public event Action<string> Announce;

    public Trader Current { get; private set; }
    public int VisitsSoFar { get; private set; }

    private int _nextIndex;
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready() => _rng.Randomize();

    public float? NextVisitTime => _nextIndex < VisitTimes.Length ? VisitTimes[_nextIndex] : null;

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || Player.IsDead || Current != null) return;
        if (_nextIndex < VisitTimes.Length && RunTime() >= VisitTimes[_nextIndex])
        {
            _nextIndex++;
            SpawnTrader();
        }
    }

    /// <summary>After the debug console jumps the clock, don't send visits that were skipped over.</summary>
    public void SyncToTime(float seconds)
    {
        _nextIndex = 0;
        while (_nextIndex < VisitTimes.Length && VisitTimes[_nextIndex] <= seconds) _nextIndex++;
    }

    /// <summary>Send the wagon now. immediate = appear already parked (debug).</summary>
    /// <summary>Everything bought from Doc this run (drives price markups and per-visit limits).</summary>
    public readonly TraderLedger Ledger = new();

    public Trader SpawnTrader(bool immediate = false)
    {
        if (Current != null && IsInstanceValid(Current)) Current.QueueFree();
        VisitsSoFar++;

        FindRoute(out var from, out var park, out var exit);
        var trader = new Trader { Name = "Trader" };
        trader.Setup(Arena, from, park, exit, VisitsSoFar);
        Ledger.StartVisit();
        trader.Ledger = Ledger;
        trader.Stock = TraderStock.Roll(VisitsSoFar, Player, _rng, Ledger);
        trader.Announce += msg => Announce?.Invoke(msg);
        trader.Departed += () => { if (Current == trader) Current = null; };
        World.AddChild(trader);
        Current = trader;
        if (immediate) trader.ParkImmediately();
        Announce?.Invoke("DOC PETTIGREW'S MIRACLE TONICS HAS ARRIVED!");
        return trader;
    }

    public void SendAway()
    {
        if (Current != null && IsInstanceValid(Current)) Current.Leave();
    }

    /// <summary>
    /// Pick a clear parking spot 10-18 m from the player and a straight road in from beyond the fence.
    /// Prefers routes that don't drive through buildings (purely cosmetic: the wagon only collides when parked).
    /// </summary>
    private void FindRoute(out Vector3 from, out Vector3 park, out Vector3 exit)
    {
        var p = Player.GlobalPosition;
        float lim = Arena.HalfSize - 10f;
        park = new Vector3(Mathf.Clamp(p.X + 12f, -lim, lim), 0, Mathf.Clamp(p.Z, -lim, lim));
        var fwd = Vector3.Forward;
        bool found = false;

        for (int attempt = 0; attempt < 60 && !found; attempt++)
        {
            float a = _rng.Randf() * Mathf.Tau;
            float d = _rng.RandfRange(10f, 18f);
            var candidate = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
            candidate.Y = 0;
            if (Mathf.Abs(candidate.X) > lim || Mathf.Abs(candidate.Z) > lim) continue;
            if (!Arena.IsClear(new Vector2(candidate.X, candidate.Z), 5f)) continue;

            float heading = _rng.Randf() * Mathf.Tau;
            var dir = new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading));
            bool pathClear = attempt > 40 || RouteClear(candidate - dir * 70f, candidate) && RouteClear(candidate, candidate + dir * 70f);
            if (!pathClear) continue;

            park = candidate;
            fwd = dir;
            found = true;
        }

        from = park - fwd * 70f;
        exit = park + fwd * 90f;
    }

    private bool RouteClear(Vector3 a, Vector3 b)
    {
        for (int i = 0; i <= 20; i++)
        {
            var q = a.Lerp(b, i / 20f);
            if (Mathf.Abs(q.X) > Arena.HalfSize || Mathf.Abs(q.Z) > Arena.HalfSize) continue; // off-map is fine
            if (!Arena.IsClear(new Vector2(q.X, q.Z), 2f)) return false;
        }
        return true;
    }
}
