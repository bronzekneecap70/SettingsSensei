"""Draws the Setting Dojo pictures: one small pixel scene per graphics setting, low and high.

Every scene plays in Sensei's dojo at sunset, in the muted vaporwave colors of the program,
and the Pixel Posse cast (assets/posse/*.png, 1 pixel = 1 sprite pixel) acts out the setting.
The pictures only show the idea of a setting. They use no game art. Run from the repo root:

    python assets/make_dojo.py              (Sensei, Deputy, Chilly Filly and dojo students)
    python assets/make_dojo.py --all-cast --cast-folder <dir>
        (the whole Pixel Posse; the sprites of apps that are not public yet are kept outside this repo)

Output: assets/dojo/<scene>-low.png and assets/dojo/<scene>-high.png (320 x 192 pixels).
"""
from __future__ import annotations

import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

HERE = Path(__file__).resolve().parent
OUT = HERE / "dojo"
W, H = 160, 96         # the scene in "game pixels"
SCALE = 2              # each game pixel is 2 x 2 screen pixels
HORIZON = 58
FEET = 93              # where the cast stands

# Muted vaporwave, the same family as the program colors (App.xaml).
SKY_TOP, SKY_MID, SKY_LOW = (32, 24, 58), (92, 62, 124), (217, 140, 179)
SUN_TOP, SUN_LOW = (233, 184, 114), (224, 120, 140)
MOUNT_FAR, MOUNT_NEAR = (120, 92, 160), (78, 62, 118)
GROUND, GROUND_DARK, GROUND_LIGHT = (46, 72, 84), (36, 56, 68), (62, 96, 104)
GRID = (142, 207, 201)
PATH, PATH_LINE = (120, 108, 140), (92, 82, 112)
WOOD, WOOD_LINE, WALL = (120, 74, 70), (92, 54, 56), (237, 231, 246)
ROOF, ROOF_LINE, ROOF_EDGE = (155, 127, 209), (118, 94, 170), (217, 140, 179)
LANTERN = (233, 184, 114)
TRUNK, BLOSSOM, BLOSSOM_DARK, BLOSSOM_LIGHT = (84, 58, 70), (217, 140, 179), (176, 104, 150), (240, 190, 214)
POND, POND_DARK, KOI = (98, 150, 170), (70, 116, 140), (233, 150, 100)
SHADOW = (14, 10, 26)
INK, PANEL = (237, 231, 246), (26, 20, 38)


def sprite(name: str) -> Image.Image:
    folder = HERE / "posse"
    if not (folder / f"{name}.png").exists() and "--cast-folder" in sys.argv:
        folder = Path(sys.argv[sys.argv.index("--cast-folder") + 1])
    return Image.open(folder / f"{name}.png").convert("RGBA")


def student(belt: tuple[int, int, int], hat: tuple[int, int, int]) -> Image.Image:
    """A dojo student: Sensei's sprite with another belt and headband color."""
    img = sprite("sensei")
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            r, g, b, a = px[x, y]
            if a and (r, g, b) == ROBE:
                px[x, y] = belt + (a,)
            elif a and (r, g, b) == ROBE_DARK:
                px[x, y] = tuple(int(c * 0.7) for c in belt) + (a,)
            elif a and (r, g, b) in BANDS:
                px[x, y] = hat + (a,)
    return img


PUBLIC = ("sensei", "deputy", "filly")
UNRELEASED = ("earl", "sgt", "captain", "ohms", "nigel", "talon")
# Until an app is public, its mascot stays out of the public repo: a dojo student stands in.
STAND_IN = {"earl": "student1", "sgt": "deputy", "captain": "student1", "ohms": "student2",
            "nigel": "student3", "talon": "student4"}
ALL_CAST = "--all-cast" in sys.argv
ROBE, ROBE_DARK = (155, 127, 209), (110, 87, 163)      # the purple stripe on Sensei's cloak
BANDS = {(142, 207, 201)}                               # the band on his head
CAST = {n: sprite(n) for n in PUBLIC}
if ALL_CAST:
    CAST.update({n: sprite(n) for n in UNRELEASED})
else:
    for i, (belt, hat) in enumerate((((224, 120, 140), (233, 184, 114)), ((142, 207, 201), (224, 120, 140)),
                                     ((233, 184, 114), (142, 207, 201)), ((120, 92, 160), (217, 140, 179))), 1):
        CAST[f"student{i}"] = student(belt, hat)
    for n, stand_in in STAND_IN.items():
        CAST[n] = CAST[stand_in]


