"""Pixel-art trap sprites in the Ancient Dungeon style: drawn at 16 px/tile, saved 2x (32 PPU)."""
import sys, math, random
from PIL import Image, ImageDraw

OUT = sys.argv[1]
O = (20, 22, 34, 255)                                                                       # outline
I0, I1, I2, I3 = (46, 50, 66, 255), (78, 85, 106, 255), (122, 130, 152, 255), (186, 194, 212, 255)  # iron
W0, W1, W2 = (70, 42, 28, 255), (110, 70, 40, 255), (152, 102, 58, 255)                    # wood
S0, S1, S2 = (44, 48, 66, 255), (66, 72, 96, 255), (92, 100, 128, 255)                     # stone
G0, G1, G2 = (30, 52, 32, 255), (52, 86, 44, 255), (92, 128, 60, 255)                      # leaves
B0, B1 = (62, 40, 28, 255), (98, 66, 42, 255)                                              # bramble wood
R0 = (128, 38, 34, 255)                                                                    # rust / blood
HI = (236, 240, 248, 255)
T = (0, 0, 0, 0)


def canvas(w, h):
    return Image.new("RGBA", (w, h), T)


def outline(img, col=O):
    src = img.copy().load()
    p = img.load()
    W, H = img.size
    for x in range(W):
        for y in range(H):
            if src[x, y][3] == 0 and any(
                0 <= x + a < W and 0 <= y + b < H and src[x + a, y + b][3] > 0
                for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))
            ):
                p[x, y] = col
    return img


def save(img, name):
    img.resize((img.width * 2, img.height * 2), Image.NEAREST).save(f"{OUT}/{name}.png")
    print(name, img.size)


# Cool blue-grey steel for the spike trap
T0, T1, T2, T3, T4 = (30, 32, 48, 255), (64, 70, 96, 255), (104, 112, 142, 255), (152, 162, 190, 255), (210, 220, 240, 255)
ICE = (146, 184, 214, 255)
HOLE, HOLE_LIP = (18, 18, 30, 255), (58, 62, 86, 255)


# 1. Spike floor trap: five holes in the floor (dice-five pattern) and long, slender spikes rising out
#    of them. The sprite is 16x24 art px: the bottom 16 rows are the floor tile, the top 8 rows give the
#    spikes room to stand tall (the importer puts the pivot at 1/3 height = tile centre).
SH = 24
TOP = SH - 16
HOLES = [(1, TOP + 4), (9, TOP + 4), (5, TOP + 8), (1, TOP + 12), (9, TOP + 12)]   # (left x, top y) of 6x3 holes


def draw_hole(p, lx, ty):
    for x in range(lx + 1, lx + 5):
        p[x, ty] = HOLE
    for x in range(lx, lx + 6):
        p[x, ty + 1] = HOLE
    for x in range(lx + 1, lx + 5):
        p[x, ty + 2] = HOLE_LIP


def draw_spike(p, lx, ty, h):
    """Long slender spike: a 4 px collar in the hole, a 2 px shaft and a needle tip."""
    base = ty + 1
    for k in range(h):
        y = base - k
        if y < 0:
            continue
        frac = k / max(1, h - 1)
        if k == 0:
            xs, cols = [lx + 1, lx + 2, lx + 3, lx + 4], [T3, T4, T2, T1]
        elif frac < 0.7:
            xs, cols = [lx + 2, lx + 3], [T4 if frac < 0.35 else T3, T2]
        else:
            xs, cols = [lx + 2], [T4]
        for x, c in zip(xs, cols):
            p[x, y] = c
    tip_y = base - h + 1
    if 0 <= tip_y < SH:
        p[lx + 2, tip_y] = T4


for f, h in enumerate([0, 4, 8, 13]):
    im = canvas(16, SH)
    p = im.load()
    for lx, ty in HOLES:                     # back to front so lower spikes overlap upper ones
        draw_hole(p, lx, ty)
        if h:
            draw_spike(p, lx, ty, h)
    if h:
        im = outline(im, T0)
    save(im, f"spikes_{f}")


