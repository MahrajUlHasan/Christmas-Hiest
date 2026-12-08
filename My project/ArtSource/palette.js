// Christmas Heist style sheet: master palette, players, items, world blocks.
// Run: node palette.js   (from My project/ArtSource). Uses the codixel core.
const P = require(process.env.CODIXEL || require("os").homedir() + "/.config/devin/skills/codixel/core/pixel.js");
const fs = require("fs"), path = require("path");
const OUT = path.join(__dirname, "out");
const H = (s) => { const n = parseInt(s.slice(1), 16); return P.rgb(n >> 16, (n >> 8) & 255, n & 255); };
const hexOf = (c) => "#" + [c & 255, (c >> 8) & 255, (c >> 16) & 255].map((v) => v.toString(16).padStart(2, "0")).join("");

// ---------- master palette (inspired by Lospec: ST 24 Christmas, Christmas 23, Gingerbread Joy)
const PAL = {
  // high-contrast night palette (refs: chunky-outline chibi elf, navy twitch badges, moonlit cabin)
  red:   ["#5a0f2a", "#a3153a", "#e8304a", "#ff6b6b", "#ffb3a7"],
  green: ["#0f3d2e", "#1f7a4a", "#2fbf6b", "#6fe08a", "#c8ffb0"],
  gold:  ["#7a3e0a", "#d9821b", "#ffb627", "#ffe066", "#fff7c2"],
  snow:  ["#7f93c9", "#b3c3ec", "#dbe6ff", "#f1f6ff", "#ffffff"],
  ice:   ["#1f4f9e", "#3b82f6", "#6ec1ff", "#aee6ff", "#e6fbff"],
  wood:  ["#2d1a12", "#5b3220", "#8a5030", "#c57a46", "#e8a86a"],
  stone: ["#141229", "#272748", "#3b3f6b", "#5a6190", "#8b93c2"],
  skin:  ["#c76b45", "#eaa273", "#ffd9b3"],
  night: ["#0d0a1e", "#1b1a3a", "#2b2a56", "#3d3c78", "#56569c"],
};
const C = {}; for (const k in PAL) C[k] = PAL[k].map(H);
const OUTLINE = H("#0d0a1e");
// team colors from shared/protocol.md, each turned into a 4-step ramp
const TEAMS = ["#e63946", "#2a9d8f", "#e9c46a", "#9b5de5", "#00b4d8", "#f15bb5"];
const teamRamp = (hex) => { const [h, s, l] = P.toHsl(H(hex)); return [P.col(P.hsl(h + 10, s * 0.9, Math.max(0.12, l - 0.3))), P.col(P.hsl(h, s, Math.max(0.2, l - 0.15))), H(hex), P.col(P.hsl(h - 10, s * 0.85, Math.min(0.9, l + 0.18)))]; };

const buf = (w, h) => new P.Buf(w, h);
const px = (b, x, y, c) => b.pset(x, y, c);
const rows = (b, x0, y0, art, map) => { art.forEach((row, j) => [...row].forEach((ch, i) => { if (map[ch]) px(b, x0 + i, y0 + j, map[ch]); })); };

// ---------- players: 16x24 elf, top-down 3/4 view, facing the camera
function elf(ramp, opt = {}) {
  const [t0, t1, t2, t3] = ramp, b = buf(16, 32); // 8 px of headroom for the carried gift
  const m = { o: OUTLINE, h: t2, H: t3, d: t1, D: t0, w: C.snow[4], W: C.snow[2], s: C.skin[2], S: C.skin[1], e: C.stone[0], g: C.gold[3], G: C.gold[1], b: C.wood[0], B: C.wood[1] };
  rows(b, 0, 8, [
    ".......ooo......",
    "......oHhho.....",
    ".....oHhhhdo....",
    ".....ohhhhdo....",
    "....ohhhhhddo...",
    "....oWwwwwwWo...",
    "...oWwwwwwwwWo..",
    "...osssssssso...",
    "...oseessseso...",
    "...ossssssSso...",
    "....oSssssSo....",
    ".....ossso......",
    "....oHhhhddo....",
    "...oHhhhhhddo...",
    "...ohhhhhhddo...",
    "..osohhhhdoso...",
    "..osohhhhdoso...",
    "...oobGGgbboo...",
    "....ohhhddo.....",
    "....ohh.ddo.....",
    "....oBB.BBo.....",
    "....oBB.BBo.....",
    "...obbo.obbo....",
    "...oooo.oooo....",
  ], m);
  if (opt.carrier) { // gift held above the head
    const g = gift(12); b.sprite(g, 1, -1);
  }
  return b;
}
// hat pom: tune a few pixels after the rows
function player(ramp, opt) { const b = elf(ramp, opt); if (!opt || !opt.carrier) { px(b, 7, 9, C.snow[4]); px(b, 8, 9, C.snow[4]); px(b, 7, 8, C.snow[2]); } return b; }

// ---------- gift box (the flag): size 12 (held) or 16 (on the ground / pedestal)
function gift(sz = 16) {
  const b = buf(sz, sz), r = C.red, g = C.gold, k = Math.round(sz / 16 * 2);
  const x0 = 1, x1 = sz - 1, lid = Math.round(sz * 0.36);
  b.rect(x0, lid, x1, sz - 1, r[2]);                 // box
  b.rect(x0, lid, x1, lid + k, r[3]);                // lid lit edge
  b.rect(x0, sz - 2 - k, x1, sz - 1, r[1]);          // bottom shade
  b.rect(x1 - k - 1, lid, x1, sz - 1, r[1]);         // right shade
  const rib = Math.max(2, Math.round(sz / 8));
  b.rect(Math.round(sz / 2 - rib / 2), lid, Math.round(sz / 2 + rib / 2), sz - 1, g[3]); // vertical ribbon
  b.rect(x0, lid + Math.round(sz * 0.3), x1, lid + Math.round(sz * 0.3) + rib, g[3]);     // horizontal ribbon
  // bow: two loops + knot
  const cx = sz / 2, by = lid - 1;
  b.blob(cx - 2.5 * sz / 16, by - 1, 2 * sz / 16 + 0.6, g[3]); b.blob(cx + 2.5 * sz / 16, by - 1, 2 * sz / 16 + 0.6, g[3]);
  b.blob(cx - 2.5 * sz / 16, by - 1, 0.9, g[4]); b.blob(cx + 2.5 * sz / 16, by - 1, 0.9, g[4]);
  b.rect(cx - 1, by - 1, cx + 1, by + 1, g[1]);
  return P.selout(b, r[3], r[0]);
}

