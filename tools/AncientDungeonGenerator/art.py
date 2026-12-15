"""Pixel-art tile painter: ancient mossy dungeon, Soul-Knight-like 3/4 oblique view, dark palette."""
import math, random
from PIL import Image

T = 16
art = random.Random(4242)

# ---------------------------------------------------------------- palette (darker, desaturated SK)
OL = (8, 10, 18)
DUN = dict(A=(56, 68, 88), B=(51, 62, 82), HI=(68, 82, 104), LO=(42, 52, 70), MO=(32, 40, 56))
COR = dict(A=(46, 56, 74), B=(42, 52, 70), HI=(56, 68, 88), LO=(34, 42, 58), MO=(26, 32, 46))
CAS = dict(A=(68, 63, 66), B=(62, 57, 61), HI=(80, 75, 78), LO=(50, 46, 50), MO=(36, 33, 39))
CAP, CAP_ED, CAP_HI = (14, 18, 30), (28, 36, 54), (46, 58, 84)
BRK, BRK_HI, BRK_MO, BRK_LO = (42, 54, 78), (58, 72, 100), (24, 30, 46), (30, 38, 58)
PLN, PLN_HI, PLN_LO = (32, 40, 60), (50, 62, 88), (14, 18, 28)
MOSS, MOSS_DK, MOSS_HI = (54, 82, 52), (34, 56, 40), (80, 112, 66)
CST, CST_HI, CST_LO, CST_MO = (70, 66, 72), (88, 84, 90), (52, 48, 56), (36, 34, 42)
PL, PL_HI, PL_DK, PL_GAP = (86, 60, 42), (104, 74, 52), (62, 42, 30), (30, 22, 18)
WD, WD_HI, WD_DK = (110, 74, 44), (138, 96, 58), (70, 46, 28)
GOLD, GOLD_DK = (190, 152, 62), (130, 98, 40)
RED, RED_DK, RED_HI = (130, 38, 46), (86, 24, 34), (160, 60, 62)
METAL, METAL_DK, METAL_HI = (84, 94, 112), (50, 58, 76), (122, 132, 150)
STN, STN_HI, STN_LO, STN_DK = (80, 82, 92), (104, 106, 116), (56, 58, 68), (36, 38, 46)
ROCK, ROCK_HI, ROCK_LO = (66, 72, 86), (88, 96, 110), (46, 50, 62)
FIRE1, FIRE2, FIRE3 = (236, 120, 40), (252, 170, 60), (255, 226, 120)
EYE, EYE_HI = (240, 120, 44), (255, 196, 110)
CARPET, CARPET_DK, CARPET_HI = (104, 30, 38), (74, 20, 28), (128, 44, 48)
BONE, BONE_DK = (186, 182, 170), (128, 124, 116)

# ---------------------------------------------------------------- primitives
def canvas(wt=1, ht=1): return Image.new("RGBA", (wt * T, ht * T), (0, 0, 0, 0))
def px(im, x, y, c):
    w, h = im.size
    if 0 <= x < w and 0 <= y < h: im.putpixel((int(x), int(y)), c if len(c) == 4 else tuple(c) + (255,))
def get(im, x, y):
    w, h = im.size
    return im.getpixel((x, y)) if 0 <= x < w and 0 <= y < h else (0, 0, 0, 0)
def rect(im, x0, y0, x1, y1, c):
    for y in range(int(y0), int(y1) + 1):
        for x in range(int(x0), int(x1) + 1): px(im, x, y, c)
def sh(c, d): return tuple(max(0, min(255, v + d)) for v in c[:3])
def ell(im, cx, cy, rx, ry, c):
    for y in range(int(cy - ry - 1), int(cy + ry + 2)):
        for x in range(int(cx - rx - 1), int(cx + rx + 2)):
            if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1: px(im, x, y, c)
def line(im, x0, y0, x1, y1, c):
    dx, dy = abs(x1 - x0), -abs(y1 - y0); sx = 1 if x0 < x1 else -1; sy = 1 if y0 < y1 else -1; err = dx + dy
    while True:
        px(im, x0, y0, c)
        if x0 == x1 and y0 == y1: break
        e2 = 2 * err
        if e2 >= dy: err += dy; x0 += sx
        if e2 <= dx: err += dx; y0 += sy
def poly(im, pts, c):
    for a, b in zip(pts, pts[1:]): line(im, a[0], a[1], b[0], b[1], c)
def noise(im, cols, n, box=None):
    w, h = im.size; x0, y0, x1, y1 = box or (0, 0, w - 1, h - 1)
    for _ in range(n):
        x, y = art.randint(x0, x1), art.randint(y0, y1)
        if get(im, x, y)[3] == 255: px(im, x, y, art.choice(cols))
def darken(im, x, y, d):
    p = get(im, x, y)
    if p[3]: px(im, x, y, sh(p, d) + (p[3],))
def outline(im, col=OL):
    src = im.copy(); w, h = im.size
    for y in range(h):
        for x in range(w):
            if src.getpixel((x, y))[3] == 0:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    if get(src, x + dx, y + dy)[3] == 255: px(im, x, y, col); break
def ground_shadow(im, x0, x1, y, a=90):
    for x in range(x0, x1 + 1):
        if get(im, x, y)[3] == 0: px(im, x, y, (0, 0, 0, a))
def shade_shape(im, base, hi, lo, mask=None):
    src = im.copy(); w, h = im.size
    for y in range(h):
        for x in range(w):
            if src.getpixel((x, y))[3] != 255: continue
            if mask and not mask(x, y): continue
            if get(src, x, y - 1)[3] == 0 or get(src, x, y - 2)[3] == 0: px(im, x, y, hi)
            elif get(src, x + 1, y)[3] == 0 or get(src, x, y + 1)[3] == 0 or get(src, x + 1, y + 1)[3] == 0: px(im, x, y, lo)
            else: px(im, x, y, base)
def moss_patch(im, cx, cy, n):
    x, y = cx, cy
    for _ in range(n * 3):
        if get(im, x, y)[3] == 255: px(im, x, y, art.choice([MOSS, MOSS, MOSS_DK, MOSS_HI]))
        x += art.choice([-1, 0, 1]); y += art.choice([-1, 0, 1])
def moss_top(im, p=0.6, maxlen=3, tuft=0.25):
    w, h = im.size; src = im.copy()
    for x in range(w):
        top = next((y for y in range(h) if src.getpixel((x, y))[3] == 255), None)
        if top is None or art.random() > p: continue
        L = art.randint(1, maxlen)
        for k in range(L):
            if get(src, x, top + k)[3] == 255: px(im, x, top + k, MOSS if k < L - 1 else MOSS_DK)
        if art.random() < tuft: px(im, x, top - 1, MOSS_HI)
def paste_tiles(dst, tiles_grid):
    for r, row in enumerate(tiles_grid):
        for c, t in enumerate(row): dst.alpha_composite(t, (c * T, r * T))
    return dst

# ---------------------------------------------------------------- floors
def stone_floor(pal, par=0, var=None):
    im = canvas(); base = pal["A"] if par == 0 else pal["B"]
    rect(im, 0, 0, 15, 15, base)
    rect(im, 0, 0, 15, 0, pal["MO"]); rect(im, 0, 0, 0, 15, pal["MO"])
    rect(im, 1, 1, 15, 1, pal["HI"]); rect(im, 1, 1, 1, 15, pal["HI"])
    rect(im, 2, 15, 15, 15, pal["LO"]); rect(im, 15, 2, 15, 15, pal["LO"])
    noise(im, [pal["HI"], pal["LO"], sh(base, -4)], 7, (2, 2, 14, 14))
    if var == "crack":
        poly(im, [(4, 2), (6, 5), (6, 7), (9, 9), (10, 12), (12, 14)], pal["MO"]); poly(im, [(6, 7), (3, 10)], pal["MO"])
    elif var == "stones":
        for (x, y) in [(4, 5), (10, 10), (11, 4)]: rect(im, x, y, x + 1, y + 1, pal["LO"]); px(im, x, y, pal["HI"])
    elif var == "moss":
        moss_patch(im, art.randint(4, 11), art.randint(4, 11), art.randint(4, 8))
        for i in range(16):
            if art.random() < 0.5: px(im, i, 0, MOSS_DK)
            if art.random() < 0.5: px(im, 0, i, MOSS_DK)
    elif var == "puddle":
        ell(im, 8, 9, 5, 3, (24, 34, 52)); ell(im, 8, 9, 4, 2, (30, 42, 62)); px(im, 6, 8, (70, 90, 122)); px(im, 7, 8, (70, 90, 122))
    elif var == "broken":
        ell(im, 8, 8, 5, 4, (34, 28, 26))
        for a in range(0, 360, 20):
            r = 5.5 + art.random(); x = int(8 + math.cos(math.radians(a)) * r); y = int(8 + math.sin(math.radians(a)) * r * 0.8)
            px(im, x, y, pal["MO"])
        for _ in range(5): px(im, art.randint(5, 11), art.randint(6, 10), (52, 44, 40))
    return im

