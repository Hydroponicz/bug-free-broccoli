using System;
using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Owns every live zombie: moves them, keeps them from stacking, and answers
/// "who is near this point?" queries for weapons via a uniform spatial grid.
/// </summary>
public partial class EnemyManager : Node3D
{
    private const float CellSize = 3f;

    public readonly List<Enemy> Enemies = new();
    public Player Player;
    public Arena Arena;
    /// <summary>Shared pathfinding toward the player (see FlowField).</summary>
    public FlowField Flow { get; private set; }
    /// <summary>Lingering ragdoll corpses (see Corpse / Settings).</summary>
    public CorpseManager Corpses { get; private set; }
    private float _flowTimer;
    private float _groanTimer = 2f;
    public event Action<Enemy> EnemyKilled;

    private readonly Dictionary<long, List<Enemy>> _grid = new();
    private readonly Stack<List<Enemy>> _listPool = new();
    private readonly List<Enemy> _scratch = new();

    public int Count => Enemies.Count;

    public Enemy Spawn(EnemyDef def, Vector3 position, float hpMult, float speedMult)
    {
        var e = new Enemy();
        e.Setup(def, hpMult, speedMult);
        AddChild(e);
        e.GlobalPosition = new Vector3(position.X, 0, position.Z);
        e.Rotation = new Vector3(0, GD.Randf() * Mathf.Tau, 0);
        Enemies.Add(e);
        return e;
    }

    /// <summary>Deal damage through here so kills are counted and dropped loot is spawned.</summary>
    public void Damage(Enemy e, float amount, Vector3 knockDir, float knockback)
    {
        if (e.IsDead) return;
        if (e.TakeHit(amount, knockDir, knockback))
        {
            Enemies.Remove(e);
            EnemyKilled?.Invoke(e);
        }
    }

    /// <summary>Kill every zombie (counts as kills and drops loot). Returns how many died.</summary>
    /// <summary>Re-apply the debug x-ray setting to every live zombie.</summary>
    public void RefreshXray()
    {
        foreach (var e in Enemies) if (!e.IsDead) e.SetXray(XRay.Enabled, XRay.Labels);
    }

    public int KillAll()
    {
        var copy = Enemies.ToArray();
        foreach (var e in copy) Damage(e, e.Hp + 1f, Vector3.Zero, 0f);
        return copy.Length;
    }

