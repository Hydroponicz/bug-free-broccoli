# Debug console

Press **F1** (or the **`** key under Esc) at any time: on the title screen, mid-run, in menus.
The game freezes while the console is open. Press F1, ` or Esc to close it.

| Key | What it does |
|---|---|
| **F1** / **`** | Open / close the console |
| **F3** | Toggle the stats overlay (FPS, frame time, draw calls, zombie count, position…) |
| **Tab** | Autocomplete commands **and** their arguments (weapon names, zombie types, stats…) |
| **Up / Down** | Scroll through commands you've typed before |
| **;** | Chain commands: `god; give all; maxweapons; spawn miner 30` |

The **Quick actions** buttons on the right run normal commands. Hover over a button to see its
command, and it's printed in the console when you click it, so you pick up the commands as you go.

## Commands

`<required>` arguments, `[optional]` arguments. Type `help <command>` in-game for details.

### General
| Command | What it does |
|---|---|
| `help [command]` | List everything, or explain one command |
| `clear` | Clear the console |
| `version` | Show game / Godot / .NET version and build type |
| `overlay [on\|off]` | Stats overlay (same as F3) |
| `list <weapons\|perks\|zombies\|stats\|wares\|crew\|towns\|cars>` | Show the ids you can use with other commands |

### Player
| Command | What it does |
|---|---|
| `god [on\|off]` | Invincibility |
| `heal [amount]` | Heal (full if no amount) |
| `damage <amount>` | Hurt yourself (test armor, the red flash, death) |
| `die` | Die now (test the game-over screen) |
| `level [count] [skip]` | Gain levels. `skip` = no reward picks |
| `xp <amount>` | Add experience |
| `set <stat> <value>` | Change any player stat: `set movespeed 15`, `set pickupradius 30`, `set damagemult 5` |
| `tp <x> <z>` | Teleport. `tp 0 0` = town centre; graveyards at `tp -45 -40` and `tp 50 45` |

### Weapons & perks
| Command | What it does |
|---|---|
| `give <weapon\|all>` | Give a weapon (or +1 level if owned): `revolver`, `scattergun`, `dynamite`, `lantern` |
| `weaponlevel <weapon> <level>` | Set a weapon to a level: `weaponlevel dynamite 6` |
| `maxweapons` | Max every weapon you own |
| `perk <perk\|all> [levels]` | Give perks: `perk tinstar 3`, `perk all 5` |
| `quickdraw [on\|off]` | Peacemaker draw / aim / fire / fan-the-hammer / holster-spin animation. `off` = gun stays in hand. Watch it with `timescale 0.2` |
| `camera [shoulder\|classic\|toggle\|swap\|distance <m>\|fov <deg>]` | Camera on stops: over-the-shoulder shooter view (default) or the classic high orbit; swap shoulders (Q in game), distance, field of view. Saved like Options |
| `firecone [degrees\|off]` | Guns only shoot zombies within this many degrees either side of where you face (default 50; `off` = all around). Dynamite and the Lantern ignore it |

### Zombies
| Command | What it does |
|---|---|
| `spawn <type> [count]` | `cowpoke`, `coyote`, `miner`, `undertaker`: `spawn coyote 50` |
| `horde` | Trigger the ring-of-zombies event |
| `killall` | Kill every zombie (drops loot) |
| `spawning [on\|off]` | Stop/start automatic spawning, so you can test in peace |
| `maxzombies <count>` | Change the zombie cap (stress test performance) |
| `paths [on\|off\|info]` | Zombie pathfinding (flow field). `off` = old walk-straight behaviour for comparison; `info` = grid stats and timings |
| `xray [on\|off\|labels]` | **See every zombie through walls**, colour-coded: cowpoke red, coyote orange, miner purple, Undertaker green, Doc's wagon cyan. `xray labels` adds a name + HP readout above each one |

### Trader & money
| Command | What it does |
|---|---|
| `money <amount>` | Add silver dollars (negative removes) |
| `trader now` | Doc's wagon drives in now |
| `trader here` | Doc appears already parked next to you |
| `trader leave` | Send him off |
| `trader` / `trader status` | Where he is, how long he stays, his stock, the visit schedule, rerolls used, and everything bought this run |
| `trader resetprices` | Forget this run's purchases: prices, per-visit limits and rerolls go back to normal |
| `shop` | Open Doc's shop instantly from anywhere (brings him in if needed) |
| `restock [item]` | Free re-roll of his stock (also refills rerolls), or put a specific item on the shelf, ignoring the one-per-visit limit (`restock rabbitfoot`) |

### Train & map (the journey)
| Command | What it does |
|---|---|
| `train [open\|title\|ledger\|info\|reset]` | Walk around the train (abandons a stop), back out to the title screen, open the ledger (map/cars/crew tabs), show resources/crew/bonuses/cleared towns, or wipe the save and start a new journey |
| `hub use <key>` | Talk to / use something on the train: `stoker`, a crew id, `gunrack`, `wanted`, `workbench`, `coal`, `logbook`, `armsbench`, `medicine`, `bar`, `piano` |
| `hub goto <car>` | Step into a car: `locomotive`, `tender`, `bunk`, `armory`, `infirmary`, `saloon` (if built) |
| `hub panel <map\|train\|crew>` | Open the map (Pete), workbench or Help Wanted panel directly |
| `hub steam` / `hub speed <m/s>` | Full steam ahead for a few seconds / set how fast the desert rolls by (default 14) |
| `loadout [weapon\|clear]` | Show or set the gun the rider starts stops with (the gun rack). `gatling` only works for Tiny |
| `res <coal\|silver\|salvage\|all> <amount>` | Add (or remove) train resources: `res all 500` |
| `hire <character\|all>` | Hire for free, ignoring locks and bunks: `drifter`, `cole`, `mercy`, `dolly`, `bill`, `sal`, `hattie`, `hank`, `tiny` |
| `rider <character>` | Who rides out on the next stop (on the train you become them) |
| `upgrade <car\|all> <level\|max>` | Set a train car's level: `locomotive`, `tender`, `bunk`, `armory`, `infirmary`, `saloon` |
| `travel <town>` | Move the train anywhere for free (see `list towns`) |
| `cleartown <town\|all>` | Mark towns cleared (unlocks their recruits) |
| `stop` | Stop the train here and start the fight now |
| `haul [coal] [salvage]` | On a stop: show or add to what you've picked up (banked only if you survive; `win` to test) |

### Run & world
| Command | What it does |
|---|---|
| `time <seconds\|mm:ss>` | Jump the run clock: difficulty, sky colour and boss timer follow (`time 14:30`) |
| `skip <seconds>` | Move the clock forward |
| `timescale <x>` | Slow motion (`0.25`) or fast forward (`3`) |
| `goto <building>` | Teleport to a building's door: `saloon`, `bank`, `generalstore`, `sheriff`, `undertaker`, `hotel` |
| `textures <on\|off>` | CC0 textures vs flat colours (restarts the run) |
| `magnet` | Pull all gold to you |
| `dmgnumbers [on\|off]` | Floating damage numbers (saved like Options) |
| `healthbars [hit\|always\|off\|cycle]` | Zombie health bars. `hit` (default) = show when damaged, fade 5 s after the last hit |
| `corpses [on\|off\|clear\|laydown\|life <s>\|max <n>\|info]` | Ragdoll corpses: toggle, sink them all, lay them all flat now, how long they linger (`life 0` = forever), how many stay. `info` also shows how many landed badly and were laid down automatically |
| `drop <nugget\|dollar\|whiskey\|horseshoe> [count]` | Drop pickups in a ring around you |
| `sound [list\|play <name>\|mute\|stats]` | Sound effects: list them all, play one (Tab-completes names), mute everything, or see how many played / were rate-limited |
| `ambience [on\|off]` | Night crickets + wind loop |
| `almanac` | Open the Almanac (everything in the game, with Test buttons) |
| `options [reset]` | Open the Options menu, or reset every option to its default |
| `start` | Start a run from the title screen |
| `win` | End the run as a victory |
| `restart` | Restart the run |
| `quit` | Quit the game |

## The Almanac (main menu / pause menu)

Lists every weapon (with what each level gives), perk, zombie, trader ware, pickup, event and
building, with a spinning 3D preview. When the debug console is available, each entry has
**Test it** buttons. They start a run (or go back to yours) and run the matching commands, e.g. "Spawn 10"
runs `spawn miner 10` and "Max it out" runs `give dynamite; weaponlevel dynamite 6`. Hover a
button to see its command. Weapons, perks, zombies and wares come from the same registries as
the console, so new ones show up automatically. Pickups, events and places are listed in
`scripts/UI/AlmanacMenu.cs` → `BuildEntries()`.

## Handy recipes

- **Test a weapon in peace:** `spawning off; killall; weaponlevel scattergun 6; spawn cowpoke 40`
- **Try a late-game build:** `god; time 12:00; give all; maxweapons; perk all 5`
- **Boss fight:** `spawning off; killall; spawn undertaker`
- **Test the trader:** `money 200; trader here` then walk up and press **E**, or just `money 200; shop`
- **Watch the pathfinding:** `xray; spawning off; goto saloon` then walk inside and `spawn cowpoke 30`: they come in through the door
- **Hunt for zombies stuck behind buildings:** `xray labels`
- **Watch the quick-draw:** `spawning off; give revolver; perk bandolier 2; spawn cowpoke 5; timescale 0.2`
- **Ragdoll pile-up:** `corpses life 0; corpses max 200; give all; maxweapons; horde`
- **Try a character:** `rider hattie; stop` (Hattie on a stop at the train's town)
- **Late-game train:** `res all 1000; hire all; upgrade all max; travel perdition; train`
- **Walk the whole train:** `hire all; upgrade all max; train`, then `hub goto saloon`, `hub use tiny`, `hub use piano`
- **Try Tiny and his Gatling:** `rider tiny; stop` (or in a quick run: `give gatling; spawn cowpoke 40`)
- **Gatling spin-up:** `spawning off; give gatling; spawn cowpoke 20; timescale 0.3`
- **Title screen:** `train title` (the train you've built rolls past behind the menu)
- **Test the haul screen:** `stop`, then `haul 20 10; win`
- **Sound check:** `sound list`, then `sound play explosion`, `sound play boss_roar`... and `sound stats` during a big fight
- **Health bars:** `healthbars always` to see every bar; `healthbars hit` for the normal fade-after-5-s
- **Performance test:** `god; maxzombies 600; spawn cowpoke 500` then press **F3**

## When is it available?

- Always when you play from the Godot editor (F5) and in **debug** exports.
- In **release** exports (what goes on Steam) it's off, unless the game is launched with
  `-- --debug-console`. Players can't cheat by accident, but you can still debug a release build.

## For developers: adding commands

All commands are in `scripts/Debug/DebugCommands.cs`. Each one is a single `c.Add(new DebugCommand { … })` block.
Weapons, perks, zombie types and player stats are read from their registries, so new ones show up in
`give`, `perk`, `spawn`, `set` and Tab-completion automatically. **Every new feature should get its
own commands (and a quick-action button if it's useful) plus a line in this file.**