def wood_floor(var=None, alt=False):
    im = canvas()
    for r in range(4):
        y0 = r * 4; tone = PL if (r + alt) % 2 == 0 else sh(PL, -7)
        rect(im, 0, y0, 15, y0 + 3, tone); rect(im, 0, y0, 15, y0, sh(tone, 12)); rect(im, 0, y0 + 3, 15, y0 + 3, PL_GAP)
        sx = (r * 7 + (5 if alt else 2)) % 16
        rect(im, sx, y0, sx, y0 + 2, PL_GAP); px(im, (sx + 2) % 16, y0 + 1, METAL_DK)
        for _ in range(2):
            x = art.randrange(14); rect(im, x, y0 + 2, x + art.randint(1, 3), y0 + 2, PL_DK)
    if var == "broken":
        rect(im, 4, 4, 11, 10, (16, 12, 10)); rect(im, 4, 4, 11, 4, (24, 18, 14))
        for x in range(4, 12):
            if art.random() < 0.5: px(im, x, 3, PL_HI)
            if art.random() < 0.5: px(im, x, 11, PL_DK)
        rect(im, 3, 6, 3, 8, PL_HI); px(im, 12, 7, PL_HI)
    elif var == "rot":
        moss_patch(im, art.randint(3, 12), art.randint(3, 12), 6)
        for _ in range(10): darken(im, art.randrange(16), art.randrange(16), -18)
    return im

def carpet(kind, torn=False):
    im = stone_floor(CAS, 0)
    y0, y1 = {"top": (3, 15), "mid": (0, 15), "bot": (0, 12)}[kind]
    hole = set()
    if torn:
        cx, cy = art.randint(5, 10), art.randint(max(y0 + 3, 4), min(y1 - 3, 11))
        for y in range(16):
            for x in range(16):
                if ((x - cx) / 3.5) ** 2 + ((y - cy) / 2.5) ** 2 <= 1 + art.random() * 0.6: hole.add((x, y))
    for y in range(y0, y1 + 1):
        for x in range(16):
            if (x, y) in hole: continue
            c = CARPET_HI if ((x + y) % 8 == 0 or (x - y) % 8 == 0) else CARPET
            px(im, x, y, c)
    if kind == "top": rect(im, 0, 3, 15, 4, GOLD_DK); rect(im, 0, 5, 15, 5, CARPET_DK)
    if kind == "bot": rect(im, 0, 11, 15, 12, GOLD_DK); rect(im, 0, 10, 15, 10, CARPET_DK)
    for (x, y) in list(hole):
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + dx, y + dy) not in hole and y0 <= y + dy <= y1 and art.random() < 0.6: px(im, x + dx, y + dy, (150, 120, 100))
    for _ in range(14):
        x, y = art.randrange(16), art.randint(y0, y1)
        if (x, y) not in hole: px(im, x, y, CARPET_DK)
    return im

def rug():
    im = canvas(3, 2)
    paste_tiles(im, [[wood_floor(alt=(c % 2 == 1)) for c in range(3)] for _ in range(2)])
    rect(im, 3, 3, 44, 28, (110, 84, 52)); rect(im, 5, 5, 42, 26, (34, 58, 66))
    rect(im, 8, 8, 39, 23, (44, 70, 78))
    ell(im, 23.5, 15.5, 9, 5, RED_DK); ell(im, 23.5, 15.5, 6, 3, (44, 70, 78)); ell(im, 23.5, 15.5, 2, 1, GOLD_DK)
    for y in range(4, 28, 2): px(im, 2, y, (150, 130, 100)); px(im, 45, y, (150, 130, 100))
    for _ in range(40): darken(im, art.randint(4, 43), art.randint(4, 27), -14)
    rect(im, 30, 22, 35, 25, (20, 14, 12))  # worn hole
    return im

def rune_circle():
    im = canvas(3, 3)
    paste_tiles(im, [[stone_floor(DUN, (r + c) % 2) for c in range(3)] for r in range(3)])
    for y in range(48):
        for x in range(48):
            d = math.hypot(x - 23.5, y - 23.5)
            if 19 <= d <= 21: px(im, x, y, (26, 24, 40))
            elif 12.5 <= d <= 13.5: px(im, x, y, (26, 24, 40))
            elif d <= 3: px(im, x, y, (40, 30, 66))
    for k in range(12):
        a = math.radians(k * 30); cx, cy = 23.5 + math.cos(a) * 16.5, 23.5 + math.sin(a) * 16.5
        rect(im, cx - 1, cy - 1, cx, cy, (96, 72, 160)); px(im, cx + 1, cy, (70, 54, 120))
    for k in range(6):
        a = math.radians(k * 60 + 15); line(im, int(23.5 + math.cos(a) * 4), int(23.5 + math.sin(a) * 4), int(23.5 + math.cos(a) * 12), int(23.5 + math.sin(a) * 12), (30, 28, 46))
    px(im, 23, 23, (150, 120, 230)); px(im, 24, 24, (150, 120, 230))
    for _ in range(5): moss_patch(im, art.randint(4, 44), art.randint(4, 44), 5)
    return im

def rune_circle_big(n=9):
    """Large boss-summoning circle (n x n tiles) in the style of rune_circle(): stone rings,
    two rings of glowing glyphs, spokes and a bright core. Same glow colours so it animates."""
    im = canvas(n, n)
    paste_tiles(im, [[stone_floor(DUN, (r + c) % 2) for c in range(n)] for r in range(n)])
    S = n * T; C = S / 2 - 0.5; R = S / 2 - 3          # outer radius in px
    RING, DEEP, RG, RM, RB = (26, 24, 40), (40, 30, 66), (96, 72, 160), (70, 54, 120), (150, 120, 230)
    for y in range(S):
        for x in range(S):
            d = math.hypot(x - C, y - C)
            if R - 5 <= d <= R: px(im, x, y, RING)                       # outer stone ring (thick, like the 3x3 rune)
            elif R - 7 <= d < R - 5: px(im, x, y, RM)                     # glowing inner edge of the outer ring
            elif R * 0.62 - 2 <= d <= R * 0.62 + 1: px(im, x, y, RING)    # middle ring
            elif R * 0.30 - 1.5 <= d <= R * 0.30 + 1: px(im, x, y, RG)    # inner glowing ring
            elif d <= R * 0.14: px(im, x, y, DEEP)                       # core well
    for k in range(6):                                                    # spokes
        a = math.radians(k * 60 + 15)
        for o in (-0.5, 0.5):
            line(im, int(C + math.cos(a) * R * 0.32 + o), int(C + math.sin(a) * R * 0.32),
                 int(C + math.cos(a) * R * 0.6 + o), int(C + math.sin(a) * R * 0.6), (30, 28, 46))
    for k in range(20):                                                   # outer glyph ring
        a = math.radians(k * 18); gx, gy = C + math.cos(a) * R * 0.81, C + math.sin(a) * R * 0.81
        rect(im, gx - 2, gy - 2, gx + 1, gy + 1, RG); rect(im, gx - 1, gy - 1, gx, gy, RB); px(im, gx + 2, gy, RM)
    for k in range(10):                                                   # inner glyph ring
        a = math.radians(k * 36 + 18); gx, gy = C + math.cos(a) * R * 0.46, C + math.sin(a) * R * 0.46
        rect(im, gx - 1, gy - 1, gx + 1, gy + 1, RB); px(im, gx + 2, gy, RG); px(im, gx - 2, gy, RG)
    rect(im, C - 3, C - 3, C + 3, C + 3, RG); rect(im, C - 1.5, C - 1.5, C + 1.5, C + 1.5, RB)
    for _ in range(n * 2): moss_patch(im, art.randint(4, S - 5), art.randint(4, S - 5), 5)
    return im

def candles():
    """Cluster of three ritual candles on a wax puddle (16x16). Flames use FIRE1-3 so they animate."""
    im = canvas()
    WAX, WAX_HI, WAX_LO, POOL = (226, 214, 184), (246, 238, 216), (172, 156, 128), (196, 184, 156)
    ell(im, 7.5, 13.5, 6, 1.6, POOL); rect(im, 3, 13, 12, 13, POOL)
    for (x, h) in ((3, 5), (7, 8), (11, 4)):
        top = 13 - h
        rect(im, x, top, x + 1, 13, WAX); px(im, x, top, WAX_HI); rect(im, x + 1, top + 1, x + 1, 13, WAX_LO)
        px(im, x + 2, top + 2, WAX_HI) if h > 6 else None                      # a drip
        rect(im, x, top - 1, x + 1, top - 1, FIRE3)                            # flame core
        rect(im, x, top - 2, x + 1, top - 2, FIRE2); px(im, x, top - 3, FIRE1)
    outline(im)
    return im

