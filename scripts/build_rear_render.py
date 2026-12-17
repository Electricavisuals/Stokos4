"""Render the rear panel of Stokos-4 in the style of the front render (hardware.png).

Usage:
    python scripts/build_rear_render.py <project root> [<output png>]

Output: Assets/Stokos/Art/Rear/rearPanel.png (2670x1600, panel pixels).

Everything is drawn procedurally (numpy + PIL): a painted case frame on black, a recessed
brushed-aluminium plate, slotted and Phillips screws, the four output jacks (bakelite washer,
chrome hex nut, socket), two DIN sockets, the mains grommet with its cable, the power switch,
the hand-written jack numbers (3 4 1 2) and a dymo tape like the "STOKOS 4" one on the front.
Light comes from the top left, as on the front render.

Positions are the ones measured on the photo DSC_9934.JPG; the jack centres must match
ConfigView.Jacks (Assets/Stokos/UI/ConfigView.cs).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H = 2670, 1600
RNG = np.random.default_rng(1974)

# ---- layout (panel pixels) -------------------------------------------------
CASE = (34, 0, 2636, 1600)              # painted case frame, outer edge
PLATE = (80, 38, 2588, 1570)            # aluminium plate, x0 y0 x1 y1
JACKS = [(1259, 1127), (1556, 1130), (665, 1124), (954, 1125)]   # modules 1..4 (ConfigView.Jacks)
JACK_NUMBERS = [(630, 962, "3"), (944, 960, "4"), (1262, 968, "1"), (1566, 975, "2")]
SLOT_SCREWS = [
    (146, 167), (404, 162), (620, 334), (1175, 336), (1493, 275), (2075, 275),
    (151, 548), (410, 544), (1488, 585), (2075, 582), (496, 679), (199, 983),
    (2054, 999), (2415, 660), (2436, 119),
]
CORNER_SCREWS = [(167, 76), (2522, 76), (174, 1528), (2480, 1528)]
HOLES = [
    (1342, 1546, 9), (2269, 162, 9), (2522, 164, 9), (2395, 135, 7), (2269, 544, 9),
    (2519, 547, 9), (2372, 687, 7),
    (1940, 1271, 22), (2050, 1271, 22), (2150, 1274, 12),
]
DIN = [(1606, 1328), (1784, 1328)]
GROMMET = (1962, 1391)
POWER = (2396, 1371)
DYMO = (1110, 1262, "OUTPUTS")

LIGHT = np.array([-0.45, -0.6, 0.66])
LIGHT /= np.linalg.norm(LIGHT)
HALF = LIGHT + np.array([0, 0, 1.0])
HALF /= np.linalg.norm(HALF)

BLACK = np.array([0, 0, 0], np.float32)
CASE_COL = np.array([0.80, 0.77, 0.71], np.float32)
PLATE_COL = np.array([0.76, 0.74, 0.70], np.float32)
SCREW_COL = np.array([0.40, 0.38, 0.35], np.float32)
CHROME_COL = np.array([0.78, 0.78, 0.80], np.float32)
BAKELITE_COL = np.array([0.27, 0.12, 0.07], np.float32)
MARKER_COL = np.array([0.93, 0.40, 0.12], np.float32)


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


def shade(base, nx, ny, nz, spec=0.35, power=40.0, amb=0.35):
    n = np.stack([nx, ny, nz], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    lam = np.clip(n @ LIGHT, 0, 1)[..., None]
    sp = (np.clip(n @ HALF, 0, 1) ** power)[..., None]
    return np.clip(base * (amb + (1 - amb) * lam) + spec * sp, 0, 1)


def flat_normal(sd, bevel, slope):
    """Normals of a flat top whose last `bevel` px before the edge fall away with `slope`."""
    gy, gx = np.gradient(sd)
    g = np.hypot(gx, gy) + 1e-6
    t = np.clip((sd + bevel) / bevel, 0, 1) * slope
    return gx / g * t, gy / g * t, np.ones_like(sd)


def dome(dx, dy, r, height=0.8):
    d2 = np.clip((dx * dx + dy * dy) / (r * r), 0, 1)
    return dx / r * height, dy / r * height, np.sqrt(1 - d2 * height * height) + 0.05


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


# ---- surfaces --------------------------------------------------------------
def brushed(h, w, base, amount=0.035):
    n = RNG.standard_normal((h, w + 200)).astype(np.float32)
    c = np.cumsum(n, axis=1)
    streaks = (c[:, 120:120 + w] - c[:, :w]) / np.sqrt(120)          # horizontal brushing
    grain = RNG.standard_normal((h, w)).astype(np.float32) * 0.35
    low = Image.fromarray(((RNG.standard_normal((h // 16, w // 16)) * 0.5 + 0.5).clip(0, 1) * 255).astype(np.uint8))
    low = np.asarray(low.resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(8)), np.float32) / 255 - 0.5
    v = 1 + amount * (streaks * 0.6 + grain) / 2 + low * 0.04
    return base * v[..., None]


def lighting_gradient(h, w, top_left=1.06, bottom_right=0.88):
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    t = (xs / w * 0.45 + ys / h * 0.55)
    g = top_left + (bottom_right - top_left) * t
    # soft vignette
    vx, vy = (xs / w - 0.5) * 2, (ys / h - 0.5) * 2
    g *= 1 - 0.06 * (vx * vx + vy * vy)
    return g[..., None]


def draw_case(img):
    x0, y0, x1, y1 = CASE
    win, dx, dy = window((x0 + x1) / 2, (y0 + y1) / 2, max(x1 - x0, y1 - y0) / 2 + 2)
    sd_out = sd_box(dx, dy, (x1 - x0) / 2, (y1 - y0) / 2, 20)
    px0, py0, px1, py1 = PLATE
    ex, ey = (px0 + px1) / 2 - (x0 + x1) / 2, (py0 + py1) / 2 - (y0 + y1) / 2
    sd_in = sd_box(dx - ex, dy - ey, (px1 - px0) / 2, (py1 - py0) / 2, 4)
    # rounded profile across the frame band: outer edge falls outwards, inner lip falls inwards.
    # The plate is drawn afterwards and covers the inside.
    nx, ny, nz = flat_normal(sd_out, 14, 1.3)
    gx, gy, _ = flat_normal(-sd_in, 9, 1.1)
    col = shade(brushed(*sd_out.shape, CASE_COL, 0.02), nx + gx, ny + gy, nz, spec=0.18, power=25, amb=0.45)
    put(img, win, col, cov(sd_out))


def draw_plate(img):
    x0, y0, x1, y1 = PLATE
    h, w = y1 - y0, x1 - x0
    col = brushed(h, w, PLATE_COL) * lighting_gradient(h, w)
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    # dark seam where the plate meets the frame
    edge = np.minimum.reduce([xs, ys, w - 1 - xs, h - 1 - ys])
    col *= (1 - 0.7 * np.clip(1 - edge / 2.5, 0, 1))[..., None]
    img[y0:y1, x0:x1] = np.clip(col, 0, 1)


def recess_shadow(img):
    """The frame stands above the plate: it shades the plate's top and left edges."""
    x0, y0, x1, y1 = PLATE
    m = Image.new("L", (W, H), 255)
    ImageDraw.Draw(m).rectangle((x0 + 14, y0 + 18, x1 + 40, y1 + 40), fill=0)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(16)), np.float32) / 255
    ao = Image.new("L", (W, H), 255)
    ImageDraw.Draw(ao).rectangle((x0 + 5, y0 + 5, x1 - 5, y1 - 5), fill=0)
    ao = np.asarray(ao.filter(ImageFilter.GaussianBlur(6)), np.float32) / 255
    k = 1 - 0.45 * m - 0.25 * ao
    img[y0:y1, x0:x1] *= k[y0:y1, x0:x1, None]


