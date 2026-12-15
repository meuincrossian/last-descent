"""Maya / Aztec temple theme for the Ancient Dungeon tileset.

apply(A) swaps art.py's palette for warm limestone, red stucco, jade and gold, and replaces the
painters whose motifs define the look (walls, wall tops, carpets, banners, niches, reliefs, columns,
the rune circle -> sun stone). post(img) runs over finished sheets and turns leftover cool greys into
warm stone and purple magic into jade/turquoise, so every other painter follows the theme too.
Tile names, sizes and order never change, so maps and Unity tile assets stay valid.
"""
import colorsys, math

JADE, JADE_HI, JADE_DK = (48, 140, 112), (104, 200, 156), (26, 84, 70)
TURQ, TURQ_HI = (54, 160, 156), (120, 214, 200)
CREAM, CREAM_DK = (204, 182, 138), (160, 140, 102)
BLACK = (24, 16, 14)

# stepped chevron (pyramid steps), period 8, 3 rows
STEP = ["..XXXX..",
        ".XX..XX.",
        "XX....XX"]
# step-fret hook (xicalcoliuhqui), period 8, 5 rows
FRET = ["XXXXXX..",
        "X....X..",
        "X.XX.X.X",
        "X.X..X.X",
        "X.XXXXXX"]


def apply(A):
    P = dict(
        OL=(16, 11, 8),
        DUN=dict(A=(114, 97, 64), B=(107, 91, 60), HI=(132, 113, 76), LO=(90, 75, 50), MO=(64, 53, 36)),
        COR=dict(A=(98, 83, 56), B=(92, 78, 52), HI=(114, 97, 66), LO=(76, 64, 43), MO=(54, 45, 30)),
        CAS=dict(A=(112, 70, 50), B=(104, 64, 46), HI=(130, 84, 60), LO=(86, 52, 38), MO=(62, 36, 28)),
        CAP=(18, 14, 8), CAP_ED=(64, 52, 30), CAP_HI=(104, 86, 52),
        BRK=(122, 103, 68), BRK_HI=(150, 128, 86), BRK_MO=(64, 52, 34), BRK_LO=(96, 81, 54),
        PLN=(90, 75, 48), PLN_HI=(114, 96, 62), PLN_LO=(34, 26, 16),
        MOSS=(88, 102, 42), MOSS_DK=(58, 70, 30), MOSS_HI=(132, 140, 58),
        CST=(128, 50, 40), CST_HI=(156, 70, 52), CST_LO=(98, 38, 32), CST_MO=(64, 24, 22),
        RED=(150, 44, 34), RED_DK=(104, 30, 26), RED_HI=(182, 68, 46),
        METAL=(124, 92, 58), METAL_DK=(80, 58, 38), METAL_HI=(168, 128, 78),
        STN=(124, 108, 78), STN_HI=(152, 134, 98), STN_LO=(94, 81, 58), STN_DK=(58, 49, 34),
        ROCK=(108, 94, 68), ROCK_HI=(134, 117, 86), ROCK_LO=(80, 69, 50),
        EYE=(60, 210, 180), EYE_HI=(170, 255, 230),
        CARPET=(150, 48, 36), CARPET_DK=(104, 32, 26), CARPET_HI=(176, 70, 46),
    )
    for k, v in P.items(): setattr(A, k, v)
    T, rect, px, sh, ell, line, poly, noise, darken = A.T, A.rect, A.px, A.sh, A.ell, A.line, A.poly, A.noise, A.darken
    canvas, paste_tiles, moss_patch, moss_top, outline = A.canvas, A.paste_tiles, A.moss_patch, A.moss_top, A.outline
    rnd = A.art

    def band(im, pat, x0, x1, y0, on, off=None, shadow=None):
        """Repeat a motif horizontally between x0..x1 starting at row y0 (pattern is aligned to x % 8 so tiles join)."""
        for r, row in enumerate(pat):
            for x in range(x0, x1 + 1):
                c = row[x % len(row)]
                if c == "X":
                    px(im, x, y0 + r, on)
                    if shadow and r + 1 < len(pat) and pat[r + 1][x % len(row)] != "X": px(im, x, y0 + r + 1, shadow)
                elif off: px(im, x, y0 + r, off)

    def glyph_block(im, x, y, c_fill, c_line, k):
        """5x5 cartouche with one of four little glyph faces."""
        rect(im, x, y, x + 4, y + 4, c_fill); rect(im, x, y, x + 4, y, c_line); rect(im, x, y + 4, x + 4, y + 4, c_line)
        rect(im, x, y, x, y + 4, c_line); rect(im, x + 4, y, x + 4, y + 4, c_line)
        pts = [[(2, 2)], [(1, 2), (3, 2)], [(2, 1), (2, 3)], [(1, 1), (3, 3)]][k % 4]
        for dx, dy in pts: px(im, x + dx, y + dy, c_line)

    # ------------------------------------------------------------ walls
    def dwall(low=False):
        """Cut limestone with a carved step-fret frieze (upper) / sloped talud plinth (low)."""
        im = canvas(); rect(im, 0, 0, 15, 15, A.BRK)
        if not low:
            rect(im, 0, 0, 15, 1, A.RED_DK); rect(im, 0, 0, 15, 0, A.RED)        # painted cornice
            rect(im, 0, 2, 15, 2, A.BRK_MO)
            rect(im, 0, 3, 15, 8, sh(A.BRK, -6))
            band(im, FRET, 0, 15, 3, A.BRK_HI, None, A.BRK_MO)                   # carved fret relief
            rect(im, 0, 9, 15, 9, A.BRK_MO)
            for (a, b, seams) in [(10, 15, (5, 13))]:
                rect(im, 0, a, 15, a, A.BRK_HI)
                for s in seams: rect(im, s, a, s, b, A.BRK_MO)
            noise(im, [sh(A.BRK, 10), sh(A.BRK, -8)], 6, (0, 10, 15, 15))
        else:
            for (a, b, seams) in [(0, 5, (2, 10))]:
                rect(im, 0, a, 15, a, A.BRK_HI)
                for s in seams: rect(im, s, a, s, b, A.BRK_MO)
            rect(im, 0, 6, 15, 6, A.BRK_MO)
            rect(im, 0, 7, 15, 7, A.RED_DK)                                       # painted line above the talud
            for y in range(8, 16):                                                # talud: sloped, lit from above
                c = sh(A.PLN, 14 - (y - 8) * 3)
                rect(im, 0, y, 15, y, c)
            rect(im, 0, 15, 15, 15, A.PLN_LO)
            for x in (3, 11): px(im, x, 11, JADE); px(im, x, 12, JADE_DK)        # jade studs
            noise(im, [sh(A.PLN, 8), sh(A.PLN, -6)], 4, (0, 9, 15, 14))
            noise(im, [sh(A.BRK, 10), sh(A.BRK, -8)], 4, (0, 1, 15, 5))
        return im

    def cwall(low=False):
        """Red stucco painted with a mural band (turquoise steps on cream between black and gold lines)."""
        im = canvas(); rect(im, 0, 0, 15, 15, A.CST)
        if not low:
            rect(im, 0, 0, 15, 0, A.CST_HI)
            rect(im, 0, 2, 15, 2, BLACK); rect(im, 0, 3, 15, 3, A.GOLD_DK)
            rect(im, 0, 4, 15, 8, CREAM)
            band(im, STEP, 0, 15, 5, TURQ, None, None)
            for x in range(0, 16, 8): px(im, x + 3, 4, A.RED); px(im, x + 4, 4, A.RED)
            rect(im, 0, 9, 15, 9, A.GOLD_DK); rect(im, 0, 10, 15, 10, BLACK)
            noise(im, [A.CST_HI, A.CST_LO], 8, (0, 11, 15, 15))
            noise(im, [CREAM_DK], 3, (0, 4, 15, 8))
        else:
            noise(im, [A.CST_HI, A.CST_LO], 6, (0, 0, 15, 6))
            rect(im, 0, 7, 15, 7, A.GOLD_DK)
            rect(im, 0, 8, 15, 15, A.STN); rect(im, 0, 8, 15, 8, A.STN_HI); rect(im, 0, 15, 15, 15, A.STN_DK)
            for i, x in enumerate((1, 9)): glyph_block(im, x, 9, sh(A.STN, -10), A.STN_DK, i + (x // 8))
            noise(im, [A.STN_HI, A.STN_LO], 4, (0, 9, 15, 14))
        return im

    def cap(mask, mossy=False):
        """Wall tops: a solid 1-tile band of dressed sandstone blocks (reads as a real wall all round the room,
        like the old map), with a pale limestone rim on the sides that face the room."""
        im = canvas()
        BODY, BODY_HI, BODY_LO, JOINT = (92, 76, 50), (112, 94, 62), (76, 63, 41), (46, 37, 24)
        rect(im, 0, 0, 15, 15, BODY)
        noise(im, [BODY_HI, BODY_LO], 10)
        # two courses of blocks with offset joints
        rect(im, 0, 7, 15, 8, JOINT)
        for x in (5,): rect(im, x, 0, x, 6, JOINT)
        for x in (11,): rect(im, x, 9, x, 15, JOINT)
        for (x0, y0, x1) in ((0, 0, 4), (6, 0, 15), (0, 9, 10), (12, 9, 15)):
            rect(im, x0, y0, x1, y0, BODY_HI)          # light top edge of each block
        rect(im, 0, 0, 0, 15, sh(BODY, -18)); rect(im, 15, 0, 15, 15, sh(BODY, -18))
        rect(im, 0, 15, 15, 15, sh(BODY, -22))
        def edge(side):
            for i in range(16):
                for k, c in enumerate((A.CAP_HI, A.CAP_ED, sh(A.CAP_ED, -14))):
                    if side == "N": px(im, i, k, c)
                    if side == "S": px(im, i, 15 - k, c)
                    if side == "W": px(im, k, i, c)
                    if side == "E": px(im, 15 - k, i, c)
        for bit, s in ((1, "N"), (4, "S"), (8, "W"), (2, "E")):
            if mask & bit: edge(s)
        if mossy:
            for _ in range(2): moss_patch(im, rnd.randint(3, 12), rnd.randint(3, 12), 3)
        return im

    # ------------------------------------------------------------ wall decorations
    def ov_shield(im):
        """Chimalli: round feather shield with turquoise rim and hanging plumes."""
        ell(im, 7.5, 6.5, 5, 5, TURQ); ell(im, 7.5, 6.5, 4, 4, A.GOLD); ell(im, 7.5, 6.5, 2.5, 2.5, A.RED)
        px(im, 7, 6, CREAM); px(im, 8, 7, CREAM)
        for x, col in ((4, JADE), (6, A.RED), (9, JADE), (11, A.RED)):
            rect(im, x, 11, x, 14, col); px(im, x, 15, sh(col, -30))
    A.ov_shield = ov_shield

    def tapestry_full():
        """Quetzal-feather banner: cream cloth with a red step-fret and green plumes at the bottom."""
        im = canvas(1, 2); im.alpha_composite(cwall(False), (0, 0)); im.alpha_composite(cwall(True), (0, 16))
        rect(im, 2, 1, 13, 2, A.GOLD_DK); px(im, 2, 1, A.GOLD); px(im, 13, 1, A.GOLD)
        rect(im, 3, 3, 12, 21, CREAM); rect(im, 3, 3, 3, 21, CREAM_DK); rect(im, 12, 3, 12, 21, CREAM_DK)
        rect(im, 3, 4, 12, 4, A.RED); rect(im, 3, 20, 12, 20, A.RED)
        for y, pat in ((6, FRET),):
            for r, row in enumerate(pat):
                for x in range(4, 12):
                    if row[(x - 4) % 8] == "X": px(im, x, y + r, A.RED_DK)
        ell(im, 7.5, 15, 2.5, 2.5, TURQ); px(im, 7, 15, A.GOLD); px(im, 8, 15, A.GOLD)
        for x in range(3, 13):                                                   # plumes
            L = 4 + (x * 7) % 4
            for k in range(L): px(im, x, 21 + k, JADE if k < L - 1 else JADE_HI if x % 2 else JADE_DK)
        return im
    A.tapestry_full = tapestry_full

    def window_full():
        """Corbel-arch niche (the Maya 'false arch') opening onto the night jungle."""
        im = canvas(1, 2); im.alpha_composite(cwall(False), (0, 0)); im.alpha_composite(cwall(True), (0, 16))
        def hw(y):
            if y < 3: return -1
            return min(5, 1 + (y - 3) // 2)                                      # stepped triangle top
        for y in range(2, 26):
            w = hw(y) + 1
            if w > 0: rect(im, 8 - w, y, 7 + w, y, A.STN_HI)
        for y in range(3, 25):
            w = hw(y)
            if w > 0: rect(im, 8 - w, y, 7 + w, y, (70 + y * 4, 40 + y * 2, 22))   # sunset sky
        for (x, y) in [(5, 18), (6, 17), (10, 19), (9, 20), (4, 21), (11, 22), (6, 22)]: px(im, x, y, (40, 26, 14))
        for (x, y) in [(7, 9), (9, 12)]: px(im, x, y, (255, 226, 150))         # sun glints
        rect(im, 1, 25, 14, 26, A.STN); rect(im, 1, 25, 14, 25, A.STN_HI); rect(im, 1, 27, 14, 27, A.STN_LO)
        moss_patch(im, 3, 25, 3)
        return im
    A.window_full = window_full

    def golem_relief_full():
        """Kukulkan, the feathered serpent: a carved head with open jaws, jade eyes and a plume crest."""
        im = canvas(4, 2)
        paste_tiles(im, [[dwall(False) for _ in range(4)], [dwall(True) for _ in range(4)]])
        S, HI, LO, DK = A.STN, A.STN_HI, A.STN_LO, A.STN_DK
        rect(im, 2, 1, 61, 27, DK); rect(im, 3, 2, 60, 26, sh(S, -10))
        for k, x in enumerate(range(6, 58, 6)):                                  # feather crest
            col = (JADE, TURQ, JADE_HI)[k % 3]
            poly(im, [(x, 10), (x + 2, 3), (x + 4, 10)], col); rect(im, x + 1, 6, x + 3, 10, col)
        rect(im, 12, 10, 51, 22, S); rect(im, 12, 10, 51, 11, HI); rect(im, 12, 22, 51, 22, LO)   # head block
        rect(im, 8, 12, 12, 20, S); rect(im, 51, 12, 55, 20, S)                  # cheek scrolls
        ell(im, 10, 16, 3, 3, LO); ell(im, 53, 16, 3, 3, LO); px(im, 10, 16, HI); px(im, 53, 16, HI)
        for ex in (20, 39):                                                      # eyes
            rect(im, ex, 12, ex + 5, 16, DK); rect(im, ex + 1, 13, ex + 4, 15, A.EYE); rect(im, ex + 2, 13, ex + 3, 13, A.EYE_HI)
            rect(im, ex - 1, 11, ex + 6, 11, A.GOLD_DK)
        rect(im, 30, 13, 33, 17, HI); rect(im, 29, 17, 34, 18, LO)              # snout
        rect(im, 16, 19, 47, 26, (20, 12, 12))                                  # open jaws
        for x in range(18, 46, 4):
            poly(im, [(x, 19), (x + 1, 22), (x + 2, 19)], CREAM)                 # upper fangs
            px(im, x + 2, 26, CREAM); px(im, x + 2, 25, CREAM)                   # lower fangs
        rect(im, 28, 23, 35, 24, A.RED)                                          # forked tongue
        px(im, 27, 25, A.RED); px(im, 36, 25, A.RED)
        for x0 in (12, 47):                                                      # jaw plates
            rect(im, x0, 22, x0 + 4, 26, S); rect(im, x0, 22, x0 + 4, 22, HI)
        for x in range(3, 61):
            if rnd.random() < 0.6:
                L = rnd.randint(1, 3)
                for k in range(L): px(im, x, 2 + k, A.MOSS if k < L - 1 else A.MOSS_DK)
        for vx in (5, 58):
            x = vx
            for y in range(3, 24):
                x = max(3, min(60, x + rnd.choice([-1, 0, 0, 1]))); px(im, x, y, A.MOSS_DK)
                if rnd.random() < 0.4: px(im, x + 1, y, A.MOSS_HI)
        return im
    A.golem_relief_full = golem_relief_full

    # ------------------------------------------------------------ floors
    orig_stone_floor = A.stone_floor
    SAND, SAND_HI, SAND_LO = (178, 150, 98), (206, 180, 124), (142, 118, 76)

    def sand_grains(im, pal, n):
        """A few loose grains blown into the joints: single pale pixels, the odd 2-pixel speck."""
        for _ in range(n):
            x, y = rnd.randint(2, 13), rnd.randint(2, 13)
            px(im, x, y, SAND if rnd.random() < 0.7 else SAND_LO)
            if rnd.random() < 0.3: px(im, x + 1, y, sh(pal["A"], 14))
        for x in range(2, 15):                                                    # sand settles in the bottom joint
            if rnd.random() < 0.18: px(im, x, 14, SAND_LO)

    def sand_drift(im):
        """Low wind-blown drift against one edge of the slab (replaces the puddle variant)."""
        cx, cy = rnd.choice([(4, 12), (11, 12), (8, 13)])
        for y in range(16):
            for x in range(16):
                d = ((x - cx) / 6.0) ** 2 + ((y - cy) / 2.2) ** 2
                if d <= 1:
                    c = SAND_HI if y < cy - 1 and d > 0.45 else SAND
                    if rnd.random() < 0.25: c = SAND_LO
                    px(im, x, y, c)
                elif d <= 1.5 and rnd.random() < 0.35: px(im, x, y, SAND_LO)

    def stone_floor(pal, par=0, var=None):
        im = orig_stone_floor(pal, par, None if var in ("stones", "puddle") else var)
        if var == "puddle": sand_drift(im)                                       # temple floor: sand, not water
        if var == "stones":                                                      # inlaid glyph slab
            glyph_block(im, 5, 5, sh(pal["A"], 6), pal["MO"], rnd.randint(0, 3))
            px(im, 7, 7, JADE)
        sand_grains(im, pal, 2 if pal is A.CAS else 3)
        return im
    A.stone_floor = stone_floor

    def carpet(kind, torn=False):
        """Woven runner: red field, turquoise and gold step chevrons, gold selvage."""
        im = stone_floor(A.CAS, 0)
        y0, y1 = {"top": (3, 15), "mid": (0, 15), "bot": (0, 12)}[kind]
        hole = set()
        if torn:
            cx, cy = rnd.randint(5, 10), rnd.randint(max(y0 + 3, 4), min(y1 - 3, 11))
            for y in range(16):
                for x in range(16):
                    if ((x - cx) / 3.5) ** 2 + ((y - cy) / 2.5) ** 2 <= 1 + rnd.random() * 0.6: hole.add((x, y))
        for y in range(y0, y1 + 1):
            for x in range(16):
                if (x, y) in hole: continue
                k = y % 8
                c = A.CARPET
                if k < 3 and STEP[k][x % 8] == "X": c = TURQ if (y // 8) % 2 == 0 else A.GOLD_DK
                elif k == 5: c = A.CARPET_DK if x % 2 else A.CARPET
                px(im, x, y, c)
        if kind == "top": rect(im, 0, 3, 15, 4, A.GOLD); rect(im, 0, 5, 15, 5, BLACK)
        if kind == "bot": rect(im, 0, 11, 15, 12, A.GOLD); rect(im, 0, 10, 15, 10, BLACK)
        for (x, y) in list(hole):
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                if (x + dx, y + dy) not in hole and y0 <= y + dy <= y1 and rnd.random() < 0.6: px(im, x + dx, y + dy, CREAM_DK)
        for _ in range(10):
            x, y = rnd.randrange(16), rnd.randint(y0, y1)
            if (x, y) not in hole: darken(im, x, y, -16)
        return im
    A.carpet = carpet

    def rug():
        """Petate mat with a woven border (3x2 on wood)."""
        im = canvas(3, 2)
        paste_tiles(im, [[A.wood_floor(alt=(c % 2 == 1)) for c in range(3)] for _ in range(2)])
        rect(im, 3, 3, 44, 28, (150, 120, 70))
        for y in range(5, 27):
            for x in range(5, 43):
                px(im, x, y, (176, 146, 92) if ((x // 2 + y // 2) % 2) else (156, 126, 78))
        band(im, STEP, 5, 42, 5, A.RED, None); band(im, STEP, 5, 42, 24, A.RED, None)
        ell(im, 23.5, 15.5, 6, 4, TURQ); ell(im, 23.5, 15.5, 3, 2, A.GOLD)
        for y in range(4, 28, 2): px(im, 2, y, CREAM); px(im, 45, y, CREAM)
        for _ in range(30): darken(im, rnd.randint(4, 43), rnd.randint(4, 27), -14)
        return im
    A.rug = rug

    def rune_circle():
        """Sun stone (3x3): ray ring, glyph ring and the sun face at the centre."""
        im = canvas(3, 3)
        paste_tiles(im, [[stone_floor(A.DUN, (r + c) % 2) for c in range(3)] for r in range(3)])
        cx = cy = 23.5
        for y in range(48):
            for x in range(48):
                d = math.hypot(x - cx, y - cy); a = math.degrees(math.atan2(y - cy, x - cx)) % 360
                if d <= 22.5:
                    c = A.STN
                    if d > 20.5: c = A.STN_DK
                    elif d > 16.5: c = A.GOLD_DK if int(a // 22.5) % 2 == 0 else A.STN_LO      # ray ring
                    elif d > 15.5: c = A.STN_DK
                    elif d > 11.5: c = A.STN_HI if int(a // 18) % 2 == 0 else A.STN             # 20 day-sign ring
                    elif d > 10.5: c = A.STN_DK
                    elif d > 7.5: c = TURQ if int((a + 45) // 90) % 2 == 0 else JADE              # four movements
                    px(im, x, y, c)
        for k in range(20):
            a = math.radians(k * 18 + 9); gx, gy = cx + math.cos(a) * 13.5, cy + math.sin(a) * 13.5
            px(im, gx, gy, A.STN_DK)
        ell(im, cx, cy, 6.5, 6.5, A.GOLD)                                        # Tonatiuh face
        rect(im, 20, 21, 21, 22, BLACK); rect(im, 26, 21, 27, 22, BLACK)
        rect(im, 23, 23, 24, 24, A.GOLD_DK); rect(im, 23, 26, 24, 29, A.RED)     # nose, tongue
        px(im, 22, 19, A.EYE); px(im, 25, 19, A.EYE)
        for _ in range(3): moss_patch(im, rnd.randint(4, 44), rnd.randint(4, 44), 4)
        return im
    A.rune_circle = rune_circle

    # ------------------------------------------------------------ columns
    def pillar_full(castle=False):
        """Feathered-serpent column: square capital, scaled shaft, serpent-head base."""
        im = canvas(1, 2)
        b, hi, lo = (A.CST, A.CST_HI, A.CST_LO) if castle else (A.STN, A.STN_HI, A.STN_LO)
        rect(im, 1, 1, 14, 4, hi); rect(im, 1, 4, 14, 4, lo); rect(im, 2, 2, 13, 2, A.GOLD_DK if castle else lo)
        rect(im, 4, 5, 11, 25, b); rect(im, 4, 5, 5, 25, hi); rect(im, 10, 5, 11, 25, lo)
        for y in range(6, 25, 3):                                                # scales
            for x in range(5, 11, 2): px(im, x + (y // 3) % 2, y, lo)
        rect(im, 4, 13, 11, 14, CREAM if castle else A.STN_DK); px(im, 7, 13, TURQ); px(im, 8, 14, TURQ)
        rect(im, 2, 26, 13, 31, b); rect(im, 2, 26, 13, 26, hi); rect(im, 2, 30, 13, 31, lo)
        rect(im, 3, 27, 5, 28, A.STN_DK); px(im, 4, 27, A.EYE)                   # serpent head (eye + fangs)
        px(im, 6, 29, CREAM); px(im, 8, 29, CREAM); px(im, 10, 29, CREAM)
        moss_top(im, 0.7, 3); moss_patch(im, 5, 29, 3); moss_patch(im, 7, 20, 2)
        outline(im, A.OL); return im
    A.pillar_full = pillar_full

    orig_big_pillar = A.big_pillar_full
    def big_pillar_full():
        """Carved stela: the original big pillar with glyph columns cut into its face."""
        im = orig_big_pillar()
        for gy in (10, 26):
            for gx in (11, 17):
                glyph_block(im, gx, gy, A.STN, A.STN_DK, gx + gy)
        rect(im, 4, 20, 27, 22, A.GOLD_DK)
        for x in range(6, 27, 4): px(im, x, 21, A.EYE)
        return im
    A.big_pillar_full = big_pillar_full

    A.dwall, A.cwall, A.cap = dwall, cwall, cap
    return A


def post(img, strong=False):
    """Recolour a finished image: cool grey/blue-grey stone -> warm limestone, purple magic -> jade/turquoise."""
    img = img.convert("RGBA")
    px = img.load()
    w, h = img.size
    cache = {}
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a == 0: continue
            key = (r, g, b)
            if key not in cache:
                hh, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
                deg = hh * 360
                out = key
                if 250 <= deg <= 320 and s >= 0.2:                               # purple glow -> turquoise
                    out = tuple(int(c * 255) for c in colorsys.hsv_to_rgb(168 / 360, min(1, s * 1.05), v))
                elif 190 <= deg < 250 and (s < (0.62 if strong else 0.4) or v < 0.16):                 # cool stone/metal -> warm
                    out = tuple(int(c * 255) for c in colorsys.hsv_to_rgb(36 / 360, s * 0.85, v * 1.04))
                cache[key] = out
            px[x, y] = cache[key] + (a,)
    return img
