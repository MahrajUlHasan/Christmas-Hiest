// Animated elf sprites for Christmas Heist. One sheet per team, 16x32 frames.
// Rows = clips (see CLIPS), columns = frames. Side clips face RIGHT; Unity flips X for left.
// Run: node characters.js   -> out/characters/player_t{n}.png + player_sheet.json
const P = require(process.env.CODIXEL || require("os").homedir() + "/.config/devin/skills/codixel/core/pixel.js");
const fs = require("fs"), path = require("path");
const OUT = path.join(__dirname, "out", "characters");
const H = (s) => { const n = parseInt(s.slice(1), 16); return P.rgb(n >> 16, (n >> 8) & 255, n & 255); };
const PAL = JSON.parse(fs.readFileSync(path.join(__dirname, "out", "palette.json"), "utf8"));
const C = {}; for (const k in PAL.ramps) C[k] = PAL.ramps[k].map(H);
const OUTLINE = H(PAL.outline);
const TEAMS = Object.entries(PAL.teams).map(([id, ramp]) => ({ id, ramp: ramp.map(H) }));

const FW = 16, FH = 32; // frame size incl. 1px outline on each side
// pose: { dir: "down"|"up"|"side", bob, legL, legR, armL, armR, lean, eyes: "open"|"x"|"closed", tilt }
function drawElf(team, pose) {
  const [t0, t1, t2, t3] = team.ramp;
  const b = new P.Buf(FW - 2, FH - 2); // 14x30, outline grows it to 16x32
  const dir = pose.dir, bob = pose.bob | 0, lean = pose.lean | 0, tilt = pose.tilt | 0;
  const skin = C.skin, boot = C.wood, hair = C.wood, gold = C.gold, snow = C.snow, ink = C.night[0];
  const px = (x, y, c) => b.pset(x, y, c);
  const rect = (x0, y0, w, h, c) => b.rect(x0, y0, x0 + w, y0 + h, c);
  const feetY = 29, cx = 7 + tilt;

  // ---- legs: short and chunky (3 wide), dy>0 forward/lower, dy<0 back/raised
  const leg = (x, dy) => { rect(x, feetY - 2 + dy, 3, 1, t1); rect(x, feetY - 1 + dy, 3, 2, boot[1]); rect(x, feetY - 1 + dy, 3, 1, boot[2]); };
  if (dir === "side") { leg(cx - 3 + (pose.legL | 0), 0); leg(cx + 0 - (pose.legL | 0), 0); }
  else { leg(cx - 3, pose.legL | 0); leg(cx + 1, pose.legR | 0); }

  // ---- body: tunic 8x6, lit top row, dark right side, belt with gold buckle
  const by = feetY - 2 - 6 - bob;
  rect(cx - 4, by, 8, 6, t2); rect(cx - 4, by, 8, 1, t3); rect(cx + 2, by + 1, 2, 5, t1);
  rect(cx - 4, by + 4, 8, 1, ink); if (dir !== "up") { px(cx - 1, by + 4, gold[3]); px(cx, by + 4, gold[3]); }
  if (dir === "down") { px(cx - 3, by + 2, t3); }

  // ---- arms (1 wide): hang at the sides, hands in skin
  const arm = (x, dy) => { rect(x, by + 1 + dy, 1, 3, t1); px(x, by + 4 + dy, skin[2]); };
  if (dir === "side") arm(cx + 1 + lean, pose.armL | 0);
  else { arm(cx - 5, pose.armL | 0); arm(cx + 4, pose.armR | 0); }

  // ---- head: 12 wide, 7 tall, plus hat. Face sits on the body with no neck (chibi).
  const faceY = by - 7, hx = cx - 6 + (dir === "side" ? lean : 0);
  if (dir === "up") { rect(hx, faceY, 12, 7, hair[1]); rect(hx + 1, faceY + 1, 10, 2, hair[2]); }
  else if (dir === "down") {
    rect(hx, faceY, 12, 7, skin[2]); rect(hx + 10, faceY, 2, 7, skin[1]); rect(hx, faceY + 6, 12, 1, skin[1]);
    rect(hx, faceY, 12, 1, hair[2]); px(hx, faceY + 1, hair[2]); px(hx + 11, faceY + 1, hair[1]); px(hx + 1, faceY + 1, hair[2]); // fringe
    px(hx - 1, faceY + 2, skin[2]); px(hx - 1, faceY + 3, skin[1]); px(hx + 12, faceY + 2, skin[2]); px(hx + 12, faceY + 3, skin[1]); // pointy ears
    const ey = faceY + 2;
    if (pose.eyes === "x") { for (const ex of [hx + 3, hx + 7]) { px(ex, ey, ink); px(ex + 1, ey + 1, ink); px(ex + 1, ey, ink); px(ex, ey + 1, ink); px(ex, ey, ink); } px(hx + 3, ey, ink); px(hx + 4, ey + 1, ink); px(hx + 7, ey, ink); px(hx + 8, ey + 1, ink); px(hx + 4, ey, skin[2]); px(hx + 3, ey + 1, skin[2]); px(hx + 8, ey, skin[2]); px(hx + 7, ey + 1, skin[2]); px(hx + 3, ey, ink); px(hx + 4, ey + 1, ink); px(hx + 4, ey, ink); px(hx + 3, ey + 1, ink); px(hx + 7, ey, ink); px(hx + 8, ey + 1, ink); px(hx + 8, ey, ink); px(hx + 7, ey + 1, ink); }
    else if (pose.eyes === "closed") { rect(hx + 3, ey + 1, 2, 1, ink); rect(hx + 7, ey + 1, 2, 1, ink); }
    else { rect(hx + 3, ey, 2, 2, ink); rect(hx + 7, ey, 2, 2, ink); px(hx + 3, ey, snow[4]); px(hx + 7, ey, snow[4]); } // big eyes with a highlight
    px(hx + 2, ey + 3, C.red[3]); px(hx + 9, ey + 3, C.red[3]); px(hx + 5, ey + 4, C.red[2]); px(hx + 6, ey + 4, C.red[2]); // cheeks + smile
  } else { // side: profile facing right
    rect(hx, faceY, 12, 7, skin[2]); rect(hx, faceY, 5, 7, hair[1]); rect(hx + 1, faceY + 1, 3, 3, hair[2]); rect(hx, faceY + 6, 12, 1, skin[1]);
    rect(hx + 5, faceY, 7, 1, hair[2]); px(hx - 1, faceY + 2, skin[2]); px(hx - 1, faceY + 3, skin[1]);
    if (pose.eyes === "x") { px(hx + 8, faceY + 2, ink); px(hx + 9, faceY + 3, ink); px(hx + 9, faceY + 2, ink); px(hx + 8, faceY + 3, ink); }
    else if (pose.eyes === "closed") rect(hx + 8, faceY + 3, 2, 1, ink);
    else { rect(hx + 8, faceY + 2, 2, 2, ink); px(hx + 8, faceY + 2, snow[4]); }
    px(hx + 10, faceY + 5, C.red[3]); px(hx + 11, faceY + 4, skin[1]);
  }
  // brim: fluffy white band one wider than the head
  const brimY = faceY - 2; rect(hx - 1, brimY, 14, 2, snow[4]); rect(hx - 1, brimY + 1, 14, 1, snow[2]);
  // hat: floppy cone that leans toward the facing side, pom at the tip
  const hl = dir === "side" ? 1 : 0;
  rect(hx, brimY - 1, 12, 1, t2); rect(hx + 1, brimY - 2, 10, 1, t2); rect(hx + 3 + hl, brimY - 3, 8, 1, t2); rect(hx + 6 + hl, brimY - 4, 6, 1, t2); rect(hx + 8 + hl, brimY - 5, 5, 1, t2);
  rect(hx + 9, brimY - 1, 3, 1, t1); rect(hx + 9, brimY - 2, 2, 1, t1); rect(hx + 10 + hl, brimY - 3, 1, 1, t1); // shade on the right
  rect(hx + 1, brimY - 1, 3, 1, t3); rect(hx + 2, brimY - 2, 2, 1, t3); px(hx + 4 + hl, brimY - 3, t3);     // light on the left
  const pomX = hx + 12 + hl + (pose.pom | 0), pomY = brimY - 6 - (pose.bob ? 0 : 0);
  rect(pomX - 1, pomY, 3, 2, snow[4]); px(pomX + 1, pomY + 1, snow[2]); px(pomX, pomY - 1, snow[4]);

  return P.outline(b, OUTLINE);
}

