'use strict';
// Dummy end-to-end test: fake host, fake Unity (game), 3 phones.
// Verifies the actual controls a real user hits: create room, join,
// teams, map select, start, joystick inputs, kick, reset.
const { createServer } = require('../server.js');
const WebSocket = require('ws');

const base = 'http://localhost:0';
let pass = 0, fail = 0;
const ok = (cond, name) => { if (cond) { pass++; console.log('PASS', name); } else { fail++; console.log('FAIL', name); } };
const sleep = ms => new Promise(r => setTimeout(r, ms));
const inbox = new Map(); // ws -> buffered messages (records everything, avoids races)
const ws = url => new Promise((res, rej) => {
  const w = new WebSocket(url);
  w.on('open', () => { inbox.set(w, []); w.on('message', d => { try { inbox.get(w).push(JSON.parse(d)); } catch {} }); res(w); });
  w.on('error', rej);
});
const send = (w, o) => w.send(JSON.stringify(o));
const once = async (w, type, ms = 3000, pred = () => true) => {
  const until = Date.now() + ms;
  while (Date.now() < until) {
    const buf = inbox.get(w), i = buf.findIndex(m => m.type === type && pred(m));
    if (i >= 0) return buf.splice(i, 1)[0];
    await sleep(10);
  }
  throw new Error('timeout waiting for ' + type);
};

(async () => {
  const server = createServer().listen(0);
  await new Promise(r => server.once('listening', r));
  const port = server.address().port;
  const http = `http://127.0.0.1:${port}`;
  const wsb = `ws://127.0.0.1:${port}/ws`;

  // 1. HOST: create room (the "Create Party" button)
  const room = await (await fetch(`${http}/rooms`, { method: 'POST' })).json();
  ok(/^[A-Z]{4}$/.test(room.code), 'host creates room, gets 4-letter code');
  const host = await ws(`${wsb}?role=host&room=${room.code}`);

  // 2. FAKE UNITY connects as game, sends map_list
  const game = await ws(`${wsb}?role=game&room=${room.code}`);
  send(game, { type: 'map_list', maps: [{ id: 'workshop', name: "Santa's Workshop", desc: 'x', thumb: 'w' }] });
  const welcome = await once(game, 'welcome');
  ok(welcome.phase === 'lobby', 'game gets welcome with lobby phase');

  // 3. THREE PHONES join (hello), two create teams
  const p = [];
  for (const name of ['Amir', 'Hasan', 'Dana']) {
    const w = await ws(`${wsb}?role=player&room=${room.code}`);
    send(w, { type: 'hello', name });
    p.push(w);
  }
  await sleep(150);
  send(p[0], { type: 'create_team', name: 'Elves' });
  send(p[1], { type: 'create_team', name: 'Reindeer' });
  await sleep(150);
  send(p[2], { type: 'join_team', teamId: 't2' });
  const lob = await once(host, 'lobby_state', 3000, m => m.teams.length === 2);
  ok(lob.teams.length === 2 && lob.teams.every(t => t.members.length >= 1), 'two teams with members show on host');
  ok(lob.screenConnected === true, 'host sees screenConnected (Unity)');
  ok(lob.maps.length === 1 && lob.maps[0].id === 'workshop', 'host got cached map list');

  // 4. HOST picks map + starts (the START button)
  send(host, { type: 'host_select_map', mapId: 'workshop' });
  await sleep(80);
  send(host, { type: 'host_start', durationSec: 60 });
  const ms = await once(game, 'match_start');
  ok(ms.mapId === 'workshop' && ms.players.length === 3 && ms.durationSec === 60, 'Unity received match_start with roster');
  send(game, { type: 'phase', phase: 'countdown', startsAtMs: Date.now() + 3000, serverNowMs: Date.now() });
  await once(p[0], 'phase');
  send(game, { type: 'phase', phase: 'playing', serverNowMs: Date.now() });
  await sleep(100);

  // 5. JOYSTICK + BUTTONS: input/dash/use_item/pass reach Unity as player_input
  const fwd = {};
  game.on('message', d => { const m = JSON.parse(d); if (m.type === 'player_input') (fwd[m.kind] = fwd[m.kind] || []).push(m); });
  send(p[0], { type: 'input', move: { x: 0.8, y: -0.6 }, seq: 1 });
  send(p[0], { type: 'dash' });
  send(p[1], { type: 'use_item' });
  send(p[2], { type: 'pass' });
  await sleep(150);
  ok(fwd.input && fwd.input[0].name === 'Amir' && fwd.input[0].move.x === 0.8 && fwd.input[0].seq === 1 && typeof fwd.input[0].tMs === 'number', 'joystick input forwarded with name/move/seq/tMs');
  ok(fwd.dash && fwd.dash[0].kind === 'dash', 'DASH button → player_input dash');
  ok(fwd.use_item && fwd.use_item[0].name === 'Hasan', 'ITEM button → player_input use_item');
  ok(fwd.pass && fwd.pass[0].name === 'Dana', 'PASS button → player_input pass');

  // 6. PRIVATE STATE: player_state to: one phone only
  send(game, { type: 'player_state', to: 'Amir', item: 'snowball', carrying: true, statuses: [{ kind: 'sped', untilMs: Date.now() + 4000 }], dashReadyAtMs: Date.now() + 2000, serverNowMs: Date.now() });
  const ps = await once(p[0], 'player_state');
  ok(ps.item === 'snowball' && ps.carrying === true, 'phone got its private player_state (item+carrying)');

  // 7. EVENTS + TIMER reach phones
  send(game, { type: 'timer', endsAtMs: Date.now() + 55000, serverNowMs: Date.now() });
  send(game, { type: 'event', kind: 'steal', actor: 'Amir', text: 'Amir stole the gift!' });
  const ev = await once(p[1], 'event');
  ok(ev.text === 'Amir stole the gift!', 'event ticker reaches other phones');

  // 8. KICK: host kicks Dana
  send(host, { type: 'host_kick', name: 'Dana' });
  const kickErr = await once(p[2], 'error');
  ok(kickErr.code === 'kicked', 'kicked player gets error kicked');

  // 9. RESET → lobby
  send(game, { type: 'game_over', winnerTeamId: 't1', winnerTeam: { id: 't1', name: 'Elves', color: '#e63946', members: ['Amir'] }, draw: false, holder: { name: 'Amir', teamId: 't1' }, mvp: null, holdMs: { t1: 10000 }, steals: { Amir: 2 } });
  await sleep(80);
  send(host, { type: 'host_reset' });
  const rs = await once(game, 'reset');
  ok(rs.type === 'reset', 'host_reset reaches Unity');
  send(game, { type: 'phase', phase: 'lobby', serverNowMs: Date.now() });
  const lob2 = await once(host, 'lobby_state', 3000, m => m.phase === 'lobby' && m.teams.length === 2);
  ok(lob2.phase === 'lobby' && lob2.teams.length === 2, 'back to lobby, teams kept');

  server.close(); for (const w of [...p, host, game]) w.terminate();
  console.log(`\n${pass} passed, ${fail} failed`);
  process.exit(fail ? 1 : 0);
})().catch(e => { console.error('ERROR', e.message); process.exit(1); });
