"""Builds Master RAMen's chest-up pixel art for the "Can I run it?" tab (original design).

Every frame has the same size, so the app can switch frames without a jump.
The visor is a small screen: his eyes glow on it. Eye color follows the result:
mint (neutral), green (runs well), gold (yes, but...), coral (will not run well).

Outputs:
  ../src/SettingsSensei.App/Art/SenseiBustArt.cs   the frames as data for the app
  bust_preview.png                                  all frames side by side (preview, not in the app)
"""
from PIL import Image

W, H = 48, 48

PAL = {
    "K": (18, 15, 26),      # outline
    "S": (232, 184, 138),   # skin
    "s": (192, 138, 95),    # skin shadow
    "W": (242, 238, 248),   # white hair, mustache, cloak
    "w": (185, 174, 207),   # white shadow
    "H": (224, 120, 140),   # headband (coral)
    "R": (155, 127, 209),   # robe
    "r": (110, 87, 163),    # robe shadow
    "G": (233, 184, 114),   # gold
    "g": (107, 191, 154),   # RAM circuit board
    "k": (42, 34, 56),      # chips, mouth
    "D": (30, 36, 48),      # visor screen
    "V": (142, 207, 201),   # eyes: mint (neutral)
    "E": (142, 209, 168),   # eyes: green
    "Y": (233, 184, 114),   # eyes: gold
    "C": (224, 120, 140),   # eyes: coral
    "d": (70, 96, 104),     # dim visor dots
    "B": (158, 196, 230),   # sparkle (baby blue)
    # holiday costumes
    "x": (214, 52, 52),     # red
    "X": (150, 30, 50),     # cape red
    "n": (40, 20, 40),      # cape dark
    "P": (230, 70, 110),    # heart pink
    "q": (58, 160, 80),     # green
    "Q": (30, 110, 55),     # dark green
    "b": (50, 90, 200),     # flag blue
    "o": (240, 130, 40),    # autumn orange
    "z": (40, 34, 40),      # pilgrim hat
    "Z": (20, 16, 20),      # hat band
    "f": (244, 170, 190),   # inner ear pink
    "y": (250, 210, 70),    # party yellow
    "m": (240, 90, 140),    # party pink
}

# Holiday costume drawn by frame() ("" = normal). See make_holiday_art.py for the full-body costumes.
COSTUME = ""
HOLIDAYS = ["halloween", "christmas", "newyear", "valentine", "stpatrick", "easter", "july4", "thanksgiving"]