def golem_back_full():
    """Golem guardian seen from behind (same silhouette as golem_statue_full): no face or gem,
    a stone spine, shoulder blades and heavier moss on the back and nape."""
    im = canvas(2, 3)
    rect(im, 1, 40, 30, 47, STN_LO); rect(im, 1, 40, 30, 42, STN_HI)
    rect(im, 8, 32, 13, 39, STN); rect(im, 18, 32, 23, 39, STN)
    ell(im, 15.5, 23, 10, 9, STN)
    ell(im, 6, 16, 5, 4.5, STN); ell(im, 25, 16, 5, 4.5, STN)
    rect(im, 1, 19, 6, 33, STN); rect(im, 25, 19, 30, 33, STN)
    ell(im, 3.5, 35, 4, 3.5, STN); ell(im, 27.5, 35, 4, 3.5, STN)
    rect(im, 11, 7, 20, 15, STN); rect(im, 9, 8, 22, 10, STN)
    shade_shape(im, STN, STN_HI, STN_LO)
    rect(im, 11, 14, 20, 15, STN_LO)                                   # nape shadow under the head
    for y in range(17, 30, 3):                                         # spine ridge
        rect(im, 15, y, 16, y + 1, STN_DK); px(im, 15, y, STN_HI)
    poly(im, [(9, 18), (12, 21), (12, 26)], STN_DK)                    # shoulder blades
    poly(im, [(22, 18), (19, 21), (19, 26)], STN_DK)
    poly(im, [(22, 26), (24, 29)], STN_DK); poly(im, [(4, 24), (3, 28)], STN_DK); poly(im, [(27, 22), (28, 26)], STN_DK)
    rect(im, 7, 30, 24, 30, STN_DK)                                    # waist band
    moss_top(im, 0.95, 5, 0.5)
    moss_patch(im, 15, 9, 5); moss_patch(im, 6, 16, 4); moss_patch(im, 25, 17, 4); moss_patch(im, 12, 24, 3)
    moss_patch(im, 6, 42, 5); moss_patch(im, 25, 43, 4)
    outline(im); ground_shadow(im, 2, 29, 47)
    return im

def big_pillar_xl_full():
    """Larger boss-arena pillar (3x4 tiles, 48x64) in the style of big_pillar_full."""
    im = canvas(3, 4)
    b, hi, lo = (68, 74, 92), (92, 100, 118), (48, 52, 68)
    rect(im, 2, 2, 45, 10, hi); rect(im, 5, 0, 42, 1, hi); rect(im, 2, 9, 45, 10, lo)          # capital
    rect(im, 6, 11, 41, 53, b); rect(im, 6, 11, 12, 53, hi); rect(im, 35, 11, 41, 53, lo)       # shaft
    for x in (16, 21, 26, 31): rect(im, x, 12, x, 52, lo)                                      # flutes
    rect(im, 6, 29, 41, 32, STN_DK)                                                            # band
    for x in range(9, 40, 5): px(im, x, 30, (70, 150, 150)); px(im, x, 31, (70, 150, 150))
    rect(im, 3, 54, 44, 63, b); rect(im, 3, 54, 44, 56, hi); rect(im, 3, 61, 44, 63, lo)       # base
    poly(im, [(19, 13), (17, 20), (20, 25)], STN_DK); poly(im, [(34, 36), (31, 44)], STN_DK); poly(im, [(10, 40), (12, 47)], STN_DK)
    moss_top(im, 0.9, 5, 0.4); moss_patch(im, 8, 59, 7); moss_patch(im, 38, 58, 6); moss_patch(im, 11, 42, 5); moss_patch(im, 36, 20, 4)
    outline(im); ground_shadow(im, 3, 44, 63)
    return im

def big_pillar_broken_full():
    """Snapped-off arena pillar (3x2 tiles): plinth, jagged stump, rubble at the foot."""
    im = canvas(3, 2)
    b, hi, lo = (68, 74, 92), (92, 100, 118), (48, 52, 68)
    rect(im, 3, 22, 44, 31, b); rect(im, 3, 22, 44, 24, hi); rect(im, 3, 29, 44, 31, lo)       # base
    for x in range(6, 42):                                                                    # jagged stump
        top = 5 + int(abs(math.sin(x * 0.55)) * 6) + art.randint(0, 2)
        rect(im, x, top, x, 21, b)
        px(im, x, top, hi)
    rect(im, 6, 8, 11, 21, hi); rect(im, 36, 8, 41, 21, lo)
    for x in (16, 21, 26, 31): rect(im, x, 12, x, 21, lo)
    rect(im, 6, 15, 41, 17, STN_DK)
    for x in range(9, 40, 5): px(im, x, 16, (70, 150, 150))
    for (cx, cy, rx, ry) in ((4, 28, 3, 2), (43, 27, 3, 2.5), (40, 30, 2, 1.5)):               # fallen chunks
        ell(im, cx, cy, rx, ry, lo); px(im, int(cx), int(cy - ry + 1), hi)
    poly(im, [(14, 9), (13, 15)], STN_DK); poly(im, [(33, 10), (35, 18)], STN_DK)
    moss_top(im, 0.9, 3, 0.4); moss_patch(im, 9, 27, 5); moss_patch(im, 37, 26, 5)
    outline(im); ground_shadow(im, 2, 45, 31)
    return im

def big_pillar_fallen_full():
    """Toppled arena pillar lying on its side (4x2 tiles). Whole body is solid cover."""
    im = canvas(4, 2)
    b, hi, lo = (68, 74, 92), (92, 100, 118), (48, 52, 68)
    rect(im, 4, 9, 52, 27, b); rect(im, 4, 9, 52, 13, hi); rect(im, 4, 23, 52, 27, lo)         # drum
    for y in (15, 19): rect(im, 5, y, 51, y, lo)                                               # flutes
    rect(im, 27, 9, 30, 27, STN_DK)                                                            # band
    for y in range(11, 27, 4): px(im, 28, y, (70, 150, 150)); px(im, 29, y, (70, 150, 150))
    rect(im, 53, 5, 61, 31, b); rect(im, 53, 5, 61, 8, hi); rect(im, 59, 9, 61, 31, lo)        # capital end
    for y in range(9, 28):                                                                     # broken end
        w = 2 + int(abs(math.sin(y * 0.8)) * 3) + art.randint(0, 1)
        rect(im, 4, y, 4 + w, y, (0, 0, 0, 0))
    ell(im, 5, 29, 3, 1.5, lo); ell(im, 10, 30, 2, 1, lo)
    poly(im, [(18, 12), (21, 18)], STN_DK); poly(im, [(40, 20), (44, 25)], STN_DK)
    moss_top(im, 0.9, 3, 0.4); moss_patch(im, 15, 25, 5); moss_patch(im, 46, 12, 4)
    outline(im); ground_shadow(im, 4, 60, 31)
    return im

def shadow_overlay(top, left, right):
    im = canvas()
    for y in range(16):
        for x in range(16):
            a = 0
            if top and y < 7: a = max(a, int(160 * (1 - y / 7)))
            if left and x < 4: a = max(a, int(100 * (1 - x / 4)))
            if right and x > 11: a = max(a, int(80 * ((x - 11) / 4)))
            if a: px(im, x, y, (0, 0, 0, a))
    return im

# ---------------------------------------------------------------- walls
def dwall(low=False):
    im = canvas(); rect(im, 0, 0, 15, 15, BRK)
    for (a, b, seams) in [(0, 3, (4, 12)), (5, 8, (0, 8)), (10, 13, (4, 12))]:
        rect(im, 0, a, 15, a, BRK_HI)
        for s in seams: rect(im, s, a, s, b, BRK_MO)
    for y in (4, 9, 14, 15): rect(im, 0, y, 15, y, BRK_MO)
    noise(im, [sh(BRK, 10), sh(BRK, -8)], 9)
    if low:
        rect(im, 0, 10, 15, 15, PLN); rect(im, 0, 10, 15, 10, PLN_HI); rect(im, 0, 15, 15, 15, PLN_LO)
        for x in (3, 11): rect(im, x, 11, x, 14, PLN_LO)
        noise(im, [sh(PLN, 8), sh(PLN, -6)], 4, (0, 11, 15, 14))
    return im

def cwall(low=False):
    im = canvas(); rect(im, 0, 0, 15, 15, CST)
    for y in (7, 15): rect(im, 0, y, 15, y, CST_MO)
    rect(im, 6, 0, 6, 6, CST_MO); rect(im, 1, 8, 1, 14, CST_MO); rect(im, 12, 8, 12, 14, CST_MO)
    rect(im, 0, 0, 15, 0, CST_HI); rect(im, 0, 8, 15, 8, CST_HI)
    noise(im, [CST_HI, CST_LO, (78, 70, 70)], 12)
    if low:
        rect(im, 0, 8, 15, 15, WD_DK); rect(im, 0, 8, 15, 9, WD); rect(im, 0, 8, 15, 8, WD_HI)
        for x in (0, 5, 10, 15): rect(im, x, 10, x, 14, (46, 30, 18))
        rect(im, 0, 15, 15, 15, (28, 18, 12)); noise(im, [sh(WD_DK, 8), sh(WD_DK, -8)], 5, (0, 10, 15, 14))
    return im

