import sys, os, math, random
import numpy as np
from PIL import Image, ImageFilter
import art as A
from art import T
import maya_theme; maya_theme.apply(A)   # Maya / Aztec temple look (Map mới project)

OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
rng = random.Random(int(sys.argv[2]) if len(sys.argv) > 2 else 3)

# =================================================================== TILE REGISTRY
TILES, IDX, EMPTY, MULTI = [], {}, set(), {}
def add(name, im, **p):
    IDX[name] = len(TILES); TILES.append((name, im, p))
    if im.getbbox() is None: EMPTY.add(name)
def add_multi(name, im, kind="obj", foot=1, solid=True, **p):
    cols, rows = im.width // T, im.height // T
    for r in range(rows):
        for c in range(cols):
            props = dict(p)
            if kind == "obj":
                if r >= rows - foot:
                    if solid: props["solid"] = True
                else: props["overhead"] = True
            elif kind == "wall": props["solid"] = True
            add(f"{name}_{r}_{c}", im.crop((c * T, r * T, (c + 1) * T, (r + 1) * T)), **props)
    MULTI[name] = (rows, cols, foot, kind)
G = lambda n: IDX[n] + 1

TORCH = dict(light=True, light_radius=124, light_color="#ffa050")
# floors
for p, pal, vars_ in (("d", A.DUN, ["crack", "stones", "moss", "puddle"]), ("cor", A.COR, ["crack", "stones", "moss"]),
                      ("c", A.CAS, ["crack", "broken", "moss"])):
    for par in (0, 1):
        add(f"{p}_fl{par}", A.stone_floor(pal, par))
        for v in vars_: add(f"{p}_fl{par}_{v}", A.stone_floor(pal, par, v))
add("w_fl0", A.wood_floor()); add("w_fl1", A.wood_floor(alt=True))
add("w_fl0_broken", A.wood_floor("broken")); add("w_fl0_rot", A.wood_floor("rot")); add("w_fl1_rot", A.wood_floor("rot", True))
for k in ("top", "mid", "bot"):
    add(f"carpet_{k}", A.carpet(k)); add(f"carpet_{k}_torn", A.carpet(k, True))
add_multi("rug", A.rug(), kind="flat"); add_multi("rune", A.rune_circle(), kind="flat", light=True)
for t in (0, 1):
    for l in (0, 1):
        for r in (0, 1):
            if t or l or r: add(f"shadow_{t}{l}{r}", A.shadow_overlay(t, l, r))
# walls
def dvar(low, v):
    im = A.dwall(low)
    if v == "crack": A.ov_crack(im)
    elif v == "moss": A.ov_moss(im, low)
    elif v == "vines": A.ov_vines(im, 0, 16 if not low else 11)
    elif v == "chains": A.ov_chains(im)
    elif v == "torch_lit": A.ov_torch(im, True)
    elif v == "torch_unlit": A.ov_torch(im, False)
    elif v == "skull": A.ov_skull(im)
    elif v == "grate": A.ov_grate(im)
    elif v == "lintel": A.ov_lintel(im)
    return im
def cvar(low, v):
    im = A.cwall(low)
    if v == "crack": A.ov_crack(im, True)
    elif v == "moss": A.ov_moss(im, low)
    elif v == "vines": A.ov_vines(im, 0, 16 if not low else 9)
    elif v == "torch_lit": A.ov_torch(im, True)
    elif v == "lantern": A.ov_lantern(im)
    elif v == "shield": A.ov_shield(im)
    elif v == "lintel": A.ov_lintel(im, True)
    return im
for v in ("plain", "crack", "moss", "vines", "chains", "torch_unlit"): add(f"d_up_{v}", dvar(False, v), solid=True)
add("d_up_torch_lit", dvar(False, "torch_lit"), solid=True, **TORCH)
for v in ("plain", "crack", "moss", "vines", "skull", "grate", "lintel"): add(f"d_low_{v}", dvar(True, v), solid=True)
for v in ("plain", "crack", "moss", "vines", "shield"): add(f"c_up_{v}", cvar(False, v), solid=True)
add("c_up_torch_lit", cvar(False, "torch_lit"), solid=True, **TORCH)
add("c_up_lantern", cvar(False, "lantern"), solid=True, light=True, light_radius=80, light_color="#ffbe6e")
for v in ("plain", "crack", "moss", "vines", "lintel"): add(f"c_low_{v}", cvar(True, v), solid=True)
for m in range(16):
    add(f"cap_{m}", A.cap(m), solid=True); add(f"capm_{m}", A.cap(m, True), solid=True)
