"""Render the rear panel of Stokos-4 in the style of the front render (hardware.png).

Usage:
    python scripts/build_rear_render.py <project root> [<output png>]

Output: ArtSource/Rear/rearPanel.png (2670x1600, panel pixels); build_metal_help.py makes the app's one from it.

Drawn procedurally (numpy + PIL) from measurements of the photo DSC_9934.JPG scaled to the
panel (crop 692,286-3437,1912 -> 2670x1600): white painted frame made of separate strips,
a recessed matte aluminium plate, slotted cheese-head screws, the four output jacks
(bakelite washer, nickel hex nut), two DIN sockets on lozenge flanges, the mains grommet and
cable, the power toggle switch on its chrome bezel and the marker numbers 3 4 1 2.
Matte materials, short contact shadows, light from the top left as on the front render.

The jack centres must match ConfigView.Jacks (Assets/Stokos/UI/ConfigView.cs).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H = 2670, 1600
RNG = np.random.default_rng(1974)

# ---- layout, measured on the photo (panel pixels) ---------------------------
PLATE = (84, 32, 2614, 1572)            # x0 y0 x1 y1; the frame covers the rest
JACKS = [(1259, 1127), (1556, 1130), (665, 1124), (954, 1125)]   # modules 1..4 (ConfigView.Jacks)
JACK_NUMBERS = [(632, 965, "3"), (944, 962, "4"), (1262, 970, "1"), (1563, 978, "2")]
# (x, y, radius, finish) finish: 0 zinc, 1 dull steel, 2 brass
SCREWS = [
    (170, 53, 21, 2), (2522, 54, 19, 0), (205, 1546, 20, 2), (2482, 1546, 20, 1),
    (146, 167, 18, 1), (404, 162, 18, 0), (620, 334, 17, 0), (1175, 336, 17, 0),
    (1493, 275, 17, 0), (2075, 275, 17, 0), (151, 548, 17, 0), (410, 544, 17, 0),
    (1488, 585, 17, 0), (2075, 582, 17, 0), (496, 679, 16, 2), (199, 983, 17, 0),
    (2054, 999, 17, 1), (2415, 660, 17, 0), (2436, 119, 17, 0),
]
HOLES = [
    (1342, 1548, 8), (2269, 162, 8), (2522, 164, 8), (2395, 135, 6), (2269, 544, 8),
    (2519, 547, 8), (2372, 687, 6),
    (1965, 1272, 30), (2055, 1270, 30), (2152, 1275, 17),
]
DIN = [(1600, 1330), (1778, 1330)]
GROMMET = (1962, 1395)
POWER = (2395, 1385)

LIGHT = np.array([-0.45, -0.6, 0.66])
LIGHT /= np.linalg.norm(LIGHT)
HALF = LIGHT + np.array([0, 0, 1.0])
HALF /= np.linalg.norm(HALF)

FRAME_COL = np.array([0.86, 0.85, 0.81], np.float32)
PLATE_COL = np.array([0.69, 0.68, 0.64], np.float32)
FINISH = [np.array([0.66, 0.66, 0.64], np.float32),     # zinc
          np.array([0.50, 0.49, 0.47], np.float32),     # dull steel
          np.array([0.55, 0.47, 0.38], np.float32)]     # brass, tarnished
NICKEL = np.array([0.68, 0.68, 0.66], np.float32)
BAKELITE = np.array([0.17, 0.09, 0.06], np.float32)
MARKER = np.array([0.95, 0.42, 0.14], np.float32)


# ---- helpers ---------------------------------------------------------------
def cov(sd):
    """Anti-aliased coverage of a signed distance (negative inside), 1 px wide."""
    return np.clip(0.5 - sd, 0.0, 1.0)


def window(cx, cy, r):
    x0, y0 = int(max(cx - r, 0)), int(max(cy - r, 0))
    x1, y1 = int(min(cx + r + 1, W)), int(min(cy + r + 1, H))
    ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    return (slice(y0, y1), slice(x0, x1)), xs + 0.5 - cx, ys + 0.5 - cy


def put(img, win, rgb, alpha):
    a = alpha[..., None]
    img[win] = img[win] * (1 - a) + rgb * a


def shade(base, nx, ny, nz, spec=0.06, power=12.0, amb=0.45):
    n = np.stack([nx, ny, nz], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    lam = np.clip(n @ LIGHT, 0, 1)[..., None]
    sp = (np.clip(n @ HALF, 0, 1) ** power)[..., None]
    return np.clip(base * (amb + (1 - amb) * lam / LIGHT[2]) * 0.92 + spec * sp, 0, 1)


def edge_normal(sd, bevel, slope=1.0):
    """Flat top whose last `bevel` px before the edge rounds off (quarter circle-ish)."""
    gy, gx = np.gradient(sd)
    g = np.hypot(gx, gy) + 1e-6
    t = np.clip((sd + bevel) / bevel, 0, 1)
    t = t * t * slope * 2.2
    return gx / g * t, gy / g * t, np.ones_like(sd)


def contact_shadow(img, win, sd, spread=3.0, strength=0.45):
    """Short soft shadow hugging a part: sd is the part's signed distance, already offset."""
    s = np.exp(-np.maximum(sd, 0) / spread)
    img[win] *= (1 - strength * s)[..., None]


def rot(dx, dy, a):
    c, s = np.cos(a), np.sin(a)
    return dx * c + dy * s, -dx * s + dy * c


