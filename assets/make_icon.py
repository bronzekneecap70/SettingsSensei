"""Builds the Settings Sensei pixel art (original design): Master RAMen.

Outputs:
  app.ico          multi-size icon for the .exe (head-and-shoulders bust on a dark tile)
  icon.svg         the same icon for the README
  sensei_full.svg  full-body sprite with the RAM-stick bo staff (preview)
  ../src/SettingsSensei.App/Art/SenseiArt.cs  the same sprite as data for the app
It also runs fetch_font.py, which downloads the UI font (fonts/, not in the repository).
"""
from PIL import Image

import fetch_font

PAL = {  # muted vaporwave
    "K": (18, 15, 26),      # outline (dark plum)
    "S": (232, 184, 138),   # skin
    "s": (192, 138, 95),    # skin shadow
    "W": (242, 238, 248),   # white hair, mustache, cloak
    "w": (185, 174, 207),   # white shadow (lavender)
    "V": (142, 207, 201),   # visor / RGB light (mint)
    "v": (79, 143, 138),    # visor shine
    "H": (224, 120, 140),   # headband (coral)
    "R": (155, 127, 209),   # robe (lavender)
    "r": (110, 87, 163),    # robe shadow
    "G": (233, 184, 114),   # gold
    "g": (107, 191, 154),   # RAM circuit board
    "k": (42, 34, 56),      # memory chips, mouth, shoes
}