// ---------- items 16x16 (ids match shared/items.json)
const items = {};
items.candy_cane = () => { const b = buf(16, 16), w = C.snow[4], r = C.red[2];
  const pts = [[11, 14], [11, 13], [11, 12], [11, 11], [11, 10], [11, 9], [11, 8], [11, 7], [11, 6], [10, 4], [8, 3], [6, 3], [4, 4], [3, 6], [3, 7]];
  pts.forEach(([x, y], i) => { const c = (i >> 1) % 2 ? r : w; b.rect(x, y, x + 2, y + 2, c); });
  return P.selout(b, C.snow[4], C.red[0]); };
items.snowball = () => { const b = buf(16, 16); b.blob(8, 8.5, 5.6, C.snow[3]); b.blob(6.5, 6.5, 2.8, C.snow[4]); b.blob(9.5, 10.5, 3.2, C.snow[2], 0.6); px(b, 10, 11, C.ice[3]); px(b, 5, 9, C.ice[3]); return P.selout(b, C.snow[4], C.ice[0]); };
items.eggnog = () => { const b = buf(16, 16), c = C.gold, s = C.snow;
  b.rect(3, 5, 12, 14, s[3]); b.rect(3, 12, 12, 14, s[1]); b.rect(10, 5, 12, 14, s[2]);  // mug
  b.rect(12, 6, 15, 7, s[3]); b.rect(12, 12, 15, 13, s[1]); b.rect(14, 7, 15, 12, s[2]);  // handle: a C shape with a hole
  b.rect(4, 5, 11, 7, c[3]); b.rect(4, 5, 11, 6, c[4]);                                  // nog
  px(b, 6, 6, C.wood[2]); px(b, 8, 6, C.wood[2]);                                          // nutmeg
  b.rect(7, 2, 8, 5, C.wood[2]); px(b, 7, 1, C.wood[3]);                                  // cinnamon stick
  return P.selout(b, s[4], C.wood[0]); };
items.ice_patch = () => { const b = buf(16, 16); b.poly([[8, 3], [15, 9], [8, 13], [1, 9]], C.ice[3]); b.poly([[8, 4], [12, 8], [8, 10], [4, 8]], C.ice[4]); b.line(3, 9, 7, 6, C.ice[2]); b.line(9, 11, 12, 9, C.ice[2]); px(b, 10, 6, C.snow[4]); return P.selout(b, C.ice[4], C.ice[0]); };
items.tinsel_shield = () => { const b = buf(16, 16); b.ring(8, 8, 4.6, 1.6, C.gold[3]); b.ring(8, 8, 4.6, 1.6, C.gold[2], 0.35); for (const [x, y] of [[8, 2], [14, 8], [8, 14], [2, 8]]) { px(b, x, y, C.snow[4]); } px(b, 5, 4, C.red[3]); px(b, 11, 11, C.green[4]); px(b, 11, 4, C.ice[3]); px(b, 5, 11, C.red[3]); return P.selout(b, C.gold[4], C.gold[0]); };
items.mistletoe_trap = () => { const b = buf(16, 16), g = C.green;
  b.poly([[7, 8], [2, 5], [1, 9], [4, 12]], g[2]); b.poly([[9, 8], [14, 5], [15, 9], [12, 12]], g[2]); // leaves
  b.line(3, 7, 6, 9, g[3]); b.line(13, 7, 10, 9, g[3]);
  b.rect(7, 4, 9, 9, g[1]);                                                                         // stem
  b.blob(6.5, 11.5, 1.6, C.snow[3]); b.blob(9.5, 11.5, 1.6, C.snow[3]); b.blob(8, 13, 1.6, C.snow[3]); px(b, 6, 11, C.snow[4]); px(b, 9, 11, C.snow[4]); // berries
  b.rect(6, 2, 10, 4, C.red[2]); b.rect(7, 3, 9, 4, C.red[1]); px(b, 5, 2, C.red[3]); px(b, 10, 2, C.red[3]); // bow
  return P.selout(b, g[4], g[0]); };
items.coal = () => { const b = buf(16, 16), s = C.stone; b.poly([[3, 7], [6, 3], [11, 3], [14, 8], [12, 13], [5, 13]], s[1]); b.poly([[6, 5], [10, 4], [12, 8], [8, 7]], s[2]); b.poly([[5, 9], [9, 8], [11, 12], [6, 12]], s[0]); px(b, 7, 5, s[3]); px(b, 10, 10, C.red[3]); px(b, 11, 11, C.red[2]); return P.selout(b, s[3], s[0]); };
items.reindeer_bell = () => { const b = buf(16, 16), g = C.gold; b.rect(6, 1, 10, 4, C.red[2]); b.rect(7, 2, 9, 3, C.red[1]); // strap
  b.blob(8, 8.5, 4.6, g[2]); b.rect(3, 10, 13, 12, g[1]); b.blob(6.5, 7, 1.8, g[3]); px(b, 6, 6, g[4]); b.rect(7, 12, 9, 14, g[0]); b.line(8, 8, 8, 11, g[0]); return P.selout(b, g[4], g[0]); };
