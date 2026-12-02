"""Draws the Setting Dojo pictures: one small pixel scene per graphics setting, low and high.

The pictures only show the idea of a setting. They use no game art. Run from the repo root:

    python assets/make_dojo.py

Output: assets/dojo/<scene>-low.png and assets/dojo/<scene>-high.png (320 x 192 pixels).
"""
from __future__ import annotations

import random
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

W, H = 80, 48          # the scene in "game pixels"
SCALE = 4              # each game pixel is 4 x 4 screen pixels
OUT = Path(__file__).resolve().parent / "dojo"

SKY_TOP, SKY_LOW = (84, 110, 178), (170, 196, 228)
SUN = (255, 222, 120)
MOUNTAIN, MOUNTAIN_FAR = (96, 104, 140), (128, 138, 170)
GRASS, GRASS_DARK, GRASS_LIGHT = (86, 140, 72), (62, 108, 54), (122, 176, 92)
WALL, WALL_LINE, ROOF, DOOR, WINDOW = (204, 166, 124), (170, 132, 96), (148, 62, 66), (98, 64, 48), (255, 230, 150)
TRUNK, LEAVES, LEAVES_DARK = (110, 76, 52), (70, 128, 66), (50, 98, 52)
WATER = (74, 112, 168)
SHADOW = (40, 70, 40)
CLOTH, SKIN, BELT = (240, 238, 246), (236, 190, 150), (120, 80, 160)
HORIZON = 27


# ---------- Scene parts ----------

