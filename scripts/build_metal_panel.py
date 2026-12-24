"""Aluminium version of the panel photo and the top strip: the panel of the photo skins.

Usage:
    python scripts/build_metal_panel.py <project root> [<output folder>] [strength]

Reads the cream originals in ArtSource/Panel (hardware, hardwareclean, topBar) and saves the
aluminium ones with the same names in Assets/Stokos/Art/Panel (or the output folder). The photo is split into the cream sheet's colour and what is on it
(ink, screws, slots, shadows = darker than the sheet); the paper-like bump is smoothed away and
the rest is laid over a new sheet: neutral aluminium, fine horizontal brushing and wide, soft
reflections. The brass nut of the BANG goes most of the way to aluminium; pencil turns to
graphite grey and the red ink is a little calmer (calm_ink); the glued paper labels get whiter.
strength: 1 = default, 0 = flat aluminium, more = livelier reflections.
"""
import os
import sys

import cv2
import numpy as np

CREAM = np.array([225., 214., 201.])      # lit sheet in the photo, RGB
ALU = np.array([196., 197., 197.])        # aluminium at reflection 1.0, neutral
PLATE = (160, 64, 2506, 1536)             # x0, y0, x1, y1 of the front sheet (between the handles)
HANDLE_CURVE, HANDLE_LIGHT = 0.44, 1.0   # lower curve = lighter shadows on the handles
PAPER = np.array([205., 201., 189.])      # the glued labels: greyish old paper, near the help's cards
# Labels in hardware.png (x0, y0, x1, y1): "3", the three wide ones, "4".
LABELS = [(1998, 78, 2067, 147), (1817, 756, 1974, 826), (702, 759, 859, 837), (2050, 766, 2150, 833), (2028, 907, 2106, 993)]
PENCIL_COLOUR = 0.10                      # how much of the yellowish tint the pencil marks keep
RED_COLOUR, RED_LIGHT = 0.76, 0.94        # saturation and lightness of the red ink
BRASS = (1285, 1135, 1385, 1255)          # the nut of the BANG
BRASS_COLOUR, BRASS_LIGHT = 0.13, 1.30    # what is left of its gold, and how much lighter it gets
HANDLE_SHINE = 1.0                        # gleam of the handles' outer parts


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def grain(h, w, rng, horizontal=True):
    """Brushed metal: noise stretched along the brushing, several lengths, zero mean, unit deviation."""
    if not horizontal:
        return grain(w, h, rng).T
    out = np.zeros((h, w), np.float32)
    for length, thick, amount in ((35, 0, 0.5), (160, 0, 0.8), (600, 0.6, 0.7)):
        n = rng.standard_normal((h, w + 2 * length)).astype(np.float32)
        n = cv2.blur(n, (length, 1))
        n = cv2.blur(n, (max(3, length // 2), 1))
        if thick:
            n = cv2.GaussianBlur(n, (0, 0), sigmaX=0.1, sigmaY=thick)
        n = n[:, length:length + w]
        out += amount * n / n.std()
    return out / out.std()


def bump(x, centre, width):
    return np.exp(-((x - centre) / width) ** 2)


def reflections(h, w):
    """What a horizontally brushed sheet mirrors: wide upright bands, leaning a little, around 0."""
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    u = x / w + 0.10 * (y / h - 0.5)
    r = (0.75 * bump(u, 0.27, 0.10) + 0.35 * bump(u, 0.43, 0.035) + 0.9 * bump(u, 0.70, 0.13)
         - 0.7 * bump(u, 0.09, 0.09) - 0.6 * bump(u, 0.52, 0.06) - 0.7 * bump(u, 0.93, 0.08))
    return r + 0.25 * (0.5 - y / h)


def flatten(lum, sx=9, sy=9, small=5, large=13):
    """Irons out what is left of the bump: small deviations from the sheet around go, marks and edges stay."""
    weight = smoothstep(0.55, 0.75, lum / CREAM.mean()).astype(np.float32)
    for _ in range(2):
        low = cv2.GaussianBlur(lum * weight, (0, 0), sigmaX=sx, sigmaY=sy) / np.maximum(cv2.GaussianBlur(weight, (0, 0), sigmaX=sx, sigmaY=sy), 1e-3)
        weight = weight * (1 - smoothstep(6, 16, np.abs(lum - low)))
    keep = smoothstep(small, large, np.abs(lum - low))
    return low + (lum - low) * keep


def silver(img):
    """Brass to nearly aluminium: little of the gold left, lighter, blacks kept."""
    grey = img.mean(axis=2, keepdims=True)
    out = (grey + (img - grey) * BRASS_COLOUR) * BRASS_LIGHT
    return np.where(out > 190, 190 + (out - 190) * 0.5, out)


def calm_ink(img, brass=None):
    """Hand-made marks: yellow-brown pencil to graphite, red a little less strident."""
    red = smoothstep(35, 80, img[..., 0] - img[..., 1])[..., None]
    grey = img.mean(axis=2, keepdims=True)
    pencil = grey * np.array([0.98, 1.0, 1.02]) + (img - grey) * PENCIL_COLOUR
    calmer = (grey + (img - grey) * RED_COLOUR) * RED_LIGHT
    out = pencil * (1 - red) + calmer * red
    if brass is not None:
        x0, y0, x1, y1 = brass
        out[y0:y1, x0:x1] = silver(img[y0:y1, x0:x1])
    return out


def whiten_labels(img):
    """Paper mask and its new colour: the yellowed labels go to PAPER, keeping writing, stains and edges."""
    h, w = img.shape[:2]
    mask = np.zeros((h, w), np.float32)
    white = np.zeros_like(img)
    for x0, y0, x1, y1 in LABELS:
        a = cv2.bilateralFilter(img[y0:y1, x0:x1], 0, 22, 1.5)      # palette dither
        yellow = ((a[..., 0] - a[..., 2] > 38) & (a[..., 0] - a[..., 1] < 50) & (a[..., 0] > 95)).astype(np.uint8)
        yellow = cv2.morphologyEx(yellow, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
        found = cv2.findContours(yellow, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0]
        if not found:
            continue
        shape = max(found, key=cv2.contourArea)
        if cv2.contourArea(shape) < 1500:
            continue                                   # hardwareclean has no labels
        m = np.zeros(yellow.shape, np.uint8)
        cv2.drawContours(m, [shape], -1, 1, -1)
        m = cv2.dilate(m, np.ones((3, 3), np.uint8))
        base = np.median(a[yellow > 0], axis=0)
        tone = np.clip(a.mean(axis=2, keepdims=True) / base.mean(), 0, 1.06)
        tint = a / np.maximum(a.mean(axis=2, keepdims=True), 1) / (base / base.mean())    # stains, ink hue
        white[y0:y1, x0:x1] = PAPER * tone * (0.5 + 0.5 * np.clip(tint, 0.8, 1.03))
        mask[y0:y1, x0:x1] = cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.6)
    return mask[..., None], white


def lift_shadows(lum, plate):
    """Gain that takes most of the heavy occlusion away: the handles' dark inner faces and the
    shadow they cast on the sheet. Some shading stays, so the handles keep their volume."""
    x0, y0, x1, y1 = plate
    # Handles: a curve that opens the darks; true black (holes) stays black.
    calm = cv2.GaussianBlur(cv2.medianBlur(lum.astype(np.float32), 5), (0, 0), 1.5) / CREAM.mean()   # no palette dither
    r = np.clip(calm, 0.02, 1)
    opened = HANDLE_LIGHT * np.power(r, HANDLE_CURVE)
    gain = 1 + (np.maximum(opened / r, 1) - 1) * smoothstep(0.10, 0.22, calm)
    # Sheet: its slow shading only (median over slots, screws and ink), more at the sides.
    sheet = np.clip(lum[y0:y1, x0:x1], 0, 255).astype(np.uint8)
    h, w = sheet.shape
    small = cv2.resize(sheet, (w // 8, h // 8), interpolation=cv2.INTER_AREA)
    pad = 20
    small = cv2.copyMakeBorder(small, pad, pad, pad, pad, cv2.BORDER_REPLICATE)
    small = cv2.GaussianBlur(cv2.medianBlur(small, 21).astype(np.float32), (0, 0), 3)[pad:-pad, pad:-pad]
    shade = cv2.resize(small, (w, h), interpolation=cv2.INTER_CUBIC) / CREAM.mean()
    x = np.arange(w, dtype=np.float32)
    side = 1 - smoothstep(60, 520, np.minimum(x, w - 1 - x))
    gain[y0:y1, x0:x1] = np.clip(np.power(0.98 / shade, 0.35 + 0.40 * side), 1, 1.8)
    return gain.astype(np.float32)


def convert(rgba, strength, rng, plate=None, labels=True, metal=None):
    img = rgba[..., :3].astype(np.float32)
    h, w = img.shape[:2]
    # Edge-preserving: takes the paper bump and the palette dither away, leaves ink and edges.
    smooth = cv2.bilateralFilter(img, 0, 20, 3.0)
    lum = smooth.mean(axis=2)
    if plate is not None:
        gain = lift_shadows(lum, plate)
        lum = lum * gain
        lum = flatten(lum)
    else:
        # The strip is in shadow in the photo: open it, and even it out along its length.
        lum = CREAM.mean() * np.power(np.clip(lum / CREAM.mean(), 0, 1.2), 0.62)
        lum = flatten(lum, 30, 0.8, 16, 34)
    ratio = lum / CREAM.mean()

    # The sheet: light, and of the cream's hue. Its own shading is the slow part.
    sheet = smoothstep(0.52, 0.74, ratio)

    # Coloured things: saturation well above the cream's.
    sat = (smooth.max(axis=2) - smooth.min(axis=2)) / np.maximum(smooth.max(axis=2), 1)
    coloured = smoothstep(0.24, 0.36, sat) * smoothstep(35, 70, smooth.max(axis=2))
    coloured = cv2.GaussianBlur(coloured, (0, 0), 1.0)

    if plate is None:
        # The strip is a narrow bar: livelier bands, and a specular line along its upper face.
        v = np.linspace(0, 1, h, dtype=np.float32)[:, None]
        bands = reflections(h, w)
        light = 1 + strength * (0.17 * bands + (0.24 + 0.14 * bands) * bump(v, 0.24, 0.11)
                                + 0.08 * bump(v, 0.92, 0.06) - 0.08 * bump(v, 0.66, 0.16))
        g = grain(h, w, rng)
    else:
        x0, y0, x1, y1 = plate
        # Handles: a soft reflection along their length, dimmer at the ends and in the middle.
        v = np.linspace(0, 1, h, dtype=np.float32)[:, None]
        along = 0.8 * bump(v, 0.27, 0.13) + 0.6 * bump(v, 0.73, 0.15) - 0.5 * bump(v, 0.5, 0.07) - 0.5 * v
        light = np.repeat(1 + strength * 0.16 * along, w, axis=1)
        # Their outer parts (rim, ridges, back rail) shine more, most of all the rim that faces us.
        x = np.arange(w, dtype=np.float32)
        d = np.minimum(x, w - 4 - x)[None, :]
        shine = 0.10 * (1 - smoothstep(85, 105, d)) + 0.17 * bump(d, 50, 9) + 0.08 * bump(d, 22, 6)
        light += strength * HANDLE_SHINE * shine * (0.65 + 0.6 * np.clip(along, 0, 1))
        light[y0:y1, x0:x1] = 1 + strength * 0.13 * reflections(y1 - y0, x1 - x0)
        # Handles: extruded, brushed along their length.
        g = 0.6 * grain(h, w, rng, horizontal=False)
        g[y0:y1, x0:x1] = grain(y1 - y0, x1 - x0, rng)
    light = light + 0.020 * g * sheet
    light = 1 + (light - 1) * (0.25 + 0.75 * sheet)

    tone = np.power(np.clip(ratio, 0, 1.3), 1.12)       # a bit deeper shadows than the matt photo
    out = ALU * (tone * light)[..., None]
    # Bright parts mirror a warm room, dark parts the cool one.
    out += (np.clip(light - 1, -0.2, 0.2) * sheet)[..., None] * np.array([14., 4., -10.])
    ink = calm_ink(smooth, BRASS if plate is not None else None) if labels else smooth
    out = out * (1 - coloured[..., None]) + ink * coloured[..., None]
    if plate is not None and labels:
        m, white = whiten_labels(img)
        out = out * (1 - m) + white * m
        if metal is not None:
            # Where the tilt reflection shows (PanelSheen): bare metal only, a little uneven like the brushing.
            bare = sheet * (1 - coloured) * (1 - m[..., 0]) * (rgba[..., 3] > 127) * np.clip(0.86 + 0.07 * g, 0.6, 1)
            bare[:y0, 740:1930] = 0                    # behind the top strip
            metal.append(bare)
    # Dither: 8 bits band on such slow gradients.
    out += rng.uniform(-0.5, 0.5, out.shape)
    res = rgba.copy()
    res[..., :3] = np.clip(out + 0.5, 0, 255).astype(np.uint8)
    return res


def load(path):
    from PIL import Image
    return np.array(Image.open(path).convert("RGBA"))


def main():
    from PIL import Image
    root = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(root, "Assets", "Stokos", "Art", "Panel")
    strength = float(sys.argv[3]) if len(sys.argv) > 3 else 1.0
    os.makedirs(out, exist_ok=True)
    art = os.path.join(root, "ArtSource", "Panel")
    for name, plate in (("hardware", PLATE), ("hardwareclean", PLATE), ("topBar", None)):
        rng = np.random.default_rng(1974)
        metal = []
        res = convert(load(os.path.join(art, name + ".png")), strength, rng, plate, metal=metal)
        if metal:
            h, w = metal[0].shape
            half = cv2.resize(metal[0].astype(np.float32), (w // 2, h // 2), interpolation=cv2.INTER_AREA)
            mask = np.full((h // 2, w // 2, 4), 255, np.uint8)
            mask[..., 3] = np.clip(half * 255 + 0.5, 0, 255)
            Image.fromarray(mask).save(os.path.join(out, {"hardware": "sheen", "hardwareclean": "sheenclean"}[name] + ".png"))
        Image.fromarray(res).save(os.path.join(out, name + ".png"))
        print(name, res.shape)
    if len(sys.argv) <= 2:
        # The BANG's sprites: the nut's middle and its lever.
        for name in ("Bang", "BangOn"):
            a = load(os.path.join(root, "ArtSource", "Bang", name + ".png"))
            rgb = a[..., :3].astype(np.float32)
            red = smoothstep(35, 80, rgb[..., 0] - rgb[..., 1])[..., None]      # a lit part stays lit
            a[..., :3] = np.clip(silver(rgb) * (1 - red) + rgb * red + 0.5, 0, 255).astype(np.uint8)
            Image.fromarray(a).save(os.path.join(root, "Assets", "Stokos", "Art", "Controls", "Bang", name + ".png"))


if __name__ == "__main__":
    main()
