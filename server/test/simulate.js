'use strict';

const assert = require('node:assert/strict');
const { once } = require('node:events');
const { WebSocket } = require('ws');
const { createServer } = require('../server');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

async function main() {
  const server = createServer();
  const clients = [];
  let failures = 0;
  async function check(label, fn) {
    try { await fn(); console.log(`PASS ${label}`); }
    catch (error) { failures++; console.error(`FAIL ${label}: ${error.message}`); throw error; }
  }
  try {
    server.listen(0, '127.0.0.1');
    await once(server, 'listening');
    const port = server.address().port;
    async function createRoom() {
      const response = await fetch(`http://127.0.0.1:${port}/rooms`, { method: 'POST' });
      assert.equal(response.status, 200);
      const { code } = await response.json();
      assert.match(code, /^[A-Z]{4}$/);
      return code;
    }
    const roomA = await createRoom();
    const roomB = await createRoom();
    await check('GET /rooms/<code> validates existing and missing rooms', async () => {
      assert.equal((await fetch(`http://127.0.0.1:${port}/rooms/${roomA}`)).status, 200);
      assert.deepEqual(await (await fetch(`http://127.0.0.1:${port}/rooms/${roomA}`)).json(), { ok: true });
      assert.equal((await fetch(`http://127.0.0.1:${port}/rooms/ZZZZ`)).status, 404);
    });
    await check('ws without room or with unknown room gets no_such_room', async () => {
      for (const query of ['', '&room=ZZZZ']) {
        const ws = new WebSocket(`ws://127.0.0.1:${port}/ws?role=player${query}`);
        const [frame] = await once(ws, 'message');
        assert.deepEqual(JSON.parse(frame.toString()), { type: 'error', code: 'no_such_room', msg: 'That room does not exist.' });
        await once(ws, 'close');
      }
    });
    await check('qr.png encodes join URL, with room when given', async () => {
      for (const path of ['/qr.png', `/qr.png?room=${roomA}`]) {
        const response = await fetch(`http://127.0.0.1:${port}${path}`);
        assert.equal(response.status, 200);
        assert.equal(response.headers.get('content-type'), 'image/png');
        const body = Buffer.from(await response.arrayBuffer());
        assert.equal(body.subarray(1, 4).toString('ascii'), 'PNG');
      }
    });
    async function connect(role, room = roomA) {
      const ws = new WebSocket(`ws://127.0.0.1:${port}/ws?role=${role}&room=${room}`);
      const messages = [];
      ws.on('message', data => messages.push(JSON.parse(data.toString())));
      clients.push(ws);
      await once(ws, 'open');
      return {
        ws, messages,
        send: message => ws.send(JSON.stringify(message)),
        mark: () => messages.length,
        async wait(type, predicate = () => true, after = 0, timeout = 4000) {
          const deadline = Date.now() + timeout;
          while (Date.now() < deadline) {
            const found = messages.slice(after).find(m => m.type === type && predicate(m));
            if (found) return found;
            await sleep(10);
          }
          throw new Error(`Timed out waiting for ${type}`);
        }
      };
    }
    const host = await connect('viewer');
    const a = await connect('player');
    const ally = await connect('player');
    const b = await connect('player');
    await check('LAN endpoint returns actual ephemeral port', async () => {
      const response = await fetch(`http://127.0.0.1:${port}/lan`);
      assert.equal(response.status, 200);
      assert.match((await response.json()).url, new RegExp(`^http://[^/]+:${port}$`));
    });
    for (const [client, name] of [[a, 'Alice'], [ally, 'Ally'], [b, 'Bob']]) {
      client.send({ type: 'hello', name });
      await client.wait('lobby_state', m => m.players.some(p => p.name === name));
    }
    a.send({ type: 'create_team', name: 'A' });
    const teamA = (await a.wait('team_update', m => m.teams.some(t => t.name === 'A'))).teams.find(t => t.name === 'A');
    ally.send({ type: 'join_team', teamId: teamA.id });
    await host.wait('lobby_state', m => m.players.some(p => p.name === 'Ally' && p.teamId === teamA.id));
    b.send({ type: 'create_team', name: 'B' });
    const teamB = (await host.wait('team_update', m => m.teams.length === 2)).teams[1];
    await check('three players join teams with protocol IDs and colors', async () => {
      assert.deepEqual(teamA, { id: 't1', name: 'A', color: '#e63946' });
      assert.deepEqual(teamB, { id: 't2', name: 'B', color: '#2a9d8f' });
    });
    await check('listed lobby error codes', async () => {
      a.send({ type: 'create_team', name: 'A' });
      await a.wait('error', m => m.code === 'team_exists');
      a.send({ type: 'join_team', teamId: 'missing' });
      await a.wait('error', m => m.code === 'no_such_team');
      a.send({ type: 'steal' });
      await a.wait('error', m => m.code === 'not_playing');
      a.send({ type: 'hello', name: '' });
      await a.wait('error', m => m.code === 'bad_name');
    });
    const hostB = await connect('viewer', roomB);
    const markB = hostB.mark();
    host.send({ type: 'host_start', durationSec: 16 });
    await host.wait('game_state', m => m.phase === 'playing');
    await check('neutral steal changes holder and starts five-second grace', async () => {
      a.send({ type: 'steal' });
      await host.wait('holder_change', m => m.teamId === teamA.id);
      const state = await host.wait('game_state', m => m.holder?.name === 'Alice');
      assert.ok(state.graceUntilMs - state.serverNowMs >= 4900);
    });
    await check('grace rejects opponent and holding teammate steal is no-op', async () => {
      const mark = host.mark();
      b.send({ type: 'steal' });
      await host.wait('cooldown', m => m.name === 'Bob', mark);
      ally.send({ type: 'steal' });
      await sleep(50);
      assert.equal(host.messages.slice(mark).some(m => m.type === 'steal_attempt' || m.type === 'holder_change'), false);
      a.send({ type: 'join_team', teamId: teamB.id });
      await a.wait('error', m => m.code === 'lobby_closed');
    });
    await check('room B is isolated from room A steal and start', async () => {
      assert.equal(hostB.messages.slice(markB).length, 0);
      const stateB = hostB.messages.find(m => m.type === 'game_state');
      assert.equal(stateB.phase, 'lobby');
      const cb = await connect('player', roomB);
      cb.send({ type: 'steal' });
      await cb.wait('error', m => m.code === 'bad_name');
      cb.send({ type: 'hello', name: 'Carol' });
      const lobbyB = await cb.wait('lobby_state', m => m.players.some(p => p.name === 'Carol'));
      cb.send({ type: 'steal' });
      await cb.wait('error', m => m.code === 'not_playing');
      assert.equal(lobbyB.players.length, 1);
    });
    const initial = await host.wait('game_state', m => m.holder?.name === 'Alice');
    await sleep(Math.max(0, initial.graceUntilMs - Date.now() + 30));
    await check('held steal opens two-second defend window and teammate cancels it', async () => {
      b.send({ type: 'steal' });
      const attempt = await host.wait('steal_attempt');
      assert.equal(attempt.targetTeamId, teamA.id);
      assert.ok(Math.abs(attempt.defendUntilMs - Date.now() - 2000) < 250);
      b.send({ type: 'defend' });
      await b.wait('error', m => m.code === 'not_holder_team');
      ally.send({ type: 'defend' });
      const result = await host.wait('steal_result', m => !m.success);
      assert.equal(result.newHolder.teamId, teamA.id);
      const cooldown = await b.wait('cooldown', m => m.name === 'Bob' && m.untilMs > attempt.defendUntilMs);
      assert.ok(cooldown.untilMs - Date.now() > 4700);
    });
    const failed = await host.wait('game_state', m => m.cooldowns.Bob > Date.now());
    await check('failed attacker cannot immediately retry', async () => {
      const mark = host.mark();
      b.send({ type: 'steal' });
      await host.wait('cooldown', m => m.name === 'Bob', mark);
      assert.equal(host.messages.slice(mark).some(m => m.type === 'steal_attempt'), false);
    });
    await sleep(Math.max(0, failed.cooldowns.Bob - Date.now() + 30));
    await check('undefended steal moves holder', async () => {
      const mark = host.mark();
      b.send({ type: 'steal' });
      await host.wait('steal_attempt', () => true, mark);
      const result = await host.wait('steal_result', m => m.success, mark);
      assert.deepEqual(result.newHolder, { teamId: teamB.id, name: 'Bob' });
      await host.wait('holder_change', m => m.teamId === teamB.id, mark);
    });
    await check('same-name reconnect restores slot and in-game state', async () => {
      const reconnect = await connect('player');
      const mark = reconnect.mark();
      reconnect.send({ type: 'hello', name: 'Bob' });
      const lobby = await reconnect.wait('lobby_state', m => m.players.some(p => p.name === 'Bob' && p.teamId === teamB.id), mark);
      assert.equal(lobby.players.filter(p => p.name === 'Bob').length, 1);
      assert.equal((await reconnect.wait('game_state', m => m.phase === 'playing', mark)).holder.teamId, teamB.id);
    });
    await check('game_over declares current holding team winner', async () => {
      const result = await host.wait('game_over', () => true, 0, 7000);
      assert.equal(result.winnerTeamId, teamB.id);
      assert.deepEqual(result.winnerTeam, teamB);
      assert.equal(result.draw, false);
      assert.ok(host.messages.filter(m => m.type === 'timer').length >= 10);
    });
    await check('reset clears teams and holder; neutral ending is a draw', async () => {
      const mark = host.mark();
      host.send({ type: 'host_reset' });
      const reset = await host.wait('game_state', m => m.phase === 'lobby', mark);
      assert.deepEqual(reset.teams, []);
      assert.equal(reset.holder, null);
      assert.deepEqual(reset.cooldowns, {});
      host.send({ type: 'host_start', durationSec: 0.1 });
      const result = await host.wait('game_over', m => m.draw, mark);
      assert.equal(result.winnerTeamId, null);
      assert.equal(result.winnerTeam, null);
    });
  } catch (error) {
    if (!failures) { failures++; console.error(`FAIL simulation: ${error.stack}`); }
  } finally {
    for (const ws of clients) ws.terminate();
    await new Promise(resolve => server.close(resolve));
  }
  process.exitCode = failures ? 1 : 0;
}
main().catch(error => { console.error(`FAIL ${error.stack}`); process.exitCode = 1; });