def paint(staff: bool = True) -> list[list[str]]:
    """Paints Master RAMen on a character grid and adds a 1-pixel outline. '.' is transparent."""
    w, h = 30, 44
    g = [["."] * w for _ in range(h)]

    def r(x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                g[y][x] = c

    def p(x, y, c):
        g[y][x] = c

    if staff:  # RAM stick as a bo staff
        r(3, 2, 4, 41, "g")
        for y0 in (7, 12, 17, 27, 32):
            r(3, y0, 4, y0 + 2, "k")
        r(3, 2, 4, 3, "V"); p(3, 4, "v"); p(4, 4, "v")
        r(3, 38, 4, 41, "G"); p(3, 39, "g")
    # top-knot
    r(15, 2, 17, 4, "W"); p(16, 3, "w")
    # head, headband, visor, side hair
    r(12, 5, 21, 16, "S"); p(12, 5, "."); p(21, 5, ".")
    r(21, 6, 21, 16, "s")
    r(12, 7, 21, 7, "H")
    r(12, 9, 21, 10, "V"); p(13, 10, "v"); p(20, 10, "v")
    r(11, 9, 11, 11, "W"); r(22, 9, 22, 11, "W")
    p(16, 12, "s")
    p(12, 16, "."); p(21, 16, ".")
    # Fu Manchu mustache
    r(13, 13, 20, 13, "W"); p(16, 14, "k"); p(17, 14, "k")
    r(13, 14, 13, 19, "W"); r(20, 14, 20, 19, "W"); p(13, 19, "w"); p(20, 19, "w")
    # neck
    r(15, 17, 18, 19, "S"); r(18, 17, 18, 19, "s")
    # long white cloak
    for i, y in enumerate(range(20, 40)):
        x0, x1 = 10 - i // 6, 23 + i // 6
        r(x0, y, x1, y, "W"); r(x1 - 1, y, x1, y, "w")
    r(15, 20, 18, 38, "R"); r(18, 20, 18, 38, "r")
    r(14, 27, 19, 27, "G")
    for y in range(30, 40, 3):
        p(11 - ((y - 20) // 6) + 1, y, "w")
    if staff:  # arm and hand on the staff
        r(6, 21, 10, 25, "W"); r(6, 25, 10, 25, "w")
        r(2, 23, 5, 24, "S"); p(5, 24, "s")
    r(25, 30, 26, 31, "S")
    r(11, 40, 14, 41, "k"); r(19, 40, 22, 41, "k")

    # Outline every transparent pixel that touches the figure.
    out = [row[:] for row in g]
    for y in range(h):
        for x in range(w):
            if g[y][x] != ".":
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                xx, yy = x + dx, y + dy
                if 0 <= xx < w and 0 <= yy < h and g[yy][xx] != ".":
                    out[y][x] = "K"
                    break
    # Trim empty rows and columns.
    ys = [y for y in range(h) if any(c != "." for c in out[y])]
    xs = [x for x in range(w) if any(out[y][x] != "." for y in range(h))]
    return [row[min(xs):max(xs) + 1] for row in out[min(ys):max(ys) + 1]]


def to_image(grid: list[list[str]]) -> Image.Image:
    img = Image.new("RGBA", (len(grid[0]), len(grid)), (0, 0, 0, 0))
    for y, row in enumerate(grid):
        for x, c in enumerate(row):
            if c != ".":
                img.putpixel((x, y), (*PAL[c], 255))
    return img


BG = (37, 31, 51)
BORDER = (217, 140, 179)
SIZE = 32


def build_icon() -> Image.Image:
    """Head-and-shoulders bust on a rounded dark tile with a pink border."""
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    px = img.load()
    for y in range(SIZE):
        for x in range(SIZE):
            cx, cy = min(x, SIZE - 1 - x), min(y, SIZE - 1 - y)
            if cx + cy < 2:
                continue
            edge = cx == 0 or cy == 0 or cx + cy == 2
            px[x, y] = (*(BORDER if edge else BG), 255)
    bust = to_image(paint(staff=False))
    bust = bust.crop((0, 0, bust.width, min(bust.height, SIZE - 3)))
    ox = (SIZE - bust.width) // 2
    oy = SIZE - 1 - bust.height
    img.alpha_composite(bust, (ox, oy))
    # Keep the tile border on top of the shoulders.
    for x in range(1, SIZE - 1):
        px[x, SIZE - 1] = (*BORDER, 255)
    return img


def to_svg(img: Image.Image, scale: int = 8) -> str:
    """Pixel-exact SVG: one path per color, one segment per pixel run."""
    w, h = img.size
    px = img.load()
    paths: dict[str, list[str]] = {}
    for y in range(h):
        x = 0
        while x < w:
            c = px[x, y]
            if c[3] == 0:
                x += 1
                continue
            run = 1
            while x + run < w and px[x + run, y] == c:
                run += 1
            key = f"#{c[0]:02x}{c[1]:02x}{c[2]:02x}"
            paths.setdefault(key, []).append(f"M{x} {y}h{run}v1h-{run}z")
            x += run
    body = "\n".join(f'<path fill="{k}" d="{"".join(v)}"/>' for k, v in paths.items())
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w*scale}" height="{h*scale}" '
            f'viewBox="0 0 {w} {h}" shape-rendering="crispEdges">\n{body}\n</svg>\n')


def to_csharp(grid: list[list[str]]) -> str:
    """The full-body sprite as C# data, so the app draws the exact same pixels."""
    used = sorted({c for row in grid for c in row if c != "."})
    rows = "\n".join(f'        "{"".join(r)}",' for r in grid)
    colors = "\n".join(f"        ['{c}'] = 0x{PAL[c][0]:02X}{PAL[c][1]:02X}{PAL[c][2]:02X}," for c in used)
    return (
        "// <auto-generated> by assets/make_icon.py. Do not edit by hand. </auto-generated>\n"
        "namespace SettingsSensei.App.Art;\n\n"
        "/// <summary>Master RAMen, full body. '.' is transparent; other characters map to Colors.</summary>\n"
        "public static class SenseiArt\n{\n"
        "    public static readonly string[] Rows =\n    {\n" + rows + "\n    };\n\n"
        "    public static readonly Dictionary<char, int> Colors = new()\n    {\n" + colors + "\n    };\n}\n")


if __name__ == "__main__":
    icon = build_icon()
    icon.resize((256, 256), Image.NEAREST).save(
        "app.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    with open("icon.svg", "w") as f:
        f.write(to_svg(icon))
    full = paint(staff=True)
    with open("sensei_full.svg", "w") as f:
        f.write(to_svg(to_image(full), scale=6))
    with open("../src/SettingsSensei.App/Art/SenseiArt.cs", "w") as f:
        f.write(to_csharp(full))
    fetch_font.fetch()