def ov_crack(im, castle=False):
    c = CST_MO if castle else BRK_LO
    poly(im, [(9, 0), (8, 3), (9, 6), (7, 9), (8, 12)], c); px(im, 10, 5, c); px(im, 11, 6, c); px(im, 6, 8, c)
    if castle: rect(im, 10, 2, 13, 5, (16, 14, 18)); rect(im, 10, 2, 13, 2, CST_LO)
def ov_moss(im, low):
    if not low:
        for x in range(16):
            if art.random() < 0.75:
                L = art.randint(1, 6)
                for y in range(L): px(im, x, y, MOSS if y < L - 1 else MOSS_DK)
        moss_patch(im, art.randint(3, 12), art.randint(6, 12), 4)
    else:
        for x in range(16):
            if art.random() < 0.7: px(im, x, 15 if False else 14, MOSS_DK)
            if art.random() < 0.5: px(im, x, 13, MOSS)
            if art.random() < 0.3: px(im, x, 12, MOSS_HI)
        moss_patch(im, art.randint(3, 12), art.randint(2, 7), 5)
def ov_vines(im, y0=0, y1=16):
    for vx in art.sample(range(2, 14), 2):
        x = vx
        for y in range(y0, y1):
            x = max(1, min(14, x + art.choice([-1, 0, 0, 1])))
            px(im, x, y, MOSS_DK)
            if art.random() < 0.4: px(im, x + art.choice([-1, 1]), y, art.choice([MOSS_HI, MOSS]))
def ov_torch(im, lit):
    rect(im, 6, 9, 9, 10, METAL_DK); rect(im, 7, 6, 8, 12, WD_DK); rect(im, 6, 5, 9, 6, METAL); px(im, 6, 5, METAL_HI)
    if lit:
        rect(im, 6, 2, 9, 4, FIRE1); rect(im, 7, 1, 8, 4, FIRE2); rect(im, 7, 3, 8, 4, FIRE3); px(im, 7, 0, FIRE2)
    else:
        rect(im, 6, 4, 9, 4, (22, 20, 22)); px(im, 7, 3, (34, 30, 30)); px(im, 8, 3, (28, 26, 26))
        for y in range(0, 4):
            for x in range(5, 11):
                if art.random() < 0.6: darken(im, x, y, -18)
        px(im, 11, 1, (150, 150, 160, 160)); px(im, 12, 2, (150, 150, 160, 160)); px(im, 12, 0, (150, 150, 160, 120))
def ov_lantern(im):
    rect(im, 7, 0, 7, 3, METAL_DK); rect(im, 5, 3, 10, 3, METAL)
    rect(im, 5, 4, 10, 11, METAL_DK); rect(im, 6, 5, 9, 10, (236, 160, 70)); rect(im, 7, 6, 8, 9, (255, 214, 130))
    rect(im, 6, 12, 9, 12, METAL_DK)
def ov_chains(im):
    for cx in (4, 11):
        for y in range(0, 12):
            px(im, cx, y, METAL if y % 2 == 0 else METAL_DK)
            if y % 2: px(im, cx + 1, y, METAL_DK)
        rect(im, cx - 1, 12, cx + 2, 13, METAL); px(im, cx, 13, OL)
def ov_skull(im):
    rect(im, 5, 2, 10, 7, BONE); rect(im, 6, 8, 9, 9, BONE); rect(im, 6, 4, 7, 5, OL); rect(im, 9, 4, 9, 5, OL)
    px(im, 7, 7, BONE_DK); px(im, 10, 7, BONE_DK)
def ov_grate(im):
    rect(im, 5, 9, 10, 14, (12, 14, 22)); rect(im, 5, 9, 10, 9, METAL)
    for x in (6, 8, 10): rect(im, x, 10, x, 14, METAL_DK)
    px(im, 7, 14, MOSS_DK); px(im, 8, 15, MOSS)
def ov_shield(im):
    for y in range(2, 14):
        hw = 5 if y < 9 else 5 - (y - 8)
        for x in range(8 - hw, 8 + hw):
            px(im, x, y, RED_DK if (x < 8) == (y < 8) else METAL_DK)
    for y in range(2, 14):
        hw = 5 if y < 9 else 5 - (y - 8)
        px(im, 8 - hw, y, GOLD_DK); px(im, 8 + hw - 1, y, GOLD_DK)
    rect(im, 3, 2, 12, 2, GOLD_DK); line(im, 9, 3, 7, 9, (30, 26, 30))
def ov_lintel(im, castle=False):
    rect(im, 1, 8, 14, 15, METAL_DK); rect(im, 1, 8, 14, 8, METAL); rect(im, 0, 7, 15, 7, OL)
    for x in (3, 12): px(im, x, 10, METAL_HI)
    for x in (4, 7, 10): rect(im, x, 13, x + 1, 15, METAL); px(im, x, 15, METAL_HI)

def window_full():
    im = canvas(1, 2); im.alpha_composite(cwall(False), (0, 0)); im.alpha_composite(cwall(True), (0, 16))
    def hw(y):
        if y < 4: return -1
        if y < 8: return int(math.sqrt(max(0, 16 - (8 - y) ** 2)))
        return 4
    for y in range(3, 26):
        w = hw(y + 1) + 1 if y >= 3 else -1
        if w > 0: rect(im, 8 - w, y, 7 + w, y, CST_HI)
    for y in range(4, 25):
        w = hw(y)
        if w > 0: rect(im, 8 - w, y, 7 + w, y, (18, 24, 42))
    rect(im, 7, 4, 8, 24, METAL_DK); rect(im, 4, 14, 11, 14, METAL_DK)
    for (x, y) in [(5, 7), (5, 8), (6, 6), (10, 9), (5, 17), (10, 19)]: px(im, x, y, (84, 104, 146))
    rect(im, 2, 25, 13, 26, CST_HI); rect(im, 2, 27, 13, 27, CST_LO)
    line(im, 11, 9, 9, 13, (60, 74, 100)); moss_patch(im, 3, 25, 3)
    return im

def tapestry_full():
    im = canvas(1, 2); im.alpha_composite(cwall(False), (0, 0)); im.alpha_composite(cwall(True), (0, 16))
    rect(im, 2, 2, 13, 3, GOLD_DK); px(im, 2, 2, GOLD); px(im, 13, 2, GOLD)
    for x in range(3, 13):
        bottom = 22 + art.randint(-4, 3)
        for y in range(4, bottom):
            if ((x - 9) / 2) ** 2 + ((y - 16) / 1.5) ** 2 <= 1: continue
            c = (110, 84, 40) if x in (4, 11) else RED_DK
            px(im, x, y, c)
        px(im, x, bottom, (60, 20, 26))
    for y in range(9, 14):
        hw = 2 - abs(y - 11)
        rect(im, 8 - hw, y, 7 + hw, y, (120, 92, 44))
    for _ in range(12): darken(im, art.randint(3, 12), art.randint(4, 20), -14)
    return im

def fireplace_full():
    im = canvas(2, 2)
    paste_tiles(im, [[cwall(False), cwall(False)], [cwall(True), cwall(True)]])
    rect(im, 2, 8, 29, 31, (92, 86, 90)); rect(im, 0, 5, 31, 9, (108, 102, 104)); rect(im, 0, 5, 31, 5, (128, 122, 124)); rect(im, 0, 10, 31, 10, (58, 54, 58))
    for y in (16, 23):
        rect(im, 2, y, 6, y, CST_MO); rect(im, 25, y, 29, y, CST_MO)
    rect(im, 7, 13, 24, 31, (12, 8, 8)); px(im, 7, 13, (92, 86, 90)); px(im, 24, 13, (92, 86, 90))
    for y in range(15, 26, 3): rect(im, 8, y, 23, y, (34, 20, 18))
    rect(im, 9, 27, 22, 29, WD_DK); px(im, 9, 28, WD_HI); px(im, 22, 28, WD_HI)
    for x in range(10, 22):
        hgt = art.randint(4, 11)
        for k in range(hgt):
            y = 27 - k; f = k / hgt
            px(im, x, y, FIRE3 if f < 0.3 else FIRE2 if f < 0.65 else FIRE1)
    for _ in range(5): px(im, art.randint(10, 21), art.randint(14, 18), FIRE2)
    for y in range(11, 13):
        for x in range(8, 24): darken(im, x, y, -20)
    poly(im, [(27, 12), (26, 16), (28, 20)], CST_MO); moss_patch(im, 3, 30, 4); moss_patch(im, 28, 29, 3)
    return im

