using System;

namespace GravedustGulch;

/// <summary>Everything a shop purchase might need to touch.</summary>
public class ShopContext
{
    public Player Player;
    public EnemyManager Enemies;
    public Godot.Node3D World;
    public Godot.RandomNumberGenerator Rng;
}

/// <summary>One item on the trader's shelf for the current visit.</summary>
public class ShopItem
{
    public string Id;
    public string Name;
    public string Description;
    public int Price;
    public bool Sold;
    /// <summary>When true, the shop asks which weapon to apply it to.</summary>
    public bool NeedsWeaponChoice;
    /// <summary>Apply the purchase. The Weapon is the chosen weapon (or null). Returns a message for the shop.</summary>
    public Func<ShopContext, Weapon, string> Apply;
}