# 2. Bear trap: pale steel, a toothed ring with a round pan and a trigger bar, plus snap frames.
B0_, B1_, B2_, B3_, B4_ = (24, 40, 52, 255), (66, 98, 114, 255), (112, 152, 168, 255), (166, 202, 214, 255), (224, 242, 246, 255)
CX, CY, RX, RY = 7.5, 10.0, 6.4, 3.6          # ring ellipse (3/4 view)


def tooth_up(p, x, y, h):
    """Thin tooth: 3 px base on row y, needle apex h px above. Lit left, shaded right."""
    for dx, c in ((-1, B4_), (0, B3_), (1, B2_)):
        if 0 <= x + dx < 16 and 0 <= y < 16:
            p[x + dx, y] = c
    for k in range(1, h + 1):
        if 0 <= y - k < 16:
            p[x, y - k] = B4_ if k == h else B3_


def tooth_down(p, x, y, h):
    for dx, c in ((-1, B4_), (0, B3_), (1, B2_)):
        if 0 <= x + dx < 16 and 0 <= y < 16:
            p[x + dx, y] = c
    for k in range(1, h + 1):
        if 0 <= y + k < 16:
            p[x, y + k] = B4_ if k == h else B3_


def ellipse_px(cx, cy, rx, ry, a):
    return int(round(cx + rx * math.cos(a))), int(round(cy + ry * math.sin(a)))


def bear_base(d, p, cy=10.0, ry=3.5):
    """Base ring (thicker front rim), trigger bar to a knob, side tab."""
    d.ellipse([1.5, cy - ry, 13.5, cy + ry], outline=B2_, width=1)
    d.arc([1.5, cy - ry + 1, 13.5, cy + ry + 1], 0, 180, fill=B1_, width=1)
    d.rectangle([14, int(cy) - 1, 15, int(cy) + 1], outline=B2_)


def bear_open():
    im = canvas(16, 16)
    d = ImageDraw.Draw(im)
    p = im.load()
    bear_base(d, p)
    # jaw pivots ("dogs") on both sides and the pan with its trigger bar down to a knob
    d.line([2, 10, 4, 10], fill=B1_)
    d.line([11, 10, 13, 10], fill=B1_)
    d.line([7, 11, 7, 13], fill=B2_)
    d.line([8, 11, 8, 13], fill=B1_)
    d.ellipse([6, 13, 9, 15], fill=B3_)
    p[6, 13] = B4_
    d.ellipse([5, 8, 10, 11], fill=B3_)
    d.ellipse([6, 9, 9, 10], fill=B2_)
    p[6, 8] = B4_
    # teeth: tall ones on the back jaw, short ones on the front jaw, with gaps between them
    for deg in (200, 236, 270, 304, 340):
        x, y = ellipse_px(7.5, 10, 6, 3.5, math.radians(deg))
        tooth_up(p, x, y, 3)
    for deg in (35, 75, 105, 145):
        x, y = ellipse_px(7.5, 10, 6, 3.5, math.radians(deg))
        tooth_up(p, x, y, 2)
    return outline(im, B0_)


