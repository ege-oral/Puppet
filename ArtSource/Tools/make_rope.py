"""Draw a seamless vertical rope tile in the hand-inked style.

usage: make_rope.py <out.png> [preview.png]
Light cream fill so the game can tint it (bronze / silver / gold). Tiles vertically.
"""
import sys
import math
import random
from PIL import Image, ImageDraw, ImageFilter

SS = 4                      # supersampling
W, H = 40, 160              # final tile size (px)
TWISTS = 4                  # strand twists per tile (must divide evenly for seamless tiling)
INK = (34, 24, 20, 255)
FILL = (244, 234, 214, 255)
SHADE = (196, 178, 150, 255)

w, h = W * SS, H * SS
left, right = 9 * SS, 31 * SS          # rope body
period = h / TWISTS
random.seed(7)


def draw_tile(d, y_off):
    # body
    d.rectangle([left, y_off - 2 * SS, right, y_off + h + 2 * SS], fill=FILL)
    # shaded right third
    d.rectangle([left + (right - left) * 0.62, y_off - 2 * SS, right, y_off + h + 2 * SS], fill=SHADE)
    for k in range(-1, TWISTS + 1):
        y0 = y_off + k * period
        # strand seam: a curved diagonal from lower-left to upper-right
        pts = []
        for i in range(21):
            t = i / 20
            x = left + (right - left) * t
            y = y0 + period * 0.62 * (1 - t) + math.sin(t * math.pi) * period * 0.10
            pts.append((x, y))
        d.line(pts, fill=INK, width=int(2.2 * SS), joint="curve")
        # crosshatch inside the shaded side of each strand
        for j in range(3):
            t = 0.66 + j * 0.1
            x = left + (right - left) * t
            y = y0 + period * 0.62 * (1 - t) + period * 0.12
            d.line([(x, y), (x + 3 * SS, y + period * 0.30)], fill=INK, width=int(1.0 * SS))
        # highlight along the strand
        hl = [(left + (right - left) * t, y0 + period * 0.62 * (1 - t) + period * 0.22) for t in (0.12, 0.25, 0.38, 0.48)]
        d.line(hl, fill=(255, 250, 238, 255), width=int(1.4 * SS))
    # wobbly outline (hand drawn)
    for edge in (left, right):
        pts = [(edge + math.sin(y / (period / 2) * math.pi * 2 + edge) * 0.6 * SS, y_off + y)
               for y in range(-2 * SS, h + 2 * SS, SS * 2)]
        d.line(pts, fill=INK, width=int(2.6 * SS))
    # a few loose fibres poking out
    for _ in range(10):
        y = y_off + random.uniform(0, h)
        side = random.choice((-1, 1))
        x = left if side < 0 else right
        d.line([(x, y), (x + side * random.uniform(2, 5) * SS, y - random.uniform(2, 6) * SS)], fill=INK, width=SS)


img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
# draw three copies offset by one tile so everything that crosses an edge wraps (seamless)
for off in (-h, 0, h):
    random.seed(7)
    draw_tile(d, off)
img = img.resize((W, H), Image.LANCZOS)
img.save(sys.argv[1])

if len(sys.argv) > 2:  # preview: 3 tiles stacked, tinted versions side by side
    prev = Image.new("RGBA", (W * 4 + 30, H * 3), (32, 26, 24, 255))
    tints = [(255, 255, 255), (205, 128, 64), (205, 212, 225), (255, 204, 77)]
    for i, tint in enumerate(tints):
        tinted = Image.new("RGBA", img.size)
        px = img.load(); tp = tinted.load()
        for yy in range(H):
            for xx in range(W):
                r, g, b, a = px[xx, yy]
                tp[xx, yy] = (r * tint[0] // 255, g * tint[1] // 255, b * tint[2] // 255, a)
        for k in range(3):
            prev.alpha_composite(tinted, (i * (W + 10), k * H))
    prev = prev.resize((prev.width * 3, prev.height * 3), Image.NEAREST)
    prev.save(sys.argv[2])
