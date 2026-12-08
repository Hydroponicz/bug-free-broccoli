using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>Gold nuggets (XP), silver dollars (money), whiskey (heal) and lucky horseshoes (vacuum all gold).</summary>
public partial class PickupManager : Node3D
{
    public Player Player;
    private const int MaxNuggets = 350;

    private readonly List<Pickup> _pickups = new();
    private readonly RandomNumberGenerator _rng = new();
    private int _nuggetCount;

    public override void _Ready() => _rng.Randomize();

    public int Count => _pickups.Count;

    /// <summary>Pull every gold nugget on the map to the player (like the horseshoe).</summary>
    public void MagnetizeAll()
    {
        foreach (var p in _pickups)
            if (p.Kind is PickupKind.Nugget or PickupKind.Dollar or PickupKind.Coal or PickupKind.Salvage) p.Magnetized = true;
    }

    public void DropFrom(Enemy e)
    {
        var pos = e.GlobalPosition;
        SpawnNugget(pos, e.Def.Xp);
        DropHaul(e, pos);
        float silverChance = e.Def.DollarChance * (Player.LuckySilver ? 1.5f : 1f) * (Campaign.RunTown?.Kind == TownKind.Boomtown ? 1.6f : 1f);
        if (_rng.Randf() < silverChance)
        {
            // Bosses scatter a pile of coins; regular zombies drop one coin worth Def.Dollars.
            int coins = e.Def.IsBoss ? 8 : 1;
            for (int i = 0; i < coins; i++)
            {
                int value = e.Def.IsBoss ? Mathf.CeilToInt(e.Def.Dollars / (float)coins) : e.Def.Dollars;
                Spawn(PickupKind.Dollar, pos + new Vector3(_rng.RandfRange(-1.5f, 1.5f), 0, _rng.RandfRange(-1.5f, 1.5f)), value);
            }
        }
        if (e.Def.IsBoss)
        {
            for (int i = 0; i < 12; i++)
                SpawnNugget(pos + new Vector3(_rng.RandfRange(-3, 3), 0, _rng.RandfRange(-3, 3)), 5);
            Spawn(PickupKind.Whiskey, pos + new Vector3(1.5f, 0, 0), 50);
            Spawn(PickupKind.Horseshoe, pos + new Vector3(-1.5f, 0, 0), 0);
            return;
        }
        float roll = _rng.Randf();
        if (roll < 0.012f) Spawn(PickupKind.Whiskey, pos + new Vector3(0.6f, 0, 0), 25);
        else if (roll < 0.016f) Spawn(PickupKind.Horseshoe, pos + new Vector3(0.6f, 0, 0), 0);
    }

    /// <summary>On train stops zombies also drop coal and salvage for the train.</summary>
    private void DropHaul(Enemy e, Vector3 pos)
    {
        if (!Campaign.InRun) return;
        Vector3 Jitter() => pos + new Vector3(_rng.RandfRange(-1.2f, 1.2f), 0, _rng.RandfRange(-1.2f, 1.2f));
        if (e.Def.IsBoss)
        {
            for (int i = 0; i < 4; i++) Spawn(PickupKind.Salvage, Jitter(), 2);
            for (int i = 0; i < 4; i++) Spawn(PickupKind.Coal, Jitter(), 2);
            return;
        }
        bool big = e.Def.Height > 2f;
        if (_rng.Randf() < (big ? 0.25f : 0.04f)) Spawn(PickupKind.Coal, Jitter(), big ? 2 : 1);
        if (_rng.Randf() < (big ? 0.12f : 0.015f)) Spawn(PickupKind.Salvage, Jitter(), 1);
    }

    public void SpawnNugget(Vector3 pos, float value)
    {
        if (_nuggetCount >= MaxNuggets)
        {
            // Too many on the ground: fold value into an existing nugget instead
            foreach (var p in _pickups)
                if (p.Kind == PickupKind.Nugget) { p.Value += value; return; }
        }
        Spawn(PickupKind.Nugget, pos, value);
    }

    /// <summary>Drop a pickup at a position (debug "drop" command and the Almanac use this).</summary>
    public void DebugDrop(PickupKind kind, Vector3 pos, float value) => Spawn(kind, pos, value);

    private void Spawn(PickupKind kind, Vector3 pos, float value)
    {
        var p = new Pickup { Kind = kind, Value = value };
        if (kind == PickupKind.Nugget) _nuggetCount++;
        Pickup.BuildModel(p, kind, kind == PickupKind.Nugget ? value >= 5 : value >= 3);
        AddChild(p);
        p.GlobalPosition = new Vector3(pos.X, 0.45f, pos.Z);
        _pickups.Add(p);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || Player.IsDead) return;
        float dt = (float)delta;
        var target = Player.GlobalPosition + new Vector3(0, 0.8f, 0);
        float magnetSq = Player.Stats.PickupRadius * Player.Stats.PickupRadius;

        for (int i = _pickups.Count - 1; i >= 0; i--)
        {
            var p = _pickups[i];
            var d = target - p.GlobalPosition;
            float distSq = d.LengthSquared();
            if (!p.Magnetized && distSq < magnetSq) p.Magnetized = true;
            if (p.Magnetized)
            {
                p.Speed = Mathf.Min(p.Speed + 40f * dt, 40f);
                p.GlobalPosition += d.Normalized() * Mathf.Min(p.Speed * dt, Mathf.Sqrt(distSq));
            }
            if (distSq < 0.9f) Collect(p, i);
        }
    }

    private void Collect(Pickup p, int index)
    {
        _pickups.RemoveAt(index);
        switch (p.Kind)
        {
            case PickupKind.Nugget:
                _nuggetCount--;
                Player.AddXp(p.Value);
                Sfx.At("nugget", Player.GlobalPosition, 0f, p.Value >= 5 ? 0.8f : 1f);
                break;
            case PickupKind.Dollar:
                Player.AddMoney(Mathf.RoundToInt(p.Value));
                Sfx.At("coin", Player.GlobalPosition);
                break;
            case PickupKind.Whiskey:
                Player.Heal(p.Value);
                Sfx.At("whiskey", Player.GlobalPosition);
                DamageNumber.Spawn(this, Player.GlobalPosition + new Vector3(0, 2.5f, 0), p.Value, false);
                break;
            case PickupKind.Coal:
                Player.RunCoal += Mathf.RoundToInt(p.Value);
                Sfx.At("nugget", Player.GlobalPosition, 2f, 0.55f);
                break;
            case PickupKind.Salvage:
                Player.RunSalvage += Mathf.RoundToInt(p.Value);
                Sfx.At("coin", Player.GlobalPosition, 0f, 0.7f);
                break;
            case PickupKind.Horseshoe:
                MagnetizeAll();
                Sfx.Ui("horseshoe");
                break;
        }
        p.QueueFree();
    }
}