def bear_jaws(raise_):
    """Jaws swinging up. raise_=0.5 half way, 1.0 snapped shut into an arch."""
    im = canvas(16, 16)
    d = ImageDraw.Draw(im)
    p = im.load()
    bear_base(d, p, cy=11.5, ry=2.5)
    d.ellipse([6, 10, 9, 12], fill=B3_)                       # pan, now low under the jaws
    if raise_ < 1.0:
        # back jaw (taller arch, teeth hanging toward the front) and front jaw (lower arch, teeth up)
        d.arc([1.5, 5.5, 13.5, 17.5], 180, 360, fill=B2_, width=1)
        d.arc([2.5, 8.5, 12.5, 14.5], 180, 360, fill=B3_, width=1)
        for deg in (205, 240, 270, 300, 335):
            x, y = ellipse_px(7.5, 11.5, 6, 6, math.radians(deg))
            tooth_down(p, x, y, 2)
        for deg in (222, 255, 285, 318):
            x, y = ellipse_px(7.5, 11.5, 5, 3, math.radians(deg))
            tooth_up(p, x, y, 2)
    else:
        # snapped shut: one arch, two rims, interlocking teeth zigzag along its middle
        d.arc([1.5, 3.5, 13.5, 19.5], 180, 360, fill=B2_, width=1)
        d.arc([2.5, 5.5, 12.5, 17.5], 180, 360, fill=B3_, width=1)
        for i in range(1, 14):
            a = math.pi + i * math.pi / 14
            x, y = ellipse_px(7.5, 11.5, 5.5, 7, a)
            p[x, y] = B4_ if i % 2 else B0_
        p[4, 7] = R0
        p[11, 6] = R0
        p[11, 7] = R0
    return outline(im, B0_)


save(bear_open(), "beartrap_open")
save(bear_jaws(0.5), "beartrap_half")
save(bear_jaws(1.0), "beartrap_closed")

# 3. Crossbow tower: tall stone tower with a wooden fighting platform, head (points right), bolt
TW, TH = 18, 36
im = canvas(TW, TH)
d = ImageDraw.Draw(im)
# footing (wider bottom course)
d.rectangle([1, 30, 16, 35], fill=S1)
d.line([1, 30, 16, 30], fill=S2)
d.line([1, 35, 16, 35], fill=S0)
for x in (5, 10, 14):
    d.line([x, 31, x, 34], fill=S0)
# shaft of the tower
d.rectangle([3, 12, 14, 29], fill=S1)
d.rectangle([3, 12, 4, 29], fill=S2)            # lit left edge
d.rectangle([13, 12, 14, 29], fill=S0)          # shaded right edge
for y in (16, 20, 24, 28):
    d.line([3, y, 14, y], fill=S0)
for i, y in enumerate((12, 16, 20, 24)):
    off = 6 if i % 2 == 0 else 9
    d.line([off, y + 1, off, y + 3], fill=S0)
    d.line([off + 5 if off + 5 < 14 else off - 4, y + 1, off + 5 if off + 5 < 14 else off - 4, y + 3], fill=S0)
# arrow slit with a faint glow inside
d.rectangle([8, 18, 9, 23], fill=O)
im.putpixel((8, 21), (90, 60, 40, 255))
# iron band
d.rectangle([3, 25, 14, 26], fill=I1)
d.line([3, 25, 14, 25], fill=I2)
for x in (5, 9, 12):
    im.putpixel((x, 25), I3)
# moss at the foot
for x, y in ((3, 29), (4, 28), (13, 29), (7, 30), (12, 30)):
    im.putpixel((x, y), G1)
im.putpixel((4, 29), G2)
# wooden platform with braces and railing
d.polygon([(3, 12), (0, 9), (2, 9), (5, 12)], fill=W0)          # left brace
d.polygon([(14, 12), (17, 9), (15, 9), (12, 12)], fill=W0)      # right brace
d.rectangle([0, 7, 17, 9], fill=W1)
d.line([0, 7, 17, 7], fill=W2)
d.line([0, 9, 17, 9], fill=W0)
for x in (1, 6, 11, 16):
    d.line([x, 7, x, 9], fill=W0)
for x in (0, 17):                                                 # railing posts
    d.line([x, 3, x, 7], fill=W1)
d.line([0, 4, 3, 4], fill=W2)
d.line([14, 4, 17, 4], fill=W2)
# quiver of bolts on the platform
d.rectangle([13, 3, 15, 6], fill=W0)
for x in (13, 14, 15):
    im.putpixel((x, 2), I3)
