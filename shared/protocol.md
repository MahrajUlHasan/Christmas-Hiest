# Christmas Heist — Protocol (contract v3)

Shared between Amir's side (`server/`, `phone/`) and Hasan's side (`My project/`).
**Changing this file requires both owners.** Design: `docs/superpowers/specs/2026-12-08-christmas-heist-design-v2.md`.

## Changes from v1/v2

v2 (Amir) added **rooms** for public hosting; v3 keeps rooms and adds the
2D arena game below.

- Unity now **simulates the game**. The server is lobby + relay. v1's `steal`/
  `defend`/`steal_attempt`/`defend_window`/`cooldown`/`steal_result` messages are
  **removed**.
- New roles: Unity connects as `role=game` (was `viewer`). Host page stays `role=host`.
- New phone → Unity input stream (`input`, `dash`, `use_item`, `pass`).
- New Unity → phone state (`player_state`) and events (`event`).
- Teams cap at **5** members (server enforces).
- Map selection (`map_list`, `host_select_map`).
- Item and map catalogs live in `shared/items.json` and `shared/maps.json`.

## Rooms

The server hosts many independent rooms (one per party). A room is identified
by a 4-letter uppercase code, e.g. `XMAS`.

- `POST /rooms` → `{"code": "XMAS"}` — create a room (the big screen / host page does this).
- `GET /rooms/<code>` → `{"ok": true}` or 404 — join screen validates a code before connecting.

Unknown/missing room code → server sends `{"type":"error","code":"no_such_room"}` and
closes the socket. **All state below is scoped to one room.**

## Connections

