#!/usr/bin/python3
"""
tools/slice_city_vfx_v3_art.py

Slices the 13 zero-ring-spam comic hand-drawn VFX sprites into Assets/Mori/ForestSlice/Resources/ForestArt/:
  - vfx_comic_boom_0..3 (4-frame fiery comic explosion flipbook)
  - vfx_bio_boom_0..1 (2-frame toxic bio-acid burst flipbook)
  - vfx_scorch_crater (2:1 isometric scorched blast crater decal)
  - vfx_hit_spark, vfx_hit_electric (comic impact & electrocution hit bursts)
  - vfx_nitro_wind, vfx_nitro_flame (comic aerodynamic speed-cone & turbo exhaust flame)
  - vfx_boss_slam_target (2:1 isometric crimson-black Boss ground-slam reticle, interior transparent)
  - vfx_flying_parcel (2:1 isometric strapped supply parcel for POI-to-truck flying loot animation)
"""
from __future__ import annotations

import os
import sys
from pathlib import Path

USER_SITE = "/Users/rosa/Library/Python/3.9/lib/python/site-packages"
if os.path.isdir(USER_SITE) and USER_SITE not in sys.path:
    sys.path.append(USER_SITE)

import numpy as np
from PIL import Image
from scipy import ndimage

REPO_ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = REPO_ROOT / "Assets" / "Mori" / "ForestSlice" / "Resources" / "ForestArt"
BRAIN_DIR = Path("/Users/rosa/.gemini/antigravity/brain/1b3cbc05-17b2-44a9-ba22-41684be97e65")

SRC_3X3 = BRAIN_DIR / "vfx_spritesheet_3x3_1795947390428.jpg"
SRC_2X2 = BRAIN_DIR / "comic_vfx_spritesheet_2x2_v2_1795947417171.jpg"


def remove_white_bg(img: Image.Image, punch_pure_white_holes: bool = False) -> Image.Image:
    rgba = np.array(img.convert("RGBA"), dtype=np.float32)
    rgb = rgba[:, :, :3]
    h, w, _ = rgb.shape

    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    bg_cand = (luma > 236.0) & (chroma < 26.0)

    seed = np.zeros((h, w), dtype=bool)
    seed[0, :] = bg_cand[0, :]
    seed[-1, :] = bg_cand[-1, :]
    seed[:, 0] = bg_cand[:, 0]
    seed[:, -1] = bg_cand[:, -1]

    labeled, _ = ndimage.label(bg_cand, structure=np.ones((3, 3), dtype=int))
    border_labels = np.unique(labeled[seed])
    border_labels = border_labels[border_labels > 0]
    ext_bg = np.isin(labeled, border_labels)

    if punch_pure_white_holes:
        pure_white = (luma > 232.0) & (chroma < 24.0)
        hl_lbl, num_hl = ndimage.label(pure_white)
        if num_hl > 0:
            sizes = ndimage.sum(pure_white, hl_lbl, index=np.arange(1, num_hl + 1))
            big_labels = np.where(sizes >= 80)[0] + 1
            ext_bg = ext_bg | np.isin(hl_lbl, big_labels)

    alpha = np.where(ext_bg, 0.0, 255.0)
    dilated_bg = ndimage.binary_dilation(ext_bg, iterations=2)
    fringe = dilated_bg & (~ext_bg)
    fringe_factor = np.clip((246.0 - luma) / 36.0, 0.0, 1.0)
    alpha = np.where(fringe & (luma > 208.0) & (chroma < 32.0), alpha * fringe_factor, alpha)

    semi = (alpha > 0.0) & (alpha < 245.0) & (luma > 185.0)
    for c in range(3):
        rgba[:, :, c] = np.where(semi, rgba[:, :, c] * 0.45, rgba[:, :, c])

    rgba[:, :, 3] = np.clip(alpha, 0.0, 255.0)
    return Image.fromarray(rgba.astype(np.uint8), mode="RGBA")


def crop_and_fit(rgba_img: Image.Image, out_w: int, out_h: int, pad_ratio: float = 0.05) -> Image.Image:
    arr = np.array(rgba_img)
    ys, xs = np.where(arr[:, :, 3] > 16)
    if len(xs) == 0 or len(ys) == 0:
        return rgba_img.resize((out_w, out_h), Image.Resampling.LANCZOS)

    x0, x1 = max(0, int(xs.min()) - 2), min(rgba_img.width, int(xs.max()) + 3)
    y0, y1 = max(0, int(ys.min()) - 2), min(rgba_img.height, int(ys.max()) + 3)
    cropped = rgba_img.crop((x0, y0, x1, y1))

    avail_w = max(1, int(round(out_w * (1.0 - 2.0 * pad_ratio))))
    avail_h = max(1, int(round(out_h * (1.0 - 2.0 * pad_ratio))))
    scale = min(avail_w / cropped.width, avail_h / cropped.height)
    nw = max(1, int(round(cropped.width * scale)))
    nh = max(1, int(round(cropped.height * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    ox = (out_w - nw) // 2
    oy = (out_h - nh) // 2
    canvas.paste(resized, (ox, oy), resized)
    return canvas


def slice_grid(src_path: Path, rows: int, cols: int, specs):
    sheet = Image.open(src_path).convert("RGBA")
    sw, sh = sheet.size
    cw, ch = sw / float(cols), sh / float(rows)
    for r, c, name, punch, size in specs:
        x0 = int(round(c * cw))
        y0 = int(round(r * ch))
        x1 = int(round((c + 1) * cw))
        y1 = int(round((r + 1) * ch))
        cell = sheet.crop((x0, y0, x1, y1))
        cut = remove_white_bg(cell, punch_pure_white_holes=punch)
        fitted = crop_and_fit(cut, size, size, pad_ratio=0.05)
        out_path = OUT_DIR / f"{name}.png"
        fitted.save(out_path)
        print(f"Saved {out_path.name} ({size}x{size})")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    slice_grid(
        SRC_3X3,
        3,
        3,
        [
            (0, 0, "vfx_comic_boom_0", False, 256),
            (0, 1, "vfx_comic_boom_1", False, 256),
            (0, 2, "vfx_comic_boom_2", False, 256),
            (1, 0, "vfx_comic_boom_3", False, 256),
            (1, 1, "vfx_bio_boom_0", False, 256),
            (1, 2, "vfx_bio_boom_1", False, 256),
            (2, 0, "vfx_scorch_crater", False, 256),
            (2, 1, "vfx_hit_spark", False, 192),
            (2, 2, "vfx_hit_electric", False, 192),
        ],
    )
    slice_grid(
        SRC_2X2,
        2,
        2,
        [
            (0, 0, "vfx_nitro_wind", False, 256),
            (0, 1, "vfx_nitro_flame", False, 256),
            (1, 0, "vfx_boss_slam_target", True, 320),
            (1, 1, "vfx_flying_parcel", False, 192),
        ],
    )


if __name__ == "__main__":
    main()