    public override void _Ready()
    {
        if (Arena != null) Flow = new FlowField(Arena.Map, Arena.HalfSize);
        Corpses = new CorpseManager { Name = "Corpses" };
        AddChild(Corpses);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (Player == null) return;

        // Now and then a zombie near you groans.
        _groanTimer -= dt;
        if (_groanTimer <= 0f && Enemies.Count > 0)
        {
            _groanTimer = (float)GD.RandRange(0.7, 2.2) * Mathf.Lerp(1.6f, 0.6f, Mathf.Clamp(Enemies.Count / 60f, 0f, 1f));
            var e = Enemies[GD.RandRange(0, Enemies.Count - 1)];
            if (!e.IsDead && e.Def != EnemyDef.Coyote && e.GlobalPosition.DistanceSquaredTo(Player.GlobalPosition) < 30f * 30f)
                Sfx.At("zombie_groan", e.GlobalPosition + new Vector3(0, e.Def.Height * 0.85f, 0), 0f, e.Def.IsBoss ? 0.6f : e.Def.Height > 2f ? 0.8f : 1f);
        }

        _flowTimer -= dt;
        if (Flow != null && _flowTimer <= 0f)
        {
            _flowTimer = 0.25f;
            Flow.Update(Player.GlobalPosition);
        }

        RebuildGrid();
        ApplySeparation(dt);

        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (!IsInstanceValid(e) || e.IsDead) { Enemies.RemoveAt(i); continue; }
            e.Tick(dt, Player, Arena, Flow);
        }
    }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    private void RebuildGrid()
    {
        foreach (var list in _grid.Values) { list.Clear(); _listPool.Push(list); }
        _grid.Clear();
        foreach (var e in Enemies)
        {
            if (e.IsDead) continue;
            var p = e.GlobalPosition;
            long k = Key(Mathf.FloorToInt(p.X / CellSize), Mathf.FloorToInt(p.Z / CellSize));
            if (!_grid.TryGetValue(k, out var list))
            {
                list = _listPool.Count > 0 ? _listPool.Pop() : new List<Enemy>();
                _grid[k] = list;
            }
            list.Add(e);
        }
    }

    private void ApplySeparation(float dt)
    {
        foreach (var e in Enemies)
        {
            if (e.IsDead || e.IsRising) continue;
            Query(e.GlobalPosition, e.Radius * 2.5f, _scratch);
            var push = Vector3.Zero;
            foreach (var o in _scratch)
            {
                if (o == e || o.IsRising) continue;
                var d = e.GlobalPosition - o.GlobalPosition;
                d.Y = 0;
                float min = e.Radius + o.Radius;
                float len = d.Length();
                if (len < min)
                {
                    if (len < 0.001f) d = new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f);
                    push += d.Normalized() * (min - len);
                }
            }
            if (push != Vector3.Zero) e.Push += push * 10f * dt * (1f - e.Def.KnockbackResist * 0.5f);
        }
    }

    /// <summary>Fills results with live zombies whose centre is within radius (+ their own radius) of p.</summary>
    public void Query(Vector3 p, float radius, List<Enemy> results)
    {
        results.Clear();
        float reach = radius + 1.5f; // largest enemy radius margin
        int x0 = Mathf.FloorToInt((p.X - reach) / CellSize), x1 = Mathf.FloorToInt((p.X + reach) / CellSize);
        int z0 = Mathf.FloorToInt((p.Z - reach) / CellSize), z1 = Mathf.FloorToInt((p.Z + reach) / CellSize);
        for (int x = x0; x <= x1; x++)
        for (int z = z0; z <= z1; z++)
        {
            if (!_grid.TryGetValue(Key(x, z), out var list)) continue;
            foreach (var e in list)
            {
                if (e.IsDead) continue;
                var d = e.GlobalPosition - p;
                d.Y = 0;
                float r = radius + e.Radius;
                if (d.LengthSquared() <= r * r) results.Add(e);
            }
        }
    }

    public Enemy FindNearest(Vector3 p, float maxRange, HashSet<Enemy> exclude = null)
    {
        Enemy best = null;
        float bestSq = maxRange * maxRange;
        foreach (var e in Enemies)
        {
            if (e.IsDead || e.IsRising || (exclude != null && exclude.Contains(e))) continue;
            float d = (e.GlobalPosition - p).LengthSquared();
            if (d < bestSq) { bestSq = d; best = e; }
        }
        return best;
    }

    private readonly List<(float DistSq, Enemy E)> _candidates = new();

    /// <summary>
    /// Nearest zombie that can actually be seen from eye (no building/rock/cactus in between).
    /// Checks the closest few candidates with raycasts, so guns don't waste shots into walls.
    /// With coneDir (flat, normalized), only zombies within the cone (cos of the half-angle) count.
    /// </summary>
    public Enemy FindNearestVisible(Vector3 eye, float maxRange, HashSet<Enemy> exclude = null, int maxRaycasts = 6,
                                    Vector3? coneDir = null, float coneCos = -1f)
    {
        _candidates.Clear();
        float rangeSq = maxRange * maxRange;
        foreach (var e in Enemies)
        {
            if (e.IsDead || e.IsRising || (exclude != null && exclude.Contains(e))) continue;
            var d = e.GlobalPosition - eye;
            d.Y = 0;
            float dsq = d.LengthSquared();
            if (dsq >= rangeSq) continue;
            if (coneDir.HasValue && dsq > 0.0001f && d.Normalized().Dot(coneDir.Value) < coneCos) continue;
            _candidates.Add((dsq, e));
        }
        if (_candidates.Count == 0) return null;
        _candidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
        int checks = Mathf.Min(maxRaycasts, _candidates.Count);
        for (int i = 0; i < checks; i++)
        {
            var e = _candidates[i].E;
            var target = e.GlobalPosition + new Vector3(0, e.Def.Height * 0.55f, 0);
            if (WorldRay.IsClear(this, eye, target)) return e;
        }
        return null;
    }

    public Enemy FindRandomInRange(Vector3 p, float range, RandomNumberGenerator rng)
    {
        _scratch.Clear();
        foreach (var e in Enemies)
            if (!e.IsDead && !e.IsRising && (e.GlobalPosition - p).LengthSquared() < range * range)
                _scratch.Add(e);
        return _scratch.Count == 0 ? null : _scratch[rng.RandiRange(0, _scratch.Count - 1)];
    }
}
