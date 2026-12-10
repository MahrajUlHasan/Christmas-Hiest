'use strict';

const http = require('node:http');
const fs = require('node:fs/promises');
const path = require('node:path');
const os = require('node:os');
const dgram = require('node:dgram');
const crypto = require('node:crypto');
const { WebSocketServer, WebSocket } = require('ws');
const QRCode = require('qrcode');
const mapIds = new Set(require('../shared/maps.json').maps.map(map => map.id));
const palette = ['#e63946', '#2a9d8f', '#e9c46a', '#9b5de5', '#00b4d8', '#f15bb5'];
const phoneRoot = path.resolve(__dirname, '../phone');
const mime = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.json': 'application/json', '.svg': 'image/svg+xml', '.png': 'image/png', '.ico': 'image/x-icon' };
const IDLE_ROOM_MS = 15 * 60 * 1000;
const relayTypes = new Set(['map_list', 'phase', 'timer', 'holder_change', 'player_state', 'event', 'stats_update', 'game_over', 'game_state', 'positions']);
const inputTypes = new Set(['input', 'dash', 'use_item', 'pass']);
const send = (ws, message) => { if (ws?.readyState === WebSocket.OPEN) ws.send(JSON.stringify(message)); };
const error = (ws, code, msg) => send(ws, { type: 'error', code, msg });

// UDP connect sends no packets; it asks the OS which local interface it would use.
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
  const ips = Object.values(os.networkInterfaces()).flat()
    .filter(i => i && !i.internal && i.family === 'IPv4').map(i => i.address);
  // Prefer a private LAN address over VPN/virtual adapters (VMware, WSL, Tailscale).
  const priv = ips.find(a => a.startsWith('192.168.') || a.startsWith('10.') || /^172\.(1[6-9]|2\d|3[01])\./.test(a));
  return priv || ips[0] || '127.0.0.1';
}

