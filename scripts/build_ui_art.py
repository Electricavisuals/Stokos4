"""Build the derived UI art of Stokos-4 Virtual V2 from the original images.

Usage:
    python scripts/build_ui_art.py <project root> [<old app ic_launcher.png>]

Outputs (all under Assets/Stokos/):
    Art/Panel/topBar.png              top strip of hardware.png, 30% longer, slots for the new button layout
    Art/Controls/Buttons/buttonWide.png / buttonWide_ON.png
                                      wide versions of the top-strip buttons, without glyph (text is UI)
    (Art/Rear/rearPanel.png is rendered by build_rear_render.py; build_rear() here only
     makes the old photo version, Art/Rear/REF/rearPanelPhoto.png, for reference.)
    Icon/ic_launcher.png              old app launcher icon (if given)

Geometry is in panel pixels (2670x1600 photo). Keep BAR_* and SLOTS in sync with
Assets/Stokos/Panel/Editor/PanelCsvImporter.cs (top bar rect) and CONTROLS.csv (button positions).
"""
import os
import shutil
import sys

from PIL import Image, ImageDraw, ImageFilter

# ---- top bar -------------------------------------------------------------
BAR_X0, BAR_X1 = 766, 1900          # crop of the original bar (with outline), x
BAR_H = 64                          # rows 0..63 (row 64 is the panel edge)
STRETCH = 0.30                      # 30% longer
OLD_HOLES = [(835, 875), (1066, 1104), (1233, 1271), (1400, 1438), (1562, 1601), (1789, 1829)]
HOLE_Y0, HOLE_Y1 = 11, 52           # slot rows (inclusive)
SEAM = 24                           # cross-fade width of the inserted texture
HOLE_RIM = 7                        # shaded rim around each slot, covered too
CLEAN_X = 1300                      # panel x of a slot-free stretch of texture (between 1277 and 1394)

NORMAL_W = 40                       # slot width of a normal button
WIDE_W = 106                        # slot width of a wide button
# Slot centres (panel x) of the new layout; must match CONTROLS.csv.
SLOTS = [
    (706, WIDE_W),    # TOGGLE_008 "PRESET", wide
    (857, WIDE_W),    # TOGGLE_001 "C" (skin), wide
    (1087, NORMAL_W), # TOGGLE_002 mute 1
    (1253, NORMAL_W), # TOGGLE_003 mute 2
    (1419, NORMAL_W), # TOGGLE_004 mute 3
    (1583, NORMAL_W), # TOGGLE_005 mute 4
    (1809, NORMAL_W), # TOGGLE_006 help
    (1965, WIDE_W),   # BUTTON_CONFIG, wide
]

# ---- rear panel ----------------------------------------------------------
REAR_CROP = (692, 286, 3437, 1912)  # outer aluminium frame in DSC_9934.JPG (3872x2592)
PANEL_SIZE = (2670, 1600)


def fill_old_holes(bar):
    """Cover each old slot (and its shaded rim) with clean texture from a slot-free area, feathered."""
    out = bar.copy()
    m = HOLE_RIM
    for (x0, x1) in OLD_HOLES:
        w = (x1 - x0 + 1) + 2 * m
        src = bar.crop((CLEAN_X - BAR_X0, HOLE_Y0 - m, CLEAN_X - BAR_X0 + w, HOLE_Y1 + m + 1))
        mask = Image.new("L", src.size, 0)
        ImageDraw.Draw(mask).rounded_rectangle((2, 2, src.width - 3, src.height - 3), radius=8, fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(1.5))
        out.paste(src, (x0 - m - BAR_X0, HOLE_Y0 - m), mask)
    return out


def lengthen(bar, extra):
    """Insert `extra` px of texture in the middle, cross-fading the seams; ends stay untouched."""
    w, h = bar.size
    mid = w // 2
    chunk_x0 = mid - extra // 2
    chunk = bar.crop((chunk_x0 - SEAM, 0, chunk_x0 + extra + SEAM, h))
    out = Image.new("RGBA", (w + extra, h), (0, 0, 0, 0))
    out.paste(bar.crop((0, 0, mid, h)), (0, 0))
    out.paste(bar.crop((mid, 0, w, h)), (mid + extra, 0))
    ramp = Image.new("L", chunk.size, 255)
    d = ImageDraw.Draw(ramp)
    for i in range(SEAM):
        a = int(255 * i / SEAM)
        d.line([(i, 0), (i, h)], fill=a)
        d.line([(chunk.width - 1 - i, 0), (chunk.width - 1 - i, h)], fill=a)
    out.paste(chunk, (mid - SEAM, 0), ramp)
    return out


