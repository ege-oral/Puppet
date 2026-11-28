"""
Cut Deniz's flat background paintings into depth layers for the 2.5D stage.

For each piece: crop a rectangle and make everything that is wallpaper/floor transparent by
flood-filling from the crop's open edges through light pixels; the thick ink outlines stop the
fill, so the object (and anything enclosed by it, e.g. window glass) stays opaque.
Also builds a clean, tileable wallpaper strip and a floor texture.

Usage:  python Tools/cut_painting.py [apartment|office|manager|all]
Output: Assets/_Project/Art/Painted/<Set>/
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BG = os.path.join(ROOT, 'Assets', '_Game', 'Art', 'Backgrounds')
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Painted')

# Each set: source painting, pieces, the clean wallpaper patch (y0, y1, x0, x1), the baseboard
# band (y0, y1), the floor line (y of the wall/floor seam) and the clean floor rows.
# Pieces: name -> (x0, y0, x1, y1, open sides, threshold). Sides: t b l r. A side where the object
# itself touches the crop edge (cut off by the painting's border, a cord going up out of frame)
# must not be seeded.
SETS = {
    'Apartment': dict(
        src='BG_Home.png',
        pieces={
            'Bed':        (0, 340, 318, 692, 'tbr', 52),
            'Nightstand': (310, 296, 478, 652, 'tblr', 52),
            'Window':     (436, 50, 900, 505, 'tblr', 52),
            'PlantShelf': (62, 34, 312, 336, 'tblr', 52),
            'Frames':     (240, 172, 398, 348, 'tblr', 52),
            'Counter':    (872, 318, 1294, 648, 'tblr', 52),
            'Shelf':      (896, 136, 1246, 334, 'tblr', 52),
            'Lamp':       (976, 0, 1134, 134, 'blr', 52),
            'Door':       (1284, 126, 1570, 672, 'tblr', 52),
            'Coat':       (1562, 186, 1672, 514, 'tlb', 52),
        },
        wall=(505, 595, 500, 850), base=(598, 630), floor_y=630, floor_rows=(700, 941),
    ),
    'Office': dict(
        src='BG_Office.png',
        pieces={
            'ExitDoor':    (22, 300, 176, 606, 'tblr', 50),
            'Board':       (210, 272, 320, 360, 'tblr', 50),
            'FilingL':     (200, 350, 334, 610, 'tblr', 50),
            'Window1':     (330, 216, 506, 438, 'tblr', 50),
            'Window2':     (542, 216, 718, 438, 'tblr', 50),
            'Window3':     (872, 216, 1046, 438, 'tblr', 50),
            'Clock':       (766, 218, 848, 298, 'tblr', 50),
            'PlantShelf':  (714, 290, 874, 424, 'tblr', 50),
            'Lamp1':       (276, 104, 494, 190, 'blr', 50),
            'Lamp2':       (628, 104, 844, 190, 'blr', 50),
            'Lamp3':       (976, 104, 1194, 190, 'blr', 50),
            'Desks1':      (230, 396, 530, 618, 'tlr', 50),
            'Desks2':      (556, 396, 846, 618, 'tlr', 50),
            'Desks3':      (870, 396, 1166, 618, 'tlr', 50),
            'FilingR':     (1040, 290, 1136, 512, 'tblr', 50),
            'Door':        (1134, 236, 1286, 606, 'tblr', 50),
            'GlassOffice': (1292, 40, 1672, 616, 'tlb', 50),
            'PlantL':      (0, 456, 80, 612, 'tbr', 50),
        },
        wall=(186, 218, 496, 626), base=(596, 612), floor_y=606, floor_rows=(680, 941),
    ),
    # The apartment's second painting (the wall to the right of the kitchen): extra pieces that go
    # into the Apartment folder (the bathroom door, the coat rack, the mirror). No wall/floor.
    'ApartmentRight': dict(
        src='BG_HomeRight.png', out='Apartment',
        pieces={
            'BathDoor':   (430, 128, 694, 634, 'tblr', 52),
            'CoatRack':   (762, 176, 1030, 518, 'tblr', 52),
            'Mirror':     (1086, 144, 1254, 436, 'tblr', 52),
        },
    ),
    # Grimsby's corner of the office: his room's furniture (no wall/floor: it shares the office's).
    # The desk is cut apart so Grimsby can stand between his chair and the desk front.
    'Manager': dict(
        src='BG_ManagerRoom.png',
        pieces={
            'MDoor':       (8, 172, 184, 668, 'tblr', 45),
            'Sconce':      (214, 186, 290, 304, 'tblr', 45),
            'Window':      (636, 0, 1170, 472, 'blr', 45),
            'Monitor':     (624, 376, 764, 500, 'tlr', 45),
            'Chair':       (882, 362, 1044, 498, 'tlr', 45),
            'DeskLamp':    (1070, 360, 1216, 502, 'tlr', 45),
            'DeskFront':   (540, 492, 1252, 664, 'tlr', 45),
            'Certificate': (1186, 168, 1290, 312, 'tblr', 45),
            'Safe':        (1286, 106, 1522, 638, 'tblr', 45),
            'CoatStand':   (1534, 288, 1654, 650, 'tblr', 45),
        },
    ),
}


def cutout(img, L, x0, y0, x1, y1, sides, thr):
    rgb = img[y0:y1, x0:x1]
    lum = L[y0:y1, x0:x1]
    passable = lum > thr
    lab, n = ndimage.label(passable)
    seeds = set()
    edges = {'t': lab[0, :], 'b': lab[-1, :], 'l': lab[:, 0], 'r': lab[:, -1]}
    for s in sides:
        seeds.update(int(v) for v in np.unique(edges[s]) if v != 0)
    background = np.isin(lab, list(seeds))
    opaque = ~background
    olab, on = ndimage.label(opaque)
    if on:
        sizes = ndimage.sum(np.ones_like(olab), olab, range(1, on + 1))
        keep = np.zeros(on + 1, bool)
        keep[1:] = sizes >= max(600, 0.12 * sizes.max())  # the object, not neighbours' fragments
        opaque = keep[olab]
    opaque = ndimage.binary_closing(opaque, iterations=2)
    alpha = Image.fromarray((opaque * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    out = Image.fromarray(rgb.astype(np.uint8)).convert('RGBA')
    out.putalpha(alpha)
    return out


def wallpaper(img, wall, base, floor_y):
    """A clean wall strip. The stripes are vertical, so the wall is rebuilt from the stripe
    profile (median colour of each column of a clean patch), repeated down the wall, plus paper
    grain and a darker top; the painted baseboard goes at the bottom. Width snapped to whole
    stripe periods so it tiles."""
    y0, y1, x0, x1 = wall
    patch = img[y0:y1, x0:x1].astype(float)
    basep = img[base[0]:base[1], x0:x1].astype(float)
    col = patch.mean(axis=(0, 2))
    col -= col.mean()
    ac = np.correlate(col, col, 'full')[len(col) - 1:]
    period = int(np.argmax(ac[8:60]) + 8)
    width = (patch.shape[1] // period) * period
    patch, basep = patch[:, :width], basep[:, :width]
    profile = np.median(patch, axis=0)
    rng = np.random.default_rng(7)
    h = floor_y - basep.shape[0]
    wallpx = np.repeat(profile[None, :, :], h, axis=0)
    grain = ndimage.gaussian_filter(rng.normal(0, 7, (h, width)), (2.5, 0.6))
    blotch = ndimage.gaussian_filter(rng.normal(0, 1, (h, width)), 18, mode='wrap') * 60
    wallpx += (grain + blotch)[:, :, None]
    wallpx = np.concatenate([wallpx, basep], axis=0)
    n = min(160, h)
    wallpx[:n] *= np.linspace(0.72, 1.0, n)[:, None, None]
    return Image.fromarray(np.clip(wallpx, 0, 255).astype(np.uint8)), period


def build(name):
    cfg = SETS[name]
    out = os.path.join(OUT, cfg.get('out', name))
    os.makedirs(out, exist_ok=True)
    img = np.asarray(Image.open(os.path.join(BG, cfg['src'])).convert('RGB'))
    L = img.astype(float).mean(axis=2)
    for piece, (x0, y0, x1, y1, sides, thr) in cfg['pieces'].items():
        cutout(img, L, x0, y0, x1, y1, sides, thr).save(os.path.join(out, piece + '.png'))
    if 'wall' in cfg:
        w, period = wallpaper(img, cfg['wall'], cfg['base'], cfg['floor_y'])
        w.save(os.path.join(out, 'Wall.png'))
        f0, f1 = cfg['floor_rows']
        Image.fromarray(img[f0:f1, :]).save(os.path.join(out, 'Floor.png'))
    print(name, len(cfg['pieces']), 'pieces')


if __name__ == '__main__':
    which = sys.argv[1] if len(sys.argv) > 1 else 'all'
    for n in SETS:
        if which in ('all', n.lower()):
            build(n)