class Canvas:
    def __init__(self):
        self.g = [["."] * W for _ in range(H)]

    def p(self, x, y, c):
        if 0 <= x < W and 0 <= y < H:
            self.g[y][x] = c

    def r(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.p(x, y, c)


def torso(c: Canvas, drop: int = 0):
    """Shoulders, white cloak, lavender robe and the RAM-chip emblem. drop lowers the shoulders (sad)."""
    for y in range(28 + drop, H):
        i = y - 28 - drop
        x0 = max(6, 15 - i * 2)
        x1 = min(41, 32 + i * 2)
        c.r(x0, y, x1, y, "W")
        c.r(x1 - 1, y, x1, y, "w")
    # robe V-neck
    for y in range(28 + drop, H):
        i = y - 28 - drop
        half = min(4, 1 + i // 2)
        c.r(23 - half, y, 24 + half, y, "R")
        c.p(24 + half, y, "r")
    # cloak creases
    for y in range(37 + drop, H, 3):
        c.p(12, y, "w")
        c.p(35, y, "w")
    # RAM-chip emblem on the chest
    y0 = 39 + drop
    c.r(19, y0, 28, y0 + 4, "g")
    c.r(20, y0 + 1, 22, y0 + 2, "k")
    c.r(25, y0 + 1, 27, y0 + 2, "k")
    for x in range(19, 29, 2):
        c.p(x, y0 + 4, "G")


EYES = {
    # (left eye pixels, right eye pixels), relative to the visor top-left (x=15, y=13)
    "open":  ([(5, 2), (6, 2), (7, 2), (5, 1), (6, 1), (7, 1)], [(11, 2), (12, 2), (13, 2), (11, 1), (12, 1), (13, 1)]),
    "blink": ([(5, 2), (6, 2), (7, 2)], [(11, 2), (12, 2), (13, 2)]),
    "happy": ([(4, 2), (5, 1), (6, 0), (7, 1), (8, 2)], [(10, 2), (11, 1), (12, 0), (13, 1), (14, 2)]),
    "sad":   ([(4, 1), (5, 1), (6, 2), (7, 2), (8, 3)], [(10, 3), (11, 2), (12, 2), (13, 1), (14, 1)]),
    "lookL": ([(4, 2), (5, 2), (6, 2), (4, 1), (5, 1), (6, 1)], [(10, 2), (11, 2), (12, 2), (10, 1), (11, 1), (12, 1)]),
    "lookR": ([(6, 2), (7, 2), (8, 2), (6, 1), (7, 1), (8, 1)], [(12, 2), (13, 2), (14, 2), (12, 1), (13, 1), (14, 1)]),
    "soso":  ([(5, 2), (6, 2), (7, 2)], [(10, 2), (11, 1), (12, 0), (13, 1), (14, 2)]),
}


def head(c: Canvas, dx=0, dy=0, eyes="open", eye_color="V", mouth="closed", think=None):
    o = lambda x, y, col: c.p(x + dx, y + dy, col)
    rr = lambda x0, y0, x1, y1, col: c.r(x0 + dx, y0 + dy, x1 + dx, y1 + dy, col)
    # neck
    rr(21, 25, 26, 29, "S"); rr(26, 25, 26, 29, "s")
    # top-knot with coral tie
    rr(22, 1, 25, 5, "W"); o(25, 2, "w"); o(25, 3, "w"); rr(22, 6, 25, 6, "H")
    # head
    rr(16, 7, 31, 24, "S"); rr(31, 8, 31, 24, "s")
    for x, y in ((16, 7), (31, 7), (16, 24), (31, 24)):
        o(x, y, ".")
    # white hair cap and side hair
    rr(17, 7, 30, 8, "W"); rr(16, 8, 16, 9, "W"); rr(31, 8, 31, 9, "w")
    rr(14, 11, 15, 21, "W"); rr(32, 11, 33, 21, "w")
    # headband with a tail that flows to the right
    rr(16, 10, 31, 11, "H")
    rr(32, 10, 34, 11, "H"); rr(34, 12, 35, 15, "H"); o(36, 16, "H")
    # visor screen
    rr(15, 13, 32, 16, "D")
    o(15, 13, "w"); o(32, 13, "w"); o(15, 16, "w"); o(32, 16, "w")
    if think is not None:
        for i, x in enumerate((19, 23, 27)):
            rr(x, 14, x + 1, 15, eye_color if i == think else "d")
    else:
        left, right = EYES[eyes]
        for x, y in left + right:
            o(15 + x, 13 + y, eye_color)
    # nose
    o(23, 18, "s"); o(24, 18, "s")
    # mouth
    if mouth == "open":
        rr(22, 21, 25, 22, "k"); o(23, 22, "H"); o(24, 22, "H")
    else:
        rr(22, 21, 25, 21, "k")
    # Fu Manchu mustache: over the mouth and long ends that fall onto the chest
    rr(19, 20, 28, 20, "W"); o(22, 20, "w"); o(25, 20, "w")
    rr(19, 21, 20, 33, "W"); rr(27, 21, 28, 33, "W")
    o(20, 33, "w"); o(28, 33, "w"); o(19, 34, "w"); o(28, 34, "w")


def arm(c: Canvas, pose: str, tilt: int = 0):
    if pose == "staff":       # his RAM-stick staff raised high: victory (viewer's right)
        c.r(36, 27, 40, 34, "W"); c.r(40, 27, 40, 34, "w")      # sleeve at the shoulder
        c.r(37, 20, 40, 26, "W"); c.r(40, 20, 40, 26, "w")      # raised forearm
        c.r(41, 1, 42, 30, "g")                                  # the RAM stick
        for y0 in (5, 10, 24):
            c.r(41, y0, 42, y0 + 2, "k")
        c.r(41, 1, 42, 2, "V")                                   # glowing tip
        c.r(41, 29, 42, 30, "G")
        c.r(37, 15, 43, 19, "S"); c.r(43, 15, 43, 19, "s")      # fist around the stick
        c.r(41, 16, 42, 18, "S")
    elif pose == "flat":      # open hand in front of the chest, rocking: so-so
        c.r(31, 32, 38, 38, "W"); c.r(31, 38, 38, 38, "w")      # sleeve
        if tilt == 0:   # thumb side up
            c.r(38, 31, 44, 34, "S"); c.r(38, 34, 44, 34, "s"); c.r(39, 29, 40, 30, "S")
        else:           # little-finger side up
            c.r(38, 33, 44, 36, "S"); c.r(38, 36, 44, 36, "s"); c.r(43, 31, 44, 32, "S")
    elif pose == "grip":      # both hands on the floor edge (row 18): he peeks up and pulls himself up
        for x0 in (6, 36):
            c.r(x0 + 1, 19, x0 + 5, 24, "W"); c.r(x0 + 5, 19, x0 + 5, 24, "w")   # sleeves
            c.r(x0, 15, x0 + 6, 18, "S"); c.r(x0, 18, x0 + 6, 18, "s")           # hands flat on the floor
            for f in range(x0, x0 + 7, 2):
                c.p(f, 15, "s")                                                 # finger gaps
    elif pose == "chin":      # hand on the mustache: thinking
        c.r(29, 29, 35, 36, "W"); c.r(35, 29, 35, 36, "w")
        c.r(27, 25, 31, 28, "S"); c.r(31, 25, 31, 28, "s")


def sparkles(c: Canvas, step: int):
    spots = [(6, 9), (46, 6), (4, 22)] if step == 0 else [(9, 3), (37, 4), (6, 15)]
    for x, y in spots:
        c.p(x, y, "B"); c.p(x - 1, y, "G"); c.p(x + 1, y, "G"); c.p(x, y - 1, "G"); c.p(x, y + 1, "G")


def outline(c: Canvas):
    g = c.g
    out = [row[:] for row in g]
    sparkle = {"B"}
    for y in range(H):
        for x in range(W):
            if g[y][x] != ".":
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                xx, yy = x + dx, y + dy
                if 0 <= xx < W and 0 <= yy < H and g[yy][xx] not in (".",) and not (
                        g[yy][xx] == "G" and any(
                            0 <= xx + a < W and 0 <= yy + b < H and g[yy + b][xx + a] in sparkle
                            for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))):
                    out[y][x] = "K"
                    break
    c.g = out


def heart(c, cx, cy, col="P"):
    """5 x 4 pixel heart, top-left at (cx, cy)."""
    for x, y in ((0, 0), (1, 0), (3, 0), (4, 0)):
        c.p(cx + x, cy + y, col)
    c.r(cx, cy + 1, cx + 4, cy + 1, col); c.r(cx + 1, cy + 2, cx + 3, cy + 2, col); c.p(cx + 2, cy + 3, col)


def shamrock(c, cx, cy):
    for x, y in ((-2, 0), (2, 0), (0, -2)):
        c.r(cx + x - 1, cy + y - 1, cx + x, cy + y, "q")
    c.p(cx, cy + 1, "Q"); c.p(cx, cy + 2, "Q")


def top_hat(c, dx, dy, body, band, buckle="G"):
    """Covers the top-knot: crown rows 0-6, brim rows 7-8."""
    c.r(17 + dx, 0 + dy, 30 + dx, 6 + dy, body)
    c.r(14 + dx, 7 + dy, 33 + dx, 8 + dy, body)
    c.r(17 + dx, 4 + dy, 30 + dx, 5 + dy, band)
    c.r(22 + dx, 3 + dy, 25 + dx, 6 + dy, buckle); c.r(23 + dx, 4 + dy, 24 + dx, 5 + dy, band)


def costume(c, dx, dy, pose, drop):
    """Holiday layer over the head and chest. Hats replace the top-knot so they fit in the frame."""
    h = COSTUME
    o = lambda x, y, col: c.p(x + dx, y + dy, col)
    rr = lambda x0, y0, x1, y1, col: c.r(x0 + dx, y0 + dy, x1 + dx, y1 + dy, col)
    clear_knot = lambda: rr(21, 0, 26, 6, ".")
    if h == "halloween":   # vampire collar beside the head, fangs
        for i, y in enumerate(range(14, 30)):
            w = min(5, 1 + i // 3)
            c.r(13 - w, y + drop, 13, y + drop, "X"); c.p(13 - w, y + drop, "n")
            c.r(34, y + drop, 34 + w, y + drop, "X"); c.p(34 + w, y + drop, "n")
        o(22, 22, "W"); o(25, 22, "W")
    elif h == "christmas":  # Santa hat leaning right, white fur band and pom-pom
        clear_knot()
        for y in range(0, 8):
            x0 = 18 + (8 - y) // 2
            x1 = 29 + (8 - y)
            rr(x0, y, min(x1, 36), y, "x")
        rr(15, 6, 32, 8, "W"); rr(15, 8, 32, 8, "w")
        rr(36, 0, 39, 3, "W"); o(39, 3, "w")
        if pose == "staff":   # candy-cane stripes on the RAM stick
            for y in range(1, 31, 4):
                c.r(41, y, 42, y + 1, "x")
    elif h == "newyear":    # striped party hat on the top-knot
        clear_knot()
        for y in range(1, 9):
            half = (y * 7) // 8
            rr(24 - half, y, 23 + half, y, "b" if y % 3 else ("y" if y % 2 else "m"))
        rr(22, 0, 25, 0, "y")
    elif h == "valentine":  # heart pin on the cloak and a heart tip on the RAM stick
        heart(c, 8, 33 + drop)
        if pose == "staff":
            c.r(40, 0, 43, 2, "."); heart(c, 39, 0)
        o(17, 9, "P"); o(30, 9, "P")
    elif h == "stpatrick":  # green top hat, shamrock pin
        clear_knot(); top_hat(c, dx, dy, "Q", "q")
        shamrock(c, 10, 34 + drop)
    elif h == "easter":     # bunny ears instead of the top-knot
        clear_knot()
        for x in (18, 27):
            rr(x, 0, x + 3, 8, "W"); rr(x + 1, 1, x + 2, 7, "f"); rr(x + 3, 1, x + 3, 8, "w")
    elif h == "july4":      # flag pin on the cloak
        c.r(8, 32 + drop, 16, 37 + drop, "W")
        for y in range(32, 38, 2):
            c.r(8, y + drop, 16, y + drop, "x")
        c.r(8, 32 + drop, 11, 34 + drop, "b"); c.p(9, 33 + drop, "W")
    elif h == "thanksgiving":  # pilgrim hat, autumn leaf pin
        clear_knot(); top_hat(c, dx, dy, "z", "Z")
        for x, y in ((9, 34), (10, 34), (11, 35), (9, 35), (10, 35), (10, 36), (11, 33)):
            c.p(x, y + drop, "o")


def frame(dx=0, dy=0, eyes="open", eye_color="V", mouth="closed", pose=None, tilt=0, think=None,
          drop=0, sparkle=None, tear=None):
    c = Canvas()
    torso(c, drop)
    head(c, dx, dy, eyes, eye_color, mouth, think)
    if pose:
        arm(c, pose, tilt)
    if COSTUME:
        costume(c, dx, dy, pose, drop)
    outline(c)
    if sparkle is not None:
        sparkles(c, sparkle)
    if tear is not None:        # one pixel tear that falls from under the visor
        c.p(17 + dx, 17 + dy + tear, "B")
    return ["".join(row) for row in c.g]


def smoke(step: int):
    """A pixel smoke puff over the whole frame: 0 small, 1 big, 2 breaking up, 3 last wisps."""
    c = Canvas()
    puffs = {
        0: [(24, 30, 7), (16, 34, 5), (32, 34, 5)],
        1: [(24, 24, 11), (12, 30, 9), (36, 30, 9), (18, 14, 8), (31, 14, 8), (24, 38, 9)],
        2: [(10, 24, 7), (38, 24, 7), (16, 10, 6), (33, 9, 6), (24, 40, 6), (24, 22, 5)],
        3: [(6, 18, 3), (42, 16, 3), (14, 5, 3), (36, 4, 2), (24, 44, 3)],
    }[step]
    for cx, cy, rad in puffs:
        for y in range(cy - rad, cy + rad + 1):
            for x in range(cx - rad, cx + rad + 1):
                if (x - cx) ** 2 + (y - cy) ** 2 <= rad * rad:
                    c.p(x, y, "W")
    for cx, cy, rad in puffs:     # lavender shade on the lower right of each puff
        for y in range(cy, cy + rad + 1):
            for x in range(cx, cx + rad + 1):
                if rad * rad * 0.45 <= (x - cx) ** 2 + (y - cy) ** 2 <= rad * rad and c.g[y % H][x % W] == "W":
                    c.p(x, y, "w")
    outline(c)
    return ["".join(row) for row in c.g]


def build_frames():
  return {
    # neutral
    "idle": frame(),
    "blink": frame(eyes="blink"),
    "talk": frame(mouth="open"),
    # thinking: dots run across the visor
    "think0": frame(think=0, pose="chin"),
    "think1": frame(think=1, pose="chin"),
    "think2": frame(think=2, pose="chin"),
    # green: thumbs up, nodding, sparkles
    "cheer0": frame(eyes="happy", eye_color="E", mouth="open", pose="staff", sparkle=0),
    "cheer1": frame(dy=2, eyes="happy", eye_color="E", mouth="closed", pose="staff", sparkle=1),
    # yellow: "yes, but...": the hand rocks
    "soso0": frame(eyes="soso", eye_color="Y", mouth="open", pose="flat", tilt=0),
    "soso1": frame(eyes="soso", eye_color="Y", mouth="closed", pose="flat", tilt=1),
    # arrival: peeks up from the floor, looks left and right, then pulls himself up
    "grip": frame(pose="grip"),
    "peekL": frame(eyes="lookL", pose="grip"),
    "peekR": frame(eyes="lookR", pose="grip"),
    # leaving: smoke puff (drawn over him)
    "smoke0": smoke(0),
    "smoke1": smoke(1),
    "smoke2": smoke(2),
    "smoke3": smoke(3),
    # red: low shoulders, head shakes slowly, sad eyes
    "sad0": frame(dx=-1, dy=2, eyes="sad", eye_color="C", mouth="open", drop=1, tear=0),
    "sad1": frame(dx=1, dy=2, eyes="sad", eye_color="C", mouth="closed", drop=1, tear=2),
  }


FRAMES = build_frames()
# Holiday versions of every frame except the smoke puff: "christmas:idle", "christmas:talk", ...
for COSTUME in HOLIDAYS:
    FRAMES.update({f"{COSTUME}:{k}": v for k, v in build_frames().items() if not k.startswith("smoke")})
COSTUME = ""


def to_image(rows):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != ".":
                img.putpixel((x, y), (*PAL[ch], 255))
    return img


def to_csharp():
    used = sorted({ch for rows in FRAMES.values() for row in rows for ch in row if ch != "."})
    parts = []
    for name, rows in FRAMES.items():
        body = "\n".join(f'            "{r}",' for r in rows)
        parts.append(f'        ["{name}"] = new[]\n        {{\n{body}\n        }},')
    colors = "\n".join(f"        ['{ch}'] = 0x{PAL[ch][0]:02X}{PAL[ch][1]:02X}{PAL[ch][2]:02X}," for ch in used)
    return (
        "// <auto-generated> by assets/make_bust.py. Do not edit by hand. </auto-generated>\n"
        "namespace SettingsSensei.App.Art;\n\n"
        "/// <summary>Master RAMen, chest up, for the \"Can I run it?\" tab. Every frame is the same size.</summary>\n"
        "public static class SenseiBustArt\n{\n"
        f"    public const int Width = {W};\n    public const int Height = {H};\n\n"
        "    public static readonly Dictionary<string, string[]> Frames = new()\n    {\n" + "\n".join(parts) + "\n    };\n\n"
        "    public static readonly Dictionary<char, int> Colors = new()\n    {\n" + colors + "\n    };\n}\n")


if __name__ == "__main__":
    sheet = Image.new("RGBA", ((W + 4) * len(FRAMES), H), (23, 19, 31, 255))
    for i, rows in enumerate(FRAMES.values()):
        sheet.alpha_composite(to_image(rows), (i * (W + 4), 0))
    sheet.resize((sheet.width * 4, sheet.height * 4), Image.NEAREST).save("bust_preview.png")
    with open("../src/SettingsSensei.App/Art/SenseiBustArt.cs", "w") as f:
        f.write(to_csharp())
