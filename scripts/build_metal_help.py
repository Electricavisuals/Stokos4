"""Help sheet in the aluminium look.

Usage: python scripts/build_metal_help.py <project root> [<output.png>]

Reads ArtSource/Panel/help.png (Albert's cream and yellow one). The panel in it goes through
build_metal_panel.convert; the yellow cards turn old-paper grey (CARD, the same as ConfigView.Paper) by
un-mixing the yellow, so letters, logos and their smooth edges stay as they are; the brown ground
turns into the app's backdrop. The frame of the rear panel (configuration page) turns into aluminium too.
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image

import build_metal_panel as metal

YELLOW = np.array([239., 233., 177.])
CARD = np.array([216., 213., 203.])        # greyish old paper, a hint of cream
BACKDROP = 28
LOGO = (1810, 1130, 2070, 1200)                       # telenoika: orange, has yellow in it
ORANGE_B = 33.
KEEP = [((846, 690), 74), ((851, 976), 74), ((852, 1140), 70)]   # knobs: centre, radius
BANG = ((539, 1068), 34)                              # its brass nut: centre, radius
THUMB = (1234, 155, 1625, 403)                        # little picture of the four modules


REAR_FRAME = (85, 32, 2613, 1571)                     # inside of the cream frame of rearPanel.png


def rear(root):
    img = metal.load(os.path.join(root, "ArtSource/Rear/rearPanel.png"))[..., :3].astype(np.float32)
    h, w = img.shape[:2]
    rng = np.random.default_rng(1974)
    x0, y0, x1, y1 = REAR_FRAME
    lum = metal.flatten(cv2.bilateralFilter(img, 0, 20, 3.0).mean(axis=2), 14, 14, 10, 24) / 226.0
    upright = np.zeros((h, w), bool)
    upright[:, :x0] = upright[:, x1:] = True
    g = np.where(upright, metal.grain(h, w, rng, horizontal=False), metal.grain(h, w, rng))
    v, u = np.linspace(0, 1, h)[:, None], np.linspace(0, 1, w)[None, :]
    along = np.where(upright, metal.bump(v, 0.3, 0.16) + 0.8 * metal.bump(v, 0.78, 0.14),
                     metal.bump(u, 0.27, 0.12) + metal.bump(u, 0.72, 0.14))
    out = metal.ALU * (lum * (0.98 + 0.12 * along + 0.02 * g))[..., None]
    out[y0:y1, x0:x1] = img[y0:y1, x0:x1]
    Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8), "RGB").save(
        os.path.join(root, "Assets/Stokos/Art/Rear/rearPanel.png"))


def main():
    root = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(root, "Assets/Stokos/Art/Panel/help.png")
    src = metal.load(os.path.join(root, "ArtSource/Panel/help.png"))
    img = src[..., :3].astype(np.float32)
    h, w = img.shape[:2]
    r, g, b = img[..., 0], img[..., 1], img[..., 2]

    # Cards: big yellow shapes, holes (text, photo) filled.
    yellow = ((g - b > 35) & (r - g < 25) & (g > 120)).astype(np.uint8)
    yellow = cv2.morphologyEx(yellow, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    cards = np.zeros((h, w), np.uint8)
    contours = [c for c in cv2.findContours(yellow, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0] if cv2.contourArea(c) > 9000]
    cv2.drawContours(cards, contours, -1, 1, -1)
    cards = cv2.dilate(cards, np.ones((3, 3), np.uint8))

    share = np.clip((g - b) / (YELLOW[1] - YELLOW[2]), 0, 1)       # how much of a pixel is card
    x0, y0, x1, y1 = LOGO
    share[y0:y1, x0:x1] = np.clip((b[y0:y1, x0:x1] - ORANGE_B) / (YELLOW[2] - ORANGE_B), 0, 1)
    card = img + share[..., None] * (CARD - YELLOW)

    panel = metal.convert(src, 1.0, np.random.default_rng(1974), metal.PLATE, labels=False)[..., :3].astype(np.float32)
    plain = img.mean(axis=2, keepdims=True) * metal.ALU / metal.CREAM.mean()   # recoloured only, all its detail
    red = metal.smoothstep(60, 110, r - g)[..., None]
    plain = plain * (1 - red) + img * red
    soft = np.zeros((h, w), np.float32)
    for c, radius in KEEP:
        cv2.circle(soft, c, radius, 1.0, -1)
    x0, y0, x1, y1 = THUMB
    soft[y0:y1, x0:x1] = 1
    soft = cv2.GaussianBlur(soft, (0, 0), 1.5)[..., None]
    panel = panel * (1 - soft) + plain * soft

    nut = np.zeros((h, w), np.float32)
    cv2.circle(nut, BANG[0], BANG[1], 1.0, -1)
    nut = cv2.GaussianBlur(nut, (0, 0), 1.0)[..., None] * (1 - red)
    panel = panel * (1 - nut) + metal.silver(panel) * nut

    # The handles and the outline are those of the panel photo (same geometry); the ground is the app's.
    front = metal.convert(metal.load(os.path.join(root, "ArtSource/Panel/hardware.png")), 1.0,
                          np.random.default_rng(1974), metal.PLATE).astype(np.float32)
    solid = (front[..., 3:] > 127).astype(np.float32)
    front = front[..., :3] * solid + BACKDROP * (1 - solid)
    x0, y0, x1, y1 = metal.PLATE
    panel[:, :x0] = front[:, :x0]
    panel[:, x1:] = front[:, x1:]
    for rows in (slice(0, y0), slice(y1, h)):
        panel[rows] = panel[rows] * solid[rows] + BACKDROP * (1 - solid[rows])

    m = cards[..., None].astype(np.float32)
    res = panel * (1 - m) + card * m
    Image.fromarray(np.clip(res + 0.5, 0, 255).astype(np.uint8), "RGB").save(out)
    if len(sys.argv) <= 2:
        rear(root)
    print("help:", len(contours), "cards")


if __name__ == "__main__":
    main()
