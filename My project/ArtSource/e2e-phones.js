// End-to-end driver for testing the Unity screen against the real server: fake host + fake phones.
// Usage: node e2e-phones.js <ROOMCODE> [phones=9] [durationSec=60]
// Hasan's tooling (My project/**); talks to Amir's server exactly like the phone page does.
const WebSocket = require('../../server/node_modules/ws');
const code = process.argv[2]; const phones = +(process.argv[3] || 9); const duration = +(process.argv[4] || 60);
if (!code) { console.error('room code required'); process.exit(1); }
const base = 'ws://localhost:3000/ws';
const sleep = ms => new Promise(r => setTimeout(r, ms));
const stats = { timer: 0, holder: 0, player_state: 0, event: 0, phase: [], game_over: null, errors: [] };
const open = url => new Promise((res, rej) => { const w = new WebSocket(url); w.on('open', () => res(w)); w.on('error', rej); });
const send = (w, o) => w.send(JSON.stringify(o));

(async () => {
  const host = await open(`${base}?role=host&room=${code}`);
  let lobby = null;
  host.on('message', d => { const m = JSON.parse(d); if (m.type === 'lobby_state') lobby = m; if (m.type === 'error') stats.errors.push(m); });
  const names = Array.from({ length: phones }, (_, i) => `Phone${i + 1}`);
  const socks = [];
  for (const n of names) {
    const w = await open(`${base}?role=player&room=${code}`);
    w.on('message', d => {
      const m = JSON.parse(d);
      if (m.type in stats && typeof stats[m.type] === 'number') stats[m.type]++;
      else if (m.type === 'holder_change') stats.holder++;
      else if (m.type === 'phase') { if (!stats.phase.includes(m.phase)) stats.phase.push(m.phase); }
      else if (m.type === 'game_over') stats.game_over = m;
      else if (m.type === 'error') stats.errors.push(m);
      if (m.type === 'player_state' && n === 'Phone1') stats.lastState = m;
      if (m.type === 'holder_change') console.log('  holder ->', m.teamId, m.name, m.reason);
      if (m.type === 'event' && n === 'Phone1') console.log('  event:', m.text);
    });
    send(w, { type: 'hello', name: n });
    socks.push(w);
  }
  await sleep(300);
  // teams: 3 players each
  for (let i = 0; i < socks.length; i++) {
    if (i % 3 === 0) send(socks[i], { type: 'create_team', name: `Team ${Math.floor(i / 3) + 1}` });
    await sleep(80);
  }
  await sleep(300);
  for (let i = 0; i < socks.length; i++) if (i % 3 !== 0) send(socks[i], { type: 'join_team', teamId: `t${Math.floor(i / 3) + 1}` });
  await sleep(500);
  console.log('lobby maps from screen:', lobby && lobby.maps && lobby.maps.map(m => m.id), 'screenConnected:', lobby && lobby.screenConnected);
  send(host, { type: 'host_select_map', mapId: 'workshop' });
  await sleep(200);
  send(host, { type: 'host_start', durationSec: duration });
  console.log('started; driving joysticks for', duration + 8, 's');
  const t0 = Date.now();
  const dirs = socks.map(() => ({ x: 0, y: 0, t: 0 }));
  while (Date.now() - t0 < (duration + 8) * 1000) {
    socks.forEach((w, i) => {
      const d = dirs[i];
      if (Date.now() > d.t) { const a = Math.random() * Math.PI * 2; d.x = Math.cos(a); d.y = Math.sin(a); d.t = Date.now() + 800 + Math.random() * 1500; }
      send(w, { type: 'input', move: { x: d.x, y: d.y }, seq: Math.floor((Date.now() - t0) / 66) });
      if (Math.random() < 0.02) send(w, { type: 'dash' });
      if (Math.random() < 0.01) send(w, { type: 'use_item' });
      if (Math.random() < 0.005) send(w, { type: 'pass' });
    });
    await sleep(66);
  }
  console.log('\nRESULT', JSON.stringify({ ...stats, lastState: stats.lastState && { item: stats.lastState.item, carrying: stats.lastState.carrying, statuses: stats.lastState.statuses.map(s => s.kind) } }, null, 1));
  process.exit(0);
})().catch(e => { console.error(e); process.exit(1); });
