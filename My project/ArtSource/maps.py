"""Generates the ASCII map files in Assets/Maps. Legend: see Assets/Scripts/Editor/MapBuilder.cs.
Run: python maps.py
"""
import os, random
W, H = 60, 34
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Maps")

def grid(fill):
    return [[fill] * W for _ in range(H)]

def box(g, x0, y0, x1, y1, ch):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if 0 <= x < W and 0 <= y < H: g[y][x] = ch

def put(g, x, y, ch): g[y][x] = ch

def prop2(g, x, y, ch):
    """2x2 prop: anchor at bottom-left cell (x, y); the other three cells stay floor."""
    put(g, x, y, ch)

def border(g, ch): box(g, 0, 0, W - 1, 0, ch); box(g, 0, H - 1, W - 1, H - 1, ch); box(g, 0, 0, 0, H - 1, ch); box(g, W - 1, 0, W - 1, H - 1, ch)

def save(name, meta, g):
    rows = ["".join(r) for r in g]
    assert all(len(r) == W for r in rows) and len(rows) == H
    txt = "".join(f"{k}: {v}\n" for k, v in meta.items()) + "---\n" + "\n".join(rows) + "\n"
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, f"{name}.map.txt"), "w", newline="\n") as f: f.write(txt)
    flat = txt.split("---\n")[1]
    print(name, "spawns:", "".join(c for c in "123456" if c in flat), "pedestal:", "P" in flat, "items:", flat.count("*"))

# ---------------------------------------------------------------- Santa's Workshop
g = grid("w"); border(g, "B")
# mezzanine (high ground) with walls on the sides, a ledge along the front and two stairways
box(g, 14, 1, 45, 8, "H"); box(g, 13, 1, 13, 9, "B"); box(g, 46, 1, 46, 9, "B"); box(g, 14, 9, 45, 9, "l")
for x in (18, 19, 40, 41): put(g, x, 9, "r")
box(g, 26, 3, 33, 5, "t")                       # long wrapping table up top
put(g, 29, 2, "*"); put(g, 16, 2, "*"); put(g, 43, 2, "*")
# conveyor belts: top one pushes right, bottom one pushes left
box(g, 6, 16, 53, 16, "c"); box(g, 6, 24, 53, 24, "C")
# work tables and brick pillars as obstacles / chokepoints
for x, y in [(8, 12), (50, 12), (8, 29), (50, 29), (20, 20), (38, 20), (29, 12), (29, 29), (14, 26), (44, 26)]: box(g, x, y, x + 1, y, "t")
for x, y in [(12, 20), (47, 20), (24, 30), (35, 30), (24, 12), (35, 12)]: put(g, x, y, "#")
for x in (4, 55): put(g, x, 1, "x")               # chimneys on the back wall
put(g, 29, 20, "P")
for x, y in [(10, 10), (49, 10), (5, 20), (54, 20), (29, 27), (16, 14), (43, 14), (16, 32), (43, 32)]: put(g, x, y, "*")
for i, (x, y) in enumerate([(5, 13), (54, 13), (5, 28), (54, 28), (29, 32), (29, 11)]): put(g, x, y, str(i + 1))
save("workshop", {"id": "workshop", "name": "Santa's Workshop", "floor": "wood_floor",
                  "desc": "Conveyor belts push you around the middle. A mezzanine overlooks the gift."}, g)

# ---------------------------------------------------------------- The Woods
random.seed(7)
g = grid("s")
# tree border, two deep, with a few gaps so the edge is not a flat wall
for x in range(0, W - 1, 2):
    prop2(g, x, 1, "T"); prop2(g, x, H - 2, "T")
for y in range(2, H - 2, 2):
    prop2(g, 0, y, "T"); prop2(g, W - 2, y, "T")
# frozen pond on the left, snow forts (high ground) in the top-right and bottom-right with one ramp each
box(g, 8, 12, 19, 21, "i"); box(g, 8, 11, 19, 11, "e")
box(g, 44, 3, 55, 8, "S"); box(g, 44, 9, 55, 9, "l"); put(g, 49, 9, "r"); box(g, 43, 3, 43, 9, "f"); box(g, 56, 3, 56, 9, "f")
box(g, 44, 25, 55, 30, "S"); box(g, 44, 24, 55, 24, "l"); put(g, 50, 24, "r"); box(g, 43, 24, 43, 30, "f"); box(g, 56, 24, 56, 30, "f")
# paths from the camps to the clearing
for x in range(6, 54):
    if g[17][x] == "s": put(g, x, 17, "h")