im.putpixel((14, 1), G2)
# swivel mount
d.rectangle([7, 4, 10, 7], fill=I1)
d.line([7, 4, 10, 4], fill=I2)
im.putpixel((8, 5), I3)
save(outline(im), "crossbow_base")

im = canvas(20, 18)
d = ImageDraw.Draw(im)
cy = 9
d.rectangle([2, cy - 1, 15, cy + 1], fill=W1)      # stock
d.line([2, cy - 1, 15, cy - 1], fill=W2)
d.rectangle([0, cy - 2, 3, cy + 2], fill=W0)       # butt
d.rectangle([5, cy + 1, 6, cy + 4], fill=W0)       # grip / trigger
im.putpixel((6, cy + 2), I2)
d.rectangle([10, cy - 2, 12, cy + 2], fill=I1)     # metal bow mount
im.putpixel((11, cy - 1), I3)
d.arc([9, 0, 19, 17], 270, 90, fill=I2)            # steel prod (bow)
d.arc([10, 0, 19, 17], 270, 90, fill=I1)
im.putpixel((14, 0), I3)
im.putpixel((14, 17), I3)
d.line([14, 1, 6, cy - 1], fill=(214, 208, 192, 255))   # string
d.line([6, cy + 1, 14, 16], fill=(214, 208, 192, 255))
d.line([6, cy, 18, cy], fill=I3)                   # loaded bolt
im.putpixel((19, cy), HI)
im.putpixel((7, cy - 1), G2)
im.putpixel((7, cy + 1), G2)
save(outline(im), "crossbow_head")

im = canvas(9, 3)
d = ImageDraw.Draw(im)
d.line([0, 1, 6, 1], fill=W2)
im.putpixel((7, 1), I3)
im.putpixel((8, 1), HI)
im.putpixel((0, 0), G2)
im.putpixel((0, 2), G2)
save(im, "crossbow_bolt")

# 4. Spinning double axe: post + arm (arm rotates around its centre)
im = canvas(10, 12)
d = ImageDraw.Draw(im)
d.ellipse([0, 6, 9, 11], fill=S1)
d.ellipse([1, 6, 8, 9], fill=S2)
d.rectangle([3, 1, 6, 8], fill=I1)
d.rectangle([3, 1, 4, 8], fill=I2)
d.ellipse([2, 0, 7, 4], fill=I2)
im.putpixel((4, 1), I3)
save(outline(im), "axe_post")

