# Christmas Heist — Unity side (Hasan)

Unity 6000.6.12f1, URP 2D, 16 px tiles, maps 60×34 tiles shown at 2× on 1080p.

## Run it
1. Start Amir's server: `cd server && npm install && npm start` (port 3000).
2. Open `My project` in Unity, open `Assets/Scenes/Lobby.unity`, press Play.
   The screen creates a room, shows the 4-letter code, join URL and QR.
3. Phones scan the QR. The laptop is the host: **Enter** starts, **←/→** picks the map, **↑/↓** sets the duration, **R** resets.
   A phone can host instead via the `/host?room=CODE` link printed on the screen.
- To join an existing room instead, set `roomCode` on the `Bootstrap` object before Play.
- No server? Open a map scene, add an empty object with `DebugMatch`, press Play: 25 bots play a full match. WASD/Space/E/Q control player 1.

## Pipeline (menu `Heist`)
- `ArtSource/palette.js`, `characters.js` (Node, codixel core) → sprites in `Assets/Sprites`. `maps.py` → `Assets/Maps/*.map.txt`.
- `Build Character Sheets` slices `player_tN.png` into `Resources/Sheets/tN.asset`.
- `1. Setup Project` layers, physics matrix, 2D renderer, Y-sorting. `2. Build Player Prefab` → `Resources/Player.prefab`.
- `3. Build All Maps` turns every `Assets/Maps/*.map.txt` into a scene (tilemaps, colliders, zones, props, shadows, spawns).
- `4. Build Item Catalog` from `shared/items.json`. `5. Build Lobby Scene`.

## Code map (`Assets/Scripts`)
- `Game/` rules: `MatchManager` (phases, timer, steal/pickup/pass/drop, win), `PlayerController` (move, dash, statuses, elevation),
  `Items*`/`ItemEffects`, `Zone`/`ElevationLayers`, `GameUI` (HUD + splash), `AudioManager`, `Fx`, `DebugMatch`/`Bot`.
- `Net/` `HeistClient` (WebSocket role=game, room, map_list, match_start → spawn, player_input → controllers, player_state/events out), `LobbyUI`, `Json`.
- `Editor/` the build tools above.

Audio is CC0 (see `ArtSource/audio/CREDITS.md`). Test driver for the server: `node ArtSource/e2e-phones.js <ROOM> 9 60`.
