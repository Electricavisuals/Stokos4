r"""Builds the Android adaptive icon layers from the old app's launcher icon.

Usage: python scripts/build_icon.py [<project root>]

Input:  Assets/Stokos/Icon/icon-1024.png (1024x1024, the old app's icon master, copied from
        E:\FEINES\Stokos-4_Virtual\RENDER\ICONS\; full-bleed cream panel with rounded transparent
        corners, no border).
Output: Assets/Stokos/Icon/Adaptive/{back,fore,mono}_<size>.png for every adaptive icon size Unity asks
        for (108 dp at xxxhdpi 432, xxhdpi 324, xhdpi 216, hdpi 162, mdpi 108, ldpi 81):
  back  cream ground, the panel's colour with a faint brushed grain
  fore  the icon (58 dp), centred inside the 66 dp safe zone, so that no launcher mask
        (circle, squircle, rounded square) cuts it; its feathered edge melts into the ground of the same colour
  mono  monochrome layer (Android 13 themed icons): white, alpha = how much darker than the cream panel
        each pixel is (faders, switches, knob rim, writing)
Each size is resampled from a 432 master (Lanczos), so the small ones stay sharp.
Also the Android TV adaptive banner, Adaptive/banner_{back,fore}_<width>.png (640x360 .. 160x90):
  back  the panel photo (Art/Panel/hardware.png) cropped to 16:9
  fore  empty (the photo already carries the name)
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

MASTER = 432        # 108 dp at xxxhdpi
ICON_DP = 58        # inside the 66 dp safe zone, so a circle mask keeps the corners (R2, fader tops)
SIZES = [432, 324, 216, 162, 108, 81]
BANNERS = [(640, 360), (480, 270), (320, 180), (240, 135), (160, 90)]


def main(root):
    icon = Image.open(f"{root}/Assets/Stokos/Icon/icon-1024.png").convert("RGBA")
    a = np.asarray(icon).astype(np.float32)

    # Ground colour: the opaque pixels along the icon's edge.
    n = a.shape[0]
    e, w = n // 30, max(3, n // 48)
    edge = np.concatenate([a[e:-e, :w], a[e:-e, -w:], a[:w, e:-e], a[-w:, e:-e]], axis=None).reshape(-1, 4)
    edge = edge[edge[:, 3] > 250][:, :3]
    ground = np.median(edge, axis=0)

    # Background: ground colour with a faint horizontal brushing, like the panel in the icon.
    rng = np.random.default_rng(7)
    rows = rng.normal(0.0, 1.0, (MASTER, 1))
    grain = rng.normal(0.0, 1.0, (MASTER, MASTER))
    k = np.ones(25) / 25.0
    grain = np.apply_along_axis(lambda r: np.convolve(np.pad(r, 12, mode="wrap"), k, mode="valid"), 1, grain)
    shade = rows * 1.2 + grain * 4.0
    back = Image.fromarray(np.clip(ground[None, None, :] + shade[..., None], 0, 255).astype(np.uint8), "RGB")

    # Foreground: the icon centred.
    side = MASTER * ICON_DP // 108
    off = (MASTER - side) // 2
    fore = Image.new("RGBA", (MASTER, MASTER), (0, 0, 0, 0))
    fore.alpha_composite(icon.resize((side, side), Image.LANCZOS), (off, off))
    # Feather the icon's rounded edge (its rim is a touch lighter than the panel) so it melts into the ground.
    alpha = fore.getchannel("A").filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(4))
    fore.putalpha(Image.fromarray((np.asarray(fore.getchannel("A"), np.float32) * np.asarray(alpha, np.float32) / 255.0).astype(np.uint8)))

    # Monochrome: white, opaque where the icon is darker than the panel (the launcher tints it).
    f = np.asarray(fore).astype(np.float32)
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

    panel = Image.open(f"{root}/Assets/Stokos/Art/Panel/hardware.png").convert("RGB")
    pw, ph = panel.size
    h = pw * 9 // 16
    panel = panel.crop((0, (ph - h) // 2, pw, (ph - h) // 2 + h))
    for w, h in BANNERS:
        panel.resize((w, h), Image.LANCZOS).save(f"{out}/banner_back_{w}.png")
        Image.new("RGBA", (w, h), (0, 0, 0, 0)).save(f"{out}/banner_fore_{w}.png")
    print("ground", ground.round().astype(int).tolist(), "->", out, len(SIZES) * 3 + len(BANNERS) * 2, "files")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
