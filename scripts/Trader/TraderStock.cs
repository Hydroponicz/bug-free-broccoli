using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Doc Pettigrew's catalogue. Add new wares to Catalogue (give them a short lowercase Id so the
/// debug console can find them). Stock is rolled per visit; later visits are pricier but better.
///
/// Anti-abuse: every purchase of a tonic makes it <see cref="RepeatMarkup"/> pricier for the rest of
/// the run, each tonic can only be bought MaxPerVisit times per visit (rerolls won't bring it back
/// after that), and rerolls are capped at <see cref="MaxRerolls"/> per visit and double in price.
/// </summary>
public static class TraderStock
{
    public const string TraderName = "Doc Pettigrew";
    public const string ShopName = "Doc Pettigrew's Miracle Tonics";

    public record Ware(string Id, string Name, string Description, int BasePrice, int MinVisit,
        Func<Player, bool> Available, Func<ShopContext, Weapon, string> Apply, bool NeedsWeaponChoice = false, int MaxPerVisit = 2);

    /// <summary>Each earlier purchase of the same tonic this run adds this much to its price (0.6 = +60%).</summary>
    public const float RepeatMarkup = 0.6f;
    public const int MaxRerolls = 2;

    public static readonly Ware[] Catalogue =
    {
        new("snakeoil", "Snake Oil", "Restores all your health. Probably.", 12, 1,
            _ => true,
            (c, _) => { c.Player.Heal(c.Player.Stats.MaxHealth); return "You feel right as rain!"; }),

        new("vigor", "Elixir of Vigor", "+25 max health, permanently.", 20, 1,
            _ => true,
            (c, _) => { c.Player.AddMaxHealth(25); return "Your chest swells with vigor. +25 max health."; },
            MaxPerVisit: 1),

        new("gunsmith", "Gunsmith's Tonic", "+1 level to a weapon of your choice.", 25, 1,
            p => p.Weapons.Any(w => !w.IsMaxed),
            (c, w) => { w.LevelUp(); return $"Your {w.DisplayName} gleams. Now level {w.Level}."; },
            NeedsWeaponChoice: true, MaxPerVisit: 1),

        new("dynamitecrate", "Crate of Dynamite", "Blows up every zombie around you. Big boom.", 15, 1,
            _ => true,
            (c, _) => { int n = Detonate(c); return $"KA-BOOM! {n} zombies sent back to the dirt."; }),

        new("mystery", "Doc's Mystery Bottle", "Who knows what's in it? Doc sure doesn't.", 6, 1,
            _ => true,
            Mystery),

        new("rabbitfoot", "Lucky Rabbit's Foot", "A free level-up. Only one per visit.", 35, 2,
            _ => true,
            (c, _) => { c.Player.PendingLevelUps++; return "Lady luck smiles on you. Level up when you leave the shop!"; },
            MaxPerVisit: 1),
    };

    public static Ware Find(string id) =>
        Array.Find(Catalogue, w => string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase));

    public static float PriceMult(int visit) => 1f + 0.35f * (visit - 1);

    /// <summary>Price on this visit, after Doc's markup for everything you've already bought of it.</summary>
    public static int PriceFor(Ware w, int visit, TraderLedger ledger) =>
        Mathf.RoundToInt(w.BasePrice * PriceMult(visit) * (1f + RepeatMarkup * (ledger?.BoughtThisRun(w.Id) ?? 0)));

    /// <summary>False once this tonic has hit its per-visit limit.</summary>
    public static bool CanStillBuy(Ware w, TraderLedger ledger) => ledger == null || ledger.BoughtThisVisit(w.Id) < w.MaxPerVisit;

    public static ShopItem MakeItem(Ware w, int visit, TraderLedger ledger = null) => new()
    {
        Id = w.Id,
        Name = w.Name,
        Description = w.Description,
        Price = PriceFor(w, visit, ledger),
        NeedsWeaponChoice = w.NeedsWeaponChoice,
        Apply = w.Apply,
    };

    /// <summary>Roll this visit's shelf: 3 items on the first visit, 4 after.</summary>
    public static List<ShopItem> Roll(int visit, Player player, RandomNumberGenerator rng, TraderLedger ledger = null)
    {
        var pool = Catalogue.Where(w => w.MinVisit <= visit && w.Available(player) && CanStillBuy(w, ledger)).ToList();
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.RandiRange(0, i);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        int count = visit <= 1 ? 3 : 4;
        return pool.Take(count).Select(w => MakeItem(w, visit, ledger)).ToList();
    }

    /// <summary>$10, then $20. After MaxRerolls Doc's shelf is what it is.</summary>
    public static int RerollPrice(int rerollsThisVisit) => 10 << rerollsThisVisit;

    /// <summary>Record a purchase and re-price anything else on the shelf that just got dearer.</summary>
    public static void RecordPurchase(Trader trader, ShopItem item)
    {
        trader.Ledger?.Record(item.Id);
        var ware = Find(item.Id);
        if (ware == null) return;
        foreach (var other in trader.Stock)
            if (!other.Sold && other.Id == item.Id)
            {
                other.Price = PriceFor(ware, trader.Visit, trader.Ledger);
                if (!CanStillBuy(ware, trader.Ledger)) other.Sold = true; // limit reached: Doc takes it off the shelf
            }
    }

    private static int Detonate(ShopContext c)
    {
        var center = c.Player.GlobalPosition;
        var hits = new List<Enemy>();
        c.Enemies.Query(center, 14f, hits);
        int killed = 0;
        foreach (var e in hits)
        {
            // Bosses lose a third of their health; everyone else is obliterated.
            float dmg = e.Def.IsBoss ? e.MaxHp * 0.33f : e.Hp + 1f;
            if (!e.IsDead) { c.Enemies.Damage(e, dmg, e.GlobalPosition - center, 12f); if (e.IsDead) killed++; }
        }
        Fx.Burst(c.World, center + new Vector3(0, 1, 0), 14f, new Color(1f, 0.55f, 0.15f, 0.6f), 0.6f);
        return killed;
    }

    private static string Mystery(ShopContext c, Weapon _)
    {
        var p = c.Player;
        float roll = c.Rng.Randf();
        if (roll < 0.20f) { p.Heal(50); return "Tastes like cherries and gunpowder. +50 health!"; }
        if (roll < 0.38f) { int cash = c.Rng.RandiRange(15, 30); p.AddMoney(cash); return $"There were coins stuck to the bottom! +${cash}"; }
        if (roll < 0.53f) { p.AddXp((p.XpToNext - p.Xp) / p.Stats.XpMult + 0.01f); return "Your mind expands... LEVEL UP when you leave!"; }
        if (roll < 0.66f) { p.Stats.MoveSpeed *= 1.08f; return "Your legs tingle something fierce. +8% move speed!"; }
        if (roll < 0.78f)
        {
            var perks = UpgradeDatabase.Passives.Where(x => !p.PassiveLevels.TryGetValue(x.Id, out int l) || l < x.MaxLevel).ToList();
            if (perks.Count > 0)
            {
                var perk = perks[c.Rng.RandiRange(0, perks.Count - 1)];
                UpgradeDatabase.ApplyPassive(p, perk);
                return $"You feel... different. Gained {perk.Title}!";
            }
        }
        if (roll < 0.90f && p.Money > 0) { int lost = Mathf.Min(p.Money, 10); p.AddMoney(-lost); return $"It's just coloured water. Doc pockets ${lost} for 'the deposit'. Swindled!"; }
        return "Tastes like turpentine. Nothing happens.";
    }
}
