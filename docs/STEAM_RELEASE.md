# Road to Steam: checklist

Steam's rules and fees change, so check the current Steamworks documentation before each step.
This checklist is a starting point.

## Business setup
- [ ] Join **Steamworks** (partner.steamgames.com): identity, tax and bank info.
- [ ] Pay the **Steam Direct** fee for this app (US$100 per game at time of writing; refundable once the game earns enough).
- [ ] Note Steam's waiting periods. A new developer account waits before its first release, and the
      "Coming Soon" store page must be public for a while before launch. Check the current numbers in Steamworks.

## Store page (start early: wishlists matter)
- [ ] Capsule images in every required size, screenshots, a trailer, a short and a long description, tags
      ("Survivors-like", "Bullet Heaven", "Roguelite", "Western", "Zombies", "3D", "Action").
- [ ] Put the "Coming Soon" page up as early as possible to gather wishlists.
- [ ] Steam Next Fest: plan a **demo** for an upcoming fest.

## Technical integration (game side)
- [ ] Steamworks SDK for C# in Godot. Common options are GodotSteam (GDExtension, with community C# bindings),
      Steamworks.NET or Facepunch.Steamworks. Pick one and test it on the `preview` branch first.
- [ ] Achievements (first boss kill, survive till dawn, 1,000 kills, each weapon maxed…).
- [ ] Steam Cloud saves for meta-progression and settings.
- [ ] Optional: leaderboards (longest survival, most kills).
- [ ] Full gamepad support plus a Steam Deck pass (1280x800, readable text, no keyboard-only prompts).

## Export & upload
- [ ] Godot: **Project → Export**. Add Windows Desktop and Linux presets, and install the export templates for 4.7.2.
- [ ] Set the app icon, version number and window title in the export presets.
- [ ] Upload builds with **SteamPipe** (steamcmd + app/depot build scripts) and set a branch live in Steamworks.
- [ ] Submit the build and store page for Valve's review. Review takes a few days.

## Before launch
- [ ] Settings menu: volume, mouse sensitivity, fullscreen/resolution, V-Sync, damage numbers on/off.
- [ ] Performance target: 60 FPS with 300+ zombies on min-spec hardware and Steam Deck.
- [ ] Playtest builds with friends, or use a Steam Playtest app.
