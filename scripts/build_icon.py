r"""Builds the Android adaptive icon layers from the old app's launcher icon.

Usage: python scripts/build_icon.py [<project root>]

Input:  ArtSource/Icon/icon-1024.png (1024x1024, the old app's icon master, copied from
        E:\FEINES\Stokos-4_Virtual\RENDER\ICONS\; full-bleed cream panel with rounded transparent
        corners, no border).
Output: Assets/Stokos/Icon/icon-1024.png, the same icon in aluminium (see build_metal_panel.py), and
        Assets/Stokos/Icon/Adaptive/{back,fore,mono}_<size>.png for every adaptive icon size Unity asks
        for (108 dp at xxxhdpi 432, xxhdpi 324, xhdpi 216, hdpi 162, mdpi 108, ldpi 81):
  back  brushed aluminium; its soft reflection runs on through the icon
  fore  the icon (58 dp), centred inside the 66 dp safe zone, so that no launcher mask
        (circle, squircle, rounded square) cuts it; its feathered edge melts into the ground of the same colour
  mono  monochrome layer (Android 13 themed icons): white, alpha = how much darker than the (cream) panel
        each pixel is (faders, switches, knob rim, writing)
Each size is resampled from a 432 master (Lanczos), so the small ones stay sharp.
Also the Android TV adaptive banner, Adaptive/banner_{back,fore}_<width>.png (640x360 .. 160x90):
  back  the aluminium panel (Assets/Stokos/Art/Panel/hardware.png) cropped to 16:9
  fore  empty (the photo already carries the name)
"""
import os
import sys
import cv2
import numpy as np
from PIL import Image, ImageFilter

import build_metal_panel as metal

MASTER = 432        # 108 dp at xxxhdpi
ICON_DP = 58        # inside the 66 dp safe zone, so a circle mask keeps the corners (R2, fader tops)
SIZES = [432, 324, 216, 162, 108, 81]
BANNERS = [(640, 360), (480, 270), (320, 180), (240, 135), (160, 90)]


KNOB = ((660, 660), 156)                    # in icon-1024


def reflection():
    """Light on the 108 dp square (MASTER px), around 1: a wide leaning band and a fainter one."""
    y, x = np.mgrid[0:MASTER, 0:MASTER].astype(np.float32) / MASTER
    u = x + 0.35 * (y - 0.5)
    return 1 + 0.15 * metal.bump(u, 0.36, 0.13) + 0.10 * metal.bump(u, 0.80, 0.09) - 0.09 * metal.bump(u, 0.60, 0.09) - 0.08 * y


def aluminium(icon, ground, light):
    """The cream icon in aluminium; light: the reflection over the icon's square."""
    a = np.asarray(icon).astype(np.float32)
    img, n = a[..., :3], a.shape[0]
    smooth = cv2.bilateralFilter(img, 0, 26, 4)
    ratio = metal.flatten(smooth.mean(axis=2), 26, 26, 14, 34) / ground.mean()
    sheet = metal.smoothstep(0.6, 0.82, ratio)
    sat = (smooth.max(axis=2) - smooth.min(axis=2)) / np.maximum(smooth.max(axis=2), 1)
    coloured = metal.smoothstep(0.26, 0.40, sat) * metal.smoothstep(45, 80, smooth.max(axis=2))
    knob = np.zeros((n, n), np.float32)
    cv2.circle(knob, KNOB[0], KNOB[1], 1.0, -1)
    knob = cv2.GaussianBlur(knob, (0, 0), 1.2)
    coloured = (cv2.GaussianBlur(coloured, (0, 0), 1.2) * (1 - knob))[..., None]
    grain = metal.grain(n, n, np.random.default_rng(7))
    lit = 1 + (cv2.resize(light, (n, n), interpolation=cv2.INTER_CUBIC) - 1 + 0.022 * grain) * sheet
    out = metal.ALU * (np.clip(ratio, 0, 1.3) * lit)[..., None]
    turned = np.clip(img.mean(axis=2, keepdims=True) * 1.12, 0, 255) * np.array([1.0, 1.0, 1.005])   # the knob: neutral, all its rings
    out = out * (1 - knob[..., None]) + turned * knob[..., None]
    out = out * (1 - coloured) + metal.calm_ink(img) * coloured
    return Image.fromarray(np.dstack([np.clip(out + 0.5, 0, 255), a[..., 3]]).astype(np.uint8), "RGBA")


