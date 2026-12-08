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
  const b = new P.Buf(FW - 2, FH - 2); // drawn without outline, outline grows it to 16x32
  const dir = pose.dir, bob = pose.bob | 0, lean = pose.lean | 0, tilt = pose.tilt | 0;
  const cx = 7 + tilt; // body center column (0..13)
  const feetY = 29;     // bottom row of boots
  const skin = C.skin, boot = C.wood, belt = C.gold;
  const px = (x, y, c) => b.pset(x, y, c);
  const rect = (x0, y0, w, h, c) => b.rect(x0, y0, x0 + w, y0 + h, c);

  // ---- legs (2 px wide, 3 px leg + 2 px boot). dy>0 = leg forward/lower, dy<0 = back/raised
  const leg = (x, dy) => { rect(x, feetY - 4 + dy, 2, 3, t1); rect(x, feetY - 1 + dy, 2, 2, boot[1]); px(x, feetY - 1 + dy, boot[0]); };
  if (dir === "side") { leg(cx - 2 + (pose.legL | 0), 0); leg(cx + 1 - (pose.legL | 0), 0); }
  else { leg(cx - 2, pose.legL | 0); leg(cx + 1, pose.legR | 0); }

  // ---- body (tunic): 8 wide, 6 tall, belt one row above the hem
  const by = feetY - 4 - 6 - bob + 1; // top of tunic
  rect(cx - 3, by, 8, 6, t2);
  rect(cx - 3, by, 8, 1, t3);                // lit shoulder row
  rect(cx + 3, by + 1, 2, 5, t1);            // right side shade
  rect(cx - 3, by + 4, 8, 1, boot[0]);       // belt
  if (dir !== "up") px(cx, by + 4, belt[3]), px(cx + 1, by + 4, belt[3]);
  if (dir === "side") { rect(cx - 3, by, 8, 6, t2); rect(cx - 3, by, 8, 1, t3); rect(cx + 2, by + 1, 3, 5, t1); rect(cx - 3, by + 4, 8, 1, boot[0]); px(cx + 2, by + 4, belt[3]); }

  // ---- arms (1 px wide, 4 tall), swing dy
  const arm = (x, dy) => { rect(x, by + 1 + dy, 1, 3, t1); px(x, by + 4 + dy, skin[2]); };
  if (dir === "side") { arm(cx + 1 + lean, pose.armL | 0); }
  else { arm(cx - 4, pose.armL | 0); arm(cx + 4, pose.armR | 0); }

  // ---- head: hat (6 rows), brim (2 rows), face (4 rows)
  const hy = by - 10 + lean * 0; // top of face region = by-4 ; hat above
  const faceY = by - 4, brimY = faceY - 2, hatY = brimY - 5;
  const hx = cx - 3 + (dir === "side" ? lean : 0);
  // face / back of head
  if (dir === "up") { rect(hx, faceY, 8, 4, boot[1]); rect(hx, faceY, 8, 1, boot[2]); } // hair
  else if (dir === "down") {
    rect(hx, faceY, 8, 4, skin[2]); rect(hx + 6, faceY, 2, 4, skin[1]); rect(hx, faceY + 3, 8, 1, skin[1]);
    const ey = faceY + 1;
    if (pose.eyes === "x") { px(hx + 2, ey, C.stone[0]); px(hx + 5, ey, C.stone[0]); px(hx + 2, ey + 1, C.stone[0]); px(hx + 5, ey + 1, C.stone[0]); }
    else if (pose.eyes === "closed") { px(hx + 2, ey + 1, C.stone[0]); px(hx + 5, ey + 1, C.stone[0]); }
    else { px(hx + 2, ey, C.stone[0]); px(hx + 5, ey, C.stone[0]); }
    px(hx + 1, ey + 2, C.red[3]); px(hx + 6, ey + 2, C.red[3]); // cheeks
  } else { // side: face on the right half, hair on the left
    rect(hx, faceY, 8, 4, skin[2]); rect(hx, faceY, 3, 4, boot[1]); rect(hx, faceY + 3, 8, 1, skin[1]);
    px(hx + 6, faceY + 1, C.stone[0]); px(hx + 5, faceY + 2, C.red[3]); px(hx + 7, faceY + 2, skin[1]);
  }
  // brim
  rect(hx - 1, brimY, 10, 2, C.snow[4]); rect(hx - 1, brimY + 1, 10, 1, C.snow[2]);
  // hat: a cone leaning to the right with a pom
  const hl = dir === "side" ? 2 : 1;
  rect(hx, hatY + 4, 8, 1, t2); rect(hx + 1, hatY + 3, 6, 1, t2); rect(hx + 1 + hl, hatY + 2, 5, 1, t2); rect(hx + 2 + hl, hatY + 1, 3, 1, t2); rect(hx + 3 + hl, hatY, 2, 1, t2);
  rect(hx + 5, hatY + 3, 2, 2, t1); px(hx + 5 + hl, hatY + 2, t1); px(hx + 2, hatY + 4, t3); px(hx + 2 + hl, hatY + 2, t3);
  const pomX = hx + 5 + hl + (pose.pom | 0), pomY = hatY - 1;
  rect(pomX, pomY, 2, 2, C.snow[4]); px(pomX + 1, pomY + 1, C.snow[2]);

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
