"""Draws the Setting Dojo pictures: one small animated pixel scene per graphics setting, low and high.

Every scene plays in Sensei's dojo at sunset, in the muted vaporwave colors of the program.
A crane flies through the sky from left to right, cherry blossoms fall from the tree and koi swim
in the pond. The movement shows what a setting does (motion blur, frame generation, tearing, ...).
The pictures only show the idea of a setting. They use no game art. Run from the repo root:

    python assets/make_dojo.py              all scenes
    python assets/make_dojo.py --preview    also writes assets/dojo-preview/<scene>.gif (not used by the program)

Output: assets/dojo/<scene>-low.png and assets/dojo/<scene>-high.png. Each file is a sheet of
FRAMES frames (COLS per row) of W x H game pixels. The program plays them at FPS frames per second
in a loop, and shows frame STILL when Windows animations are off. Keep these numbers the same as
DojoDialog.xaml.cs.
"""
from __future__ import annotations

import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

HERE = Path(__file__).resolve().parent
OUT = HERE / "dojo"
W, H = 160, 96          # one frame in game pixels (the program scales it up with sharp pixels)
FRAMES, COLS, FPS = 72, 8, 12
STILL = 24              # the frame with the crane in the middle of the sky
HORIZON = 58
FLOOR = 80              # where petals land

# Muted vaporwave, the same family as the program colors (App.xaml).
SKY_TOP, SKY_MID, SKY_LOW = (32, 24, 58), (92, 62, 124), (217, 140, 179)
SUN_TOP, SUN_LOW = (233, 184, 114), (224, 120, 140)
MOUNT_FAR, MOUNT_NEAR = (120, 92, 160), (78, 62, 118)
GROUND, GROUND_DARK, GROUND_LIGHT = (46, 72, 84), (36, 56, 68), (62, 96, 104)
GRID = (142, 207, 201)
PATH, PATH_LINE = (120, 108, 140), (92, 82, 112)
WOOD, WOOD_LINE, WALL = (120, 74, 70), (92, 54, 56), (237, 231, 246)
ROOF, ROOF_LINE, ROOF_EDGE = (155, 127, 209), (118, 94, 170), (217, 140, 179)
LANTERN, LANTERN_OFF = (233, 184, 114), (190, 170, 150)
TRUNK, BLOSSOM, BLOSSOM_DARK, BLOSSOM_LIGHT = (84, 58, 70), (217, 140, 179), (176, 104, 150), (240, 190, 214)
POND, POND_DARK, KOI, KOI_WHITE = (98, 150, 170), (70, 116, 140), (233, 150, 100), (240, 236, 246)
CRANE, CRANE_GREY, CRANE_BLACK, CRANE_RED, CRANE_LEG = (244, 240, 248), (196, 190, 212), (30, 24, 40), (224, 72, 90), (60, 52, 70)
SHADOW = (14, 10, 26)
INK, MUTED, PANEL = (237, 231, 246), (161, 151, 184), (26, 20, 38)
GOOD, BAD, WARN = (142, 209, 168), (224, 120, 140), (233, 184, 114)


# ---------- A tiny 3 x 5 pixel font for the picture labels ----------

FONT = {
    "A": "010101111101101", "B": "110101110101110", "C": "011100100100011", "D": "110101101101110",
    "E": "111100110100111", "F": "111100110100100", "G": "011100101101011", "H": "101101111101101",
    "I": "111010010010111", "K": "101101110101101", "L": "100100100100111", "M": "101111111101101",
    "N": "110101101101101", "O": "010101101101010", "P": "110101110100100", "R": "110101110101101",
    "S": "011100010001110", "T": "111010010010010", "U": "101101101101111", "V": "101101101101010",
    "W": "101101111111101", "X": "101101010101101", "Y": "101101010010010", "0": "111101101101111",
    "1": "010110010010111", "2": "110001010100111", "3": "110001010001110", "4": "101101111001001",
    "5": "111100110001110", "6": "011100111101111", "7": "111001010010010", "8": "111101111101111",
    "9": "111101111001110", "+": "000010111010000", ",": "000000000010100", " ": "000000000000000",
}


