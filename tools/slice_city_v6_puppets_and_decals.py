#!/usr/bin/python3
"""
tools/slice_city_v6_puppets_and_decals.py

1. Slices the 4 urban ground-blend decals (city_decal_manhole, city_decal_rubble_apron,
   city_decal_pothole, city_decal_storm_grate) from city_ground_clutter_v6.
2. Slices the 9 zombie skeletal puppet parts (zp_head_shambler, zp_torso_shambler,
   zp_head_runner, zp_head_riot, zp_torso_riot, zp_boomer_body, zp_arm_claw,
   zp_leg_boot, zp_arm_pipe) from zombie_puppet_parts_v6.
3. Slices the 4 Mutant Boss skeletal puppet parts (bp_head, bp_torso, bp_arm_claw,
   bp_arm_hammer) from boss_puppet_parts_v6.
4. Synthesizes hand-inked distressed comic road-paint strip (city_road_paint_strip.png)
   and segmented comic stone curbstone trim (city_curb_trim.png) so zero raw CAD
   untextured polygons remain on streets or sidewalks.
"""
from __future__ import annotations

import math
import os
import sys
from pathlib import Path

USER_SITE = "/Users/rosa/Library/Python/3.9/lib/python/site-packages"
if os.path.isdir(USER_SITE) and USER_SITE not in sys.path:
    sys.path.append(USER_SITE)

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

REPO_ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = REPO_ROOT / "Assets" / "Mori" / "ForestSlice" / "Resources" / "ForestArt"
BRAIN_DIR = Path("/Users/rosa/.gemini/antigravity/brain/1b3cbc05-17b2-44a9-ba22-41684be97e65")

SRC_CLUTTER = BRAIN_DIR / "city_ground_clutter_v6_1795951630545.jpg"
SRC_ZOMBIE = BRAIN_DIR / "zombie_puppet_parts_v6_1795951655752.jpg"
SRC_BOSS = BRAIN_DIR / "boss_puppet_parts_v6_1795951633718.jpg"


def remove_white_bg(img: Image.Image, punch_pure_white_holes: bool = False) -> Image.Image:
    rgba = np.array(img.convert("RGBA"), dtype=np.float32)
    rgb = rgba[:, :, :3]
    h, w, _ = rgb.shape

    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    bg_cand = (luma > 235.0) & (chroma < 26.0)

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
        pure_white = (luma > 234.0) & (chroma < 22.0)
        hl_lbl, num_hl = ndimage.label(pure_white)
        if num_hl > 0:
            sizes = ndimage.sum(pure_white, hl_lbl, index=np.arange(1, num_hl + 1))
            big_labels = np.where(sizes >= 45)[0] + 1
            ext_bg = ext_bg | np.isin(hl_lbl, big_labels)

    alpha = np.where(ext_bg, 0.0, 255.0)
    dilated_bg = ndimage.binary_dilation(ext_bg, iterations=2)
    fringe = dilated_bg & (~ext_bg)
    fringe_factor = np.clip((245.0 - luma) / 36.0, 0.0, 1.0)
    alpha = np.where(fringe & (luma > 205.0) & (chroma < 32.0), alpha * fringe_factor, alpha)

    semi = (alpha > 0.0) & (alpha < 245.0) & (luma > 180.0)
    for c in range(3):
        rgba[:, :, c] = np.where(semi, rgba[:, :, c] * 0.38, rgba[:, :, c])

    rgba[:, :, 3] = np.clip(alpha, 0.0, 255.0)
    return Image.fromarray(rgba.astype(np.uint8), mode="RGBA")