items.santa_sack = () => { const b = buf(16, 16), r = C.red; b.poly([[8, 3], [12, 5], [14, 10], [12, 14], [4, 14], [2, 10], [4, 5]], r[2]); b.poly([[9, 6], [13, 9], [12, 13], [9, 13]], r[1]); b.poly([[5, 5], [7, 5], [5, 10], [3, 9]], r[3]); b.rect(6, 2, 10, 4, C.gold[3]); b.rect(7, 0, 9, 2, C.gold[2]); return P.selout(b, r[3], r[0]); };
items.gift = () => gift(16);

// ---------- world blocks 16x16 (and a 32x32 tree)
const speckle = (b, pal, n, seed) => { const r = P.rng(seed); for (let i = 0; i < n; i++) px(b, (r() * b.w) | 0, (r() * b.h) | 0, pal); };
const tiles = {};
tiles.snow = () => { const b = buf(16, 16); b.rect(0, 0, 16, 16, C.snow[3]); speckle(b, C.snow[4], 10, 1); speckle(b, C.snow[2], 6, 2); return b; };
tiles.snow_packed = () => { const b = buf(16, 16); b.rect(0, 0, 16, 16, C.snow[2]); speckle(b, C.snow[1], 9, 3); speckle(b, C.snow[3], 5, 4); b.line(2, 13, 6, 13, C.snow[1]); b.line(9, 4, 13, 4, C.snow[1]); return b; };
tiles.snow_drift = () => { const b = tiles.snow(); b.blob(8, 10, 6.5, C.snow[4], 1, 0, 0.6); b.blob(7, 9, 4, C.snow[3], 1, 0, 0.6); b.ring(8, 10, 6.5, 1, C.snow[1], 1, 0.6); b.rect(0, 0, 16, 5, C.snow[3]); return b; };
tiles.ice = () => { const b = buf(16, 16); b.rect(0, 0, 16, 16, C.ice[3]); b.line(1, 12, 6, 7, C.ice[4]); b.line(6, 7, 9, 6, C.ice[4]); b.line(10, 14, 14, 9, C.ice[2]); b.line(3, 2, 5, 2, C.ice[4]); speckle(b, C.ice[2], 5, 5); return b; };
const _woodFloorOld = () => { const b = buf(16, 16), w = C.wood; b.rect(0, 0, 16, 16, w[3]); for (let y = 0; y < 16; y += 4) { b.rect(0, y, 16, y + 1, w[1]); b.rect(0, y + 1, 16, y + 2, w[4]); } b.rect(5, 1, 6, 4, w[1]); b.rect(11, 5, 12, 8, w[1]); b.rect(2, 9, 3, 12, w[1]); b.rect(13, 13, 14, 16, w[1]); return b; };
const _woodLightOld = () => { const b = buf(16, 16), w = C.wood; b.rect(0, 0, 16, 16, w[4]); for (let y = 0; y < 16; y += 4) { b.rect(0, y, 16, y + 1, w[2]); b.rect(0, y + 1, 16, y + 2, C.gold[4]); } b.rect(7, 1, 8, 4, w[2]); b.rect(2, 9, 3, 12, w[2]); b.rect(12, 13, 13, 16, w[2]); return b; }; // high-ground floor (mezzanine, rooftops planking)
tiles.conveyor = () => { const b = buf(16, 16), s = C.stone; b.rect(0, 0, 16, 16, s[1]); b.rect(0, 0, 16, 2, s[3]); b.rect(0, 14, 16, 16, s[3]); b.rect(0, 2, 16, 3, s[0]); b.rect(0, 13, 16, 14, s[0]); for (const x of [2, 9]) { b.line(x, 5, x + 3, 8, C.gold[3]); b.line(x, 11, x + 3, 8, C.gold[3]); } return b; };
tiles.wall_brick = () => { const b = buf(16, 16), r = C.red, s = C.stone; b.rect(0, 0, 16, 16, s[3]); for (let y = 0; y < 16; y += 4) { const off = (y / 4) % 2 ? 4 : 0; for (let x = -4; x < 16; x += 8) { b.rect(x + off + 1, y + 1, x + off + 7, y + 4, r[1]); b.rect(x + off + 1, y + 1, x + off + 7, y + 2, r[2]); } } b.rect(0, 0, 16, 3, C.snow[3]); b.rect(0, 3, 16, 4, C.snow[2]); px(b, 4, 4, C.snow[2]); px(b, 11, 4, C.snow[2]); return b; };
tiles.wall_log = () => { const b = buf(16, 16), w = C.wood; b.rect(0, 0, 16, 16, w[1]); for (let y = 0; y < 16; y += 5) { b.rect(0, y, 16, y + 4, w[2]); b.rect(0, y + 1, 16, y + 2, w[3]); b.rect(0, y + 4, 16, y + 5, w[0]); } b.rect(0, 0, 16, 2, C.snow[3]); return b; };
tiles.table = () => { const b = buf(16, 16), w = C.wood; b.rect(1, 2, 15, 13, w[3]); b.rect(1, 2, 15, 3, w[4]); b.rect(1, 12, 15, 13, w[1]); b.rect(1, 13, 3, 16, w[1]); b.rect(13, 13, 15, 16, w[1]); b.rect(3, 5, 7, 9, C.green[3]); b.rect(3, 5, 7, 6, C.green[4]); b.rect(9, 6, 13, 10, C.red[2]); b.rect(10, 6, 12, 10, C.gold[3]); return P.selout(b, w[4], w[0]); };
tiles.pedestal = () => { const b = buf(16, 16), s = C.stone; b.blob(8, 9, 7, s[3], 1, 0, 0.75); b.blob(8, 8, 7, s[4], 1, 0, 0.75); b.blob(8, 8, 5, C.red[2], 1, 0, 0.75); b.ring(8, 8, 5, 1, C.gold[3], 1, 0.75); b.ring(8, 8, 7, 1, s[2], 1, 0.75); for (const [x, y] of [[8, 3], [13, 8], [8, 13], [3, 8]]) px(b, x, y, C.gold[4]); return b; };
tiles.ramp = () => { // stone stairs going up (away from camera): treads lighter toward the top, risers dark, snow on the top step
  const b = buf(16, 16), s = C.stone, sn = C.snow;
  for (let i = 0; i < 4; i++) { const y = 12 - i * 4; b.rect(0, y, 16, y + 2, [s[2], s[3], s[3], sn[2]][i]); b.rect(0, y + 2, 16, y + 4, [s[0], s[1], s[1], s[2]][i]); }
  b.rect(0, 0, 16, 1, sn[3]); b.rect(0, 0, 2, 16, s[0]); b.rect(14, 0, 16, 16, s[0]);
  return b; };
