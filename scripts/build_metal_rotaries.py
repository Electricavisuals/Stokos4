"""Rotary switches ("galetes") in aluminium, to go with the knobs and the panel.

usage: python scripts/build_metal_rotaries.py <project> [output folder]

Reads the cream originals in ArtSource/RotarySwitches and writes Art/Controls/RotarySwitches.
The faces lose the cream and get the knobs' turned reflection (knobSpecular.png), which stays put
while the switch turns, like a real light; the brown body and the halo around it go neutral.
"""
import glob
import os
import sys

import cv2
import numpy as np
from PIL import Image

COLOUR = 0.10        # cream and brown left
FACE_LIGHT = 0.90    # the originals' faces are burnt out next to the panel
TURNED = 0.75        # strength of the turned reflection
BODY_LIGHT = 0.80    # the upper pair's body is lighter than the knobs' rim


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def convert(rgba, spec):
    img, alpha = rgba[..., :3], rgba[..., 3:]
    h, w = img.shape[:2]
    grey = img.mean(axis=2, keepdims=True)
    out = grey + (img - grey) * COLOUR
    light = smoothstep(95, 165, grey)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # The faces, without the thin white pointer line (it stays white).
    bright = (light[..., 0] > 0.5).astype(np.uint8)
    face = cv2.morphologyEx(bright, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11)))
    face = cv2.GaussianBlur(cv2.dilate(face, np.ones((3, 3), np.uint8)).astype(np.float32), (0, 0), 0.8)[..., None]
    # Centred on the sprite, where it turns, so the light does not move from one position to the next.
    turned = cv2.remap(spec, xx - np.float32(w / 2) + 86.0, yy - np.float32(h / 2) + 86.5, cv2.INTER_LINEAR,
                       borderMode=cv2.BORDER_REPLICATE)[..., None]
    metal = out * FACE_LIGHT * (1 + TURNED * (turned - 1))
    body = out * (BODY_LIGHT + (1 - BODY_LIGHT) * light)
    out = body * (1 - face) + metal * face
    return np.dstack([np.clip(out, 0, 250), alpha])


def main():
    project = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(project, "Assets/Stokos/Art/Controls/RotarySwitches")
    s = np.array(Image.open(os.path.join(project, "Assets/Stokos/Art/Controls/Knobs/knobSpecular.png")).convert("RGBA")).astype(np.float32)
    inside = s[..., 3] > 250
    spec = s[..., :3].mean(axis=2)
    mean = spec[inside].mean()
    spec = np.where(inside, spec / mean, 1).astype(np.float32)
    for f in sorted(glob.glob(os.path.join(project, "ArtSource/RotarySwitches/*.png"))):
        res = convert(np.array(Image.open(f).convert("RGBA")).astype(np.float32), spec)
        Image.fromarray((res + 0.5).astype(np.uint8)).save(os.path.join(out, os.path.basename(f)))


if __name__ == "__main__":
    main()
