# ArtSource

Pixel-art style sheet for Christmas Heist, generated in code with the
[codixel](https://github.com/mankidev/codixel) core (`~/.config/devin/skills/codixel/core/pixel.js`).

- `palette.js` — master palette, team ramps, players, items, status icons, world blocks.
- `out/style-sheet.png` — everything on one sheet (look here first).
- `out/*.png` — individual 1x assets: `item_<id>.png` (ids match `shared/items.json`),
  `tile_*.png`, `icon_*.png`, `player_t1..t6[_carrier].png`.
- `out/palette.json` — the hex ramps, for phone CSS and Unity.

Regenerate: `cd "My project/ArtSource" && node palette.js`

Palette inspired by Lospec palettes ST 24 Christmas, Christmas 23 and Gingerbread Joy.
Style reference: 16x16 top-down 3/4 Christmas tilesets on itch.io (Kenmi, Willosuna, bubbabba).