def cast_shadows(img, shapes):
    """Soft drop shadows of everything that stands out of the plate (light from top left)."""
    m = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(m)
    for kind, *a in shapes:
        if kind == "circle":
            (cx, cy, r, off) = a
            d.ellipse((cx - r + off * 0.6, cy - r + off, cx + r + off * 0.6, cy + r + off), fill=255)
        elif kind == "poly":
            pts, off = a
            d.polygon([(x + off * 0.6, y + off) for x, y in pts], fill=255)
        elif kind == "line":
            pts, width, off = a
            d.line([(x + off * 0.6, y + off) for x, y in pts], fill=255, width=width, joint="curve")
    blurred = np.asarray(m.filter(ImageFilter.GaussianBlur(7)), np.float32) / 255
    img *= (1 - 0.55 * blurred)[..., None]


# ---- parts -----------------------------------------------------------------
def screw(img, cx, cy, r, angle, phillips=False):
    win, dx, dy = window(cx, cy, r + 2)
    d = np.hypot(dx, dy)
    nx, ny, nz = dome(dx, dy, r, 0.75)
    col = shade(SCREW_COL * (1 + 0.04 * RNG.standard_normal(d.shape)[..., None]), nx, ny, nz, 0.45, 30)
    rx, ry = rot(dx, dy, angle)
    slot = sd_box(rx, ry, r * 0.95, r * 0.11)
    if phillips:
        slot = np.minimum(slot, sd_box(rx, ry, r * 0.11, r * 0.62))
        slot = np.minimum(slot, sd_box(rx, ry, r * 0.62, r * 0.11))
        slot = np.maximum(slot, d - r * 0.62)
    # slot: dark, with its lower-right wall catching light
    wall = np.clip((ry + rx * 0.3) / (r * 0.11), -1, 1)
    slot_col = np.where((wall > 0.2)[..., None], col * 0.55, col * 0.18)
    col = col * (1 - cov(slot)[..., None]) + slot_col * cov(slot)[..., None]
    rim = np.clip(1 - np.abs(d - r + 0.8) / 1.6, 0, 1)[..., None]
    col = col * (1 - 0.5 * rim)
    put(img, win, col, cov(d - r))


