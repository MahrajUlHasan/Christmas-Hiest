# Christmas Heist — Design Doc v2 (2D arena)

**Date:** 2026-12-08 · **Team:** Amir, Hasan · **Supersedes:** `2026-12-08-christmas-heist-design.md`
**Contract:** `shared/protocol.md` (v2)

## What changed from v1

v1 was a tap-STEAL / tap-DEFEND game with no characters. v2 is a real game:

- **2D top-down arena** rendered in Unity on the big screen. Every player has a
  character on the map, moved from their phone.
- **Hold the gift.** The gift box is the flag. When the timer ends, the team whose
  member is carrying the gift wins.
- **Steal by touch.** Run into the carrier and the gift is yours.
- **Items** spawn on the map. Pick them up, use them to keep the gift or take it.
- **Multiple maps** with obstacles, chokepoints and high ground.
- **Teams of max 5.**
- **Unity runs the simulation.** The Node server is the lobby, the phone page host
  and a relay. This flips v1's "server is the brain" rule, see Architecture.

## Pillars

1. **Readable on a wall.** 20–30 characters on one screen. Team color on
   everything, a big glowing gift, a huge timer. Anyone walking past knows who is
   winning.
2. **Join in under a minute.** Scan QR, type name, tap a team. No app, no account.
3. **Chaos, not skill.** Items are strong and silly. Comebacks happen in the last
   10 seconds. No team can lock in a win early.
4. **Heavy Christmas.** Gift boxes, candy canes, snowballs, eggnog, coal, tinsel,
   elves, reindeer. Every item, map and effect is themed. Phones show the same
   sprites the big screen does.

## Architecture

```
Phones (browser)  ──WS──▶  server/ (Node)  ──WS──▶  Unity (My project)
  joystick+buttons          lobby, teams,              simulation, rules,
  item HUD, status          relay, static files        big-screen render
                  ◀──WS──                  ◀──WS──
  private player_state      fan-out                    game events + per-player
  + game events                                        state
```

- **Phones** send `input` frames (joystick + buttons) ~15/s. They never compute
  game logic. They render their own `player_state` (item held, carrying, stun) and
  global events (timer, holder, game over).