# ---------- A tiny 3 x 5 pixel font for the picture labels ----------

FONT = {
    "A": "010101111101101", "B": "110101110101110", "C": "011100100100011", "D": "110101101101110",
    "E": "111100110100111", "F": "111100110100100", "G": "011100101101011", "H": "101101111101101",
    "I": "111010010010111", "K": "101101110101101", "L": "100100100100111", "M": "101111111101101",
    "N": "110101101101101", "O": "010101101101010", "P": "110101110100100", "R": "110101110101101",
    "S": "011100010001110", "T": "111010010010010", "U": "101101101101111", "V": "101101101101010",
    "W": "101101111111101", "Y": "101101010010010", "0": "111101101101111", "1": "010110010010111",
    "2": "110001010100111", "3": "110001010001110", "4": "101101111001001", "5": "111100110001110",
    "6": "011100111101111", "7": "111001010010010", "8": "111101111101111", "9": "111101111001110",
    "+": "000010111010000", ",": "000000000010100", " ": "000000000000000", ":": "000010000010000",
}


def text(img: Image.Image, x: int, y: int, words: str, color=INK) -> int:
    """Writes pixel text in game pixels. Returns the width."""
    d = ImageDraw.Draw(img)
    cx = x
    for ch in words.upper():
        bits = FONT.get(ch, FONT[" "])
        for i, b in enumerate(bits):
            if b == "1":
                d.point((cx + i % 3, y + i // 3), fill=color)
        cx += 4
    return cx - x - 1


def tag(img: Image.Image, words: str, color=INK) -> Image.Image:
    """A small label in the top left corner."""
    w = len(words) * 4 + 3
    ImageDraw.Draw(img).rectangle([2, 2, 2 + w, 10], fill=PANEL)
    text(img, 4, 4, words, color)
    return img


# ---------- The dojo world ----------

def sky(img: Image.Image) -> None:
    d = ImageDraw.Draw(img)
    for y in range(HORIZON):
        t = y / HORIZON
        a, b, u = (SKY_TOP, SKY_MID, t * 2) if t < 0.5 else (SKY_MID, SKY_LOW, t * 2 - 1)
        d.line([(0, y), (W, y)], fill=tuple(int(p + (q - p) * u) for p, q in zip(a, b)))
    rnd = random.Random(2)
    for _ in range(18):
        d.point((rnd.randrange(W), rnd.randrange(18)), fill=(200, 190, 230))


def sun(img: Image.Image, glow: bool = False) -> None:
    """The striped retro sun of the vaporwave look."""
    cx, cy, r = 112, 44, 15
    if glow:
        halo = Image.new("RGBA", img.size, (0, 0, 0, 0))
        ImageDraw.Draw(halo).ellipse([cx - r - 8, cy - r - 8, cx + r + 8, cy + r + 8], fill=SUN_TOP + (90,))
        img.alpha_composite(halo.filter(ImageFilter.GaussianBlur(4)))
    d = ImageDraw.Draw(img)
    for y in range(cy - r, cy + r + 1):
        dx = int((r * r - (y - cy) ** 2) ** 0.5)
        t = (y - cy + r) / (2 * r)
        if y > cy and (y - cy) % 4 in (0, 1) and (y - cy) // 4 >= 1:
            continue    # the stripes in the lower half
        d.line([(cx - dx, y), (cx + dx, y)], fill=tuple(int(p + (q - p) * t) for p, q in zip(SUN_TOP, SUN_LOW)))


def mountains(img: Image.Image, far: bool = True) -> None:
    d = ImageDraw.Draw(img)
    if far:
        d.polygon([(40, HORIZON), (70, 36), (96, HORIZON)], fill=MOUNT_FAR)
        d.polygon([(122, HORIZON), (146, 40), (170, HORIZON)], fill=MOUNT_FAR)
        d.polygon([(66, 39), (70, 36), (74, 39), (70, 40)], fill=(230, 220, 240))
    d.polygon([(60, HORIZON), (84, 44), (110, HORIZON)], fill=MOUNT_NEAR)
    d.polygon([(130, HORIZON), (150, 48), (172, HORIZON)], fill=MOUNT_NEAR)


def far_torii(img: Image.Image) -> None:
    """A small gate far away, on the hill."""
    d = ImageDraw.Draw(img)
    d.rectangle([90, 49, 91, 57], fill=(200, 96, 120))
    d.rectangle([97, 49, 98, 57], fill=(200, 96, 120))
    d.line([(88, 49), (100, 49)], fill=(200, 96, 120))
    d.line([(89, 51), (99, 51)], fill=(200, 96, 120))


def ground(img: Image.Image, detailed: bool = True, grid: bool = True, sharp_far: bool = True) -> None:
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
            far = layer.crop((0, HORIZON, W, HORIZON + 18)).filter(ImageFilter.GaussianBlur(1.6))
            layer.paste(far, (0, HORIZON))
        img.alpha_composite(layer)


def stone_path(img: Image.Image, detailed: bool = True) -> None:
    d = ImageDraw.Draw(img)
    d.polygon([(22, 76), (34, 76), (64, H), (34, H)], fill=PATH)
    if detailed:
        for y in range(78, H, 4):
            t = (y - 76) / 20
            x0, x1 = 22 + 12 * t, 34 + 30 * t
            d.line([(x0, y), (x1, y)], fill=PATH_LINE)
            for x in range(int(x0) + (y // 4 % 2) * 3, int(x1), 6):
                d.line([(x, y), (x, y + 3)], fill=PATH_LINE)


def dojo(img: Image.Image, detailed: bool = True, smooth: bool = False, lit: bool = False) -> None:
    """Sensei's dojo: a two-roof pagoda on the left."""
    d = ImageDraw.Draw(img)
    d.rectangle([6, 56, 50, 76], fill=WALL)
    d.rectangle([4, 74, 52, 77], fill=WOOD)
    for x in (6, 18, 38, 50):
        d.rectangle([x - 1, 56, x, 76], fill=WOOD)
    d.rectangle([22, 62, 34, 76], fill=WOOD)          # the door
    d.rectangle([10, 60, 15, 68], fill=LANTERN if lit else (190, 170, 150))
    d.rectangle([41, 60, 46, 68], fill=LANTERN if lit else (190, 170, 150))
    d.rectangle([12, 40, 44, 50], fill=WALL)
    d.rectangle([24, 42, 32, 48], fill=LANTERN if lit else (190, 170, 150))
    if detailed:
        for x in range(8, 50, 3):
            if not 22 <= x <= 34:
                d.line([(x, 70), (x, 73)], fill=(214, 204, 228))
        for x in range(23, 34, 3):
            d.line([(x, 63), (x, 75)], fill=WOOD_LINE)
        d.line([(10, 64), (15, 64)], fill=WOOD); d.line([(12, 60), (12, 68)], fill=WOOD)
        d.line([(41, 64), (46, 64)], fill=WOOD); d.line([(43, 60), (43, 68)], fill=WOOD)

    def roof(x0, x1, y_top, y_eave):
        pts = [(x0 - 4, y_eave + 1), (x0 + 2, y_eave - 2), ((x0 + x1) // 2, y_top),
               (x1 - 2, y_eave - 2), (x1 + 4, y_eave + 1), (x1, y_eave + 2), (x0, y_eave + 2)]
        if smooth:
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


def blossom_tree(img: Image.Image, detailed: bool = True, full: bool = True) -> None:
    d = ImageDraw.Draw(img)
    d.polygon([(141, 80), (147, 80), (146, 58), (142, 58)], fill=TRUNK)
    d.line([(144, 62), (132, 52)], fill=TRUNK, width=2)
    d.line([(145, 60), (154, 50)], fill=TRUNK, width=2)
    blobs = [(126, 40, 146, 56), (140, 36, 160, 54), (132, 30, 152, 46)]
    if full:
        blobs += [(120, 46, 134, 58), (150, 44, 162, 58)]
    for b in blobs:
        d.ellipse(b, fill=BLOSSOM)
    if detailed:
        rnd = random.Random(9)
        for _ in range(90 if full else 40):
            x, y = rnd.randrange(121, 160), rnd.randrange(31, 58)
            if img.getpixel((x, y))[:3] == BLOSSOM:
                d.point((x, y), fill=rnd.choice([BLOSSOM_DARK, BLOSSOM_LIGHT]))


def pond(img: Image.Image, detailed: bool = True) -> None:
    d = ImageDraw.Draw(img)
    d.ellipse([108, 82, 158, 96], fill=POND_DARK)
    d.ellipse([110, 83, 156, 95], fill=POND)
    if detailed:
        d.line([(120, 89), (123, 89)], fill=KOI)
        d.line([(140, 91), (143, 91)], fill=(240, 236, 246))
        d.point((124, 88), fill=KOI)


def shadow_under(img: Image.Image, x0: int, x1: int, y: int, soft: bool = True, alpha: int = 120) -> None:
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).ellipse([x0, y - 2, x1, y + 2], fill=SHADOW + (alpha,))
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(0.8)) if soft else layer)


def world_shadows(img: Image.Image, soft: bool = True) -> None:
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.polygon([(52, 77), (64, 77), (60, 81), (50, 81)], fill=SHADOW + (110,))   # the dojo
    d.ellipse([132, 78, 158, 84], fill=SHADOW + (110,))                          # the tree
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(0.9)) if soft else layer)