tiles.ledge = () => { const b = tiles.snow(); b.rect(0, 10, 16, 11, C.snow[1]); b.rect(0, 11, 16, 16, C.stone[2]); b.rect(0, 11, 16, 12, C.stone[3]); for (let x = 1; x < 16; x += 5) b.rect(x, 12, x + 1, 16, C.stone[1]); b.rect(0, 15, 16, 16, C.stone[0]); return b; };
tiles.snow_fort = () => { const b = buf(16, 16), s = C.snow; b.rect(0, 0, 16, 16, s[2]); for (let y = 0; y < 16; y += 5) { const off = (y / 5) % 2 ? 4 : 0; for (let x = -4; x < 16; x += 8) { b.rect(x + off + 1, y + 1, x + off + 7, y + 5, s[3]); b.rect(x + off + 1, y + 1, x + off + 7, y + 2, s[4]); } } b.rect(0, 0, 16, 1, s[4]); return b; };
tiles.roof = () => { const b = buf(16, 16), r = C.red; b.rect(0, 0, 16, 16, r[1]); for (let y = 0; y < 16; y += 4) { const off = (y / 4) % 2 ? 2 : 0; for (let x = -2; x < 16; x += 4) { b.rect(x + off, y, x + off + 3, y + 3, r[2]); b.rect(x + off, y, x + off + 3, y + 1, r[3]); } } b.rect(0, 0, 16, 2, C.snow[3]); speckle(b, C.snow[3], 6, 8); return b; };
tiles.plank = () => { const b = buf(16, 16), w = C.wood; b.rect(0, 4, 16, 12, w[3]); b.rect(0, 4, 16, 5, w[4]); b.rect(0, 11, 16, 12, w[1]); b.rect(0, 7, 16, 8, w[2]); b.rect(0, 12, 16, 13, w[0]); px(b, 2, 6, w[1]); px(b, 13, 9, w[1]); return b; };
tiles.chimney = () => { const b = buf(16, 16), r = C.red, s = C.stone; b.rect(3, 3, 13, 16, r[1]); for (let y = 3; y < 16; y += 3) { const off = (y / 3) % 2 ? 2 : 0; for (let x = 3; x < 13; x += 4) b.rect(x + off, y + 1, Math.min(13, x + off + 3), y + 3, r[2]); } b.rect(2, 1, 14, 4, s[3]); b.rect(2, 1, 14, 2, C.snow[3]); b.rect(4, 2, 12, 3, s[0]); b.rect(10, 3, 13, 16, r[0]); return P.selout(b, r[3], s[0]); };
tiles.tree = () => { const b = buf(32, 32), g = C.green; b.rect(14, 26, 18, 31, C.wood[1]);
  const tiers = [[16, 26, 12], [16, 19, 9.5], [16, 12, 7]];
  for (const [cx, cy, r] of tiers) { b.poly([[cx, cy - r * 1.2], [cx + r, cy], [cx - r, cy]], g[1]); b.poly([[cx, cy - r * 1.2], [cx + r * 0.6, cy - 1], [cx - 1, cy - 1]], g[2]); b.poly([[cx, cy - r * 1.2], [cx + r * 0.25, cy - 1], [cx - r * 0.1, cy - 1]], g[3]); b.line(cx - r + 1, cy - 1, cx + r - 1, cy - 1, C.snow[3]); }
  const lights = [[12, 25], [18, 24], [22, 25], [13, 18], [19, 17], [15, 11], [17, 10], [14, 23], [20, 20]];
  lights.forEach(([x, y], i) => px(b, x, y, [C.red[3], C.gold[3], C.ice[3]][i % 3]));
  b.poly([[16, 1], [17, 3], [19, 3], [17.5, 4.5], [18, 6.5], [16, 5.5], [14, 6.5], [14.5, 4.5], [13, 3], [15, 3]], C.gold[3]); px(b, 16, 4, C.gold[4]);
  return P.selout(b, g[4], g[0]); };

