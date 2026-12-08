'use strict';

const http = require('node:http');
const fs = require('node:fs/promises');
const path = require('node:path');
const os = require('node:os');
const dgram = require('node:dgram');
const crypto = require('node:crypto');
const { WebSocketServer, WebSocket } = require('ws');
const QRCode = require('qrcode');

const palette = ['#e63946', '#2a9d8f', '#e9c46a', '#9b5de5', '#00b4d8', '#f15bb5'];
const phoneRoot = path.resolve(__dirname, '../phone');
const mime = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.json': 'application/json', '.svg': 'image/svg+xml', '.png': 'image/png', '.ico': 'image/x-icon' };
const IDLE_ROOM_MS = 15 * 60 * 1000;

// IP of the interface that routes to the internet (the real LAN adapter).
// UDP connect sends no packets; it just asks the OS which local IP it would use.
function lanIp() {
  return new Promise(resolve => {
    const sock = dgram.createSocket('udp4');
    sock.on('error', () => resolve(fallbackIp()));
    sock.connect(53, '192.0.2.1', () => {
      const addr = sock.address();
      sock.close();
      resolve(addr && addr.address ? addr.address : fallbackIp());
    });
  });
}
function fallbackIp() {
  const ip = Object.values(os.networkInterfaces()).flat().find(i => i && !i.internal && i.family === 'IPv4');
  return ip ? ip.address : '127.0.0.1';
}

