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
- **The Iron Hearse (train journey):** a world map of 9 towns joined by railroad tracks. Riding a track costs coal.
  At any town you can **stop the train and fight**: survive till dawn (6-15 min, danger 1-5) to bring back coal,
  salvage and silver; die or abandon and the haul is lost. Zombies on stops drop coal lumps and salvage crates.
  - **Train cars** to build and upgrade with silver + salvage: Locomotive (cheaper travel), Coal Tender (holds more
    coal), Bunk Car (more crew), Armory (+damage), Infirmary (+health), Saloon Car (+silver).
  - **Crew:** 8 characters, each with their own look, starting weapon and bonus when they ride out, plus a passive
    for the rider when they stay on the train (e.g. Old Cole cuts coal use, Sister Mercy gives regen). Most are
    met by clearing a town, then hired with silver.
  - Saved to `user://campaign.cfg`. The main menu has Continue / New Journey; the old mode is "Quick Run".
- **Walk around the train:** the main menu is now your own train rolling through the desert at sunset (the cars you've
  built, smoke, spinning wheels, scenery sliding past). Board it and the camera swoops inside into a cutaway view.
  - Walk between the cars (WASD) as whoever rides out next, and press **E** to use things: talk to **Smokestack Pete**
    at the firebox for the map, travel and stopping the train; the **workbench** in the tender to upgrade cars; the
    **Help Wanted board** to hire; the **gun rack** to pick your starting gun (new: loadouts); plus the logbook, coal heap,
    weapons bench, medicine cabinet, bar and piano for a look at how things stand.
  - Your **crew hang around** in their favourite cars with flavor lines. Talk to them to send them out on the next
    stop instead (you swap places), hear what they're good for, or let them go.
  - Esc opens the train's menu (the full ledger with map/cars/crew tabs, Almanac, Options, Main Menu).
- **Third-person shooter camera on stops:** the camera now sits close behind your shoulder (Q / right-stick click
  swaps shoulders) and you can look up and down freely. While you move, your gunslinger faces where the camera looks
  (strafing and backpedalling), and still turns toward whatever the guns are shooting. Walls pull the camera in.
  Options > Camera: style (over the shoulder / classic high orbit), left shoulder, distance and field of view.
- **Guns fire where you face:** the Peacemaker, Scattergun and Gatling only shoot zombies within 50 degrees either side of
  the way you're facing (where the camera looks over the shoulder; the way you last walked with the classic camera).
  Zombies behind you have to be turned to face. Thrown Dynamite and the Preacher's Lantern still work all around you.
- **Corpses always end up lying down:** a corpse is only frozen once it's lying on the ground. One that comes to rest
  standing up (or leaning on a wall) gets pushed over, and after 3.5 s anything still upright or in the air is laid flat
  on the ground. Corpses no longer pile on each other (which left bodies floating when the one underneath sank), and the
  zombies' glowing eyes go dark when they die, so the dead are easy to tell from the living.
- **Tiny Tubbs (new crew):** a big, stout gunner who deserted Fort Perdition with its **Gatling gun**. +40 max health,
  +1 armor, slower. On the train he cooks (+15 max health, +0.3 regen for the rider).
- **Gatling Gun (new weapon):** Tiny's signature gun. Spins up, then hoses lead at the nearest zombie; spins down when
  there's nothing to shoot. Signature guns never show up in level-ups for other characters.
  - Almanac has new Crew, Towns and Train tabs.
- **Doc's prices fight back:** every tonic gets 60% pricier each time you buy it (for the whole run). Lucky Rabbit's
  Foot, Gunsmith's Tonic and Elixir of Vigor are one per visit, the rest two per visit, and rerolls can't bring them back.
  Rerolls are limited to 2 per visit and cost $10 then $20.
- **Peacemaker toned down:** 7 damage (+2.5 per level, was 10 +4), fires every 1.0 s (0.85 s from level 4), pierces
  at most 2, range 20 m.
- **Debug:** `train`, `res`, `hire`, `rider`, `upgrade`, `travel`, `cleartown`, `stop`, `haul`, `list crew/towns/cars`,
  new quick actions; `trader resetprices`, purchases and rerolls in `trader status`, `sound`, `ambience`, `healthbars`, `corpses`, `drop`, `quickdraw`, `almanac`, `options`, `paths`, `goto`, `textures`; corpse/health-bar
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
