using System;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Decides what crawls out of the ground and when. Difficulty ramps with run time:
/// spawn rate, zombie health, new types, minute-mark hordes and an Undertaker boss.
/// </summary>
public partial class Spawner : Node
{
    public EnemyManager Enemies;
    public Player Player;
    public Func<float> RunTime;
    public event Action<string> Announce;

    /// <summary>When false, nothing spawns on its own (debug: "spawning off").</summary>
    public bool Enabled = true;
    public int MaxEnemies = 320;
    public float BossInterval = 240f; // seconds
    /// <summary>Town danger on train stops (see TownDef): zombie health and spawn pressure.</summary>
    public float HpScale = 1f, SpawnScale = 1f;

    private readonly RandomNumberGenerator _rng = new();
    private float _spawnTimer = 1f;
    private int _lastHordeMinute;
    private int _bossesSpawned;

    public override void _Ready() => _rng.Randomize();

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || Player.IsDead || !Enabled) return;
        float t = RunTime();
        float minutes = t / 60f;

        _spawnTimer -= (float)delta;
        if (_spawnTimer <= 0f)
        {
            _spawnTimer = Mathf.Max(0.18f, 1.2f - minutes * 0.09f) / SpawnScale;
            int batch = 1 + (int)(minutes / 1.5f);
            for (int i = 0; i < batch && Enemies.Count < MaxEnemies; i++)
                SpawnOne(PickType(minutes), minutes);
        }

        int minute = (int)minutes;
        if (minute > _lastHordeMinute)
        {
            _lastHordeMinute = minute;
            SpawnHorde(minutes);
        }

        if (t >= BossInterval * (_bossesSpawned + 1))
        {
            _bossesSpawned++;
            SpawnOne(EnemyDef.Undertaker, minutes, 22f);
            Sfx.Ui("boss_roar", -2f, 0.75f);
            Announce?.Invoke("THE UNDERTAKER HAS COME FOR YOU");
        }
    }

    /// <summary>After the debug console jumps the clock, don't replay every missed horde/boss.</summary>
    public void SyncToTime(float seconds)
    {
        _lastHordeMinute = (int)(seconds / 60f);
        _bossesSpawned = (int)(seconds / BossInterval);
    }

    private EnemyDef PickType(float minutes)
    {
        float roll = _rng.Randf();
        if (minutes > 2.5f && roll < Mathf.Min(0.08f + minutes * 0.01f, 0.2f)) return EnemyDef.Miner;
        if (minutes > 1f && roll < 0.35f) return EnemyDef.Coyote;
        return EnemyDef.Cowpoke;
    }

    private float HpMult(float minutes) => 1f + minutes * 0.22f + minutes * minutes * 0.015f;

    public Enemy SpawnOne(EnemyDef def, float minutes, float distance = -1f)
    {
        float angle = _rng.Randf() * Mathf.Tau;
        float dist = distance > 0 ? distance : _rng.RandfRange(20f, 30f);
        var pos = Player.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * dist;
        float lim = Arena.HalfSize - 2f;
        pos.X = Mathf.Clamp(pos.X, -lim, lim);
        pos.Z = Mathf.Clamp(pos.Z, -lim, lim);
        float bossScale = def.IsBoss ? 1f + _bossesSpawned * 0.6f : 1f;
        return Enemies.Spawn(def, pos, HpMult(minutes) * bossScale * HpScale, 1f + minutes * 0.015f);
    }

    /// <summary>A ring of zombies rising all around the player at once.</summary>
    public void SpawnHorde(float minutes)
    {
        int count = Mathf.Min(14 + (int)(minutes * 4), MaxEnemies - Enemies.Count);
        if (count <= 0) return;
        float radius = 16f;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.Tau * i / count;
            var pos = Player.GlobalPosition + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
            float lim = Arena.HalfSize - 2f;
            pos.X = Mathf.Clamp(pos.X, -lim, lim);
            pos.Z = Mathf.Clamp(pos.Z, -lim, lim);
            Enemies.Spawn(minutes > 3 && i % 3 == 0 ? EnemyDef.Coyote : EnemyDef.Cowpoke, pos, HpMult(minutes), 1f);
        }
        Announce?.Invoke("THE DEAD ARE RISING!");
        Sfx.Ui("horde_rise");
    }
}
