"""Maya-temple versions of the puzzle sprites: the Great Gate and the small puzzle props.
(Ordinary doors between rooms are hidden walls drawn with the map's own wall tiles, see build_puzzle.py.)

Everything is drawn in the map's own palette (warm sandstone, red stucco, jade, gold) so puzzle pieces
look like part of the temple instead of the old cold-grey iron dungeon.  `make(A, glyph)` returns
{sprite name: image}; build_puzzle.py lets these replace the older sprites of the same name.
"""
import math
import random

from PIL import Image

import maya_theme as M

T = 16

# sandstone (as the dungeon walls), dark carving, jade and gold accents
SND, SND_HI, SND_LO, SND_DK = (150, 128, 86), (180, 156, 106), (114, 96, 64), (72, 58, 38)
CARVE = (56, 44, 28)
RECESS = (44, 34, 22)
JADE, JADE_HI, JADE_DK = M.JADE, M.JADE_HI, M.JADE_DK
TURQ = M.TURQ


def make(A, glyph):
    rng = random.Random(311)
    GOLD, GOLD_DK = A.GOLD, A.GOLD_DK
    CST, CST_HI, CST_LO = A.CST, A.CST_HI, A.CST_LO
    out = {}

    def slab(im, x0, y0, x1, y1, base=SND, hi=SND_HI, lo=SND_LO):
        A.rect(im, x0, y0, x1, y1, base); A.rect(im, x0, y0, x1, y0, hi); A.rect(im, x0, y0, x0, y1, hi)
        A.rect(im, x0, y1, x1, y1, lo); A.rect(im, x1, y0, x1, y1, lo)

    def grain(im, x0, y0, x1, y1, n, col=SND_LO):
        for _ in range(n):
            A.px(im, rng.randint(x0, x1), rng.randint(y0, y1), col)

    def fret(im, x0, x1, y, col, bg=None):
        """Step-fret band, 4 px tall, starting at row y."""
        if bg: A.rect(im, x0, y, x1, y + 3, bg)
        for x in range(x0, x1 + 1):
            k = (x - x0) % 8
            h = (0, 1, 2, 3, 3, 2, 1, 0)[k]
            A.px(im, x, y + 3 - h, col)
            if k in (3, 4): A.rect(im, x, y, x, y + 3 - h, col)

    def jade_stud(im, cx, cy, r=1.6):
        A.ell(im, cx, cy, r + 0.8, r + 0.8, GOLD_DK); A.ell(im, cx, cy, r, r, JADE); A.px(im, int(cx) - 1, int(cy) - 1, JADE_HI)

    # ------------------------------------------------------------ the Great Gate: carved double door + corbel arch
    def great_door(cols, closed):
        w, h = cols * T, 4 * T
        im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        if closed:
            slab(im, 0, 0, w - 1, h - 1)
            grain(im, 1, 1, w - 2, h - 2, w)
            fret(im, 2, w - 3, 3, CARVE); A.rect(im, 1, 8, w - 2, 8, SND_LO)
            fret(im, 2, w - 3, h - 9, CARVE); A.rect(im, 1, h - 10, w - 2, h - 10, SND_LO)
            cx, cy = w // 2, h // 2
            A.rect(im, cx, 9, cx, h - 11, SND_DK); A.rect(im, cx + 1, 9, cx + 1, h - 11, SND_HI)     # the seam between the leaves
            for x0, x1 in ((4, cx - 4), (cx + 5, w - 5)):                                             # carved panels
                A.rect(im, x0, 12, x1, h - 14, SND_LO); A.rect(im, x0 + 1, 13, x1 - 1, h - 15, RECESS)
                for k, gy in enumerate(range(16, h - 16, 9)):
                    gx = x0 + 4 if x0 < cx else x1 - 11
                    glyph(im, (k * 2 + (0 if x0 < cx else 1)) % 6, gx, gy, (110, 88, 54))
            # sun disc of Kukulkan across the seam
            for k in range(16):
                a = math.radians(k * 22.5)
                A.line(im, round(cx + math.cos(a) * 11), round(cy + math.sin(a) * 11),
                       round(cx + math.cos(a) * 15), round(cy + math.sin(a) * 15), GOLD_DK)
            A.ell(im, cx, cy, 11, 11, GOLD_DK); A.ell(im, cx, cy, 10, 10, SND); A.ell(im, cx, cy, 8, 8, JADE_DK)
            A.ell(im, cx, cy, 7, 7, JADE)
            A.rect(im, cx - 4, cy - 2, cx - 2, cy, CARVE); A.rect(im, cx + 3, cy - 2, cx + 5, cy, CARVE)      # eyes
            A.rect(im, cx - 3, cy + 3, cx + 4, cy + 4, CARVE); A.px(im, cx - 2, cy + 5, (230, 220, 190)); A.px(im, cx + 3, cy + 5, (230, 220, 190))
            A.px(im, cx - 3, cy - 3, JADE_HI); A.px(im, cx + 2, cy - 3, JADE_HI)
            A.rect(im, 0, h - 1, w - 1, h - 1, SND_DK)
            A.outline(im)
        else:
            A.rect(im, 0, h - 4, w - 1, h - 1, SND); A.rect(im, 0, h - 4, w - 1, h - 4, SND_HI)
            fret(im, 2, w - 3, h - 4, CARVE); A.rect(im, 0, h - 1, w - 1, h - 1, SND_DK)
        return im

    def great_arch(cols=9, rows=5):
        w, h = cols * T, rows * T
        im = A.canvas(cols, rows)
        # red stucco pillars and lintel, as the gate hall walls
        for x0 in (0, w - 16):
            A.rect(im, x0 + 1, 0, x0 + 14, h - 1, CST); A.rect(im, x0 + 1, 0, x0 + 2, h - 1, CST_HI); A.rect(im, x0 + 13, 0, x0 + 14, h - 1, CST_LO)
            for y in range(22, h - 6, 12):
                A.rect(im, x0 + 4, y, x0 + 11, y + 6, CST_LO); A.rect(im, x0 + 5, y + 1, x0 + 10, y + 5, SND_LO)
                A.px(im, x0 + 7, y + 3, JADE); A.px(im, x0 + 8, y + 3, JADE)
            A.rect(im, x0, h - 4, x0 + 15, h - 1, SND_LO); A.rect(im, x0, h - 4, x0 + 15, h - 4, SND)
        A.rect(im, 0, 0, w - 1, 15, CST); A.rect(im, 0, 0, w - 1, 0, CST_HI)
        A.rect(im, 0, 1, w - 1, 2, GOLD_DK); fret(im, 0, w - 1, 3, (40, 18, 12), None)
        A.rect(im, 0, 8, w - 1, 8, GOLD_DK)
        # corbelled (stepped) inner corners of the opening
        for k in range(3):
            A.rect(im, 16, 9 + k * 2, 16 + (3 - k) * 3, 10 + k * 2, CST_LO)
            A.rect(im, w - 17 - (3 - k) * 3, 9 + k * 2, w - 17, 10 + k * 2, CST_LO)
        A.rect(im, 0, 15, w - 1, 15, (40, 18, 12))
        # four jade lock sockets (orbs, code, twin plates, time seal) and the serpent keystone
        for sx in (22, 42, w - 50, w - 30):
            A.ell(im, sx + 4, 11, 3.2, 3.2, GOLD_DK); A.ell(im, sx + 4, 11, 2.2, 2.2, JADE_DK)
        kx = w // 2
        A.poly(im, [(kx - 11, 16), (kx - 8, 0), (kx + 8, 0), (kx + 11, 16)], SND_LO)
        A.rect(im, kx - 7, 1, kx + 7, 13, SND); A.rect(im, kx - 7, 1, kx + 7, 1, SND_HI)
        A.rect(im, kx - 5, 4, kx - 3, 6, CARVE); A.rect(im, kx + 3, 4, kx + 5, 6, CARVE)
        A.rect(im, kx - 5, 9, kx + 5, 10, CARVE)
        for x in (kx - 4, kx - 1, kx + 2, kx + 4): A.px(im, x, 11, (230, 220, 190))
        jade_stud(im, kx - 9, 6, 1.0); jade_stud(im, kx + 9, 6, 1.0)
        A.moss_patch(im, 6, h - 10, 4); A.moss_patch(im, w - 8, 30, 3)
        A.outline(im)
        return im

    # ------------------------------------------------------------ small props
    def tablet():
        im = A.canvas(1, 2)
        A.rect(im, 3, 5, 12, 29, SND); A.ell(im, 7.5, 5.5, 4.5, 3.5, SND)
        A.rect(im, 3, 5, 3, 29, SND_HI); A.rect(im, 12, 5, 12, 29, SND_LO)
        A.rect(im, 5, 8, 10, 26, SND_LO)
        for y in range(10, 26, 3):
            for x in range(6, 10):
                if rng.random() < 0.7: A.px(im, x, y, CARVE)
        jade_stud(im, 7.5, 4.5, 1.0)
        A.rect(im, 2, 29, 13, 31, SND_LO); A.rect(im, 2, 29, 13, 29, SND); A.moss_patch(im, 4, 28, 3)
        A.outline(im); A.ground_shadow(im, 2, 13, 31)
        return im

    def scale2x(src):
        """Scale2x / EPX: doubles a sprite and smooths the diagonals, so it stays real pixel art."""
        w, h = src.size; out_ = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0)); sp = src.load(); op = out_.load()
        def g(x, y): return sp[min(max(x, 0), w - 1), min(max(y, 0), h - 1)]
        for y in range(h):
            for x in range(w):
                P_, a, b, c, d = g(x, y), g(x, y - 1), g(x + 1, y), g(x - 1, y), g(x, y + 1)
                e0 = e1 = e2 = e3 = P_
                if c == a and c != d and a != b: e0 = a
                if a == b and a != c and b != d: e1 = b
                if d == c and d != b and c != a: e2 = c
                if b == d and b != a and d != c: e3 = d
                op[x * 2, y * 2], op[x * 2 + 1, y * 2], op[x * 2, y * 2 + 1], op[x * 2 + 1, y * 2 + 1] = e0, e1, e2, e3
        return out_

    def big_glyph(im, i, ox, oy, col, shadow=None):
        """Glyph i at double size (18x18) with its top-left at (ox, oy)."""
        t = Image.new("RGBA", (9, 9), (0, 0, 0, 0)); glyph(t, i, 0, 0, col); t = scale2x(t)
        if shadow:
            sh_ = Image.new("RGBA", (9, 9), (0, 0, 0, 0)); glyph(sh_, i, 0, 0, shadow); im.alpha_composite(scale2x(sh_), (ox + 1, oy + 1))
        im.alpha_composite(t, (ox, oy))

    GLYPH_LIT = (255, 214, 120)          # glyphs to READ are bright gold on a near-black recess
    DARK = (22, 16, 10)

    def plaque(i):
        """Code glyph carved big on the wall (2x2 tiles)."""
        im = A.canvas(2, 2)
        slab(im, 2, 3, 29, 29); A.rect(im, 4, 5, 27, 27, GOLD_DK); A.rect(im, 5, 6, 26, 26, DARK)
        big_glyph(im, i, 7, 7, GLYPH_LIT, (120, 84, 30))
        for x, y in ((3, 4), (28, 4), (3, 28), (28, 28)): A.px(im, x, y, JADE_HI)
        A.outline(im); return im

    def dial(i):
        """Turning pillar: wide stone head (2 tiles) so its glyph can be read from across the room."""
        im = A.canvas(2, 2)
        A.rect(im, 8, 28, 23, 31, CST_LO); A.rect(im, 8, 28, 23, 28, CST_HI)
        A.rect(im, 12, 23, 19, 27, CST); A.rect(im, 12, 23, 13, 27, CST_HI); A.rect(im, 18, 23, 19, 27, CST_LO)
        slab(im, 3, 0, 28, 22); A.rect(im, 5, 1, 26, 21, GOLD_DK); A.rect(im, 6, 2, 25, 20, DARK)
        big_glyph(im, i, 7, 2, GLYPH_LIT, (120, 84, 30))
        A.px(im, 4, 11, JADE_HI); A.px(im, 27, 11, JADE_HI)
        A.outline(im); return im

    def lamp(on):
        """Sun disc set in the floor (2x2 tiles): dark when off, blazing gold when on."""
        im = A.canvas(2, 2); cx = cy = 15.5
        A.ell(im, cx, cy, 14.5, 14.5, SND_DK); A.ell(im, cx, cy, 13.5, 13.5, SND_LO if not on else GOLD_DK)
        for k in range(12):
            a = math.radians(k * 30)
            x0, y0 = round(cx + math.cos(a) * 8), round(cy + math.sin(a) * 8)
            x1, y1 = round(cx + math.cos(a) * 12), round(cy + math.sin(a) * 12)
            A.line(im, x0, y0, x1, y1, (255, 200, 90) if on else SND_DK)
        A.ell(im, cx, cy, 7.5, 7.5, (255, 190, 70) if on else SND_DK)
        A.ell(im, cx, cy, 6, 6, (255, 228, 140) if on else (40, 32, 22))
        if on: A.ell(im, cx, cy, 3.5, 3.5, (255, 250, 220))
        else: A.rect(im, 13, 14, 14, 15, SND_DK); A.rect(im, 17, 14, 18, 15, SND_DK); A.rect(im, 14, 18, 17, 18, SND_DK)
        return im

    def big_frame():
        im = A.canvas(2, 2)
        A.rect(im, 0, 0, 31, 31, SND_LO); A.rect(im, 0, 0, 31, 0, SND_HI); A.rect(im, 1, 1, 30, 30, GOLD_DK); A.rect(im, 2, 2, 29, 29, DARK)
        return im

    def big_arrow(up):
        """Lever picture: bright arrow up = pull the lever, dim arrow down = leave it."""
        im = A.canvas(2, 2)
        c, edge = ((255, 214, 120), (140, 96, 30)) if up else ((196, 96, 60), (96, 40, 24))
        for k in range(10):
            y = (5 + k) if up else (26 - k)
            A.rect(im, 15 - k, y, 16 + k, y, c)
            A.px(im, 15 - k, y, edge); A.px(im, 16 + k, y, edge)
        if up: A.rect(im, 12, 15, 19, 26, c); A.rect(im, 12, 15, 12, 26, edge); A.rect(im, 19, 15, 19, 26, edge)
        else: A.rect(im, 12, 5, 19, 16, c); A.rect(im, 12, 5, 12, 16, edge); A.rect(im, 19, 5, 19, 16, edge)
        return im

    def plate(down):
        im = A.canvas()
        A.rect(im, 1, 2, 14, 14, RECESS)
        if down:
            slab(im, 2, 4, 13, 14, SND_LO, SND, SND_DK); ring, cy = JADE_HI, 9
        else:
            slab(im, 2, 2, 13, 12); A.rect(im, 2, 13, 13, 14, SND_DK); A.rect(im, 2, 13, 13, 13, GOLD_DK); ring, cy = CARVE, 7
        for y in range(16):
            for x in range(16):
                if 2.4 <= math.hypot(x - 7.5, y - cy) <= 3.4: A.px(im, x, y, ring)
        A.outline(im); return im

    def rune(c, on, col):
        """Colour seal: thick ring + its own shape per colour (dot, triangle, square, diamond)."""
        im = A.canvas()
        slab(im, 0, 1, 15, 15, (70, 56, 38), (96, 80, 54), (44, 34, 22)); A.rect(im, 1, 2, 14, 14, DARK)
        cc = col if on else tuple(int(v * 0.68) for v in col)
        for y in range(16):
            for x in range(16):
                if 4.4 <= math.hypot(x - 7.5, y - 8) <= 6.3: A.px(im, x, y, cc)
        inner = (255, 250, 225) if on else cc
        if c == 0: A.rect(im, 7, 7, 8, 9, inner); A.rect(im, 6, 8, 9, 8, inner)
        elif c == 1:
            for k in range(4): A.rect(im, 7 - k + (1 if k == 0 else 0) - (1 if k == 0 else 0), 6 + k, 8 + k, 6 + k, inner)
        elif c == 2: A.rect(im, 6, 6, 9, 10, inner); A.rect(im, 7, 7, 8, 9, DARK if not on else cc)
        else:
            for k in range(3): A.rect(im, 7 - k, 6 + k, 8 + k, 6 + k, inner); A.rect(im, 7 - k, 10 - k, 8 + k, 10 - k, inner)
        return im

    def crystal():
        im = A.canvas(1, 2)
        A.rect(im, 3, 28, 12, 31, CST_LO); A.rect(im, 3, 28, 12, 28, CST_HI)
        A.rect(im, 5, 18, 10, 27, CST); A.rect(im, 5, 18, 6, 27, CST_HI); A.rect(im, 9, 18, 10, 27, CST_LO)
        A.rect(im, 2, 15, 13, 17, SND); A.rect(im, 2, 17, 13, 17, SND_DK)
        for y in range(2, 13):
            hw = min(y - 2, 12 - y, 4); A.rect(im, 7.5 - hw, y, 7.5 + hw, y, JADE)
        A.rect(im, 6, 4, 7, 7, (200, 250, 225)); A.rect(im, 9, 7, 10, 10, JADE_DK)
        A.outline(im); return im

    def pic_frame():
        im = A.canvas()
        A.rect(im, 0, 1, 15, 15, SND_LO); A.rect(im, 0, 1, 15, 1, SND); A.rect(im, 1, 2, 14, 14, RECESS)
        A.px(im, 0, 1, GOLD_DK); A.px(im, 15, 1, GOLD_DK)
        return im

    for closed in (True, False):
        full = great_door(7, closed)
        for k in range(7):
            out[f"great_{'closed' if closed else 'open'}_c{k}"] = full.crop((k * T, 0, (k + 1) * T, 4 * T))
    out["great_arch"] = great_arch()
    out["tablet"] = tablet()
    out["crystal"] = crystal()
    out["pic_frame"] = big_frame()
    out["pic_up"] = big_arrow(True); out["pic_down"] = big_arrow(False)
    out["lamp_off"] = lamp(False); out["lamp_on"] = lamp(True)
    out["_scale2x"] = scale2x
    # signs of a hidden wall: drag marks on the floor, and jade light seeping through the crack
    sc = A.canvas(2, 1)
    for k, (r0, n) in enumerate(((13, 26), (9, 18), (5, 10))):
        for t in range(n):
            a_ = math.radians(200 + 140 * t / (n - 1))
            x_, y_ = round(15.5 + math.cos(a_) * r0), round(1 - math.sin(a_) * r0 * 0.9)
            if 0 <= x_ < 32 and 0 <= y_ < 16 and (t + k) % 5 != 0: A.px(sc, x_, y_, (60, 46, 28, 110))
    for _ in range(14): A.px(sc, rng.randint(3, 28), rng.randint(1, 9), (214, 190, 132, 120))
    out["scuff"] = sc
    gl = A.canvas(1, 2)
    xs = [7, 7, 8, 8, 7, 6, 7, 7, 8, 9, 8, 8, 7, 7, 6, 7, 7, 8, 8, 7, 7, 8]
    for k, x_ in enumerate(xs):
        y_ = 6 + k
        A.px(gl, x_ - 1, y_, (64, 200, 180, 70)); A.px(gl, x_ + 1, y_, (64, 200, 180, 70)); A.px(gl, x_, y_, (170, 255, 235, 255))
    out["wall_glow"] = gl
    out["plate_up"] = plate(False); out["plate_down"] = plate(True)
    for i in range(6):
        out[f"plaque_{i}"] = plaque(i); out[f"dial_{i}"] = dial(i)
    return out, rune