def crop_and_fit(rgba_img: Image.Image, out_w: int, out_h: int, pad_ratio: float = 0.05) -> Image.Image:
    arr = np.array(rgba_img)
    ys, xs = np.where(arr[:, :, 3] > 18)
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
    for r, c, name, punch, out_w, out_h in specs:
        x0 = int(round(c * cw)) + 4
        y0 = int(round(r * ch)) + 4
        x1 = int(round((c + 1) * cw)) - 4
        y1 = int(round((r + 1) * ch)) - 4
        cell = sheet.crop((x0, y0, x1, y1))
        cut = remove_white_bg(cell, punch_pure_white_holes=punch)
        fitted = crop_and_fit(cut, out_w, out_h, pad_ratio=0.05)
        out_path = OUT_DIR / f"{name}.png"
        fitted.save(out_path)
        print(f"Saved {out_path.name} ({out_w}x{out_h})")


def build_distressed_comic_road_paint():
    """Generates a hand-inked, weathered road-paint stripe (white tintable) with dark comic border & asphalt chips."""
    w, h = 256, 96
    rng = np.random.default_rng(20261129)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # Organic hand-drawn wobble on edges
    wobble_top = 7.0 + 2.2 * np.sin(xx * 0.09) + 1.4 * np.sin(xx * 0.23 + 1.1)
    wobble_bot = (h - 8.0) + 2.2 * np.cos(xx * 0.08 + 0.5) + 1.5 * np.sin(xx * 0.21 + 2.4)
    wobble_l = 8.0 + 2.0 * np.sin(yy * 0.14)
    wobble_r = (w - 9.0) + 2.0 * np.cos(yy * 0.13 + 0.8)

    inside_outer = (yy >= wobble_top) & (yy <= wobble_bot) & (xx >= wobble_l) & (xx <= wobble_r)
    ink_pad = 3.8
    inside_paint = (
        (yy >= wobble_top + ink_pad)
        & (yy <= wobble_bot - ink_pad)
        & (xx >= wobble_l + ink_pad)
        & (xx <= wobble_r - ink_pad)
    )

    # Chipped asphalt wear patches & tire track scuffs across middle
    noise = rng.normal(0.0, 1.0, (h // 2, w // 2))
    noise = ndimage.gaussian_filter(noise, sigma=1.6)
    noise_up = np.array(Image.fromarray(noise).resize((w, h), Image.Resampling.BILINEAR))

    tire_scuff = np.exp(-((xx - w * 0.36) ** 2) / (2 * 24.0**2)) * 0.26 + np.exp(-((xx - w * 0.68) ** 2) / (2 * 20.0**2)) * 0.22
    chip_holes = (noise_up > 0.95) & inside_paint

    rgba = np.zeros((h, w, 4), dtype=np.float32)
    # Dark comic ink border
    ink_mask = inside_outer & (~inside_paint)
    rgba[ink_mask] = [24, 26, 32, 215]

    # Distressed paint interior (white-cream base so vertex color tints to yellow/white/emerald cleanly!)
    paint_mask = inside_paint & (~chip_holes)
    grain = np.clip(0.90 + noise_up * 0.10 - tire_scuff * 0.32, 0.52, 1.0)
    rgba[:, :, 0] = np.where(paint_mask, 250.0 * grain, rgba[:, :, 0])
    rgba[:, :, 1] = np.where(paint_mask, 246.0 * grain, rgba[:, :, 1])
    rgba[:, :, 2] = np.where(paint_mask, 236.0 * grain, rgba[:, :, 2])
    alpha_wear = np.clip(238.0 - tire_scuff * 95.0 + noise_up * 18.0, 120.0, 245.0)
    rgba[:, :, 3] = np.where(paint_mask, alpha_wear, rgba[:, :, 3])

    # Chipped holes reveal dark asphalt rim
    chip_rim = ndimage.binary_dilation(chip_holes, iterations=1) & (~chip_holes) & inside_paint
    rgba[chip_rim] = [34, 36, 42, 195]

    img = Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), mode="RGBA")
    img = img.filter(ImageFilter.GaussianBlur(radius=0.45))
    out_path = OUT_DIR / "city_road_paint_strip.png"
    img.save(out_path)
    print(f"Saved {out_path.name} ({w}x{h})")


