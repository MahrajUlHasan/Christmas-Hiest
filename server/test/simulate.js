'use strict';

const assert = require('node:assert/strict');
const { once } = require('node:events');
const { WebSocket } = require('ws');
const { createServer } = require('../server');
const { maps } = require('../../shared/maps.json');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

async function main() {
  const server = createServer();
  const clients = [];
  let passed = 0;
  async function check(label, fn) { await fn(); console.log(`PASS ${label}`); passed++; }
  try {
    server.listen(0, '127.0.0.1');
    await once(server, 'listening');
    const base = `http://127.0.0.1:${server.address().port}`;
    async function newRoom() {
      const response = await fetch(`${base}/rooms`, { method: 'POST' });
      assert.equal(response.status, 200);
      const { code } = await response.json();
      assert.match(code, /^[A-Z]{4}$/);
      return code;
    }
    const code = await newRoom();
    async function connect(role, room = code) {
      const ws = new WebSocket(`${base.replace('http', 'ws')}/ws?role=${role}&room=${room}`);
      const messages = [];
      ws.on('message', data => messages.push(JSON.parse(data.toString())));
      clients.push(ws);
      await once(ws, 'open');
      return {
        ws, messages,
        send: msg => ws.send(JSON.stringify(msg)),
        mark: () => messages.length,
        async wait(type, predicate = () => true, after = 0, timeout = 3000) {
          const end = Date.now() + timeout;
          while (Date.now() < end) {
            const result = messages.slice(after).find(m => m.type === type && predicate(m));
            if (result) return result;
            await sleep(5);
          }
          throw new Error(`Timed out waiting for ${role} ${type}`);
        }
      };
    }
    await check('rooms, missing-room errors, static hosting, LAN and QR preserved', async () => {
      assert.deepEqual(await (await fetch(`${base}/rooms/${code}`)).json(), { ok: true });
      assert.equal((await fetch(`${base}/rooms/INVALID`)).status, 404);
      const missing = await connect('player', '');
      await missing.wait('error', m => m.code === 'no_such_room');
      for (const p of ['/', '/host']) assert.equal((await fetch(base + p)).status, 200);
      assert.match((await (await fetch(base + '/lan')).json()).url, new RegExp(`:${server.address().port}$`));
      for (const p of ['/qr.png', `/qr.png?room=${code}`]) {
        const response = await fetch(base + p);
        assert.equal(response.status, 200);
        assert.equal(Buffer.from(await response.arrayBuffer()).subarray(1, 4).toString(), 'PNG');
      }
    });
    const host = await connect('host');
    const phones = [];
    const names = ['Alice', 'Bob', 'Carol', 'Dan', 'Eve', 'Finn'];
    await check('hello validates and trims names, with personalized connected roster', async () => {
      for (let i = 0; i < names.length; i++) {
        const p = await connect('player'); phones.push(p);
        if (!i) {
          p.send({ type: 'hello', name: 'x'.repeat(17) });
          await p.wait('error', m => m.code === 'bad_name');
        }
        p.send({ type: 'hello', name: ` ${names[i]} ` });
        const state = await p.wait('lobby_state', m => m.you?.name === names[i]);
        assert.equal(state.you.teamId, null);
        assert.equal(state.players.find(p => p.name === names[i]).connected, true);
        assert.equal(state.screenConnected, false);
      }
      host.send({ type: 'host_start' });
      await host.wait('error', m => m.code === 'no_screen');
    });
    let game = await connect('game');
    const finishFrame = { type: 'game_over', winnerTeamId: null, winnerTeam: null, draw: true, holder: null, mvp: null, holdMs: {}, steals: {} };
    function fakeUnity(client) {
      client.ws.on('message', data => {
        const msg = JSON.parse(data.toString());
        if (msg.type === 'match_start') {
          client.send({ type: 'phase', phase: 'countdown', startsAtMs: Date.now(), serverNowMs: Date.now() });
          client.send({ type: 'phase', phase: 'playing', serverNowMs: Date.now() });
          client.send({ type: 'timer', endsAtMs: Date.now() + msg.durationSec * 1000, serverNowMs: Date.now(), overtime: false });
          // A short second match exercises Unity-driven completion without a server timer.
          if (msg.durationSec === 0.1) client.send(finishFrame);
        } else if (msg.type === 'reset') client.send({ type: 'phase', phase: 'lobby', serverNowMs: Date.now() });
        else if (msg.type === 'player_joined') client.send({ type: 'game_state', to: msg.name, phase: 'playing', mapId: maps[1].id, holder: null, timerEndsAtMs: Date.now() + 1000, overtime: false, players: [], items: [], serverNowMs: Date.now() });
      });
    }
    fakeUnity(game);
    await check('Unity welcome, cached map list, default map and host selection', async () => {
      const welcome = await game.wait('welcome');
      assert.equal(welcome.phase, 'lobby'); assert.equal(welcome.players.length, 6);
      game.send({ type: 'map_list', maps });
      const cachedHost = await connect('host');
      const state = await cachedHost.wait('lobby_state', m => m.maps.length === maps.length);
      assert.deepEqual(state.maps, maps); assert.equal(state.mapId, maps[0].id); assert.equal(state.screenConnected, true);
      host.send({ type: 'host_select_map', mapId: 'missing' });
      await host.wait('error', m => m.code === 'bad_map');
      host.send({ type: 'host_select_map', mapId: maps[1].id });
      await Promise.all(phones.map(p => p.wait('lobby_state', m => m.mapId === maps[1].id)));
      host.send({ type: 'host_start' });
      await host.wait('error', m => m.code === 'not_enough_teams');
    });
    let teamA, teamB;
    await check('create/join teams, uncapped membership and lobby errors', async () => {
      phones[0].send({ type: 'create_team', name: 'Red' });
      teamA = (await host.wait('team_update', m => m.teams.some(t => t.name === 'Red'))).teams[0];
      assert.deepEqual(teamA, { id: 't1', name: 'Red', color: '#e63946', members: ['Alice'] });
      phones[1].send({ type: 'create_team', name: 'red' });
      await phones[1].wait('error', m => m.code === 'team_exists');
      phones[1].send({ type: 'join_team', teamId: 'missing' });
      await phones[1].wait('error', m => m.code === 'no_such_team');
      for (let i = 1; i < 5; i++) phones[i].send({ type: 'join_team', teamId: teamA.id });
      await host.wait('team_update', m => m.teams[0]?.members.length === 5);
      phones[5].send({ type: 'join_team', teamId: teamA.id });
      await host.wait('team_update', m => m.teams[0]?.members.length === 6); // no team cap
      phones[5].send({ type: 'create_team', name: 'Green' });
      teamB = (await host.wait('team_update', m => m.teams.length === 2)).teams[1];
      assert.equal(teamB.color, '#2a9d8f');
    });
    await check('leave deletes empty teams; team IDs are never reused', async () => {
      const mark = host.mark();
      phones[5].send({ type: 'leave_team' });
      await host.wait('team_update', m => m.teams.length === 1, mark);
      phones[5].send({ type: 'create_team', name: 'Green' });
      teamB = (await host.wait('team_update', m => m.teams.length === 2, mark)).teams[1];
      assert.equal(teamB.id, 't3'); assert.deepEqual(teamB.members, ['Finn']);
    });
    const isolatedHost = await connect('host', await newRoom());
    const isolatedMark = isolatedHost.mark();
    await check('lobby input ignored; host_start reaches Unity with roster and defaults', async () => {
      const mark = game.mark();
      phones[0].send({ type: 'dash' }); await sleep(40);
      assert.equal(game.messages.slice(mark).length, 0);
      host.send({ type: 'host_start' });
      const start = await game.wait('match_start');
      assert.equal(start.durationSec, 240); assert.equal(start.mapId, maps[1].id);
      assert.equal(start.players.length, 6); assert.equal(start.teams.length, 2); assert.ok(Number.isFinite(start.serverNowMs));
      await host.wait('phase', m => m.phase === 'playing'); await phones[0].wait('timer');
      phones[0].send({ type: 'leave_team' }); await phones[0].wait('error', m => m.code === 'lobby_closed');
    });
    await check('input/dash/use_item/pass relay identity, kind, move, seq and timestamp', async () => {
      for (const type of ['input', 'dash', 'use_item', 'pass']) {
        phones[0].send({ type, move: { x: 0.6, y: 0.8 }, seq: 1, name: 'Spoof' });
        const msg = await game.wait('player_input', m => m.kind === type);
        assert.equal(msg.name, 'Alice'); assert.deepEqual(msg.move, { x: 0.6, y: 0.8 }); assert.equal(msg.seq, 1);
        assert.ok(Math.abs(msg.tMs - Date.now()) < 1000);
      }
    });
    await check('rolling per-player rate limit drops extras and malformed input', async () => {
      const mark = game.mark();
      for (let i = 0; i < 45; i++) phones[1].send({ type: 'input', move: { x: 0, y: 0 }, seq: i });
      phones[2].send({ type: 'input', move: { x: 2, y: 0 } });
      await sleep(100);
      assert.equal(game.messages.slice(mark).filter(m => m.type === 'player_input').length, 30);
      await sleep(1005);
      phones[1].send({ type: 'dash' });
      await game.wait('player_input', m => m.name === 'Bob' && m.kind === 'dash', mark);
    });
    await check('private player_state and host-directed messages do not leak', async () => {
      const marks = phones.map(p => p.mark()), hostMark = host.mark();
      game.send({ type: 'player_state', to: 'Alice', item: 'snowball', carrying: false, statuses: [], dashReadyAtMs: 0, serverNowMs: Date.now() });
      game.send({ type: 'player_state', item: 'coal' });
      game.send({ type: 'stats_update', to: 'host', holdMs: {}, steals: {} });
      await phones[0].wait('player_state', m => m.item === 'snowball', marks[0]);
      await host.wait('stats_update', () => true, hostMark); await sleep(40);
      assert.equal(host.messages.slice(hostMark).some(m => m.type === 'player_state'), false);
      for (let i = 0; i < phones.length; i++) {
        const received = phones[i].messages.slice(marks[i]);
        assert.equal(received.filter(m => m.type === 'player_state').length, i === 0 ? 1 : 0);
        assert.equal(received.some(m => m.type === 'stats_update'), false);
      }
    });
    await check('events broadcast to all phones and host, not Unity or other rooms', async () => {
      const mark = game.mark();
      game.send({ type: 'event', kind: 'pickup', actor: 'Alice', text: 'Alice got the gift!' });
      await Promise.all([...phones, host].map(p => p.wait('event', m => m.kind === 'pickup'))); await sleep(40);
      assert.equal(game.messages.slice(mark).some(m => m.type === 'event'), false);
      assert.equal(isolatedHost.messages.slice(isolatedMark).length, 0);
    });
    await check('case-insensitive takeover preserves slot and requests fresh Unity snapshot', async () => {
      const old = phones[0], closed = once(old.ws, 'close');
      const replacement = await connect('player'); phones[0] = replacement;
      replacement.send({ type: 'hello', name: 'alice' }); await closed;
      const state = await replacement.wait('lobby_state', m => m.you?.name === 'Alice');
      assert.equal(state.players.filter(p => p.name.toLowerCase() === 'alice').length, 1);
      assert.equal(state.you.teamId, teamA.id);
      await game.wait('player_joined', m => m.name === 'Alice');
      await replacement.wait('game_state', m => m.phase === 'playing');
      const leftMark = game.mark(), disconnected = once(phones[4].ws, 'close');
      phones[4].ws.close(); await disconnected;
      await host.wait('lobby_state', m => m.players.some(p => p.name === 'Eve' && !p.connected));
      await sleep(150);
      assert.equal(game.messages.slice(leftMark).some(m => m.type === 'player_left'), false);
      await game.wait('player_left', m => m.name === 'Eve', leftMark, 11000);
      phones[4] = await connect('player'); phones[4].send({ type: 'hello', name: 'Eve' });
      await game.wait('player_joined', m => m.name === 'Eve', leftMark);
    });
    await check('screen disconnect pauses; reconnect welcome resumes only on Unity phase', async () => {
      const mark = host.mark(), closed = once(game.ws, 'close'); game.ws.close(); await closed;
      await host.wait('phase', m => m.phase === 'paused' && m.reason === 'no_screen', mark);
      await host.wait('lobby_state', m => m.phase === 'paused' && !m.screenConnected, mark);
      game = await connect('game'); fakeUnity(game);
      assert.equal((await game.wait('welcome')).phase, 'playing');
      const gameMark = game.mark(); phones[0].send({ type: 'dash' }); await sleep(40);
      assert.equal(game.messages.slice(gameMark).some(m => m.type === 'player_input'), false);
      game.send({ type: 'phase', phase: 'playing', serverNowMs: Date.now() });
      await host.wait('phase', m => m.phase === 'playing', mark);
      phones[0].send({ type: 'dash' }); await game.wait('player_input', m => m.kind === 'dash', gameMark);
      const replaced = once(game.ws, 'close');
      game = await connect('game'); fakeUnity(game); await replaced;
      assert.equal((await game.wait('welcome')).phase, 'playing');
    });
    await check('host_reset tells Unity, returns lobby and keeps teams/players', async () => {
      const mark = host.mark(); host.send({ type: 'host_reset' }); await game.wait('reset');
      const state = await host.wait('lobby_state', m => m.phase === 'lobby', mark);
      assert.equal(state.players.length, 6); assert.equal(state.teams.length, 2);
      assert.deepEqual(state.teams[0].members, names.slice(0, 5));
    });
    await check('Unity game_over owns completion and sets room phase over', async () => {
      const mark = host.mark(); host.send({ type: 'host_start', durationSec: 0.1 });
      await host.wait('game_over', m => m.draw, mark);
      const observer = await connect('host'); assert.equal((await observer.wait('lobby_state')).phase, 'over');
      const gameMark = game.mark(); phones[0].send({ type: 'dash' }); await sleep(40);
      assert.equal(game.messages.slice(gameMark).some(m => m.type === 'player_input'), false);
    });
    await check('host kick sends error, closes phone, removes roster and empty team', async () => {
      const mark = host.mark(), closed = once(phones[5].ws, 'close');
      host.send({ type: 'host_kick', name: 'finn' });
      await phones[5].wait('error', m => m.code === 'kicked'); await closed;
      const state = await host.wait('lobby_state', m => !m.players.some(p => p.name === 'Finn'), mark);
      assert.equal(state.teams.length, 1); assert.equal(state.players.length, 5);
    });
    console.log(`All ${passed} checks PASS`);
  } finally {
    for (const ws of clients) ws.terminate();
    await new Promise(resolve => server.close(resolve));
  }
}
main().catch(error => { console.error(`FAIL ${error.stack}`); process.exitCode = 1; });
