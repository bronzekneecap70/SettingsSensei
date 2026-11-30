"""Master RAMen's holiday costumes (Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day,
Easter, 4th of July, Thanksgiving). Costume layers are drawn over the normal sprite in sensei_full.svg.

Run from the assets folder:  python make_holiday_art.py
Writes: ../src/SettingsSensei.App/Art/SenseiHolidayArt.cs  (the costumes as data for the app)
"""
import re
from PIL import Image, ImageDraw

def hexc(h): h = h.lstrip("#"); return tuple(int(h[i:i+2], 16) for i in (0, 2, 4))
def sensei_base():
    svg = open("sensei_full.svg").read()
    w, h = map(int, re.search(r'viewBox="0 0 (\d+) (\d+)"', svg).groups())
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for col, d in re.findall(r'<path fill="(#[0-9a-fA-F]{6})" d="([^"]+)"', svg):
        for x, y, rw, rh in re.findall(r'M(\d+) (\d+)h(\d+)v(\d+)h-\d+z', d):
            x, y, rw, rh = map(int, (x, y, rw, rh))
            for yy in range(y, y + rh):
                for xx in range(x, x + rw): im.putpixel((xx, yy), hexc(col) + (255,))
    return im

PAD = 16
class L:
    """Drawing layer in the mascot's own pixel coordinates (offset by PAD)."""
    def __init__(s, w, h): s.im = Image.new("RGBA", (w, h), (0, 0, 0, 0)); s.d = ImageDraw.Draw(s.im)
    def r(s, x0, y0, x1, y1, c): s.d.rectangle([x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD], fill=c)
    def p(s, x, y, c): s.r(x, y, x, y, c)
    def poly(s, pts, c): s.d.polygon([(x + PAD, y + PAD) for x, y in pts], fill=c)
    def ell(s, x0, y0, x1, y1, c): s.d.ellipse([x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD], fill=c)
    def line(s, pts, c, w=1): s.d.line([(x + PAD, y + PAD) for x, y in pts], fill=c, width=w)

def outlined(layer, oc):
    im = layer.copy(); px = layer.load(); out = im.load(); w, h = im.size
    for y in range(h):
        for x in range(w):
            if px[x, y][3]: continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and px[nx, ny][3]:
                    out[x, y] = oc + (255,); break
    return im

ORIGIN = [(0, 0)]

def compose(base, oc, behind=None, front=None, recolor=None):
    w, h = base.width + 2 * PAD, base.height + 2 * PAD
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    if behind:
        l = L(w, h); behind(l); out.alpha_composite(outlined(l.im, oc))
    b = base.copy()
    if recolor: recolor(b)
    out.alpha_composite(b, (PAD, PAD))
    if front:
        l = L(w, h); front(l); out.alpha_composite(outlined(l.im, oc))
    bb = out.getbbox()
    ORIGIN[0] = (PAD - bb[0], PAD - bb[1])  # where the normal sprite sits in the costume
    return out.crop(bb)

def recolor_where(img, fn):
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            c = px[x, y]
            if c[3]:
                n = fn(x, y, c[:3])
                if n: px[x, y] = n + (255,)

RED, WHITE, GREEN, DGREEN, GOLD, PINK, BROWN, ORANGE, BLACK = (214, 52, 52), (246, 244, 238), (58, 160, 80), (30, 110, 55), (240, 196, 60), (240, 120, 160), (120, 76, 40), (240, 130, 40), (28, 24, 30)
BLUE = (50, 90, 200)

def santa_hat(l, x0, x1, ybase, tipx, tipy):
    l.poly([(x0, ybase), (x1, ybase), (tipx, tipy)], RED)
    l.r(x0 - 1, ybase - 1, x1 + 1, ybase + 1, WHITE)
    l.ell(tipx - 2, tipy - 2, tipx + 2, tipy + 2, WHITE)

def party_hat(l, cx, ybase, h=10, w=4):
    l.poly([(cx - w, ybase), (cx + w, ybase), (cx, ybase - h)], (90, 120, 230))
    for i, yy in enumerate(range(ybase - h + 3, ybase, 3)):
        half = int(w * (yy - (ybase - h)) / h)
        l.r(cx - half, yy, cx + half, yy, (250, 210, 70) if i % 2 else (240, 90, 140))
    l.ell(cx - 1, ybase - h - 2, cx + 1, ybase - h, (250, 210, 70))

def top_hat(l, x0, x1, ybase, h, col, band, buckle=GOLD):
    l.r(x0 - 2, ybase - 1, x1 + 2, ybase, col)
    l.r(x0, ybase - h, x1, ybase - 1, col)
    l.r(x0, ybase - 4, x1, ybase - 3, band)
    cx = (x0 + x1) // 2
    l.r(cx - 1, ybase - 5, cx + 1, ybase - 2, buckle); l.p(cx, ybase - 4, band)

def bunny_ears(l, xa, xb, ybase, h=11):
    for x in (xa, xb):
        l.ell(x - 2, ybase - h, x + 2, ybase, WHITE)
        l.r(x, ybase - h + 3, x, ybase - 2, (244, 170, 190))

