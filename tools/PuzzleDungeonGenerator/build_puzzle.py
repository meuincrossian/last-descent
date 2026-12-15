"""Puzzle Dungeon generator: a large, non-linear puzzle map in the Ancient Dungeon style.

Reuses the Ancient Dungeon tileset as it is (reads its .tsx, so tile ids never change) and paints a
small extra sheet of puzzle props (pressure plates, levers, glyph dials, rune tiles, orbs, front gates).

Usage:  python build_puzzle.py [seed]
Writes:
  Assets/Art/PuzzleDungeon/puzzle_dungeon_map.tmx      Tiled map (layers + Rooms/Spawns/Lights/Puzzles objects)
  Assets/Art/PuzzleDungeon/puzzle_props.png/.json      32px puzzle sprite sheet + slice rects
  RoomRenders/PuzzleDungeon/*.png                      previews (full map + one per room)

Two-player co-op, asymmetric layout. P1 starts in the West Cell, P2 in the East Crypt; each frees the other,
then every puzzle has its clue on one player's side and its controls on the other's. Both meet in the
Crate Hall and open the Great Gate together (4 orbs + split glyph code + two plates held at once).
"""
import sys, os, re, math, json, random
import xml.etree.ElementTree as ET
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "AncientDungeonGenerator"))
import art as A
import maya_theme; maya_theme.apply(A)   # Maya / Aztec temple look
from art import T

PROJ = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(PROJ, "Assets", "Art", "AncientDungeon")
OUT = os.path.join(PROJ, "Assets", "Art", "PuzzleDungeon")
PREV = os.path.join(PROJ, "RoomRenders", "PuzzleDungeon")
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
rng = random.Random(int(sys.argv[1]) if len(sys.argv) > 1 else 7)