function createRoom(code) {
  const room = { code, sockets: new Set(), emptySince: Date.now() };
  const players = new Map();
  let phase = 'lobby', resumePhase = null, game = null, maps = [], mapId = null;
  let teams = [], nextTeam = 1, starting = false, closed = false;
  const connected = () => game?.readyState === WebSocket.OPEN;
  const broadcast = message => { for (const ws of room.sockets) if (ws.role !== 'game') send(ws, message); };
  const matchPlayers = () => [...players.values()].map(({ name, teamId }) => ({ name, teamId }));
  function lobby(ws) {
    send(ws, { type: 'lobby_state', players: [...players.values()].map(({ name, teamId, socket }) => ({ name, teamId, connected: socket?.readyState === WebSocket.OPEN })),
      teams, phase, mapId, maps, screenConnected: connected(), you: ws.player ? { name: ws.player.name, teamId: ws.player.teamId } : null });
  }
  // The screen (role=game) gets lobby snapshots too, so Unity can show the roster filling up in its lobby.
  function snapshots() { for (const ws of room.sockets) lobby(ws); }
  function teamUpdate() {
    for (const team of teams) team.members = [...players.values()].filter(p => p.teamId === team.id).map(p => p.name);
    teams = teams.filter(t => t.members.length);
    broadcast({ type: 'team_update', teams });
    if (game) lobby(game);
    snapshots();
  }
  function clearAbsences() { for (const p of players.values()) { clearTimeout(p.leftTimeout); p.leftTimeout = null; } }
  function scheduleLeft(player) {
    clearTimeout(player.leftTimeout);
    if (player.socket || phase !== 'playing' || player.leftSent) return;
    player.leftTimeout = setTimeout(() => {
      if (phase === 'playing' && !player.socket && players.get(player.name.toLowerCase()) === player) {
        send(game, { type: 'player_left', name: player.name });
        player.leftSent = true;
      }
    }, Math.max(1, 10001 - (Date.now() - player.disconnectedAt)));
    player.leftTimeout.unref();
  }
  function route(msg) {
    if (msg.to === undefined) broadcast(msg);
    else if (msg.to === 'host') { for (const ws of room.sockets) if (ws.role === 'host') send(ws, msg); }
    else if (typeof msg.to === 'string') send(players.get(msg.to.toLowerCase())?.socket, msg);
  }
  room.onConnection = ws => {
    ws.on('error', () => {});
    if (ws.role === 'game') {
      const old = game;
      game = ws;
      if (old) old.close(1000, 'Screen replaced');
      send(ws, { type: 'welcome', phase: phase === 'paused' ? resumePhase : phase, players: matchPlayers(), teams, mapId });
      snapshots();
    } else lobby(ws);
    ws.on('close', () => {
      if (closed) return;
      if (ws === game) {
        game = null;
        if (phase === 'countdown' || phase === 'playing') {
          resumePhase = phase; phase = 'paused'; clearAbsences();
          broadcast({ type: 'phase', phase, reason: 'no_screen' });
        }
        starting = false;
        snapshots();
      }
      const player = ws.player;
      if (player?.socket === ws) {
        player.socket = null; player.disconnectedAt = Date.now();
        scheduleLeft(player); snapshots();
      }
    });
    ws.on('message', (data, isBinary) => {
      if (isBinary) { ws.close(1003, 'JSON text required'); return; }
      let msg;
      try { msg = JSON.parse(data.toString()); } catch { ws.close(1007, 'Invalid JSON'); return; }
      if (!msg || typeof msg !== 'object' || Array.isArray(msg) || typeof msg.type !== 'string') { ws.close(1008, 'Message type required'); return; }
      const now = Date.now();
      if (ws.role === 'game') {
        if (ws !== game || !relayTypes.has(msg.type)) return;
        if (msg.type === 'map_list') {
          if (!Array.isArray(msg.maps) || msg.maps.some(m => !m || !mapIds.has(m.id) || ['name', 'desc', 'thumb'].some(k => typeof m[k] !== 'string')) || new Set(msg.maps.map(m => m.id)).size !== msg.maps.length) return;
          maps = msg.maps.map(({ id, name, desc, thumb }) => ({ id, name, desc, thumb }));
          if (!maps.some(m => m.id === mapId)) mapId = maps[0]?.id || null;
          snapshots();
        }
        if (msg.type === 'phase') {
          if (!['countdown', 'playing', 'over', 'lobby'].includes(msg.phase)) return;
          // Reset owns return to lobby; stale screen phases cannot restart an idle room.
          if (msg.phase === 'lobby' ? phase !== 'lobby' : phase === 'lobby' && !starting) return;
          phase = msg.phase; resumePhase = null; starting = false;
          if (phase === 'playing') for (const p of players.values()) scheduleLeft(p);
          else clearAbsences();
        }
        if (msg.type === 'game_over') { phase = 'over'; starting = false; resumePhase = null; clearAbsences(); }
        // A missing destination must never turn private player state into a broadcast.
        if (msg.type === 'player_state' && (typeof msg.to !== 'string' || msg.to === 'host')) return;
        route(msg);
        return;
      }
      if (ws.role === 'host') {
        // Host messages fan out to the whole room; cap them so a spamming host page can't flood everyone.
        ws.hostTimes = (ws.hostTimes || []).filter(t => now - t < 1000);
        if (ws.hostTimes.length >= 20) return;
        ws.hostTimes.push(now);
        if (msg.type === 'host_reset') {
          phase = 'lobby'; resumePhase = null; starting = false; clearAbsences();
          for (const p of players.values()) { p.leftSent = false; p.inputTimes = []; }
          send(game, { type: 'reset' });
          broadcast({ type: 'phase', phase: 'lobby', serverNowMs: now });
          snapshots();
        } else if (msg.type === 'host_kick') {
          const p = typeof msg.name === 'string' && players.get(msg.name.trim().toLowerCase());
          if (!p) return;
          clearTimeout(p.leftTimeout); players.delete(p.name.toLowerCase());
          if (phase === 'playing') send(game, { type: 'player_left', name: p.name });
          if (p.socket) { error(p.socket, 'kicked', 'You were removed by the host.'); p.socket.player = null; p.socket.close(1000, 'Kicked'); }
          teamUpdate();
        } else if (msg.type === 'host_start' || msg.type === 'host_select_map') {
          if (phase !== 'lobby' || starting) { error(ws, 'lobby_closed', 'Reset before changing the match.'); return; }
          if (msg.type === 'host_select_map') {
            if (!maps.some(m => m.id === msg.mapId)) { error(ws, 'bad_map', 'Choose a map reported by the screen.'); return; }
            mapId = msg.mapId; snapshots(); return;
          }
          if (!connected()) { error(ws, 'no_screen', 'Connect the Unity screen first.'); return; }
          if (teams.filter(t => t.members.length).length < 2) { error(ws, 'not_enough_teams', 'At least two populated teams are required.'); return; }
          if (!maps.some(m => m.id === mapId)) { error(ws, 'bad_map', 'Wait for the screen map list.'); return; }
          const durationSec = msg.durationSec === undefined ? 240 : msg.durationSec;
          if (typeof durationSec !== 'number' || !Number.isFinite(durationSec) || durationSec <= 0 || durationSec * 1000 > 2147483647) { ws.close(1008, 'Invalid durationSec'); return; }
          starting = true;
          for (const p of players.values()) { p.leftSent = false; p.inputTimes = []; }
          send(game, { type: 'match_start', mapId, durationSec, players: matchPlayers(), teams, serverNowMs: now });
        }
        return;
      }
      if (msg.type === 'hello') {
        const name = typeof msg.name === 'string' ? msg.name.trim() : '';
        if (!name || name.length > 16) { error(ws, 'bad_name', 'Use a name of 1–16 characters.'); return; }
        const key = name.toLowerCase();
        if (ws.player && ws.player.name.toLowerCase() !== key) { error(ws, 'bad_name', 'Reconnect to change your name.'); return; }
        let player = players.get(key);
        if (!player) {
          player = { name, teamId: null, socket: null, inputTimes: [], leftSent: false };
          players.set(key, player);
        }
        const joining = player.socket !== ws;
        if (player.socket && joining) player.socket.close(1000, 'Reconnected elsewhere');
        clearTimeout(player.leftTimeout); player.leftTimeout = null; player.leftSent = false;
        player.socket = ws; ws.player = player;
        snapshots();
        if (joining && phase === 'playing') send(game, { type: 'player_joined', name: player.name, teamId: player.teamId });
        return;
      }
      const player = ws.player;
      if (!player || player.socket !== ws) {
        if (!inputTypes.has(msg.type)) error(ws, 'bad_name', 'Send hello first.');
        return;
      }
      if (['create_team', 'join_team', 'leave_team'].includes(msg.type)) {
        if (phase !== 'lobby' || starting) { error(ws, 'lobby_closed', 'Teams can only change in the lobby.'); return; }
        if (msg.type === 'create_team') {
          const name = typeof msg.name === 'string' ? msg.name.trim() : '';
          if (!name || name.length > 80) { error(ws, 'bad_name', 'Use a team name of 1–80 characters.'); return; }
          if (teams.some(t => t.name.toLowerCase() === name.toLowerCase())) { error(ws, 'team_exists', 'That team already exists.'); return; }
          const index = nextTeam++;
          const team = { id: `t${index}`, name, color: palette[(index - 1) % palette.length], members: [] };
          teams.push(team); player.teamId = team.id;
        } else if (msg.type === 'join_team') {
          const team = teams.find(t => t.id === msg.teamId);
          if (!team) { error(ws, 'no_such_team', 'That team does not exist.'); return; }
          if (player.teamId !== team.id && team.members.length >= 5) { error(ws, 'team_full', 'Teams hold at most five players.'); return; }
          player.teamId = team.id;
        } else player.teamId = null;
        teamUpdate(); return;
      }
      if (!inputTypes.has(msg.type) || phase !== 'playing' || !connected()) return;
      player.inputTimes = player.inputTimes.filter(t => now - t < 1000);
      if (player.inputTimes.length >= 30) return;
      const input = { type: 'player_input', name: player.name, kind: msg.type, tMs: now };
      if (msg.move !== undefined) {
        if (!msg.move || !Number.isFinite(msg.move.x) || !Number.isFinite(msg.move.y) || Math.hypot(msg.move.x, msg.move.y) > 1.000001) return;
        input.move = { x: msg.move.x, y: msg.move.y };
      } else if (msg.type === 'input') return;
      if (msg.seq !== undefined) { if (!Number.isSafeInteger(msg.seq) || msg.seq < 0) return; input.seq = msg.seq; }
      player.inputTimes.push(now);
      send(game, input);
    });
  };
  room.close = () => { closed = true; clearAbsences(); for (const ws of room.sockets) ws.terminate(); };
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
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(JSON.stringify({ code }));
        return;
      }
      if (req.method !== 'GET' && req.method !== 'HEAD') { res.writeHead(405, { Allow: 'GET, HEAD' }).end(); return; }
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
          const target = roomParam && /^[A-Za-z]{4}$/.test(roomParam) ? `${joinUrl}/?room=${roomParam.toUpperCase()}` : joinUrl;
          const png = await QRCode.toBuffer(target, { type: 'png', width: 640, margin: 2 });
          res.writeHead(200, { 'Content-Type': 'image/png', 'Cache-Control': 'no-store' });
          res.end(req.method === 'HEAD' ? undefined : png);
          return;
        }
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(req.method === 'HEAD' ? undefined : JSON.stringify({ url: joinUrl }));
        return;
      }
      let relative = decodeURIComponent(url.pathname);
      if (relative === '/') relative = '/index.html';
      if (relative === '/host') relative = '/host.html';
      const file = path.resolve(phoneRoot, '.' + relative);
      if (!file.startsWith(phoneRoot + path.sep)) { res.writeHead(403).end(); return; }
      // Resolve symlinks too: static requests must never escape phone/.
      const real = await fs.realpath(file);
      if (!real.startsWith(phoneRoot + path.sep)) { res.writeHead(403).end(); return; }
      const body = await fs.readFile(real);
      res.writeHead(200, { 'Content-Type': mime[path.extname(real)] || 'application/octet-stream' });
      res.end(req.method === 'HEAD' ? undefined : body);
    } catch (error) {
      res.writeHead(error instanceof URIError ? 400 : ['ENOENT', 'ENOTDIR', 'EISDIR'].includes(error.code) ? 404 : 500).end();
    }
  });
  const wss = new WebSocketServer({ noServer: true, maxPayload: 16384 });
  server.on('upgrade', (req, socket, head) => {
    const url = new URL(req.url, 'http://localhost');
    const role = url.searchParams.get('role');
    if (url.pathname !== '/ws' || !['player', 'host', 'game'].includes(role)) { socket.destroy(); return; }
    const code = url.searchParams.get('room');
    const room = code && rooms.get(code.toUpperCase());
    wss.handleUpgrade(req, socket, head, ws => {
      if (!room) { error(ws, 'no_such_room', 'That room does not exist.'); ws.close(); return; }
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
        room.close(); rooms.delete(code);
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
  // When launched by the Unity app (HEIST_PARENT_PID), exit if that process goes away so no orphan keeps port 3000.
  const parentPid = Number(process.env.HEIST_PARENT_PID);
  if (parentPid) setInterval(() => { try { process.kill(parentPid, 0); } catch { console.log('Parent app exited, shutting down'); process.exit(0); } }, 2000).unref();
}
module.exports = { createServer };