def text(img: Image.Image, x: int, y: int, words: str, color=INK) -> None:
    d = ImageDraw.Draw(img)
    for n, ch in enumerate(words.upper()):
        for i, bit in enumerate(FONT.get(ch, FONT[" "])):
            if bit == "1":
                d.point((x + n * 4 + i % 3, y + i // 3), fill=color)


def tag(img: Image.Image, words: str, color=INK, x: int = 2, y: int = 2) -> Image.Image:
    """A small label, top left by default."""
    ImageDraw.Draw(img).rectangle([x, y, x + len(words) * 4 + 3, y + 8], fill=PANEL)
    text(img, x + 2, y + 2, words, color)
    return img


# ---------- The still parts of the dojo ----------

def sky(img: Image.Image) -> None:
    d = ImageDraw.Draw(img)
    for y in range(HORIZON):
        t = y / HORIZON
        a, b, u = (SKY_TOP, SKY_MID, t * 2) if t < 0.5 else (SKY_MID, SKY_LOW, t * 2 - 1)
        d.line([(0, y), (W, y)], fill=tuple(int(p + (q - p) * u) for p, q in zip(a, b)))
    rnd = random.Random(2)
    for _ in range(18):
        d.point((rnd.randrange(W), rnd.randrange(16)), fill=(200, 190, 230))


def sun(img: Image.Image, glow: bool = False) -> None:
    """The striped retro sun of the vaporwave look."""
    cx, cy, r = 112, 44, 15
    if glow:
        halo = Image.new("RGBA", img.size, (0, 0, 0, 0))
        ImageDraw.Draw(halo).ellipse([cx - r - 8, cy - r - 8, cx + r + 8, cy + r + 8], fill=SUN_TOP + (90,))
        img.alpha_composite(halo.filter(ImageFilter.GaussianBlur(4)))
    d = ImageDraw.Draw(img)
    for y in range(cy - r, cy + r + 1):
        if y > cy + 3 and (y - cy) % 4 in (0, 1):
            continue    # the stripes in the lower half
        dx = int((r * r - (y - cy) ** 2) ** 0.5)
        t = (y - cy + r) / (2 * r)
        d.line([(cx - dx, y), (cx + dx, y)], fill=tuple(int(p + (q - p) * t) for p, q in zip(SUN_TOP, SUN_LOW)))


def mountains(img: Image.Image, far: bool = True) -> None:
    d = ImageDraw.Draw(img)
    if far:
        d.polygon([(40, HORIZON), (70, 36), (96, HORIZON)], fill=MOUNT_FAR)
        d.polygon([(122, HORIZON), (146, 40), (170, HORIZON)], fill=MOUNT_FAR)
        d.polygon([(66, 39), (70, 36), (74, 39), (70, 40)], fill=(230, 220, 240))
        for x0, x1 in ((90, 91), (97, 98)):                       # a small gate far away
            d.rectangle([x0, 49, x1, 57], fill=(200, 96, 120))
        d.line([(88, 49), (100, 49)], fill=(200, 96, 120))
        d.line([(89, 51), (99, 51)], fill=(200, 96, 120))
    d.polygon([(60, HORIZON), (84, 44), (110, HORIZON)], fill=MOUNT_NEAR)
    d.polygon([(130, HORIZON), (150, 48), (172, HORIZON)], fill=MOUNT_NEAR)


def ground(img: Image.Image, detailed: bool, grid: bool, sharp_far: bool) -> None:
    d = ImageDraw.Draw(img)
    d.rectangle([0, HORIZON, W, H], fill=GROUND)
    if detailed:
        rnd = random.Random(1)
        for _ in range(260):
            d.point((rnd.randrange(W), rnd.randrange(HORIZON + 1, H)), fill=rnd.choice([GROUND_DARK, GROUND_LIGHT]))
    if grid:
        layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
        g = ImageDraw.Draw(layer)
        for i in range(-12, 13):
            g.line([(80 + i * 3, HORIZON), (80 + i * 26, H)], fill=GRID + (70,))
        y, step = HORIZON + 1.0, 1.2
        while y < H:
            g.line([(0, int(y)), (W, int(y))], fill=GRID + (70,))
            y += step
            step *= 1.45
        if not sharp_far:
            layer.paste(layer.crop((0, HORIZON, W, HORIZON + 18)).filter(ImageFilter.GaussianBlur(1.6)), (0, HORIZON))
        img.alpha_composite(layer)


def stone_path(img: Image.Image, detailed: bool) -> None:
    d = ImageDraw.Draw(img)
    d.polygon([(22, 76), (34, 76), (64, H), (34, H)], fill=PATH)
    if detailed:
        for y in range(78, H, 4):
            t = (y - 76) / 20
            x0, x1 = 22 + 12 * t, 34 + 30 * t
            d.line([(x0, y), (x1, y)], fill=PATH_LINE)
            for x in range(int(x0) + (y // 4 % 2) * 3, int(x1), 6):
                d.line([(x, y), (x, y + 3)], fill=PATH_LINE)


def dojo(img: Image.Image, detailed: bool, smooth: bool, lit: bool) -> None:
    """Sensei's dojo: a two-roof pagoda on the left."""
    d = ImageDraw.Draw(img)
    window = LANTERN if lit else LANTERN_OFF
    d.rectangle([6, 56, 50, 76], fill=WALL)
    d.rectangle([4, 74, 52, 77], fill=WOOD)
    for x in (6, 18, 38, 50):
        d.rectangle([x - 1, 56, x, 76], fill=WOOD)
    d.rectangle([22, 62, 34, 76], fill=WOOD)
    d.rectangle([10, 60, 15, 68], fill=window)
    d.rectangle([41, 60, 46, 68], fill=window)
    d.rectangle([12, 40, 44, 50], fill=WALL)
    d.rectangle([24, 42, 32, 48], fill=window)
    if detailed:
        for x in range(8, 50, 3):
            if not 22 <= x <= 34:
                d.line([(x, 70), (x, 73)], fill=(214, 204, 228))
        for x in range(23, 34, 3):
            d.line([(x, 63), (x, 75)], fill=WOOD_LINE)
        for x0 in (10, 41):
            d.line([(x0, 64), (x0 + 5, 64)], fill=WOOD)
            d.line([(x0 + 2, 60), (x0 + 2, 68)], fill=WOOD)

    def roof(x0, x1, y_top, y_eave):
        pts = [(x0 - 4, y_eave + 1), (x0 + 2, y_eave - 2), ((x0 + x1) // 2, y_top),
               (x1 - 2, y_eave - 2), (x1 + 4, y_eave + 1), (x1, y_eave + 2), (x0, y_eave + 2)]
        if smooth:     # drawn 8 times bigger, then made small: soft edges like anti-aliasing
            k = 8
            big_roof = Image.new("RGBA", (W * k, H * k), (0, 0, 0, 0))
            ImageDraw.Draw(big_roof).polygon([(x * k, y * k) for x, y in pts], fill=ROOF + (255,))
            img.alpha_composite(big_roof.resize(img.size, Image.LANCZOS))
        else:
            ImageDraw.Draw(img).polygon(pts, fill=ROOF)
        dd = ImageDraw.Draw(img)
        if detailed:
            for x in range(x0 + 2, x1 - 1, 3):
                dd.line([(x, y_eave - 2), (x, y_eave + 1)], fill=ROOF_LINE)
        dd.line([(x0, y_eave + 2), (x1, y_eave + 2)], fill=ROOF_EDGE)

    roof(2, 54, 46, 54)
    roof(8, 48, 30, 38)
    d.line([(28, 25), (28, 30)], fill=ROOF_EDGE)


def blossom_tree(img: Image.Image, detailed: bool, full: bool) -> None:
    d = ImageDraw.Draw(img)
    d.polygon([(141, 80), (147, 80), (146, 58), (142, 58)], fill=TRUNK)
    d.line([(144, 62), (132, 52)], fill=TRUNK, width=2)
    d.line([(145, 60), (154, 50)], fill=TRUNK, width=2)
    blobs = [(126, 40, 146, 56), (140, 36, 160, 54), (132, 30, 152, 46)]
    if full:
        blobs += [(120, 46, 134, 58), (150, 44, 162, 58), (124, 32, 138, 44)]
    for b in blobs:
        d.ellipse(b, fill=BLOSSOM)
    if detailed:
        rnd = random.Random(9)
        for _ in range(110 if full else 40):
            x, y = rnd.randrange(121, 160), rnd.randrange(31, 58)
            if img.getpixel((x, y))[:3] == BLOSSOM:
                d.point((x, y), fill=rnd.choice([BLOSSOM_DARK, BLOSSOM_LIGHT]))


def ground_petals(img: Image.Image, amount: int) -> None:
    """Petals that already lie on the ground under the tree."""
    d = ImageDraw.Draw(img)
    rnd = random.Random(12)
    for _ in range(amount):
        x, y = rnd.randrange(96, 160), rnd.randrange(76, 84)
        d.point((x, y), fill=rnd.choice([BLOSSOM, BLOSSOM_LIGHT]))


def pond(img: Image.Image) -> None:
    d = ImageDraw.Draw(img)
    d.ellipse([108, 82, 158, 96], fill=POND_DARK)
    d.ellipse([110, 83, 156, 95], fill=POND)


def soft_layer(img: Image.Image, draw, soft: bool, blur: float = 0.9) -> None:
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    draw(ImageDraw.Draw(layer))
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(blur)) if soft else layer)


def still_shadows(img: Image.Image, soft: bool, many: bool) -> None:
    def draw(d):
        d.polygon([(52, 77), (64, 77), (60, 81), (50, 81)], fill=SHADOW + (110,))     # the dojo
        d.ellipse([130, 78, 158, 84], fill=SHADOW + (110,))                            # the tree
        if many:
            d.rectangle([4, 76, 52, 78], fill=SHADOW + (90,))                          # under the dojo
            d.rectangle([12, 50, 44, 51], fill=SHADOW + (70,))                         # under the upper roof
            d.ellipse([112, 76, 134, 81], fill=SHADOW + (70,))                         # the left branches
            for x in range(14, 46, 8):                                                 # stones on the path
                d.point((x // 2 + 26, 84 + x // 8), fill=SHADOW + (90,))
    soft_layer(img, draw, soft)


# ---------- The parts that move ----------

def crane_x(t: int, offset: float = 0.0) -> float:
    """The crane flies in from the left, crosses in 4.5 s, and is off screen for 1.5 s."""
    u = ((t + offset) % FRAMES) / 54
    return -20 + u * (W + 40)


def draw_crane(img: Image.Image, x: float, y: float, t: int, small: bool = False, alpha: int = 255) -> None:
    """A red-crowned crane flying to the right, with 4 wing poses."""
    x, y = int(round(x)), int(round(y))
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    pose = (t // 2) % 4               # 0 up, 1 level, 2 down, 3 level
    if small:
        d.line([(x - 3, y), (x + 3, y)], fill=CRANE)
        d.point((x + 4, y - 1), fill=CRANE_RED)
        wing = {0: -2, 1: 0, 2: 2, 3: 0}[pose]
        d.line([(x - 1, y), (x - 2, y + wing)], fill=CRANE_BLACK)
        d.line([(x + 1, y), (x, y + wing)], fill=CRANE_BLACK)
    else:
        d.line([(x - 14, y + 1), (x - 6, y)], fill=CRANE_LEG)                # legs trail behind
        d.polygon([(x - 7, y - 1), (x - 5, y - 2), (x - 6, y + 1)], fill=CRANE_BLACK)   # dark tail feathers
        d.ellipse([x - 6, y - 2, x + 4, y + 2], fill=CRANE)                  # body
        d.line([(x + 4, y - 1), (x + 9, y - 4)], fill=CRANE_BLACK, width=2)  # black neck
        d.rectangle([x + 9, y - 6, x + 11, y - 4], fill=CRANE)               # head
        d.point((x + 10, y - 6), fill=CRANE_RED)                             # red crown
        d.point((x + 11, y - 6), fill=CRANE_RED)
        d.line([(x + 12, y - 5), (x + 15, y - 4)], fill=CRANE_GREY)          # beak
        if pose == 0:      # wings up
            d.polygon([(x - 4, y - 1), (x + 2, y - 1), (x - 1, y - 7), (x - 7, y - 12), (x - 5, y - 6)], fill=CRANE)
            d.line([(x - 7, y - 12), (x - 3, y - 9)], fill=CRANE_BLACK, width=2)
        elif pose == 2:    # wings down
            d.polygon([(x - 4, y + 1), (x + 2, y + 1), (x - 1, y + 6), (x - 6, y + 9), (x - 5, y + 4)], fill=CRANE_GREY)
            d.line([(x - 6, y + 9), (x - 3, y + 7)], fill=CRANE_BLACK, width=2)
        else:              # wings level
            d.polygon([(x - 4, y - 1), (x + 2, y - 1), (x - 2, y - 5), (x - 12, y - 5)], fill=CRANE)
            d.line([(x - 13, y - 5), (x - 8, y - 5)], fill=CRANE_BLACK, width=2)
    if alpha < 255:
        layer.putalpha(layer.getchannel("A").point(lambda v: v * alpha // 255))
    img.alpha_composite(layer)


class Petal:
    def __init__(self, rnd: random.Random):
        self.x0 = rnd.uniform(118, 162)
        self.y0 = rnd.uniform(34, 56)
        self.life = rnd.choice((24, 36, 72))                 # a divisor of FRAMES, so the loop is seamless
        self.phase = rnd.randrange(FRAMES)
        self.drift = rnd.uniform(18, 70)                     # the wind blows to the left
        self.sway = rnd.uniform(1.0, 2.5)
        self.land = rnd.uniform(FLOOR - 6, FLOOR + 6)
        self.color = rnd.choice((BLOSSOM, BLOSSOM_LIGHT, BLOSSOM_LIGHT))

    def at(self, t: int) -> tuple[float, float, float]:
        u = ((t + self.phase) % self.life) / self.life
        x = self.x0 - self.drift * u + self.sway * math.sin(u * 6.283 * 3 + self.phase)
        y = self.y0 + (self.land - self.y0) * u
        return x, y, u


PETALS = [Petal(random.Random(i)) for i in range(140)]


def draw_petals(img: Image.Image, t: int, amount: int, shadows: bool = False, streak: bool = False) -> None:
    if shadows:
        layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(layer)
        for p in PETALS[:amount]:
            x, y, u = p.at(t)
            if u > 0.4:     # the shadow shows when the petal comes near the ground
                sd.point((int(x), int(p.land) + 1), fill=SHADOW + (int(140 * u),))
        img.alpha_composite(layer)
    d = ImageDraw.Draw(img)
    for p in PETALS[:amount]:
        x, y, u = p.at(t)
        if streak and u > 1 / p.life:
            px, py, _ = p.at(t - 1)
            d.line([(int(px), int(py)), (int(x), int(y))], fill=p.color)
        d.point((int(x), int(y)), fill=p.color)
        if u < 0.5:
            d.point((int(x) + 1, int(y)), fill=p.color)


def draw_koi(img: Image.Image, t: int, amount: int) -> None:
    d = ImageDraw.Draw(img)
    for i in range(amount):
        a = 6.283 * (t / FRAMES) * (1 if i % 2 == 0 else -1) + i * 2.1
        rx, ry = 15 - (i % 3) * 3, 3 - (i % 2)
        x, y = 133 + rx * math.cos(a), 89 + ry * math.sin(a)
        dx = -math.sin(a) * (1 if i % 2 == 0 else -1)
        tail = -1 if dx > 0 else 1
        color = KOI if i % 3 else KOI_WHITE
        d.line([(int(x), int(y)), (int(x) + tail * 2, int(y))], fill=color)
        d.point((int(x) + tail * 3, int(y)), fill=POND_DARK)


# ---------- One whole frame ----------

_BACKGROUND: dict = {}


def background(**o) -> Image.Image:
    """The still part of a frame. Cached, because every frame of a scene uses the same one."""
    key = tuple(sorted(o.items()))
    if key not in _BACKGROUND:
        img = Image.new("RGBA", (W, H))
        sky(img)
        sun(img, glow=o["glow"])
        mountains(img, far=o["distance"])
        ground(img, detailed=o["textures"], grid=o["grid"], sharp_far=o["sharp_far"])
        stone_path(img, detailed=o["textures"])
        if o["water"]:
            pond(img)
        if o["shade"]:
            still_shadows(img, soft=o["soft"], many=o["many_shadows"])
        dojo(img, detailed=o["textures"], smooth=o["smooth"], lit=o["lit"])
        blossom_tree(img, detailed=o["textures"], full=o["full_tree"])
        ground_petals(img, o["ground_petals"])
        _BACKGROUND[key] = img
    return _BACKGROUND[key].copy()


def frame(t: int, *, distance=True, textures=True, shade=True, soft=True, water=True, grid=True,
          glow=False, lit=False, smooth=False, sharp_far=True, many_shadows=False, full_tree=True,
          petals=30, ground_petals=24, koi=3, cranes=1, crane_t=None, crane_shadow=True,
          petal_shadows=False, under=None, crane_layer=None) -> Image.Image:
    img = background(distance=distance, textures=textures, shade=shade, soft=soft, water=water, grid=grid,
                     glow=glow, lit=lit, smooth=smooth, sharp_far=sharp_far, many_shadows=many_shadows,
                     full_tree=full_tree, ground_petals=ground_petals)
    if under:
        under(img, t)
    if water:
        draw_koi(img, t, koi)
    ct = t if crane_t is None else crane_t
    flock = [(0, 0, 20)] + [(-5 * ((i + 1) // 2), (-1) ** i * 9 * ((i + 1) // 2), 20 + 2 * ((i + 1) // 2)) for i in range(1, cranes)]
    if shade and crane_shadow:
        def draw(d):
            for off, _, _ in flock:
                x = crane_x(ct, off)
                d.ellipse([x - 7, 69, x + 7, 72], fill=SHADOW + (90,))
        soft_layer(img, draw, soft, 0.7)
    target = crane_layer if crane_layer is not None else img
    for off, dy, y in flock:
        draw_crane(target, crane_x(ct, off), y + dy + math.sin(ct / 6) * 1.2, ct)
    draw_petals(img, t, petals, shadows=petal_shadows and shade)
    return img


# ---------- One function per setting: (t) -> (low frame, high frame) ----------

def s_shadows(t):
    return (frame(t, shade=False),
            frame(t, many_shadows=True, petal_shadows=True))


def s_textures(t):
    return frame(t, textures=False), frame(t)


def s_filtering(t):
    return frame(t, sharp_far=False), frame(t)


def s_aa(t):
    low = frame(t)
    high = frame(t, smooth=True)
    return low, high


def s_upscale(t):
    full = frame(t)
    soft = full.filter(ImageFilter.GaussianBlur(0.35))
    return tag(full, "60 FPS"), tag(soft, "95 FPS", GOOD)


def s_framegen(t):
    real = t - t % 2                         # the game makes a real frame every second frame
    low = frame(t, crane_t=real - real % 4)  # only real frames: the crane moves in steps
    high = frame(t, crane_t=t)               # a made frame in between: the crane moves smoothly
    tag(low, "60 FPS")
    tag(high, "110 FPS, MORE LAG", WARN)
    if t % 2:
        tag(high, "MADE", MUTED, x=W - 22, y=2)
    else:
        tag(high, "REAL", GRID, x=W - 22, y=2)
    return low, high


def reflect(img: Image.Image, t: int, crane: bool) -> None:
    """Mirrors the sky and the crane in the pond."""
    sky_part = img.crop((100, 18, 160, 58)).transpose(Image.FLIP_TOP_BOTTOM).resize((60, 12))
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).ellipse([110, 83, 156, 95], fill=110)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    layer.paste(sky_part, (100, 84))
    if crane:     # the crane upside down, at the same x
        mirror = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        draw_crane(mirror, crane_x(t), 20 + math.sin(t / 6) * 1.2, t)
        layer.alpha_composite(ImageChops.offset(mirror.transpose(Image.FLIP_TOP_BOTTOM), 0, 14))
    img.paste(layer, (0, 0), ImageChops.multiply(mask, layer.getchannel("A")))


def s_reflections(t):
    low = frame(t)
    high = frame(t)
    reflect(high, t, crane=True)
    draw_koi(high, t, 3)
    return low, high


def s_raytracing(t):
    low = frame(t)
    high = frame(t, lit=True, glow=True, many_shadows=True, petal_shadows=True)
    reflect(high, t, crane=True)
    draw_koi(high, t, 3)

    def draw(d):
        for box in ((7, 57, 18, 71), (38, 57, 49, 71), (21, 39, 35, 51)):
            d.ellipse(box, fill=LANTERN + (110,))
    soft_layer(high, draw, True, 2)
    return low, high


def s_ao(t):
    low = frame(t, shade=False)
    high = frame(t, shade=True, many_shadows=True, crane_shadow=False)
    return low, high


def s_distance(t):
    def fog(img, _t):
        def draw(d):
            for y in range(26, HORIZON + 6):
                d.line([(56, y), (W, y)], fill=SKY_LOW + (min(220, (y - 26) * 9),))
        soft_layer(img, draw, False)
    low = frame(t, distance=False, under=fog)
    return low, frame(t)


def grass(amount: int, t: int):
    def draw(img, _t):
        d = ImageDraw.Draw(img)
        rnd = random.Random(4)
        sway = 1 if (t // 6) % 2 else 0
        for _ in range(amount):
            x, y = rnd.randrange(W), rnd.randrange(HORIZON + 3, H)
            if x < 56 and y < 79:
                continue
            d.line([(x, y), (x + sway, y - 2)], fill=(70, 120, 110))
            d.point((x + 1, y - 1), fill=(110, 170, 150))
        if amount > 60:
            for bx, by in ((60, 76), (100, 72), (66, 86), (96, 86)):
                d.ellipse([bx, by, bx + 12, by + 7], fill=(66, 112, 104))
                d.point((bx + 4 + sway, by + 2), fill=(110, 170, 150))
                d.point((bx + 8, by + 4), fill=(110, 170, 150))
    return draw


def s_foliage(t):
    return (frame(t, under=grass(12, t), full_tree=False, petals=12),
            frame(t, under=grass(240, t), petals=40))


def s_volumetrics(t):
    low = frame(t)
    low.alpha_composite(Image.new("RGBA", (W, H), (210, 190, 220, 50)))
    high = frame(t, glow=True)

    def draw(d):
        for off in (0, 16, 32):
            d.polygon([(108 - off, 34), (116 - off, 34), (70 - off, H), (52 - off, H)], fill=SUN_TOP + (55,))
    soft_layer(high, draw, True, 1.5)
    return low, high


def sparkles(img: Image.Image, t: int, amount: int) -> None:
    """Fireflies that blink on and off."""
    d = ImageDraw.Draw(img)
    rnd = random.Random(7)
    for i in range(amount):
        x, y = rnd.randrange(56, 130), rnd.randrange(60, 90)
        if (t + i * 5) % 12 < 6:
            d.point((x + int(2 * math.sin((t + i) / 5)), y), fill=WARN)


def s_effects(t):
    low = frame(t, petals=8)
    high = frame(t, petals=90, glow=True)
    sparkles(high, t, 24)
    return low, high


def s_motionblur(t):
    sharp = frame(t, petals=40)
    crane_only = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    blurred = frame(t, petals=0, crane_layer=crane_only)
    trail = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for i, dx in enumerate((6, 4, 2, 0)):
        ghost = ImageChops.offset(crane_only, -dx, 0)
        ghost.putalpha(ghost.getchannel("A").point(lambda v, a=60 + i * 50: v * a // 255))
        trail.alpha_composite(ghost)
    blurred.alpha_composite(trail)
    draw_petals(blurred, t, 40, streak=True)
    return sharp, blurred


def s_dof(t):
    sharp = frame(t, petals=40)
    back = frame(t, petals=0).filter(ImageFilter.GaussianBlur(1.4))
    fg = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    blossom_tree(fg, detailed=True, full=True)
    fg.paste((0, 0, 0, 0), (0, 0, 118, H))
    back.alpha_composite(fg)
    draw_petals(back, t, 40)
    return sharp, back


def s_grain(t):
    clean = frame(t).convert("RGB")
    noise = Image.effect_noise((W, H), 60 + (t % 3) * 5).convert("RGB")
    noise = ImageChops.offset(noise, t * 7 % W, t * 3 % H)
    grainy = Image.blend(clean, noise, 0.14)
    r, g, b = grainy.split()
    return clean, Image.merge("RGB", (ImageChops.offset(r, 1, 0), g, ImageChops.offset(b, -1, 0)))


def s_post(t):
    plain = frame(t)
    rich = ImageEnhance.Color(frame(t, glow=True, lit=True).convert("RGB")).enhance(1.3)
    bloom = ImageEnhance.Brightness(rich.filter(ImageFilter.GaussianBlur(4))).enhance(0.45)
    return plain, ImageChops.add(rich, bloom)


def s_vsync(t):
    full = frame(t, petals=40)
    torn = full.copy()
    cut = 10 + (t * 5) % 60                     # the tear line moves down the screen
    shifted = ImageChops.offset(full.crop((0, 0, W, cut)), 6, 0)
    torn.paste(shifted, (0, 0))
    ImageDraw.Draw(torn).line([(0, cut), (W, cut)], fill=(255, 255, 255, 140))
    lagged = frame(t - 3, petals=40)           # the picture comes a little later
    return tag(torn, "TEAR LINE", BAD), tag(lagged, "+ INPUT LAG", WARN)


def lag_panel(img: Image.Image, t: int, ms: int, color) -> Image.Image:
    """A key is pressed, then the bar fills until the picture changes."""
    d = ImageDraw.Draw(img)
    d.rectangle([4, 70, 104, 92], fill=PANEL)
    text(img, 7, 73, "CLICK", MUTED)
    cycle = t % 24
    length = int(ms * 1.6)
    done = min(length, cycle * 9)
    d.rectangle([7, 81, 7 + done, 88], fill=color)
    if done >= length:
        text(img, 12 + length, 82, f"{ms} MS")
    return img


def s_latency(t):
    return lag_panel(frame(t), t, 45, BAD), lag_panel(frame(t), t, 22, GOOD)


def frame_graph(img: Image.Image, t: int, steady: bool) -> Image.Image:
    d = ImageDraw.Draw(img)
    d.rectangle([4, 68, 96, 93], fill=PANEL)
    text(img, 7, 71, "TIME PER FRAME", MUTED)
    rnd = random.Random(5)
    values = [rnd.randint(-1, 1) if steady else rnd.randint(-6, 6) for _ in range(FRAMES)]
    pts = [(7 + i * 4, 85 + values[(t + i) % FRAMES]) for i in range(22)]
    d.line(pts, fill=GRID if steady else BAD)
    return img


def s_fpslimit(t):
    rnd = random.Random(t)
    jitter = rnd.choice((0, 0, 1, 3))
    low = frame(t, crane_t=t + jitter)           # uneven frame times: the crane stutters
    return (tag(frame_graph(low, t, False), "NO LIMIT", BAD),
            tag(frame_graph(frame(t), t, True), "LIMIT 141", GOOD))


def s_resolution(t):
    full = frame(t)
    small = full.resize((W // 2, H // 2), Image.BILINEAR).resize((W, H), Image.BILINEAR)
    return small, full


def s_display(t):
    full = frame(t)
    desk = Image.new("RGBA", (W, H), (40, 32, 60, 255))
    win = full.resize((112, 67), Image.BILINEAR)
    d = ImageDraw.Draw(desk)
    d.rectangle([18, 9, 18 + 113, 16 + 68], fill=WALL)
    d.rectangle([18 + 106, 11, 18 + 110, 14], fill=BAD)
    desk.paste(win, (19, 16))
    d.rectangle([0, H - 8, W, H], fill=PANEL)
    return desk, full


def s_hdr(t):
    full = frame(t, glow=True).convert("RGB")
    dull = ImageEnhance.Contrast(ImageEnhance.Color(full).enhance(0.6)).enhance(0.75)
    vivid = ImageEnhance.Contrast(ImageEnhance.Color(full).enhance(1.3)).enhance(1.15)
    return dull, vivid


def s_brightness(t):
    full = frame(t).convert("RGB")
    return ImageEnhance.Brightness(full).enhance(0.4), full


def s_crowd(t):
    return (frame(t, cranes=1, koi=1, petals=10, ground_petals=6),
            frame(t, cranes=5, koi=8, petals=90, ground_petals=60, many_shadows=True, petal_shadows=True))


def s_preset(t):
    low = frame(t, distance=False, textures=False, shade=False, grid=False, full_tree=False,
                petals=6, ground_petals=0, koi=1)
    high = frame(t, glow=True, lit=True, smooth=True, many_shadows=True, petal_shadows=True,
                 petals=70, ground_petals=40, koi=5)
    reflect(high, t, crane=True)
    return low, high


SCENES = {
    "shadows": s_shadows, "textures": s_textures, "filtering": s_filtering, "aa": s_aa,
    "upscale": s_upscale, "framegen": s_framegen, "raytracing": s_raytracing, "reflections": s_reflections,
    "ao": s_ao, "distance": s_distance, "foliage": s_foliage, "volumetrics": s_volumetrics,
    "effects": s_effects, "motionblur": s_motionblur, "dof": s_dof, "grain": s_grain, "post": s_post,
    "vsync": s_vsync, "latency": s_latency, "fpslimit": s_fpslimit, "resolution": s_resolution,
    "display": s_display, "hdr": s_hdr, "brightness": s_brightness, "crowd": s_crowd, "preset": s_preset,
}


def sheet(frames: list[Image.Image]) -> Image.Image:
    rows = (len(frames) + COLS - 1) // COLS
    out = Image.new("RGB", (W * COLS, H * rows))
    for i, f in enumerate(frames):
        out.paste(f.convert("RGB"), ((i % COLS) * W, (i // COLS) * H))
    return out


def main() -> None:
    OUT.mkdir(exist_ok=True)
    preview = "--preview" in sys.argv
    if preview:
        (HERE / "dojo-preview").mkdir(exist_ok=True)
    only = [a for a in sys.argv[1:] if not a.startswith("--")]
    for name, draw in SCENES.items():
        if only and name not in only:
            continue
        pairs = [draw(t) for t in range(FRAMES)]
        lows, highs = [p[0] for p in pairs], [p[1] for p in pairs]
        for side, frames in (("low", lows), ("high", highs)):
            # 256 colors are plenty for pixel art and keep the program small.
            sheet(frames).quantize(256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) \
                .save(OUT / f"{name}-{side}.png", optimize=True)
        if preview:
            both = []
            for lo, hi in zip(lows, highs):
                f = Image.new("RGB", (W * 2 + 4, H), PANEL)
                f.paste(lo.convert("RGB"), (0, 0))
                f.paste(hi.convert("RGB"), (W + 4, 0))
                both.append(f.resize((f.width * 2, f.height * 2), Image.NEAREST))
            both[0].save(HERE / "dojo-preview" / f"{name}.gif", save_all=True, append_images=both[1:],
                         duration=1000 // FPS, loop=0)
    print(f"Dojo scenes written to {OUT}")


if __name__ == "__main__":
    main()
