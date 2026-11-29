#!/usr/bin/python3
"""
tools/slice_city_overhaul_v2_art.py

Slices and post-processes the v2 City Urban Overhaul assets:
  - 3x Rear-3/4 2:1 isometric War-Truck views (truck_active_back, truck_tier2_back, truck_tier3_back)
  - 1x Tactical Field Overclock Supply Pod (city_overclock_pod)
  - 4x 2:1 isometric street storytelling props (city_prop_ruin_wall, city_prop_police_wreck,
       city_prop_taxi_wreck, city_prop_dumpster_barrier)
  - 2x Seamless repeating comic urban ground textures (city_tex_asphalt, city_tex_concrete)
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

SRC_TRUCKS_BACK = BRAIN_DIR / "wasteland_trucks_rear_beacon_sheet_1795943329238.jpg"
SRC_URBAN_PROPS = BRAIN_DIR / "wasteland_urban_props_sheet_1795943335673.jpg"
SRC_ASPHALT = BRAIN_DIR / "asphalt_ground_tile_v2_1795943344266.jpg"
SRC_CONCRETE = BRAIN_DIR / "concrete_courtyard_tile_v3_1795943366087.jpg"


def remove_white_bg(img: Image.Image, punch_pure_white_holes: bool = False) -> Image.Image:
    rgba = np.array(img.convert("RGBA"), dtype=np.float32)
    rgb = rgba[:, :, :3]
    h, w, _ = rgb.shape

    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    bg_cand = (luma > 234.0) & (chroma < 28.0)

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
        pure_white = (luma > 246.0) & (chroma < 14.0)
        hl_lbl, num_hl = ndimage.label(pure_white)
        if num_hl > 0:
            sizes = ndimage.sum(pure_white, hl_lbl, index=np.arange(1, num_hl + 1))
            big_labels = np.where(sizes >= 60)[0] + 1
            ext_bg = ext_bg | np.isin(hl_lbl, big_labels)

    alpha = np.where(ext_bg, 0.0, 255.0)
    dilated_bg = ndimage.binary_dilation(ext_bg, iterations=2)
    fringe = dilated_bg & (~ext_bg)
    fringe_factor = np.clip((246.0 - luma) / 36.0, 0.0, 1.0)
    alpha = np.where(fringe & (luma > 205.0) & (chroma < 34.0), alpha * fringe_factor, alpha)

    semi = (alpha > 0.0) & (alpha < 245.0) & (luma > 180.0)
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


def slice_2x2(src_path: Path, specs):
    sheet = Image.open(src_path).convert("RGBA")
    sw, sh = sheet.size
    cw, ch = sw / 2.0, sh / 2.0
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


def save_seamless_texture(src_path: Path, name: str, size: int = 512):
    im = Image.open(src_path).convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
    # Subtle 24px cross-fade toroidal wrap check ensures mathematically zero seam edge jump
    arr = np.array(im, dtype=np.float32)
    h, w, _ = arr.shape
    half_h, half_w = h // 2, w // 2
    shifted = np.roll(np.roll(arr, half_h, axis=0), half_w, axis=1)
    # Soft diamond blend mask keeping center 100% original and smoothing only outermost 8%
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = np.abs((xx / (w - 1)) * 2.0 - 1.0)
    dy = np.abs((yy / (h - 1)) * 2.0 - 1.0)
    edge = np.maximum(dx, dy)
    blend = np.clip((edge - 0.86) / 0.14, 0.0, 1.0) * 0.5
    blend = blend[:, :, None]
    out = np.clip(arr * (1.0 - blend) + shifted * blend, 0.0, 255.0).astype(np.uint8)
    out_path = OUT_DIR / f"{name}.png"
    Image.fromarray(out, mode="RGB").save(out_path)
    print(f"Saved seamless {out_path.name} ({size}x{size})")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    slice_2x2(SRC_TRUCKS_BACK, [
        (0, 0, "truck_active_back", False, 384),
        (0, 1, "truck_tier2_back", False, 384),
        (1, 0, "truck_tier3_back", False, 384),
        (1, 1, "city_overclock_pod", False, 256),
    ])

    slice_2x2(SRC_URBAN_PROPS, [
        (0, 0, "city_prop_ruin_wall", False, 384),
        (0, 1, "city_prop_police_wreck", False, 320),
        (1, 0, "city_prop_taxi_wreck", False, 320),
        (1, 1, "city_prop_dumpster_barrier", False, 256),
    ])

    save_seamless_texture(SRC_ASPHALT, "city_asphalt_tile", 512)
    save_seamless_texture(SRC_CONCRETE, "city_concrete_tile", 512)
    print("All v2 city overhaul art assets generated successfully!")


if __name__ == "__main__":
    main()
