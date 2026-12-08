# Changelog

## Unreleased (on `preview`)

- **Doc Pettigrew's Miracle Tonics:** a snake-oil salesman arrives in a barred stagecoach at 3:00, 6:00 and 9:00,
  parks near you for 60 seconds and sells: Snake Oil (full heal), Elixir of Vigor (+25 max HP), Gunsmith's Tonic
  (+1 level to the weapon you pick), Crate of Dynamite (clears the area), Doc's Mystery Bottle (random!), and
  Lucky Rabbit's Foot (free level-up, from the 2nd visit). Stock can be rerolled. The game pauses while you shop,
  and you get 1.5 s of invulnerability when you step out. An arrow shows where he is when he's off-screen.
- **Silver dollars:** new currency dropped by zombies (miners more often, the Undertaker drops a pile), shown on the HUD.
- **Debug:** `xray` (see zombies through walls, colour-coded, optional HP labels), `money`, `trader`, `shop`,
  `restock`, `list wares`, new quick actions, trader and money info in the F3 overlay.

## 0.0.1 (2026-12-08): first build

The first playable version of Gravedust Gulch.

- **Core loop:** third-person gunslinger, auto-firing weapons, gold-nugget XP, level-up choices, survive till dawn (15:00).
- **Weapons:** Peacemaker revolver (in the right hand, fires from the barrel), Scattergun (sawed-off in the left hand), Dynamite, Preacher's Lantern.
- **Zombies:** Zombie Cowpoke, Rotting Coyote, Zombie Miner, The Undertaker boss (every 4 min), minute-mark hordes.
- **Perks:** 10 western-themed passives.
- **Pickups:** gold nuggets, whiskey (heal), lucky horseshoe (magnet).
- **World:** frontier town, two graveyards, cacti/rocks/dead trees, night-to-dawn lighting.
- **Physics:** bullets stop at buildings, props and the ground; guns only target zombies they can see; zombies are solid and shove the player.
- **UI:** title, HUD, level-up, pause, game-over screens; gamepad support; auto-pause on focus loss.
- **Debug:** F1 console with Tab autocomplete and quick actions, F3 stats overlay (see docs/DEBUG.md).
