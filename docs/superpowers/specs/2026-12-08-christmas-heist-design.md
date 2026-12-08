# Christmas Heist — Design Doc

**Date:** 2026-12-08 · **Team:** Amir, Hasan · **Repo:** MahrajUlHasan/Christmas-Hiest

## The game (in the user's words)

Like the Halloween Heist from Brooklyn Nine-Nine, but Christmas. 20–30 people
in an office. Every player connects from their phone, creates or joins a team.
Teams try to capture (and re-capture) "the gift". When the timer runs out,
**whoever's team holds the gift wins.**

## Intent and why

- Office party game: big shared screen shows the scene, phones are the controllers.
- Should feel chaotic and social, B99-heist style: steals, betrayals, drama.
- Built by two people using parallel Devin agents, so the architecture must
  split cleanly with no file conflicts between owners.

## Goals / non-goals / anti-goals

**Goals**
- Phone join with no app install — open a URL / scan QR, enter name, pick or make a team.
- One laptop runs the whole night: server + display + scene.
- Dramatic visible state on the big screen (who holds the gift, who just stole it).
- Works on office Wi-Fi, ~30 concurrent phone clients.

**Non-goals**
- Accounts, logins, persistent profiles — a room is one night, state is in-memory.
- Remote/online play (office LAN only).
- Sound system, advanced visuals, multiple rooms.

**Anti-goals** (failure even if it technically works)
- Confusing join flow — if a non-technical person can't join in under a minute, it failed.
- State desync: phone says X holds the gift while screen says Y.
- Mercy rule: no way for one team to "lock in" a win early. Steals must stay possible till the end.

## Constraints

- Host: one laptop on office Wi-Fi, running Unity + the Node server. Phones on the same network reach it by LAN IP (`http://<laptop-ip>:3000`, QR shown on screen).
- Unity 6000.6.12f1, MCP for Unity installed, Devin drives the editor via `unityMCP`.
- Node.js 18+ (LTS), dependency-light: `ws` + a static file server only. No framework, no build step anywhere.
- Two owners, disjoint directories — the split below is a hard boundary, not a suggestion.
- Phones are browsers (mobile Safari + Chrome). Plain HTML/JS, no build step, no frameworks.

## Approaches considered

| Approach | Trade-off | Decision |
|---|---|---|
| **A. Node server = brain; Unity = display; phones = web page** | 3 moving parts but each is small and owned by one person | **Chosen** |
| B. Unity does everything incl. phone UI | One tech stack, but Unity WebGL can't accept inbound phone connections; still needs a server, and both owners collide in the same Unity project | Rejected |
| C. Pure web (skip Unity) | Simplest, but drops the Unity editor + MCP work already set up and loses the 3D scene | Rejected |

## Architecture

```
Phones (browser)  ──HTTP/WS──▶  server/ (Node.js)  ◀──WS──  Unity scene (My project)
   join, teams,                  game state, rules            big-screen 3D view
   steal, defend                 + serves phone page
```