def main(root):
    icon = Image.open(f"{root}/ArtSource/Icon/icon-1024.png").convert("RGBA")
    a = np.asarray(icon).astype(np.float32)

    # Ground colour: the opaque pixels along the icon's edge.
    n = a.shape[0]
    e, w = n // 30, max(3, n // 48)
    edge = np.concatenate([a[e:-e, :w], a[e:-e, -w:], a[:w, e:-e], a[-w:, e:-e]], axis=None).reshape(-1, 4)
    edge = edge[edge[:, 3] > 250][:, :3]
    ground = np.median(edge, axis=0)

    # Background: brushed aluminium with the reflection.
    light = reflection()
    side = MASTER * ICON_DP // 108
    off = (MASTER - side) // 2
    grain = metal.grain(MASTER, MASTER, np.random.default_rng(7))
    back = metal.ALU * (light + 0.014 * grain)[..., None]
    back = Image.fromarray(np.clip(back + 0.5, 0, 255).astype(np.uint8), "RGB")
    cream = icon
    icon = aluminium(cream, ground, light[off:off + side, off:off + side])
    icon.save(f"{root}/Assets/Stokos/Icon/icon-1024.png")
    icon.resize((144, 144), Image.LANCZOS).save(f"{root}/Assets/Stokos/Icon/ic_launcher.png")   # the old launcher size

    # Foreground: the icon centred.
    fore = Image.new("RGBA", (MASTER, MASTER), (0, 0, 0, 0))
    fore.alpha_composite(icon.resize((side, side), Image.LANCZOS), (off, off))
    # Feather the icon's rounded edge (its rim is a touch lighter than the panel) so it melts into the ground.
    alpha = fore.getchannel("A").filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(4))
    fore.putalpha(Image.fromarray((np.asarray(fore.getchannel("A"), np.float32) * np.asarray(alpha, np.float32) / 255.0).astype(np.uint8)))

    # Monochrome: white, opaque where the icon is darker than the panel (the launcher tints it).
    # Measured on the cream icon: the aluminium's reflections are not marks.
    f = np.zeros((MASTER, MASTER, 4), np.float32)
    f[off:off + side, off:off + side] = np.asarray(cream.resize((side, side), Image.LANCZOS))
    f[..., 3] = np.asarray(fore.getchannel("A"))
    lum = f[..., :3] @ np.array([0.299, 0.587, 0.114])
    ground_lum = float(ground @ np.array([0.299, 0.587, 0.114]))
    dark = np.clip((ground_lum - 18.0 - lum) / 70.0, 0.0, 1.0) * (f[..., 3] / 255.0)
    mono = np.zeros((MASTER, MASTER, 4), np.uint8)
    mono[..., :3] = 255
    mono[..., 3] = (dark * 255).astype(np.uint8)
    mono = Image.fromarray(mono, "RGBA")

    out = f"{root}/Assets/Stokos/Icon/Adaptive"
    os.makedirs(out, exist_ok=True)
    for size in SIZES:
        for name, img in (("back", back), ("fore", fore), ("mono", mono)):
            (img if size == MASTER else img.resize((size, size), Image.LANCZOS)).save(f"{out}/{name}_{size}.png")

    photo = Image.open(f"{root}/Assets/Stokos/Art/Panel/hardware.png").convert("RGBA")
    panel = Image.new("RGBA", photo.size, (28, 28, 28, 255))
    panel.alpha_composite(photo)
    panel = panel.convert("RGB")
    pw, ph = panel.size
    h = pw * 9 // 16
    panel = panel.crop((0, (ph - h) // 2, pw, (ph - h) // 2 + h))
    for w, h in BANNERS:
        panel.resize((w, h), Image.LANCZOS).save(f"{out}/banner_back_{w}.png")
        Image.new("RGBA", (w, h), (0, 0, 0, 0)).save(f"{out}/banner_fore_{w}.png")
    print("ground", ground.round().astype(int).tolist(), "->", out, len(SIZES) * 3 + len(BANNERS) * 2, "files")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