function createRoom(code) {
  const room = { code, sockets: new Set(), emptySince: Date.now() };
  let phase = 'lobby', teams = [], holder = null, steal = null;
  let graceUntilMs = 0, timerEndsAtMs = 0;
  let defendTimeout, endTimeout, tickInterval;
  const players = new Map();
  const cooldowns = new Map();
  const send = (ws, message) => { if (ws.readyState === WebSocket.OPEN) ws.send(JSON.stringify(message)); };
  const broadcast = message => { for (const ws of room.sockets) send(ws, message); };
  const error = (ws, code, msg) => send(ws, { type: 'error', code, msg });
  const lobby = () => ({ type: 'lobby_state', players: [...players.values()].map(({ name, teamId }) => ({ name, teamId })), teams, phase });
  const state = () => ({ type: 'game_state', phase, teams, holder, steal: steal && { attackerName: steal.attackerName, attackerTeamId: steal.attackerTeamId, defendUntilMs: steal.defendUntilMs }, cooldowns: Object.fromEntries(cooldowns), graceUntilMs, timerEndsAtMs, serverNowMs: Date.now() });
  const snapshots = () => { broadcast(lobby()); broadcast(state()); };
  const timer = () => broadcast({ type: 'timer', endsAtMs: timerEndsAtMs, serverNowMs: Date.now() });
  function clearTimers() { clearTimeout(defendTimeout); clearTimeout(endTimeout); clearInterval(tickInterval); }
  function cooldown(name, untilMs) { broadcast({ type: 'cooldown', name, untilMs }); }
  function changeHolder(teamId, name, now) {
    holder = { teamId, name };
    graceUntilMs = now + 5000;
    broadcast({ type: 'holder_change', ...holder });
  }
  function resolveSteal(success, now) {
    const attempt = steal;
    steal = null;
    clearTimeout(defendTimeout);
    if (success) {
      holder = { teamId: attempt.attackerTeamId, name: attempt.attackerName };
      graceUntilMs = now + 5000;
    } else {
      cooldowns.set(attempt.attackerName, now + 5000);
    }
    broadcast({ type: 'steal_result', success, attackerName: attempt.attackerName, attackerTeamId: attempt.attackerTeamId, targetTeamId: attempt.targetTeamId, newHolder: holder });
    if (success) broadcast({ type: 'holder_change', ...holder });
    else cooldown(attempt.attackerName, now + 5000);
    broadcast(state());
  }
  function finish() {
    if (phase !== 'playing') return;
    clearTimers();
    steal = null;
    phase = 'over';
    const winnerTeam = holder ? teams.find(t => t.id === holder.teamId) : null;
    broadcast(state());
    broadcast({ type: 'game_over', winnerTeamId: holder ? holder.teamId : null, winnerTeam, draw: !holder });
  }
  function advance(now) {
    if (phase !== 'playing') return;
    if (now >= timerEndsAtMs) {
      if (steal && steal.defendUntilMs < timerEndsAtMs) resolveSteal(true, steal.defendUntilMs);
      finish();
    } else if (steal && now >= steal.defendUntilMs) resolveSteal(true, steal.defendUntilMs);
  }
  room.onConnection = ws => {
    advance(Date.now());
    send(ws, lobby());
    send(ws, state());
    ws.on('error', () => {});
    ws.on('message', (data, isBinary) => {
      if (isBinary) { ws.close(1003, 'JSON text required'); return; }
      let msg;
      try { msg = JSON.parse(data.toString()); } catch { ws.close(1007, 'Invalid JSON'); return; }
      if (!msg || typeof msg !== 'object' || Array.isArray(msg) || typeof msg.type !== 'string') { ws.close(1008, 'Message type required'); return; }
      const now = Date.now();
      advance(now);
      if (ws.role === 'viewer') {
        if (msg.type === 'host_reset') {
          clearTimers(); phase = 'lobby'; teams = []; holder = null; steal = null;
          graceUntilMs = 0; timerEndsAtMs = 0; cooldowns.clear();
          for (const player of players.values()) player.teamId = null;
          broadcast({ type: 'team_update', teams });
          broadcast({ type: 'holder_change', teamId: null, name: null });
          snapshots();
        } else if (msg.type === 'host_start') {
          if (phase !== 'lobby') { error(ws, 'lobby_closed', 'Reset before starting another match.'); return; }
          const duration = msg.durationSec === undefined ? 300 : msg.durationSec;
          if (typeof duration !== 'number' || !Number.isFinite(duration) || duration <= 0 || duration * 1000 > 2147483647) { ws.close(1008, 'Invalid durationSec'); return; }
          phase = 'playing'; timerEndsAtMs = now + duration * 1000;
          snapshots(); timer();
          endTimeout = setTimeout(() => advance(Date.now()), Math.ceil(duration * 1000));
          tickInterval = setInterval(() => { advance(Date.now()); if (phase === 'playing') timer(); }, 1000);
        } else ws.close(1008, 'Viewer command required');
        return;
      }
      if (msg.type === 'hello') {
        const name = typeof msg.name === 'string' ? msg.name.trim() : '';
        if (!name || name.length > 80) { error(ws, 'bad_name', 'Use a name of 1–80 characters.'); return; }
        if (ws.player && ws.player.name !== name) { error(ws, 'bad_name', 'Reconnect to change your name.'); return; }
        let player = players.get(name);
        if (!player) {
          if (phase !== 'lobby') { error(ws, 'lobby_closed', 'The lobby is closed.'); return; }
          player = { name, teamId: null, socket: null }; players.set(name, player);
        }
        if (player.socket && player.socket !== ws) player.socket.close(1000, 'Reconnected elsewhere');
        player.socket = ws; ws.player = player; snapshots(); return;
      }
      const player = ws.player;
      if (!player || player.socket !== ws) { error(ws, 'bad_name', 'Send hello first.'); return; }
      if (msg.type === 'create_team' || msg.type === 'join_team') {
        if (phase !== 'lobby') { error(ws, 'lobby_closed', 'Teams can only change in the lobby.'); return; }
        if (msg.type === 'create_team') {
          const name = typeof msg.name === 'string' ? msg.name.trim() : '';
          if (!name || name.length > 80) { error(ws, 'bad_name', 'Use a team name of 1–80 characters.'); return; }
          if (teams.some(t => t.name === name)) { error(ws, 'team_exists', 'That team already exists.'); return; }
          const team = { id: `t${teams.length + 1}`, name, color: palette[teams.length % palette.length] };
          teams.push(team); player.teamId = team.id;
        } else {
          if (!teams.some(t => t.id === msg.teamId)) { error(ws, 'no_such_team', 'That team does not exist.'); return; }
          player.teamId = msg.teamId;
        }
        broadcast({ type: 'team_update', teams }); snapshots(); return;
      }
      if (msg.type !== 'steal' && msg.type !== 'defend') { ws.close(1008, 'Unknown player command'); return; }
      if (phase !== 'playing') { error(ws, 'not_playing', 'The match is not playing.'); return; }
      if (!player.teamId) { error(ws, 'no_such_team', 'Join a team before playing.'); return; }
      if (msg.type === 'defend') {
        if (!holder || holder.teamId !== player.teamId) { error(ws, 'not_holder_team', 'Only the holding team can defend.'); return; }
        if (steal) resolveSteal(false, now);
        return;
      }
      if (holder && holder.teamId === player.teamId) return;
      const until = cooldowns.get(player.name) || 0;
      if (until > now || graceUntilMs > now || steal) {
        cooldown(player.name, Math.max(until, graceUntilMs, steal ? steal.defendUntilMs : 0)); return;
      }
      if (!holder) { changeHolder(player.teamId, player.name, now); broadcast(state()); return; }
      steal = { attackerName: player.name, attackerTeamId: player.teamId, targetTeamId: holder.teamId, defendUntilMs: now + 2000 };
      broadcast({ type: 'steal_attempt', ...steal }); broadcast(state());
      defendTimeout = setTimeout(() => advance(Date.now()), 2000);
    });
  };
  room.close = () => { clearTimers(); for (const ws of room.sockets) ws.terminate(); };
  return room;
}