- **server/** — Node.js + `ws`. Single process, in-memory game state, authoritative
  for all rules. Serves `phone/` statically at `/`, WebSocket at `/ws`. Also serves a
  QR code image of the LAN URL so the host can show it on screen.
- **phone/** — one `index.html` + vanilla JS. Screens: name → team create/join →
  lobby → game (STEAL / DEFEND button state) → result.
- **My project/** — the Unity scene: 3D heist scene (tree, gift, ornament marker),
  a `HeistClient.cs` WebSocket client that listens to server events and drives
  visuals only. Unity never decides game logic.
- **shared/protocol.md** — the contract. Event names + JSON shapes, agreed once
  before both sides build. Any change here needs both owners to sign off.

## Game flow

1. **Lobby.** Server starts, host opens the Unity scene. Phones join → name →
   create team (name + pick a color/emoji) or join existing team. Screen shows
   the player/team roster growing.
2. **Start.** Host taps start (on the screen or a `/host` page). Timer begins
   (default 5 min, configurable).
3. **Capture the gift.** Gift starts neutral (no holder). Any player taps
   **STEAL**. If gift is neutral → they take it.
4. **Steal + defend race.** When a *held* gift is targeted:
   - Attacker taps STEAL → enters a **2-second defend window**.
   - During the window, any player on the **holding** team taps **DEFEND** →
     steal fails, gift stays, attacker gets a short cooldown.
   - Window expires with no defend → **steal succeeds**, gift moves to the
     attacker's team. Screen flashes a "HEIST!" moment.
   - To stop steal spam: only one outstanding steal attempt at a time; failed
     attacker cooldown ~5 s; successful steal gives the new holder a ~5 s grace
     window where no steal can start.
5. **End.** Timer hits 0 → current holder's team wins → crown/leaderboard on
   screen and phones. If no one ever grabbed it, it's a draw.

All rule resolution is serialized on the server — races (two simultaneous
STEALs, DEFEND at the deadline) resolve by arrival order, deterministic.

## Event contract (summary — full shapes live in shared/protocol.md)

- phone → server: `hello` (name), `create_team`/`join_team`, `steal`, `defend`, `host_start`
- server → phone: `lobby_state`, `team_update`, `steal_attempt` (you/another), `defend_window` (open/close), `holder_change`, `cooldown`, `game_over`
- server → Unity: same broadcast stream over a `viewer` WS connection (`ws://localhost:3000/ws?role=viewer`); Unity only renders `holder_change`, `steal_attempt`, `defend_window`, `timer`, `game_over`

## Builder calls settled up front

- **Node version**: whatever LTS is on the laptop (≥18). Package.json pins `engines`.
- **Reconnection**: reconnecting with the same player name restores the slot. New name = new player. (Player id = name, scoped to the night — fine for a party.)
- **Host control**: `/host` page is Amir's; it shows the LAN URL + QR and start/stop buttons. No auth, LAN only.
- **Team cap**: no hard cap; UI nudges toward 3–4 teams. Random leftover solo players are allowed — solo team of one can still win.
- **Draw case**: if the timer ends with the gift still neutral (nobody stole it), it's a draw; screen shows "The Gift Remains Unstolen."
- **Multiple steal attempts**: rejected (see rules) — one outstanding steal at a time keeps the defend window readable on screen.

## Work split — two people, no conflicts

| Owner | Owns | Never touches |
|---|---|---|
| **Amir** | `server/`, `phone/`, `shared/protocol.md` (with Hasan's sign-off), `README.md` | `My project/**` |
| **Hasan** | `My project/**` (scene, `HeistClient.cs`, visuals), `README-unity.md` | `server/`, `phone/` |

Guardrails so parallel Devin sessions don't collide:

- Each owner works in their own folder. **Amir's agent sessions run in `server/`; Hasan's in `My project/`.**
- `shared/protocol.md` is the only shared file — written once up front, changes by agreement only.
- Branches: `amir` and `hasan` side branches if desired, merging to `main`.
  Disowned files = none; every path has exactly one owner.
- No shared Unity assets: `ProjectSettings/` and `Packages/` are Hasan's. Amir never commits there.
- Git attributes: Unity scenes/prefabs are YAML — no merges needed anyway since only one owner touches them.

## Devin agent usage

- **Amir sessions**: `E:\ChristmasGame\server` — Devin builds the server + phone page, tests with `node`, no Unity needed.
- **Hasan sessions**: `E:\ChristmasGame\My project` — Devin has `unityMCP` tools there (`.devin/mcp_config.json`), drives the Unity Editor live (create scene, GameObjects, C# scripts, run in editor).
- Integration test (both together): run server on laptop, connect 3-4 phones, run Unity scene, play a full round.

## Milestones

- **M1 — contract**: `shared/protocol.md` written and agreed. Both can build in parallel after this.
- **M2 — Amir**: server works standalone; phone page joins, creates team, taps steal/defend; headless test simulates a match.
- **M3 — Hasan**: Unity scene renders, `HeistClient` connects to server, visuals react to all events.
- **M4 — integration**: full playthrough on LAN with real phones; tune timers/cooldowns; polish screen visuals.
- **M5 — party polish**: QR join on screen, host controls, crown animation, edge cases (reconnect, name collisions, idle players).

## Open tuning knobs (decide during M4)

- Match length (default 5 min), defend window (2 s), steal cooldown (5 s), grace window (5 s), max teams, max players per team.
- Optional B99 drama: random mid-game events ("the lights go out — gift is loose") in a later phase.