- **server/** owns the lobby: names, teams (cap 5), phases `lobby → playing → over`.
  During `playing` it forwards every `input` to Unity tagged with the player name,
  and routes Unity's messages: `to: "<name>"` → that phone, otherwise everyone.
  It never simulates. If Unity disconnects mid-match, server tells phones
  `waiting_for_screen`.
- **Unity** is authoritative for everything on the map: positions, collisions,
  steals, items, timer, win. It connects as `role=game`, receives `match_start`
  with the roster and map, spawns characters, and emits events as they happen.
- **shared/protocol.md** is the contract, including the **item catalog** and
  **map list** so phone and screen agree on ids, names, descriptions and sprites.

Why Unity simulates: a top-down arena needs collision with obstacles, ramps,
projectiles and zones. Unity has tilemaps and 2D physics for free. Re-implementing
that in Node and keeping two copies of every map in sync is the worst of both.

## Game loop

```
LOBBY ──host_start──▶ COUNTDOWN (3 s) ──▶ PLAYING (timer) ──▶ OVER ──host_reset──▶ LOBBY
                                               ▲   │
                                               └───┘ steals, items, pickups
```

### Lobby
- Screen: QR + URL, map preview, roster grouped by team, "waiting for host".
- Phone: name → pick team (or create, max 5 members, server enforces) → lobby
  shows your team, teammates, and the selected map card.
- Host (`/host` page): sees roster, picks a **map** from the list Unity reported,
  sets **duration** (default 4 min), taps **Start**.

### Countdown
- Unity spawns every player at their team's spawn zone, gift on the center
  pedestal. 3-2-1 on screen and phones. Inputs ignored.

### Playing
- Timer counts down on screen and phones (Unity ticks `timer` 1/s).
- Players move, dash, pick up items, use items, steal, pass.
- Items spawn at the map's item spawn points on a schedule (see Items).
- Screen HUD: timer, current holder team (big banner), hold-time bar per team
  (drama only, not scoring), last 3 events in a ticker ("Hasan stole the gift!",
  "Amir got snowballed").
- **Final 30 s:** screen edge pulses red/green, music speeds up (if audio), carrier
  gets a bigger beacon.

### Over
- Winner = team of the carrier when `timer` hits 0. If gift is on the ground at 0,
  the game enters **overtime**: first team to pick it up wins. (Avoids a draw; v1's
  "The Gift Remains Unstolen" is kept only if nobody touches it within 30 s.)
- Screen: winner banner, confetti, MVP (most hold time and most steals),
  final hold-time bars. Phones: win/lose screen with your personal stats.
- Host taps **Reset** → lobby, teams kept, items/holder cleared. Players stay.

## Player

- Top-down character, circular collider, 8-direction movement from joystick.
- **Base speed** 6 u/s. **Carrier speed** 5 u/s (the gift is heavy and it shows).
- **Dash**: short burst (2.5 u in 0.2 s), 3 s cooldown. If a dash hits a player:
  - hit the **enemy carrier** → steal (same as touch).
  - hit any other player → **shove**: knocked back 2 u, no stun. Use it to clear
    blockers or knock enemies off ramps.
- **Stunned**: can't move or act, character wobbles with stars. Stun durations are
  item-specific (1–2 s).
- **Carrying**: gift sprite bobs above head, team-colored beacon ring under feet,
  trail of sparkles. Visible from across the room.
- No deaths, no respawns. Players only ever get stunned, slowed, pulled, pushed.

### Phone controls (game screen)

```
┌───────────────────────────────┐
│ 3:42        🎁 TEAM RED HOLDS │  ← timer, holder banner (team color)
│ You: Hasan · Team Green       │
├───────────────────────────────┤
│                               │
│   ( joystick )   [ DASH ]     │
│                  [ ITEM ]     │  ← shows item sprite, name, 1-line desc; grey if empty
│                  [ PASS ]     │  ← only visible while carrying
│                               │
├───────────────────────────────┤
│ status: STUNNED 1.2s / SLOWED / SHIELDED / cooldown bars │
└───────────────────────────────┘
```

- Joystick: left half of screen, floating origin. Sends `move {x,y}` normalized.
- **DASH**: `dash`. Shows cooldown sweep.
- **ITEM**: `use_item`. Sprite + name + description from the item catalog. Some
  items aim in the joystick direction, the phone shows "aim with joystick" hint.
- **PASS**: `pass`. Throws the gift ~4 u in joystick direction (see Gift).
- Haptics (`navigator.vibrate`) on: got stolen from, stole, picked up item, stunned.
- Phone also shows a mini "who holds it" row and the timer, so people watching
  their hands still know the state.

## Gift (the flag)

- Starts on the **center pedestal** at match start. Neutral.
- **Pick up**: any player touches a neutral gift → they carry it. `holder_change`.
- **Steal**: a player from another team touches the carrier (body or dash) while
  the carrier is **not in grace** and **not shielded** → gift transfers.
  - Old carrier: knocked back 2 u, stunned 1 s.
  - New carrier: **grace 2 s** (can't be stolen from, golden shimmer). Prevents
    instant ping-pong, keeps steals readable on screen.
  - Teammates touching the carrier do nothing (body-blocking is a strategy).
- **Pass**: carrier taps PASS → gift flies 4 u in joystick direction, in the air
  0.4 s, lands as neutral where it stops. Anyone can pick it up, including enemies.
  Risky, dramatic, and the only way a team can relocate the gift fast. The thrower
  can't pick it back up for 1 s (no self-pass spam).
- **Dropped**: when a carrier is stunned by a **Snowball** or frozen by a
  **Mistletoe Trap**, they **drop** the gift 1 u in front of them (neutral). Stuns
  from steals don't cause drops (the gift already moved).
- **Elevation**: gift carried onto high ground stays with the carrier. If a gift
  lands on high ground from a pass, it's reachable only via ramps.

## High ground and obstacles

- Maps have two elevation levels: **ground (0)** and **high (1)**.
- Players on different levels **do not collide or interact**. You can't be stolen
  from by someone below you, and can't hit them with items (except Snowball, which
  can be thrown down but not up).
- **Ramps** connect levels. They are the only way up. 1–2 ramps per high area:
  defensible chokepoints.
- **Edges**: you can walk off high ground to drop down anywhere along the edge
  (0.3 s fall, brief landing recovery 0.3 s). Escape routes exist, but they cost time.
- **Obstacles**: walls, tables, trees, chimneys block movement and projectiles.
- **Zones**: ice (slide, low control), conveyor (pushes in a direction), snow drift
  (slow 30%). Zones are per map.

## Items

Rules:
- Spawn points are fixed per map. Every **12 s** one random empty spawn point gets
  a random item (weighted by rarity). Max **6** items on the map at once.
- Walk over an item to pick it up. **One slot.** Walking over an item while holding
  one does nothing (deliberate: choosing to use your item frees the slot).
- Using an item is instant; aimed items use the current joystick direction (if the
  stick is centered, the character's facing direction).
- Each item has an `id` used in the protocol, a `name`, a one-line `desc` and a
  `sprite` filename. Phone and screen both ship the sprites. Catalog is in
  `shared/protocol.md` and is the single source of truth.

| id | Item | Rarity | What it does | Role |
|---|---|---|---|---|
| `candy_cane` | Candy Cane Hook | common | Aimed. Hooks the first enemy within 5 u and yanks them to you. If it's the carrier, they arrive in touch range → steal unless they're in grace/shielded. | Offense |
| `snowball` | Snowball | common | Aimed projectile, range 8 u, speed 14 u/s. Hit: stun 1.5 s. A stunned **carrier drops the gift**. Can be thrown from high ground to low, not up. | Offense |
| `eggnog` | Eggnog | common | +50% speed for 4 s. Carrier with eggnog moves at full base speed +25%. | Either |
| `ice_patch` | Ice Patch | common | Drops a 3 u ice puddle under you for 8 s. Enemies on it slide with ~no steering. Your team walks normally. | Defense |
| `tinsel_shield` | Tinsel Shield | uncommon | 6 s shield. The next steal/hook/snowball that would hit you is blocked and the attacker is knocked back 2 u. Shield breaks on block. | Defense |
| `mistletoe_trap` | Mistletoe Trap | uncommon | Place a trap under you (arms after 0.5 s, lasts 20 s, visible only as a small sprig). First enemy to step on it is frozen 2 s. A frozen **carrier drops the gift**. | Defense |
| `coal` | Lump of Coal | uncommon | Aimed throw, range 6 u. Hit: target's joystick is **reversed** for 3 s ("naughty"). Phone shows a coal overlay. | Offense |
| `reindeer_bell` | Reindeer Bell | rare | Your whole team gets +30% speed for 5 s. Jingle plays. | Team |
| `santa_sack` | Santa's Sack | rare | Carrier only (grey otherwise). Hide the gift in the sack for 3 s: you can't be stolen from, but you move at 3 u/s and glow red. Tactical "run out the clock" for the last seconds. | Defense |

Rarity weights: common 60%, uncommon 30%, rare 10%.

Balance intent: offense items get the gift moving; defense items buy seconds, not
immunity. Nothing lasts longer than 8 s. `santa_sack` is the only "lock-in" and it
cripples your speed so a team can still body-block and wait it out.

## Maps

Each map: tilemap with walls, two elevation layers, ramps, zones, 4–6 team spawn
zones at the perimeter, center pedestal, 10–12 item spawn points.

**Scale.** 1 unit = 1 tile = 16 px. Maps are **60×34 tiles** (960×544 px at 1x),
shown at exactly **2x on a 1080p screen** (1920×1088, 8 px cropped) so pixels stay
crisp. Characters are 16×32 px (32×64 on screen), readable from across a room.
A 60×34 floor gives 30 players ~68 tiles each; the mock in
`My project/ArtSource/out/map-workshop-mock.png` shows 29 players on it.
For a 4K screen use 4x. Do not shrink the pixel size; grow the map if more
room is needed. Maps are built in Unity; Unity reports the list
to the server on connect so the host page never hardcodes it.

| id | Map | Theme | Signature |
|---|---|---|---|
| `workshop` | Santa's Workshop | Indoors, warm lights, wrapping tables | Two **conveyor belts** crossing the middle push players sideways. Worktables as obstacles. One raised **mezzanine** with two ramps overlooking the center. |
| `frozen_pond` | Frozen Pond | Outdoors, night, snowfall | Open center is **ice** (everyone slides). Four **snow forts** (high ground) at the corners, one ramp each. Snow drifts slow the perimeter. |
| `rooftops` | Rooftops | Night, city lights, chimneys | Almost all high ground: a ring of **rooftops** connected by narrow planks, chimneys as blockers. Center pedestal is on the tallest roof with one ramp from each side. Falling off = long walk back. |

Host picks the map in the lobby. Later: random, or vote.

## Visuals (Unity, 2D)

- Pixel-art or flat vector, 32 px/unit, orthographic camera framing the whole map.
- Characters: one base elf/snowman body, tinted team color, name label above.
  Carrier: gift above head + beacon ring + sparkle trail.
- Gift: red box, gold ribbon, slow bob, glow. Golden shimmer in grace, red glow in
  sack, blue frost when a carrier is frozen.
- Status icons above heads: stars (stun), snowflake (frozen), coal (reversed),
  tinsel ring (shield), bell (team speed).
- HUD: timer top-center, holder banner below it, team hold-time bars left, event
  ticker right, QR in a corner during lobby only.
- Effects: screen flash on steal, confetti on win, snow particles always.

## Work split

| Owner | Owns | Never touches |
|---|---|---|
| **Amir** | `server/`, `phone/` (incl. `phone/sprites/`), `README.md` | `My project/**` |
| **Hasan** | `My project/**`, `README-unity.md` | `server/`, `phone/` |
| **Both** | `shared/protocol.md`, `shared/items.json`, `shared/maps.json` | |

`shared/items.json` and `shared/maps.json` are the machine-readable catalogs
(same data as the tables above). Phone reads them for the ITEM button and the
lobby map card. Unity reads them to validate its own ids at startup. Sprite
files themselves are duplicated (phone needs PNGs in `phone/sprites/`, Unity
needs them in `Assets/`), but the names match the `sprite` field.

## Milestones

- **M1** — this doc + `protocol.md` v2 + `items.json` + `maps.json` agreed.
- **M2 (Amir)** — server lobby with team cap and map selection, relay with
  `to:` routing, phone game screen (joystick, buttons, item HUD, statuses),
  `server/test/simulate.js` fakes Unity and 10 phones.
- **M3 (Hasan)** — Unity: `HeistClient` (WS `role=game`), one map (`workshop`),
  movement, dash, gift pickup/steal/pass, timer, game over. Then items, then the
  other two maps.
- **M4** — integration on LAN with real phones. Tune every number in this doc.
- **M5** — polish: MVP screen, event ticker, haptics, music, map vote.

## Tuning knobs (defaults above, change in M4)

Map 60×34 tiles · match 4 min · base speed 6 · carrier speed 5 · dash 2.5 u / 3 s cd · grace 2 s ·
steal stun 1 s · pass 4 u · item spawn 12 s / max 6 · overtime 30 s · team cap 5.