function createServer() {
  const rooms = new Map();
  const server = http.createServer(async (req, res) => {
    try {
      const url = new URL(req.url, 'http://localhost');
      if (req.method === 'POST' && url.pathname === '/rooms') {
        let code;
        do { code = Array.from(crypto.randomBytes(4), b => 'ABCDEFGHIJKLMNOPQRSTUVWXYZ'[b % 26]).join(''); }
        while (rooms.has(code));
        rooms.set(code, createRoom(code));
        const body = JSON.stringify({ code });
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(body);
        return;
      }
      if (req.method !== 'GET' && req.method !== 'HEAD') {
        res.writeHead(405, { Allow: 'GET, HEAD' }).end();
        return;
      }
      const roomMatch = url.pathname.match(/^\/rooms\/([A-Za-z]{4})$/);
      if (roomMatch) {
        if (!rooms.has(roomMatch[1].toUpperCase())) { res.writeHead(404).end(); return; }
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(req.method === 'HEAD' ? undefined : JSON.stringify({ ok: true }));
        return;
      }
      if (url.pathname === '/lan' || url.pathname === '/qr.png') {
        const ip = await lanIp();
        const joinUrl = `http://${ip}:${server.address().port}`;
        if (url.pathname === '/qr.png') {
          const roomParam = url.searchParams.get('room');
          const target = roomParam ? `${joinUrl}/?room=${encodeURIComponent(roomParam)}` : joinUrl;
          const png = await QRCode.toBuffer(target, { type: 'png', width: 640, margin: 2 });
          res.writeHead(200, { 'Content-Type': 'image/png', 'Cache-Control': 'no-store' });
          res.end(req.method === 'HEAD' ? undefined : png);
          return;
        }
        const body = JSON.stringify({ url: joinUrl });
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(req.method === 'HEAD' ? undefined : body);
        return;
      }
      let relative = decodeURIComponent(url.pathname);
      if (relative === '/') relative = '/index.html';
      if (relative === '/host') relative = '/host.html';
      const file = path.resolve(phoneRoot, '.' + relative);
      if (!file.startsWith(phoneRoot + path.sep)) {
        res.writeHead(403).end();
        return;
      }
      // Resolve symlinks too: static requests must never escape phone/.
      const real = await fs.realpath(file);
      if (!real.startsWith(phoneRoot + path.sep)) {
        res.writeHead(403).end();
        return;
      }
      const body = await fs.readFile(real);
      res.writeHead(200, { 'Content-Type': mime[path.extname(real)] || 'application/octet-stream' });
      res.end(req.method === 'HEAD' ? undefined : body);
    } catch (error) {
      res.writeHead(error instanceof URIError ? 400 : ['ENOENT', 'ENOTDIR', 'EISDIR'].includes(error.code) ? 404 : 500).end();
    }
  });
  const wss = new WebSocketServer({ noServer: true, maxPayload: 16384 });
  const send = (ws, message) => { if (ws.readyState === WebSocket.OPEN) ws.send(JSON.stringify(message)); };
  server.on('upgrade', (req, socket, head) => {
    const url = new URL(req.url, 'http://localhost');
    const role = url.searchParams.get('role');
    if (url.pathname !== '/ws' || !['player', 'viewer'].includes(role)) { socket.destroy(); return; }
    const code = url.searchParams.get('room');
    const room = code && rooms.get(code.toUpperCase());
    wss.handleUpgrade(req, socket, head, ws => {
      if (!room) {
        send(ws, { type: 'error', code: 'no_such_room', msg: 'That room does not exist.' });
        ws.close();
        return;
      }
      ws.role = role; ws.room = room;
      room.sockets.add(ws); room.emptySince = null;
      ws.on('close', () => {
        room.sockets.delete(ws);
        if (room.sockets.size === 0) room.emptySince = Date.now();
      });
      wss.emit('connection', ws, room);
    });
  });
  wss.on('connection', (ws, room) => room.onConnection(ws));
  // Delete rooms that have had no connections for over 15 minutes.
  const sweeper = setInterval(() => {
    const now = Date.now();
    for (const [code, room] of rooms) {
      if (room.sockets.size === 0 && room.emptySince !== null && now - room.emptySince > IDLE_ROOM_MS) {
        room.close();
        rooms.delete(code);
      }
    }
  }, 60 * 1000);
  sweeper.unref();
  server.on('close', () => { clearInterval(sweeper); for (const room of rooms.values()) room.close(); rooms.clear(); wss.close(); });
  return server;
}

if (require.main === module) {
  const port = process.env.PORT === undefined ? 3000 : Number(process.env.PORT);
  createServer().listen(port, '0.0.0.0', function () { console.log(`Christmas Heist listening on port ${this.address().port}`); });
}
module.exports = { createServer };