def cut_slots(bar, x_origin):
    """Punch transparent rounded slots (as in the original) at the new button positions."""
    alpha = bar.getchannel("A")
    d = ImageDraw.Draw(alpha)
    for cx, sw in SLOTS:
        x0 = cx - x_origin - sw // 2
        d.rounded_rectangle((x0, HOLE_Y0, x0 + sw - 1, HOLE_Y1), radius=7, fill=0)
    bar.putalpha(alpha)
    return bar


def build_top_bar(root):
    src = Image.open(os.path.join(root, "Assets/Stokos/Art/Panel/hardware.png")).convert("RGBA")
    bar = src.crop((BAR_X0, 0, BAR_X1, BAR_H))
    bar = fill_old_holes(bar)
    extra = int(round((BAR_X1 - BAR_X0) * STRETCH))
    extra += extra % 2
    bar = lengthen(bar, extra)
    x_origin = BAR_X0 - extra // 2
    bar = cut_slots(bar, x_origin)
    path = os.path.join(root, "Assets/Stokos/Art/Panel/topBar.png")
    bar.save(path)
    print(f"topBar.png {bar.size}, panel x {x_origin}..{x_origin + bar.width - 1}, centre x {x_origin + bar.width / 2:.1f}")


def widen(sprite, target_w, left_cap, right_cap, body_col, mirror_right=False):
    """Wide button without glyph: left cap + repeated clean body column + right cap
    (or the left cap mirrored, when the glyph reaches into the right edge)."""
    w, h = sprite.size
    left = sprite.crop((0, 0, left_cap, h))
    if mirror_right:
        right_cap = left_cap
        right = left.transpose(Image.FLIP_LEFT_RIGHT)
    else:
        right = sprite.crop((w - right_cap, 0, w, h))
    body = sprite.crop((body_col, 0, body_col + 1, h))
    out = Image.new("RGBA", (target_w, h), (0, 0, 0, 0))
    out.paste(left, (0, 0))
    for x in range(left_cap, target_w - right_cap):
        out.paste(body, (x, 0))
    out.paste(right, (target_w - right_cap, 0))
    return out


def build_buttons(root):
    tdir = os.path.join(root, "Assets/Stokos/Art/Controls/Toggles")
    odir = os.path.join(root, "Assets/Stokos/Art/Controls/Buttons")
    os.makedirs(odir, exist_ok=True)
    off = Image.open(os.path.join(tdir, "toggle001Clear.png")).convert("RGBA")
    on = Image.open(os.path.join(tdir, "toggle001Clear_ON.png")).convert("RGBA")
    grow = WIDE_W - NORMAL_W
    widen(off, off.width + grow, 7, 5, 5).save(os.path.join(odir, "buttonWide.png"))
    widen(on, on.width + grow, 18, 18, 17, mirror_right=True).save(os.path.join(odir, "buttonWide_ON.png"))
    print("buttonWide.png / buttonWide_ON.png", off.width + grow, on.width + grow)


def build_rear(root):
    src = os.path.join(root, "Assets/Stokos/Art/Rear/REF/DSC_9934.JPG")
    im = Image.open(src).convert("RGB").crop(REAR_CROP).resize(PANEL_SIZE, Image.LANCZOS)
    path = os.path.join(root, "Assets/Stokos/Art/Rear/REF/rearPanelPhoto.png")
    im.save(path)
    print("rearPanelPhoto.png", im.size)


def copy_icon(root, icon):
    odir = os.path.join(root, "Assets/Stokos/Icon")
    os.makedirs(odir, exist_ok=True)
    shutil.copyfile(icon, os.path.join(odir, "ic_launcher.png"))
    print("ic_launcher.png", Image.open(icon).size)


def main():
    root = sys.argv[1]
    build_top_bar(root)
    build_buttons(root)
    build_rear(root)
    if len(sys.argv) > 2:
        copy_icon(root, sys.argv[2])


if __name__ == "__main__":
    main()
