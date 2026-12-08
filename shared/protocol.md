# Christmas Heist — Protocol (contract v2)

This file is the only shared file between Amir's side (`server/`, `phone/`) and
Hasan's side (`My project/`). **Changing it requires both owners.**

## Rooms

The server hosts many independent rooms (one per party). A room is identified
by a 4-letter uppercase code, e.g. `XMAS`.

- `POST /rooms` → `{"code": "XMAS"}` — create a room (the big screen does this).
- `GET /rooms/<code>` → `{"ok": true}` or 404 — used by the join screen to
  validate a code before connecting.

## Connections

- **Player** — `ws[s]://<host>:<port>/ws?role=player&room=CODE`
- **Viewer** — `ws[s]://<host>:<port>/ws?role=viewer&room=CODE`

Unknown/missing room code → server closes the socket (or sends
`{"type":"error","code":"no_such_room","msg":"..."}` then closes).
All state below is scoped to the room the connection joined. Viewers in a room
are also that room's host (they may send `host_start`/`host_reset`).

All messages are JSON text frames: `{"type": "...", ...}`.
Timers are seconds as numbers (may be fractional). All times are server time.

## Phases

`lobby` → `playing` → `over`

## Client (player) → server

| type | fields | meaning |
|---|---|---|
| `hello` | `name` | Identify; reconnect with same name restores slot |
| `create_team` | `name` | Create a team and join it (creator becomes member) |
| `join_team` | `teamId` | Join an existing team |
| `steal` | — | Attempt to steal the gift (see rules) |
| `defend` | — | Cancel an outstanding steal against your team |

## Host → server

Host page `/host` also connects as `role=viewer` and may send:

| type | fields | meaning |
|---|---|---|
| `host_start` | `durationSec` | Start the match (default 300) |
| `host_reset` | — | Back to lobby, clear teams/holder |

## Server → everyone (players + viewers)

| type | fields | meaning |
|---|---|---|
| `lobby_state` | `players:[{name,teamId}], teams:[Team], phase` | Full lobby snapshot |
| `game_state` | `phase, teams:[Team], holder:{teamId,name}|null, steal:{attackerName,attackerTeamId,defendUntilMs}|null, cooldowns:{name:untilMs}, graceUntilMs, timerEndsAtMs, serverNowMs` | Full in-game snapshot; also sent on join/reconnect |
| `team_update` | `teams:[Team]` | Team list changed |
| `steal_attempt` | `attackerName, attackerTeamId, targetTeamId, defendUntilMs` | A defend window opened |
| `steal_result` | `success, attackerName, attackerTeamId, targetTeamId, newHolder:{teamId,name}|null` | Window resolved |
| `holder_change` | `teamId, name | null` | Gift holder changed (null = neutral) |
| `cooldown` | `name, untilMs` | That player can't steal until then |
| `timer` | `endsAtMs, serverNowMs` | Start/tick broadcast (send ~1/s) |
| `game_over` | `winnerTeamId | null, winnerTeam | Team | null, draw:boolean` | Match ended |

## Team shape

`Team = { id, name, color }` — `id` is `t1`, `t2`, …; `color` is a hex string
assigned from the palette `["#e63946","#2a9d8f","#e9c46a","#9b5de5","#00b4d8","#f15bb5"]`
cycled.

## Rules the server enforces (summary)

- `steal` while gift neutral → attacker becomes holder, `holder_change` fires.
- `steal` while held by another team → `steal_attempt` opens a **2 s** defend window.
  Any `defend` from a player on the target team within the window → `steal_result{success:false}`.
  Window expires → `steal_result{success:true}` + `holder_change`.
- One outstanding steal at a time; others get a `cooldown` nudge (no-op).
- After a successful steal, `graceUntilMs = now + 5 s` — `steal` during grace is rejected.
- Failed attacker gets `cooldown{untilMs = now + 5 s}`.
- `steal` from a member of the holding team is a no-op.
- `timer` ends → `game_over`; `winnerTeamId` = current holder or `null` (draw).

## Error frames

`{"type":"error","code":"...", "msg":"..."}` — codes: `bad_name`, `team_exists`,
`no_such_team`, `no_such_room`, `lobby_closed`, `not_playing`, `not_holder_team`.
Client should show `msg` as a toast.