def put(img: Image.Image, who: str, cx: int, feet: int = FEET, shadow: bool = True, soft: bool = True,
        flip: bool = False) -> tuple[int, int, int, int]:
    """Stands a cast member with the middle of the feet at (cx, feet). Returns the box."""
    s = CAST[who].transpose(Image.FLIP_LEFT_RIGHT) if flip else CAST[who]
    x, y = cx - s.width // 2, feet - s.height
    if shadow:
        shadow_under(img, x + 2, x + s.width - 2, feet, soft)
    img.alpha_composite(s, (x, y))
    return x, y, x + s.width, feet


def world(*, distance=True, textures=True, shade=True, soft=True, water=True, grid=True,
          trees=True, glow=False, lit=False, smooth=False, sharp_far=True, under=None) -> Image.Image:
    img = Image.new("RGBA", (W, H))
    sky(img)
    sun(img, glow=glow)
    mountains(img, far=distance)
    if distance:
        far_torii(img)
    ground(img, detailed=textures, grid=grid, sharp_far=sharp_far)
    stone_path(img, detailed=textures)
    if water:
        pond(img, detailed=textures)
    if shade:
        world_shadows(img, soft=soft)
    if under:
        under(img)      # things that stand behind the dojo and the tree, e.g. grass
    dojo(img, detailed=textures, smooth=smooth, lit=lit)
    if trees:
        blossom_tree(img, detailed=textures)
    return img