// ---------- indoor floors without wood: dark slate tiles, red carpet (high ground / runners), stage boards
tiles.slate = () => { const b = buf(16, 16), s = C.stone; b.rect(0, 0, 16, 16, s[2]); for (const [x, y] of [[0, 0], [8, 8]]) { b.rect(x, y, x + 8, y + 8, s[2]); } for (const [x, y] of [[8, 0], [0, 8]]) b.rect(x, y, x + 8, y + 8, s[1]); b.rect(0, 0, 16, 1, s[3]); b.rect(0, 0, 1, 16, s[3]); b.rect(8, 8, 16, 9, s[3]); b.rect(8, 0, 9, 8, s[3]); speckle(b, s[3], 3, 21); return b; };
tiles.slate_dark = () => { const b = buf(16, 16), s = C.stone; b.rect(0, 0, 16, 16, s[1]); b.rect(0, 0, 16, 1, s[2]); b.rect(0, 0, 1, 16, s[2]); b.rect(8, 8, 16, 9, s[2]); b.rect(8, 0, 9, 8, s[2]); return b; };
tiles.carpet = () => { const b = buf(16, 16), r = C.red; b.rect(0, 0, 16, 16, r[2]); for (let y = 2; y < 16; y += 6) for (let x = 2; x < 16; x += 6) { px(b, x, y, r[3]); px(b, x + 1, y + 1, r[1]); } return b; };
tiles.carpet_edge = () => { const b = tiles.carpet(); b.rect(0, 14, 16, 16, C.gold[2]); b.rect(0, 13, 16, 14, C.gold[3]); return b; };
tiles.stage = () => { const b = buf(16, 16), r = C.red, g = C.gold; b.rect(0, 0, 16, 16, r[1]); for (let y = 0; y < 16; y += 4) { b.rect(0, y, 16, y + 1, r[0]); b.rect(0, y + 1, 16, y + 2, r[2]); } for (const [x, y] of [[3, 2], [11, 10]]) px(b, x, y, g[3]); return b; };
tiles.cobble_dark = () => { const b = buf(16, 16), s = C.stone; b.rect(0, 0, 16, 16, s[1]); for (let y = 0; y < 16; y += 4) { const off = (y / 4) % 2 ? 2 : 0; for (let x = -2; x < 16; x += 5) { b.rect(x + off, y, x + off + 4, y + 3, s[2]); px(b, x + off, y, s[3]); } } speckle(b, C.snow[3], 4, 11); return b; };
// 2.5D: a wall is a flat top (seen from above) plus a front face with a dark base; shadows fall on the floor below things
tiles.wall_top = () => { const b = buf(16, 16), s = C.stone; b.rect(0, 0, 16, 16, s[3]); b.rect(0, 0, 16, 1, s[4]); b.rect(0, 0, 1, 16, s[4]); b.rect(15, 0, 16, 16, s[1]); b.rect(0, 15, 16, 16, s[1]); b.rect(0, 0, 16, 4, C.snow[3]); b.rect(0, 4, 16, 5, C.snow[1]); px(b, 5, 5, C.snow[1]); px(b, 12, 5, C.snow[1]); return b; };
tiles.wall_face = () => { const b = buf(16, 16), r = C.red, s = C.stone; b.rect(0, 0, 16, 16, s[2]); for (let y = 0; y < 16; y += 4) { const off = (y / 4) % 2 ? 4 : 0; for (let x = -4; x < 16; x += 8) { b.rect(x + off + 1, y + 1, x + off + 7, y + 4, r[1]); b.rect(x + off + 1, y + 1, x + off + 7, y + 2, r[2]); } } b.rect(0, 13, 16, 16, s[0]); b.rect(0, 12, 16, 13, s[1]); return b; };
tiles.shadow_s = () => { const b = buf(16, 16); const c = P.rgb(13, 10, 30); for (let y = 0; y < 6; y++) for (let x = 0; x < 16; x++) if (P.bt(x, y) < (1 - y / 6) * 0.75) px(b, x, y, c); return b; }; // dither shadow cast downward by the thing above
tiles.shadow_blob = () => { const b = buf(16, 8); b.blob(8, 4, 6.5, P.rgb(13, 10, 30), 0.6, 0, 0.5); return b; }; // under players / props

