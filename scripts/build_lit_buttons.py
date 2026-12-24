"""Lit buttons of the top strip, with more bloom.

Usage: python scripts/build_lit_buttons.py <project root>

Reads the original lit sprites in ArtSource/Toggles/*_ON.png and writes them to
Assets/Stokos/Art/Controls/Toggles/ on a CANVAS square: the button's body exactly in the middle
(so it covers the unlit one), its own small halo replaced by a wider, stronger one.
"""
import glob
import os
import sys

import cv2
import numpy as np
from PIL import Image

CANVAS = 180
# Halo layers: blur (px), opacity, colour. Tight and hot to wide and deep.
HALO = ((4, 0.75, (255, 92, 72)), (11, 0.70, (255, 48, 38)), (26, 0.75, (240, 24, 20)))
FACE_BLOOM = 0.55      # light the letter spills over the button's face


def build(path, out):
    img = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    ys, xs = np.nonzero(img[..., 3] > 250)          # the body, without the old halo
    body = img[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    h, w = body.shape[:2]
    rgb = np.zeros((CANVAS, CANVAS, 3), np.float32)
    mask = np.zeros((CANVAS, CANVAS), np.float32)
    x, y = (CANVAS - w) // 2, (CANVAS - h) // 2
    rgb[y:y + h, x:x + w] = body[..., :3]
    mask[y:y + h, x:x + w] = np.where(body[..., 3] > 250, 1.0, 0.0)

    # The letter glows: its white blurred over the face (screen).
    letter = np.clip((rgb[..., 1] - 150) / 105, 0, 1) * mask
    spill = (0.6 * cv2.GaussianBlur(letter, (0, 0), 3) + 0.6 * cv2.GaussianBlur(letter, (0, 0), 7))[..., None]
    rgb = 255 - (255 - rgb) * (1 - np.clip(FACE_BLOOM * spill * np.array([1.0, 0.62, 0.55]), 0, 1))

    # Halo behind, widest first ("over" compositing, straight alpha at the end).
    acc = np.zeros((CANVAS, CANVAS, 3), np.float32)
    alpha = np.zeros((CANVAS, CANVAS, 1), np.float32)
    edge = np.hypot(*np.meshgrid(np.arange(CANVAS) - CANVAS / 2 + .5, np.arange(CANVAS) - CANVAS / 2 + .5))
    fade = np.clip((CANVAS / 2 - edge) / 25, 0, 1)
    for blur, opacity, colour in reversed(HALO):
        g = cv2.GaussianBlur(mask, (0, 0), blur)
        a = (np.clip(g * opacity * 1.25, 0, 1) * fade)[..., None]
        acc = np.array(colour, np.float32) * a + acc * (1 - a)
        alpha = a + alpha * (1 - a)
    m = cv2.GaussianBlur(mask, (0, 0), 0.5)[..., None] * mask[..., None]
    acc = rgb * m + acc * (1 - m)
    alpha = m + alpha * (1 - m)
    res = np.concatenate([acc / np.maximum(alpha, 1e-4), alpha * 255], axis=2)
    Image.fromarray(np.clip(res + 0.5, 0, 255).astype(np.uint8), "RGBA").save(out)
    print(os.path.basename(out), "body", w, h)


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    for path in sorted(glob.glob(os.path.join(root, "ArtSource/Toggles/*_ON.png"))):
        build(path, os.path.join(root, "Assets/Stokos/Art/Controls/Toggles", os.path.basename(path)))


if __name__ == "__main__":
    main()