| Role | URL | Who |
|---|---|---|
| player | `ws[s]://<host>:<port>/ws?role=player&room=CODE` | phone browser |
| host | `ws[s]://<host>:<port>/ws?role=host&room=CODE` | `/host` page (may also be the Unity machine's browser) |
| game | `ws[s]://<host>:<port>/ws?role=game&room=CODE` | Unity (exactly one per room; a new one replaces the old) |

Unity gets the room code from the host page (shown on screen) or a launch arg;
for the LAN-only single-laptop setup the host page creates the room and Unity
joins it.

All messages are JSON text frames `{"type": "...", ...}`. Times are **server-relative
milliseconds** unless noted: Unity sends `serverNowMs` with any message carrying a
deadline, phones compute offsets from that. Positions are map units (float).
Player identity is the `name` string (unique per night, see `hello`).

## Phases

`lobby` → `countdown` → `playing` → `over` → (host_reset) → `lobby`

Server owns `lobby`, `over`→`lobby`. Unity owns `countdown`, `playing`, `over`
transitions and reports them with `phase`. If Unity disconnects during
`countdown`/`playing`, server broadcasts `phase {phase:"paused", reason:"no_screen"}`
and resumes when Unity reconnects and sends `phase` again.

---

## Phone (player) → server

| type | fields | meaning |
|---|---|---|
| `hello` | `name` | Identify. Same name reconnects into the same slot (including mid-match). |
| `create_team` | `name` | Create a team and join it. Error `team_exists`, `team_full` n/a, `lobby_closed`. |
| `join_team` | `teamId` | Join team. Error `no_such_team`, `team_full` (5), `lobby_closed`. |
| `leave_team` | — | Back to no team (lobby only). |
| `input` | `move:{x,y}`, `seq` | Joystick, normalized (length ≤ 1). Send at **15 Hz** while in `playing`, and once with `{0,0}` when released. `seq` is a monotonically increasing int. |
| `dash` | — | Dash in current move direction (or facing). |
| `use_item` | — | Use held item. Aimed items use `move` direction (or facing if centered). |
| `pass` | — | Carrier only: throw the gift in `move` direction. |

Server forwards `input`/`dash`/`use_item`/`pass` to Unity **only** in `playing`,
wrapped as `player_input` (below). Anything else is dropped silently.

## Host → server

| type | fields | meaning |
|---|---|---|
| `host_select_map` | `mapId` | Lobby only. Must be an id from `map_list`. Broadcasts `lobby_state`. |
| `host_start` | `durationSec` (default 240) | Lobby only, needs ≥ 2 players in ≥ 2 teams and Unity connected. Server sends `match_start` to Unity. |
| `host_reset` | — | Any phase. Server sends `reset` to Unity, clears holder/items, keeps players and teams, phase → `lobby`. |
| `host_kick` | `name` | Remove a player (idle/duplicate). Their socket gets `error kicked` and is closed. |

---

## Server → Unity (game)

| type | fields | meaning |
|---|---|---|
| `welcome` | `phase`, `players`, `teams`, `mapId` | On connect. If `phase` is `playing`, Unity should treat it as a resume request and send `phase` + `game_state`. |
| `match_start` | `mapId`, `durationSec`, `players:[{name,teamId}]`, `teams:[Team]`, `serverNowMs` | Start a match: Unity loads the map, spawns, runs countdown. |
| `player_input` | `name`, `kind: "input"|"dash"|"use_item"|"pass"`, `move:{x,y}?`, `seq?`, `tMs` | Forwarded phone input. `tMs` = server receive time. |
| `player_joined` | `name`, `teamId` | A reconnect/late join during `playing`. Unity spawns them at their team zone (late joiners are allowed, no items, 3 s grace). |
| `player_left` | `name` | Socket gone for > 10 s. Unity freezes the character in place (not removed; they may come back). |
| `reset` | — | Clear the match, unload map, go idle. Reply with `phase {phase:"lobby"}`. |

## Unity (game) → server

Server routes by the optional `to` field: `to: "<name>"` → that one phone;
`to: "host"` → host page; absent → **everyone** (players + host). Unity never
needs to know socket ids.

| type | fields | meaning |
|---|---|---|
| `map_list` | `maps:[{id,name,desc,thumb}]` | Send right after connecting. Server caches it for the host page. Ids must match `shared/maps.json`. |
| `phase` | `phase`, `reason?`, `serverNowMs` | `countdown` (with `startsAtMs`), `playing`, `over`. |
| `timer` | `endsAtMs`, `serverNowMs`, `overtime:boolean` | Once per second during `playing`. In overtime `endsAtMs` is the overtime deadline. |
| `holder_change` | `teamId|null`, `name|null`, `reason: "pickup"|"steal"|"pass"|"drop"|"reset"`, `fromName?`, `pos:{x,y}` | The gift moved hands or hit the ground. `null` = neutral. |
| `player_state` | `to`, `item:ItemId|null`, `carrying:boolean`, `statuses:[Status]`, `dashReadyAtMs`, `serverNowMs` | **Private**, sent only to that phone, only on change. Drives the phone's ITEM/PASS buttons and status bar. |
| `event` | `kind`, `actor`, `target?`, `teamId?`, `itemId?`, `text` | Ticker/toast feed. `text` is ready-to-display English. Kinds: `steal`, `pickup`, `pass`, `drop`, `item_pickup`, `item_use`, `stun`, `freeze`, `shield_block`, `overtime`. |
| `stats_update` | `holdMs:{teamId:ms}`, `steals:{name:n}` | Every 5 s and at `over`. Screen bars; phones may ignore. |
| `game_over` | `winnerTeamId|null`, `winnerTeam:Team|null`, `draw:boolean`, `holder:{name,teamId}|null`, `mvp:{name,teamId,holdMs,steals}|null`, `holdMs`, `steals` | Match ended. Server sets phase `over` and relays. |
| `game_state` | `phase`, `mapId`, `holder`, `timerEndsAtMs`, `overtime`, `players:[{name,teamId,pos:{x,y},carrying,statuses}]`, `items:[{id,pos}]`, `serverNowMs` | Full snapshot. Unity sends it on `welcome` resume and whenever the server asks (`player_joined`). Phones get it on reconnect. |

Unity does **not** stream positions to phones. Phones never render the map.

## Server → phones and host (relay + lobby)

| type | fields | meaning |
|---|---|---|
| `lobby_state` | `players:[{name,teamId,connected}]`, `teams:[Team]`, `phase`, `mapId`, `maps:[{id,name,desc,thumb}]`, `screenConnected:boolean`, `you:{name,teamId}` | Full lobby snapshot. Sent on `hello`, every roster/team/map change, and on `host_reset`. **Also sent to the `game` socket** (with `you: null`) so the big screen can show the roster in its lobby. |
| `team_update` | `teams:[Team]` | Team list changed (members included). |
| relayed Unity messages | as above | `phase`, `timer`, `holder_change`, `player_state` (own only), `event`, `stats_update`, `game_over`, `game_state`. |
| `error` | `code`, `msg` | Show `msg` as a toast. |

## Shapes

```
Team      = { id: "t1", name: string, color: "#rrggbb", members: [name] }   // max 5 members
Status    = { kind: StatusKind, untilMs: number }
StatusKind= "stunned" | "frozen" | "slowed" | "sped" | "reversed" | "shielded"
          | "grace" | "sacked" | "on_ice" | "cooldown_pass"
ItemId    = see shared/items.json ("candy_cane", "snowball", "eggnog", "ice_patch",
            "tinsel_shield", "mistletoe_trap", "coal", "reindeer_bell", "santa_sack")
MapId     = see shared/maps.json ("workshop", "frozen_pond", "rooftops")
```

Team colors cycle `["#e63946","#2a9d8f","#e9c46a","#9b5de5","#00b4d8","#f15bb5"]`.

## Catalogs

- `shared/items.json` — `{ items: [{ id, name, desc, sprite, rarity, aimed, carrierOnly }] }`.
  Phone uses `name`, `desc`, `sprite`, `aimed` (show "aim with joystick"),
  `carrierOnly` (grey out when not carrying). Sprites: `phone/sprites/<sprite>` and
  Unity `Assets/Sprites/Items/<sprite>`.
- `shared/maps.json` — `{ maps: [{ id, name, desc, thumb }] }`. Unity's `map_list`
  must match; server rejects `host_select_map` ids not in the list.

## Rules Unity enforces (summary — numbers in the design doc)

- Touch/dash by an enemy on a carrier not in `grace`/`shielded`/`sacked` → steal.
  Old carrier stunned 1 s + knockback; new carrier `grace` 2 s.
- Same-team touch: nothing. Different elevation: nothing.
- `pass` throws the gift 4 u; it lands neutral; thrower `cooldown_pass` 1 s.
- Snowball stun / Mistletoe freeze on a carrier → `holder_change reason:"drop"`.
- One item slot; pickup only when empty. Spawn every 12 s, max 6 on map.
- Timer 0 with a carrier → `game_over`. Timer 0 with gift neutral → `overtime`
  (30 s, first pickup wins). Overtime 0 with gift still neutral → `draw:true`.

## Rules the server enforces

- Names: trimmed, 1–16 chars, unique (case-insensitive). Reconnect with the same
  name within the night takes over the slot (old socket closed).
- `create_team`/`join_team`/`leave_team` only in `lobby`. Team cap 5 → `team_full`.
  Empty teams are deleted.
- `host_start` requires Unity connected, ≥ 2 teams with ≥ 1 member each, and a
  selected map (defaults to first in `map_list`).
- Inputs forwarded only in `playing`; rate-limited to 30 msg/s per player
  (drop extras, no error).
- Only one `game` socket. A second one replaces the first.

## Error codes

`bad_name`, `name_taken`, `no_such_room`, `team_exists`, `team_full`, `no_such_team`, `lobby_closed`,
`not_playing`, `no_screen`, `not_enough_teams`, `bad_map`, `kicked`.

## Example frames

```jsonc
// phone → server, 15 Hz
{"type":"input","move":{"x":0.7,"y":-0.3},"seq":812}

// server → Unity
{"type":"player_input","name":"Hasan","kind":"input","move":{"x":0.7,"y":-0.3},"seq":812,"tMs":1733690000123}

// Unity → server → one phone
{"type":"player_state","to":"Hasan","item":"snowball","carrying":false,
 "statuses":[{"kind":"sped","untilMs":1733690003000}],"dashReadyAtMs":1733690001500,"serverNowMs":1733690000200}

// Unity → server → everyone
{"type":"holder_change","teamId":"t2","name":"Amir","reason":"steal","fromName":"Hasan","pos":{"x":12.5,"y":7.0}}
{"type":"event","kind":"steal","actor":"Amir","target":"Hasan","teamId":"t2","text":"Amir stole the gift from Hasan!"}
```