def sd_box(dx, dy, hw, hh, r=0.0):
    qx, qy = np.abs(dx) - hw + r, np.abs(dy) - hh + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def sd_hex(dx, dy, r):
    """Hexagon with inradius r, flat sides left and right."""
    k = (-0.8660254, 0.5, 0.57735)
    px, py = np.abs(dy), np.abs(dx)
    d = np.minimum(k[0] * px + k[1] * py, 0)
    px, py = px - 2 * d * k[0], py - 2 * d * k[1]
    px = px - np.clip(px, -k[2] * r, k[2] * r)
    py = py - r
    return np.hypot(px, py) * np.sign(py)


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def noise(h, w, scale, blur):
    n = RNG.standard_normal((max(h // scale, 2), max(w // scale, 2))).astype(np.float32)
    im = Image.fromarray(((n * 0.25 + 0.5).clip(0, 1) * 255).astype(np.uint8))
    im = im.resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))
    return np.asarray(im, np.float32) / 255 - 0.5


# ---- frame and plate ---------------------------------------------------------
def draw_frame(img):
    """White painted aluminium strips: sides full height, top and bottom between them."""
    x0, y0, x1, y1 = PLATE
    pieces = [(0, 0, x0, H), (x1, 0, W, H), (x0, 0, x1, y0), (x0, y1, x1, H)]
    for px0, py0, px1, py1 in pieces:
        cx, cy = (px0 + px1) / 2, (py0 + py1) / 2
        hw, hh = (px1 - px0) / 2, (py1 - py0) / 2
        win, dx, dy = window(cx, cy, max(hw, hh) + 1)
        sd = sd_box(dx, dy, hw, hh, 1.5)
        nx, ny, nz = edge_normal(sd, 3.5, 0.8)
        peel = noise(*sd.shape, 2, 0.6)[..., None] * 0.05 + noise(*sd.shape, 60, 20)[..., None] * 0.05
        tint = 1 + RNG.uniform(-0.012, 0.012)
        col = shade(FRAME_COL * tint * (1 + peel), nx, ny, nz, spec=0.03, power=8, amb=0.55)
        put(img, win, col, cov(sd))
    age_frame(img)


def age_frame(img):
    """Dirt in the corner against the plate, uneven grime, a few chips of paint."""
    x0, y0, x1, y1 = PLATE
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    outside = (xs < x0) | (xs >= x1) | (ys < y0) | (ys >= y1)
    dist = np.minimum.reduce([np.abs(xs - x0), np.abs(xs - x1), np.abs(ys - y0), np.abs(ys - y1)])
    grime = np.exp(-dist / 10) * 0.16 + np.clip(noise(H, W, 120, 40) * 2.0 + 0.3, 0, 1) * 0.035
    grime *= np.clip(0.8 + noise(H, W, 6, 1.5) * 1.0, 0, 1.2)
    img *= (1 - grime * outside)[..., None] * (1 - outside[..., None] * np.array([0, 0.01, 0.03], np.float32) * grime[..., None] * 8)
    chips = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(chips)
    for _ in range(12):
        side = RNG.integers(0, 4)
        if side == 0:
            x, y = x0 - RNG.uniform(0, 3), RNG.uniform(20, H - 20)          # chips sit on the edges
        elif side == 1:
            x, y = x1 + RNG.uniform(0, 3), RNG.uniform(20, H - 20)
        elif side == 2:
            x, y = RNG.uniform(x0, x1), y0 - RNG.uniform(0, 3)
        else:
            x, y = RNG.uniform(x0, x1), y1 + RNG.uniform(0, 3)
        pts = [(x + np.cos(t) * RNG.uniform(1, 4), y + np.sin(t) * RNG.uniform(1, 3.5)) for t in np.linspace(0, 2 * np.pi, 9)[:-1]]
        d.polygon(pts, fill=255)
    c = np.asarray(chips.filter(ImageFilter.GaussianBlur(0.6)), np.float32)[..., None] / 255
    bare = np.array([0.62, 0.62, 0.60], np.float32)          # aluminium under the paint, a dark rim
    rim = np.asarray(chips.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1.0)), np.float32)[..., None] / 255
    img[:] = img * (1 - 0.35 * np.clip(rim - c, 0, 1)) * (1 - c) + bare * c


def draw_plate(img):
    """Zinc-plated steel with a yellow chromate passivation, aged: a diffuse, slightly
    reflective grey with iridescent yellow / green / pink tints (stronger towards the bottom,
    as on the machine), cloudy oxidised and whitish patches and fine scratches."""
    global SCRATCHES
    x0, y0, x1, y1 = PLATE
    h, w = y1 - y0, x1 - x0
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xs / w, ys / h
    # thin-film interference of the chromate layer: barely there on most of the plate, a band
    # of gold, green and pink towards the bottom edge where the coating ran thicker
    band = np.clip((v - 0.55) / 0.45, 0, 1) ** 1.6
    phase = 0.9 + 3.4 * band + noise(h, w, 220, 70) * (0.4 + 1.0 * band) + noise(h, w, 60, 20) * 0.25
    amp = (0.010 + 0.075 * band)[..., None]
    film = np.stack([np.cos(phase * 2.2), np.cos(phase * 2.2 - 2.1), np.cos(phase * 2.2 - 4.2)], -1)
    col = PLATE_COL * (1 + amp * film)
    col *= np.array([1.0, 0.997, 0.965], np.float32) ** (band[..., None] * 3)      # yellowing low down
    # light falloff across the plate, darker towards the bottom right
    col *= (1.03 - 0.10 * (u * 0.4 + v * 0.6))[..., None]
    # ageing: large irregular oxidised clouds and whitish zinc-oxide bloom
    dull = np.clip(noise(h, w, 260, 90) * 2.4 + 0.5, 0, 1) + noise(h, w, 90, 30) * 0.9
    bloom = np.clip(noise(h, w, 110, 35) * 4.0 - 0.5, 0, 1) * np.clip(noise(h, w, 10, 3) * 3 + 0.7, 0, 1)
    col *= (1 - 0.10 * dull)[..., None]
    col = col * (1 - 0.12 * bloom[..., None]) + 0.86 * 0.12 * bloom[..., None]
    col *= (1 + RNG.standard_normal((h, w)).astype(np.float32) * 0.010 + noise(h, w, 3, 0.8) * 0.05)[..., None]
    # diffuse reflection of a window: a soft bright zone on the satin metal
    refl = reflection_zone(h, w)
    col = col * (1 + 0.16 * refl[..., None]) + 0.05 * refl[..., None]
    # the dark room reflected in the middle of the plate: a wide, irregular, very soft
    # darkening, slightly cool, with the edges and the top left staying bright
    dark = dark_reflection(h, w)
    col *= (1 - 0.20 * dark)[..., None] * (1 + dark[..., None] * np.array([-0.02, -0.005, 0.03], np.float32))
    # fingerprints: grease scatters the light, dulling the reflection and hazing the dark parts
    prints = fingerprints(h, w)
    col = col * (1 - 0.25 * prints[..., None]) + 0.25 * prints[..., None] * 0.66
    col += (prints * (0.14 - 0.32 * refl))[..., None]
    img[y0:y1, x0:x1] = np.clip(col, 0, 1)
    SCRATCHES = scratch_mask()
    a = SCRATCHES[y0:y1, x0:x1, None]
    vis = (0.22 + 0.30 * dark)[..., None]                    # scratches stand out on the dark reflection
    img[y0:y1, x0:x1] = img[y0:y1, x0:x1] * (1 - vis * a) + 0.90 * vis * a       # fine scratches catch the light
    deep = deep_scratches()
    SCRATCHES = np.maximum(SCRATCHES, deep[0])
    groove, lit = deep[1][y0:y1, x0:x1, None], deep[2][y0:y1, x0:x1, None]
    img[y0:y1, x0:x1] = img[y0:y1, x0:x1] * (1 - 0.7 * lit) + 0.95 * 0.7 * lit
    img[y0:y1, x0:x1] = img[y0:y1, x0:x1] * (1 - 0.45 * groove)
    imperfections(img, dark)
    # dust and cloth wipes: a whitish film, seen mostly against the dark reflection
    wipe = wipe_film(h, w) * (0.35 + 0.65 * dark)
    img[y0:y1, x0:x1] = img[y0:y1, x0:x1] * (1 - wipe[..., None]) + 0.80 * wipe[..., None]
    # the plate sits below the frame: dark seam, shadow under the top and left strips
    m = Image.new("L", (W, H), 255)
    ImageDraw.Draw(m).rectangle((x0 + 3, y0 + 4, x1 + 6, y1 + 6), fill=0)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(3.5)), np.float32) / 255
    seam = Image.new("L", (W, H), 255)
    ImageDraw.Draw(seam).rectangle((x0 + 1, y0 + 1, x1 - 2, y1 - 2), fill=0)
    seam = np.asarray(seam.filter(ImageFilter.GaussianBlur(1.0)), np.float32) / 255
    k = 1 - 0.45 * m - 0.55 * seam
    img[y0:y1, x0:x1] *= k[y0:y1, x0:x1, None]