// ---------- props for The Woods and the Christmas Market
tiles.cobble = () => { const b = buf(16, 16), s = C.stone; b.rect(0, 0, 16, 16, s[2]); for (let y = 0; y < 16; y += 4) { const off = (y / 4) % 2 ? 2 : 0; for (let x = -2; x < 16; x += 5) { b.rect(x + off, y, x + off + 4, y + 3, s[3]); px(b, x + off, y, s[4]); } } speckle(b, C.snow[3], 5, 11); return b; };
tiles.snow_path = () => { const b = tiles.snow(); speckle(b, C.snow[1], 14, 12); b.blob(5, 6, 2, C.snow[1], 0.7); b.blob(11, 11, 2, C.snow[1], 0.7); return b; };
tiles.stump = () => { const b = buf(16, 16), w = C.wood; b.blob(8, 7, 6, w[2], 1, 0, 0.7); b.rect(2, 7, 14, 13, w[1]); b.blob(8, 7, 6, w[3], 1, 0, 0.7); b.ring(8, 7, 3.5, 1, w[2], 1, 0.7); b.ring(8, 7, 1.5, 1, w[2], 1, 0.7); b.blob(8, 5, 5, C.snow[3], 0.5, 0, 0.5); return P.selout(b, w[4], w[0]); };
tiles.bush = () => { const b = buf(16, 16), g = C.green; b.blob(8, 10, 6.5, g[1], 1, 0, 0.75); b.blob(6, 8, 4.5, g[2], 1, 0, 0.8); b.blob(10, 9, 3.5, g[2], 1, 0, 0.8); b.blob(6, 6, 3.5, C.snow[3], 1, 0, 0.5); b.blob(11, 7, 2.5, C.snow[3], 1, 0, 0.5); px(b, 4, 11, C.red[3]); px(b, 10, 12, C.red[3]); px(b, 8, 9, C.red[3]); return P.selout(b, g[4], g[0]); };
tiles.fence = () => { const b = buf(16, 16), w = C.wood; b.rect(0, 6, 16, 8, w[3]); b.rect(0, 11, 16, 13, w[3]); for (const x of [2, 8, 13]) { b.rect(x, 3, x + 2, 16, w[2]); b.rect(x, 3, x + 2, 4, C.snow[3]); px(b, x, 4, w[3]); } b.rect(0, 6, 16, 7, w[4]); return P.selout(b, w[4], w[0]); };
tiles.log_pile = () => { const b = buf(16, 16), w = C.wood; for (const [x, y] of [[3, 11], [8, 11], [13, 11], [5.5, 7], [10.5, 7], [8, 3.5]]) { b.blob(x, y, 2.6, w[2]); b.blob(x, y, 1.4, w[4]); px(b, x, y, w[1]); } b.rect(0, 14, 16, 16, C.snow[3]); return P.selout(b, w[4], w[0]); };
tiles.lamp_post = () => { const b = buf(16, 32), s = C.stone, g = C.gold; b.rect(7, 8, 9, 30, s[1]); b.rect(5, 29, 11, 32, s[1]); b.rect(5, 29, 11, 30, s[3]); b.rect(4, 2, 12, 9, s[1]); b.rect(5, 3, 11, 8, g[3]); b.rect(6, 4, 10, 7, g[4]); b.rect(6, 0, 10, 2, s[2]); b.rect(5, 1, 11, 2, C.snow[3]); b.ring(8, 12, 3, 1, C.green[2]); px(b, 8, 9, C.red[2]); return P.selout(b, s[3], s[0]); };
tiles.snowman = () => { const b = buf(16, 32), s = C.snow; b.blob(8, 24, 6.5, s[3]); b.blob(8, 13, 4.8, s[3]); b.blob(6, 22, 3, s[4], 0.6); b.blob(6.5, 11.5, 2, s[4], 0.6); b.blob(10, 26, 3, s[2], 0.5); b.rect(5, 5, 11, 6, C.stone[0]); b.rect(6, 1, 10, 5, C.stone[0]); b.rect(5, 15, 11, 18, C.red[2]); b.rect(9, 17, 11, 22, C.red[2]); px(b, 6, 11, C.stone[0]); px(b, 10, 11, C.stone[0]); b.rect(8, 12, 10, 13, C.gold[2]); px(b, 10, 12, C.gold[1]); px(b, 8, 21, C.stone[0]); px(b, 8, 24, C.stone[0]); px(b, 8, 27, C.stone[0]); b.line(2, 18, 1, 14, C.wood[1]); b.line(14, 18, 15, 14, C.wood[1]); return P.selout(b, s[4], C.ice[0]); };
tiles.candy_pole = () => { const b = buf(16, 32); for (let y = 4; y < 30; y++) { const on = ((y + 0) % 6) < 3; b.rect(6, y, 10, y + 1, on ? C.red[2] : C.snow[4]); px(b, 6, y, on ? C.red[3] : C.snow[4]); px(b, 9, y, on ? C.red[1] : C.snow[2]); } b.blob(8, 3, 2.6, C.gold[3]); px(b, 7, 2, C.gold[4]); b.rect(4, 29, 12, 32, C.snow[3]); b.rect(4, 29, 12, 30, C.snow[4]); return P.selout(b, C.snow[4], C.red[0]); };
tiles.stall = (awning = "red") => { const b = buf(32, 32), w = C.wood, a = awning === "red" ? C.red : C.green;
  b.rect(2, 14, 30, 30, w[2]); b.rect(2, 14, 30, 15, w[4]); b.rect(2, 24, 30, 30, w[1]); b.rect(3, 25, 29, 29, w[3]); // counter and front
  b.rect(1, 2, 31, 12, a[2]); for (let x = 1; x < 31; x += 6) b.rect(x, 2, x + 3, 12, C.snow[3]); b.rect(1, 2, 31, 3, a[3]); for (let x = 1; x < 31; x += 3) b.rect(x, 11, x + 2, 13, x % 6 ? C.snow[3] : a[2]); // striped awning
  b.rect(2, 12, 4, 25, w[1]); b.rect(28, 12, 30, 25, w[1]); // posts
  b.rect(0, 0, 32, 2, C.snow[3]); // snow on the roof
  for (let i = 0; i < 5; i++) { const x = 5 + i * 5; b.rect(x, 17, x + 3, 20, [C.red[2], C.gold[3], C.green[3], C.ice[3], C.red[3]][i]); px(b, x + 1, 16, C.gold[1]); } // goods on the counter
  b.rect(12, 21, 20, 23, C.gold[4]); b.rect(13, 22, 19, 23, C.gold[2]); // sign
  return P.selout(b, w[4], w[0]); };
tiles.stall_green = () => tiles.stall("green");
tiles.gingerbread = () => { const b = buf(32, 32), w = C.wood, s = C.snow; b.rect(4, 14, 28, 31, w[3]); b.rect(4, 14, 28, 15, w[4]); b.rect(24, 14, 28, 31, w[2]);
  b.poly([[2, 15], [16, 2], [30, 15]], w[2]); b.poly([[3, 14], [16, 3], [29, 14]], s[3]); b.poly([[6, 14], [16, 6], [26, 14]], w[2]); // roof with icing
  for (let x = 4; x < 28; x += 4) b.blob(x + 2, 15, 1.6, s[4]); // icing drips
  b.rect(13, 22, 19, 31, C.red[2]); b.rect(14, 23, 18, 31, C.red[1]); px(b, 17, 27, C.gold[3]); // door
  b.rect(7, 19, 11, 23, C.gold[4]); b.rect(21, 19, 25, 23, C.gold[4]); b.rect(9, 19, 10, 23, w[2]); b.rect(23, 19, 24, 23, w[2]); b.rect(7, 21, 11, 22, w[2]); b.rect(21, 21, 25, 22, w[2]); // windows
  for (const [x, y, c] of [[6, 17, C.red[3]], [12, 17, C.green[4]], [20, 17, C.ice[3]], [26, 17, C.red[3]], [16, 26, C.green[4]]]) px(b, x, y, c); // gumdrops
  return P.selout(b, w[4], w[0]); };