def sky(img: Image.Image) -> None:
    d = ImageDraw.Draw(img)
    for y in range(HORIZON):
        t = y / HORIZON
        d.line([(0, y), (W, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(SKY_TOP, SKY_LOW)))
    d.ellipse([62, 4, 70, 12], fill=SUN)


def mountains(img: Image.Image, far: bool = True) -> None:
    d = ImageDraw.Draw(img)
    if far:
        d.polygon([(0, HORIZON), (10, 17), (22, HORIZON)], fill=MOUNTAIN_FAR)
        d.polygon([(52, HORIZON), (66, 15), (80, HORIZON)], fill=MOUNTAIN_FAR)
    d.polygon([(14, HORIZON), (30, 19), (46, HORIZON)], fill=MOUNTAIN)


def far_trees(img: Image.Image) -> None:
    d = ImageDraw.Draw(img)
    for x in (4, 9, 40, 46, 72, 76):
        d.rectangle([x, HORIZON - 3, x + 1, HORIZON], fill=LEAVES_DARK)
        d.point((x, HORIZON - 4), fill=LEAVES_DARK)


def ground(img: Image.Image, detailed: bool = True, seed: int = 1) -> None:
    d = ImageDraw.Draw(img)
    d.rectangle([0, HORIZON, W, H], fill=GRASS)
    if detailed:
        rnd = random.Random(seed)
        for _ in range(140):
            x, y = rnd.randrange(W), rnd.randrange(HORIZON + 1, H)
            d.point((x, y), fill=rnd.choice([GRASS_DARK, GRASS_LIGHT]))


def house(img: Image.Image, detailed: bool = True, smooth_roof: bool = False) -> None:
    d = ImageDraw.Draw(img)
    d.rectangle([8, 22, 24, 33], fill=WALL)
    if detailed:
        for y in range(24, 33, 2):
            d.line([(8, y), (24, y)], fill=WALL_LINE)
            for x in range(8 + (y // 2 % 2) * 2, 25, 4):
                d.point((x, y + 1), fill=WALL_LINE)
    if not smooth_roof:
        d.polygon([(6, 22), (16, 14), (26, 22)], fill=ROOF)
    d.rectangle([14, 27, 17, 33], fill=DOOR)
    d.rectangle([10, 25, 12, 27], fill=WINDOW)
    d.rectangle([20, 25, 22, 27], fill=WINDOW)


def tree(img: Image.Image, x: int = 56, detailed: bool = True) -> None:
    d = ImageDraw.Draw(img)
    d.rectangle([x, 26, x + 2, 34], fill=TRUNK)
    d.ellipse([x - 6, 14, x + 8, 28], fill=LEAVES)
    if detailed:
        for dx, dy in ((-3, 17), (2, 16), (4, 21), (-4, 23), (0, 24), (5, 18)):
            d.point((x + dx, dy), fill=LEAVES_DARK)


def hero(img: Image.Image, x: int = 38, y: int = 30) -> None:
    """Master RAMen's student: a small figure in a white cloak."""
    d = ImageDraw.Draw(img)
    d.rectangle([x + 1, y, x + 3, y + 2], fill=SKIN)
    d.rectangle([x, y + 3, x + 4, y + 8], fill=CLOTH)
    d.line([(x, y + 6), (x + 4, y + 6)], fill=BELT)
    d.rectangle([x + 1, y + 9, x + 1, y + 10], fill=(60, 50, 70))
    d.rectangle([x + 3, y + 9, x + 3, y + 10], fill=(60, 50, 70))


def puddle(img: Image.Image) -> None:
    ImageDraw.Draw(img).ellipse([28, 40, 50, 46], fill=WATER)


def shadows(img: Image.Image, soft: bool = False) -> None:
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    a = 110
    d.polygon([(24, 33), (34, 33), (30, 37), (22, 37)], fill=SHADOW + (a,))
    d.ellipse([54, 33, 68, 37], fill=SHADOW + (a,))
    d.ellipse([39, 40, 47, 42], fill=SHADOW + (a,))
    if soft:
        layer = layer.filter(ImageFilter.GaussianBlur(0.8))
    img.alpha_composite(layer)


def scene(*, distance=True, textures=True, shade=True, soft_shadows=False, water=True, people=1) -> Image.Image:
    img = Image.new("RGBA", (W, H))
    sky(img)
    mountains(img, far=distance)
    if distance:
        far_trees(img)
    ground(img, detailed=textures)
    if water:
        puddle(img)
    house(img, detailed=textures)
    tree(img, detailed=textures)
    if shade:
        shadows(img, soft=soft_shadows)
    hero(img)
    for i in range(1, people):
        hero(img, x=30 + i * 9 % 44 + (i // 5) * 3, y=31 + (i % 3) * 3)
    return img


def big(img: Image.Image) -> Image.Image:
    return img.convert("RGB").resize((W * SCALE, H * SCALE), Image.NEAREST)


def blend(a: Image.Image, b: Image.Image, t: float) -> Image.Image:
    return Image.blend(a.convert("RGBA"), b.convert("RGBA"), t)


def label(img: Image.Image, text: str, color=(255, 255, 255)) -> Image.Image:
    """A small tag in the top left corner of a finished (big) picture."""
    d = ImageDraw.Draw(img)
    w = 8 + 6 * len(text)
    d.rectangle([6, 6, 6 + w, 22], fill=(20, 18, 30))
    d.text((10, 8), text, fill=color)
    return img


# ---------- One function per setting: returns (low, high) as big pictures ----------

def s_shadows():
    return big(scene(shade=False)), big(scene(soft_shadows=True))


def s_textures():
    return big(scene(textures=False)), big(scene())


def s_filtering():
    def road(sharp: bool) -> Image.Image:
        img = scene(water=False)
        d = ImageDraw.Draw(img)
        d.polygon([(30, H), (50, H), (41, HORIZON), (39, HORIZON)], fill=(150, 140, 130))
        for y in range(HORIZON + 1, H, 3):
            d.point((40, y), fill=(250, 250, 240))
        if not sharp:
            top = img.crop((0, HORIZON, W, HORIZON + 12)).filter(ImageFilter.GaussianBlur(1.2))
            img.paste(top, (0, HORIZON))
        hero(img)
        return img
    return big(road(False)), big(road(True))


def s_aa():
    """Low: the roof has jagged steps. High: the same roof drawn 4x bigger and scaled down (smooth edges)."""
    k = SCALE * 4
    roof = Image.new("RGBA", (W * k, H * k), (0, 0, 0, 0))
    ImageDraw.Draw(roof).polygon([(6 * k, 22 * k), (16 * k, 14 * k), (26 * k, 22 * k)], fill=ROOF + (255,))
    no_roof = Image.new("RGBA", (W, H))
    sky(no_roof); mountains(no_roof); far_trees(no_roof); ground(no_roof); puddle(no_roof)
    house(no_roof, smooth_roof=True); tree(no_roof); shadows(no_roof); hero(no_roof)
    high = big(no_roof).convert("RGBA")
    high.alpha_composite(roof.resize(high.size, Image.LANCZOS))
    return big(scene()), high


def s_upscale():
    full = big(scene())
    soft = full.filter(ImageFilter.GaussianBlur(0.6))
    return label(full, "60 FPS"), label(soft, "95 FPS", (140, 230, 150))


def frames_strip(generated: bool) -> Image.Image:
    img = Image.new("RGB", (W * SCALE, H * SCALE), (28, 26, 40))
    d = ImageDraw.Draw(img)
    d.text((12, 34), "frames over time", fill=(200, 200, 220))
    x = 16
    for i in range(6 if generated else 3):
        real = not generated or i % 2 == 0
        box = [x, 60, x + 34, 130]
        d.rectangle(box, fill=(120, 200, 190) if real else (60, 70, 90), outline=(200, 230, 225))
        d.text((x + 6, 136), "real" if real else "made", fill=(220, 220, 230) if real else (150, 160, 190))
        x += 48 if generated else 96
    return img


def s_framegen():
    return label(frames_strip(False), "60 FPS"), label(frames_strip(True), "110 FPS, more lag", (240, 210, 120))


def s_reflections(rt: bool = False):
    low = scene(soft_shadows=rt)
    high = scene(soft_shadows=rt)
    d = ImageDraw.Draw(high)
    mirror = (120, 150, 200)
    d.rectangle([39, 41, 43, 44], fill=(200, 205, 225))      # the hero, upside down
    d.rectangle([40, 45, 42, 45], fill=(190, 160, 140))
    d.rectangle([32, 42, 36, 44], fill=(70, 110, 120))        # the tree
    d.line([(29, 41), (48, 41)], fill=mirror)
    d.point((46, 43), fill=SUN)                               # the sun
    hero(high)
    return low, high


def s_reflections_pair():
    low, high = s_reflections()
    return big(low), big(high)


def s_raytracing():
    low = scene()
    _, high = s_reflections(rt=True)
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(glow)
    d.ellipse([7, 23, 15, 30], fill=(255, 220, 140, 90))
    d.ellipse([17, 23, 25, 30], fill=(255, 220, 140, 90))
    high.alpha_composite(glow.filter(ImageFilter.GaussianBlur(1.5)))
    return big(low), big(high)


def s_ao():
    low = scene(shade=False)
    high = scene(shade=False)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rectangle([8, 32, 24, 34], fill=(0, 0, 0, 120))
    d.rectangle([22, 22, 24, 33], fill=(0, 0, 0, 70))
    d.ellipse([53, 33, 61, 36], fill=(0, 0, 0, 130))
    d.rectangle([14, 27, 17, 28], fill=(0, 0, 0, 90))
    high.alpha_composite(layer.filter(ImageFilter.GaussianBlur(0.7)))
    hero(high)
    return big(low), big(high)


def s_distance():
    low = scene(distance=False)
    fog = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(fog)
    for y in range(12, HORIZON + 3):
        d.line([(0, y), (W, y)], fill=SKY_LOW + (min(235, (y - 12) * 18),))
    low.alpha_composite(fog)
    house(low, detailed=True)
    tree(low)
    hero(low)
    return big(low), big(scene())


def s_foliage():
    def grassy(amount: int) -> Image.Image:
        img = scene(water=False)
        d = ImageDraw.Draw(img)
        rnd = random.Random(4)
        for _ in range(amount):
            x, y = rnd.randrange(W), rnd.randrange(HORIZON + 2, H)
            d.line([(x, y), (x, y - 2)], fill=GRASS_DARK)
            d.point((x + 1, y - 1), fill=GRASS_LIGHT)
        if amount > 40:
            for bx in (30, 46, 66):
                d.ellipse([bx, 34, bx + 7, 41], fill=LEAVES)
        return img
    return big(grassy(10)), big(grassy(160))


def s_volumetrics():
    low = scene()
    haze = Image.new("RGBA", (W, H), (210, 215, 230, 60))
    low.alpha_composite(haze)
    high = scene()
    rays = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(rays)
    for off in (0, 9, 18):
        d.polygon([(66 - off, 8), (70 - off, 8), (40 - off, H), (30 - off, H)], fill=(255, 240, 200, 70))
    high.alpha_composite(rays.filter(ImageFilter.GaussianBlur(1)))
    return big(low), big(high)


def s_effects():
    def fire(amount: int) -> Image.Image:
        img = scene(water=False)
        d = ImageDraw.Draw(img)
        d.rectangle([30, 41, 36, 42], fill=TRUNK)
        d.polygon([(30, 41), (33, 34), (36, 41)], fill=(240, 140, 60))
        rnd = random.Random(7)
        for _ in range(amount):
            x, y = 33 + rnd.randint(-6, 6), rnd.randint(20, 38)
            d.point((x, y), fill=rnd.choice([(255, 210, 90), (255, 150, 70), (180, 180, 190)]))
        return img
    return big(fire(3)), big(fire(60))


def s_motionblur():
    sharp = big(scene())
    acc = sharp.convert("RGBA")
    for dx in (4, 8, 12, 16):
        acc = Image.blend(acc, ImageChops.offset(sharp, dx, 0).convert("RGBA"), 0.28)
    return sharp, acc.convert("RGB")


def s_dof():
    sharp = big(scene())
    blurred = sharp.filter(ImageFilter.GaussianBlur(4))
    mask = Image.new("L", sharp.size, 255)
    ImageDraw.Draw(mask).rectangle([0, 29 * SCALE, W * SCALE, H * SCALE], fill=0)
    mask = mask.filter(ImageFilter.GaussianBlur(6))
    return sharp, Image.composite(blurred, sharp, mask)


def s_grain():
    clean = big(scene())
    noise = Image.effect_noise(clean.size, 40).convert("RGB")
    grainy = Image.blend(clean, noise, 0.18)
    r, g, b = grainy.split()
    grainy = Image.merge("RGB", (ImageChops.offset(r, 3, 0), g, ImageChops.offset(b, -3, 0)))
    return clean, grainy


def s_post():
    plain = big(scene())
    rich = ImageEnhance.Color(plain).enhance(1.35)
    glow = Image.new("RGBA", rich.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(glow)
    d.ellipse([58 * SCALE, 0, 74 * SCALE, 16 * SCALE], fill=(255, 230, 150, 120))
    d.ellipse([8 * SCALE, 23 * SCALE, 24 * SCALE, 30 * SCALE], fill=(255, 220, 140, 60))
    rich = rich.convert("RGBA")
    rich.alpha_composite(glow.filter(ImageFilter.GaussianBlur(10)))
    return plain, rich.convert("RGB")


def s_vsync():
    full = big(scene())
    torn = full.copy()
    top = full.crop((0, 0, full.width, 70))
    torn.paste(ImageChops.offset(top, 18, 0), (0, 0))
    d = ImageDraw.Draw(torn)
    d.line([(0, 70), (full.width, 70)], fill=(255, 255, 255))
    return label(torn, "tear line"), label(full, "+ input lag", (240, 210, 120))


def lag_bar(ms: int, color) -> Image.Image:
    img = Image.new("RGB", (W * SCALE, H * SCALE), (28, 26, 40))
    d = ImageDraw.Draw(img)
    d.text((16, 40), "click", fill=(220, 220, 230))
    d.text((16, 110), "on screen", fill=(220, 220, 230))
    length = int(ms * 4.5)
    d.rectangle([16, 70, 16 + length, 96], fill=color)
    d.text((22 + length, 76), f"{ms} ms", fill=(230, 230, 240))
    return img


def s_latency():
    return lag_bar(45, (220, 110, 110)), lag_bar(22, (120, 200, 150))


def frame_graph(steady: bool) -> Image.Image:
    img = Image.new("RGB", (W * SCALE, H * SCALE), (28, 26, 40))
    d = ImageDraw.Draw(img)
    d.text((12, 34), "time per frame", fill=(200, 200, 220))
    rnd = random.Random(5)
    pts = []
    for i in range(30):
        y = 110 + (rnd.randint(-4, 4) if steady else rnd.randint(-38, 38))
        pts.append((16 + i * 10, y))
    d.line(pts, fill=(140, 220, 200) if steady else (230, 140, 120), width=3)
    return img


def s_fpslimit():
    return label(frame_graph(False), "no limit"), label(frame_graph(True), "limit 141", (140, 230, 150))


def s_resolution():
    small = scene().resize((W // 2, H // 2), Image.BILINEAR).resize((W, H), Image.BILINEAR)
    return big(small), big(scene())


def s_display():
    full = big(scene())
    desk = Image.new("RGB", full.size, (40, 60, 90))
    win = full.resize((int(full.width * 0.72), int(full.height * 0.72)))
    d = ImageDraw.Draw(desk)
    x, y = 40, 30
    d.rectangle([x - 2, y - 14, x + win.width + 1, y + win.height + 1], fill=(230, 230, 236))
    desk.paste(win, (x, y))
    return desk, full


def s_hdr():
    full = big(scene())
    dull = ImageEnhance.Contrast(ImageEnhance.Color(full).enhance(0.7)).enhance(0.8)
    vivid = ImageEnhance.Contrast(ImageEnhance.Color(full).enhance(1.25)).enhance(1.15)
    return dull, vivid


def s_brightness():
    full = big(scene())
    return ImageEnhance.Brightness(full).enhance(0.45), full


def s_crowd():
    return big(scene(people=1)), big(scene(people=9))


def s_preset():
    low = scene(distance=False, textures=False, shade=False, water=False)
    return big(low), big(scene(soft_shadows=True))


SCENES = {
    "shadows": s_shadows, "textures": s_textures, "filtering": s_filtering, "aa": s_aa,
    "upscale": s_upscale, "framegen": s_framegen, "raytracing": s_raytracing, "reflections": s_reflections_pair,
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
