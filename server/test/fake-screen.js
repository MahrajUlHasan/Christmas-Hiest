'use strict';
// Fake Unity screen: node test/fake-screen.js <roomCode> [host]
// Connects as role=game, sends map_list, answers match_start with
// countdown->playing, ticks the timer, echoes player_state so phones
// show the real controller UI without Unity.
const WebSocket = require('ws');
const room = (process.argv[2] || '').toUpperCase();
const host = process.argv[3] || 'localhost:3000';
if (!room) { console.log('usage: node test/fake-screen.js <ROOM> [host:port]'); process.exit(1); }

const ws = new WebSocket(`ws://${host}/ws?role=game&room=${room}`);
const send = o => ws.send(JSON.stringify(o));
let endsAt = 0;

ws.on('open', () => {
  console.log(`fake screen connected to room ${room}`);
  send({ type: 'map_list', maps: [
    { id: 'workshop', name: "Santa's Workshop", desc: 'Conveyors and worktables', thumb: 'workshop' },
    { id: 'frozen_pond', name: 'Frozen Pond', desc: 'Slippery ice and snow forts', thumb: 'pond' },
    { id: 'rooftops', name: 'Rooftops', desc: 'High ground and chimneys', thumb: 'roofs' },
  ] });
});

const items = ['snowball', 'eggnog', 'coal', 'tinsel_shield', null];
ws.on('message', d => {
  const m = JSON.parse(d);
  if (m.type === 'match_start') {
    console.log(`match starting: map=${m.mapId} players=${m.players.length}`);
    send({ type: 'phase', phase: 'countdown', startsAtMs: Date.now() + 3000, serverNowMs: Date.now() });
    setTimeout(() => {
      send({ type: 'phase', phase: 'playing', serverNowMs: Date.now() });
      endsAt = Date.now() + (m.durationSec || 240) * 1000;
      // Give the first player a fake item + statuses so the ITEM button shows
      for (const pl of m.players) {
        send({ type: 'player_state', to: pl.name, item: items[Math.floor(Math.random() * items.length)], carrying: false, statuses: [], dashReadyAtMs: Date.now(), serverNowMs: Date.now() });
      }
      send({ type: 'holder_change', teamId: null, name: null, reason: 'reset', pos: { x: 0, y: 0 } });
      send({ type: 'event', kind: 'pickup', actor: 'system', text: 'The gift sits on the pedestal — GO!' });
      setInterval(() => send({ type: 'timer', endsAtMs: endsAt, serverNowMs: Date.now(), overtime: false }), 1000);
      setInterval(() => send({ type: 'stats_update', holdMs: { t1: Math.random() * 30000, t2: Math.random() * 30000 }, steals: {} }), 5000);
    }, 3000);
  }
  if (m.type === 'player_input') {
    console.log(`input from ${m.name}: ${m.kind}${m.move ? ` (${m.move.x.toFixed(2)},${m.move.y.toFixed(2)})` : ''} seq=${m.seq || '-'}`);
    if (m.kind === 'dash') send({ type: 'player_state', to: m.name, item: 'snowball', carrying: true, statuses: [{ kind: 'sped', untilMs: Date.now() + 4000 }], dashReadyAtMs: Date.now() + 3000, serverNowMs: Date.now() });
    if (m.kind === 'use_item') send({ type: 'event', kind: 'item_use', actor: m.name, text: `${m.name} used an item!` });
    if (m.kind === 'pass') { send({ type: 'player_state', to: m.name, item: null, carrying: false, statuses: [{ kind: 'cooldown_pass', untilMs: Date.now() + 1000 }], dashReadyAtMs: Date.now(), serverNowMs: Date.now() }); send({ type: 'event', kind: 'pass', actor: m.name, text: `${m.name} threw the gift!` }); }
  }
  if (m.type === 'reset') { send({ type: 'phase', phase: 'lobby', serverNowMs: Date.now() }); console.log('reset -> lobby'); }
});
ws.on('close', () => { console.log('disconnected'); process.exit(1); });
ws.on('error', e => { console.log('error:', e.message); process.exit(1); });