def cap(mask, mossy=False):
    im = canvas(); rect(im, 0, 0, 15, 15, CAP)
    noise(im, [(20, 26, 40), (10, 14, 24)], 10)
    def band(side):
        for i in range(16):
            for k, c in enumerate((CAP_HI, CAP_ED, CAP_ED)):
                if side == "N": px(im, i, k, c)
                if side == "S": px(im, i, 15 - k, c)
                if side == "W": px(im, k, i, c)
                if side == "E": px(im, 15 - k, i, c)
    for bit, s in ((1, "N"), (4, "S"), (8, "W"), (2, "E")):
        if mask & bit: band(s)
    if mossy:
        for _ in range(3): moss_patch(im, art.randint(2, 13), art.randint(2, 13), 4)
    return im

# ---------------------------------------------------------------- gates
def gate_full(closed):
    im = canvas(1, 3)
    if closed:
        for bx in (2, 6, 10):
            rect(im, bx, 0, bx + 3, 46, METAL); rect(im, bx, 0, bx, 46, METAL_HI); rect(im, bx + 3, 0, bx + 3, 46, METAL_DK)
            px(im, bx + 1, 47, METAL_HI); px(im, bx + 2, 47, METAL)
        for y in (6, 22, 38):
            rect(im, 1, y, 14, y + 2, METAL_DK); rect(im, 1, y, 14, y, METAL)
            for x in (3, 8, 12): px(im, x, y + 1, METAL_HI)
            rect(im, 7, y + 1, 8, y + 1, (190, 50, 50))
        outline(im)
    else:
        rect(im, 5, 0, 10, 47, (16, 18, 26)); rect(im, 5, 0, 5, 47, METAL_DK); rect(im, 10, 0, 10, 47, (60, 66, 84))
        for y in (7, 23, 39): rect(im, 6, y, 9, y, METAL); px(im, 7, y + 1, (90, 200, 120))
    return im

def boss_gate_full(closed):
    im = canvas(1, 3)
    if closed:
        rect(im, 1, 0, 14, 47, STN); rect(im, 1, 0, 3, 47, STN_HI); rect(im, 12, 0, 14, 47, STN_LO)
        for y in (15, 31): rect(im, 1, y, 14, y, STN_DK)
        tri = [(7, 4), (4, 10), (11, 10), (7, 4)]; poly(im, tri, STN_DK); px(im, 7, 8, EYE)
        rect(im, 3, 19, 12, 28, STN_DK); rect(im, 4, 20, 11, 27, (24, 22, 28))
        rect(im, 5, 22, 10, 25, EYE); rect(im, 6, 23, 9, 24, EYE_HI)
        poly(im, [(2, 18), (5, 20)], STN_DK); poly(im, [(13, 18), (10, 20)], STN_DK)
        for y in (34, 38, 42): rect(im, 3, y, 12, y, STN_DK)
        poly(im, [(12, 2), (10, 6), (11, 9)], STN_DK)
        moss_top(im, 0.8, 3); moss_patch(im, 3, 44, 5); moss_patch(im, 12, 13, 3)
        outline(im)
    else:
        rect(im, 3, 0, 12, 47, (14, 14, 20)); rect(im, 3, 0, 3, 47, STN_LO); rect(im, 12, 0, 12, 47, STN_HI)
        for _ in range(8): px(im, art.randint(4, 11), art.randint(2, 45), STN_LO)
    return im

def boss_arch_full():
    im = canvas(1, 2); im.alpha_composite(dwall(False), (0, 0)); im.alpha_composite(dwall(True), (0, 16))
    rect(im, 0, 3, 15, 31, STN_LO); rect(im, 1, 4, 14, 31, STN); rect(im, 1, 4, 14, 5, STN_HI)
    poly(im, [(0, 3), (2, 0), (4, 3)], STN_HI); poly(im, [(15, 3), (13, 0), (11, 3)], STN_HI)
    rect(im, 4, 14, 11, 22, STN_DK); rect(im, 5, 15, 10, 21, (22, 20, 26)); rect(im, 6, 17, 9, 19, EYE); rect(im, 7, 18, 8, 18, EYE_HI)
    for y in (9, 26): rect(im, 2, y, 13, y, STN_DK)
    rect(im, 0, 28, 15, 31, STN_DK)
    moss_top(im, 0.9, 4); moss_patch(im, 3, 25, 4)
    return im

# ---------------------------------------------------------------- golem
def golem_statue_full():
    im = canvas(2, 3)
    rect(im, 1, 40, 30, 47, STN_LO); rect(im, 1, 40, 30, 42, STN_HI)
    rect(im, 8, 32, 13, 39, STN); rect(im, 18, 32, 23, 39, STN)
    ell(im, 15.5, 23, 10, 9, STN)
    ell(im, 6, 16, 5, 4.5, STN); ell(im, 25, 16, 5, 4.5, STN)
    rect(im, 1, 19, 6, 33, STN); rect(im, 25, 19, 30, 33, STN)
    ell(im, 3.5, 35, 4, 3.5, STN); ell(im, 27.5, 35, 4, 3.5, STN)
    rect(im, 11, 7, 20, 15, STN); rect(im, 9, 8, 22, 10, STN)
    shade_shape(im, STN, STN_HI, STN_LO)
    rect(im, 11, 10, 20, 10, STN_DK)
    rect(im, 12, 11, 14, 12, STN_DK); rect(im, 17, 11, 19, 12, STN_DK)
    rect(im, 12, 12, 14, 12, EYE); rect(im, 17, 12, 19, 12, EYE); px(im, 13, 12, EYE_HI); px(im, 18, 12, EYE_HI)
    rect(im, 13, 14, 18, 14, STN_DK)
    for y in range(20, 27):
        hw = 3 - abs(y - 23)
        rect(im, 15.5 - hw, y, 15.5 + hw, y, (60, 150, 140))
    px(im, 15, 23, (150, 230, 210))
    poly(im, [(8, 20), (11, 24), (10, 28)], STN_DK); poly(im, [(22, 26), (20, 29)], STN_DK); poly(im, [(4, 24), (3, 28)], STN_DK)
    for y in (30, 31): rect(im, 7, y, 24, y, STN_DK) if y == 30 else None
    moss_top(im, 0.85, 4, 0.4)
    moss_patch(im, 6, 42, 5); moss_patch(im, 25, 43, 4); moss_patch(im, 15, 30, 3)
    outline(im); ground_shadow(im, 2, 29, 47)
    return im

def golem_relief_full():
    im = canvas(4, 2)
    paste_tiles(im, [[dwall(False) for _ in range(4)], [dwall(True) for _ in range(4)]])
    rect(im, 2, 1, 61, 26, STN_DK); rect(im, 3, 2, 60, 25, (64, 66, 76)); rect(im, 3, 2, 60, 2, STN_HI)
    ell(im, 9, 9, 6, 6, STN); ell(im, 54, 9, 6, 6, STN)
    rect(im, 18, 4, 45, 25, STN); rect(im, 18, 4, 21, 25, STN_HI); rect(im, 42, 4, 45, 25, STN_LO)
    rect(im, 15, 7, 48, 10, STN_HI); rect(im, 15, 11, 48, 11, STN_DK)
    rect(im, 22, 12, 27, 15, STN_DK); rect(im, 36, 12, 41, 15, STN_DK)
    rect(im, 23, 13, 26, 14, EYE); rect(im, 37, 13, 40, 14, EYE); rect(im, 24, 13, 25, 13, EYE_HI); rect(im, 38, 13, 39, 13, EYE_HI)
    rect(im, 31, 12, 32, 17, STN_HI)
    rect(im, 24, 19, 39, 23, (20, 20, 26))
    for x in range(25, 39, 3): rect(im, x, 19, x, 23, STN)
    ell(im, 9, 20, 6, 4.5, STN); ell(im, 54, 20, 6, 4.5, STN)
    for x0 in (5, 50): rect(im, x0, 19, x0 + 8, 19, STN_DK)
    poly(im, [(20, 5), (23, 9)], STN_DK); poly(im, [(44, 16), (41, 21), (43, 24)], STN_DK); poly(im, [(10, 4), (8, 8)], STN_DK)
    for x in range(2, 62):
        if art.random() < 0.8:
            L = art.randint(1, 4)
            for k in range(L): px(im, x, 1 + k, MOSS if k < L - 1 else MOSS_DK)
    ov = canvas(4, 2)
    for vx in (6, 28, 57):
        x = vx
        for y in range(2, 22):
            x = max(3, min(60, x + art.choice([-1, 0, 0, 1]))); px(im, x, y, MOSS_DK)
            if art.random() < 0.4: px(im, x + 1, y, MOSS_HI)
    moss_patch(im, 30, 4, 6)
    return im

