# Changelog

## Unreleased (on `preview`)

- **Doc Pettigrew's Miracle Tonics:** a snake-oil salesman arrives in a barred stagecoach at 3:00, 6:00 and 9:00,
  parks near you for 60 seconds and sells: Snake Oil (full heal), Elixir of Vigor (+25 max HP), Gunsmith's Tonic
  (+1 level to the weapon you pick), Crate of Dynamite (clears the area), Doc's Mystery Bottle (random!), and
  Lucky Rabbit's Foot (free level-up, from the 2nd visit). Stock can be rerolled. The game pauses while you shop,
  and you get 1.5 s of invulnerability when you step out. An arrow shows where he is when he's off-screen.
- **Silver dollars:** new currency dropped by zombies (miners more often, the Undertaker drops a pile), shown on the HUD.
- **Enterable town:** every building (Saloon with batwing doors, Bank, General Store, Sheriff's Office with cells,
  Undertaker's, Hotel) has a doorway and a furnished interior. Walls and roofs fade when they'd block your view.
- **Smarter zombies:** flow-field pathfinding. Zombies walk around buildings and through doors instead of getting stuck.
- **Textures:** CC0 textures from Poly Haven (ground, street, wood siding, planks, tin roofs, rock, stone, metal).
  Free for commercial use, see `assets/LICENSES.md`.
- **Zombie health bars:** appear when a zombie is hurt and fade out 5 s after the last hit (Options: when damaged / always / off).
- **Ragdoll corpses:** zombies tumble away from the killing blow, hats fly off, and the bodies linger, then sink into
  the dirt. In Options: on/off, how long they stay (or forever), and the max number.
- **Main menu** with **Almanac** (every weapon with its level-ups, perk, zombie, trader ware, pickup, event and building,
  with a spinning 3D preview and "Test it" buttons) and **Options** (mouse sensitivity, invert Y, fullscreen, v-sync,
  volume, damage numbers, health bars, corpses), saved to `user://settings.cfg`. Both are also in the pause menu.
- **Peacemaker quick-draw:** the revolver sits in a hip holster. Each volley he draws, aims and fires every shot with recoil,
  fans the hammer with his free left hand when firing 2+ bullets, then spins it back into the holster. All of it speeds up
  with fire-rate upgrades.
- **Sound effects:** 39 CC0 sound files from Freesound (credits in `assets/LICENSES.md`): gunshots, scattergun, dynamite
  throw/fuse/blast, holy sizzle, zombie hits/groans/deaths, coyote yelps, corpse thuds, the Undertaker's roar, horde
  rising, nuggets, coins, whiskey, horseshoe, level-up, hurt/death, Doc's horses and rolling wagon, cash register,
  menu clicks, plus a night ambience of crickets and wind. Busy sounds are rate-limited. Options has separate volumes
  for Effects, Menus and Night ambience.
- **Ragdolls fixed:** corpses get a collision box fitted to their model and slump or roll onto their side instead of
  spinning through the air (coyotes especially).
- **Doc's prices fight back:** every tonic gets 60% pricier each time you buy it (for the whole run). Lucky Rabbit's
  Foot, Gunsmith's Tonic and Elixir of Vigor are one per visit, the rest two per visit, and rerolls can't bring them back.
  Rerolls are limited to 2 per visit and cost $10 then $20.
- **Peacemaker toned down:** 7 damage (+2.5 per level, was 10 +4), fires every 1.0 s (0.85 s from level 4), pierces
  at most 2, range 20 m.
- **Debug:** `trader resetprices`, purchases and rerolls in `trader status`, `sound`, `ambience`, `healthbars`, `corpses`, `drop`, `quickdraw`, `almanac`, `options`, `paths`, `goto`, `textures`; corpse/health-bar
  info in F3; new quick actions.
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