def big(img: Image.Image) -> Image.Image:
    return img.convert("RGB").resize((W * SCALE, H * SCALE), Image.NEAREST)


def blank() -> Image.Image:
    img = Image.new("RGBA", (W, H), (26, 20, 38, 255))
    d = ImageDraw.Draw(img)
    for y in range(0, H, 8):
        d.line([(0, y), (W, y)], fill=(34, 27, 50))
    return img


# ---------- One function per setting: returns (low, high) as big pictures ----------

def s_shadows():
    low = world(shade=False)
    put(low, "sensei", 84, shadow=False)
    put(low, "deputy", 104, shadow=False)
    high = world(soft=True)
    put(high, "sensei", 84)
    put(high, "deputy", 104)
    return big(low), big(high)


def s_textures():
    low = world(textures=False)
    put(low, "captain", 88)
    high = world()
    put(high, "captain", 88)
    return big(low), big(high)


def s_filtering():
    low = world(sharp_far=False, water=False)
    put(low, "deputy", 96)
    high = world(water=False)
    put(high, "deputy", 96)
    return big(low), big(high)


def s_aa():
    low = world()
    put(low, "sensei", 86)
    high = world(smooth=True)
    put(high, "sensei", 86)
    return big(low), big(high)


def s_upscale():
    full = world()
    put(full, "nigel", 88)
    sharp = big(full)
    soft = sharp.filter(ImageFilter.GaussianBlur(0.5))
    return big(tag(full, "60 FPS")), tag_big(soft, "95 FPS", (142, 209, 168))


def tag_big(img: Image.Image, words: str, color=INK) -> Image.Image:
    """Puts a pixel tag on a picture that is already at screen size."""
    width = len(words) * 4 + 7
    tag_img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    tag(tag_img, words, color)
    box = tag_img.crop((0, 0, width, 12)).resize((width * SCALE, 12 * SCALE), Image.NEAREST)
    out = img.convert("RGBA")
    out.alpha_composite(box)
    return out.convert("RGB")


