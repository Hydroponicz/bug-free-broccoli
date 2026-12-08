# Gravedust Gulch

*A Wild West survivors-like where the dead won't stay buried.*

You're a lone gunslinger in a frontier town on the worst night of the year. Zombie cowpokes,
rotting coyotes and hulking zombie miners claw their way out of the graveyards. Your guns fire
on their own. You keep moving, scoop up gold nuggets, level up, build your loadout, and try to
**survive till dawn** (15 minutes).

Engine: **Godot 4.7.2 (.NET / C#)**. Target platform: **Steam** (Windows first, Linux/Steam Deck next).

## Opening the project

1. Install the **.NET 8 SDK** (Godot's C# support needs it).
2. Open the **.NET** build of Godot 4.7.2, click **Import**, and pick `project.godot` in this folder.
3. Press **F5** to play. The first launch compiles the C# code, so it takes a few seconds.

All art is placeholder geometry built in code, so you don't need to import any assets.

## Controls

| Action | Keyboard / Mouse | Gamepad |
|---|---|---|
| Move | WASD / arrow keys | Left stick |
| Look | Mouse | Right stick |
| Jump | Space | A |
| Trade with Doc (when near his wagon) | E | X |
| Pause | Esc / P | Start |
| Pick level-up reward | 1 / 2 / 3 or click | D-pad + A |
| Debug console / stats overlay | F1 or ` / F3 | (not available) |

## What's in the game so far

- **Weapons** (auto-fire, 6 levels each): Peacemaker revolver, Scattergun, Dynamite, Preacher's Lantern (holy aura).
- **Zombies**: Zombie Cowpoke, Rotting Coyote (fast), Zombie Miner (tank), and **The Undertaker** boss every 4 minutes.
- **Events**: a ring-shaped horde rises around you every minute.
- **Perks**: Thick Duster, Silver Spurs, Steady Hand, Quick Draw, Black Powder, Bandolier, Prospector's Pan, Snake Oil, Tin Star, Farmer's Almanac.
- **Pickups**: gold nuggets (XP), silver dollars (money), whiskey (heal), lucky horseshoe (pulls in all gold and silver).
- **Doc Pettigrew's Miracle Tonics**: a snake-oil salesman rolls in with his barred stagecoach at 3:00, 6:00 and 9:00.
  Walk up and press **E** to buy tonics with silver dollars (the game pauses while you shop). He leaves after 60 seconds.
- **Night to dawn**: the sky and sun shift from midnight to sunrise over the run.
- **The Iron Hearse**: a train journey across a map of 9 towns. Spend coal to ride the rails, stop the train to fight
  for coal, salvage and silver, upgrade your train's cars and hire a crew of 9 characters (including Tiny Tubbs and his Gatling gun) (each with a starting weapon,
  a bonus when they ride out, and a passive when they stay aboard). Progress is saved.
  Between stops you **walk around inside the train**: talk to your crew, pick your gun at the gun rack, upgrade cars at
  the workbench, and tell Smokestack Pete where to go. The main menu is the train itself, rolling through the desert.
- **Town**: six enterable buildings with furnished interiors. Zombies path around them and come in through the doors.
- **Zombie health bars** (shown when hurt), **ragdoll corpses** that linger, and the Peacemaker **quick-draw** animation.
- **Main menu** with the **Almanac** (browse everything in the game, with 3D previews and test buttons) and **Options** (saved).
- HUD, level-up, pause and game-over screens. The game auto-pauses when the window loses focus.
- **Sound**: CC0 sound effects from Freesound and a night ambience, with separate volume sliders.
- Textures (Poly Haven) and sounds (Freesound) are CC0, free for commercial use: see `assets/LICENSES.md`.

## Project layout

```
scenes/Main.tscn          Entry scene (one node; everything else is built in code)
scripts/Core/             Main game loop + state machine, input, art helpers, effects
scripts/World/            Arena: town, graveyards, props, lighting, day/night
scripts/Player/           Player controller, camera, stats
scripts/Enemies/          Zombie types, zombie logic, manager (spatial grid), spawner, flow-field pathfinding, health bars, ragdoll corpses
scripts/Weapons/          Weapon base class + each weapon and projectile
scripts/Pickups/          XP nuggets and other drops
scripts/Upgrades/         Level-up choices (weapons + perks)
scripts/Trader/           Doc Pettigrew's stagecoach, visit schedule and wares
scripts/UI/               HUD, main menu, Options, Almanac (3D previews), shop
shaders/                  Health bar shader
scripts/Campaign/         Train journey: characters, towns + tracks, train cars, save/rules
scripts/Hub/              The walkable train (title screen + hub): cars, scenery, crew, things to use
scripts/Debug/            Debug console + all debug commands (update with every feature!)
docs/                     Branch workflow, Steam release checklist, roadmap
```

**Adding content**
- New weapon: subclass `Weapon`, then add one line to `UpgradeDatabase.WeaponFactories`.
- New perk: add one line to `UpgradeDatabase.Passives`.
- New zombie: add an `EnemyDef` in `EnemyDef.cs`, list it in `EnemyDef.All` and use it in `Spawner.PickType`.
- New item for Doc's shop: add one `Ware` to `TraderStock.Catalogue`.

## Debug console

Press **F1** (or **`**) in-game for the debug console, and **F3** for a stats overlay. There's god mode,
spawning any zombie, giving weapons and perks, jumping the clock, slow motion, and more.
It has Tab autocomplete and one-click quick actions. Full guide: [docs/DEBUG.md](docs/DEBUG.md).

## Quick automated check

You can run the game hands-free. It auto-starts a run, picks upgrades, runs at 4x speed and prints stats:

```
Godot_v4.7.2-stable_mono_win64.exe --path . -- --smoke-test
```

## Branches

See [docs/BRANCHES.md](docs/BRANCHES.md). In short: **new and untested work goes to `preview`**,
and it only gets merged into the main branch after you've played it and it works.