tiles.wreath = () => { const b = buf(16, 16), g = C.green; b.ring(8, 8, 3.5, 2.6, g[2]); b.ring(8, 8, 3.5, 2.6, g[3], 0.4); b.ring(8, 8, 3.5, 2.6, g[1], 0.25); for (const [x, y] of [[4, 6], [11, 5], [12, 11], [5, 12], [8, 3]]) px(b, x, y, C.red[3]); b.rect(6, 12, 10, 14, C.red[2]); px(b, 5, 13, C.red[3]); px(b, 10, 13, C.red[3]); return P.selout(b, g[4], g[0]); };
tiles.pine_small = () => { const b = buf(16, 24), g = C.green; b.rect(7, 20, 9, 24, C.wood[1]); for (const [cy, r] of [[20, 6.5], [14, 5], [8, 3.5]]) { b.poly([[8, cy - r * 1.2], [8 + r, cy], [8 - r, cy]], g[1]); b.poly([[8, cy - r * 1.2], [8 + r * 0.5, cy - 1], [7, cy - 1]], g[2]); b.line(8 - r + 1, cy - 1, 8 + r - 1, cy - 1, C.snow[3]); } return P.selout(b, g[4], g[0]); };
tiles.pond_edge = () => { const b = tiles.snow(); b.rect(0, 10, 16, 16, C.ice[3]); b.rect(0, 10, 16, 11, C.ice[4]); b.rect(0, 9, 16, 10, C.snow[1]); return b; };

// status icons 8x8
const icons = {};
icons.stunned = () => { const b = buf(8, 8); for (const [x, y] of [[1, 2], [6, 1], [4, 6]]) { px(b, x, y, C.gold[3]); px(b, x - 1, y, C.gold[2]); px(b, x + 1, y, C.gold[2]); px(b, x, y - 1, C.gold[2]); px(b, x, y + 1, C.gold[2]); } return b; };
icons.frozen = () => { const b = buf(8, 8); b.line(4, 0, 4, 7, C.ice[4]); b.line(0, 4, 7, 4, C.ice[4]); b.line(1, 1, 6, 6, C.ice[3]); b.line(6, 1, 1, 6, C.ice[3]); return b; };
icons.reversed = () => { // two red arrows pointing at each other: left <-> right swapped
  const b = buf(8, 8), r = C.red[3]; b.line(0, 3, 7, 3, r); b.line(0, 5, 7, 5, r); px(b, 1, 2, r); px(b, 1, 4, r); px(b, 6, 4, r); px(b, 6, 6, r); return b; };
icons.shielded = () => { const b = buf(8, 8); b.ring(4, 4, 2.4, 1.2, C.gold[3]); px(b, 4, 1, C.snow[4]); return b; };
icons.sped = () => { const b = buf(8, 8); b.line(1, 2, 6, 2, C.gold[3]); b.line(0, 4, 5, 4, C.gold[4]); b.line(1, 6, 6, 6, C.gold[3]); return b; };
icons.grace = () => { const b = buf(8, 8); b.line(4, 0, 4, 7, C.gold[4]); b.line(0, 4, 7, 4, C.gold[4]); px(b, 2, 2, C.gold[3]); px(b, 6, 2, C.gold[3]); px(b, 2, 6, C.gold[3]); px(b, 6, 6, C.gold[3]); return b; };

// ---------- render everything
fs.mkdirSync(OUT, { recursive: true });
const swatches = Object.entries(PAL).map(([name, cols]) => { const b = buf(cols.length * 8, 8); cols.forEach((c, i) => b.rect(i * 8, 0, i * 8 + 8, 8, H(c))); return { buf: b, label: name, scale: 4 }; });
const teamSw = TEAMS.map((t, i) => { const r = teamRamp(t), b = buf(32, 8); r.forEach((c, j) => b.rect(j * 8, 0, j * 8 + 8, 8, c)); return { buf: b, label: "team " + (i + 1), scale: 4 }; });
const players = TEAMS.map((t, i) => ({ buf: player(teamRamp(t)), label: "t" + (i + 1), scale: 4 }));
players.push({ buf: player(teamRamp(TEAMS[0]), { carrier: true }), label: "carrier", scale: 4 });
const itemSheet = Object.entries(items).map(([k, f]) => ({ buf: f(), label: k, scale: 4 }));
const tileSheet = Object.entries(tiles).map(([k, f]) => ({ buf: f(), label: k, scale: 4 }));
const iconSheet = Object.entries(icons).map(([k, f]) => ({ buf: f(), label: k, scale: 4 }));

// a small sample map so the blocks can be judged next to each other
function sample() {
  const W = 14, Hh = 9, m = buf(W * 16, Hh * 16);
  const t = { s: tiles.snow(), p: tiles.snow_packed(), i: tiles.ice(), w: tiles.slate(), c: tiles.conveyor(), B: tiles.wall_brick(), L: tiles.wall_log(), T: tiles.table(), P: tiles.pedestal(), r: tiles.ramp(), l: tiles.ledge(), F: tiles.snow_fort(), R: tiles.roof(), k: tiles.plank(), d: tiles.snow_drift() };
  const map = [
    "BBBBBBBBBBBBBB", "BwwwwwTwwwwwwB", "BwccccccccwrwB", "BwwwwwPwwwwwwB", "BwTwwwwwwwwTwB", "LLLLLLLLLLLLLL",
    "sssdsiiiiisdss", "ssFFsiiiiisFFs", "ssFlssssssslFs" ];
  map.forEach((row, y) => [...row].forEach((ch, x) => m.sprite(t[ch], x * 16, y * 16)));
  m.sprite(tiles.tree(), 0, 6 * 16 - 4); m.sprite(tiles.tree(), 12 * 16, 6 * 16 - 4);
  m.sprite(tiles.chimney(), 8 * 16, 0);
  m.sprite(items.gift(), 6 * 16, 3 * 16 - 6);
  m.sprite(player(teamRamp(TEAMS[0])), 3 * 16, 2 * 16); m.sprite(player(teamRamp(TEAMS[1]), { carrier: true }), 8 * 16, 3 * 16 + 4);
  m.sprite(player(teamRamp(TEAMS[2])), 5 * 16, 7 * 16); m.sprite(items.snowball(), 10 * 16, 7 * 16); m.sprite(items.candy_cane(), 2 * 16, 1 * 16);
  return m;
}

