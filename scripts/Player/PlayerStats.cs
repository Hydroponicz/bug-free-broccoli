namespace GravedustGulch;

/// <summary>All the numbers that passive upgrades modify.</summary>
public class PlayerStats
{
    public float MaxHealth = 100f;
    public float MoveSpeed = 7.5f;
    public float DamageMult = 1f;
    public float CooldownMult = 1f;   // lower = faster
    public float AreaMult = 1f;
    public int ProjectileBonus = 0;
    public float PickupRadius = 3.5f;
    public float Regen = 0f;          // HP per second
    public float Armor = 0f;          // flat damage reduction
    public float XpMult = 1f;
}