// clips: name -> { fps, frames: [pose...] } per direction
const walk = (dir) => [
  { dir, bob: 1, legL: -2, legR: 1, armL: 1, armR: -1 },
  { dir, bob: 0, legL: 0, legR: 0, armL: 0, armR: 0 },
  { dir, bob: 1, legL: 1, legR: -2, armL: -1, armR: 1 },
  { dir, bob: 0, legL: 0, legR: 0, armL: 0, armR: 0 },
];
const idle = (dir) => [{ dir, bob: 0 }, { dir, bob: 1, pom: 0, eyes: "open" }];
const dash = (dir) => [{ dir, bob: 1, lean: 1, legL: -1, legR: 1, armL: -1, armR: -1 }];
const CLIPS = {
  idle_down: { fps: 2, frames: idle("down") }, idle_up: { fps: 2, frames: idle("up") }, idle_side: { fps: 2, frames: idle("side") },
  walk_down: { fps: 8, frames: walk("down") }, walk_up: { fps: 8, frames: walk("up") }, walk_side: { fps: 8, frames: walk("side") },
  dash_down: { fps: 1, frames: dash("down") }, dash_up: { fps: 1, frames: dash("up") }, dash_side: { fps: 1, frames: dash("side") },
  stunned: { fps: 4, frames: [{ dir: "down", eyes: "x", tilt: -1, pom: -1 }, { dir: "down", eyes: "x", tilt: 1, pom: 1 }] },
  frozen: { fps: 1, frames: [{ dir: "down", eyes: "closed", bob: 0 }] },
};