def hole(img, cx, cy, r):
    win, dx, dy = window(cx, cy, r + 3)
    d = np.hypot(dx, dy)
    inner = np.hypot(dx - r * 0.25, dy - r * 0.35)   # far wall seen through the hole
    wall = np.clip(1 - (inner - r * 0.55) / (r * 0.4), 0, 1)
    col = np.zeros(d.shape + (3,), np.float32) + 0.03
    col += (1 - wall)[..., None] * PLATE_COL * 0.35
    lip = np.clip(1 - np.abs(d - r) / 1.5, 0, 1)[..., None]
    col = col * (1 - lip) + lip * np.where((dx + dy > 0)[..., None], PLATE_COL * 1.15, PLATE_COL * 0.5)
    put(img, win, np.clip(col, 0, 1), cov(d - r - 1))


def jack(img, cx, cy):
    R_WASHER, R_NUT, R_SLEEVE, R_HOLE = 62, 40, 23, 14
    win, dx, dy = window(cx, cy, R_WASHER + 2)
    d = np.hypot(dx, dy)
    # bakelite washer: flat, glossy, rounded edge
    nx, ny, nz = flat_normal(d - R_WASHER, 10, 1.4)
    col = shade(BAKELITE_COL, nx, ny, nz, spec=0.35, power=60, amb=0.5)
    alpha = cov(d - R_WASHER)
    put(img, win, col, alpha)
    # chrome hex nut, with chamfered corners and a soft shadow on the washer
    sh = sd_hex(*rot(dx - 4, dy - 6, 0.26), R_NUT)
    img[win] *= (1 - 0.45 * np.clip(1 - (sh + 2) / 8, 0, 1))[..., None]
    rx, ry = rot(dx, dy, 0.26)
    hx = np.maximum(sd_hex(rx, ry, R_NUT), d - R_NUT * 1.1)
    nx, ny, nz = flat_normal(hx, 7, 1.6)
    chrome = CHROME_COL * (0.75 + 0.25 * np.clip(-(dx + dy) / (2 * R_NUT), -1, 1))[..., None]
    col = shade(chrome, nx, ny, nz, spec=0.8, power=50, amb=0.4)
    put(img, win, col, cov(hx))
    # threaded sleeve
    nx, ny, nz = dome(dx, dy, R_SLEEVE + 2, 0.5)
    col = shade(CHROME_COL * 0.9, nx, ny, nz, spec=0.7, power=35, amb=0.35)
    rings = (np.sin(d * 2.2) * 0.05)[..., None]
    put(img, win, np.clip(col + rings, 0, 1), cov(d - R_SLEEVE))
    # socket hole
    inner = np.hypot(dx - 4, dy - 5)
    hcol = np.zeros(d.shape + (3,), np.float32) + 0.02
    hcol += np.clip((inner - R_HOLE * 0.6) / (R_HOLE * 0.5), 0, 1)[..., None] * 0.0
    hcol += np.clip(1 - (R_HOLE - d) / 3, 0, 1)[..., None] * np.where((dx + dy > 0)[..., None], 0.35, 0.05)
    put(img, win, hcol, cov(d - R_HOLE))


