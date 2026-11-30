"""Bake the woodland floor, its vegetation clearance mask, and the loading apron.

Run with Python, Pillow and NumPy. Origins match the first ring in GameScene.
"""
from pathlib import Path
import math
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


OUT = Path(__file__).resolve().parents[2] / "Assets/Art/ForestFloor/Resources"
RADIUS = 160
SIDE = 4096
SCALE = SIDE / (2 * RADIUS)
rng = np.random.default_rng(413)
brush = random.Random(812)

# Paths converge at the mill (-28, 35), the wreck (66, 85), both roots, and the Colossus.
TRAILS = [
    (2.0, [(1,-2), (-10,6), (-16,14), (-19,26), (-28,35), (-37,39),
           (-49,54), (-67,58), (-81,76), (-86,87)]),
    (1.7, [(-28,35), (-22,53), (-31,71), (-23,91), (-15,101), (-16,123), (-6,144), (0,157)]),
    (1.9, [(2,-2), (9,-6), (19,-10), (31,-8), (40,6), (47,24), (43,42),
           (49,54), (64,72), (66,85), (78,92), (91,88), (104,91)]),
    (1.5, [(19,-10), (27,-24), (25,-43), (15,-60), (9,-68), (13,-91), (3,-110), (-1,-131), (-9,-154)]),
    (1.3, [(-10,6), (-23,1), (-38,-7), (-59,-4), (-70,-14), (-87,-19),
           (-104,-16), (-114,-28), (-138,-35)]),
]


def field(size, cells, resample=Image.Resampling.BICUBIC):
    lattice = rng.uniform(0, 255, (cells, cells)).astype("uint8")
    return np.asarray(Image.fromarray(lattice).resize((size, size), resample)).astype("float32") / 255


def spline(points):
    pts = np.array([points[0], *points, points[-1]], dtype=float)
    for i in range(len(pts) - 3):
        a, b, c, d = pts[i:i+4]
        count = int(np.linalg.norm(c - b) * 4) + 2
        for t in np.linspace(0, 1, count):
            yield .5 * ((2*b) + (-a+c)*t + (2*a-5*b+4*c-d)*t*t + (-a+3*b-3*c+d)*t*t*t)