def build_comic_curb_trim():
    """Generates a tileable 512x128 comic concrete curbstone vertical face with stone joints, bevel highlight & ink lines."""
    w, h = 512, 128
    img = Image.new("RGBA", (w, h), (146, 140, 128, 255))
    draw = ImageDraw.Draw(img)
    rng = np.random.default_rng(9912)

    # Subtle stone value variation per curb block (4 blocks across 512px)
    block_xs = [0, 128, 256, 384, 512]
    for i in range(4):
        x0, x1 = block_xs[i], block_xs[i + 1]
        delta = int(rng.integers(-9, 10))
        col = (148 + delta, 142 + delta, 130 + delta, 255)
        draw.rectangle([x0, 0, x1, h], fill=col)
        # Chipped bevel highlight near top lip
        draw.rectangle([x0 + 3, 10, x1 - 3, 28], fill=(188 + delta // 2, 182 + delta // 2, 168 + delta // 2, 255))
        # Lower gutter grime darkening
        draw.rectangle([x0, h - 34, x1, h], fill=(96 + delta // 2, 92 + delta // 2, 84 + delta // 2, 255))

    # Hand-inked vertical mortar joints + diagonal micro-cracks
    for jx in [128, 256, 384]:
        pts = [(jx + int(math.sin(y * 0.08) * 2), y) for y in range(6, h - 6, 8)]
        draw.line(pts, fill=(28, 26, 24, 245), width=6)
        draw.line([(p[0] + 4, p[1]) for p in pts], fill=(176, 170, 156, 180), width=2)

    # Small comic cracks
    draw.line([(54, 12), (62, 42), (49, 64)], fill=(34, 32, 30, 210), width=3)
    draw.line([(312, 14), (322, 36), (318, 52)], fill=(34, 32, 30, 210), width=3)
    draw.line([(442, h - 10), (434, h - 44), (448, h - 62)], fill=(34, 32, 30, 200), width=3)

    # Crisp dark comic ink top lip & bottom gutter seam
    draw.rectangle([0, 0, w, 9], fill=(24, 23, 22, 255))
    draw.rectangle([0, h - 11, w, h], fill=(20, 20, 22, 255))

    # Add subtle pebble grain
    arr = np.array(img, dtype=np.float32)
    grain = rng.normal(0.0, 5.5, (h, w, 1))
    arr[:, :, :3] = np.clip(arr[:, :, :3] + grain, 0, 255)
    out = Image.fromarray(arr.astype(np.uint8), mode="RGBA")
    out_path = OUT_DIR / "city_curb_trim.png"
    out.save(out_path)
    print(f"Saved {out_path.name} ({w}x{h})")


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    slice_grid(
        SRC_CLUTTER,
        2,
        2,
        [
            (0, 0, "city_decal_manhole", False, 256, 256),
            (0, 1, "city_decal_rubble_apron", False, 320, 256),
            (1, 0, "city_decal_pothole", False, 288, 256),
            (1, 1, "city_decal_storm_grate", False, 256, 256),
        ],
    )
    slice_grid(
        SRC_ZOMBIE,
        3,
        3,
        [
            (0, 0, "zp_head_shambler", False, 192, 192),
            (0, 1, "zp_torso_shambler", True, 224, 224),
            (0, 2, "zp_head_runner", False, 192, 192),
            (1, 0, "zp_head_riot", False, 208, 208),
            (1, 1, "zp_torso_riot", False, 224, 224),
            (1, 2, "zp_boomer_body", False, 256, 256),
            (2, 0, "zp_arm_claw", False, 160, 224),
            (2, 1, "zp_leg_boot", False, 160, 224),
            (2, 2, "zp_arm_pipe", False, 224, 224),
        ],
    )
    slice_grid(
        SRC_BOSS,
        2,
        2,
        [
            (0, 0, "bp_head", False, 256, 256),
            (0, 1, "bp_torso", False, 320, 320),
            (1, 0, "bp_arm_claw", False, 224, 288),
            (1, 1, "bp_arm_hammer", True, 320, 320),
        ],
    )
    build_distressed_comic_road_paint()
    build_comic_curb_trim()


if __name__ == "__main__":
    main()