SCRATCHES = None


def reflection_zone(h, w):
    """Soft, tilted window reflection in the upper left, smeared by the satin finish."""
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    cx, cy, hw, hh, ang = w * 0.33, h * 0.30, w * 0.20, h * 0.17, np.radians(-14)
    pts = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    c, s_ = np.cos(ang), np.sin(ang)
    d.polygon([(cx + x * c - y * s_, cy + x * s_ + y * c) for x, y in pts], fill=255)
    # a mullion splitting the window, much softer
    d.line([(cx - hh * s_ * 1.2, cy - hh * c * 1.2), (cx + hh * s_ * 1.2, cy + hh * c * 1.2)], fill=150, width=int(w * 0.018))
    small = m.resize((w // 4, h // 4), Image.BILINEAR).filter(ImageFilter.GaussianBlur(30))
    r = np.asarray(small.resize((w, h), Image.BICUBIC), np.float32) / 255
    r *= np.clip(1 + noise(h, w, 140, 45) * 1.2, 0, 1.4)         # uneven where the finish is worn
    return np.clip(r, 0, 1)


def dark_reflection(h, w):
    """Where the plate mirrors the dark room: a big soft blob over the middle, its outline
    torn by noise so it never reads as a shape. 0..1 in plate coordinates."""
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xs / w, ys / h
    e = np.sqrt(((u - 0.50) / 0.36) ** 2 + ((v - 0.42) / 0.30) ** 2)
    e += noise(h, w, 300, 100) * 1.1 + noise(h, w, 120, 40) * 0.35
    d = np.clip((1.15 - e) / 0.9, 0, 1)
    d = d * d * (3 - 2 * d)
    small = Image.fromarray((d * 255).astype(np.uint8)).resize((w // 8, h // 8), Image.BILINEAR)
    small = small.filter(ImageFilter.GaussianBlur(6))
    return np.asarray(small.resize((w, h), Image.BICUBIC), np.float32) / 255


def wipe_film(h, w):
    """Dust left by cloth wipes: overlapping arcs, smeared, plus a cloudy layer."""
    lay = Image.new("L", (w // 2, h // 2), 0)
    d = ImageDraw.Draw(lay)
    for _ in range(40):
        cx, cy = RNG.uniform(0, w / 2), RNG.uniform(0, h / 2)
        r = RNG.uniform(60, 220)
        a0 = RNG.uniform(0, 360)
        for k in range(int(RNG.uniform(6, 16))):        # the fibres of one stroke of the cloth
            rr = r + k * RNG.uniform(1.5, 3.5)
            d.arc((cx - rr, cy - rr, cx + rr, cy + rr), a0, a0 + RNG.uniform(40, 110), fill=int(RNG.uniform(30, 90)), width=1)
    film = np.asarray(lay.filter(ImageFilter.GaussianBlur(2.0)).resize((w, h), Image.BICUBIC), np.float32) / 255
    cloud = np.clip(noise(h, w, 50, 18) * 3.0 + 0.2, 0, 1)
    return np.clip(film * 0.22 + cloud * 0.07, 0, 0.25)


def imperfections(img, dark):
    """Small things that make it old: dents, corrosion pits, white oxide specks, dust,
    water-spot rings. Drawn on the plate, under the parts."""
    x0, y0, x1, y1 = PLATE
    h, w = y1 - y0, x1 - x0
    plate = img[y0:y1, x0:x1]
    # dents: tiny dips in the sheet, lit on the side away from the light
    for _ in range(28):
        cx, cy = RNG.uniform(10, w - 10), RNG.uniform(10, h - 10)
        r = RNG.uniform(3, 10)
        el, ang = RNG.uniform(1, 1.6), RNG.uniform(0, np.pi)
        R = int(r * el * 3)
        X0, Y0, X1, Y1 = int(max(cx - R, 0)), int(max(cy - R, 0)), int(min(cx + R, w)), int(min(cy + R, h))
        ys, xs = np.mgrid[Y0:Y1, X0:X1].astype(np.float32)
        dx, dy = rot(xs - cx, ys - cy, ang)
        dy = dy * el
        g = np.exp(-(dx * dx + dy * dy) / (r * r))
        gx, gy = -2 * dx / (r * r) * g, -2 * dy / (r * r) * g
        gx, gy = rot(gx, gy, -ang)
        # a dip: its slope facing the light is lit
        delta = (gx * LIGHT[0] + gy * LIGHT[1]) * r * 0.20
        plate[Y0:Y1, X0:X1] *= (1 + delta)[..., None]
    # corrosion pits and specks, denser low down and near the edges
    lay_d = Image.new("L", (w, h), 0)
    lay_w = Image.new("L", (w, h), 0)
    dd, dw = ImageDraw.Draw(lay_d), ImageDraw.Draw(lay_w)
    for _ in range(1400):
        x, y = RNG.uniform(0, w), RNG.uniform(0, h) ** 1.0
        edge = min(x, y, w - x, h - y)
        if RNG.random() > 0.35 + 0.65 * (y / h) ** 2 + 0.6 * np.exp(-edge / 120):
            continue
        r = RNG.uniform(0.4, 1.4)
        if RNG.random() < 0.40:
            dd.ellipse((x - r, y - r, x + r, y + r), fill=int(RNG.uniform(60, 150)))
            if RNG.random() < 0.3:                       # white bloom around a pit
                rr = r * RNG.uniform(2, 4)
                dw.ellipse((x - rr, y - rr, x + rr, y + rr), fill=int(RNG.uniform(30, 70)))
        else:
            dw.ellipse((x - r, y - r, x + r, y + r), fill=int(RNG.uniform(60, 160)))
    for _ in range(10):                                  # dried water spots: faint broken rings
        x, y, r = RNG.uniform(100, w - 100), RNG.uniform(100, h - 100), RNG.uniform(14, 40)
        a0 = RNG.uniform(0, 360)
        for k in range(3):
            a = a0 + k * 120 + RNG.uniform(0, 40)
            dd.arc((x - r, y - r * RNG.uniform(0.8, 1.0), x + r, y + r), a, a + RNG.uniform(40, 100), fill=int(RNG.uniform(14, 30)), width=2)
    pits = np.asarray(lay_d.filter(ImageFilter.GaussianBlur(0.5)), np.float32)[..., None] / 255
    white = np.asarray(lay_w.filter(ImageFilter.GaussianBlur(0.7)), np.float32)[..., None] / 255
    plate *= 1 - 0.55 * pits
    plate[:] = plate * (1 - 0.5 * white) + 0.86 * 0.5 * white
    img[y0:y1, x0:x1] = np.clip(plate, 0, 1)


def fingerprints(h, w):
    """Greasy finger marks where the machine is handled: around the jacks, the switch, the DIN
    sockets and along the edges, plus strays. Big diffuse grease patches underneath, prints on
    top: large, soft, with faint warped ridges, some dragged into smears, overlapping.
    Returns a 0..1 grease amount in plate coordinates."""
    x0, y0 = PLATE[0], PLATE[1]
    f = np.zeros((h, w), np.float32)

    # diffuse grease where hands keep going: soft wide patches, broken up
    patch = Image.new("L", (w, h), 0)
    pd = ImageDraw.Draw(patch)
    zones = [(jx, jy - 30, 150) for jx, jy in JACKS] + [(POWER[0], POWER[1] - 40, 200), ((DIN[0][0] + DIN[1][0]) / 2, DIN[0][1], 180)]
    zones += [(RNG.uniform(110, 260), RNG.uniform(250, 1400), 160) for _ in range(4)]
    zones += [(RNG.uniform(2420, 2580), RNG.uniform(250, 1300), 160) for _ in range(4)]
    zones += [(RNG.uniform(300, 2400), RNG.uniform(60, 120), 140) for _ in range(3)]
    zones += [(RNG.uniform(300, 2400), RNG.uniform(1480, 1550), 140) for _ in range(3)]
    for zx, zy, zr in zones:
        for _ in range(3):
            r = zr * RNG.uniform(0.5, 1.0)
            ox, oy = RNG.normal(0, zr * 0.4), RNG.normal(0, zr * 0.3)
            pd.ellipse((zx - x0 + ox - r, zy - y0 + oy - r * 0.8, zx - x0 + ox + r, zy - y0 + oy + r * 0.8),
                       fill=int(RNG.uniform(50, 95)))
    small = patch.resize((w // 4, h // 4), Image.BILINEAR).filter(ImageFilter.GaussianBlur(14))
    base = np.asarray(small.resize((w, h), Image.BICUBIC), np.float32) / 255
    base *= np.clip(0.6 + noise(h, w, 40, 12) * 2.2, 0, 1)

    spots = []
    for jx, jy in JACKS:
        spots += [(jx + RNG.normal(0, 85), jy + RNG.normal(-25, 75)) for _ in range(RNG.integers(4, 8))]
    spots += [(POWER[0] + RNG.normal(0, 85), POWER[1] + RNG.normal(-35, 70)) for _ in range(9)]
    spots += [(DIN[0][0] + RNG.normal(90, 110), DIN[0][1] + RNG.normal(0, 60)) for _ in range(6)]
    spots += [(RNG.uniform(110, 320), RNG.uniform(250, 1400)) for _ in range(8)]                # left edge, lifting
    spots += [(RNG.uniform(2380, 2580), RNG.uniform(250, 1300)) for _ in range(8)]              # right edge
    spots += [(RNG.uniform(250, 2450), RNG.uniform(50, 160)) for _ in range(5)]                 # top edge
    spots += [(RNG.uniform(250, 2450), RNG.uniform(1440, 1560)) for _ in range(5)]              # bottom edge
    spots += [(RNG.uniform(200, 2500), RNG.uniform(120, 1500)) for _ in range(7)]               # strays
    for sx, sy in spots:
        rx = RNG.uniform(40, 58)
        ry = rx * RNG.uniform(1.2, 1.45)
        ang = RNG.uniform(-0.9, 0.9)
        drag = RNG.uniform(20, 110) if RNG.random() < 0.4 else 0.0
        dang = RNG.uniform(0, 2 * np.pi)
        strength = RNG.uniform(0.45, 0.9)
        wf, wp, wa = RNG.uniform(0.02, 0.08, 3), RNG.uniform(0, 6.3, 3), RNG.uniform(1.5, 5.0, 3)
        ox_, oy_ = RNG.normal(0, rx * 0.25), RNG.normal(-ry * 0.2, ry * 0.15)
        R = int(ry * 1.3 + drag + 10)
        cx, cy = sx - x0, sy - y0
        X0, Y0 = int(max(cx - R, 0)), int(max(cy - R, 0))
        X1, Y1 = int(min(cx + R, w)), int(min(cy + R, h))
        if X1 <= X0 or Y1 <= Y0:
            continue
        ys, xs = np.mgrid[Y0:Y1, X0:X1].astype(np.float32)
        acc = np.zeros(xs.shape, np.float32)
        steps = 1 + int(drag / 6)
        c, s_ = np.cos(ang), np.sin(ang)
        for k in range(steps):
            t = k / max(steps - 1, 1)
            px = xs - cx - np.cos(dang) * drag * t
            py = ys - cy - np.sin(dang) * drag * t
            qx, qy = px * c + py * s_, -px * s_ + py * c
            e = np.sqrt((qx / rx) ** 2 + (qy / ry) ** 2)
            body = np.clip((1.25 - e) / 0.6, 0, 1) ** 1.5           # soft, wide falloff
            # whorl ridges, about 2.5 px apart, warped so they never look machined; only the
            # pressed centre keeps them, the rim is a plain smudge
            warp = (np.sin(qx * wf[0] + wp[0]) * wa[0] + np.sin(qy * wf[1] + wp[1]) * wa[1]
                    + np.sin((qx + qy) * wf[2] + wp[2]) * wa[2])
            core = np.sqrt(((qx - ox_) / rx) ** 2 + ((qy - oy_) / ry) ** 2 * 0.6)
            ridges = 0.5 + 0.5 * np.sin(core * rx * 2.5 + warp + qy / ry * 3.0)
            sharp = np.clip(1 - e, 0, 1) * 0.7
            layer = body * ((1 - sharp) * 0.6 + sharp * ridges if k == 0 else 0.5) * (1 - 0.75 * t)
            acc = np.maximum(acc, layer)
        acc *= strength
        f[Y0:Y1, X0:X1] = 1 - (1 - f[Y0:Y1, X0:X1]) * (1 - acc)     # prints pile up where they overlap
    # pressure is never even: break the prints up a little
    f *= np.clip(0.75 + noise(h, w, 14, 5) * 1.6, 0, 1)
    f = np.asarray(Image.fromarray((np.clip(f, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.9)), np.float32) / 255
    return np.clip(1 - (1 - f) * (1 - base), 0, 1)


def deep_scratches():
    """A few real scratches: a groove that tapers at both ends, its wall facing the light
    bright and the other in shadow, sometimes skipping. Returns (mask, groove, lit) in panel
    pixels; the mask also lifts the marker ink."""
    S = 3
    g = Image.new("L", (W * S, H * S), 0)
    l = Image.new("L", (W * S, H * S), 0)
    dg, dl = ImageDraw.Draw(g), ImageDraw.Draw(l)
    specs = [  # x, y, angle (deg), length, max width
        (380, 820, -8, 520, 2.4), (1720, 440, 12, 380, 2.0), (2150, 900, -30, 260, 2.2),
        (900, 1420, 4, 300, 1.8), (1330, 250, -3, 640, 1.6), (2300, 1240, 60, 150, 2.6),
        (560, 380, 35, 180, 2.0),
    ]
    arcs = [(2075, 582, 24, 120, 175)]   # a screwdriver slip next to a screw
    paths = []
    for x, y, a, L, wd in specs:
        a = np.radians(a)
        bend = RNG.normal(0, 0.0006)
        t = np.linspace(0, 1, 80)
        aa = a + bend * L * t
        jit = np.convolve(RNG.normal(0, 0.9, 80), np.ones(6) / 6, "same")
        px = x + np.cumsum(np.cos(aa)) * L / 80 - np.sin(a) * jit
        py = y + np.cumsum(np.sin(aa)) * L / 80 + np.cos(a) * jit
        paths.append((px, py, wd * (np.sin(np.pi * t) ** 0.5), t))
    for cx, cy, r, a0, a1 in arcs:
        t = np.linspace(0, 1, 30)
        aa = np.radians(a0 + (a1 - a0) * t)
        paths.append((cx + np.cos(aa) * r * (1 + 0.6 * t), cy + np.sin(aa) * r * (1 + 0.6 * t),
                      2.2 * np.sin(np.pi * t) ** 0.5, t))
    for px, py, wd, t in paths:
        skip = RNG.random(len(t)) < 0.06
        for i in range(len(t) - 1):
            if skip[i] or wd[i] < 0.3:
                continue
            w_ = max(int(wd[i] * S), 1)
            seg = [(px[i] * S, py[i] * S), (px[i + 1] * S, py[i + 1] * S)]
            dg.line(seg, fill=255, width=max(int(w_ * 0.45), 1))
            # lit wall and burr: wider and offset towards the bottom right (faces the light)
            off = 0.7 * S
            dl.line([(a_ + off, b_ + off) for a_, b_ in seg], fill=230, width=max(int(w_ * 1.3), 1))
    groove = np.asarray(g.resize((W, H), Image.LANCZOS), np.float32) / 255
    lit = np.asarray(l.resize((W, H), Image.LANCZOS), np.float32) / 255
    lit = np.clip(lit - groove * 0.5, 0, 1)
    return np.maximum(groove, lit), groove * 0.8, lit




def scratch_mask():
    """Fine scratches: scattered long ones plus a few rubbed patches of short parallel ones."""
    x0, y0, x1, y1 = PLATE
    lay = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(lay)

    def scratch(x, y, a, L, strength):
        bend = RNG.normal(0, 0.004)
        pts = [(x + np.cos(a + bend * L * t) * L * t, y + np.sin(a + bend * L * t) * L * t) for t in np.linspace(0, 1, 10)]
        d.line(pts, fill=int(strength), width=1)

    for _ in range(320):
        scratch(RNG.uniform(x0, x1), RNG.uniform(y0, y1), RNG.normal(-0.25, 0.7), RNG.uniform(25, 220), RNG.uniform(30, 90))
    for _ in range(14):                                   # rubbed patches
        cx, cy, a = RNG.uniform(x0, x1), RNG.uniform(y0, y1), RNG.uniform(0, np.pi)
        for _ in range(int(RNG.uniform(15, 45))):
            scratch(cx + RNG.normal(0, 35), cy + RNG.normal(0, 25), a + RNG.normal(0, 0.12), RNG.uniform(20, 90), RNG.uniform(20, 60))
    return np.asarray(lay.filter(ImageFilter.GaussianBlur(0.45)), np.float32) / 255


# ---- parts -------------------------------------------------------------------
def screw(img, cx, cy, r, finish, angle):
    """Slotted cheese head: flat top with a rounded edge, tight contact shadow. Each one has
    its own history: some darker and oxidised, some brighter and more metallic, some
    chewed by a screwdriver (bitten slot with raised burrs, a scratch across the head)."""
    win, dx, dy = window(cx, cy, r + 8)
    contact_shadow(img, win, np.hypot(dx - 1.2, dy - 1.8) - r, 2.5, 0.55)
    d = np.hypot(dx, dy)
    tone = RNG.uniform(0.82, 1.10)
    metallic = RNG.random() < 0.3
    oxidised = not metallic and RNG.random() < 0.3
    damaged = RNG.random() < 0.4
    nx, ny, nz = edge_normal(d - r, r * 0.35, 0.9)
    base = FINISH[finish] * tone * (1 + noise(*d.shape, 3, 1.0)[..., None] * 0.12)
    if oxidised:
        blot = np.clip(noise(*d.shape, 4, 1.5) * 3 + 0.4, 0, 1)[..., None]
        base = base * (1 - 0.35 * blot) * np.array([1.0, 0.95, 0.88], np.float32) ** blot * 0.85
    if metallic:
        col = shade(base * 1.06, nx, ny, nz, spec=0.30, power=30, amb=0.42)
        # turned finish: faint concentric rings catching the light
        col *= (1 + 0.015 * np.sin(d * 3.1))[..., None]
    else:
        col = shade(base, nx, ny, nz, spec=0.07, power=10, amb=0.5)
    rx, ry = rot(dx, dy, angle)
    hw = np.full(d.shape, r * 0.10, np.float32)
    burr = np.zeros(d.shape, np.float32)
    if damaged:
        # bites where the blade slipped: the slot widens unevenly, metal pushed up beside it
        for _ in range(RNG.integers(1, 3)):
            at, side = RNG.uniform(-0.75, 0.75) * r, RNG.choice([-1.0, 1.0])
            bite = np.exp(-((rx - at) / (r * RNG.uniform(0.15, 0.3))) ** 2) * RNG.uniform(0.8, 1.8)
            grow = bite * r * 0.10 * ((np.sign(ry) == side) | (RNG.random() < 0.4))
            hw = hw + grow
            edge = np.abs(np.abs(ry) - hw - 1.3)
            burr = np.maximum(burr, bite * np.exp(-(edge / 0.9) ** 2) * (np.sign(ry) == side))
        hw = hw * (1 + 0.12 * np.sin(rx * 0.35 + RNG.uniform(0, 6)))
    slot = np.maximum(np.abs(rx) - r * 1.2, np.abs(ry) - hw)
    slot = np.maximum(slot, d - r + 0.5)
    inside = cov(slot)[..., None]
    lit_wall = np.cos(angle) * ry > 0                       # the slot wall facing the light
    wall = np.where(lit_wall[..., None], 0.55, 0.25)
    col = col * (1 - inside) + col * wall * inside
    col = col + (burr * 0.14)[..., None] * (d < r - 1)[..., None]     # bare metal on the burrs
    if damaged or RNG.random() < 0.25:
        # a scratch across the head from a slipping tool
        a2 = angle + RNG.uniform(-0.6, 0.6)
        off = RNG.uniform(-0.5, 0.5) * r
        lx, ly = rot(dx, dy, a2)
        span = r * RNG.uniform(0.6, 1.0)
        line = np.exp(-((ly - off + lx * 0.08) / 0.5) ** 2) * np.clip(1 - np.abs(lx) / span, 0, 1)
        col = col + (line * 0.12)[..., None] * (d < r - 1.5)[..., None] * (1 - inside)
    put(img, win, np.clip(col, 0, 1), cov(d - r))


def hole(img, cx, cy, r):
    win, dx, dy = window(cx, cy, r + 3)
    d = np.hypot(dx, dy)
    # through-hole: dark inside, the cut edge of the plate catches light on the far side
    far = np.clip((dx + dy) / (r * 1.4), -1, 1)
    col = np.zeros(d.shape + (3,), np.float32) + 0.03 + 0.03 * np.clip(far, 0, 1)[..., None]
    wall = np.clip(1 - (r - d) / max(r * 0.18, 1.5), 0, 1) * np.clip(-far, 0, 1)   # bore wall in shadow
    col += (wall * 0.10)[..., None] * PLATE_COL
    lip = np.clip(1 - np.abs(d - r + 1.0) / 1.2, 0, 1)[..., None]
    col = col * (1 - lip) + lip * PLATE_COL * (0.55 + 0.35 * far[..., None])
    put(img, win, np.clip(col, 0, 1), cov(d - r))


def jack(img, cx, cy):
    R_WASHER, NUT, R_BORE, R_HOLE = 50, 33, 21, 14
    win, dx, dy = window(cx, cy, R_WASHER + 8)
    d = np.hypot(dx, dy)
    contact_shadow(img, win, np.hypot(dx - 1.2, dy - 1.8) - R_WASHER, 3.0, 0.5)
    nx, ny, nz = edge_normal(d - R_WASHER, 5, 0.9)
    base = BAKELITE * (1 + noise(*d.shape, 6, 2)[..., None] * 0.25)
    put(img, win, shade(base, nx, ny, nz, spec=0.05, power=14, amb=0.6), cov(d - R_WASHER))
    # hex nut, corners chamfered (intersected with a circle)
    rx, ry = dx, dy
    shadow = np.maximum(sd_hex(*rot(dx - 1.5, dy - 2.2, 0.0), NUT), np.hypot(dx - 1.5, dy - 2.2) - NUT * 1.12)
    contact_shadow(img, win, shadow, 2.0, 0.5)
    hx = np.maximum(sd_hex(rx, ry, NUT), d - NUT * 1.12)
    nx, ny, nz = edge_normal(hx, 4, 0.8)
    base = NICKEL * (1 + noise(*d.shape, 3, 1)[..., None] * 0.08)
    put(img, win, shade(base, nx, ny, nz, spec=0.10, power=14, amb=0.5), cov(hx))
    # threaded bush seen inside the nut, then the socket
    nx, ny, nz = edge_normal(-(d - R_BORE), 4, 0.8)
    put(img, win, shade(NICKEL * 0.62, -nx, -ny, nz, spec=0.05, power=10, amb=0.5), cov(d - R_BORE))
    far = np.clip((dx + dy) / (R_HOLE * 1.4), -1, 1)
    hcol = np.zeros(d.shape + (3,), np.float32) + 0.03 + 0.03 * np.clip(far, 0, 1)[..., None]
    put(img, win, hcol, cov(d - R_HOLE))


def din_socket(img, cx, cy):
    win, dx, dy = window(cx, cy, 92)
    # satin aluminium lozenge flange: smooth union of the centre disc and the two screw ears
    flange = smin(np.hypot(dx, dy) - 56, np.minimum(np.hypot(dx - 64, dy), np.hypot(dx + 64, dy)) - 19, 34)
    contact_shadow(img, win, smin(np.hypot(dx - 1, dy - 1.5) - 56,
                                  np.minimum(np.hypot(dx - 65, dy - 1.5), np.hypot(dx + 63, dy - 1.5)) - 19, 34), 2.0, 0.45)
    nx, ny, nz = edge_normal(flange, 5, 0.8)
    base = np.array([0.74, 0.74, 0.72], np.float32) * (1 + noise(*dx.shape, 3, 1)[..., None] * 0.05)
    put(img, win, shade(base, nx, ny, nz, spec=0.08, power=12, amb=0.5), cov(flange))
    # raised collar around the insulator
    d = np.hypot(dx, dy)
    nx, ny, nz = edge_normal(d - 49, 6, 1.0)
    put(img, win, shade(base * 1.02, nx, ny, nz, spec=0.08, power=12, amb=0.5), cov(d - 49))
    # black insulator: pins on an arc, key notch at the bottom
    nx, ny, nz = edge_normal(d - 40, 3, 0.6)
    put(img, win, shade(np.array([0.13, 0.13, 0.13], np.float32), nx, ny, nz, 0.06, 12, 0.7), cov(d - 40))
    for a in np.radians([-90, -45, 0, 45, 90]):
        px, py = np.sin(a) * 22, -np.cos(a) * 22 + 2
        dp = np.hypot(dx - px, dy - py)
        put(img, win, np.zeros(d.shape + (3,), np.float32) + 0.015, cov(dp - 4.5))
    put(img, win, np.zeros(d.shape + (3,), np.float32) + 0.015, cov(sd_box(dx, dy - 32, 6, 5, 1)))
    for sx, ang in ((-64, 0.15), (64, -0.1)):
        screw(img, cx + sx, cy, 14, 0, np.pi / 2 + ang)


def cable_path(cx, cy):
    ts = np.linspace(0, 1, 48)
    p0, p1, p2 = np.array([cx, cy]), np.array([cx + 25, cy + 85]), np.array([cx + 175, H + 15])
    curve = np.array([(1 - t) ** 2 * p0 + 2 * (1 - t) * t * p1 + t * t * p2 for t in ts])
    # continue straight back up into the hole so the cable has no visible end
    back = (p0 - p1) / np.linalg.norm(p0 - p1)
    return np.vstack([[p0 + back * 30, p0 + back * 15], curve])


def grommet_and_cable(img, cx, cy):
    win, dx, dy = window(cx, cy, 50)
    d = np.hypot(dx, dy)
    contact_shadow(img, win, np.hypot(dx - 1.2, dy - 1.8) - 43, 3.0, 0.5)
    # rubber ring: rounded section between r=16 and r=43
    u = np.clip((d - 29.5) / 13.5, -1, 1)
    gx, gy = dx / (d + 1e-6), dy / (d + 1e-6)
    nzz = np.sqrt(np.clip(1 - u * u, 0, 1)) + 0.15
    base = np.array([0.40, 0.25, 0.16], np.float32) * (1 + noise(*d.shape, 4, 1.5)[..., None] * 0.35)
    col = shade(base, gx * u * 0.9, gy * u * 0.9, nzz, spec=0.04, power=10, amb=0.5)
    put(img, win, col, cov(d - 43) * cov(16 - d))
    put(img, win, np.zeros(d.shape + (3,), np.float32) + 0.03, cov(d - 16.5))
    # white mains cable, round section
    pts = cable_path(cx, cy)
    bx0, by0 = pts.min(0) - 14
    bx1, by1 = pts.max(0) + 14
    win, dx, dy = window((bx0 + bx1) / 2, (by0 + by1) / 2, max(bx1 - bx0, by1 - by0) / 2)
    ox, oy = dx + (bx0 + bx1) / 2, dy + (by0 + by1) / 2
    best = np.full(dx.shape, 1e9, np.float32)
    side = np.zeros(dx.shape, np.float32)
    for (ax, ay), (qx2, qy2) in zip(pts[:-1], pts[1:]):
        vx, vy = qx2 - ax, qy2 - ay
        L2 = vx * vx + vy * vy
        t = np.clip(((ox - ax) * vx + (oy - ay) * vy) / L2, 0, 1)
        qx, qy = ox - (ax + t * vx), oy - (ay + t * vy)
        dist = np.hypot(qx, qy)
        m = dist < best
        best = np.where(m, dist, best)
        side = np.where(m, (qx * vy - qy * vx) / np.sqrt(L2), side)
    # figure-8 zip cord: two round conductors side by side, a groove between them
    r = 9.0                       # half width
    lobe = r / 2
    shadow_on = np.clip((oy - cy - 6) / 20, 0, 1)
    img[win] *= (1 - 0.45 * np.exp(-np.maximum(best - r - 2.5, 0) / 4.0) * shadow_on)[..., None]
    sd_ = np.clip(side, -r, r)
    uu = np.where(sd_ >= 0, (sd_ - lobe) / lobe, (sd_ + lobe) / lobe)            # -1..1 across each lobe
    uu = np.clip(uu, -1, 1)
    nz = np.sqrt(np.clip(1 - uu * uu, 0, 1)) + 0.04
    col = shade(np.array([0.84, 0.82, 0.76], np.float32), -uu * 0.85, uu * 0.35, nz, 0.05, 10, 0.5)
    groove = np.exp(-(side / 1.0) ** 2)[..., None]
    col *= 1 - 0.22 * groove
    # it comes out of the grommet's hole: above the hole centre only what lies inside the hole
    # shows, darker the deeper it goes
    hole_d = np.hypot(ox - cx, oy - cy)
    inside = cov(hole_d - 16.0)
    above = oy < cy
    col *= np.where(above, np.clip(0.25 + 0.75 * (oy - (cy - 16)) / 16, 0.25, 1), 1.0)[..., None]
    vis = np.where(above, inside, 1.0)
    put(img, win, col, cov(best - r) * vis)


def power_switch(img, cx, cy):
    win, dx, dy = window(cx, cy, 80)
    d = np.hypot(dx, dy)
    contact_shadow(img, win, np.hypot(dx - 1.2, dy - 1.8) - 70, 3.0, 0.5)
    # chrome bezel: dark mirror face reflecting the room, bright rolled rim
    rim = np.clip((d - 58) / 12, 0, 1)
    nx, ny, nz = dx / 70 * rim * 1.5, dy / 70 * rim * 1.5, np.ones_like(d)
    env = 0.22 + 0.16 * np.clip(-(dx * 0.5 + dy) / 70, -1, 1)
    base = np.stack([env, env, env * 1.04], -1).astype(np.float32)
    col = shade(base, nx, ny, nz, spec=0.10, power=12, amb=0.6)
    col += (rim * (1 - rim) * 4 * 0.35)[..., None] * np.clip(-(dx + dy) / 70 + 0.6, 0, 1)[..., None]
    put(img, win, np.clip(col, 0, 1), cov(d - 70))
    # bushing nut
    hx = np.maximum(sd_hex(*rot(dx, dy, 0.3), 19), d - 21)
    contact_shadow(img, win, np.maximum(sd_hex(*rot(dx - 1.5, dy - 2, 0.3), 19), np.hypot(dx - 1.5, dy - 2) - 21), 2.0, 0.5)
    nx, ny, nz = edge_normal(hx, 3, 0.8)
    put(img, win, shade(NICKEL, nx, ny, nz, 0.08, 12, 0.5), cov(hx))
    # bat lever, pointing right and slightly up as on the machine
    ax, ay, bx, by = 0.0, 0.0, 52.0, -14.0
    L = np.hypot(bx - ax, by - ay)
    vx, vy = (bx - ax) / L, (by - ay) / L

    def seg(ox, oy):
        t = np.clip((ox * vx + oy * vy) / L, 0, 1)
        return np.hypot(ox - t * L * vx, oy - t * L * vy) - (7.5 - 2.0 * t), t

    s_sh, _ = seg(dx - 4, dy - 7)
    img[win] *= (1 - 0.45 * np.exp(-np.maximum(s_sh, 0) / 3.0))[..., None]
    s, t = seg(dx, dy)
    across = np.clip((dx * -vy + dy * vx) / 7.5, -1, 1)
    nz = np.sqrt(np.clip(1 - across * across, 0, 1)) + 0.1
    col = shade(NICKEL * 1.05, across * -vy, across * vx, nz, 0.12, 16, 0.45)
    put(img, win, col, cov(s))


# Hand strokes of the jack numbers, traced from the photo (pixels around each number centre).
# Each number is a list of strokes; each stroke a list of points along the pen path.
NUMBER_STROKES = {
    "3": [[(-22, -55), (0, -62), (24, -58), (30, -44), (16, -26), (-6, -12)],
          [(-6, -12), (14, -8), (40, 4), (52, 24), (40, 46), (8, 56), (-28, 58), (-52, 56)]],
    "4": [[(20, -58), (2, -30), (-22, 0), (-48, 22)],
          [(-52, 22), (-10, 24), (28, 25), (56, 28)],
          [(12, -18), (14, 16), (16, 40), (18, 60)]],
    "1": [[(0, -66), (-2, -30), (-4, 10), (-6, 44), (-8, 64)]],
    "2": [[(-30, -36), (-14, -52), (8, -56), (26, -46), (28, -26), (10, -2), (-14, 24), (-36, 50)],
          [(-36, 50), (-6, 50), (22, 52), (46, 55)]],
}


def catmull(points, n=12):
    p = np.array(points, np.float32)
    p = np.vstack([p[0] * 2 - p[1], p, p[-1] * 2 - p[-2]])
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, e = p[i - 1], p[i], p[i + 1], p[i + 2]
        for t in np.linspace(0, 1, n, endpoint=False):
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * b) + (-a + c) * t + (2 * a - 5 * b + 4 * c - e) * t2 + (-a + 3 * b - 3 * c + e) * t3))
    out.append(p[-2])
    return np.array(out)


def marker_numbers(img):
    """Felt-tip marker on the zinc: an irregular hand stroke of uneven width, translucent ink
    whose density varies, rubbed off along the scratches, with a darker rim where it dried."""
    S = 2                                               # supersampling of the stroke layer
    lay = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(lay)
    for (cx, cy, txt), tilt in zip(JACK_NUMBERS, (-0.06, 0.04, -0.03, 0.07)):
        scale = RNG.uniform(0.95, 1.08)
        for stroke in NUMBER_STROKES[txt]:
            pts = catmull([(x + RNG.normal(0, 2.5), y + RNG.normal(0, 2.5)) for x, y in stroke])
            # wobble of the hand across the path, slow and fast
            n = len(pts)
            tang = np.gradient(pts, axis=0)
            tang /= np.linalg.norm(tang, axis=1, keepdims=True) + 1e-6
            perp = np.stack([-tang[:, 1], tang[:, 0]], 1)
            t = np.linspace(0, 1, n)
            wob = (np.sin(t * RNG.uniform(5, 9) + RNG.uniform(0, 6)) * 2.2
                   + np.convolve(RNG.normal(0, 1.4, n), np.ones(5) / 5, "same"))
            pts = pts + perp * wob[:, None]
            c, s_ = np.cos(tilt), np.sin(tilt)
            pts = np.stack([pts[:, 0] * c - pts[:, 1] * s_, pts[:, 0] * s_ + pts[:, 1] * c], 1) * scale
            # pressure: lands heavy, lifts at the end, uneven in between
            width = 3.9 + 1.4 * np.sin(np.pi * np.clip(t * 1.3, 0, 1)) - 1.2 * t ** 3
            width += np.convolve(RNG.normal(0, 0.6, n), np.ones(7) / 7, "same")
            for (px, py), wdt in zip(pts, width):
                r = max(wdt, 1.2) * S
                X, Y = (cx + px) * S, (cy + py) * S
                d.ellipse((X - r, Y - r * 0.8, X + r, Y + r * 0.8), fill=255)
    lay = lay.resize((W, H), Image.LANCZOS)
    a = np.asarray(lay, np.float32) / 255
    core = np.asarray(lay.filter(ImageFilter.MinFilter(3)), np.float32) / 255
    rim = np.clip(a - core, 0, 1)                         # dried edge: more pigment
    dens = 0.66 + 0.25 * noise(H, W, 6, 1.5) * 2 + 0.15 * noise(H, W, 30, 8) * 2
    dens *= np.clip(1 - 1.6 * SCRATCHES, 0, 1)            # ink rubbed off along the scratches
    dens *= np.clip(0.75 + 0.25 * RNG.random((H, W)), 0, 1)
    a = np.clip(a * dens + rim * 0.25, 0, 0.92)[..., None]
    # translucent ink: tints what is underneath, so the metal's sheen and marks show through
    luma = img.mean(-1, keepdims=True)
    ink = MARKER * (0.40 + 0.5 * luma)
    img[:] = img * (1 - a) + ink * a
    # whitish rubbing around the numbers (earlier marks cleaned off), faint
    halo = Image.new("L", (W, H), 0)
    hd = ImageDraw.Draw(halo)
    for cx, cy, _ in JACK_NUMBERS:
        for _ in range(3):
            ox, oy = RNG.normal(0, 22), RNG.normal(0, 18)
            hd.ellipse((cx + ox - 70, cy + oy - 60, cx + ox + 70, cy + oy + 60), fill=int(RNG.uniform(30, 60)))
    h = np.asarray(halo.filter(ImageFilter.GaussianBlur(28)), np.float32) / 255
    h *= np.clip(0.4 + noise(H, W, 4, 1.2) * 2.5, 0, 1)
    img[:] = img * (1 - h[..., None] * 0.5) + 0.88 * h[..., None] * 0.5


# ---- main ------------------------------------------------------------------
LEVELS = (12, 222, 0.9)      # input black, input white (0..255), gamma (Photoshop-style)
SATURATION = 1.12


def grade(img):
    """Final grade, like a Levels + Hue/Saturation pass over the finished render."""
    b, w, g = LEVELS
    img[:] = np.clip((img * 255 - b) / (w - b), 0, 1) ** (1 / g)
    luma = (img @ np.array([0.299, 0.587, 0.114], np.float32))[..., None]
    img[:] = np.clip(luma + (img - luma) * SATURATION, 0, 1)


def render():
    img = np.zeros((H, W, 3), np.float32)
    draw_plate(img)
    marker_numbers(img)
    for x, y, r in HOLES:
        hole(img, x, y, r)
    for x, y, r, f in SCREWS:
        screw(img, x, y, r, f, RNG.uniform(0, np.pi))
    for x, y in JACKS:
        jack(img, x, y)
    for x, y in DIN:
        din_socket(img, x, y)
    grommet_and_cable(img, *GROMMET)
    power_switch(img, *POWER)
    draw_frame(img)
    grade(img)
    return Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB")


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(root, "ArtSource/Rear/rearPanel.png")
    render().save(out)
    print("rearPanel.png", (W, H), "->", out)


if __name__ == "__main__":
    main()