AW, AH = 48, 16   # 3 tiles long, 1 tile wide at 32 PPU (art is drawn at 16 px/tile)
im = canvas(AW, AH)
d = ImageDraw.Draw(im)
cy = AH // 2
# slim 2 px haft: warm orange-brown wood with darker bands
HW0, HW1, HW2 = (104, 58, 26, 255), (164, 100, 44, 255), (206, 142, 72, 255)
d.line([8, cy - 1, AW - 9, cy - 1], fill=HW2)
d.line([8, cy, AW - 9, cy], fill=HW1)
for x in list(range(11, AW // 2 - 2, 4)) + list(range(AW // 2 + 3, AW - 10, 4)):
    p_ = im.load()
    p_[x, cy] = HW0
LEDGE = (214, 222, 236, 255)
BL0, BL1, BL2 = (70, 76, 98, 255), (112, 120, 144, 255), (156, 164, 186, 255)   # blade steel


def battle_head(xe, side):
    """Slim double-bit battle-axe head: two crescent blades with sharp horns, steel socket, short spike."""
    def bez(p0, c, p1, n=14):
        return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t * t * p1[0],
                 (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t * t * p1[1]) for t in (i / n for i in range(n + 1))]

    for sy in (-1, 1):
        o = 0 if sy < 0 else -1                     # haft rows are cy-1 and cy; mirror around their middle
        neck_l, neck_r = (xe - 1, cy + o + sy * 2), (xe + 1, cy + o + sy * 2)
        horn_l, horn_r = (xe - 5, cy + o + sy * 3), (xe + 5, cy + o + sy * 3)
        inner_l = bez(neck_l, (xe - 1, cy + o + sy * 5), horn_l)
        edge = bez(horn_l, (xe, cy + o + sy * 9), horn_r, 14)
        inner_r = bez(horn_r, (xe + 1, cy + o + sy * 5), neck_r)
        d.polygon(inner_l + edge[1:] + inner_r[1:], fill=BL1)
        for k in range(2, 5):                       # thin darker spine for depth
            im.putpixel((xe, cy + o + sy * k), BL0)
        for i, (x, y) in enumerate(edge):
            if 1 <= i <= len(edge) - 2:
                im.putpixel((int(round(x)), int(round(y - sy * 1))), BL2)
            if 2 <= i <= len(edge) - 3:
                im.putpixel((int(round(x)), int(round(y))), LEDGE)
        for hx, hy in (horn_l, horn_r):
            im.putpixel((int(hx), int(hy)), HI)
        im.putpixel((xe - 2 * side, cy + o + sy * 5), R0)
    # socket collar
    d.rectangle([xe - 1, cy - 2, xe + 1, cy + 1], fill=BL0)
    im.putpixel((xe, cy - 2), BL2)
    # short spike past the head
    tip = xe + side * 2
    im.putpixel((tip, cy - 1), BL1)
    im.putpixel((tip, cy), BL1)
    im.putpixel((tip + side, cy - 1), BL2)
    im.putpixel((tip + side * 2, cy - 1), BL2)


battle_head(8, -1)
battle_head(AW - 9, 1)
# hub that sits on the post
d.rectangle([AW // 2 - 2, cy - 2, AW // 2 + 1, cy + 1], fill=I2)
d.rectangle([AW // 2 - 1, cy - 1, AW // 2, cy], fill=I1)
im.putpixel((AW // 2 - 2, cy - 2), I3)
save(outline(im), "axe_arm")

# 5. Upright saw blade (3 spin frames): a circular blade standing in the rail slot like a sawmill
#    blade; only the upper part shows above the floor. Pivot = bottom centre (the slot line).
def saw(frame):
    W_, H_ = 18, 13
    im = canvas(W_, H_)
    p = im.load()
    cx, cy = 8.5, 12.0                     # blade centre sits on the slot line
    R = 8.6
    for x in range(W_):
        for y in range(H_):
            r = math.hypot(x - cx, y - cy)
            a = math.atan2(y - cy, x - cx) + frame * (math.pi / 12)
            tooth = (a * 14 / (2 * math.pi)) % 1.0 < 0.45
            if r <= R - 1.4 or (R - 1.6 < r <= R + 0.6 and tooth):
                if r > R - 1.0:
                    p[x, y] = HI if tooth else I3
                elif r > R - 2.6:
                    p[x, y] = I3
                else:
                    p[x, y] = I2
    d = ImageDraw.Draw(im)
    # motion streaks across the disc (rotate with the frame)
    for k in range(3):
        ang = -math.pi / 2 + (k - 1) * 0.9 + frame * (math.pi / 12) * 2
        x1, y1 = cx + math.cos(ang) * 3, cy + math.sin(ang) * 3
        x2, y2 = cx + math.cos(ang) * 6, cy + math.sin(ang) * 6
        if y1 < H_ and y2 < H_:
            d.line([x1, y1, x2, y2], fill=I1)
    d.ellipse([cx - 2.2, cy - 2.2, cx + 2.2, cy + 2.2], fill=I0)   # arbor nut
    p[int(cx), int(cy) - 1] = I3
    im = outline(im)
    # cut the outline off at the slot line so the blade looks sunk into the rail
    for x in range(W_):
        p2 = im.load()
        if p2[x, H_ - 1][3]:
            p2[x, H_ - 1] = (*I1[:3], 255) if 3 <= x <= W_ - 4 else p2[x, H_ - 1]
    return im


for i in range(3):
    save(saw(i), f"saw_{i}")

im = canvas(16, 16)
d = ImageDraw.Draw(im)
d.rectangle([0, 5, 15, 10], fill=I0)
d.line([0, 5, 15, 5], fill=I1)
d.line([0, 10, 15, 10], fill=I1)
d.rectangle([0, 7, 15, 8], fill=O)
for x in (2, 13):
    im.putpixel((x, 6), I3)
    im.putpixel((x, 9), I3)
save(im, "saw_rail")


# 6. Living bramble: a dark seed-pod core with glowing eyes and a jagged mouth, wrapped in thorny vines.
#    Sprites are 24x24 art px: the creature sits in the middle 16x16 (the tile), the 4 px margin gives
#    its vine arms room to reach out when it grabs something.
#      bramble_0            lurking (eyes half shut)
#      bramble_1            angry (eyes wide, mouth open, tendrils raised)
#      bramble_open_1/2     arms reaching out
#      bramble_hold_0/1     arms hooked and squeezing (looped while holding a victim)
#    vine_wrap_0..2: thorny vines coiling up a victim's legs (16x16 overlay).
V0, V1, V2, V3 = (16, 32, 16, 255), (30, 62, 28, 255), (52, 98, 40, 255), (88, 138, 58, 255)
LEAF, LEAF_HI = (40, 84, 36, 255), (74, 124, 52, 255)
CORE, CORE_MID, CORE_RIM = (10, 6, 10, 255), (26, 12, 16, 255), (58, 18, 18, 255)
EYE, EYE_HOT = (206, 62, 36, 255), (255, 156, 96, 255)
MOUTH, TOOTH = (96, 20, 18, 255), (196, 184, 150, 255)
THORN_R, THORN_TIP = (176, 64, 36, 255), (226, 112, 64, 255)
ROOT = (52, 34, 24, 255)
VOUT = (8, 12, 8, 255)
BW = 24                                # bramble canvas
PAD = (BW - 16) // 2                   # tile offset inside the canvas
SC, OX, OY = 0.8, 8.0, 9.5             # shrink the creature toward the tile centre


def shrink(x, y):
    return OX + (x - OX) * SC + PAD, OY + (y - OY) * SC + PAD


def bez3(p0, p1, p2, p3, n=30, scale=True):
    if scale:
        p0, p1, p2, p3 = shrink(*p0), shrink(*p1), shrink(*p2), shrink(*p3)
    out = []
    for i in range(n + 1):
        t = i / n
        a, b, c, d_ = (1 - t) ** 3, 3 * (1 - t) ** 2 * t, 3 * (1 - t) * t * t, t ** 3
        out.append((a * p0[0] + b * p1[0] + c * p2[0] + d_ * p3[0], a * p0[1] + b * p1[1] + c * p2[1] + d_ * p3[1]))
    return out


def vine(p, size, pts, col, hi, thorn_every=0, thorns=None, leaves=None, leaf_every=0):
    """1 px vine with bark texture; optional lit pixel above, thorns and leaves along it."""
    seen = []
    for (x, y) in pts:
        xi, yi = int(round(x)), int(round(y))
        if not (0 <= xi < size and 0 <= yi < size) or (xi, yi) in seen:
            continue
        seen.append((xi, yi))
        p[xi, yi] = col if len(seen) % 4 else V0
        if hi is not None and 0 <= yi - 1 < size and p[xi, yi - 1][3] == 0 and len(seen) % 3:
            p[xi, yi - 1] = hi
    if thorn_every and thorns is not None:
        thorns.extend(seen[thorn_every // 2::thorn_every])
    if leaf_every and leaves is not None:
        leaves.extend(seen[leaf_every // 2::leaf_every])
    return seen


def decorate(p, size, thorns, leaves):
    for (x, y) in leaves:
        for (dx, dy), c in (((1, -1), LEAF), ((2, -1), LEAF_HI), ((-1, -1), LEAF)):
            q = (x + dx, y + dy)
            if 0 <= q[0] < size and 0 <= q[1] < size and p[q][3] == 0:
                p[q] = c
                break
    for (x, y) in thorns:
        for dx, dy in ((0, -1), (1, -1), (-1, -1), (-1, 0), (1, 0)):
            q = (x + dx, y + dy)
            if 0 <= q[0] < size and 0 <= q[1] < size and p[q][3] == 0:
                p[q] = THORN_TIP if (x + y) % 2 else THORN_R
                break


def living_bramble(angry, reach=0.0, curl=0.0):
    """reach 0..1: vine arms stretch out sideways and tendrils rise; curl 0..1: arm tips hook inward to hold."""
    im = canvas(BW, BW)
    d = ImageDraw.Draw(im)
    p = im.load()
    lift = (1.5 if angry else 0) + 3 * reach
    thorns, leaves = [], []
    q = lambda x, y: (x + PAD, y + PAD)        # tile-space pixel -> canvas pixel
    # roots gripping the floor
    for pts in (bez3((5, 14), (3, 15), (1, 16), (0, 16)), bez3((11, 14), (13, 15), (15, 16), (16, 16)),
                bez3((8, 14), (8, 15), (7, 16), (6, 16))):
        vine(p, BW, pts, ROOT, None)
    # back tendrils rising above the core; they fan out further as it reaches
    spread = 2.5 * reach
    for pts in (
        bez3((4, 8), (1 - spread, 4 - lift), (0 - spread, 1 - lift), (3 - spread, 0 - lift)),
        bez3((7, 7), (5, 3 - lift), (7, 0 - lift), (9, 1 - lift)),
        bez3((11, 8), (14 + spread, 4 - lift), (16 + spread, 2 - lift), (14 + spread, 0 - lift)),
        bez3((9, 7), (10, 3 - lift), (13 + spread * 0.5, 2 - lift), (12 + spread * 0.5, 0 - lift)),
    ):
        vine(p, BW, pts, V2, None, 3, thorns, leaves, 7)
    # grabbing arms reaching out of both sides, ending in hooks that curl inward to hold
    if reach > 0:
        for side in (-1, 1):
            sx = 2 if side < 0 else 14
            ex = sx + side * (10.5 * reach)                 # how far the arm reaches (tile px, beyond the tile edge)
            ey = 9 - 2 * reach
            hook = (ex - side * 3 * curl, ey + 3 * curl)  # tip bends back toward the trap and down
            arm = bez3((sx, 11), (sx + side * 3 * reach, 6 - reach), (ex, ey - 2), hook, n=40)
            vine(p, BW, arm, V3, None, 4, thorns, leaves, 9)
    # the core
    x0, y0 = shrink(3, 6)
    x1, y1 = shrink(13, 15)
    d.ellipse([x0, y0, x1, y1], fill=CORE)
    d.ellipse([x0 + 1.5, y0 + 1, x1 - 3, y1 - 3], fill=CORE_MID)
    d.arc([x0, y0, x1, y1], 25, 155, fill=CORE_RIM)
    # face
    if angry:
        for x, y in ((5, 9), (6, 9), (6, 10), (7, 10), (5, 10), (10, 9), (9, 9), (9, 10), (8, 10), (10, 10)):
            p[q(x, y)] = EYE
        p[q(6, 10)], p[q(9, 10)] = EYE_HOT, EYE_HOT
        for x in range(5, 11):
            p[q(x, 12)] = MOUTH
        for x in (5, 7, 9):
            p[q(x, 12)] = TOOTH
        for x in (6, 8, 10):
            if p[q(x, 13)] in (CORE, CORE_MID):
                p[q(x, 13)] = TOOTH
    else:
        for x, y in ((5, 10), (6, 10), (7, 11), (10, 10), (9, 10), (8, 11)):
            p[q(x, y)] = EYE
        p[q(6, 10)], p[q(9, 10)] = EYE_HOT, EYE_HOT
        for i, x in enumerate(range(5, 11)):
            p[q(x, 12 + (i % 2))] = MOUTH
    # front vines wrapping round the core
    for pts in (
        bez3((1, 12), (4, 8), (9, 16), (15, 11)),
        bez3((2, 9), (0, 13), (5, 17), (8, 14)),
        bez3((14, 9), (16, 13), (11, 17), (8, 15)),
        bez3((3, 15), (6, 13), (10, 17), (13, 15)),
    ):
        vine(p, BW, pts, V2, V3, 4, thorns, leaves, 6)
    for pts in (bez3((2, 7), (0, 9), (0, 11), (2, 13)), bez3((14, 7), (16, 9), (16, 11), (14, 13))):
        vine(p, BW, pts, V1, V2, 5, thorns)
    decorate(p, BW, thorns, leaves)
    return outline(im, VOUT)


save(living_bramble(False), "bramble_0")
save(living_bramble(True), "bramble_1")
save(living_bramble(True, 0.5, 0.0), "bramble_open_1")
save(living_bramble(True, 1.0, 0.3), "bramble_open_2")
save(living_bramble(True, 1.0, 1.0), "bramble_hold_0")
save(living_bramble(True, 0.85, 1.3), "bramble_hold_1")


# Thorny vines coiling up a caught enemy's legs (overlay parented to the victim, pivot = centre).
def vine_wrap(h):
    """h = how many rows (from the bottom) the coils have climbed."""
    S = 16
    im = canvas(S, S)
    p = im.load()
    thorns, leaves = [], []
    for phase, col in ((math.pi, V1), (0.0, V3)):                     # back strand first, then front
        pts = []
        for i in range(0, 80):
            y = 15 - i * h / 80
            x = 8 + 3.6 * math.sin(y * 0.95 + phase)
            pts.append((x, y))
        vine(p, S, pts, col, None, 5, thorns, leaves, 14)
    # a low coil gripping the ground round the feet
    ring = [(8 + 5 * math.cos(a / 10), 15 + 0.8 * math.sin(a / 10)) for a in range(0, 63)]
    vine(p, S, ring, V2, None, 7, thorns)
    decorate(p, S, thorns, leaves)
    return outline(im, VOUT)


for i, h in enumerate((4, 7, 10)):
    save(vine_wrap(h), f"vine_wrap_{i}")

# placement cursor
im = canvas(16, 16)
d = ImageDraw.Draw(im)
d.rectangle([0, 0, 15, 15], outline=(255, 255, 255, 170))
for x, y in [(0, 0), (15, 0), (0, 15), (15, 15), (1, 0), (0, 1), (14, 0), (15, 1), (0, 14), (1, 15), (15, 14), (14, 15)]:
    im.putpixel((x, y), (255, 255, 255, 255))
save(im, "place_cursor")

# 1x1 white pixel for health bars
Image.new("RGBA", (2, 2), (255, 255, 255, 255)).save(f"{OUT}/white.png")

# preview sheet
names = ["spikes_0", "spikes_3", "beartrap_open", "beartrap_half", "beartrap_closed", "crossbow_base",
         "crossbow_head", "crossbow_bolt", "axe_post", "axe_arm", "saw_0", "saw_1", "saw_2", "saw_rail", "bramble_0", "bramble_1"]
ims = [Image.open(f"{OUT}/{n}.png") for n in names]
PW = sum(i.width + 8 for i in ims)
PH = max(i.height for i in ims) + 8
prev = Image.new("RGBA", (PW, PH), (40, 44, 60, 255))
x = 4
for i in ims:
    prev.paste(i, (x, PH - 4 - i.height), i)
    x += i.width + 8
prev.resize((PW * 2, PH * 2), Image.NEAREST).save(sys.argv[2])