def din_socket(img, cx, cy):
    win, dx, dy = window(cx, cy, 82)
    # chrome flange: a lens shape (two arcs) with rounded ends
    flange = np.maximum(sd_box(dx, dy, 74, 40, 30), np.hypot(dx, dy) - 80)
    nx, ny, nz = flat_normal(flange, 6, 1.2)
    chrome = CHROME_COL * (0.8 + 0.2 * np.clip(-(dx + dy) / 120, -1, 1))[..., None]
    put(img, win, shade(chrome, nx, ny, nz, spec=0.7, power=45, amb=0.45), cov(flange))
    for sx in (-56, 56):
        d = np.hypot(dx - sx, dy)
        put(img, win, np.zeros(d.shape + (3,), np.float32) + 0.08, cov(d - 6))
    # black insulator with five pins
    d = np.hypot(dx, dy)
    nx, ny, nz = flat_normal(d - 30, 5, 1.0)
    put(img, win, shade(np.array([0.09, 0.09, 0.09], np.float32), nx, ny, nz, 0.4, 60, 0.6), cov(d - 30))
    for a in np.radians([-90, -45, 0, 45, 90]):
        px, py = np.sin(a) * 17, -np.cos(a) * 17 + 4
        dp = np.hypot(dx - px, dy - py)
        put(img, win, np.zeros(d.shape + (3,), np.float32) + 0.0, cov(dp - 3.6))
    notch = sd_box(dx, dy - 27, 4, 5)
    put(img, win, np.zeros(d.shape + (3,), np.float32), cov(notch))


def cable_path(cx, cy):
    ts = np.linspace(0, 1, 40)
    p0, p1, p2 = np.array([cx, cy]), np.array([cx + 10, cy + 120]), np.array([cx + 70, H + 30])
    return [tuple((1 - t) ** 2 * p0 + 2 * (1 - t) * t * p1 + t * t * p2) for t in ts]


