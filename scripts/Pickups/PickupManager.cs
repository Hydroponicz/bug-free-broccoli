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
            if (p.Kind is PickupKind.Nugget or PickupKind.Dollar) p.Magnetized = true;
    }

    public void DropFrom(Enemy e)
    {
        var pos = e.GlobalPosition;
        SpawnNugget(pos, e.Def.Xp);
        if (_rng.Randf() < e.Def.DollarChance)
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

    private void Spawn(PickupKind kind, Vector3 pos, float value)
    {
        var p = new Pickup { Kind = kind, Value = value };
        switch (kind)
        {
            case PickupKind.Nugget:
                _nuggetCount++;
                bool big = value >= 5;
                Art.Add(p, Art.BoxMesh(Vector3.One * (big ? 0.38f : 0.24f)), Art.Mat(big ? new Color(1f, 0.55f, 0.2f) : Art.Gold, true, 1.2f),
                    Vector3.Zero, new Vector3(35, 0, 35), null, false);
                break;
            case PickupKind.Dollar:
                Art.Add(p, Art.CylMesh(0.2f, 0.2f, 0.05f, 16), Art.Mat(new Color(0.85f, 0.88f, 0.95f), true, 1.4f),
                    Vector3.Zero, new Vector3(90, 0, 0), value >= 3 ? Vector3.One * 1.35f : null, false);
                break;
            case PickupKind.Whiskey:
                Art.Add(p, Art.CylMesh(0.14f, 0.16f, 0.45f), Art.Mat(new Color(0.55f, 0.3f, 0.1f), true, 0.6f), Vector3.Zero, null, null, false);
                Art.Add(p, Art.CylMesh(0.05f, 0.06f, 0.2f), Art.Mat(new Color(0.55f, 0.3f, 0.1f), true, 0.6f), new Vector3(0, 0.3f, 0), null, null, false);
                Art.Box(p, new Vector3(0.3f, 0.15f, 0.01f), new Color(0.95f, 0.9f, 0.75f), new Vector3(0, 0, 0.15f), null, false);
                break;
            case PickupKind.Horseshoe:
                var silver = Art.Mat(new Color(0.85f, 0.85f, 0.9f), true, 1.2f);
                Art.Add(p, Art.BoxMesh(new Vector3(0.1f, 0.45f, 0.08f)), silver, new Vector3(-0.2f, 0, 0), null, null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.1f, 0.45f, 0.08f)), silver, new Vector3(0.2f, 0, 0), null, null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.5f, 0.1f, 0.08f)), silver, new Vector3(0, -0.22f, 0), null, null, false);
                break;
        }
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
                break;
            case PickupKind.Dollar:
                Player.AddMoney(Mathf.RoundToInt(p.Value));
                break;
            case PickupKind.Whiskey:
                Player.Heal(p.Value);
                DamageNumber.Spawn(this, Player.GlobalPosition + new Vector3(0, 2.5f, 0), p.Value, false);
                break;
            case PickupKind.Horseshoe:
                MagnetizeAll();
                break;
        }
        p.QueueFree();
    }
}
