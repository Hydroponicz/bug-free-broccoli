# Gravedust Gulch: project rules

Godot 4.7.2 (.NET / C#) Western zombie survivors-like, aimed at a Steam release. The owner uses GitHub Desktop.

## Branches
- Untested features and files go on the **`preview`** branch. Only merge to the stable branch after the owner has play-tested.

## Debug console (required for every feature)
- Whenever you add or change a feature (weapon, perk, zombie, pickup, event, system, setting, …),
  **update the debug console** in `scripts/Debug/DebugCommands.cs`: add or adjust commands (with Tab
  suggestions), add a quick-action button if it's handy, and update `docs/DEBUG.md`.
- Weapons (`UpgradeDatabase.WeaponFactories`), perks (`UpgradeDatabase.Passives`), zombies (`EnemyDef.All`)
  `PlayerStats` fields, trader wares (`TraderStock.Catalogue`), crew (`CharacterDef.All`), towns (`TownDef.All` + `TownDef.Tracks`)
  and train cars (`TrainCarDef.All`) are picked up automatically. Give new entries a short lowercase `Key`/`Id`.

## Train journey (campaign)
- `scripts/Campaign/`: `Campaign.cs` holds the saved state (`user://campaign.cfg`) and all the rules (travel, hiring,
  upgrades, loadout, run bonuses, haul). Main reloads the scene between the train and a stop (`Main.Boot`).
- The title screen and the hub are the same walkable train: `scripts/Hub/TrainWorld.cs` (built by `TrainInterior.cs`,
  scenery in `Scenery.cs`). Things you can use are `Interactable`s; conversations are `Dialogue` pages shown by
  `scripts/UI/DialogueBox.cs`. The map / workbench / Help Wanted panels are `scripts/UI/TrainHub.cs` (+ `MapView.cs`).
- New crew need `Lines` (flavor) and a `HangOut` car. A new car needs a room in `TrainInterior.PassengerCar` (spots for
  crew, stations to use).

## Menus
- Player options live in `scripts/Core/Settings.cs` (saved to `user://settings.cfg`) with a row in `scripts/UI/OptionsMenu.cs`.
- The Almanac (`scripts/UI/AlmanacMenu.cs`) reads the same registries as the console. Hand-listed pickups, events and places go in `BuildEntries()`.
  Give new weapons a `Preview` builder in `UpgradeDatabase.WeaponFactories` and new zombies a `Description`.

## Audio
- Every sound is registered in `Sfx.Catalog` (`scripts/Core/Sfx.cs`); files go in `assets/sounds/` as `.ogg`.
- Only use CC0 (or similarly unconditional) sounds, and add a row to `assets/LICENSES.md`.

## Code conventions
- All gameplay is built in code from `scenes/Main.tscn` → `scripts/Core/Main.cs`. Placeholder art comes from `Art.cs`.
- Keep one Godot class per file, named after the file.
- Check with `dotnet build` (must have 0 errors and 0 warnings). For a hands-free run, use `-- --smoke-test`.