// full-size Workshop mock: 60x34 tiles = 960x544 at 1x (2x on a 1080p screen), 25 players
function workshopMock() {
  const W = 60, Hh = 34, m = buf(W * 16, Hh * 16), r = P.rng(42);
  const T = { w: tiles.slate(), B: tiles.wall_brick(), c: tiles.conveyor(), t: tiles.table(), P: tiles.pedestal(), r: tiles.ramp(), l: tiles.ledge(), s: tiles.carpet(), k: tiles.plank() };
  const g = Array.from({ length: Hh }, () => Array(W).fill("w"));
  const set = (x, y, ch) => { if (x >= 0 && y >= 0 && x < W && y < Hh) g[y][x] = ch; };
  const box = (x0, y0, x1, y1, ch) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) set(x, y, ch); };
  box(0, 0, W - 1, 0, "B"); box(0, Hh - 1, W - 1, Hh - 1, "B"); box(0, 0, 0, Hh - 1, "B"); box(W - 1, 0, W - 1, Hh - 1, "B");
  // mezzanine (high ground) across the top third, lighter floor to tell it apart, ledge along its front edge, two ramps
  box(14, 1, 45, 8, "s"); box(14, 9, 45, 9, "l"); set(18, 9, "r"); set(19, 9, "r"); set(40, 9, "r"); set(41, 9, "r");
  box(26, 3, 33, 5, "t"); // long wrapping table on the mezzanine
  // two conveyor belts crossing the floor
  box(6, 16, 53, 16, "c"); box(6, 24, 53, 24, "c");
  // work tables as obstacles
  for (const [x, y] of [[8, 12], [50, 12], [8, 29], [50, 29], [20, 20], [38, 20], [29, 12], [29, 29], [14, 26], [44, 26]]) box(x, y, x + 1, y, "t");
  // pillars (brick) for chokepoints
  for (const [x, y] of [[12, 20], [47, 20], [24, 30], [35, 30], [24, 12], [35, 12]]) set(x, y, "B");
  set(29, 20, "P"); set(30, 20, "P"); // pedestal (2 tiles wide)
  g.forEach((row, y) => row.forEach((ch, x) => m.sprite(T[ch], x * 16, y * 16)));
  m.sprite(items.gift(), 29 * 16 + 8, 19 * 16 + 4);
  // trees in the corners, item spawns
  for (const [x, y] of [[1, 1], [W - 3, 1], [1, Hh - 3], [W - 3, Hh - 3]]) m.sprite(tiles.tree(), x * 16, y * 16 - 8);
  const spawns = [[10, 10], [49, 10], [29, 2], [5, 20], [54, 20], [29, 27], [16, 14], [43, 14], [16, 32], [43, 32]];
  const itemList = Object.keys(items).filter((k) => k !== "gift");
  spawns.forEach(([x, y], i) => m.sprite(items[itemList[i % itemList.length]](), x * 16, y * 16));
  // 25 players: 5 teams x 5, each team clustered near its spawn zone, one carrier
  const zones = [[3, 12], [52, 12], [3, 27], [52, 27], [27, 32]];
  zones.forEach(([zx, zy], ti) => { for (let i = 0; i < 5; i++) { const x = zx + ((r() * 5) | 0), y = zy + ((r() * 3) | 0) - 1; m.sprite(player(teamRamp(TEAMS[ti]), { carrier: ti === 0 && i === 0 }), x * 16, y * 16 - 16); } });
  // a few players mid-field chasing
  [[28, 21, 1], [31, 22, 2], [27, 19, 3], [33, 18, 4]].forEach(([x, y, t]) => m.sprite(player(teamRamp(TEAMS[t])), x * 16, y * 16 - 16));
  return m;
}

const section = (label, items, cols) => ({ buf: P.sheet(items, { cols, gap: 10 }), label, scale: 1 });
const sheet = P.sheet([
  section("1. master palette + team ramps", [...swatches, ...teamSw], 7),
  section("2. players 16x32 (one base elf, tinted per team)", players, 7),
  section("3. items 16x16", itemSheet, 10),
  section("4. status icons 8x8", iconSheet, 6),
  section("5. world blocks 16x16 (tree 32x32)", tileSheet, 9),
  section("6. sample scene, 3x (1x map = 224x144)", [{ buf: sample(), scale: 3 }], 1),
  section("7. workshop mock at 1x: 60x34 tiles = 960x544, 29 players (2x on a 1080p screen)", [{ buf: workshopMock(), scale: 1 }], 1),
], { cols: 1, gap: 16 });
P.save(sheet, path.join(OUT, "style-sheet.png"));
P.save(workshopMock(), path.join(OUT, "map-workshop-mock.png"));

// individual assets for Unity / phone
for (const [k, f] of Object.entries(items)) P.save(f(), path.join(OUT, `item_${k}.png`));
for (const [k, f] of Object.entries(tiles)) P.save(f(), path.join(OUT, `tile_${k}.png`));
for (const [k, f] of Object.entries(icons)) P.save(f(), path.join(OUT, `icon_${k}.png`));
TEAMS.forEach((t, i) => { P.save(player(teamRamp(t)), path.join(OUT, `player_t${i + 1}.png`)); P.save(player(teamRamp(t), { carrier: true }), path.join(OUT, `player_t${i + 1}_carrier.png`)); });
P.save(sample(), path.join(OUT, "sample-scene.png"));
fs.writeFileSync(path.join(OUT, "palette.json"), JSON.stringify({ ramps: PAL, teams: Object.fromEntries(TEAMS.map((t, i) => ["t" + (i + 1), teamRamp(t).map(hexOf)])), outline: "#121a16" }, null, 2));
console.log("wrote", OUT);