# ---------------------------------------------------------------- columns / rocks / cover
def pillar_full(castle=False):
    im = canvas(1, 2)
    b, hi, lo = ((CST, CST_HI, CST_LO) if castle else ((70, 78, 96), (94, 102, 120), (50, 56, 72)))
    rect(im, 2, 1, 13, 4, hi); rect(im, 2, 4, 13, 4, lo)
    rect(im, 4, 5, 11, 26, b); rect(im, 4, 5, 5, 26, hi); rect(im, 10, 5, 11, 26, lo)
    rect(im, 8, 6, 8, 25, lo)
    rect(im, 3, 27, 12, 31, b); rect(im, 3, 27, 12, 27, hi); rect(im, 3, 30, 12, 31, lo)
    if castle: rect(im, 4, 12, 11, 13, GOLD_DK if False else lo); rect(im, 4, 12, 11, 12, hi)
    poly(im, [(6, 9), (7, 13), (6, 17)], lo)
    moss_top(im, 0.85, 3); moss_patch(im, 5, 29, 4); moss_patch(im, 7, 20, 3)
    outline(im); return im

def big_pillar_full():
    im = canvas(2, 3)
    b, hi, lo = (68, 74, 92), (92, 100, 118), (48, 52, 68)
    rect(im, 1, 1, 30, 7, hi); rect(im, 3, 0, 28, 0, hi); rect(im, 1, 6, 30, 7, lo)
    rect(im, 4, 8, 27, 39, b); rect(im, 4, 8, 8, 39, hi); rect(im, 23, 8, 27, 39, lo)
    for x in (11, 16, 21): rect(im, x, 9, x, 38, lo)
    rect(im, 4, 20, 27, 22, STN_DK)
    for x in range(6, 27, 4): px(im, x, 21, (70, 150, 150))
    rect(im, 2, 40, 29, 47, b); rect(im, 2, 40, 29, 41, hi); rect(im, 2, 46, 29, 47, lo)
    poly(im, [(13, 10), (12, 15), (14, 18)], STN_DK); poly(im, [(24, 27), (22, 33)], STN_DK)
    moss_top(im, 0.9, 4, 0.4); moss_patch(im, 6, 44, 6); moss_patch(im, 25, 43, 5); moss_patch(im, 8, 30, 4)
    outline(im); ground_shadow(im, 2, 29, 47)
    return im

def spawn_pillar_full():
    """Enemy spawn pillar (48x48, 3x3 tiles): wide plinth, carved shaft, glowing rune slot. Footprint = bottom row."""
    im = canvas(3, 3)
    b, hi, lo = (68, 74, 92), (92, 100, 118), (48, 52, 68)
    RD, RM, RG, RB = (26, 24, 40), (40, 30, 66), (96, 72, 160), (150, 120, 230)
    # plinth: two stepped slabs across the full 3-tile footprint
    rect(im, 2, 40, 45, 47, b); rect(im, 2, 40, 45, 41, hi); rect(im, 2, 46, 45, 47, lo)
    rect(im, 7, 35, 40, 39, b); rect(im, 7, 35, 40, 35, hi); rect(im, 7, 39, 40, 39, lo)
    # shaft
    rect(im, 12, 9, 35, 34, b); rect(im, 12, 9, 16, 34, hi); rect(im, 31, 9, 35, 34, lo)
    for x in (18, 29): rect(im, x, 10, x, 33, lo)
    # capital
    rect(im, 9, 3, 38, 8, hi); rect(im, 11, 1, 36, 2, hi); rect(im, 9, 7, 38, 8, lo); rect(im, 13, 0, 34, 0, hi)
    # rune slot with glowing glyphs
    rect(im, 20, 12, 27, 31, RD); rect(im, 21, 13, 26, 30, RM)
    line(im, 23, 14, 23, 29, (70, 54, 120)); line(im, 24, 14, 24, 29, (70, 54, 120))
    for y in (15, 20, 25):
        rect(im, 23, y, 24, y + 1, RB); px(im, 22, y + 1, RG); px(im, 25, y + 1, RG); px(im, 22, y, RG); px(im, 25, y, RG)
    rect(im, 22, 29, 25, 30, RG)
    # rune band on the plinth
    for x in range(9, 40, 5): px(im, x, 43, RG); px(im, x + 1, 43, RG)
    rect(im, 22, 43, 25, 43, RB)
    # wear
    poly(im, [(14, 12), (13, 18), (15, 22)], STN_DK); poly(im, [(33, 24), (31, 29)], STN_DK)
    moss_top(im, 0.9, 4, 0.4); moss_patch(im, 6, 45, 6); moss_patch(im, 41, 44, 5); moss_patch(im, 33, 18, 4)
    outline(im); ground_shadow(im, 2, 45, 47)
    return im

def stump(castle=False):
    im = canvas()
    b, hi, lo = ((CST, CST_HI, CST_LO) if castle else ((70, 78, 96), (94, 102, 120), (50, 56, 72)))
    rect(im, 2, 11, 13, 14, b); rect(im, 2, 11, 13, 11, hi)
    for x in range(4, 12):
        top = 4 + art.randint(0, 3)
        rect(im, x, top, x, 11, b)
        px(im, x, top, hi)
    rect(im, 4, 5, 5, 11, hi); rect(im, 10, 5, 11, 11, lo)
    moss_top(im, 0.7, 2); px(im, 1, 14, lo); px(im, 14, 13, lo)
    outline(im); ground_shadow(im, 2, 13, 15); return im

def fallen_pillar_full(castle=False):
    im = canvas(2, 1)
    b, hi, lo = ((CST, CST_HI, CST_LO) if castle else ((70, 78, 96), (94, 102, 120), (50, 56, 72)))
    rect(im, 1, 4, 27, 13, b); rect(im, 1, 4, 27, 6, hi); rect(im, 1, 12, 27, 13, lo)
    for x in (9, 19): rect(im, x, 4, x, 13, lo)
    ell(im, 28, 8.5, 3, 5, hi); ell(im, 28, 8.5, 1.5, 3, b)
    for y in range(4, 14):
        if art.random() < 0.6: px(im, 0, y, (0, 0, 0, 0))
    moss_top(im, 0.6, 2); moss_patch(im, 14, 6, 4)
    outline(im); ground_shadow(im, 2, 29, 15)
    return im

def boulder_full():
    im = canvas(2, 2)
    ell(im, 16, 19, 14, 11, ROCK); ell(im, 11, 13, 9, 8, ROCK); ell(im, 21, 12, 9, 8, ROCK)
    shade_shape(im, ROCK, ROCK_HI, ROCK_LO)
    poly(im, [(14, 8), (16, 14), (13, 20)], ROCK_LO); poly(im, [(22, 17), (25, 23)], ROCK_LO); poly(im, [(7, 18), (9, 24)], ROCK_LO)
    noise(im, [ROCK_HI, ROCK_LO], 25)
    moss_top(im, 0.9, 4, 0.45); moss_patch(im, 12, 9, 6); moss_patch(im, 22, 8, 5)
    outline(im); ground_shadow(im, 3, 28, 31)
    return im

def rock():
    im = canvas(); ell(im, 8, 10, 6, 4.5, ROCK); ell(im, 6, 8, 4, 3, ROCK)
    shade_shape(im, ROCK, ROCK_HI, ROCK_LO); noise(im, [ROCK_LO], 4); moss_top(im, 0.5, 2)
    outline(im); ground_shadow(im, 3, 13, 15); return im

def block(mossy=False):
    im = canvas()
    rect(im, 1, 2, 14, 6, (88, 94, 110)); rect(im, 1, 7, 14, 14, (64, 70, 86)); rect(im, 1, 7, 14, 7, (44, 48, 62))
    rect(im, 1, 2, 1, 14, (76, 82, 98)); rect(im, 14, 2, 14, 14, (50, 54, 70))
    poly(im, [(9, 8), (8, 11), (10, 14)], (44, 48, 62)); noise(im, [(80, 86, 102), (56, 60, 76)], 8)
    if mossy: moss_top(im, 0.9, 4, 0.4); moss_patch(im, 4, 12, 3)
    outline(im); ground_shadow(im, 1, 14, 15); return im

# ---------------------------------------------------------------- props
def crate():
    im = canvas()
    rect(im, 2, 3, 13, 7, WD_HI); rect(im, 2, 8, 13, 14, WD)
    rect(im, 2, 8, 13, 8, WD_DK); rect(im, 2, 8, 3, 14, WD_DK); rect(im, 12, 8, 13, 14, WD_DK)
    for i in range(6): px(im, 4 + i, 9 + i, WD_DK); px(im, 11 - i, 9 + i, WD_DK)
    rect(im, 4, 5, 11, 5, WD); moss_patch(im, 3, 4, 2)
    outline(im); ground_shadow(im, 2, 13, 15); return im

def barrel(explosive=False):
    im = canvas()
    main = (150, 50, 46) if explosive else WD; hi = (186, 86, 70) if explosive else WD_HI; dk = (96, 28, 34) if explosive else WD_DK
    for y in range(5, 15):
        hw = 5.5 if 6 <= y <= 13 else 4.5
        for x in range(16):
            if abs(x - 7.5) <= hw: px(im, x, y, main)
    for y in range(8):
        for x in range(16):
            if ((x - 7.5) / 5.5) ** 2 + ((y - 4.5) / 3.0) ** 2 <= 1: px(im, x, y, hi)
            if ((x - 7.5) / 4.0) ** 2 + ((y - 4.5) / 1.8) ** 2 <= 1: px(im, x, y, sh(hi, -40))
    for y in range(7, 14): px(im, 4, y, hi); px(im, 11, y, dk); px(im, 12, y, dk)
    for y in (8, 12): rect(im, 3, y, 12, y, METAL_DK)
    if explosive: rect(im, 6, 9, 9, 11, (220, 180, 60)); px(im, 7, 10, OL); px(im, 8, 10, OL)
    outline(im); return im