def grommet_and_cable(img, cx, cy):
    win, dx, dy = window(cx, cy, 30)
    d = np.hypot(dx, dy)
    nx, ny, nz = dome(dx, dy, 28, 0.9)
    torus = np.clip(np.abs(d - 20) / 9, 0, 1)
    col = shade(np.array([0.55, 0.33, 0.16], np.float32), nx * (1 - torus), ny * (1 - torus), nz, 0.25, 20, 0.4)
    put(img, win, col, cov(d - 28))
    # white mains cable: cylinder shading across the stroke
    pts = np.array(cable_path(cx, cy))
    win, dx, dy = window(cx + 40, (cy + H) / 2, (H - cy) / 2 + 40)
    ox, oy = dx + cx + 40, dy + (cy + H) / 2
    best = np.full(dx.shape, 1e9, np.float32)
    side = np.zeros(dx.shape, np.float32)
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        vx, vy = bx - ax, by - ay
        L2 = vx * vx + vy * vy
        t = np.clip(((ox - ax) * vx + (oy - ay) * vy) / L2, 0, 1)
        qx, qy = ox - (ax + t * vx), oy - (ay + t * vy)
        dist = np.hypot(qx, qy)
        m = dist < best
        best = np.where(m, dist, best)
        L = np.sqrt(L2)
        side = np.where(m, (qx * vy - qy * vx) / L, side)   # signed, + to the right of the path
    r = 8.0
    u = np.clip(side / r, -1, 1)
    nz = np.sqrt(np.clip(1 - u * u, 0, 1)) + 0.05
    col = shade(np.array([0.86, 0.84, 0.78], np.float32), u * 0.9, -u * 0.2, nz, 0.3, 25, 0.4)
    put(img, win, col, cov(best - r) * (oy > cy).astype(np.float32))


def power_switch(img, cx, cy):
    win, dx, dy = window(cx, cy, 60)
    d = np.hypot(dx, dy)
    nx, ny, nz = flat_normal(d - 44, 8, 1.2)
    put(img, win, shade(np.array([0.08, 0.08, 0.09], np.float32), nx, ny, nz, 0.5, 60, 0.6), cov(d - 44))
    rx, ry = rot(dx, dy, 0.26)
    hx = np.maximum(sd_hex(rx, ry, 25), d - 28)
    nx, ny, nz = flat_normal(hx, 5, 1.5)
    put(img, win, shade(CHROME_COL, nx, ny, nz, 0.8, 50, 0.4), cov(hx))
    # bat lever pointing up and to the right, with its shadow
    ax, ay, bx, by = 0, 0, 14, -46
    def seg(ox, oy):
        vx, vy = bx - ax, by - ay
        t = np.clip(((ox - ax) * vx + (oy - ay) * vy) / (vx * vx + vy * vy), 0, 1)
        r = 9 - 3 * t
        return np.hypot(ox - ax - t * vx, oy - ay - t * vy) - r, t
    s_sh, _ = seg(dx - 10, dy - 14)
    img[win] *= (1 - 0.5 * np.clip(1 - (s_sh + 2) / 8, 0, 1))[..., None]
    s, t = seg(dx, dy)
    vx, vy = (bx - ax) / np.hypot(bx - ax, by - ay), (by - ay) / np.hypot(bx - ax, by - ay)
    across = np.clip(((dx * -vy + dy * vx)) / 8, -1, 1)
    nz = np.sqrt(np.clip(1 - across * across, 0, 1)) + 0.1
    col = shade(CHROME_COL, across * -vy, across * vx - 0.3 * t, nz, 0.9, 40, 0.35)
    put(img, win, col, cov(s))