def heart(l, cx, cy, s, col):
    l.ell(cx - s, cy - s, cx, cy, col); l.ell(cx, cy - s, cx + s, cy, col)
    l.poly([(cx - s, cy - s // 2 + 1), (cx + s, cy - s // 2 + 1), (cx, cy + s)], col)

def shamrock(l, cx, cy, col=GREEN):
    for dx, dy in ((-2, 0), (2, 0), (0, -2)): l.ell(cx + dx - 1, cy + dy - 1, cx + dx + 1, cy + dy + 1, col)
    l.r(cx, cy + 1, cx, cy + 3, DGREEN)

def flag(l, x, y, w=8, h=6):
    l.r(x - 1, y, x - 1, y + h + 9, BROWN)
    for i in range(h): l.r(x, y + i, x + w, y + i, RED if i % 2 == 0 else WHITE)
    l.r(x, y, x + 3, y + 2, BLUE); l.p(x + 1, y + 1, WHITE)

def coin(l, x, y): l.ell(x - 2, y - 2, x + 2, y + 2, GOLD); l.p(x, y, (200, 150, 40))

# ---- Sensei (27x42). Head top rows 0-5 x10-21, staff x1-4, right hand x24-26 rows 37-38.
def sensei(h):
    b = sensei_base(); oc = (18, 15, 26)
    def candy(img):
        recolor_where(img, lambda x, y, c: (RED if (y // 3) % 2 else WHITE) if 2 <= x <= 3 and y <= 45 and c != (18, 15, 26) else None)
    if h == "halloween":
        def behind(l):
            l.poly([(6, 18), (22, 18), (28, 40), (0, 40)], (40, 20, 40))
            l.poly([(8, 19), (20, 19), (25, 39), (3, 39)], (150, 30, 50))
        def front(l):
            l.poly([(7, 18), (10, 18), (8, 11)], (150, 30, 50)); l.poly([(20, 18), (23, 18), (22, 11)], (150, 30, 50))
            l.p(14, 15, WHITE); l.p(17, 15, WHITE)  # fangs
        return compose(b, oc, behind, front)
    if h == "christmas":
        return compose(b, oc, front=lambda l: (santa_hat(l, 10, 21, 5, 25, -6), l.r(2, -4, 3, 0, RED), l.r(3, -5, 6, -4, WHITE), l.r(6, -4, 7, -2, RED)), recolor=candy)
    if h == "newyear":
        return compose(b, oc, front=lambda l: party_hat(l, 16, 3, 11, 4))
    if h == "valentine":
        return compose(b, oc, front=lambda l: (heart(l, 26, 33, 4, (230, 70, 110)), l.r(23, 36, 29, 37, GOLD)))
    if h == "stpatrick":
        return compose(b, oc, front=lambda l: (top_hat(l, 11, 20, 5, 10, DGREEN, (20, 60, 30)), coin(l, 26, 36), shamrock(l, 9, 22)))
    if h == "easter":
        return compose(b, oc, front=lambda l: bunny_ears(l, 13, 19, 3))
    if h == "july4":
        return compose(b, oc, front=lambda l: flag(l, 27, 24))
    if h == "thanksgiving":
        return compose(b, oc, front=lambda l: top_hat(l, 11, 20, 5, 9, (40, 34, 40), (20, 16, 20), GOLD))
    return compose(b, oc)


# ---------------- write the C# data file ----------------
HOLIDAYS = ["halloween", "christmas", "newyear", "valentine", "stpatrick", "easter", "july4", "thanksgiving"]
NAMES = {"halloween": "Halloween", "christmas": "Christmas", "newyear": "NewYear", "valentine": "Valentine",
         "stpatrick": "StPatrick", "easter": "Easter", "july4": "July4", "thanksgiving": "Thanksgiving"}
CHARS = "ABCDEFIJLMNOPQTUXYZabcdefhijlmnopqtuxyz0123456789@#$%&*+=?!<>"

def main():
    palette = {}  # rgb -> char, shared by all costumes
    sprites = {}
    origins = {}
    for h in HOLIDAYS:
        im = sensei(h).convert("RGBA")
        rows = []
        for y in range(im.height):
            row = ""
            for x in range(im.width):
                r, g, b, a = im.getpixel((x, y))
                if a < 128: row += "."; continue
                if (r, g, b) not in palette: palette[(r, g, b)] = CHARS[len(palette)]
                row += palette[(r, g, b)]
            rows.append(row)
        sprites[h] = rows
        origins[h] = ORIGIN[0]
    out = ["// <auto-generated> by assets/make_holiday_art.py. Do not edit by hand. </auto-generated>",
           "namespace SettingsSensei.App.Art;", "",
           "/// <summary>Master RAMen's holiday costumes. '.' is transparent; other characters map to Colors.</summary>",
           "public static class SenseiHolidayArt", "{"]
    for h in HOLIDAYS:
        out.append(f"    public static readonly string[] {NAMES[h]} =")
        out.append("    {")
        out += [f'        "{r}",' for r in sprites[h]]
        out.append("    };")
        out.append("")
    out.append("    /// <summary>Where the normal 27 x 42 sprite starts inside each costume (x, y).</summary>")
    out.append("    public static readonly Dictionary<string, (int X, int Y)> Origins = new()")
    out.append("    {")
    for h in HOLIDAYS:
        out.append(f'        ["{NAMES[h]}"] = ({origins[h][0]}, {origins[h][1]}),')
    out.append("    };")
    out.append("")
    out.append("    public static readonly Dictionary<char, int> Colors = new()")
    out.append("    {")
    for (r, g, b), c in sorted(palette.items(), key=lambda kv: kv[1]):
        out.append(f"        ['{c}'] = 0x{r:02X}{g:02X}{b:02X},")
    out.append("    };")
    out.append("}")
    with open("../src/SettingsSensei.App/Art/SenseiHolidayArt.cs", "w", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    print("ok", {h: (len(sprites[h][0]), len(sprites[h]), origins[h]) for h in HOLIDAYS}, len(palette), "colors")

if __name__ == "__main__":
    main()
