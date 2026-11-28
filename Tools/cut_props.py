"""
Cut a sheet of props drawn on a dark background into separate transparent PNGs.

The background (near-black with a soft glow) is flood-filled from the crop's edges through dark
pixels; what's left is the object. The dark ink outline gets swallowed by that fill, so the kept
shape is grown back by a few pixels to restore it.

Usage:  python Tools/cut_props.py
"""
import os
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'Assets', '_Game', 'Art', 'Props', 'Vintage Desk Writing Essentials.png')
OUT = os.path.join(ROOT, 'Assets', '_Game', 'Art', 'Props')

# name: (x0, y0, x1, y1, dark threshold, outline px)
PIECES = {
    'Prop_LetterStack': (20, 500, 560, 800, 70, 5),
    'Prop_Inkwell':     (600, 180, 975, 820, 70, 5),
    'Prop_Nameplate':   (930, 560, 1520, 790, 70, 5),
}


def cut(img, L, x0, y0, x1, y1, thr, grow):
    """The background glow is smooth; the drawing is hatched, grainy and outlined. Keep what has
    texture (high local contrast) or is clearly bright, then fill the shape's holes."""
    rgb, lum = img[y0:y1, x0:x1], L[y0:y1, x0:x1]
    mean = ndimage.uniform_filter(lum, 7)
    var = ndimage.uniform_filter(lum * lum, 7) - mean * mean
    textured = np.sqrt(np.clip(var, 0, None)) > 5.0
    keep = textured | (lum > 110)
    keep = ndimage.binary_closing(keep, iterations=3)
    keep = ndimage.binary_fill_holes(keep)
    keep = ndimage.binary_opening(keep, iterations=2)   # drop thin specks of grain in the glow
    klab, kn = ndimage.label(keep)
    if kn:
        sizes = ndimage.sum(keep, klab, range(1, kn + 1))
        big = np.zeros(kn + 1, bool)
        big[1:] = sizes >= max(400, 0.05 * sizes.max())
        keep = big[klab]
    keep = ndimage.binary_erosion(keep, iterations=1)   # the texture window spills ~1 px past the ink
    alpha = Image.fromarray((keep * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    out = Image.fromarray(rgb.astype(np.uint8)).convert('RGBA')
    out.putalpha(alpha)
    bbox = out.getbbox()
    return out.crop(bbox) if bbox else out


def main():
    img = np.asarray(Image.open(SRC).convert('RGB'))
    L = img.astype(float).mean(axis=2)
    for name, (x0, y0, x1, y1, thr, grow) in PIECES.items():
        piece = cut(img, L, x0, y0, x1, y1, thr, grow)
        piece.save(os.path.join(OUT, name + '.png'))
        print(name, piece.size)


if __name__ == '__main__':
    main()