def sack():
    im = canvas(); ell(im, 8, 10.5, 5.5, 4.5, (120, 100, 70)); ell(im, 8, 6, 3, 2, (120, 100, 70))
    shade_shape(im, (120, 100, 70), (146, 124, 88), (88, 72, 50)); rect(im, 6, 4, 9, 4, (70, 50, 30)); rect(im, 7, 2, 8, 3, (100, 80, 56))
    outline(im); ground_shadow(im, 3, 13, 15); return im

def pot():
    im = canvas(); ell(im, 8, 10, 5, 4.5, (120, 64, 46)); rect(im, 6, 3, 9, 6, (120, 64, 46)); rect(im, 5, 3, 10, 3, (146, 84, 60))
    shade_shape(im, (120, 64, 46), (150, 86, 62), (84, 44, 34)); rect(im, 3, 9, 12, 9, (84, 44, 34))
    outline(im); ground_shadow(im, 3, 13, 15); return im

def shelf_full(kind):
    im = canvas(1, 2)
    rect(im, 1, 1, 14, 31, WD_DK); rect(im, 2, 2, 13, 30, (40, 26, 18))
    rect(im, 1, 1, 14, 2, WD); rect(im, 1, 1, 1, 31, WD); rect(im, 14, 1, 14, 31, (52, 34, 22))
    for y in (9, 17, 25): rect(im, 2, y, 13, y + 1, WD); rect(im, 2, y, 13, y, WD_HI)
    if kind == "potion":
        for y in (9, 17, 25):
            for x, c in zip((3, 6, 9, 11), ((150, 40, 50), (50, 90, 170), (60, 130, 70), (150, 120, 50))):
                if art.random() < 0.8: rect(im, x, y - 4, x + 1, y - 1, c); px(im, x, y - 5, (180, 180, 190)); px(im, x, y - 3, sh(c, 50))
        rect(im, 3, 27, 12, 30, WD_DK); rect(im, 4, 28, 11, 29, (52, 34, 22))
    elif kind in ("book", "book_broken"):
        cols = [(90, 40, 40), (40, 60, 90), (70, 80, 40), (100, 80, 50), (60, 40, 70)]
        for y in (9, 17, 25):
            x = 3
            while x < 13:
                if kind == "book_broken" and art.random() < 0.45: x += 2; continue
                hgt = art.randint(4, 6); rect(im, x, y - hgt, x + 1, y - 1, art.choice(cols)); x += 2
        if kind == "book_broken":
            line(im, 2, 17, 13, 20, WD_HI); rect(im, 3, 29, 6, 30, (90, 40, 40)); rect(im, 9, 28, 12, 30, (40, 60, 90))
            for _ in range(10): darken(im, art.randint(2, 13), art.randint(2, 30), -12)
    elif kind == "weapons":
        rect(im, 2, 2, 13, 30, (40, 26, 18))
        for x in (4, 8, 11):
            rect(im, x, 4, x, 26, METAL_HI); rect(im, x - 1, 22, x + 1, 22, GOLD_DK); rect(im, x, 23, x, 26, WD_DK)
        ell(im, 8, 28, 3, 2, RED_DK)
    for i in range(6): px(im, 13 - i, 1 + i, (200, 200, 210, 150)) if kind == "book_broken" else None
    outline(im); return im

def pedestal_full(item):
    """Shop display column (16x32): stone pillar + velvet cushion + floating item for sale."""
    im = canvas(1, 2)
    rect(im, 3, 28, 12, 31, CST_LO); rect(im, 3, 28, 12, 28, CST_HI)
    rect(im, 5, 18, 10, 27, CST); rect(im, 5, 18, 6, 27, CST_HI); rect(im, 9, 18, 10, 27, CST_LO)
    rect(im, 2, 15, 13, 17, CST_HI); rect(im, 2, 17, 13, 17, CST_LO); rect(im, 3, 14, 12, 14, (104, 98, 104))
    rect(im, 4, 12, 11, 13, RED_DK); rect(im, 4, 12, 11, 12, RED); px(im, 4, 13, GOLD_DK); px(im, 11, 13, GOLD_DK)
    poly(im, [(9, 20), (8, 23), (9, 26)], CST_LO); moss_patch(im, 4, 30, 3)
    if item == "sword":
        rect(im, 7, 0, 8, 7, METAL_HI); rect(im, 8, 1, 8, 7, METAL); rect(im, 5, 8, 10, 8, GOLD); rect(im, 7, 9, 8, 10, WD_DK); px(im, 7, 11, GOLD)
    elif item == "potion":
        ell(im, 7.5, 8, 3.5, 3, (170, 40, 56)); rect(im, 7, 2, 8, 4, (180, 180, 196)); rect(im, 7, 1, 8, 1, WD)
        px(im, 6, 7, (240, 140, 150)); px(im, 6, 8, (220, 100, 110))
    elif item == "gem":
        for y in range(2, 11):
            hw = min(y - 2, 10 - y, 3); rect(im, 7.5 - hw, y, 7.5 + hw, y, (60, 140, 230))
        rect(im, 6, 4, 7, 6, (170, 220, 255)); rect(im, 9, 6, 10, 9, (30, 80, 170))
    elif item == "shield":
        for y in range(1, 11):
            hw = 4 if y < 7 else 4 - (y - 6)
            rect(im, 8 - hw, y, 7 + hw, y, METAL if y < 6 else METAL_DK)
        rect(im, 7, 2, 8, 9, GOLD_DK); rect(im, 5, 4, 10, 5, GOLD_DK)
    outline(im)
    if item:
        for (x, y) in [(2, 3), (13, 6), (12, 1), (3, 9)]: px(im, x, y, (255, 240, 200, 200))
    return im

def torch_stand_full():
    """Standing corner torch (16x32): stone base, iron pole, burning bowl."""
    im = canvas(1, 2)
    rect(im, 4, 27, 11, 31, CST_LO); rect(im, 4, 27, 11, 27, CST_HI); rect(im, 5, 25, 10, 26, CST)
    rect(im, 7, 12, 8, 24, METAL_DK); px(im, 7, 13, METAL); px(im, 7, 18, METAL); px(im, 7, 22, METAL)
    rect(im, 6, 17, 9, 17, METAL)
    rect(im, 4, 9, 11, 11, METAL); rect(im, 4, 9, 11, 9, METAL_HI); rect(im, 5, 12, 10, 12, METAL_DK)
    for x in range(5, 11):
        hgt = 4 + (2 if x in (7, 8) else 0) + art.randint(0, 1)
        for k in range(hgt): px(im, x, 8 - k, FIRE3 if k < 2 else FIRE2 if k < 4 else FIRE1)
    px(im, 7, 1, FIRE2); px(im, 8, 0, FIRE1)
    moss_patch(im, 5, 29, 3)
    outline(im); ground_shadow(im, 4, 11, 31)
    return im

def armor_full():
    im = canvas(1, 2)
    rect(im, 7, 10, 8, 29, WD_DK); rect(im, 4, 29, 11, 31, WD_DK)
    rect(im, 5, 2, 10, 8, METAL); rect(im, 5, 2, 10, 2, METAL_HI); rect(im, 6, 5, 9, 5, OL); px(im, 7, 6, OL)
    rect(im, 4, 9, 11, 18, METAL); rect(im, 4, 9, 5, 18, METAL_HI); rect(im, 10, 9, 11, 18, METAL_DK)
    rect(im, 2, 9, 3, 12, METAL_DK); rect(im, 12, 9, 13, 12, METAL_DK)
    rect(im, 5, 19, 10, 21, METAL_DK)
    for _ in range(14): px(im, art.randint(4, 11), art.randint(3, 20), (110, 70, 44))
    for i in range(5): px(im, 2 + i, 2 + i, (200, 200, 210, 140))
    outline(im); return im