def filly_frames(generated: bool) -> Image.Image:
    """Chilly Filly gallops across the frames. Made frames are dim and dotted."""
    img = blank()
    text(img, 6, 14, "FRAMES OVER TIME", (161, 151, 184))
    filly = CAST["filly"].resize((CAST["filly"].width // 2, CAST["filly"].height // 2), Image.NEAREST)
    n = 6 if generated else 3
    step = 150 // n
    for i in range(n):
        real = not generated or i % 2 == 0
        x = 6 + i * step
        box = [x, 26, x + step - 4, 78]
        d = ImageDraw.Draw(img)
        d.rectangle(box, fill=(46, 39, 64) if real else (34, 28, 48), outline=GRID if real else (90, 80, 120))
        frame = filly if real else Image.eval(filly, lambda v: v // 2 + 30)
        img.alpha_composite(frame, (x + (step - 4 - frame.width) // 2, 70 - frame.height))
        text(img, x + 2, 82, "REAL" if real else "MADE", GRID if real else (161, 151, 184))
    return img


def s_framegen():
    return big(tag(filly_frames(False), "60 FPS")), big(tag(filly_frames(True), "110 FPS, MORE LAG", (233, 184, 114)))


def s_reflections():
    low = world()
    put(low, "earl", 124, feet=84)
    high = world()
    box = put(high, "earl", 124, feet=84)
    earl = CAST["earl"]
    mirror = earl.transpose(Image.FLIP_TOP_BOTTOM)
    r, g, b, a = mirror.split()
    mirror = Image.merge("RGBA", (*(ImageEnhance.Brightness(Image.merge("RGB", (r, g, b))).enhance(0.75).split()), a))
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).ellipse([110, 83, 156, 95], fill=150)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    layer.alpha_composite(mirror, (box[0], 84))
    high.paste(layer, (0, 0), ImageChops.multiply(mask, layer.split()[3]))
    return big(low), big(high)


def s_raytracing():
    low = world()
    put(low, "talon", 92)
    high = world(lit=True, glow=True)
    put(high, "talon", 92)
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(glow)
    for box in ((7, 57, 18, 71), (38, 57, 49, 71), (21, 39, 35, 51)):
        d.ellipse(box, fill=LANTERN + (110,))
    d.ellipse([112, 86, 150, 94], fill=SUN_TOP + (80,))      # the sun in the pond
    high.alpha_composite(glow.filter(ImageFilter.GaussianBlur(2)))
    dojo(high, lit=True)
    return big(low), big(high)


def s_ao():
    low = world(shade=False)
    put(low, "captain", 86, shadow=False)
    high = world(shade=False)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rectangle([4, 76, 52, 79], fill=(0, 0, 0, 130))          # under the dojo
    d.rectangle([12, 50, 44, 52], fill=(0, 0, 0, 90))          # under the upper roof
    d.ellipse([136, 78, 152, 82], fill=(0, 0, 0, 130))         # around the tree foot
    d.ellipse([66, 89, 106, 96], fill=(0, 0, 0, 150))          # under the captain
    high.alpha_composite(layer.filter(ImageFilter.GaussianBlur(1)))
    dojo(high)
    blossom_tree(high)
    put(high, "captain", 86, shadow=False)
    return big(low), big(high)


def s_distance():
    low = world(distance=False)
    fog = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(fog)
    for y in range(30, HORIZON + 6):
        d.line([(56, y), (W, y)], fill=SKY_LOW + (min(220, (y - 30) * 10),))
    low.alpha_composite(fog)
    blossom_tree(low)
    put(low, "filly", 92)
    high = world()
    put(high, "filly", 92)
    return big(low), big(high)


def bushes(img: Image.Image, amount: int) -> None:
    d = ImageDraw.Draw(img)
    rnd = random.Random(4)
    for _ in range(amount):
        x, y = rnd.randrange(W), rnd.randrange(HORIZON + 3, H)
        d.line([(x, y), (x, y - 2)], fill=(70, 120, 110))
        d.point((x + 1, y - 1), fill=(110, 170, 150))
    if amount > 60:
        for bx, by in ((58, 76), (100, 74), (64, 86), (108, 88)):
            d.ellipse([bx, by, bx + 12, by + 8], fill=(66, 112, 104))
            d.point((bx + 4, by + 2), fill=(110, 170, 150))
            d.point((bx + 8, by + 4), fill=(110, 170, 150))


def s_foliage():
    low = world(water=False, under=lambda img: bushes(img, 12))
    put(low, "nigel", 86)
    high = world(water=False, under=lambda img: bushes(img, 220))
    put(high, "nigel", 86)
    return big(low), big(high)


def s_volumetrics():
    low = world()
    low.alpha_composite(Image.new("RGBA", (W, H), (210, 190, 220, 60)))
    put(low, "talon", 84)
    high = world(glow=True)
    rays = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(rays)
    for off in (0, 16, 32):
        d.polygon([(108 - off, 34), (116 - off, 34), (70 - off, H), (52 - off, H)], fill=SUN_TOP + (60,))
    high.alpha_composite(rays.filter(ImageFilter.GaussianBlur(1.5)))
    put(high, "talon", 84)
    return big(low), big(high)


def fireworks(img: Image.Image, amount: int) -> None:
    d = ImageDraw.Draw(img)
    rnd = random.Random(7)
    colors = [(233, 184, 114), (217, 140, 179), (142, 207, 201), (237, 231, 246)]
    bursts = [(40, 16), (78, 10), (140, 14)] if amount > 10 else [(78, 12)]
    for bx, by in bursts:
        for _ in range(amount):
            r = rnd.uniform(2, 9)
            a = rnd.uniform(0, 6.283)
            d.point((int(bx + r * math.cos(a)), int(by + r * math.sin(a))), fill=rnd.choice(colors))


def s_effects():
    low = world()
    fireworks(low, 6)
    put(low, "sgt", 88)
    high = world(glow=True)
    fireworks(high, 70)
    put(high, "sgt", 88)
    return big(low), big(high)


def s_motionblur():
    scene = world(water=False)
    put(scene, "deputy", 96, feet=80, shadow=False)
    put(scene, "filly", 96)
    sharp = big(scene)
    acc = sharp.convert("RGBA")
    for dx in (3, 6, 9, 12):
        acc = Image.blend(acc, ImageChops.offset(sharp, dx, 0).convert("RGBA"), 0.28)
    return sharp, acc.convert("RGB")


def s_dof():
    scene = world()
    put(scene, "ohms", 94)
    sharp = big(scene)
    back = world()
    blurred = big(back).filter(ImageFilter.GaussianBlur(3))
    fg = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    put(fg, "ohms", 94)
    out = blurred.convert("RGBA")
    out.alpha_composite(fg.resize((W * SCALE, H * SCALE), Image.NEAREST))
    return sharp, out.convert("RGB")


def s_grain():
    scene = world()
    put(scene, "ohms", 88)
    clean = big(scene)
    noise = Image.effect_noise(clean.size, 50).convert("RGB")
    grainy = Image.blend(clean, noise, 0.16)
    r, g, b = grainy.split()
    grainy = Image.merge("RGB", (ImageChops.offset(r, 2, 0), g, ImageChops.offset(b, -2, 0)))
    return clean, grainy


def s_post():
    plain = world()
    put(plain, "earl", 88)
    rich = world(glow=True, lit=True)
    put(rich, "earl", 88)
    rich = ImageEnhance.Color(big(rich)).enhance(1.3).convert("RGBA")
    bloom = rich.filter(ImageFilter.GaussianBlur(8))
    bloom = ImageEnhance.Brightness(bloom).enhance(0.5)
    rich = ImageChops.add(rich.convert("RGB"), bloom.convert("RGB"))
    return big(plain), rich


def s_vsync():
    scene = world()
    put(scene, "sgt", 88)
    full = big(scene)
    torn = full.copy()
    cut = 92
    torn.paste(ImageChops.offset(full.crop((0, 0, full.width, cut)), 14, 0), (0, 0))
    ImageDraw.Draw(torn).line([(0, cut), (full.width, cut)], fill=(255, 255, 255))
    return tag_big(torn, "TEAR LINE"), tag_big(full, "+ INPUT LAG", (233, 184, 114))


def lag_bar(ms: int, color, who: str) -> Image.Image:
    img = blank()
    text(img, 6, 18, "CLICK", (161, 151, 184))
    text(img, 6, 66, "ON SCREEN", (161, 151, 184))
    length = int(ms * 1.6)
    ImageDraw.Draw(img).rectangle([6, 30, 6 + length, 58], fill=color)
    text(img, 10 + length, 42, f"{ms} MS")
    s = CAST[who]
    img.alpha_composite(s, (W - s.width - 2, H - s.height))
    return img


def s_latency():
    return big(lag_bar(45, (224, 120, 140), "nigel")), big(lag_bar(22, (142, 209, 168), "nigel"))


def frame_graph(steady: bool) -> Image.Image:
    img = blank()
    text(img, 6, 14, "TIME PER FRAME", (161, 151, 184))
    rnd = random.Random(5)
    pts = [(6 + i * 4, 56 + (rnd.randint(-2, 2) if steady else rnd.randint(-18, 18))) for i in range(26)]
    ImageDraw.Draw(img).line(pts, fill=(142, 207, 201) if steady else (224, 120, 140), width=2)
    s = CAST["sgt"]
    img.alpha_composite(s, (W - s.width - 2, H - s.height))
    return img


def s_fpslimit():
    return big(tag(frame_graph(False), "NO LIMIT")), big(tag(frame_graph(True), "LIMIT 141", (142, 209, 168)))


def s_resolution():
    scene = world()
    put(scene, "captain", 88)
    small = scene.resize((W // 2, H // 2), Image.BILINEAR).resize((W, H), Image.BILINEAR)
    return big(small), big(scene)


def s_display():
    scene = world()
    put(scene, "sensei", 88)
    full = big(scene)
    desk = Image.new("RGB", full.size, (40, 32, 60))
    win = full.resize((int(full.width * 0.72), int(full.height * 0.72)))
    d = ImageDraw.Draw(desk)
    x, y = 40, 30
    d.rectangle([x - 2, y - 14, x + win.width + 1, y + win.height + 1], fill=(237, 231, 246))
    d.rectangle([x + win.width - 10, y - 10, x + win.width - 4, y - 4], fill=(224, 120, 140))
    desk.paste(win, (x, y))
    d.rectangle([0, full.height - 14, full.width, full.height], fill=(26, 20, 38))
    return desk, full


def s_hdr():
    scene = world(glow=True)
    put(scene, "deputy", 88)
    full = big(scene)
    dull = ImageEnhance.Contrast(ImageEnhance.Color(full).enhance(0.6)).enhance(0.75)
    vivid = ImageEnhance.Contrast(ImageEnhance.Color(full).enhance(1.3)).enhance(1.15)
    return dull, vivid


def s_brightness():
    scene = world()
    put(scene, "talon", 88)
    full = big(scene)
    dark = ImageEnhance.Brightness(full).enhance(0.4)
    return dark, full


def s_crowd():
    low = world()
    put(low, "sensei", 84)
    high = world()
    for who, cx, feet in (("sgt", 62, 80), ("ohms", 98, 80), ("filly", 136, 82), ("captain", 20, 94),
                          ("talon", 46, 94), ("sensei", 74, 94), ("earl", 104, 94), ("nigel", 134, 95)):
        put(high, who, cx, feet=feet)
        if who == "filly":
            put(high, "deputy", cx, feet=feet - 12, shadow=False)
    return big(low), big(high)


def s_preset():
    low = world(distance=False, textures=False, shade=False, water=False, grid=False, trees=False)
    put(low, "sensei", 84, shadow=False)
    high = world(glow=True, lit=True)
    put(high, "sensei", 84)
    put(high, "deputy", 104)
    return big(low), big(high)


SCENES = {
    "shadows": s_shadows, "textures": s_textures, "filtering": s_filtering, "aa": s_aa,
    "upscale": s_upscale, "framegen": s_framegen, "raytracing": s_raytracing, "reflections": s_reflections,
    "ao": s_ao, "distance": s_distance, "foliage": s_foliage, "volumetrics": s_volumetrics,
    "effects": s_effects, "motionblur": s_motionblur, "dof": s_dof, "grain": s_grain, "post": s_post,
    "vsync": s_vsync, "latency": s_latency, "fpslimit": s_fpslimit, "resolution": s_resolution,
    "display": s_display, "hdr": s_hdr, "brightness": s_brightness, "crowd": s_crowd, "preset": s_preset,
}


def main() -> None:
    OUT.mkdir(exist_ok=True)
    for name, draw in SCENES.items():
        low, high = draw()
        low.convert("RGB").save(OUT / f"{name}-low.png", optimize=True)
        high.convert("RGB").save(OUT / f"{name}-high.png", optimize=True)
    print(f"{len(SCENES)} Dojo scenes written to {OUT}")


if __name__ == "__main__":
    main()