def woodland():
    paths = Image.new("L", (SIDE, SIDE))
    pathbrush = ImageDraw.Draw(paths)
    for half_width, waypoints in TRAILS:
        for x, z in spline(waypoints):
            u, v = (RADIUS+x)*SCALE, (RADIUS-z)*SCALE
            width = half_width*SCALE * (1 + .13*math.sin(x*.65 + z*.32) + .11*math.sin(x*.12-z*.46))
            pathbrush.ellipse((u-width, v-width, u+width, v+width),fill=255)

    # Store only one bit of vegetation clearance per 0.625 metre square.
    # Unity indexes rows in world +Z order, whereas image rows start at the top.
    clearance = paths.resize((512, 512), Image.Resampling.BOX).filter(ImageFilter.MaxFilter(3))
    bits = np.flipud(np.asarray(clearance)) > 40
    (OUT / "ForestTrailClearance.bytes").write_bytes(np.packbits(bits, bitorder="little").tobytes())

    edge = np.asarray(paths.filter(ImageFilter.GaussianBlur(radius=6))).astype("float32") / 255
    loose = field(SIDE, 390)
    earth = np.clip((edge - .08 + (loose - .5)*.59)*1.24, 0, 1)
    depths = np.linspace(-1, 1, SIDE, dtype="float32")**2
    clearing = 1 - np.clip((depths[:,None] + depths[None,:]) * 31, 0, 1)
    drift = field(SIDE, 20)*.35 + field(SIDE, 72)*.32 + field(SIDE, 197)*.19 + loose*.14
    drift = np.clip((drift - .15)*1.42 + clearing*.12, 0, 1)
    grain = (field(SIDE, 520) - .5) * 12 + (field(SIDE, 1600) - .5) * 6
    moss_low, moss_high = (49,78,59), (147,146,69)
    soil_low, soil_high = (108,79,58), (179,136,82)
    image = np.empty((SIDE, SIDE, 3), dtype="uint8")
    for channel in range(3):
        grass = moss_low[channel] + drift*(moss_high[channel] - moss_low[channel]) + grain
        soil = soil_low[channel] + loose*(soil_high[channel] - soil_low[channel]) + grain*.7
        image[:,:,channel] = np.clip(grass + (soil-grass)*earth, 0, 255)
    land = Image.fromarray(image)
    paint = ImageDraw.Draw(land)
    for _ in range(225000):
        x, y = brush.randrange(SIDE-8), brush.randrange(SIDE-7)
        red, green, blue = [int(c) for c in image[y,x]]
        size = brush.uniform(.8, 3.1)
        if earth[y,x] > .65:
            # Low, angular grit embedded in the soil.
            shift = brush.choice((-14, -8, 10, 17))
            paint.polygon([(x,y), (x+size*1.1,y-size*.5), (x+size*2,y+size*.1), (x+size,y+size*.55)],
                          fill=(red+shift,green+shift,blue+shift))
        else:
            # Short paired strokes suggest blades and leaf litter from the game camera.
            shift = brush.choice((-12, -8, 8, 14))
            paint.polygon([(x,y), (x+size*.45,y-size*1.3), (x+size*.47,y-size*.18),
                           (x+size*1.05,y-size*.7), (x+size*.70,y)],
                          fill=(red+shift,green+shift,blue+shift//2))
    land.quantize(colors=224, dither=Image.Dither.NONE).save(OUT / "ForestFloorPaint.png", optimize=True)


def loading_apron():
    size = 1024
    yy,xx = np.mgrid[:size,:size]
    cx = cy = size/2
    radius = np.hypot(xx-cx, yy-cy)
    warm = field(size, 5)*.62 + field(size, 21)*.38
    mottling = (field(size, 155) - .5)*7 + (field(size, 480)-.5)*3
    plate = 94
    seam_x, seam_y = (xx-24)%plate, (yy-18)%plate
    seam_distance = np.minimum.reduce([seam_x, plate - seam_x, seam_y, plate - seam_y])
    panel_shade = field(plate*12, 12, Image.Resampling.NEAREST)[0:size,0:size]
    seams = np.where(seam_distance <= 0, -23, np.where(seam_distance <= 1, -8, 0))
    bevels = (seam_x == 2) * 4 + (seam_y == 2) * 5
    inner = size*.482
    amber = (radius >= inner)
    rim_shade = np.where(radius < inner+1.6, -33, np.where(radius > size*.498,-22, 0))
    pixels = np.empty((size, size, 3), dtype="uint8")
    for k, (cool,sun,gold) in enumerate([(83,132,203),(91,116,146),(101,105,58)]):
        value = cool+(sun-cool)*warm + mottling + panel_shade*5 + seams + bevels
        pixels[:,:,k] = np.clip(np.where(amber, gold + mottling*1.2 + rim_shade, value), 0, 255)
    iron = Image.fromarray(pixels)
    paint = ImageDraw.Draw(iron)
    for x in range(24-plate, size, plate):
        for y in range(18-plate, size, plate):
            for dx in (5,plate-5):
                for dy in (5,plate-5):
                    u,v = x+dx,y+dy
                    if not (0 <= u < size and 0 <= v < size) or math.hypot(u-cx,v-cy)>inner-3:
                        continue
                    c = pixels[v,u].astype(int)
                    paint.ellipse((u-1,v-1,u+2,v+2), fill=tuple(c-23))
                    paint.point((u,v),fill=tuple(c+19))
    for _ in range(260):
        x,y = brush.randrange(5,size-8),brush.randrange(5,size-8)
        if math.hypot(x-cx,y-cy) > inner-3: continue
        shade = tuple(pixels[y,x].astype(int)+brush.choice((-7,8)))
        paint.line((x,y,x+brush.randint(3,14),y+brush.choice((-1,0,1,2))),fill=shade)
    iron.save(OUT/"ForestLoadingApron.png", optimize=True)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    woodland()
    loading_apron()