add("void", A.cap(0), solid=True)
add_multi("window", A.window_full(), kind="wall"); add_multi("tapestry", A.tapestry_full(), kind="wall")
add_multi("fireplace", A.fireplace_full(), kind="wall", light=True); add_multi("relief", A.golem_relief_full(), kind="wall")
add_multi("boss_arch", A.boss_arch_full(), kind="wall")
# gates
add_multi("gate_closed", A.gate_full(True), kind="gate", solid=True, door=True)
add_multi("gate_open", A.gate_full(False), kind="gate", door=True)
add_multi("boss_gate_closed", A.boss_gate_full(True), kind="gate", solid=True, door=True, boss_door=True)
add_multi("boss_gate_open", A.boss_gate_full(False), kind="gate", door=True, boss_door=True)
# big objects
add_multi("golem", A.golem_statue_full()); add_multi("big_pillar", A.big_pillar_full())
add_multi("pillar_d", A.pillar_full(False)); add_multi("pillar_c", A.pillar_full(True))
add_multi("boulder", A.boulder_full()); add_multi("fallen_d", A.fallen_pillar_full(False)); add_multi("fallen_c", A.fallen_pillar_full(True))
add_multi("stall", A.stall_full(), foot=2); add_multi("chandelier", A.chandelier_full()); add_multi("table", A.table_full())
add_multi("shelf_potion", A.shelf_full("potion")); add_multi("shelf_weapons", A.shelf_full("weapons"))
add_multi("bookshelf", A.shelf_full("book")); add_multi("bookshelf_broken", A.shelf_full("book_broken")); add_multi("armor", A.armor_full())
add_multi("torch_stand", A.torch_stand_full(), light=True, light_radius=124, light_color="#ffa050")
add_multi("pedestal", A.pedestal_full(None), shop=True)
# singles
for n, im in (("stump_d", A.stump(False)), ("stump_c", A.stump(True)), ("rock", A.rock()), ("block", A.block()), ("block_moss", A.block(True)),
              ("crate", A.crate()), ("barrel", A.barrel()), ("sack", A.sack()), ("pot", A.pot()), ("chest", A.chest())):
    add(n, im, solid=True, destructible=n in ("crate", "barrel", "sack", "pot"))
add("barrel_x", A.barrel(True), solid=True, destructible=True, explosive=True)
add("brazier_lit", A.brazier(True), solid=True, light=True, light_radius=80, light_color="#ff9646")
add("brazier_off", A.brazier(False), solid=True)
for n, im in (("chair", A.chair_fallen()), ("mushrooms", A.mushrooms()), ("grass", A.grass()), ("bones", A.bones()), ("skull", A.skull()),
              ("rubble", A.rubble()), ("cobweb_tl", A.cobweb("tl")), ("cobweb_tr", A.cobweb("tr")), ("coins", A.coins()), ("portal", A.portal())):
    add(n, im)
add("spikes_off", A.spikes(False), hazard=True); add("spikes_on", A.spikes(True), hazard=True)