# =================================================================== EXISTING TILESET (read only)
tsx = ET.parse(os.path.join(SRC, "ancient_dungeon_tileset.tsx")).getroot()
TS_COLS = int(tsx.get("columns"))
ts_img = Image.open(os.path.join(SRC, "ancient_dungeon_tileset.png")).convert("RGBA")
NAME2GID, TPROPS, TIMG = {}, {}, {}
for t in tsx.findall("tile"):
    i = int(t.get("id"))
    props = {p.get("name"): p.get("value") for p in t.find("properties")}
    NAME2GID[props["name"]] = i + 1; TPROPS[i + 1] = props
    TIMG[i + 1] = ts_img.crop(((i % TS_COLS) * T, (i // TS_COLS) * T, (i % TS_COLS + 1) * T, (i // TS_COLS + 1) * T))
def G(n): return NAME2GID[n]
MULTI = {}
for n in NAME2GID:
    m = re.match(r"^(.*)_(\d+)_(\d+)$", n)
    if m:
        b, r, c = m.group(1), int(m.group(2)), int(m.group(3))
        rows, cols = MULTI.get(b, (0, 0)); MULTI[b] = (max(rows, r + 1), max(cols, c + 1))
FLAT = {"rug", "rune", "rune_big"}
WALLK = {"window", "tapestry", "fireplace", "relief", "boss_arch"}
def is_empty(n): return TIMG[G(n)].getbbox() is None

# =================================================================== PUZZLE SPRITES (16px, same palette)
PZ = {}
GLYPH_GLOW, GLYPH_DIM = (170, 130, 250), (70, 56, 110)
AMBER = (255, 190, 100)
RUNE_COL = [(226, 74, 70), (84, 146, 246), (92, 206, 112), (244, 204, 84)]       # red, blue, green, gold
ORB_COL = [(64, 200, 190), (86, 204, 236), (112, 224, 124), (250, 172, 72)]       # turquoise, cyan, green, amber
def dim(c, k): return tuple(int(v * k) for v in c)

def glyph(im, i, ox, oy, col):
    """6 carved symbols drawn in a 9x9 box at (ox, oy)."""
    cx, cy = ox + 4, oy + 4
    if i == 0:      # ring
        for y in range(9):
            for x in range(9):
                if 2.6 <= math.hypot(x - 4, y - 4) <= 4.1: A.px(im, ox + x, oy + y, col)
        A.px(im, cx, cy, col)
    elif i == 1:    # triangle
        A.poly(im, [(cx, oy), (ox + 8, oy + 8), (ox, oy + 8), (cx, oy)], col)
    elif i == 2:    # cross
        A.line(im, ox, oy, ox + 8, oy + 8, col); A.line(im, ox + 8, oy, ox, oy + 8, col)
    elif i == 3:    # diamond
        A.poly(im, [(cx, oy), (ox + 8, cy), (cx, oy + 8), (ox, cy), (cx, oy)], col); A.px(im, cx, cy, col)
    elif i == 4:    # crescent
        for y in range(9):
            for x in range(9):
                if math.hypot(x - 4, y - 4) <= 4.2 and math.hypot(x - 6, y - 3) > 3.4: A.px(im, ox + x, oy + y, col)
    else:           # trident
        A.line(im, cx, oy + 2, cx, oy + 8, col); A.line(im, ox + 1, oy, ox + 1, oy + 4, col); A.line(im, ox + 7, oy, ox + 7, oy + 4, col)
        A.line(im, ox + 1, oy + 4, ox + 7, oy + 4, col); A.px(im, cx, oy, col)

def slab(im, x0, y0, x1, y1, base=A.STN, hi=A.STN_HI, lo=A.STN_LO):
    A.rect(im, x0, y0, x1, y1, base); A.rect(im, x0, y0, x1, y0, hi); A.rect(im, x0, y0, x0, y1, hi)
    A.rect(im, x0, y1, x1, y1, lo); A.rect(im, x1, y0, x1, y1, lo)

def spr_plate(down):
    """Floor pressure plate: bronze-rimmed slab with a carved ring; pressed = sunk + green rune."""
    im = A.canvas()
    A.rect(im, 1, 2, 14, 14, (26, 28, 36))
    rim, rim_hi = (150, 116, 60), (196, 158, 84)
    if down:
        slab(im, 2, 4, 13, 14, (64, 66, 74), (76, 78, 86), (46, 46, 54))
        ring = (110, 236, 150)
    else:
        slab(im, 2, 2, 13, 12, (104, 106, 118), (130, 132, 142), (76, 78, 90))
        A.rect(im, 2, 13, 13, 14, (60, 50, 34)); A.rect(im, 2, 13, 13, 13, rim)
        ring = (64, 62, 76)
    cy = 9 if down else 7
    for y in range(16):
        for x in range(16):
            if 2.4 <= math.hypot(x - 7.5, y - cy) <= 3.4: A.px(im, x, y, ring)
    for (x, y) in ((2, 2), (13, 2)) if not down else ((2, 4), (13, 4)): A.px(im, x, y, rim_hi)
    A.outline(im); return im

def spr_lever(on, knob=A.GOLD):
    im = A.canvas()
    hx = 11 if on else 4
    A.line(im, 8, 10, hx, 3, A.WD_DK); A.line(im, 7, 10, hx - 1, 3, A.WD)
    A.ell(im, hx, 2, 1.6, 1.6, knob); A.px(im, hx - 1, 1, (255, 240, 190))
    slab(im, 4, 10, 11, 14, A.METAL, A.METAL_HI, A.METAL_DK)
    A.rect(im, 7, 12, 8, 12, (110, 230, 140) if on else (200, 60, 60))
    A.outline(im); A.ground_shadow(im, 4, 11, 15); return im

def spr_plaque(i):
    im = A.canvas()
    slab(im, 2, 2, 13, 13, (60, 58, 70), (82, 80, 92), (40, 38, 48))
    A.rect(im, 3, 3, 12, 12, (34, 32, 44)); glyph(im, i, 3, 3, GLYPH_GLOW)
    A.outline(im); return im

def spr_dial(i):
    im = A.canvas(1, 2)
    A.rect(im, 3, 28, 12, 31, A.CST_LO); A.rect(im, 3, 28, 12, 28, A.CST_HI)
    A.rect(im, 5, 16, 10, 27, A.CST); A.rect(im, 5, 16, 6, 27, A.CST_HI); A.rect(im, 9, 16, 10, 27, A.CST_LO)
    slab(im, 1, 3, 14, 15, (70, 66, 74), (92, 88, 96), (46, 44, 52))
    A.rect(im, 2, 4, 13, 14, (30, 26, 34)); glyph(im, i, 3, 5, AMBER)
    for x in (2, 13): A.px(im, x, 9, A.GOLD)
    A.outline(im); return im

def spr_rune(c, on):
    im = A.canvas()
    slab(im, 1, 2, 14, 14, (48, 52, 64), (60, 64, 78), (34, 36, 46))
    col = RUNE_COL[c] if on else dim(RUNE_COL[c], 0.6)
    for y in range(16):
        for x in range(16):
            d = math.hypot(x - 7.5, y - 8)
            if 4.2 <= d <= 5.3: A.px(im, x, y, col)
    for k in range(4):
        a = math.radians(k * 90 + 45 * c)
        A.px(im, int(7.5 + math.cos(a) * 2.2), int(8 + math.sin(a) * 2.2), col)
    if on: A.rect(im, 7, 7, 8, 8, (255, 255, 235))
    A.outline(im); return im

def spr_orb(c):
    im = A.canvas()
    col = ORB_COL[c]
    A.ell(im, 7.5, 7, 4, 4, col); A.ell(im, 8.3, 7.8, 2.6, 2.6, dim(col, 0.7))
    A.ell(im, 6.4, 5.8, 1.6, 1.4, tuple(min(255, v + 80) for v in col)); A.px(im, 6, 5, (255, 255, 255))
    A.outline(im)
    for x in range(5, 11): A.px(im, x, 14, (0, 0, 0, 70))
    return im

def spr_crystal():
    im = A.canvas(1, 2)
    A.rect(im, 3, 28, 12, 31, A.CST_LO); A.rect(im, 3, 28, 12, 28, A.CST_HI)
    A.rect(im, 5, 18, 10, 27, A.CST); A.rect(im, 5, 18, 6, 27, A.CST_HI); A.rect(im, 9, 18, 10, 27, A.CST_LO)
    A.rect(im, 2, 15, 13, 17, A.CST_HI); A.rect(im, 2, 17, 13, 17, A.CST_LO)
    for y in range(2, 13):
        hw = min(y - 2, 12 - y, 4); A.rect(im, 7.5 - hw, y, 7.5 + hw, y, (120, 210, 236))
    A.rect(im, 6, 4, 7, 7, (220, 250, 255)); A.rect(im, 9, 7, 10, 10, (60, 130, 180))
    A.outline(im); return im

def spr_tablet():
    im = A.canvas(1, 2)
    A.rect(im, 3, 4, 12, 29, (74, 72, 82)); A.ell(im, 7.5, 5, 4.5, 3, (74, 72, 82))
    A.rect(im, 3, 4, 3, 29, (94, 92, 102)); A.rect(im, 12, 4, 12, 29, (50, 48, 58))
    for y in range(9, 26, 3):
        for x in range(5, 11):
            if A.art.random() < 0.75: A.px(im, x, y, (40, 36, 52))
    A.rect(im, 2, 29, 13, 31, A.STN_LO); A.moss_patch(im, 4, 27, 3)
    A.outline(im); return im

def spr_gate_h(part, closed, seal=False):
    """Front-facing portcullis cell (1x2). part: l/m/r. Bottom tile is the blocking one."""
    im = A.canvas(1, 2)
    frame = (40, 34, 56) if seal else (44, 48, 62)
    A.rect(im, 0, 0, 15, 3, frame); A.rect(im, 0, 3, 15, 3, A.sh(frame, -14))
    if seal:
        for x in range(1, 15, 4): A.px(im, x, 1, GLYPH_GLOW)
    if part == "l": A.rect(im, 0, 0, 2, 31, frame); A.rect(im, 2, 0, 2, 31, A.sh(frame, 18))
    if part == "r": A.rect(im, 13, 0, 15, 31, frame); A.rect(im, 13, 0, 13, 31, A.sh(frame, -14))
    bar, bar_hi, bar_dk = A.METAL, A.METAL_HI, A.METAL_DK
    if closed:
        for bx in (4, 10):
            A.rect(im, bx, 4, bx + 1, 29, bar); A.px(im, bx, 30, bar_hi); A.rect(im, bx, 4, bx, 29, bar_hi)
        for y in (10, 20):
            A.rect(im, 0 if part != "l" else 3, y, 15 if part != "r" else 12, y + 1, bar_dk)
            A.rect(im, 0 if part != "l" else 3, y, 15 if part != "r" else 12, y, bar)
        if seal and part == "m":
            A.ell(im, 7.5, 15, 3.5, 3.5, (60, 40, 100)); glyph(im, 0, 4, 11, GLYPH_GLOW)
        elif not seal and part == "m":
            A.rect(im, 7, 11, 8, 11, (190, 50, 50))
    else:
        for bx in (4, 10):
            A.rect(im, bx, 4, bx + 1, 6, bar_dk); A.px(im, bx, 7, bar)
    A.outline(im); return im

def spr_maze_map(cols, rows, safe, start):
    """Parchment chart of the spike maze, drawn straight at the in-game resolution (12x4 px-tiles = 6x2 tiles in
    game) so it stays one flat sheet of paper: thin grid lines, one square per floor tile, every 5th line darker
    for quick counting (lines are BETWEEN squares, never through one). The safe path is one continuous red ribbon,
    its first square gold (the gold sun painted on the floor); the red-gold dashes above and below are the painted
    lines that bound the spike field. North is up."""
    W_, H_ = 192, 64
    im = Image.new("RGBA", (W_, H_), (0, 0, 0, 0))
    A.rect(im, 0, 0, W_ - 1, H_ - 1, (78, 52, 32)); A.rect(im, 2, 2, W_ - 3, H_ - 3, (210, 190, 146))
    cw, ch = 8, 6; gw, gh = cols * cw + 1, rows * ch + 1
    ox, oy = (W_ - gw) // 2, (H_ - gh) // 2
    line, line5 = (178, 156, 114), (122, 94, 62)
    for c in range(cols + 1):
        A.rect(im, ox + c * cw, oy, ox + c * cw, oy + gh - 1, line5 if c % 5 == 0 or c == cols else line)
    for r in range(rows + 1):
        A.rect(im, ox, oy + r * ch, ox + gw - 1, oy + r * ch, line5 if r in (0, rows) else line)
    red, gold = (150, 40, 32), (228, 170, 34)
    for (c, r) in safe:
        x0, y0 = ox + c * cw + 1, oy + r * ch + 1
        A.rect(im, x0 + 1, y0 + 1, x0 + cw - 3, y0 + ch - 3, gold if (c, r) == start else red)
        # join to the next square of the path so the ribbon reads as one line
        if (c + 1, r) in safe: A.rect(im, x0 + cw - 3, y0 + 1, x0 + cw + 1, y0 + ch - 3, red)
        if (c, r + 1) in safe: A.rect(im, x0 + 1, y0 + ch - 3, x0 + cw - 3, y0 + ch + 1, red)
    if start in safe:
        c, r = start; x0, y0 = ox + c * cw + 1, oy + r * ch + 1
        A.rect(im, x0 + 1, y0 + 1, x0 + cw - 3, y0 + ch - 3, gold)
    # grid lines show faintly through the ribbon, so the squares can be counted along the path too
    px_ = im.load()
    for c in range(cols + 1):
        for y in range(oy, oy + gh):
            if px_[ox + c * cw, y][:3] == red: px_[ox + c * cw, y] = (112, 26, 22, 255)
    for r in range(rows + 1):
        for x in range(ox, ox + gw):
            if px_[x, oy + r * ch][:3] == red: px_[x, oy + r * ch] = (112, 26, 22, 255)
    for y in (oy - 2, oy + gh + 1):
        for x in range(ox, ox + gw): A.rect(im, x, y, x, y, (176, 50, 36) if (x // 4) % 2 else (220, 170, 60))
    return im

def spr_maze_line(side):
    """Painted red-gold band on the floor where the spike field begins (side = edge of the tile it hugs)."""
    im = A.canvas()
    rows = [(214, 168, 64), (170, 52, 38), (170, 52, 38), (96, 30, 22)]
    for k, c in enumerate(rows):
        y = 15 - k if side == "S" else k
        for x in range(16): A.px(im, x, y, c if not (k == 0 and (x // 2) % 2) else (186, 140, 52))
    return im

def spr_maze_start():
    """Gold sun ring with an arrow pointing north: the first safe cell of the spike field."""
    im = A.canvas(); gold, dk = (232, 180, 48), (120, 80, 24)
    for y in range(16):
        for x in range(16):
            d = ((x - 7.5) ** 2 + (y - 7.5) ** 2) ** 0.5
            if 5.6 <= d <= 7.2: A.px(im, x, y, gold if d < 6.6 else dk)
    for i in range(4): A.rect(im, 7 - i, 4 + i, 8 + i, 4 + i, gold)
    A.rect(im, 7, 8, 8, 11, gold)
    return im


def spr_great(part, closed):
    """Great Gate cell (1x4): heavy bronze portcullis with gold studs and a glowing rune band."""
    im = A.canvas(1, 4)
    bz, bz_hi, bz_dk = (112, 84, 52), (150, 116, 70), (70, 52, 34)
    if closed:
        A.rect(im, 0, 0, 15, 63, (20, 16, 22))
        for bx in (2, 7, 12):
            A.rect(im, bx, 0, bx + 1, 60, bz); A.rect(im, bx, 0, bx, 60, bz_hi); A.px(im, bx, 61, bz_hi); A.px(im, bx + 1, 62, bz_dk)
        for y in (10, 30, 50):
            A.rect(im, 0, y, 15, y + 2, bz_dk); A.rect(im, 0, y, 15, y, bz_hi)
            for x in (2, 7, 12): A.px(im, x, y + 1, A.GOLD)
        A.rect(im, 0, 20, 15, 21, (60, 40, 100))
        for x in range(1, 16, 3): A.px(im, x, 20, GLYPH_GLOW)
        if part == "m": A.ell(im, 7.5, 40, 4, 4, (60, 40, 100)); glyph(im, 3, 4, 36, (255, 210, 120))
    else:
        A.rect(im, 0, 0, 15, 5, (20, 16, 22))
        for bx in (2, 7, 12): A.rect(im, bx, 0, bx + 1, 5, bz); A.px(im, bx, 6, bz_hi)
    if part == "l": A.rect(im, 0, 0, 0, 63, bz_dk)
    if part == "r": A.rect(im, 15, 0, 15, 63, bz_dk)
    return im

def spr_great_arch(cols=9, rows=5):
    """Stone arch framing the Great Gate (opening = the inner 7x4 tiles)."""
    w, h = cols * T, rows * T
    im = A.canvas(cols, rows)
    st, hi, lo = A.CST, A.CST_HI, A.CST_LO
    A.rect(im, 0, 0, w - 1, 15, st); A.rect(im, 0, 0, w - 1, 1, hi); A.rect(im, 0, 14, w - 1, 15, lo)
    for x0 in (0, w - 16):
        A.rect(im, x0 + 1, 0, x0 + 14, h - 1, st); A.rect(im, x0 + 1, 0, x0 + 2, h - 1, hi); A.rect(im, x0 + 13, 0, x0 + 14, h - 1, lo)
        for y in range(18, h - 2, 10): A.rect(im, x0 + 3, y, x0 + 12, y, lo)
        A.rect(im, x0, h - 4, x0 + 15, h - 1, A.STN_LO)
    A.rect(im, 0, 15, w - 1, 15, A.GOLD_DK)
    kx = w // 2
    A.poly(im, [(kx - 10, 15), (kx - 6, 0), (kx + 6, 0), (kx + 10, 15)], A.GOLD_DK); A.rect(im, kx - 5, 2, kx + 5, 13, (88, 82, 92))
    glyph(im, 0, kx - 4, 3, (255, 210, 120))
    for k, sx in enumerate((22, 40, w - 50, w - 32)):
        A.rect(im, sx, 4, sx + 9, 12, (34, 30, 42)); A.rect(im, sx, 4, sx + 9, 4, A.GOLD_DK)
        A.ell(im, sx + 4.5, 8.5, 2.5, 2.5, dim(ORB_COL[k], 0.55))
    A.moss_patch(im, 6, h - 10, 4); A.moss_patch(im, w - 8, 30, 4)
    A.outline(im)
    return im

for i in range(6): PZ[f"plaque_{i}"] = spr_plaque(i); PZ[f"dial_{i}"] = spr_dial(i)
for c in range(4):
    PZ[f"rune_{c}_off"] = spr_rune(c, False); PZ[f"rune_{c}_on"] = spr_rune(c, True); PZ[f"orb_{c}"] = spr_orb(c)
PZ["plate_up"] = spr_plate(False); PZ["plate_down"] = spr_plate(True)
PZ["lever_off"] = spr_lever(False); PZ["lever_on"] = spr_lever(True)
PZ["reset_off"] = spr_lever(False, A.RED_HI); PZ["reset_on"] = spr_lever(True, A.RED_HI)
import maya_statues
STATUES = maya_statues.make(A)                         # own RNG: puzzle answers stay the same
for _n, (_im, _w, _solid) in STATUES.items(): PZ[_n] = _im
def spr_lamp(on):
    """Sun disc set into the floor (feedback lamp of the Great Gate code)."""
    im = A.canvas(1, 1)
    A.ell(im, 7.5, 7.5, 6.5, 6.5, A.STN_DK); A.ell(im, 7.5, 7.5, 5.5, 5.5, A.STN_LO)
    rim = A.GOLD if on else A.STN
    for k in range(8):
        a = math.radians(k * 45); A.px(im, 7.5 + math.cos(a) * 5, 7.5 + math.sin(a) * 5, rim)
    A.ell(im, 7.5, 7.5, 3, 3, (255, 214, 120) if on else A.STN)
    if on: A.ell(im, 7.5, 7.5, 1.5, 1.5, (255, 244, 200))
    else: A.px(im, 7, 7, A.STN_DK); A.px(im, 8, 8, A.STN_DK)
    return im

def spr_carving():
    """Cracked floor slab with three faint glyph marks: an optional clue."""
    im = A.canvas(1, 1)
    A.rect(im, 1, 2, 14, 14, A.STN_LO); A.rect(im, 1, 2, 14, 2, A.STN_HI); A.rect(im, 1, 14, 14, 14, A.STN_DK)
    A.rect(im, 1, 2, 1, 14, A.STN_DK); A.rect(im, 14, 2, 14, 14, A.STN_DK)
    for k, gx in enumerate((2, 6, 10)):
        glyph(im, (k * 2 + 1) % 6, gx, 6, A.GOLD_DK)
    A.poly(im, [(11, 2), (9, 6), (10, 9)], A.STN_DK)
    return im

def spr_pic_frame():
    """Dark stone slot of a changing picture."""
    im = A.canvas(1, 1)
    A.rect(im, 0, 1, 15, 15, A.STN_DK); A.rect(im, 1, 2, 14, 14, (34, 28, 20)); A.rect(im, 0, 1, 15, 1, A.STN)
    return im
def spr_pic_arrow(up):
    """Lever pattern symbol: gold arrow up (lever pulled) or down."""
    im = A.canvas(1, 1); c = A.GOLD
    for k in range(5):
        y = (4 + k) if up else (12 - k)
        A.rect(im, 7 - k, y, 8 + k, y, c)
    A.rect(im, 6, 9 if up else 3, 9, 12 if up else 6, c)
    return im
def spr_pic_bar():
    im = A.canvas(1, 1); A.rect(im, 0, 13, 15, 15, (60, 46, 22)); A.rect(im, 0, 13, 15, 14, (255, 200, 90))
    return im
PZ["pic_frame"] = spr_pic_frame(); PZ["pic_down"] = spr_pic_arrow(False); PZ["pic_up"] = spr_pic_arrow(True); PZ["pic_bar"] = spr_pic_bar()
PZ["lamp_off"] = spr_lamp(False); PZ["lamp_on"] = spr_lamp(True); PZ["carving"] = spr_carving()
PZ["crystal"] = spr_crystal(); PZ["tablet"] = spr_tablet(); PZ["great_arch"] = spr_great_arch()
for p in "lmr":
    PZ[f"great_closed_{p}"] = spr_great(p, True); PZ[f"great_open_{p}"] = spr_great(p, False)
for p in "lmr":
    for closed in (True, False):
        PZ[f"gate_h_{'closed' if closed else 'open'}_{p}"] = spr_gate_h(p, closed)
        PZ[f"seal_h_{'closed' if closed else 'open'}_{p}"] = spr_gate_h(p, closed, True)
# Maya-temple art replaces the old sprites of the same name (Great Gate, tablet, plates, dials, runes...)
import maya_puzzle_art
_MAYA_ART, _maya_rune = maya_puzzle_art.make(A, glyph)
PZ.update(_MAYA_ART)
_scale2x = PZ.pop("_scale2x")
for c in range(4):
    PZ[f"rune_{c}_off"] = _maya_rune(c, False, RUNE_COL[c]); PZ[f"rune_{c}_on"] = _maya_rune(c, True, RUNE_COL[c])
    PZ[f"pic_rune_{c}"] = _scale2x(PZ[f"rune_{c}_on"])        # the big version shown in the changing picture

# =================================================================== LAYOUT
# Two players start apart (P1 west, P2 east) and can only get out by solving for each other.
# Rooms are hand-placed on purpose: different sizes, offsets and corridor lengths, no mirror axis.
PAD = 30
HW = 2                       # most corridors are 5 tiles wide; the Great Gate corridor is 7
ROOMS = [
    dict(id=1, key="cellA", name="WestCell", title="Jaguar Cell", x=4, y=66, w=13, h=11, theme="castle", floor="castle", amb=0.7),
    dict(id=2, key="library", name="Library", title="Codex Library", x=2, y=41, w=19, h=15, theme="castle", floor="wood", amb=0.72),
    dict(id=4, key="memory", name="MemoryRunes", title="Memory Shrine", x=34, y=47, w=17, h=15, theme="dungeon", floor="dungeon", amb=0.58),
    dict(id=5, key="crates", name="CrateHall", title="Boulder Hall", x=64, y=51, w=23, h=17, theme="dungeon", floor="dungeon", amb=0.68),
    dict(id=6, key="cellB", name="EastCrypt", title="Xibalba Crypt", x=100, y=61, w=15, h=13, theme="dungeon", floor="dungeon", amb=0.64),
    dict(id=7, key="maze", name="SpikeMaze", title="Spike Corridor", x=102, y=26, w=21, h=25, theme="dungeon", floor="dungeon", amb=0.64),
    dict(id=9, key="gate", name="GreatGateHall", title="Kukulkan Great Gate", x=44, y=20, w=33, h=17, theme="castle", floor="castle", amb=0.7, carpet=True),
    dict(id=10, key="exit", name="Exit", title="Exit", x=54, y=3, w=13, h=7, theme="dungeon", floor="dungeon", amb=0.9),
]
for r in ROOMS: r["x"] += PAD; r["y"] += PAD
RM = {r["key"]: r for r in ROOMS}; RID = {r["id"]: r for r in ROOMS}
# (a, b, orientation, door id or None, half width). h: a is west of b. v: a is north of b.
LINKS = [
    (2, 1, "v", "door_a1", 2),        # P1's cell: opened by the lever in P2's crypt
    (2, 4, "h", None, 2),             # library straight on to the memory hall
    (4, 5, "h", "door_memory", 2),    # P1 steps the runes, P2 reads the order
    (7, 6, "v", "door_b1", 2),        # P2's crypt: opened by the lever in P1's cell
    (5, 6, "h", "door_crypt", 2),     # P2's way to the meeting hall: the lever at the far end of the spike maze
    (9, 5, "v", "door_hold", 2),      # one holds the plate, the other latches it from the far side
    (10, 9, "v", "door_great", 3),    # the Great Gate
]
DOOR_RULES = {
    "door_a1": dict(requires="lever_open_a", msg="The Jaguar Cell door is open!"),
    "door_b1": dict(requires="lever_open_b", msg="The Xibalba Crypt door is open!"),
    "door_memory": dict(requires="memory", msg="The Memory Shrine opens the way to Boulder Hall."),
    "door_crypt": dict(requires="maze_lever", msg="The way from the Xibalba Crypt to Boulder Hall is open!"),
    "door_hold": dict(requires="hold_plate,gate_latch", any=True, latch=False, msg=""),
    "door_great": dict(requires="orbs,glyph,twin,time_seals", kind="great", msg="THE GREAT GATE OPENS! Run out together!"),
}
W = max(r["x"] + r["w"] for r in ROOMS) + PAD + 2
H = max(r["y"] + r["h"] for r in ROOMS) + PAD + 2
for r in ROOMS: r["cx"], r["cy"] = r["x"] + r["w"] // 2, r["y"] + r["h"] // 2

floor_ = [[False] * W for _ in range(H)]
def carve(x0, y0, x1, y1):
    for yy in range(y0, y1 + 1):
        for xx in range(x0, x1 + 1): floor_[yy][xx] = True
for r in ROOMS: carve(r["x"], r["y"], r["x"] + r["w"] - 1, r["y"] + r["h"] - 1)
CORRS = []
for a, b, o, door, hw in LINKS:
    Ra, Rb = RID[a], RID[b]
    if o == "h":   # straight corridor through the middle of the rows both rooms share
        lo, hi = max(Ra["y"], Rb["y"]), min(Ra["y"] + Ra["h"], Rb["y"] + Rb["h"]) - 1
        assert hi - lo >= 2 * hw, (a, b, lo, hi); m = (lo + hi) // 2
        c = dict(a=a, b=b, o=o, door=door, hw=hw, x0=Ra["x"] + Ra["w"], x1=Rb["x"] - 1, y0=m - hw, y1=m + hw, c=m)
    else:
        lo, hi = max(Ra["x"], Rb["x"]), min(Ra["x"] + Ra["w"], Rb["x"] + Rb["w"]) - 1
        assert hi - lo >= 2 * hw, (a, b, lo, hi); m = (lo + hi) // 2
        c = dict(a=a, b=b, o=o, door=door, hw=hw, x0=m - hw, x1=m + hw, y0=Ra["y"] + Ra["h"], y1=Rb["y"] - 1, c=m)
    assert c["x1"] >= c["x0"] and c["y1"] >= c["y0"], (a, b)
    carve(c["x0"], c["y0"], c["x1"], c["y1"]); CORRS.append(c)
LINK = {(c["a"], c["b"]): c for c in CORRS}

def isf(x, y): return 0 <= x < W and 0 <= y < H and floor_[y][x]
def room_at(x, y):
    for r in ROOMS:
        if r["x"] <= x < r["x"] + r["w"] and r["y"] <= y < r["y"] + r["h"]: return r
    return None
theme = [["dungeon"] * W for _ in range(H)]
for r in ROOMS:
    if r["theme"] == "castle":
        for yy in range(r["y"] - 3, r["y"] + r["h"] + 2):
            for xx in range(r["x"] - 2, r["x"] + r["w"] + 2): theme[yy][xx] = "castle"

ground = [[0] * W for _ in range(H)]; shadows = [[0] * W for _ in range(H)]
walls = [[0] * W for _ in range(H)]; decor = [[0] * W for _ in range(H)]; overhead = [[0] * W for _ in range(H)]
LIGHTS = []
def light(px_, py_, radius, color, inten, kind, flicker=True):
    LIGHTS.append(dict(x=px_, y=py_, r=radius, c=color, i=inten, kind=kind, flicker=flicker))

# ---------- walls (same rules as the Ancient Dungeon)
is_low = [[(not floor_[y][x]) and isf(x, y + 1) for x in range(W)] for y in range(H)]
is_up = [[(not floor_[y][x]) and (not is_low[y][x]) and y + 1 < H and is_low[y + 1][x] for x in range(W)] for y in range(H)]
PAIRS = {"dungeon": [(("plain", "plain"), 48), (("crack", "plain"), 7), (("plain", "crack"), 6), (("moss", "moss"), 14), (("moss", "plain"), 6),
                     (("vines", "vines"), 9), (("chains", "plain"), 4), (("plain", "skull"), 3), (("plain", "grate"), 4), (("plain", "moss"), 6)],
         "castle": [(("plain", "plain"), 50), (("crack", "plain"), 12), (("plain", "crack"), 10), (("moss", "moss"), 10), (("vines", "vines"), 8), (("plain", "moss"), 10)]}
def wpick(lst):
    tot = sum(w for _, w in lst); q = rng.uniform(0, tot)
    for v, w in lst:
        q -= w
        if q <= 0: return v
    return lst[-1][0]
for y in range(H):
    for x in range(W):
        if floor_[y][x]: continue
        th = "c" if theme[y][x] == "castle" else "d"
        if is_low[y][x]:
            up_v, low_v = wpick(PAIRS[theme[y][x]])
            if th == "c" and low_v not in ("plain", "crack", "moss", "vines", "lintel"): low_v = "plain"
            walls[y][x] = G(f"{th}_low_{low_v}")
            if y > 0 and is_up[y - 1][x]: walls[y - 1][x] = G(f"{th}_up_{up_v if (th == 'd' or up_v in ('plain', 'crack', 'moss', 'vines')) else 'plain'}")
        elif is_up[y][x]:
            if not walls[y][x]: walls[y][x] = G(f"{th}_up_plain")
        else:
            def side(nx, ny): return isf(nx, ny) or (0 <= nx < W and 0 <= ny < H and (is_low[ny][nx] or is_up[ny][nx]))
            near = any(side(x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1))
            if near:
                m = (1 if isf(x, y - 1) else 0) | (2 if side(x + 1, y) else 0) | (4 if isf(x, y + 1) else 0) | (8 if side(x - 1, y) else 0)
                walls[y][x] = G(f"cap_{m}")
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
            v = pick([("moss", 0.25 if near_wall else 0.08), ("crack", 0.08), ("stones", 0.05)]); n = f"cor_fl{par}" + (f"_{v}" if v else "")
        elif r["floor"] == "castle":
            if r.get("carpet") and r["cy"] - 1 <= y <= r["cy"] + 1:
                k = {r["cy"] - 1: "top", r["cy"]: "mid", r["cy"] + 1: "bot"}[y]; n = f"carpet_{k}" + ("_torn" if q < 0.15 else "")
            else:
                v = pick([("moss", 0.3 if near_wall else 0.06), ("broken", 0.05), ("crack", 0.10)]); n = f"c_fl{par}" + (f"_{v}" if v else "")
        elif r["floor"] == "wood":
            alt = x % 2
            n = "w_fl0_broken" if q < 0.02 else (f"w_fl{alt}_rot" if q < (0.28 if near_wall else 0.1) else f"w_fl{alt}")
        else:
            v = pick([("moss", 0.32 if near_wall else 0.08), ("crack", 0.06), ("stones", 0.05), ("puddle", 0.02)])
            n = f"d_fl{par}" + (f"_{v}" if v else "")
        ground[y][x] = G(n)
        t_ = 1 if (y > 0 and is_low[y - 1][x]) else 0; l_ = 0 if isf(x - 1, y) else 1; r_ = 0 if isf(x + 1, y) else 1
        if t_ or l_ or r_: shadows[y][x] = G(f"shadow_{t_}{l_}{r_}")

# =================================================================== PLACEMENT HELPERS
occ, clear = set(), set()
PSPR = []                                   # (sheet sprite, x, y-bottom) for the preview
def place(name, ax, ay):
    """Multi-tile tileset object, anchor = left column, bottom row."""
    rows, cols = MULTI[name]
    for r in range(rows):
        for c in range(cols):
            tn = f"{name}_{r}_{c}"
            if is_empty(tn): continue
            x, y = ax + c, ay - (rows - 1) + r; g = G(tn)
            if name in FLAT: ground[y][x] = g
            elif name in WALLK: walls[y][x] = g
            elif TPROPS[g].get("overhead") == "true": overhead[y][x] = g
            else: decor[y][x] = g; occ.add((x, y))
def put(name, x, y): decor[y][x] = G(name); occ.add((x, y))
def at(room, dx, dy): return room["x"] + dx, room["y"] + dy
def rput(room, name, dx, dy):
    x, y = at(room, dx, dy)
    if (x, y) in clear: return
    if name in MULTI: place(name, x, y)
    else: put(name, x, y)
def wall_torch(room, dx, castle=None):
    x = room["x"] + dx; yu = room["y"] - 2
    if isf(x, yu) or isf(x, yu + 1) or not is_up[yu][x]: return
    castle = room["theme"] == "castle" if castle is None else castle
    walls[yu][x] = G(("c" if castle else "d") + "_up_torch_lit"); light(x * T + 8, yu * T + 3, 124, (255, 160, 80), 1.15, "torch")
def corner_torches(room, inset=0):
    for dx, dy in [(inset, inset), (room["w"] - 1 - inset, inset), (inset, room["h"] - 1 - inset), (room["w"] - 1 - inset, room["h"] - 1 - inset)]:
        x, y = at(room, dx, dy)
        if (x, y) in clear or (x, y) in occ: continue
        place("torch_stand", x, y); light(x * T + 8, (y - 1) * T + 5, 124, (255, 160, 80), 1.15, "torch_stand")
def brazier_light(x, y): light(x * T + 8, y * T + 4, 80, (255, 150, 70), 1.0, "brazier")
def free_cells(room, margin=0):
    out = []
    for dy in range(margin, room["h"] - margin):
        for dx in range(margin, room["w"] - margin):
            x, y = at(room, dx, dy)
            if (x, y) not in occ and (x, y) not in clear and decor[y][x] == 0: out.append((x, y))
    return out
def scatter(room, names, n, near_wall=False):
    cells = free_cells(room)
    if near_wall: cells = [c for c in cells if any(not isf(c[0] + dx, c[1] + dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))] or cells
    rng.shuffle(cells)
    for (x, y) in cells[:n]: decor[y][x] = G(rng.choice(names))

OBJ = {"Rooms": [], "Doors": [], "Spawns": [], "Lights": [], "Puzzles": []}
oid = [0]
def obj(layer, name, typ, x, y, w=0, h=0, **props):
    oid[0] += 1; OBJ[layer].append(dict(id=oid[0], name=name, type=typ, x=x, y=y, w=w, h=h, props=props))
def pz(typ, x, y, sprite=None, name=None, **props):
    """Puzzle object on cell (x, y): Tiled point at the cell centre."""
    obj("Puzzles", name or typ, typ, x * T + 8, y * T + 8, **props); occ.add((x, y))
    if sprite: PSPR.append((sprite, x, y))
def pz_rect(typ, x, y, w, h, name=None, **props):
    obj("Puzzles", name or typ, typ, x * T, y * T, w * T, h * T, **props)
def tile_spr(name, x, y):
    """Tileset prop drawn by the puzzle builder (not baked in the Decor layer): preview only."""
    PSPR.append(("ts:" + name, x, y)); occ.add((x, y))

# keep every doorway approach free
for c in CORRS:
    Ra, Rb = RID[c["a"]], RID[c["b"]]
    if c["o"] == "h":
        for yy in range(c["y0"], c["y1"] + 1):
            for k in range(1, 4): clear.add((c["x0"] - k, yy)); clear.add((c["x1"] + k, yy))
    else:
        for xx in range(c["x0"], c["x1"] + 1):
            for k in range(1, 4): clear.add((xx, c["y0"] - k)); clear.add((xx, c["y1"] + k))

# =================================================================== DOORS
for c in CORRS:
    if not c["door"]: continue
    rule = DOOR_RULES[c["door"]]; kind = rule.get("kind", "gate")
    extra = dict(any=True) if rule.get("any") else {}
    if rule.get("latch") is False: extra["latch"] = False
    if c["o"] == "h":       # hidden wall across a west-east corridor: wall top (caps) ending in a wall face
        gx = (c["x0"] + c["x1"]) // 2
        th = "c" if theme[c["y0"] - 1][gx] == "castle" else "d"
        n = c["y1"] - c["y0"] + 1
        for k, yy in enumerate(range(c["y0"], c["y1"] + 1)):
            tile = "cap_10" if k < n - 2 else (f"{th}_up_plain" if k == n - 2 else f"{th}_low_crack")
            PSPR.append((f"ts:{tile}", gx, yy)); occ.add((gx, yy))
        pz_rect("door", gx, c["y0"], 1, n, name=c["door"], id=c["door"], orient="v", kind=kind, wall=th,
                requires=rule["requires"], message=rule["msg"], **extra)
    else:                   # front-facing portcullis set into the north wall of the southern room
        gy = c["y1"]
        th = "c" if theme[gy][c["x0"]] == "castle" else "d"
        mid = (c["x0"] + c["x1"]) // 2
        if kind == "great":
            pz_rect("arch", c["x0"] - 1, gy - 4, c["x1"] - c["x0"] + 3, 5, name="GreatArch")
            PSPR.append(("great_arch", c["x0"] - 1, gy))
        for k, xx in enumerate(range(c["x0"], c["x1"] + 1)):
            if kind == "great":
                PSPR.append((f"great_closed_c{k}", xx, gy))
            else:           # hidden wall: continues the room's north wall (face, upper face, wall top)
                PSPR.append(("ts:cap_1", xx, gy - 2)); PSPR.append((f"ts:{th}_up_plain", xx, gy - 1))
                PSPR.append((f"ts:{th}_low_{'crack' if xx == mid else 'plain'}", xx, gy))
            occ.add((xx, gy))
        if kind != "great": PSPR.append(("scuff", mid, gy + 1))
        pz_rect("door", c["x0"], gy, c["x1"] - c["x0"] + 1, 1, name=c["door"], id=c["door"], orient="h", kind=kind, wall=th,
                requires=rule["requires"], message=rule["msg"], **extra)
        if kind == "great":
            for k in (0, 1):
                light((c["x0"] - 1 + k * (c["x1"] - c["x0"] + 2)) * T + 8, (gy - 3) * T + 8, 70, (255, 200, 110), 0.9, "rune", flicker=False)

# =================================================================== ROOMS
def orb_pedestal(room, dx, dy, color, source=""):
    """Tileset pedestal + a puzzle orb floating on it (hidden until `source` is solved)."""
    x, y = at(room, dx, dy); place("pedestal", x, y)
    pz("orb", x, y, name=f"Orb{color}", color=color, source=source)
    if not source: PSPR.append((f"orb_{color}", x, y - 1))
    light(x * T + 8, (y - 1) * T + 6, 48, ORB_COL[color], 0.7, "rune", flicker=False)
def tablet(room, dx, dy, text):
    x, y = at(room, dx, dy); pz("tablet", x, y, sprite="tablet", text=text)
def stand_torch(room, dx, dy):
    x, y = at(room, dx, dy)
    if (x, y) in clear or (x, y) in occ: return
    place("torch_stand", x, y); light(x * T + 8, (y - 1) * T + 5, 124, (255, 160, 80), 1.1, "torch_stand")

CODE = rng.sample(range(6), 4)

# --- 1 WEST CELL: P1 starts locked in. Their lever frees P2; P1's own door opens from P2's side.
r = RM["cellA"]
place("window", r["x"] + 2, r["y"] - 1); light((r["x"] + 2) * T + 8, (r["y"] - 1) * T + 4, 56, (255, 196, 110), 0.5, "sunbeam", flicker=False)
wall_torch(r, 10)
stand_torch(r, 0, 10); stand_torch(r, 12, 3)
x, y = at(r, 2, 6); pz("lever", x, y, sprite="lever_off", name="LeverOpenB", id="lever_open_b", mode="oneshot")
tablet(r, 9, 7, "You are PLAYER 1 (move WASD, use E or F). Your partner is locked in the Xibalba Crypt. Pull the lever to open their door - your own cell only opens from the other side.")
for dx, dy, n in [(11, 9, "barrel"), (12, 9, "crate"), (1, 1, "cobweb_tl"), (4, 9, "bones"), (10, 4, "rubble"), (5, 2, "grass")]: rput(r, n, dx, dy)
rput(r, "pillar_c", 10, 5)
obj("Spawns", "PlayerStart", "player_start", (r["x"] + 5) * T + 8, (r["y"] + 7) * T + 8, room=1)

# --- 2 LIBRARY (P1 side, clue room): first half of the gate code + the spike-maze map for P2
r = RM["library"]
for i, g in enumerate(CODE[:2]):
    pz("plaque", r["x"] + 2 + 2 * i, r["y"] - 1, sprite=f"plaque_{g}", name=f"PlaqueFirst{i}", glyph=g, order=i)
light((r["x"] + 3) * T, (r["y"] - 1) * T + 8, 50, (255, 188, 90), 0.6, "rune", flicker=False)
MZ_W, MZ_H = RM["maze"]["w"], 9
def make_path():
    """A winding path exactly one tile wide, irregular on purpose: enter at the south edge and wander north with
    runs of uneven length, climbs of 1-3 tiles and the odd hook back south. A new tile never touches the path
    except where it came from, so there are no wide patches and no shortcuts through the spikes."""
    DIRS = {"U": (0, -1), "D": (0, 1), "L": (-1, 0), "R": (1, 0)}
    while True:
        c = rng.randint(2, MZ_W - 3); path = [(c, MZ_H - 1)]; cells = {path[0]}; prev = "U"; ok = True
        while path[-1][1] > 0 and len(path) < 70:
            x, y = path[-1]
            if prev in "LR": choices = [("U", 6), (prev, 3), ("D", 1 if y < MZ_H - 3 else 0)]
            else: choices = [("L", 5), ("R", 5), (prev, 2 if prev == "U" else 0)]
            opts = []
            for dname, w in choices:
                if w <= 0: continue
                dx, dy = DIRS[dname]
                run = rng.randint(1, 3) if dname in "UD" else rng.randint(2, 8)
                opts.append((dname, w, run))
            rng.shuffle(opts); opts.sort(key=lambda o: -o[1] * rng.random())
            moved = False
            for dname, _, run in opts:
                dx, dy = DIRS[dname]; step = []
                cx, cy = x, y
                for _ in range(run):
                    nx, ny = cx + dx, cy + dy
                    if not (1 <= nx <= MZ_W - 2 and 0 <= ny <= MZ_H - 2): break   # only the start tile touches the south edge
                    touching = [(nx + ax, ny + ay) for ax, ay in ((1, 0), (-1, 0), (0, 1), (0, -1))
                                if (nx + ax, ny + ay) in cells or (nx + ax, ny + ay) in step]
                    if (nx, ny) in cells or touching != [(cx, cy)]: break
                    step.append((nx, ny)); cx, cy = nx, ny
                    if ny == 0: break
                if step:
                    path += step; cells |= set(step); prev = dname; moved = True; break
            if not moved: ok = False; break
        if not ok or path[-1][1] != 0: continue
        turns = sum(1 for k in range(2, len(path)) if (path[k][0] - path[k-1][0], path[k][1] - path[k-1][1]) != (path[k-1][0] - path[k-2][0], path[k-1][1] - path[k-2][1]))
        xs = [x for x, _ in path]
        if 32 <= len(path) <= 56 and turns >= 10 and max(xs) - min(xs) >= 10: return path
SAFE = make_path()
RAW2X = {"maze_map": spr_maze_map(MZ_W, MZ_H, set(SAFE), SAFE[0])}   # drawn at final size: skip Scale2x / post
PZ["maze_map"] = RAW2X["maze_map"].resize((96, 32), Image.NEAREST)        # 16 px version for the preview render
PZ["mz_line_s"] = spr_maze_line("S"); PZ["mz_line_n"] = spr_maze_line("N"); PZ["mz_start"] = spr_maze_start()
pz_rect("mazemap", r["x"] + 10, r["y"] - 2, 6, 2, sprite="maze_map"); PSPR.append(("maze_map", r["x"] + 10, r["y"] - 1))
for dx in (6, 16): wall_torch(r, dx, castle=True)
place("window", r["x"] + 8, r["y"] - 1)
for dx, dy, n in [(1, 1, "bookshelf"), (4, 1, "bookshelf_broken"), (5, 1, "bookshelf"), (15, 1, "bookshelf"), (17, 1, "bookshelf_broken"),
                  (1, 9, "bookshelf"), (2, 9, "bookshelf"), (16, 13, "bookshelf_broken"), (15, 13, "bookshelf")]: rput(r, n, dx, dy)
rput(r, "table", 3, 6); rput(r, "chair", 5, 7); rput(r, "candles", 2, 5); rput(r, "table", 11, 10); rput(r, "candles", 13, 9)
light((r["x"] + 2) * T + 8, (r["y"] + 5) * T + 6, 30, (255, 170, 90), 0.6, "candle"); light((r["x"] + 13) * T + 8, (r["y"] + 9) * T + 6, 30, (255, 170, 90), 0.6, "candle")
rput(r, "rug", 9, 5)
tablet(r, 13, 4, "The two glyphs on the wall are the FIRST half of the Great Gate code. The map shows the safe path through the Spike Corridor - read it to player 2.")
scatter(r, ["rubble", "cobweb_tr"], 3, True)

# --- 4 MEMORY RUNES (P1 side): P1 walks the runes; the order lights up only in P2's crypt
r = RM["memory"]
wall_torch(r, 8); wall_torch(r, 14)
SEQ = [rng.randrange(4) for _ in range(6)]
for i in range(1, len(SEQ)):
    while SEQ[i] == SEQ[i - 1]: SEQ[i] = rng.randrange(4)
for c, (dx, dy) in enumerate([(5, 6), (10, 5), (12, 10), (4, 11)]):
    x, y = at(r, dx, dy); pz("rune", x, y, sprite=f"rune_{c}_off", name=f"Rune{c}", memory="memory", color=c)
pz("memory", r["x"] + 8, r["y"] + 8, name="MemoryPuzzle", id="memory", seq=",".join(map(str, SEQ))); occ.discard((r["x"] + 8, r["y"] + 8))
orb_pedestal(r, 14, 12, 2, source="memory")
tablet(r, 8, 13, "Four color runes on the floor. The order they light up only shows on the stone board in the Xibalba Crypt: player 2 touches the crystal there and reads it to you. Each round adds one more rune.")
for dx, dy in [(8, 3)]: rput(r, "pillar_d", dx, dy)
stand_torch(r, 0, 14); stand_torch(r, 16, 6)
scatter(r, ["bones", "mushrooms", "rubble"], 6, True)

# --- 5 CRATE HALL (meeting point): three changing pictures + the hold-plate door up to the Great Gate
# entrances: west (memory) rows 3-7, north (gate) columns 4-8, east (crypt) rows 11-15
r = RM["crates"]
wall_torch(r, 12); wall_torch(r, 15)
x, y = at(r, 21, 1); pz("plate", x, y, sprite="plate_up", name="HoldPlate", id="hold_plate", accept="player")
tablet(r, 19, 1, "This plate only HOLDS the north door open while someone stands on it. One player holds it, the other goes through and pulls the lever on the far side to lock the door open.")
stand_torch(r, 0, 16); stand_torch(r, 22, 4)
for dx, dy, n in [(11, 2, "rubble"), (16, 3, "bones")]: rput(r, n, dx, dy)

# changing pictures: a stone picture shows a pattern for a while, then changes - and so does the answer.
# All three together are a seal of the Great Gate.
def picture(kind, dx, dy, n, period, view=None, sym="pic_frame", **kw):
    x, y = at(r, dx, dy)
    extra = dict(view=view) if view is not None else {}
    cols = kw.pop("cols", n); rows_ = (n + cols - 1) // cols          # every slot is 2x2 tiles, so it reads from afar
    pz_rect("picture", x, y, cols * 2, rows_ * 2, name=f"Picture_{kind}", kind=kind, slots=n, cols=cols, period=period, group="time_seals", **extra, **kw)
    for i in range(n):
        sx, sy = x + 2 * (i % cols), y + 1 + 2 * (i // cols)
        PSPR.append(("pic_frame", sx, sy)); PSPR.append((sym if isinstance(sym, str) else sym[i], sx, sy))
        for ax in (0, 1):
            for ay in (0, 1): occ.add((sx + ax, sy - ay))
    for k in range(cols * 2): PSPR.append(("pic_bar", x + k, y + rows_ * 2))
    light((x + cols) * T, (y + rows_) * T, 60, (255, 200, 110), 0.5, "rune", flicker=False)
# A (west): P1 sees the picture, P2 steps on the runes
picture("runes", 2, 12, 4, 25, view=0, sym=[f"pic_rune_{c}" for c in (2, 0, 3, 1)])
for c, (dx, dy) in enumerate([(3, 9), (9, 9), (3, 16), (9, 16)]):
    x, y = at(r, dx, dy); pz("rune", x, y, sprite=f"rune_{c}_off", name=f"PicRune{c}", memory="pic_runes", color=c)
tablet(r, 1, 10, "Color rune picture: only PLAYER 1 can see it. Player 2 steps on the 4 color runes in the order shown. When time runs out, the picture changes - and so does the order.")
# B (centre): P2 sees the picture, P1 turns the dials
picture("dials", 11, 8, 3, 20, view=1, sym=["plaque_0", "plaque_3", "plaque_5"])
for i, dx in enumerate((11, 13, 15)):
    x, y = at(r, dx, 12); pz("dial", x, y, sprite="dial_0", name=f"PicDial{i}", lock="pic_dials", index=i, start=0, owner=0)
tablet(r, 13, 15, "Glyph picture: only PLAYER 2 can see it. Player 1 turns the three dials to match it before the picture changes.")
# C (east): both see the picture, four levers far apart
picture("levers", 18, 9, 4, 14, cols=2, sym=["pic_up", "pic_down", "pic_down", "pic_up"])
for i, (dx, dy) in enumerate([(17, 7), (22, 7), (17, 16), (22, 16)]):
    x, y = at(r, dx, dy); pz("lever", x, y, sprite="lever_off", name=f"PicLever{i}", id=f"pic_lever_{i}", mode="toggle", board="pic_levers", index=i)
tablet(r, 17, 14, "Lever picture: the four boxes match the four levers in the four corners. Gold arrow up means pull that lever, red arrow down means leave it. The picture changes fast - split up and run!")

# --- 6 EAST CRYPT: P2 starts locked in. Lever frees P1; memory crystal + rune board
r = RM["cellB"]
for c in range(4):
    x, y = r["x"] + 1 + c, r["y"] - 1
    pz("display", x, y, sprite=f"rune_{c}_off", name=f"Display{c}", memory="memory", color=c)
x, y = at(r, 3, 3); pz("crystal", x, y, sprite="crystal", name="MemoryCrystal", memory="memory")
light(x * T + 8, (y - 1) * T + 4, 70, (255, 206, 120), 0.7, "rune", flicker=False)
x, y = at(r, 12, 5); pz("lever", x, y, sprite="lever_off", name="LeverOpenA", id="lever_open_a", mode="oneshot")
tablet(r, 10, 9, "You are PLAYER 2 (move WASD, use E or F). Your partner is locked in the Jaguar Cell. Pull the lever to open their door.")
wall_torch(r, 12)
stand_torch(r, 0, 12); stand_torch(r, 14, 10)
for dx, dy, n in [(1, 11, "bones"), (6, 11, "skull"), (13, 1, "cobweb_tr"), (2, 8, "rubble")]: rput(r, n, dx, dy)
rput(r, "big_pillar_broken", 5, 7)
obj("Spawns", "PlayerStart2", "player2_start", (r["x"] + 8) * T + 8, (r["y"] + 9) * T + 8, room=6)

# --- 7 SPIKE MAZE (P2 side): invisible safe path, the map hangs in P1's library
r = RM["maze"]
mx0, my0 = r["x"], r["y"] + 13
wall_torch(r, 4); wall_torch(r, 15)
safe_abs = [(mx0 + c, my0 + rr) for (c, rr) in SAFE]
pz_rect("maze", mx0, my0, MZ_W, MZ_H, name="SpikeMaze", id="maze",
        safe=";".join(f"{x}:{y}" for x, y in safe_abs), checkpoint=f"{r['x'] + 6}:{r['y'] + 23}")
for yy in range(my0, my0 + MZ_H):
    for xx in range(mx0, mx0 + MZ_W): clear.add((xx, yy))
traps = [(mx0 + c, my0 + rr) for c in range(MZ_W) for rr in range(MZ_H) if (c, rr) not in SAFE]
# painted lines where the spike field begins (north and south of it) + the gold start sign on the first safe tile
for xx in range(r["x"], r["x"] + r["w"]):
    pz("decal", xx, my0 - 1, sprite="mz_line_s", name="MazeLineN", decal="mz_line_s"); occ.discard((xx, my0 - 1))
    pz("decal", xx, my0 + MZ_H, sprite="mz_line_n", name="MazeLineS", decal="mz_line_n"); occ.discard((xx, my0 + MZ_H))
sx0, sy0 = safe_abs[0]; pz("decal", sx0, sy0, sprite="mz_start", name="MazeStart", decal="mz_start")
for (x, y) in rng.sample(traps, 8): decor[y][x] = G(rng.choice(["bones", "skull"]))
stand_torch(r, 0, 12); stand_torch(r, 20, 12); stand_torch(r, 20, 23)
orb_pedestal(r, 16, 3, 0)
x, y = at(r, 13, 3); pz("lever", x, y, sprite="lever_off", name="MazeLever", id="maze_lever", mode="oneshot")
for i, g in enumerate(CODE[2:]):
    pz("plaque", r["x"] + 8 + 2 * i, r["y"] - 1, sprite=f"plaque_{g}", name=f"PlaqueLast{i}", glyph=g, order=2 + i)
light((r["x"] + 9) * T, (r["y"] - 1) * T + 8, 50, (255, 188, 90), 0.6, "rune", flicker=False)
for dx, dy in [(10, 4)]: rput(r, "big_pillar", dx, dy)
rput(r, "boulder", 3, 3)
tablet(r, 12, 23, "Between the two red lines the floor hides spike traps. The safe path is exactly 1 tile wide and starts on the tile with the gold sun. The map hangs in the Codex Library - player 1 must guide you. At the end of the corridor: an orb, a lever that opens the way to Boulder Hall, and two glyphs that are the LAST half of the Great Gate code.")
for dx, dy, n in [(18, 1, "cobweb_tr"), (7, 10, "rubble"), (17, 22, "bones")]: rput(r, n, dx, dy)

# --- 9 GREAT GATE HALL: 4 altars, 4 glyph dials, two far-apart plates both players must hold
r = RM["gate"]
for dx in (3, 9, 24, 30): wall_torch(r, dx, castle=True)
for i, (dx, col) in enumerate([(8, 0), (24, 2)]):
    x, y = at(r, dx, 2); place("pedestal", x, y); pz("altar", x, y, name=f"Altar{i}", color=col)
    light(x * T + 8, (y - 1) * T + 6, 40, ORB_COL[col], 0.45, "rune", flicker=False)
starts = []
for i, dx in enumerate((11, 13, 19, 21)):
    s = rng.randrange(6)
    while s == CODE[i]: s = rng.randrange(6)
    # P1 holds the FIRST half of the code (library) but turns the LAST two dials, and the other way round,
    # so each player must read their half to the partner
    x, y = at(r, dx, 6); pz("dial", x, y, sprite=f"dial_{s}", name=f"Dial{i}", lock="glyph", index=i, start=s, owner=1 if i < 2 else 0)
pz("glyphlock", r["x"] + 16, r["y"] + 9, name="GlyphLock", id="glyph", code=",".join(map(str, CODE))); occ.discard((r["x"] + 16, r["y"] + 9))
pz("orbcount", r["x"] + 16, r["y"] + 10, name="OrbCount", id="orbs", count=2); occ.discard((r["x"] + 16, r["y"] + 10))
for i, dx in enumerate((11, 13, 19, 21)):         # sun lamps (2x2 tiles, under the pair of dials they count): how many dials are right (not which)
    # lamps 0-1 count P2's dials and only P1 sees them; lamps 2-3 count P1's dials and only P2 sees them
    x, y = at(r, dx, 9); pz("lamp", x, y, sprite="lamp_off", name=f"SunLamp{i}", lock="glyph", index=i, view=0 if i < 2 else 1)
pz_rect("splitzone", r["x"], r["y"] - 2, r["w"], r["h"] + 2, name="GateSplitView")
_rc = RM["crates"]; pz_rect("splitzone", _rc["x"], _rc["y"] + 7, _rc["w"], _rc["h"] - 7, name="PictureSplitView")   # private split views in the hall
for i, (dx, dy) in enumerate([(1, 13), (31, 5)]):
    x, y = at(r, dx, dy); pz("plate", x, y, sprite="plate_up", name=f"TwinPlate{i}", id=f"twin_plate_{i}", group="twin", accept="player")
    light(x * T + 8, y * T + 8, 40, (200, 160, 90), 0.5, "rune", flicker=False)
x, y = at(r, 23, 14); pz("lever", x, y, sprite="lever_off", name="GateLatch", id="gate_latch", mode="oneshot")
tablet(r, 16, 11, "The GREAT GATE needs: the 3 pictures in Boulder Hall solved, 2 orbs on the pedestals, the 4-glyph code (first 2 in the Codex Library, last 2 in the Spike Corridor) and BOTH players standing on the two plates at the ends of the hall. Only player 2 can turn the two left dials, only player 1 the two right dials. The suns on the floor count your partner's correct dials - only YOUR eyes see them.")
for dx, dy in [(6, 9), (25, 10), (29, 13)]: rput(r, "pillar_c", dx, dy)
rput(r, "fallen_c", 9, 13); rput(r, "chandelier", 14, 14)
stand_torch(r, 0, 4); stand_torch(r, 32, 15)
for dx, dy, n in [(2, 7, "rubble"), (30, 2, "armor"), (31, 2, "armor"), (12, 15, "bones"), (20, 2, "rubble")]: rput(r, n, dx, dy)
scatter(r, ["rubble", "grass"], 6, True)

# --- 10 EXIT: daylight beyond the gate; both players must reach it
r = RM["exit"]
put("portal", r["cx"], r["y"] + 2)
light(r["cx"] * T + 8, (r["y"] + 1) * T + 8, 150, (255, 228, 160), 1.0, "sunbeam", flicker=False)
for dx in (1, 11): rput(r, "grass", dx, 5)
pz_rect("zone", r["x"], r["y"], r["w"], r["h"], name="WinZone", kind="win",
        text="You both escaped the Temple of Kukulkan together!")

# ---------- room objects + entry titles
for r in ROOMS:
    obj("Rooms", f"Room{r['id']}_{r['name']}", "room", r["x"] * T, r["y"] * T, r["w"] * T, r["h"] * T,
        room=r["id"], kind="lobby" if r["id"] in (1, 6) else "puzzle", tier="", enemies=0, ambient=r["amb"])
    if r["key"] != "exit":
        pz_rect("zone", r["x"] + 1, r["y"] + 1, r["w"] - 2, r["h"] - 2, name=f"Title_{r['name']}", kind="title", text=r["title"])
for L in LIGHTS:
    obj("Lights", L["kind"], "light", L["x"], L["y"], radius=L["r"], color="#%02x%02x%02x" % L["c"], intensity=round(L["i"], 2), flicker=L["flicker"])

# =================================================================== CLUE CARVINGS (optional hints for the Great Gate)
# Three small carvings, one on each side and one at the meeting point. Together they give the whole code,
# so players who share them can skip the guessing; without them the plaques + sun lamps still solve the gate.
GNAME = ["Circle", "Triangle", "Cross", "Diamond", "Crescent", "Trident"]
unused = [g for g in range(6) if g not in CODE]
# Split evenly: P1's side tells about P2's dials (left pair), P2's side about P1's dials (right pair).
CLUES = [
    ("memory", 15, 3, f'Old carving: "The {GNAME[CODE[0]]} opens the prayer, the {GNAME[CODE[1]]} follows right after." (count dials from the left)'),
    ("library", 7, 12, f'Old carving: "The {GNAME[unused[0]]} has no place on the Great Gate."'),
    ("maze", 3, 7, f'Old carving: "The {GNAME[CODE[3]]} ends the prayer, the {GNAME[CODE[2]]} stands right before it." (the rightmost dial is the last)'),
    ("cellB", 13, 10, f'Old carving: "The {GNAME[unused[1]]} has no place on the Great Gate."'),
]
def near_free(r, dx, dy):
    """The free floor cell closest to (dx, dy) inside room r."""
    best = None
    for yy in range(r["h"]):
        for xx in range(r["w"]):
            x, y = at(r, xx, yy)
            if (x, y) in occ or (x, y) in clear or decor[y][x] or not isf(x, y): continue
            d = (xx - dx) ** 2 + (yy - dy) ** 2
            if best is None or d < best[0]: best = (d, x, y)
    return best[1], best[2]
for i, (key, dx, dy, text) in enumerate(CLUES):
    x, y = near_free(RM[key], dx, dy)
    pz("carving", x, y, sprite="carving", name=f"Clue{i}", text=text)
    print(f"clue {i} in {key} at {x},{y}: {text}")

# =================================================================== MAYA STATUES (decoration, every size, whole or broken)
srng = random.Random(99)                     # separate RNG so adding statues never moves a puzzle
SKINDS = {k: (STATUES[k][0].width // T, STATUES[k][0].height // T) for k in ("st_idol", "st_head", "st_chacmool", "st_warrior",
          "st_serpent", "st_jaguar", "st_stela", "st_mask")}
SKINDS.update({"st_frag_arm": (1, 1), "st_frag_crown": (1, 1)})
# per room: statue kinds to place, and a local no-go area (keeps push lanes / the spike maze free)
STATUE_PLAN = {
    "cellA":    (["st_idol", "st_warrior", "st_frag_arm"], None),
    "library":  (["st_stela", "st_idol", "st_idol", "st_jaguar"], None),
    "memory":   (["st_serpent", "st_idol", "st_idol", "st_head"], None),
    "crates":   (["st_warrior", "st_idol", "st_head"], lambda dx, dy: dy >= 7 or 3 <= dx <= 9 or dx >= 19),
    "cellB":    (["st_jaguar", "st_idol", "st_chacmool", "st_frag_arm"], None),
    "maze":     (["st_idol", "st_idol", "st_head"], lambda dx, dy: dy >= 11),
    "gate":     (["st_mask", "st_stela", "st_stela", "st_serpent", "st_serpent", "st_jaguar", "st_warrior",
                  "st_warrior", "st_chacmool", "st_frag_crown"], None),
    "exit":     (["st_idol", "st_idol"], None),
}
def statue_spot(r, fw, fh, nogo):
    """Free spots against a wall: base row free, a ring of one cell around it free, the body may overlap the north wall."""
    spots = []
    for dy in range(0, r["h"]):
        for dx in range(0, r["w"] - fw + 1):
            if nogo and any(nogo(dx + k, dy) for k in range(fw)): continue
            x0, y = at(r, dx, dy)
            base = [(x0 + k, y) for k in range(fw)]
            if any(not isf(x, y) or (x, y) in occ or (x, y) in clear or decor[y][x] for x, y in base): continue
            ring = [(x, y + j) for x in range(x0 - 1, x0 + fw + 1) for j in (-1, 0, 1)]
            if any((c in occ) or (c in clear) or (isf(*c) and decor[c[1]][c[0]] and A_SOLID(decor[c[1]][c[0]])) for c in ring): continue
            body = [(x0 + k, y - j) for k in range(fw) for j in range(1, fh)]
            if any(y - j < r["y"] - 2 or (isf(x, yy) and ((x, yy) in occ or decor[yy][x])) for (x, yy) in body for j in [y - yy]): continue
            near_wall = any(not isf(x, y + j) for x in range(x0 - 1, x0 + fw + 1) for j in (-1, 0, 1))
            if near_wall: spots.append((x0, y))
    return spots
def A_SOLID(gid): return bool(TPROPS.get(gid, {}).get("solid"))
n_statues = 0
for key, (kinds, nogo) in STATUE_PLAN.items():
    r = RM[key]
    for kind in sorted(kinds, key=lambda k: -SKINDS[k][0] * SKINDS[k][1]):     # big ones first
        fw, fh = SKINDS[kind]
        spots = statue_spot(r, fw, fh, nogo)
        if not spots: continue
        x0, y = srng.choice(spots)
        frag = kind.startswith("st_frag")
        spr = kind if frag else srng.choice([kind, kind, kind + "_broken", kind + "_broken2"][: 4] if srng.random() < 0.6 else [kind + "_broken", kind + "_broken2"])
        obj("Puzzles", spr, "statue", x0 * T + fw * 8, y * T + 8, sprite=spr, fw=fw, solid=not frag)
        PSPR.append((spr, x0, y))
        for k in range(fw):
            for j in range(fh):
                occ.add((x0 + k, y - j))
        n_statues += 1
print(f"statues placed: {n_statues}")

# =================================================================== PUZZLE SHEET (Scale2x -> 32px)
for _n in list(PZ):
    if _n not in RAW2X: PZ[_n] = maya_theme.post(PZ[_n], strong=True)
def scale2x(im):
    a = np.asarray(im).astype(np.int64); h, w, _ = a.shape
    k = (a[..., 0] << 24) | (a[..., 1] << 16) | (a[..., 2] << 8) | a[..., 3]
    p = np.pad(k, 1, mode="edge")
    B, D, F, Hh, E = p[:-2, 1:-1], p[1:-1, :-2], p[1:-1, 2:], p[2:, 1:-1], k
    e0 = np.where((B == D) & (B != Hh) & (D != F), D, E); e1 = np.where((B == F) & (B != Hh) & (F != D), F, E)
    e2 = np.where((Hh == D) & (Hh != B) & (D != F), D, E); e3 = np.where((Hh == F) & (Hh != B) & (F != D), F, E)
    out = np.zeros((h * 2, w * 2), np.int64)
    out[0::2, 0::2], out[0::2, 1::2], out[1::2, 0::2], out[1::2, 1::2] = e0, e1, e2, e3
    rgba = np.stack([(out >> 24) & 255, (out >> 16) & 255, (out >> 8) & 255, out & 255], -1).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA")
SHEET_W = 512; xs, ys, rowh, rects = 0, 0, 0, []
big = {n: RAW2X[n] if n in RAW2X else scale2x(im) for n, im in PZ.items()}
for n, im in sorted(big.items(), key=lambda kv: (-kv[1].height, kv[0])):
    if xs + im.width > SHEET_W: xs, ys, rowh = 0, ys + rowh, 0
    rects.append((n, xs, ys, im.width, im.height)); xs += im.width; rowh = max(rowh, im.height)
sheet = Image.new("RGBA", (SHEET_W, ys + rowh), (0, 0, 0, 0))
for n, x0, y0, w0, h0 in rects: sheet.paste(big[n], (x0, y0))
sheet.save(os.path.join(OUT, "puzzle_props.png"))
json.dump({"sprites": [dict(name=n, x=x0, y=y0, w=w0, h=h0) for n, x0, y0, w0, h0 in rects]},
          open(os.path.join(OUT, "puzzle_props.json"), "w"), indent=1)

# =================================================================== PREVIEW
LAYERS = [("Ground", ground), ("Shadows", shadows), ("Walls", walls), ("Decor", decor), ("Overhead", overhead)]
def render():
    im = Image.new("RGBA", (W * T, H * T), (6, 8, 14, 255))
    for _, layer in LAYERS[:3]:
        for y in range(H):
            for x in range(W):
                if layer[y][x]: im.alpha_composite(TIMG[layer[y][x]], (x * T, y * T))
    # flat puzzle sprites first, then everything standing, sorted by bottom row
    stand = [(y, "d", x, layer) for layer in (decor, overhead) for y in range(H) for x in range(W) if layer[y][x]]
    items = []
    for (y, _, x, layer) in stand: items.append((y + (0.5 if layer is overhead else 0), ("tile", layer[y][x], x, y)))
    for (n, x, y) in PSPR:
        img = TIMG[G(n[3:])] if n.startswith("ts:") else PZ[n]
        flat = n.startswith(("plate", "rune_", "lamp_", "pic_", "plaque")) or n in ("maze_map", "great_arch", "carving", "scuff") or n.startswith(("plaque", "mz_"))
        cen = (img.width - T) // 2 if n.startswith(("dial_", "plaque_", "lamp_", "scuff")) else 0
        items.append((y - (100 if flat else 0) + 0.25, ("spr", img, x, y, cen)))
    for _, it in sorted(items, key=lambda t: t[0]):
        if it[0] == "tile": im.alpha_composite(TIMG[it[1]], (it[2] * T, it[3] * T))
        else: img = it[1]; im.alpha_composite(img, (it[2] * T - it[4], (it[3] + 1) * T - img.height))
    return im
def lit(img):
    arr = np.asarray(img.convert("RGB")).astype(np.float32) / 255
    S = 2; gh, gw = H * T // S, W * T // S
    amb = np.full((H, W), 0.5, np.float32)
    for r in ROOMS: amb[max(0, r["y"] - 3):r["y"] + r["h"] + 1, r["x"] - 1:r["x"] + r["w"] + 1] = r["amb"]
    up = np.kron(amb, np.ones((T // S, T // S), np.float32))
    ai = Image.fromarray(np.clip(up * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))
    a = np.asarray(ai).astype(np.float32) / 255
    Lm = np.stack([a * 1.00, a * 0.86, a * 0.62], -1)   # warm golden ambient, same as the Unity global light
    yy, xx = np.mgrid[0:gh, 0:gw]; xx = xx * S + S / 2; yy = yy * S + S / 2
    for L in LIGHTS:
        rr = L["r"]; x0, x1 = max(0, int((L["x"] - rr) / S)), min(gw, int((L["x"] + rr) / S) + 1); y0, y1 = max(0, int((L["y"] - rr) / S)), min(gh, int((L["y"] + rr) / S) + 1)
        d = np.hypot(xx[y0:y1, x0:x1] - L["x"], yy[y0:y1, x0:x1] - L["y"])
        Lm[y0:y1, x0:x1] += (np.clip(1 - d / rr, 0, 1) ** 1.5 * L["i"])[..., None] * (np.array(L["c"], np.float32) / 255)
    Lm = np.minimum(np.round(Lm * 12) / 12, 1.4)
    return Image.fromarray((np.clip(arr * np.kron(Lm, np.ones((S, S, 1), np.float32)), 0, 1) * 255).astype(np.uint8))
flat_img = render(); li = lit(flat_img)
li.save(os.path.join(PREV, "PuzzleDungeon_FullMap.png"))
li.resize((li.width // 2, li.height // 2), Image.LANCZOS).save(os.path.join(PREV, "PuzzleDungeon_FullMap_small.png"))
for r in ROOMS:
    x0, y0, x1, y1 = max(0, r["x"] - 3), max(0, r["y"] - 4), min(W, r["x"] + r["w"] + 3), min(H, r["y"] + r["h"] + 2)
    c = li.crop((x0 * T, y0 * T, x1 * T, y1 * T)); c.resize((c.width * 2, c.height * 2), Image.NEAREST).save(os.path.join(PREV, f"Room{r['id']}_{r['name']}.png"))
sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST).save(os.path.join(PREV, "puzzle_props_preview.png"))

# =================================================================== TILED EXPORT
def pval(k, v):
    if isinstance(v, bool): return f'<property name="{k}" type="bool" value="{str(v).lower()}"/>'
    if isinstance(v, int): return f'<property name="{k}" type="int" value="{v}"/>'
    if isinstance(v, float): return f'<property name="{k}" type="float" value="{v}"/>'
    if isinstance(v, str) and v.startswith("#"): return f'<property name="{k}" type="color" value="#ff{v[1:]}"/>'
    return f'<property name="{k}" value="{xml_escape(v)}"/>'
def xml_escape(s): return str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")
def csv(l): return ",\n".join(",".join(str(v) for v in row) for row in l)
parts = [f' <layer id="{i}" name="{n}" width="{W}" height="{H}">\n  <data encoding="csv">\n{csv(l)}\n  </data>\n </layer>' for i, (n, l) in enumerate(LAYERS, 1)]
lid = len(LAYERS) + 1
for gname, lst in OBJ.items():
    items = []
    for o in lst:
        pr = "".join(pval(k, v) for k, v in o["props"].items())
        wh = f' width="{o["w"]}" height="{o["h"]}"' if o["w"] else ""
        items.append(f'  <object id="{o["id"]}" name="{xml_escape(o["name"])}" type="{o["type"]}" x="{o["x"]}" y="{o["y"]}"{wh}><properties>{pr}</properties>{"" if o["w"] else "<point/>"}</object>')
    parts.append(f' <objectgroup id="{lid}" name="{gname}">\n' + "\n".join(items) + "\n </objectgroup>"); lid += 1
with open(os.path.join(OUT, "puzzle_dungeon_map.tmx"), "w", encoding="utf-8") as f:
    f.write(f'''<?xml version="1.0" encoding="UTF-8"?>
<map version="1.10" tiledversion="1.10.2" orientation="orthogonal" renderorder="right-down" width="{W}" height="{H}" tilewidth="{T}" tileheight="{T}" infinite="0" nextlayerid="{lid}" nextobjectid="{oid[0] + 1}">
 <tileset firstgid="1" source="../AncientDungeon/ancient_dungeon_tileset.tsx"/>
{chr(10).join(parts)}
</map>
''')
print("map", W, "x", H, "| rooms", len(ROOMS), "| corridors", len(CORRS), "| lights", len(OBJ["Lights"]), "| puzzle objects", len(OBJ["Puzzles"]))
print("glyph code", CODE, "| memory seq", SEQ, "| maze path", len(SAFE), "cells")
for r in ROOMS: print(f"  {r['id']:>2} {r['name']:<12} x={r['x']:>3} y={r['y']:>3} {r['w']}x{r['h']}")