fs.mkdirSync(OUT, { recursive: true });
const names = Object.keys(CLIPS), cols = Math.max(...names.map((n) => CLIPS[n].frames.length));
const manifest = { frameWidth: FW, frameHeight: FH, columns: cols, pixelsPerUnit: 16, pivotX: 0.5, pivotY: 2 / FH, clips: names.map((n, row) => ({ name: n, row, frames: CLIPS[n].frames.length, fps: CLIPS[n].fps, loop: !n.startsWith("dash") })) };
const previews = [];
for (const team of TEAMS) {
  const sheet = new P.Buf(cols * FW, names.length * FH);
  names.forEach((n, row) => CLIPS[n].frames.forEach((pose, col) => sheet.sprite(drawElf(team, pose), col * FW, row * FH)));
  P.save(sheet, path.join(OUT, `player_${team.id}.png`));
  if (team.id === "t1") previews.push({ buf: sheet, label: "player_t1 sheet (rows=clips, cols=frames)", scale: 4 });
}
// preview: walk_down 4 frames big, every clip's first frame per team
const strip = (team, n, s) => CLIPS[n].frames.map((pose, i) => ({ buf: drawElf(team, pose), label: `${n} ${i}`, scale: s }));
const prev = P.sheet([
  ...strip(TEAMS[0], "walk_down", 6), ...strip(TEAMS[0], "walk_side", 6), ...strip(TEAMS[0], "walk_up", 6),
  ...strip(TEAMS[1], "idle_down", 6), ...strip(TEAMS[1], "dash_side", 6), ...strip(TEAMS[2], "stunned", 6), ...strip(TEAMS[3], "frozen", 6),
  ...TEAMS.map((t) => ({ buf: drawElf(t, { dir: "down" }), label: t.id + " 1x", scale: 1 })),
], { cols: 12, gap: 8 });
P.save(P.sheet([{ buf: prev, label: "frames", scale: 1 }, ...previews], { cols: 1, gap: 12 }), path.join(OUT, "preview.png"));
fs.writeFileSync(path.join(OUT, "player_sheet.json"), JSON.stringify(manifest, null, 2));
console.log("wrote", OUT, names.length, "clips x", cols, "cols");