add_multi("spawn_pillar", A.spawn_pillar_full(), light=True)  # appended last: ids 224+ (enemy spawn pillar)
add_multi("rune_big", A.rune_circle_big(9), kind="flat", light=True)  # 9x9 boss summoning circle, ids 233+
add("candles", A.candles(), light=True, light_radius=30, light_color="#ffaa5a")  # ritual candles around the boss circle
add_multi("golem_back", A.golem_back_full())  # golem guardian seen from behind
add_multi("big_pillar_xl", A.big_pillar_xl_full())            # larger boss-arena pillar
add_multi("big_pillar_broken", A.big_pillar_broken_full())    # snapped pillar stump (cover)
add_multi("big_pillar_fallen", A.big_pillar_fallen_full(), foot=2)  # toppled pillar, both rows solid (cover)
COLS = 16; ROWS = (len(TILES) + COLS - 1) // COLS
sheet = Image.new("RGBA", (COLS * T, ROWS * T), (0, 0, 0, 0))
for i, (_, im, _) in enumerate(TILES): sheet.paste(im, ((i % COLS) * T, (i // COLS) * T))
sheet = maya_theme.post(sheet)
sheet.save(f"{OUT}/ancient_dungeon_tileset.png")

# =================================================================== LAYOUT
PAD = 12  # dark void margin around the whole map (> half the camera view) so the edge is never visible
CY, H = 22 + PAD, 44 + 2 * PAD
HW = 4  # corridor half-width -> corridors are 2*HW+1 = 9 tiles wide
ROOMS = [
    dict(id=1, key="lobby", name="Lobby", w=19, h=19, w0=13, h0=13, theme="castle", floor="castle", kind="lobby", amb=0.74),
    dict(id=2, key="easy", name="Easy", w=19, h=19, w0=13, h0=13, theme="dungeon", floor="dungeon", kind="combat", tier="easy", enemies=4, amb=0.66),
    dict(id=3, key="medium", name="Medium_Dark", w=19, h=19, w0=13, h0=13, theme="dungeon", floor="dungeon", kind="combat", tier="medium", enemies=6, amb=0.76, dark=False),
    dict(id=4, key="hard", name="Hard", w=19, h=19, w0=13, h0=13, theme="dungeon", floor="dungeon", kind="combat", tier="hard", enemies=9, amb=0.64),
    dict(id=5, key="trader", name="Trader", w=13, h=17, w0=9, h0=11, theme="castle", floor="wood", kind="trader", amb=0.74),
    dict(id=6, key="boss", name="Boss", w=35, h=35, w0=23, h0=23, theme="dungeon", floor="dungeon", kind="boss", amb=0.60),
]
CLEN = [12, 12, 12, 12, 18]
x = 2 + PAD; CORRS = []
for i, r in enumerate(ROOMS):
    r["x"], r["y"] = x, CY - r["h"] // 2; x += r["w"]
    if i < len(CLEN):
        CORRS.append(dict(id=i + 1, x0=x, x1=x + CLEN[i] - 1, left=r["id"], right=ROOMS[i + 1]["id"], boss=(i == 4))); x += CLEN[i]
W = x + 2 + PAD
RM = {r["key"]: r for r in ROOMS}
bc = CORRS[-1]; VEST = dict(x0=bc["x0"] + 6, x1=bc["x1"] - 1, y0=CY - 6, y1=CY + 6)

floor_ = [[False] * W for _ in range(H)]
def carve_rect(x0, y0, x1, y1):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1): floor_[y][x] = True
for r in ROOMS: carve_rect(r["x"], r["y"], r["x"] + r["w"] - 1, r["y"] + r["h"] - 1)
for c in CORRS: carve_rect(c["x0"], CY - HW, c["x1"], CY + HW)
carve_rect(VEST["x0"], VEST["y0"], VEST["x1"], VEST["y1"])

def isf(x, y): return 0 <= x < W and 0 <= y < H and floor_[y][x]
def room_at(x, y):
    for r in ROOMS:
        if r["x"] <= x < r["x"] + r["w"] and r["y"] <= y < r["y"] + r["h"]: return r
    return None
theme_col = ["dungeon"] * W
for r in ROOMS:
    if r["theme"] == "castle":
        for x in range(r["x"] - 1, r["x"] + r["w"] + 1): theme_col[x] = "castle"

ground = [[0] * W for _ in range(H)]; shadows = [[0] * W for _ in range(H)]
walls = [[0] * W for _ in range(H)]; decor = [[0] * W for _ in range(H)]; overhead = [[0] * W for _ in range(H)]
LIGHTS = []
def light(px_, py_, radius, color, inten, kind, tile=None, flicker=True):
    LIGHTS.append(dict(x=px_, y=py_, r=radius, c=color, i=inten, kind=kind, flicker=flicker))

# ---------- walls
is_low = [[(not floor_[y][x]) and isf(x, y + 1) for x in range(W)] for y in range(H)]
is_up = [[(not floor_[y][x]) and (not is_low[y][x]) and y + 1 < H and is_low[y + 1][x] for x in range(W)] for y in range(H)]
PAIRS = {"dungeon": [(("plain", "plain"), 48), (("crack", "plain"), 7), (("plain", "crack"), 6), (("moss", "moss"), 14), (("moss", "plain"), 6),
                     (("vines", "vines"), 9), (("chains", "plain"), 4), (("plain", "skull"), 3), (("plain", "grate"), 4), (("plain", "moss"), 6)],
         "castle": [(("plain", "plain"), 50), (("crack", "plain"), 12), (("plain", "crack"), 10), (("moss", "moss"), 10), (("vines", "vines"), 8), (("plain", "moss"), 10)]}
def wpick(lst):
    tot = sum(w for _, w in lst); r = rng.uniform(0, tot)
    for v, w in lst:
        r -= w
        if r <= 0: return v
    return lst[-1][0]
for y in range(H):
    for x in range(W):
        if floor_[y][x]: continue
        th = "c" if theme_col[x] == "castle" else "d"
        if is_low[y][x]:
            up_v, low_v = wpick(PAIRS[theme_col[x]])
            walls[y][x] = G(f"{th}_low_{low_v}")
            if y > 0 and is_up[y - 1][x]: walls[y - 1][x] = G(f"{th}_up_{up_v}")
        elif is_up[y][x]:
            if not walls[y][x]: walls[y][x] = G(f"{th}_up_plain")
        else:
            near = any(isf(x + dx, y + dy) or (0 <= x + dx < W and 0 <= y + dy < H and (is_low[y + dy][x + dx] or is_up[y + dy][x + dx]))
                       for dx in (-1, 0, 1) for dy in (-1, 0, 1))
            if near:
                def side(nx, ny): return isf(nx, ny) or (0 <= nx < W and 0 <= ny < H and (is_low[ny][nx] or is_up[ny][nx]))
                m = (1 if isf(x, y - 1) else 0) | (2 if side(x + 1, y) else 0) | (4 if isf(x, y + 1) else 0) | (8 if side(x - 1, y) else 0)
                walls[y][x] = G(f"capm_{m}" if (theme_col[x] == "dungeon" and rng.random() < 0.0) else f"cap_{m}")
            else: walls[y][x] = G("void")

# ---------- floors
for y in range(H):
    for x in range(W):
        if not floor_[y][x]: continue
        r = room_at(x, y); par = (x + y) % 2
        near_wall = any(not isf(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        q = rng.random()
        def pick(table):
            acc = 0
            for v, p in table:
                acc += p
                if q < acc: return v
            return None
        if r is None:
            if VEST["x0"] <= x <= VEST["x1"] and VEST["y0"] <= y <= VEST["y1"]:
                v = pick([("moss", 0.35 if near_wall else 0.12), ("crack", 0.10)]); n = f"d_fl{par}" + (f"_{v}" if v else "")
            else:
                v = pick([("moss", 0.25 if near_wall else 0.08), ("crack", 0.08), ("stones", 0.05)]); n = f"cor_fl{par}" + (f"_{v}" if v else "")
        elif r["floor"] == "castle":
            if CY - 1 <= y <= CY + 1:
                k = {CY - 1: "top", CY: "mid", CY + 1: "bot"}[y]; n = f"carpet_{k}" + ("_torn" if q < 0.18 else "")
            else:
                v = pick([("moss", 0.3 if near_wall else 0.06), ("broken", 0.05), ("crack", 0.10)]); n = f"c_fl{par}" + (f"_{v}" if v else "")
        elif r["floor"] == "wood":
            alt = x % 2
            n = "w_fl0_broken" if q < 0.025 else (f"w_fl{alt}_rot" if q < (0.3 if near_wall else 0.12) else f"w_fl{alt}")
        else:
            v = pick([("moss", 0.32 if near_wall else 0.08), ("crack", 0.06), ("stones", 0.05), ("puddle", 0.02)])
            n = f"d_fl{par}" + (f"_{v}" if v else "")
        ground[y][x] = G(n)
        t = 1 if (y > 0 and is_low[y - 1][x]) else 0; l = 0 if isf(x - 1, y) else 1; rr = 0 if isf(x + 1, y) else 1
        if t or l or rr: shadows[y][x] = G(f"shadow_{t}{l}{rr}")

# =================================================================== PLACEMENT HELPERS
occ, clear = set(), set()
def place(name, ax, ay):
    rows, cols, foot, kind = MULTI[name]
    for r in range(rows):
        for c in range(cols):
            tn = f"{name}_{r}_{c}"
            if tn in EMPTY: continue
            x, y = ax + c, ay - (rows - 1) + r; g = G(tn)
            if kind == "flat": ground[y][x] = g
            elif kind == "wall": walls[y][x] = g
            elif kind == "gate": decor[y][x] = g; occ.add((x, y))
            else:
                if r >= rows - foot: decor[y][x] = g; occ.add((x, y))
                else: overhead[y][x] = g

def KX(room): return room["w"] / room["w0"]
def KY(room): return room["h"] / room["h0"]
def SX(room, cx): return int((cx + 0.5) * KX(room))           # tile column, design -> big room
def SY(room, cy): return int((cy + 0.5) * KY(room))
def AX(room, a, cols):                                         # left anchor of a multi-tile object, keeps its centre
    return SX(room, a) if cols == 1 else int(round((a + cols / 2) * KX(room) - cols / 2))
def AREA(room): return room["w"] * room["h"] / (room["w0"] * room["h0"])
def put(name, x, y): decor[y][x] = G(name); occ.add((x, y))
def rc(room, cx, cy): return room["x"] + SX(room, cx), room["y"] + SY(room, cy)
RESERVED = set()
SPAWNERS = {}
def footprint(name, x, y):
    if name in MULTI:
        rows, cols = MULTI[name][0], MULTI[name][1]
        return {(x + c, y - r) for r in range(rows) for c in range(cols)}
    return {(x, y)}
def spawn_pillar(room):
    """3x3 enemy spawn pillar at the room centre; keeps a ring around it free for spawning."""
    cx = room["x"] + room["w"] // 2; by = room["y"] + room["h"] // 2  # footprint centre cell = room centre cell
    place("spawn_pillar", cx - 1, by)
    for y in range(by - 3, by + 3):
        for x in range(cx - 3, cx + 4): RESERVED.add((x, y)); clear.add((x, y))
    light(cx * T + 8, (by - 1) * T + 6, 72, (150, 110, 240), 0.75, "spawner", flicker=False)
    SPAWNERS[room["id"]] = (cx, by)
def rput(room, name, cx, cy):
    if name in MULTI:
        ax_, ay_ = room["x"] + AX(room, cx, MULTI[name][1]), room["y"] + SY(room, cy)
        if footprint(name, ax_, ay_) & RESERVED: return
    else:
        x_, y_ = rc(room, cx, cy)
        if (x_, y_) in RESERVED: return
    if name in MULTI:
        place(name, room["x"] + AX(room, cx, MULTI[name][1]), room["y"] + SY(room, cy))
    else:
        x, y = rc(room, cx, cy); put(name, x, y)
def wtop(room, cx, up=None, low=None):
    x = room["x"] + SX(room, cx)
    if up: walls[room["y"] - 2][x] = G(up)
    if low: walls[room["y"] - 1][x] = G(low)
def torch(room_or_x, cx=None, lit=True, castle=False, up_row=None):
    if isinstance(room_or_x, dict): x = room_or_x["x"] + SX(room_or_x, cx); yu = room_or_x["y"] - 2
    else: x = room_or_x; yu = up_row
    th = "c" if castle else "d"
    walls[yu][x] = G(f"{th}_up_torch_lit" if lit else "d_up_torch_unlit")
    if lit: light(x * T + 8, yu * T + 3, 124, (255, 160, 80), 1.15, "torch")
def corner_torches(room):
    for (cx, cy) in [(0, 0), (room["w0"] - 1, 0), (0, room["h0"] - 1), (room["w0"] - 1, room["h0"] - 1)]:
        rput(room, "torch_stand", cx, cy); x, y = rc(room, cx, cy)
        light(x * T + 8, (y - 1) * T + 5, 124, (255, 160, 80), 1.15, "torch_stand")
def free_cells(room, margin=1):
    out = []
    for cy in range(margin, room["h"] - margin):
        for cx in range(margin, room["w"] - margin):
            x, y = room["x"] + cx, room["y"] + cy
            if (x, y) not in occ and (x, y) not in clear and decor[y][x] == 0: out.append((x, y))
    return out
def scatter(room, names, n, margin=0, near_wall=False):
    cells = free_cells(room, margin)
    if near_wall: cells = [c for c in cells if any(not isf(c[0] + dx, c[1] + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))] or cells
    rng.shuffle(cells)
    for (x, y) in cells[:int(round(n * AREA(room)))]: decor[y][x] = G(rng.choice(names))

# door approach zones stay empty
for i, r in enumerate(ROOMS):
    for dy in range(-HW, HW + 1):
        if i > 0:
            for k in (0, 1, 2): clear.add((r["x"] + k, CY + dy))
        if i < len(ROOMS) - 1:
            for k in (1, 2, 3): clear.add((r["x"] + r["w"] - k, CY + dy))

OBJ = {"Rooms": [], "Doors": [], "Spawns": [], "Lights": []}
oid = [0]
def obj(layer, name, typ, x, y, w=0, h=0, **props):
    oid[0] += 1; OBJ[layer].append(dict(id=oid[0], name=name, type=typ, x=x, y=y, w=w, h=h, props=props))
def spawn(name, typ, x, y, **p): obj("Spawns", name, typ, x * T + 8, y * T + 8, **p)

# =================================================================== GATES & CORRIDORS
def gate_seq(n, boss):
    """Which of the 3 source rows (0 top, 1 middle, 2 bottom) each of n cells uses."""
    if boss: return [0] + [1 if k == n // 2 else 2 for k in range(1, n)]
    return [0] + [1] * (n - 2) + [2]
def gate_column(name, gx):
    n = 2 * HW + 1
    for k, row in enumerate(gate_seq(n, name.startswith("boss"))):
        decor[CY - HW + k][gx] = G(f"{name}_{row}_0"); occ.add((gx, CY - HW + k))
for c in CORRS:
    boss = c["boss"]
    for gx, side, room in ((c["x0"], "exit", c["left"]), (c["x1"], "entrance", c["right"])):
        is_boss_gate = boss and side == "entrance"
        gate_column("boss_gate_closed" if is_boss_gate else "gate_open", gx)
        if is_boss_gate:
            place("boss_arch", gx, CY - HW - 1)
            light(gx * T + 8, (CY - HW - 1) * T + 2, 34, (255, 120, 50), 0.6, "golem_eye", flicker=False)
        else:
            walls[CY - HW - 1][gx] = G(("c" if theme_col[gx] == "castle" else "d") + "_low_lintel")
        obj("Doors", "BossGate" if is_boss_gate else "Gate", "door", gx * T, (CY - HW) * T, T, (2 * HW + 1) * T,
            room=room, corridor=c["id"], side=side, boss=is_boss_gate, closed_tile="boss_gate_closed" if is_boss_gate else "gate_closed")
    if not boss:
        torch(c["x0"] + CLEN[c["id"] - 1] // 2, up_row=CY - HW - 2)
        for _ in range(2 * HW):
            x = rng.randint(c["x0"] + 1, c["x1"] - 1); y = rng.choice([CY - HW, CY - HW + 1, CY + HW - 1, CY + HW])
            if decor[y][x] == 0: decor[y][x] = G(rng.choice(["rubble", "bones", "grass"]))
    else:
        torch(c["x0"] + 2, up_row=CY - HW - 2)

# ---------- golem vestibule (trader -> boss)
vx0, vx1 = VEST["x0"], VEST["x1"]
place("relief", vx0, VEST["y0"] - 1)
light((vx0 + 2) * T, (VEST["y0"] - 2) * T + 13, 46, (255, 120, 50), 0.7, "golem_eye", flicker=False)
place("golem", vx1 - 1, VEST["y0"]); place("golem_back", vx1 - 1, VEST["y1"])  # front view above, back view below: they face each other
for gy in (VEST["y0"] - 2,):   # only the front-facing golem shows its eyes
    light(vx1 * T, gy * T + 12, 28, (255, 120, 50), 0.6, "golem_eye", flicker=False)
for by in (VEST["y0"] + 1, VEST["y1"] - 1):
    put("brazier_lit", vx0, by); light(vx0 * T + 8, by * T + 4, 80, (255, 150, 70), 1.0, "brazier")
for (x, y, n) in [(vx0 + 2, VEST["y0"], "bones"), (vx0 + 4, VEST["y1"], "skull"), (vx0 + 1, VEST["y1"], "grass"), (vx0 + 3, VEST["y0"] + 1, "rubble"),
                  (vx1 - 2, VEST["y0"] + 1, "grass"), (vx0 + 2, VEST["y1"] - 1, "mushrooms")]:
    if decor[y][x] == 0: decor[y][x] = G(n)

# =================================================================== ROOMS
# --- 1 LOBBY: ruined medieval castle hall
r = RM["lobby"]
fx_ = AX(r, 6, 2); place("fireplace", r["x"] + fx_, r["y"] - 1); light((r["x"] + fx_ + 1) * T, (r["y"] - 1) * T + 10, 120, (255, 140, 60), 1.15, "fireplace")
for cx in (1, 11):
    place("window", r["x"] + SX(r, cx), r["y"] - 1); light((r["x"] + SX(r, cx)) * T + 8, (r["y"] - 1) * T + 4, 56, (110, 140, 210), 0.4, "moonlight", flicker=False)
for cx in (5, 8): place("tapestry", r["x"] + SX(r, cx), r["y"] - 1)
for cx in (4, 9): torch(r, cx, castle=True)
wtop(r, 3, up="c_up_shield"); wtop(r, 10, up="c_up_crack", low="c_low_crack")
corner_torches(r)
rput(r, "bookshelf", 1, 0); rput(r, "bookshelf_broken", 2, 0); rput(r, "armor", 10, 0); rput(r, "armor", 11, 0)
rput(r, "pillar_c", 2, 3); rput(r, "pillar_c", 10, 3); rput(r, "pillar_c", 2, 9); rput(r, "stump_c", 10, 9); rput(r, "fallen_c", 8, 11)
rput(r, "chandelier", 5, 10); rput(r, "table", 4, 2); rput(r, "chair", 6, 2); rput(r, "chair", 3, 4)
for (cx, cy, n) in [(7, 1, "rubble"), (1, 11, "rubble"), (12, 9, "rubble"), (4, 8, "rubble"),
                    (1, 12, "grass"), (10, 12, "barrel"), (11, 12, "crate"), (0, 4, "grass"), (7, 12, "bones")]:
    rput(r, n, cx, cy)
spawn("PlayerStart", "player_start", r["x"] + SX(r, 6), CY, room=1)

# --- 2 EASY: symmetric pillars
r = RM["easy"]
spawn_pillar(r)
for cx in (2, 6, 10): torch(r, cx)
for (cx, cy) in [(3, 3), (9, 3), (3, 9), (9, 9)]: rput(r, "pillar_d", cx, cy)
corner_torches(r)
for (cx, cy, n) in [(11, 0, "barrel"), (2, 12, "crate"), (1, 12, "barrel"), (11, 12, "crate"), (6, 0, "block_moss"), (6, 12, "block")]:
    rput(r, n, cx, cy)
scatter(r, ["bones", "grass", "rubble", "mushrooms"], 6, 0, True)

# --- 3 MEDIUM: normal light, torches burnt out (no flame), asymmetric cover
r = RM["medium"]
spawn_pillar(r)
for cx in (2, 6, 10): torch(r, cx, lit=False)
rput(r, "boulder", 2, 3); rput(r, "boulder", 8, 9); rput(r, "fallen_d", 7, 2)
for (cx, cy, n) in [(6, 5, "stump_d"), (10, 2, "stump_d"), (4, 9, "rock"), (3, 10, "rock"), (9, 5, "rock"), (5, 11, "block_moss"), (6, 11, "block"),
                    (1, 11, "brazier_off"), (11, 11, "brazier_off"), (0, 0, "cobweb_tl"), (12, 0, "cobweb_tr"), (12, 12, "barrel")]:
    rput(r, n, cx, cy)
scatter(r, ["bones", "skull", "mushrooms", "mushrooms", "rubble", "grass"], 10, 0)

# --- 4 HARD: symmetric fortress, spikes & explosive barrels
r = RM["hard"]
spawn_pillar(r)
for cx in (2, 6, 10): torch(r, cx)
for (cx, cy) in [(2, 2), (10, 2), (2, 10), (10, 10)]: rput(r, "pillar_d", cx, cy)
for (cx, cy) in [(6, 3), (6, 9)]: rput(r, "block_moss", cx, cy)
for (cx, cy) in [(3, 6), (9, 6)]: rput(r, "block", cx, cy)
for (cx, cy) in [(3, 3), (9, 3), (3, 9), (9, 9)]: rput(r, "spikes_off", cx, cy)
for (cx, cy) in [(6, 1), (6, 11)]: rput(r, "barrel_x", cx, cy)
corner_torches(r)
scatter(r, ["bones", "skull", "grass", "rubble"], 6, 0, True)

# --- 5 TRADER: small ruined castle shop (vertical rectangle)
r = RM["trader"]
place("window", r["x"] + SX(r, 4), r["y"] - 1); light((r["x"] + SX(r, 4)) * T + 8, (r["y"] - 1) * T + 4, 56, (110, 140, 210), 0.4, "moonlight", flicker=False)
for cx in (2, 6):
    wtop(r, cx, up="c_up_lantern"); light((r["x"] + SX(r, cx)) * T + 8, (r["y"] - 2) * T + 8, 80, (255, 190, 110), 0.9, "lantern")
wtop(r, 0, up="c_up_crack"); wtop(r, 8, up="c_up_vines", low="c_low_vines")
corner_torches(r)
rput(r, "shelf_potion", 1, 0); rput(r, "shelf_potion", 2, 0); rput(r, "shelf_weapons", 7, 0); rput(r, "pot", 6, 0)
rput(r, "stall", 3, 3); place("rug", r["x"] + AX(r, 3, 3), r["y"] + SY(r, 7))
# 4 empty shop display columns arranged as a rectangle (cols 2 & 6, rows 3 & 7) around the stall and rug
for slot, (cx, cy) in enumerate([(2, 3), (6, 3), (2, 7), (6, 7)], 1):
    rput(r, "pedestal", cx, cy); x, y = rc(r, cx, cy)
    for yy in (y - 1, y): ground[yy][x] = G(f"w_fl{x % 2}")  # clean planks under the column
    spawn("ShopItem", "shop_item", x, y - 1, room=5, slot=slot)
for (cx, cy, n) in [(1, 9, "crate"), (1, 10, "sack"), (7, 9, "pot"), (7, 10, "barrel"), (4, 10, "rubble"), (0, 8, "grass")]:
    rput(r, n, cx, cy)
spawn("Trader", "trader", r["x"] + AX(r, 3, 3) + 1, r["y"] + SY(r, 3) - 1, room=5)  # middle row of the stall

# --- 6 BOSS: huge symmetric golem arena
r = RM["boss"]
rx_ = AX(r, 10, 4); place("relief", r["x"] + rx_, r["y"] - 1)
light((r["x"] + rx_ + 2) * T, (r["y"] - 2) * T + 13, 46, (255, 120, 50), 0.7, "golem_eye", flicker=False)
for cx in (2, 6, 17, 21): torch(r, cx)
rcx_, rcy_ = r["x"] + r["w"] // 2, r["y"] + r["h"] // 2   # exact room centre
place("rune_big", rcx_ - 4, rcy_ + 4); light(rcx_ * T + 8, rcy_ * T + 8, 150, (140, 100, 230), 0.6, "rune", flicker=False)
for yy in range(rcy_ - 5, rcy_ + 6):
    for xx in range(rcx_ - 5, rcx_ + 6): clear.add((xx, yy)); RESERVED.add((xx, yy))   # keep debris off the circle
for k in range(12):                                         # ring of ritual candles just outside the circle
    a = math.radians(k * 30 + 15)
    x_, y_ = rcx_ + int(round(math.cos(a) * 5.6)), rcy_ + int(round(math.sin(a) * 5.6))
    put("candles", x_, y_); light(x_ * T + 8, y_ * T + 6, 30, (255, 170, 90), 0.6, "candle")
# 4 large pillars, mirror-symmetric (anchor = left column, bottom row; room-relative cells)
for (ax, by) in [(8, 9), (r["w"] - 11, 9), (8, 28), (r["w"] - 11, 28)]:
    place("big_pillar_xl", r["x"] + ax, r["y"] + by)
# extra cover: boulders, broken / toppled pillars, stumps (room-relative cells, kept off the rune & candles)
for (name, ax, by) in [("boulder", 4, 5), ("boulder", 29, 30),
                       ("big_pillar_broken", 13, 5), ("big_pillar_broken", 19, 30),
                       ("big_pillar_fallen", 3, 23), ("big_pillar_fallen", 28, 12),
                       ("fallen_d", 20, 9), ("fallen_d", 13, 25),
                       ("stump_d", 11, 10), ("stump_d", 23, 24), ("stump_d", 30, 21), ("stump_d", 5, 13)]:
    if name in MULTI: place(name, r["x"] + ax, r["y"] + by)
    else: put(name, r["x"] + ax, r["y"] + by)
for (ax, by) in [(6, 11), (27, 23), (15, 8), (21, 27)]:   # small loose rocks (bullets pass over)
    put("rock", r["x"] + ax, r["y"] + by)
for (cx, cy) in [(11, 4), (11, 18)]: rput(r, "block_moss", cx, cy)
for (cx, cy) in [(4, 11), (18, 11)]: rput(r, "block", cx, cy)
corner_torches(r)
for (cx, cy) in [(11, 1), (11, 21)]:
    rput(r, "brazier_lit", cx, cy); x, y = rc(r, cx, cy); light(x * T + 8, y * T + 4, 80, (255, 150, 70), 1.0, "brazier")
for (cx, cy, n) in [(1, 0, "cobweb_tl"), (21, 0, "cobweb_tr"), (8, 14, "skull"), (14, 8, "bones"), (19, 15, "rubble"), (3, 16, "rubble")]: rput(r, n, cx, cy)
scatter(r, ["grass", "grass", "bones", "rubble", "mushrooms"], 14, 0, True)
cx_, cy_ = rc(r, 11, 11)
spawn("BossSpawn", "boss_spawn", cx_, cy_, room=6)  # boss rises from the centre of the circle; spawn("Portal", "portal", cx_, cy_, room=6, appears="after_boss")
spawn("Chest", "chest", cx_, cy_ + 6, room=6, appears="after_boss")  # just below the circle

# ---------- enemies & room objects
for r in ROOMS:
    obj("Rooms", f"Room{r['id']}_{r['name']}", "room", r["x"] * T, r["y"] * T, r["w"] * T, r["h"] * T,
        room=r["id"], kind=r["kind"], tier=r.get("tier", ""), enemies=r.get("enemies", 0), dark=r.get("dark", False), ambient=r["amb"])
    if r.get("enemies") and r["id"] in SPAWNERS:
        sx_, sy_ = SPAWNERS[r["id"]]
        bx, byy = (sx_ + 0.5) * T, (sy_ + 0.5) * T          # centre of the pillar footprint
        obj("Spawns", "EnemySpawner", "enemy_spawner", int(bx), int((sy_ + 1) * T), room=r["id"], tier=r["tier"])
        n = r["enemies"]
        for i in range(n):
            a = math.pi / 2 + 2 * math.pi * i / n             # first one straight below the pillar
            obj("Spawns", "EnemySpawn", "enemy_spawn", int(bx + math.cos(a) * 2.6 * T), int(byy + math.sin(a) * 2.2 * T),
                room=r["id"], tier=r["tier"])
    elif r.get("enemies"):
        cells = [c for c in free_cells(r, 2) if all((c[0] + dx, c[1] + dy) not in occ for dx in (-1, 0, 1) for dy in (-1, 0, 1))]
        rng.shuffle(cells)
        for (x, y) in cells[:r["enemies"]]: spawn("EnemySpawn", "enemy_spawn", x, y, room=r["id"], tier=r["tier"])
obj("Rooms", "BossVestibule", "vestibule", VEST["x0"] * T, VEST["y0"] * T, (VEST["x1"] - VEST["x0"] + 1) * T, (VEST["y1"] - VEST["y0"] + 1) * T, room=6)
for L in LIGHTS:
    if L["kind"] == "player_light_preview": continue
    obj("Lights", L["kind"], "light", L["x"], L["y"], radius=L["r"], color="#%02x%02x%02x" % L["c"], intensity=round(L["i"], 2), flicker=L["flicker"])

# =================================================================== RENDER
LAYERS = [("Ground", ground), ("Shadows", shadows), ("Walls", walls), ("Decor", decor), ("Overhead", overhead)]
def render():
    im = Image.new("RGBA", (W * T, H * T), (6, 8, 14, 255))
    for _, layer in LAYERS:
        for y in range(H):
            for x in range(W):
                g = layer[y][x]
                if g: im.alpha_composite(TILES[g - 1][1], (x * T, y * T))
    return im
def lit(img):
    arr = np.asarray(img.convert("RGB")).astype(np.float32) / 255
    S = 2; gh, gw = H * T // S, W * T // S
    amb = np.full((H, W), 0.46, np.float32)
    for c in CORRS: amb[CY - HW - 2:CY + HW + 2, c["x0"]:c["x1"] + 1] = 0.55
    amb[VEST["y0"] - 3:VEST["y1"] + 2, VEST["x0"]:VEST["x1"] + 1] = 0.55
    for r in ROOMS: amb[max(0, r["y"] - 3):r["y"] + r["h"] + 1, r["x"] - 1:r["x"] + r["w"] + 1] = r["amb"]
    up = np.kron(amb, np.ones((T // S, T // S), np.float32))
    ai = Image.fromarray(np.clip(up * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))
    a = np.asarray(ai).astype(np.float32) / 255
    Lm = np.stack([a * 0.80, a * 0.88, a * 1.08], -1)
    ys, xs = np.mgrid[0:gh, 0:gw]; xs = xs * S + S / 2; ys = ys * S + S / 2
    for L in LIGHTS:
        r = L["r"]; x0, x1 = max(0, int((L["x"] - r) / S)), min(gw, int((L["x"] + r) / S) + 1); y0, y1 = max(0, int((L["y"] - r) / S)), min(gh, int((L["y"] + r) / S) + 1)
        d = np.hypot(xs[y0:y1, x0:x1] - L["x"], ys[y0:y1, x0:x1] - L["y"])
        f = np.clip(1 - d / r, 0, 1) ** 1.5 * L["i"]
        Lm[y0:y1, x0:x1] += f[..., None] * (np.array(L["c"], np.float32) / 255)
    Lm = np.minimum(np.round(Lm * 12) / 12, 1.4)
    full = np.kron(Lm, np.ones((S, S, 1), np.float32))
    return Image.fromarray((np.clip(arr * full, 0, 1) * 255).astype(np.uint8))
flat = render(); flat.save(f"{OUT}/preview_flat_1x.png")
li = lit(flat); li.save(f"{OUT}/preview_lit_1x.png"); li.resize((li.width * 2, li.height * 2), Image.NEAREST).save(f"{OUT}/preview_lit_2x.png")
os.makedirs(f"{OUT}/closeups", exist_ok=True)
crops = [(r["key"], r["x"] - 3, r["y"] - 4, r["x"] + r["w"] + 3, r["y"] + r["h"] + 2) for r in ROOMS]
crops.append(("golem_gate", VEST["x0"] - 5, VEST["y0"] - 5, RM["boss"]["x"] + 6, VEST["y1"] + 3))
for i, (k, x0, y0, x1, y1) in enumerate(crops):
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(W, x1), min(H, y1)
    c = li.crop((x0 * T, y0 * T, x1 * T, y1 * T)); c.resize((c.width * 3, c.height * 3), Image.NEAREST).save(f"{OUT}/closeups/{i + 1 if i < 6 else 7}_{k}.png")
big = sheet.resize((sheet.width * 3, sheet.height * 3), Image.NEAREST)
bg = Image.new("RGBA", big.size, (40, 42, 52, 255)); bg.alpha_composite(big); bg.save(f"{OUT}/tileset_preview_3x.png")

# =================================================================== TILED EXPORT
def pval(k, v):
    if isinstance(v, bool): return f'<property name="{k}" type="bool" value="{str(v).lower()}"/>'
    if isinstance(v, int): return f'<property name="{k}" type="int" value="{v}"/>'
    if isinstance(v, float): return f'<property name="{k}" type="float" value="{v}"/>'
    if isinstance(v, str) and v.startswith("#"): return f'<property name="{k}" type="color" value="#ff{v[1:]}"/>'
    return f'<property name="{k}" value="{v}"/>'
tt = []
for i, (n, _, p) in enumerate(TILES):
    props = [pval("name", n)] + [pval(k, v) for k, v in p.items() if v is not False]
    tt.append(f' <tile id="{i}"><properties>{"".join(props)}</properties></tile>')
open(f"{OUT}/ancient_dungeon_tileset.tsx", "w").write(f'''<?xml version="1.0" encoding="UTF-8"?>
<tileset version="1.10" tiledversion="1.10.2" name="ancient_dungeon_tileset" tilewidth="{T}" tileheight="{T}" tilecount="{len(TILES)}" columns="{COLS}">
 <image source="ancient_dungeon_tileset.png" width="{COLS * T}" height="{ROWS * T}"/>
{chr(10).join(tt)}
</tileset>
''')
def csv(l): return ",\n".join(",".join(str(v) for v in row) for row in l)
parts = [f' <layer id="{i}" name="{n}" width="{W}" height="{H}">\n  <data encoding="csv">\n{csv(l)}\n  </data>\n </layer>' for i, (n, l) in enumerate(LAYERS, 1)]
lid = len(LAYERS) + 1
for gname, lst in OBJ.items():
    items = []
    for o in lst:
        pr = "".join(pval(k, v) for k, v in o["props"].items())
        wh = f' width="{o["w"]}" height="{o["h"]}"' if o["w"] else ""
        items.append(f'  <object id="{o["id"]}" name="{o["name"]}" type="{o["type"]}" x="{o["x"]}" y="{o["y"]}"{wh}><properties>{pr}</properties>{"" if o["w"] else "<point/>"}</object>')
    parts.append(f' <objectgroup id="{lid}" name="{gname}">\n' + "\n".join(items) + "\n </objectgroup>"); lid += 1
open(f"{OUT}/ancient_dungeon_map.tmx", "w").write(f'''<?xml version="1.0" encoding="UTF-8"?>
<map version="1.10" tiledversion="1.10.2" orientation="orthogonal" renderorder="right-down" width="{W}" height="{H}" tilewidth="{T}" tileheight="{T}" infinite="0" nextlayerid="{lid}" nextobjectid="{oid[0] + 1}">
 <tileset firstgid="1" source="ancient_dungeon_tileset.tsx"/>
{chr(10).join(parts)}
</map>
''')
print("map", W, "x", H, "tiles", len(TILES), "lights", len(OBJ["Lights"]), "doors", len(OBJ["Doors"]),
      "enemies", sum(1 for o in OBJ["Spawns"] if o["type"] == "enemy_spawn"))
for r in ROOMS: print(r["id"], r["name"], r["x"], r["y"], r["w"], "x", r["h"])