def stall_full():
    """Trader booth 48x48: tall striped awning on poles, open space behind the counter for the trader NPC."""
    im = canvas(3, 3)
    for x in (2, 44): rect(im, x, 6, x + 1, 46, WD_DK); px(im, x, 6, WD_HI)
    for x in range(0, 48):
        stripe = (x // 6) % 2
        bottom = 9 + (1 if (x % 6) in (2, 3) else 0)
        for y in range(1, bottom + 1): px(im, x, y, (110, 40, 44) if stripe else (140, 122, 96))
        px(im, x, 0, (70, 30, 32) if stripe else (110, 96, 76))
    rect(im, 0, 3, 47, 3, (90, 34, 38)); rect(im, 30, 4, 33, 6, (0, 0, 0, 0)); poly(im, [(30, 4), (33, 6)], (60, 30, 30))
    for _ in range(30): darken(im, art.randrange(48), art.randint(1, 9), -16)
    # hanging goods at the sides (keep the middle clear for the trader)
    rect(im, 7, 11, 7, 13, METAL_DK); rect(im, 5, 14, 9, 19, METAL_DK); rect(im, 6, 15, 8, 18, (236, 160, 70)); px(im, 7, 16, (255, 214, 130))
    for k, x in enumerate((38, 41)):
        rect(im, x, 11, x, 13 + k, (90, 70, 40)); ell(im, x, 16 + k, 2, 2.5, (150, 130, 90)); px(im, x - 1, 15 + k, (180, 160, 120))
    # counter
    rect(im, 1, 33, 46, 36, WD_HI); rect(im, 1, 36, 46, 36, WD)
    rect(im, 2, 37, 45, 46, WD); rect(im, 2, 37, 45, 37, WD_DK)
    for x in range(8, 44, 7): rect(im, x, 38, x, 46, WD_DK)
    rect(im, 2, 41, 45, 41, WD_DK)
    for x, c in zip((8, 12, 16), ((150, 40, 50), (50, 90, 170), (60, 130, 70))):
        rect(im, x, 29, x + 1, 32, c); px(im, x, 28, (180, 180, 190)); px(im, x, 30, sh(c, 50))
    rect(im, 26, 31, 34, 32, GOLD_DK); rect(im, 27, 30, 33, 30, GOLD); px(im, 29, 29, GOLD)
    rect(im, 38, 30, 42, 32, (190, 176, 140)); rect(im, 38, 30, 38, 32, (140, 120, 90))
    outline(im); ground_shadow(im, 2, 45, 47)
    return im

def chandelier_full():
    im = canvas(2, 1)
    for a in range(0, 360, 4):
        x = 16 + math.cos(math.radians(a)) * 12; y = 9 + math.sin(math.radians(a)) * 4.5
        px(im, x, y, METAL_DK); px(im, x, y - 1, METAL)
    for a in (0, 60, 120, 180, 240, 300):
        x = 16 + math.cos(math.radians(a)) * 12; y = 9 + math.sin(math.radians(a)) * 4.5
        rect(im, x, y - 3, x, y - 2, (200, 190, 170)); px(im, x, y - 4, (60, 50, 40))
    line(im, 16, 9, 28, 3, METAL_DK); poly(im, [(28, 3), (30, 2), (31, 4)], METAL)
    rect(im, 15, 7, 17, 10, METAL); outline(im); ground_shadow(im, 4, 28, 15)
    return im

def table_full():
    im = canvas(2, 1)
    for x in range(1, 27):
        t = 3 + (x > 18) * (x - 18) // 2
        rect(im, x, t, x, t + 3, WD_HI); rect(im, x, t + 4, x, t + 5, WD_DK)
    rect(im, 3, 9, 4, 14, WD_DK); rect(im, 15, 9, 16, 14, WD_DK)
    rect(im, 27, 12, 30, 13, WD_DK); moss_patch(im, 10, 5, 2)
    outline(im); ground_shadow(im, 2, 28, 15); return im

def chair_fallen():
    im = canvas(); rect(im, 2, 9, 12, 11, WD); rect(im, 2, 9, 12, 9, WD_HI); rect(im, 3, 4, 4, 9, WD_DK); rect(im, 10, 12, 13, 13, WD_DK)
    rect(im, 3, 4, 8, 5, WD); outline(im); return im

def brazier(lit):
    im = canvas()
    line(im, 4, 15, 7, 10, METAL_DK); line(im, 11, 15, 8, 10, METAL_DK); rect(im, 7, 10, 8, 14, METAL_DK)
    ell(im, 7.5, 8, 6, 3, METAL); rect(im, 2, 6, 13, 7, METAL_DK); rect(im, 2, 6, 13, 6, METAL_HI)
    if lit:
        for x in range(3, 13):
            hgt = art.randint(2, 6)
            for k in range(hgt): px(im, x, 5 - k, FIRE3 if k < 1 else FIRE2 if k < 3 else FIRE1)
    else:
        rect(im, 3, 5, 12, 5, (60, 58, 60)); px(im, 6, 4, (80, 76, 76)); px(im, 9, 4, (40, 38, 40))
    outline(im); ground_shadow(im, 3, 12, 15, 70); return im

def mushrooms():
    im = canvas()
    for (x, y, r, c) in [(5, 11, 2.5, (120, 82, 76)), (10, 9, 3, (104, 70, 70)), (8, 13, 1.8, (130, 96, 84))]:
        rect(im, x, y, x, y + 3, (170, 160, 140)); ell(im, x, y, r, r * 0.7, c); px(im, x - 1, y - 1, sh(c, 40))
    outline(im); return im

def grass():
    im = canvas()
    for _ in range(9):
        x = art.randint(3, 12); hgt = art.randint(2, 6); bend = art.choice([-1, 0, 1])
        for k in range(hgt): px(im, x + (bend if k > hgt // 2 else 0), 14 - k, MOSS_HI if k == hgt - 1 else art.choice([MOSS, MOSS_DK]))
    return im

def bones():
    im = canvas()
    for (x, y) in [(3, 11), (4, 10), (5, 9), (6, 8), (7, 7)]: px(im, x, y, BONE); px(im, x + 1, y, BONE_DK)
    for (x, y) in [(2, 11), (2, 12), (8, 6), (8, 7), (10, 11), (11, 11), (12, 11), (11, 12)]: px(im, x, y, BONE)
    return im

def skull():
    im = canvas(); rect(im, 5, 6, 10, 10, BONE); rect(im, 6, 11, 9, 12, BONE)
    rect(im, 6, 8, 7, 9, OL); rect(im, 9, 8, 9, 9, OL); rect(im, 10, 6, 10, 10, BONE_DK)
    outline(im); return im

def rubble():
    im = canvas()
    for (cx, cy, r) in [(4, 11, 2), (9, 12, 2), (12, 9, 1), (7, 8, 1), (5, 6, 1)]:
        for y in range(cy - r, cy + r + 1):
            for x in range(cx - r, cx + r + 1): px(im, x, y, art.choice([ROCK, ROCK_LO, ROCK_HI]))
    outline(im); return im

def cobweb(side):
    im = canvas(); c = (190, 196, 210, 170)
    for i in range(12):
        for (x, y) in ((i, i), (i, 0), (0, i), (i // 2, i), (i, i // 2)):
            px(im, x if side == "tl" else 15 - x, y, c)
    for (x, y) in [(5, 1), (6, 2), (1, 5), (2, 6), (3, 3), (7, 3), (3, 7), (8, 6), (6, 8)]: px(im, x if side == "tl" else 15 - x, y, c)
    return im

def coins():
    im = canvas()
    for (x, y) in [(5, 11), (8, 12), (10, 10), (7, 9)]:
        ell(im, x, y, 2, 1.3, GOLD); px(im, x - 1, y - 1, (230, 200, 110))
    outline(im); return im

def chest():
    im = canvas()
    rect(im, 2, 3, 13, 5, (80, 120, 170)); rect(im, 2, 6, 13, 8, (50, 86, 140)); rect(im, 2, 9, 13, 14, (36, 62, 112))
    rect(im, 2, 9, 13, 9, GOLD_DK); rect(im, 3, 3, 4, 14, GOLD); rect(im, 11, 3, 12, 14, GOLD)
    rect(im, 6, 8, 9, 11, GOLD); rect(im, 7, 9, 8, 10, OL)
    outline(im); ground_shadow(im, 2, 13, 15); return im

def portal():
    im = canvas()
    for y in range(16):
        for x in range(16):
            d = ((x - 7.5) / 7.5) ** 2 + ((y - 9.5) / 5.3) ** 2
            if d <= 1: px(im, x, y, (96, 56, 180))
            if d <= 0.55: px(im, x, y, (26, 12, 66))
    for (x, y) in [(7, 5), (13, 9), (2, 9), (8, 14), (11, 7), (4, 12)]: px(im, x, y, (130, 220, 240))
    outline(im); return im

def spikes(on):
    im = canvas()
    rect(im, 1, 3, 14, 14, (40, 46, 60)); rect(im, 1, 3, 14, 3, (60, 66, 82)); rect(im, 1, 14, 14, 14, (24, 28, 38))
    for (x, y) in [(4, 6), (11, 6), (4, 12), (11, 12), (7, 9)]:
        if on:
            rect(im, x - 1, y - 2, x + 1, y, METAL); rect(im, x, y - 4, x, y - 1, METAL_HI); px(im, x + 1, y - 1, METAL_DK)
        else:
            px(im, x, y, OL); px(im, x, y - 1, METAL_DK)
    outline(im); return im
