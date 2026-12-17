"""Builds the Android adaptive icon layers from the old app's launcher icon.

Usage: python scripts/build_icon.py [<project root>]

Input:  Assets/Stokos/Icon/ic_launcher.png (144x144, res/drawable-xxhdpi of the old app; full-bleed
        cream panel with rounded transparent corners).
Output (432x432 = 108 dp at xxxhdpi):
  Assets/Stokos/Icon/icon_adaptive_back.png  cream ground, the panel's colour with a faint brushed grain
  Assets/Stokos/Icon/icon_adaptive_fore.png  the icon (58 dp), centred inside the 66 dp safe zone, so that no
                                             launcher mask (circle, squircle, rounded square) cuts it
The icon has no border, so its rounded edge melts into the ground of the same colour.
"""
import sys
import numpy as np
from PIL import Image

SIZE = 432          # 108 dp at xxxhdpi
ICON = 232          # 58 dp: inside the 66 dp safe zone, so a circle mask keeps the corners (R2, fader tops)


def main(root):
    icon = Image.open(f"{root}/Assets/Stokos/Icon/ic_launcher.png").convert("RGBA")
    a = np.asarray(icon).astype(np.float32)

    # Ground colour: the opaque pixels along the icon's edge.
    edge = np.concatenate([a[4:-4, :3], a[4:-4, -3:], a[:3, 4:-4], a[-3:, 4:-4]], axis=None).reshape(-1, 4)
    edge = edge[edge[:, 3] > 250][:, :3]
    ground = np.median(edge, axis=0)

    # Faint horizontal brushing, like the panel in the icon.
    rng = np.random.default_rng(7)
    rows = rng.normal(0.0, 1.0, (SIZE, 1))
    grain = rng.normal(0.0, 1.0, (SIZE, SIZE))
    # Smear the per-pixel noise along x (brushed metal look).
    k = np.ones(25) / 25.0
    grain = np.apply_along_axis(lambda r: np.convolve(np.pad(r, 12, mode="wrap"), k, mode="valid"), 1, grain)
    shade = rows * 1.2 + grain * 4.0
    back = np.clip(ground[None, None, :] + shade[..., None], 0, 255).astype(np.uint8)
    Image.fromarray(back, "RGB").save(f"{root}/Assets/Stokos/Icon/icon_adaptive_back.png")

    fore = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    big = icon.resize((ICON, ICON), Image.LANCZOS)
    off = (SIZE - ICON) // 2
    fore.alpha_composite(big, (off, off))
    fore.save(f"{root}/Assets/Stokos/Icon/icon_adaptive_fore.png")
    print("ground", ground.round().astype(int).tolist(), "->", f"{root}/Assets/Stokos/Icon/icon_adaptive_*.png")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
