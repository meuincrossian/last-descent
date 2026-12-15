"""Maya statues for the puzzle map: every kind comes whole and broken (head gone, snapped, chunk missing).

make(A) -> {sprite_name: (image, foot_w, solid)}. Images are 16px-per-tile, bottom-aligned; foot_w is the
number of tiles the base covers (one row deep). Fragments are walkable (solid=False).
"""
import random

R = random.Random(2024)


def make(A):
    # grey-olive andesite, darker and cooler than the sandy floor so statues read clearly
    S, HI, LO, DK = (104, 100, 86), (140, 134, 114), (78, 74, 64), (46, 43, 38)
    JADE, JADE_HI, RED_F, CREAM = (48, 140, 112), (104, 200, 156), (150, 70, 54), (204, 182, 138)
    rect, px, ell, line, poly = A.rect, A.px, A.ell, A.line, A.poly

    def clear(im, fn):
        w, h = im.size
        for y in range(h):
            for x in range(w):
                if fn(x, y): im.putpixel((x, y), (0, 0, 0, 0))

    def snap(im, y0, amp=2, x0=0, x1=None):
        """Break everything above a jagged line around y0 (between x0..x1) and colour the fresh fracture."""
        w, h = im.size; x1 = w - 1 if x1 is None else x1
        y = y0
        for x in range(x0, x1 + 1):
            y = max(y0 - amp, min(y0 + amp, y + R.choice((-1, 0, 0, 1))))
            for yy in range(0, y): im.putpixel((x, yy), (0, 0, 0, 0))
            if A.get(im, x, y)[3]: px(im, x, y, HI); px(im, x, y + 1, LO)

    def chunk(im, cx, cy, r):
        """Bite a ragged chunk out of the silhouette."""
        clear(im, lambda x, y: (x - cx) ** 2 + (y - cy) ** 2 <= (r + R.random() * 1.5) ** 2)
        w, h = im.size
        for y in range(h):
            for x in range(w):
                d = ((x - cx) ** 2 + (y - cy) ** 2) ** 0.5
                if r < d <= r + 2.2 and A.get(im, x, y)[3]: px(im, x, y, LO if R.random() < 0.7 else DK)

    def cracks(im, n):
        w, h = im.size
        for _ in range(n):
            x, y = R.randrange(w), R.randrange(h)
            if not A.get(im, x, y)[3]: continue
            for _ in range(R.randint(3, 7)):
                if A.get(im, x, y)[3]: px(im, x, y, DK)
                x += R.choice((-1, 0, 1)); y += 1

    def rubble(im, x0, x1, n=3):
        h = im.size[1]
        for _ in range(n):
            x = R.randint(x0, x1); s = R.randint(1, 3)
            rect(im, x, h - 1 - s, x + s, h - 1, S); px(im, x, h - 1 - s, HI); px(im, x + s, h - 1, DK)

    def finish(im, moss=0.5, foot=None):
        A.outline(im, A.OL)
        A.moss_top(im, moss, 3, 0.3)
        w, h = im.size
        for _ in range(int(w / 10)): A.moss_patch(im, R.randint(1, w - 2), R.randint(h - 6, h - 2), 2)
        A.ground_shadow(im, 1, w - 2, h - 1, 70)
        return im

    def plinth(im, x0, x1, y0, y1):
        rect(im, x0, y0, x1, y1, S); rect(im, x0, y0, x1, y0, HI); rect(im, x0, y1, x1, y1, DK)
        rect(im, x0, y0 + 1, x0, y1 - 1, LO)

    # ------------------------------------------------------------------ kinds
    def idol(broken):
        """Small seated god on a plinth (1x1)."""
        im = A.canvas(1, 1)
        plinth(im, 2, 13, 12, 15)
        rect(im, 4, 9, 11, 12, S); rect(im, 4, 9, 11, 9, HI)                     # crossed legs
        rect(im, 5, 5, 10, 9, S); rect(im, 5, 5, 6, 9, HI); rect(im, 9, 5, 10, 9, LO)  # torso
        px(im, 4, 7, S); px(im, 11, 7, S); px(im, 4, 8, LO); px(im, 11, 8, LO)  # arms
        rect(im, 5, 1, 10, 5, S); rect(im, 4, 1, 11, 2, JADE); px(im, 7, 0, JADE_HI); px(im, 8, 0, JADE)  # head + headdress
        px(im, 6, 3, DK); px(im, 9, 3, DK); rect(im, 7, 4, 8, 4, LO)
        px(im, 7, 7, JADE)                                                       # pectoral
        if broken:
            snap(im, 5, 1, 3, 12); cracks(im, 1)
        return finish(im, 0.4)

    def head_fallen(broken):
        """A carved head lying on the floor (1x1)."""
        im = A.canvas(1, 1)
        ell(im, 7.5, 9.5, 6.5, 5.5, S); rect(im, 2, 4, 13, 7, LO); rect(im, 2, 4, 13, 4, HI)  # helmet brim
        rect(im, 4, 8, 6, 9, DK); rect(im, 9, 8, 11, 9, DK)                     # eyes
        rect(im, 7, 10, 8, 12, HI); rect(im, 5, 13, 10, 13, RED_F)              # nose, painted lips
        px(im, 1, 10, LO); px(im, 14, 10, LO)                                    # ear spools
        if broken: chunk(im, 13, 5, 3.2); cracks(im, 1); rubble(im, 12, 14, 1)
        return finish(im, 0.6)

    def chacmool(broken):
        """Reclining Chac Mool with an offering bowl on the belly (2x2)."""
        im = A.canvas(2, 2)
        plinth(im, 1, 30, 26, 31)
        rect(im, 3, 14, 9, 25, S); rect(im, 3, 14, 9, 15, HI); rect(im, 8, 15, 9, 25, LO)   # raised knees
        rect(im, 9, 19, 23, 25, S); rect(im, 9, 19, 23, 19, HI)                  # reclining torso
        rect(im, 12, 15, 19, 18, LO); rect(im, 13, 15, 18, 15, DK); px(im, 15, 16, JADE)    # bowl
        rect(im, 21, 9, 29, 19, S); rect(im, 21, 9, 29, 10, JADE); rect(im, 22, 11, 28, 11, HI)  # head turned to us
        px(im, 23, 13, DK); px(im, 27, 13, DK); rect(im, 24, 16, 26, 16, LO); px(im, 20, 14, LO); px(im, 30, 14, LO)
        rect(im, 10, 22, 21, 22, LO)                                             # arms holding the bowl
        if broken:
            clear(im, lambda x, y: x >= 20 and y < 19)                           # head knocked off
            for x in range(20, 30): px(im, x, 18, HI)
            rubble(im, 26, 30, 2); cracks(im, 2)
        return finish(im, 0.5)

    def warrior(broken):
        """Atlantean warrior column (1x3): feather crown, butterfly breastplate, dart-thrower."""
        im = A.canvas(1, 3)
        plinth(im, 1, 14, 43, 47)
        rect(im, 4, 32, 6, 42, S); rect(im, 9, 32, 11, 42, S); px(im, 4, 32, HI); px(im, 9, 32, HI)  # legs
        rect(im, 3, 28, 12, 32, LO); rect(im, 3, 28, 12, 28, HI); px(im, 7, 30, RED_F); px(im, 8, 31, RED_F)  # kilt
        rect(im, 3, 16, 12, 28, S); rect(im, 3, 16, 4, 28, HI); rect(im, 11, 16, 12, 28, LO)      # torso
        poly(im, [(5, 19), (7, 22), (10, 19)], DK); px(im, 7, 21, JADE); px(im, 8, 21, JADE)     # breastplate
        rect(im, 1, 18, 2, 30, S); rect(im, 13, 18, 14, 30, S); rect(im, 13, 26, 14, 33, LO)     # arms + weapon
        rect(im, 4, 9, 11, 16, S); rect(im, 4, 9, 11, 9, HI); px(im, 5, 12, DK); px(im, 10, 12, DK)  # head
        rect(im, 6, 14, 9, 14, LO)
        rect(im, 3, 1, 12, 8, LO); rect(im, 3, 1, 12, 1, HI)                     # cylinder crown
        for x in range(3, 13, 2): rect(im, x, 0, x, 3, JADE if x % 4 == 1 else JADE_HI)   # feathers
        rect(im, 3, 6, 12, 6, CREAM)
        if broken:
            snap(im, R.randint(18, 26), 2, 1, 14); rubble(im, 0, 15, 3); cracks(im, 2)
        return finish(im, 0.6)

    def serpent(broken):
        """Kukulkan serpent head resting on the ground (2x2)."""
        im = A.canvas(2, 2)
        rect(im, 2, 8, 29, 29, S); rect(im, 2, 8, 29, 9, HI); rect(im, 2, 29, 29, 29, DK)
        rect(im, 0, 12, 3, 22, S); rect(im, 28, 12, 31, 22, S)                   # cheek scrolls
        ell(im, 2, 17, 2, 2, LO); ell(im, 29, 17, 2, 2, LO)
        for k, x in enumerate(range(3, 28, 4)):                                  # plume crest
            col = (JADE, JADE_HI)[k % 2]
            poly(im, [(x, 8), (x + 2, 2), (x + 4, 8)], col); rect(im, x + 1, 5, x + 3, 8, col)
        for ex in (7, 20):
            rect(im, ex, 11, ex + 4, 15, DK); rect(im, ex + 1, 12, ex + 3, 14, LO); px(im, ex + 2, 12, JADE_HI)
        rect(im, 13, 11, 18, 16, HI); rect(im, 12, 16, 19, 17, LO)               # snout curl
        rect(im, 5, 19, 26, 28, (24, 14, 12))                                    # open jaws
        for x in range(6, 25, 4):
            poly(im, [(x, 19), (x + 1, 22), (x + 2, 19)], CREAM); px(im, x + 2, 27, CREAM); px(im, x + 2, 26, CREAM)
        rect(im, 13, 24, 18, 25, RED_F)
        if broken:
            chunk(im, 5, 6, 5.5); cracks(im, 3)
            rect(im, 26, 29, 29, 31, S); px(im, 26, 29, HI)                      # a broken fang on the floor
        return finish(im, 0.5)

    def jaguar(broken):
        """Seated jaguar throne figure (2x2) with carved spots and jade eyes."""
        im = A.canvas(2, 2)
        plinth(im, 2, 29, 26, 31)
        ell(im, 18, 19, 9, 7, S)                                                 # haunch
        rect(im, 8, 14, 14, 26, S); rect(im, 8, 14, 9, 26, HI)                   # front legs
        rect(im, 7, 24, 15, 26, LO)
        ell(im, 11, 9, 6, 5.5, S); px(im, 6, 3, S); px(im, 7, 3, S); px(im, 15, 3, S); px(im, 16, 3, S)  # head + ears
        rect(im, 8, 8, 9, 9, JADE); rect(im, 13, 8, 14, 9, JADE); px(im, 8, 8, JADE_HI)
        rect(im, 10, 11, 12, 12, DK); rect(im, 9, 13, 13, 13, LO)
        for (x, y) in [(18, 16), (22, 19), (16, 21), (24, 23), (19, 24), (11, 18), (12, 22)]: ell(im, x, y, 1, 1, LO); px(im, x, y, DK)
        rect(im, 26, 12, 28, 24, S); px(im, 27, 11, S)                           # tail
        if broken:
            clear(im, lambda x, y: y < 13 and x < 18)                            # head gone
            snap(im, 13, 1, 4, 17); rubble(im, 2, 8, 2); cracks(im, 2)
        return finish(im, 0.5)

    def stela(broken):
        """Tall stela: a ruler in a feathered headdress beside a column of glyphs (2x3)."""
        im = A.canvas(2, 3)
        plinth(im, 1, 30, 42, 47)
        rect(im, 4, 2, 27, 42, S); rect(im, 4, 2, 27, 3, HI); rect(im, 4, 2, 5, 42, HI); rect(im, 26, 2, 27, 42, LO)
        rect(im, 6, 5, 25, 5, LO)
        for gy in range(7, 40, 6):                                               # glyph column
            rect(im, 20, gy, 24, gy + 4, LO); rect(im, 21, gy + 1, 23, gy + 3, S); px(im, 22, gy + 2, DK)
        ell(im, 12, 13, 3.5, 3.5, LO); px(im, 13, 12, DK)                        # ruler's head (profile)
        for k in range(5): line(im, 9 + k, 9, 6 + k * 2, 5, JADE if k % 2 else JADE_HI)   # headdress plumes
        rect(im, 9, 17, 16, 30, LO); rect(im, 10, 18, 15, 29, S)                 # body in relief
        px(im, 12, 20, JADE); px(im, 13, 20, JADE)
        line(im, 16, 20, 18, 26, LO)                                             # sceptre
        rect(im, 9, 31, 11, 40, LO); rect(im, 14, 31, 16, 40, LO)
        rect(im, 6, 8, 7, 9, RED_F)                                              # paint remnants
        if broken:
            snap(im, R.randint(17, 24), 3, 0, 31); cracks(im, 2)
            rect(im, 22, 44, 30, 47, S); rect(im, 22, 44, 30, 44, HI); rect(im, 24, 45, 28, 46, LO)  # fallen top piece
        return finish(im, 0.6)

    def mask(broken):
        """Giant stucco god mask (3x3): brow band, square eyes, T-tooth, ear flares."""
        im = A.canvas(3, 3)
        plinth(im, 2, 45, 41, 47)
        rect(im, 7, 4, 40, 40, S); rect(im, 7, 4, 40, 5, HI); rect(im, 39, 6, 40, 40, LO)
        rect(im, 7, 6, 40, 11, LO); rect(im, 8, 7, 39, 7, HI)                    # brow band
        for x in range(10, 38, 6): rect(im, x, 8, x + 3, 10, JADE)
        for ex in (11, 28):                                                      # big square eyes
            rect(im, ex, 14, ex + 8, 22, DK); rect(im, ex + 1, 15, ex + 7, 21, CREAM); rect(im, ex + 3, 17, ex + 5, 19, DK)
            px(im, ex + 4, 18, JADE_HI)
        rect(im, 20, 20, 27, 28, HI); rect(im, 18, 26, 29, 29, LO)               # nose + flares
        rect(im, 14, 31, 33, 37, (34, 20, 16)); rect(im, 22, 31, 25, 35, CREAM)  # mouth with T-tooth
        rect(im, 20, 31, 27, 32, CREAM)
        for ex in (3, 44):                                                       # ear flares
            ell(im, ex, 23, 4, 5, S); ell(im, ex, 23, 2, 2.5, JADE)
        rect(im, 12, 38, 35, 39, RED_F)
        if broken:
            clear(im, lambda x, y: x > 27 + (y // 5) % 3 and y < 41)             # right side collapsed
            for y in range(4, 41): px(im, 27 + (y // 5) % 3, y, HI)
            rubble(im, 30, 46, 5); cracks(im, 3)
        return finish(im, 0.6)

    def frag_arm():
        im = A.canvas(1, 1)
        rect(im, 2, 11, 12, 13, S); rect(im, 2, 11, 12, 11, HI); rect(im, 12, 10, 14, 13, LO); px(im, 7, 12, JADE)
        return finish(im, 0.3)

    def frag_crown():
        im = A.canvas(1, 1)
        rect(im, 3, 9, 13, 14, LO); rect(im, 3, 9, 13, 9, HI)
        for x in range(3, 14, 2): rect(im, x, 7, x, 9, JADE)
        snap(im, 8, 1)
        return finish(im, 0.3)

    out = {}
    for name, fn, w in (("st_idol", idol, 1), ("st_head", head_fallen, 1), ("st_chacmool", chacmool, 2),
                        ("st_warrior", warrior, 1), ("st_serpent", serpent, 2), ("st_jaguar", jaguar, 2),
                        ("st_stela", stela, 2), ("st_mask", mask, 3)):
        out[name] = (fn(False), w, True)
        out[name + "_broken"] = (fn(True), w, True)
        out[name + "_broken2"] = (fn(True), w, True)                             # a second, differently broken copy
    out["st_frag_arm"] = (frag_arm(), 1, False)
    out["st_frag_crown"] = (frag_crown(), 1, False)
    return out
