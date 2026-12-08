"""Compose the world thumbnail: the 3D render, a quiet darkening of the left third, and the type."""
import os, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = sys.argv[1]
OUT = sys.argv[2]
W, H = 2400, 1800

img = Image.open(os.path.join(HERE, "render.png")).convert("RGB")
assert img.size == (W, H), img.size

# Left third: a soft darkening so the type sits on true black without a visible edge.
shade = Image.new("L", (W, H), 0)
px = shade.load()
for x in range(W):
    t = max(0.0, 1.0 - x / (W * .56))
    v = int(235 * t ** 1.5)
    for y in range(H):
        px[x, y] = v
img = Image.composite(Image.new("RGB", (W, H), (2, 2, 5)), img, shade)

# A gentle vignette.
vig = Image.new("L", (W, H), 0)
ImageDraw.Draw(vig).ellipse((-W * .25, -H * .3, W * 1.25, H * 1.3), fill=255)
vig = vig.filter(ImageFilter.GaussianBlur(260))
img = Image.composite(img, Image.new("RGB", (W, H), (0, 0, 0)), vig)

d = ImageDraw.Draw(img)
title = ImageFont.truetype(os.path.join(FONTS, "BigShoulders-Bold.ttf"), 318)
mono = ImageFont.truetype(os.path.join(FONTS, "GeistMono-Regular.ttf"), 44)
mono_b = ImageFont.truetype(os.path.join(FONTS, "GeistMono-Bold.ttf"), 44)

MARGIN = 150
WHITE = (244, 244, 248)
RED = (255, 58, 64)
CYAN = (96, 214, 255)
GREY = (150, 152, 166)

# Kicker.
y = 300
d.text((MARGIN + 4, y), "FREE UDON PREFAB", font=mono_b, fill=CYAN)
d.text((MARGIN + 4 + d.textlength("FREE UDON PREFAB  ", font=mono_b), y), "/  VRCHAT WORLDS", font=mono, fill=GREY)

# Title, stacked flush left with tight leading. The middle word carries the color of the disturbance.
y += 92
for word, color in (("PICKUP", WHITE), ("STORM", RED), ("BLOCKER", WHITE)):
    box = d.textbbox((0, 0), word, font=title)
    d.text((MARGIN - box[0], y - box[1]), word, font=title, fill=color)
    y += (box[3] - box[1]) + 46

# Rule and the factual line.
y += 26
d.rectangle((MARGIN + 4, y, MARGIN + 4 + 150, y + 6), fill=CYAN)
y += 50
d.text((MARGIN + 4, y), "Stops item-mover attacks.", font=mono, fill=WHITE)
d.text((MARGIN + 4, y + 62), "Pickups snap home and lock.", font=mono, fill=GREY)

# Maker's mark, bottom left.
d.text((MARGIN + 4, H - MARGIN - 40), "AFTER DARK CLUB", font=mono_b, fill=GREY)

os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.save(OUT.replace(".png", "@2x.png"))
img.resize((1200, 900), Image.LANCZOS).save(OUT)
img.resize((800, 600), Image.LANCZOS).save(os.path.join(HERE, "final_small.png"))
print("wrote", OUT)