def marker_numbers(img):
    font = ImageFont.truetype(r"C:\Windows\Fonts\Inkfree.ttf", 130)
    layer = Image.new("L", (W, H), 0)
    for i, (x, y, txt) in enumerate(JACK_NUMBERS):
        g = Image.new("L", (220, 220), 0)
        ImageDraw.Draw(g).text((110, 110), txt, font=font, fill=255, anchor="mm", stroke_width=2, stroke_fill=255)
        g = g.rotate([-6, 4, -3, 7][i], resample=Image.BICUBIC)
        layer.paste(g, (x - 110, y - 110), g)
    a = np.asarray(layer.filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255 * 0.85
    a *= np.clip(0.75 + 0.25 * RNG.random((H, W)), 0, 1)      # marker on scratched metal
    img[:] = img * (1 - a[..., None]) + (img * MARKER_COL * 1.25) * a[..., None]


def dymo(img, cx, cy, text):
    font = ImageFont.truetype(r"C:\Windows\Fonts\arialbd.ttf", 30)
    tw = int(ImageDraw.Draw(Image.new("L", (1, 1))).textlength(text, font=font)) + len(text) * 14
    hw, hh = tw / 2 + 26, 24
    win, dx, dy = window(cx, cy, hw + 12)
    sh = sd_box(dx - 4, dy - 6, hw, hh, 3)
    img[win] *= (1 - 0.45 * np.clip(1 - (sh + 2) / 9, 0, 1))[..., None]
    tape = sd_box(dx, dy, hw, hh, 3)
    nx, ny, nz = flat_normal(tape, 3, 0.8)
    col = shade(np.array([0.07, 0.07, 0.08], np.float32), nx, ny + 0.02 * np.sin(dx * 0.9), nz, 0.35, 30, 0.7)
    put(img, win, col, cov(tape))
    # embossed letters: whitened plastic with a dark lower-right edge
    g = Image.new("L", (int(hw * 2), int(hh * 2)), 0)
    gd = ImageDraw.Draw(g)
    x = 26
    for ch in text:
        gd.text((x, hh), ch, font=font, fill=255, anchor="lm")
        x += font.getlength(ch) + 14
    m = np.asarray(g, np.float32) / 255
    y0, x0 = int(cy - hh), int(cx - hw)
    sl = (slice(y0, y0 + m.shape[0]), slice(x0, x0 + m.shape[1]))
    edge = np.roll(np.roll(m, 1, 0), 1, 1) * (1 - m)
    img[sl] = img[sl] * (1 - edge[..., None] * 0.6)
    img[sl] = img[sl] * (1 - m[..., None]) + np.array([0.86, 0.86, 0.84], np.float32) * m[..., None]


# ---- main ------------------------------------------------------------------
def render():
    img = np.zeros((H, W, 3), np.float32) + BLACK
    draw_case(img)
    draw_plate(img)
    recess_shadow(img)

    shapes = [("circle", x, y, 19, 5) for x, y in SLOT_SCREWS]
    shapes += [("circle", x, y, 23, 6) for x, y in CORNER_SCREWS]
    shapes += [("circle", x, y, 62, 7) for x, y in JACKS]
    shapes += [("poly", [(x - 74, y - 36), (x - 30, y - 42), (x + 30, y - 42), (x + 74, y - 36),
                         (x + 74, y + 36), (x + 30, y + 42), (x - 30, y + 42), (x - 74, y + 36)], 5) for x, y in DIN]
    shapes += [("circle", *GROMMET, 28, 4), ("circle", *POWER, 44, 7)]
    shapes += [("line", cable_path(*GROMMET)[3:], 16, 9)]
    cast_shadows(img, shapes)

    marker_numbers(img)
    for x, y, r in HOLES:
        hole(img, x, y, r)
    for i, (x, y) in enumerate(SLOT_SCREWS):
        screw(img, x, y, 19, RNG.uniform(0, np.pi))
    for x, y in CORNER_SCREWS:
        screw(img, x, y, 23, RNG.uniform(0, np.pi), phillips=True)
    for x, y in JACKS:
        jack(img, x, y)
    for x, y in DIN:
        din_socket(img, x, y)
    grommet_and_cable(img, *GROMMET)
    power_switch(img, *POWER)
    dymo(img, *DYMO)
    return Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB")


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(root, "Assets/Stokos/Art/Rear/rearPanel.png")
    render().save(out)
    print("rearPanel.png", (W, H), "->", out)


if __name__ == "__main__":
    main()
