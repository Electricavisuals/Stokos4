"""Square letter buttons of the V2 top strip (P = presets, U = UI skin; C = config uses the
original "C" button as is) and the matching square holes in Art/Panel/topBar.png.

The new buttons are made from the original "C" button of the old app (toggle001Clear, off and
on): its letter is erased (harmonic in-painting of the face, which keeps the glow of the lit
button) and a new letter is drawn in the same style. The lettering of the original buttons is
Impact stretched horizontally (identified by matching the glyph masks of C 1 2 3 4 ! against
candidate fonts); the stretch and size are fitted on the original "C", so a redrawn "C" lands on
the original one. Only the rendered bitmaps go into the project, not the font.

topBar.png: the three wide holes (PRESET, C, CONFIG of the first V2 strip) are filled with plain
strip and square holes are cut at the new buttons, copied from the hole of button "1". The
script is idempotent: it always starts from the strip columns, not from the previous result.

Works on the cream originals in ArtSource/; afterwards run build_metal_panel.py (strip) and
build_lit_buttons.py (lit sprites), and copy the unlit P and U sprites to Assets.

usage: python scripts/build_letter_buttons.py <project root> [<font.ttf>] [--check]
(--check also writes the redrawn "C" to %TEMP% to compare with the original)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
ROOT = ARGS[0] if ARGS else "."
FONT = ARGS[1] if len(ARGS) > 1 else "C:/Windows/Fonts/impact.ttf"
TOG = os.path.join(ROOT, "ArtSource/Toggles")
TOPBAR = os.path.join(ROOT, "ArtSource/Panel/topBar.png")

SS = 8  # supersampling of the glyph coverage

# Original glyph style (measured on the original sprites).
OFF_EDGE = np.array([236, 54, 51], float)
OFF_FILL = np.array([255, 166, 151], float)
ON_EDGE = np.array([255, 140, 128], float)
ON_FILL = np.array([255, 255, 252], float)

# ---------------------------------------------------------------- glyphs


def load(name):
    return np.asarray(Image.open(os.path.join(TOG, name)).convert("RGBA")).astype(float)


def dilate(m, r=1):
    out = m.copy()
    for _ in range(r):
        o = out.copy()
        o[1:] |= out[:-1]
        o[:-1] |= out[1:]
        o[:, 1:] |= out[:, :-1]
        o[:, :-1] |= out[:, 1:]
        out = o
    return out


def inpaint(img, mask, iters=3000):
    """Harmonic fill of the masked pixels from their surroundings (RGB only)."""
    out = img.copy()
    rgb = out[..., :3]
    m = mask[..., None]
    for _ in range(iters):
        avg = (np.roll(rgb, 1, 0) + np.roll(rgb, -1, 0) + np.roll(rgb, 1, 1) + np.roll(rgb, -1, 1)) / 4
        rgb = np.where(m, avg, rgb)
    out[..., :3] = rgb
    return out


def glyph_region(img, lit):
    """Pixels of the letter (fill and its anti-aliased edge) inside the button face."""
    h, w = img.shape[:2]
    r, g = img[..., 0], img[..., 1]
    m = (g > 125) if lit else (r > 190)
    inner = np.zeros_like(m)
    if lit:
        ys, xs = np.nonzero(img[..., 3] > 250)
        inner[ys.min() + 4:ys.max() - 6, xs.min() + 4:xs.max() - 3] = True
    else:
        inner[4:h - 8, 4:w - 4] = True
    return m & inner


def fill_bbox(img, lit):
    """Bounding box (float, pixel edges) of the letter body: the pixels that are mostly fill."""
    g = img[..., 1]
    m = (g > 200) if lit else (g > 100)
    m &= glyph_region(img, lit)
    ys, xs = np.nonzero(m)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def hires_glyph(font, ch):
    im = Image.new("L", (font.size * 3, font.size * 3), 0)
    ImageDraw.Draw(im).text((font.size, font.size), ch, font=font, fill=255)
    return im.crop(im.getbbox())


def coverage(shape, ch, font, sx, box):
    """Coverage (0..1) of glyph ch, stretched by sx, with its bbox centred on box's centre and
    scaled so its height is the height of box (for "C": exactly box)."""
    h, w = shape
    g = hires_glyph(font, ch)
    gw, gh = g.size
    ref = hires_glyph(font, "C").size[1]  # same scale for every letter: cap height of "C"
    k = (box[3] - box[1]) * SS / ref
    tw, th = max(1, round(gw * k * sx)), max(1, round(gh * k))
    tw = min(tw, round((box[2] - box[0]) * SS))  # no letter wider than the original "C"
    g = g.resize((tw, th), Image.LANCZOS)
    canvas = Image.new("L", (w * SS, h * SS), 0)
    cx, cy = (box[0] + box[2]) * 0.5 * SS, (box[1] + box[3]) * 0.5 * SS
    canvas.paste(g, (round(cx - tw / 2), round(cy - th / 2)))
    return np.asarray(canvas.resize((w, h), Image.BOX)).astype(float) / 255.0


def paint(face, cov, edge, fill):
    a = cov[..., None]
    lo = face[..., :3] + (edge - face[..., :3]) * np.clip(a * 2, 0, 1)
    rgb = np.where(a < 0.5, lo, edge + (fill - edge) * np.clip(a * 2 - 1, 0, 1))
    out = face.copy()
    out[..., :3] = rgb
    return out


def blank_face(img, lit):
    """The button without its letter. The unlit face is flat: the letter is painted over with the
    face colour, up to the bevel (diffusing would drag the bevel's light inwards). The lit face
    has a glow, so it is filled by diffusion."""
    m = dilate(glyph_region(img, lit), 2)
    if lit:
        return inpaint(img, m)
    h, w = img.shape[:2]
    inner = np.zeros_like(m)
    inner[3:h - 8, 3:w - 4] = True  # inside the bevel
    face_rgb = np.median(img[inner & ~m][:, :3], axis=0)
    out = img.copy()
    out[m & inner, :3] = face_rgb
    return out


def fit_stretch(img, lit, font, box):
    """Horizontal stretch of the font that best redraws the original "C"."""
    target = img[..., 1]
    face = blank_face(img, lit)
    best = None
    for sx in np.arange(1.2, 3.01, 0.05):
        cov = coverage(img.shape[:2], "C", font, sx, box)
        out = paint(face, cov, ON_EDGE if lit else OFF_EDGE, ON_FILL if lit else OFF_FILL)
        err = np.abs(out[..., 1] - target).mean()
        if best is None or err < best[0]:
            best = (err, sx)
    return best[1], best[0]


def build_buttons(font):
    made = {}
    for lit, src in ((False, "toggle001Clear.png"), (True, "toggle001Clear_ON.png")):
        img = load(src)
        box = fill_bbox(img, lit)
        sx, err = fit_stretch(img, lit, font, box)
        face = blank_face(img, lit)
        print(f"{src}: letter box {box}, Impact stretch x{sx:.2f}, mean error {err:.1f}/255")
        for ch, name in (("P", "togglePreset"), ("U", "toggleUi"), ("C", "toggleRedrawnC")):
            cov = coverage(img.shape[:2], ch, font, sx, box)
            out = paint(face, cov, ON_EDGE if lit else OFF_EDGE, ON_FILL if lit else OFF_FILL)
            made[(name, lit)] = out
    return made


def save(arr, path):
    Image.fromarray(np.clip(arr + 0.5, 0, 255).astype(np.uint8), "RGBA").save(path)


# ---------------------------------------------------------------- top strip

SQUARE_SRC = (471, 510)  # hole of button "1" in topBar.png
BEVEL = 6  # columns of strip copied around a hole
CLEAN = 326  # first column of a plain run of strip (between the C hole and the "1" hole)
WIDE_HOLES = [(57, 162), (208, 313), (1316, 1421)]
STRIP_X = 596  # topBar left edge in panel pixels
SQUARE_CENTRES = [706, 857, 1965]  # PRESET (P), skin (U), CONFIG (C), panel x


def build_topbar():
    a = np.asarray(Image.open(TOPBAR).convert("RGBA")).copy()
    for x0, x1 in WIDE_HOLES:
        w = x1 - x0 + 1 + 2 * BEVEL
        a[:, x0 - BEVEL:x0 - BEVEL + w] = a[:, CLEAN:CLEAN + w]
    s0, s1 = SQUARE_SRC
    patch = a[:, s0 - BEVEL:s1 + 1 + BEVEL].copy()
    src_centre = STRIP_X + (s0 + s1 + 1) / 2  # 1087, the centre of button "1"
    for c in SQUARE_CENTRES:
        x = round(c - STRIP_X - (s1 + 1 - s0) / 2) - BEVEL
        a[:, x:x + patch.shape[1]] = patch
    Image.fromarray(a, "RGBA").save(TOPBAR)
    print(f"topBar.png: square holes at panel x {SQUARE_CENTRES} (source hole centre {src_centre})")


def main():
    font = ImageFont.truetype(FONT, 400)
    made = build_buttons(font)
    for (name, lit), arr in made.items():
        if name == "toggleRedrawnC":
            continue  # check only: the C button keeps the original sprite
        save(arr, os.path.join(TOG, name + ("_ON" if lit else "") + ".png"))
    if "--check" in sys.argv:
        for lit in (False, True):
            save(made[("toggleRedrawnC", lit)], os.path.join(os.environ.get("TEMP", "."), f"redrawnC{'_ON' if lit else ''}.png"))
    build_topbar()


if __name__ == "__main__":
    main()