for y in range(4, 30): put(g, 30, y, "h")
# clearing with the pedestal, ringed by small pines
put(g, 30, 17, "P")
for x, y in [(26, 13), (34, 13), (26, 21), (34, 21), (24, 17), (36, 17)]: put(g, x, y, "q")
# scattered trees, stumps, bushes, log piles, drifts (never on paths / pond / forts / spawns)
def free(x, y): return g[y][x] == "s" and all(g[yy][xx] == "s" for xx in range(x, min(W, x + 2)) for yy in range(max(0, y - 1), y + 1))
for ch, n in (("T", 26), ("u", 10), ("b", 14), ("g", 5), ("d", 16), ("n", 2), ("m", 4)):
    k = 0
    while k < n:
        x, y = random.randint(3, W - 5), random.randint(3, H - 5)
        if free(x, y) and not (20 < x < 40 and 12 < y < 22) and not (2 <= x <= 8 or 51 <= x <= 57) :
            put(g, x, y, ch); k += 1
# camps (spawns) in the four corners and two mid-edges, items along the paths
for i, (x, y) in enumerate([(5, 5), (54, 13), (5, 28), (54, 20), (30, 3), (30, 30)]):
    box(g, x - 2, y - 1, x + 2, y + 1, "p"); put(g, x, y, str(i + 1))
for x, y in [(12, 8), (47, 15), (12, 25), (47, 21), (22, 17), (38, 17), (30, 8), (30, 26), (49, 5), (50, 27), (15, 17), (44, 17)]: put(g, x, y, "*")
save("woods", {"id": "woods", "name": "The Woods", "floor": "snow",
               "desc": "A frozen pond, two snow forts, and a lot of trees to lose your pursuers in."}, g)

# ---------------------------------------------------------------- Christmas Market
g = grid("o"); border(g, "B")
for x in range(4, W - 4, 8): put(g, x, 0, "W")        # wreaths on the back wall
# stage (high ground) at the top center with two stairways
box(g, 22, 1, 37, 6, "H"); box(g, 21, 1, 21, 7, "B"); box(g, 38, 1, 38, 7, "B"); box(g, 22, 7, 37, 7, "l")
for x in (25, 34): put(g, x, 7, "r")
put(g, 29, 2, "*")
# big tree next to the pedestal
prop2(g, 32, 17, "T"); put(g, 29, 18, "P")
# rows of stalls making aisles (2x2 props, anchors on the bottom-left)
for x in range(6, 18, 4): prop2(g, x, 11, "A" if x % 8 == 6 else "G")
for x in range(42, 54, 4): prop2(g, x, 11, "G" if x % 8 == 6 else "A")
for x in range(6, 18, 4): prop2(g, x, 25, "G" if x % 8 == 6 else "A")
for x in range(42, 54, 4): prop2(g, x, 25, "A" if x % 8 == 6 else "G")
for y in (14, 22): prop2(g, 24, y, "A"); prop2(g, 35, y, "G")
# gingerbread house and ice rink
prop2(g, 8, 18, "J"); prop2(g, 50, 18, "J")
box(g, 22, 28, 37, 32, "i"); box(g, 22, 27, 37, 27, "e")
# lamp posts and candy poles along the aisles, snow drifts in the corners
for x, y in [(4, 8), (55, 8), (4, 23), (55, 23), (20, 20), (40, 20), (20, 14), (40, 14)]: put(g, x, y, "m")
for x, y in [(12, 15), (47, 15), (12, 29), (47, 29), (28, 10), (31, 10)]: put(g, x, y, "y")
for x, y in [(2, 2), (57, 2), (2, 31), (57, 31), (3, 15), (56, 15)]: put(g, x, y, "d")
# spawns: four corners + two mid; items between stalls
for i, (x, y) in enumerate([(5, 5), (54, 5), (5, 30), (54, 30), (14, 20), (45, 20)]): put(g, x, y, str(i + 1))
for x, y in [(8, 9), (51, 9), (8, 23), (51, 23), (26, 13), (33, 13), (26, 24), (33, 24), (16, 17), (43, 17), (29, 9), (29, 33 - 7)]: put(g, x, y, "*")
save("market", {"id": "market", "name": "Christmas Market", "floor": "cobble",
                "desc": "Stalls make tight aisles, a stage overlooks the square, and the rink is a trap."}, g)
