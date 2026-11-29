#!/usr/bin/python3
"""
tools/slice_city_vehicle_art.py

Slices and post-processes all generated City Extraction Looter, War-Truck Modification,
Kung Pow Granny Skill Orbs, and Protagonist Leader Gear/FullBody assets into
Assets/Mori/ForestSlice/Resources/ForestArt/*.png with clean exterior-flood-fill
alpha matting, enclosed white hole punch-out where appropriate, and dark-ink halo defringing.
"""
from __future__ import annotations

import os
import sys
from pathlib import Path
from typing import List, Tuple

USER_SITE = "/Users/rosa/Library/Python/3.9/lib/python/site-packages"
if os.path.isdir(USER_SITE) and USER_SITE not in sys.path:
    sys.path.append(USER_SITE)

import numpy as np
from PIL import Image
from scipy import ndimage

REPO_ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = REPO_ROOT / "Assets" / "Mori" / "ForestSlice" / "Resources" / "ForestArt"
BRAIN_DIR = Path("/Users/rosa/.gemini/antigravity/brain/1b3cbc05-17b2-44a9-ba22-41684be97e65")

SRC_ROAD_BG = BRAIN_DIR / "city_road_cross_bg_2to1_1795922827770.jpg"
SRC_POI_3X3 = BRAIN_DIR / "city_poi_props_3x3_fixed_1795922837265.jpg"
SRC_TRUCK_3X3 = BRAIN_DIR / "truck_mods_3x3_1795922789550.jpg"
SRC_ORBS_3X3 = BRAIN_DIR / "city_skill_orbs_3x3_1795922793365.jpg"
SRC_LEADER_FB = BRAIN_DIR / "fullbody_leader_1795922796138.jpg"
SRC_GEAR_3X3 = BRAIN_DIR / "leader_gear_3x3_1795922806293.jpg"


def remove_white_bg(img: Image.Image, punch_pure_white_holes: bool = False) -> Image.Image:
    rgba = np.array(img.convert("RGBA"), dtype=np.float32)
    rgb = rgba[:, :, :3]
    h, w, _ = rgb.shape

    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)

    # Candidate exterior background pixels: near-white & low saturation
    bg_cand = (luma > 236.0) & (chroma < 26.0)

    # Flood-fill from all 4 image borders
    seed = np.zeros((h, w), dtype=bool)
    seed[0, :] = bg_cand[0, :]
    seed[-1, :] = bg_cand[-1, :]
    seed[:, 0] = bg_cand[:, 0]
    seed[:, -1] = bg_cand[:, -1]

    labeled, _ = ndimage.label(bg_cand, structure=np.ones((3, 3), dtype=int))
    border_labels = np.unique(labeled[seed])
    border_labels = border_labels[border_labels > 0]
    ext_bg = np.isin(labeled, border_labels)

    # Optional punch-out for enclosed pure-white background holes (e.g. barbed wire loops, belt ring, wrench arm gap, arch gate)
    if punch_pure_white_holes:
        pure_white = (luma > 247.0) & (chroma < 12.0)
        hl_lbl, num_hl = ndimage.label(pure_white)
        if num_hl > 0:
            sizes = ndimage.sum(pure_white, hl_lbl, index=np.arange(1, num_hl + 1))
            # Only punch holes larger than 45 pixels so tiny specular eye/metal glints stay intact!
            big_labels = np.where(sizes >= 45)[0] + 1
            ext_bg = ext_bg | np.isin(hl_lbl, big_labels)

    alpha = np.where(ext_bg, 0.0, 255.0)

    # Soften 1-2px transition fringe right next to background
    dilated_bg = ndimage.binary_dilation(ext_bg, iterations=2)
    fringe = dilated_bg & (~ext_bg)
    # Ramp alpha smoothly where luma is very bright on the outer edge
    fringe_factor = np.clip((248.0 - luma) / 38.0, 0.0, 1.0)
    alpha = np.where(fringe & (luma > 210.0) & (chroma < 32.0), alpha * fringe_factor, alpha)

    # Darken bright white halo RGB on semi-transparent edge pixels toward dark comic ink
    semi = (alpha > 0.0) & (alpha < 245.0) & (luma > 180.0)
    for c in range(3):
        rgba[:, :, c] = np.where(semi, rgba[:, :, c] * 0.45, rgba[:, :, c])

    rgba[:, :, 3] = np.clip(alpha, 0.0, 255.0)
    return Image.fromarray(rgba.astype(np.uint8), mode="RGBA")


def crop_and_fit(rgba_img: Image.Image, out_w: int, out_h: int, pad_ratio: float = 0.06) -> Image.Image:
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


def slice_3x3(
    src_path: Path,
    specs: List[Tuple[int, int, str, bool, int]],
    inset_frac: float = 0.02,
) -> List[Path]:
    sheet = Image.open(src_path).convert("RGBA")
    sw, sh = sheet.size
    cw, ch = sw / 3.0, sh / 3.0
    saved: List[Path] = []
    for r, c, key, holes, target_px in specs:
        x0 = int(round(c * cw + cw * inset_frac))
        y0 = int(round(r * ch + ch * inset_frac))
        x1 = int(round((c + 1) * cw - cw * inset_frac))
        y1 = int(round((r + 1) * ch - ch * inset_frac))
        cell = sheet.crop((x0, y0, x1, y1))
        clean = remove_white_bg(cell, punch_pure_white_holes=holes)
        fitted = crop_and_fit(clean, target_px, target_px, pad_ratio=0.05)
        out_p = OUT_DIR / f"{key}.png"
        fitted.save(out_p, format="PNG", optimize=True)
        saved.append(out_p)
    return saved


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    all_saved: List[Path] = []

    # 1. City Crossroads 1024x1024 Ground Tile
    road_bg = Image.open(SRC_ROAD_BG).convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
    road_out = OUT_DIR / "city_road_cross_bg.png"
    road_bg.save(road_out, format="PNG", optimize=True)
    all_saved.append(road_out)

    # 2. City POI & Props 3x3 (320px world sprites for sharp zoom)
    poi_specs = [
        (0, 0, "city_poi_gas", True, 320),
        (0, 1, "city_poi_bank_van", False, 320),
        (0, 2, "city_extract_gate", True, 352),
        (1, 0, "city_prop_streetlight", True, 256),
        (1, 1, "city_barricade_wire", True, 256),
        (1, 2, "city_barricade_concrete", False, 256),
        (2, 0, "city_hazard_oil", False, 256),
        (2, 1, "city_hazard_toxic", False, 256),
        (2, 2, "city_poi_kiosk", False, 320),
    ]
    all_saved.extend(slice_3x3(SRC_POI_3X3, poi_specs))

    # 3. Truck Visual Mods & Hardpoints 3x3
    truck_specs = [
        (0, 0, "truck_tier2", True, 352),
        (0, 1, "truck_tier3", True, 352),
        (0, 2, "mod_ram_sawroller", True, 224),
        (1, 0, "mod_turret_mg", True, 224),
        (1, 1, "mod_turret_grenade", False, 224),
        (1, 2, "mod_turret_tesla", True, 224),
        (2, 0, "mod_side_saw", True, 192),
        (2, 1, "mod_side_flame", True, 224),
        (2, 2, "mod_rear_mine", False, 160),
    ]
    all_saved.extend(slice_3x3(SRC_TRUCK_3X3, truck_specs))

    # 4. Kung Pow Skill Orbs & Mutant Chip 3x3 (192px icons/pickups)
    orb_specs = [
        (0, 0, "orb_tesla_storm", False, 192),
        (0, 1, "orb_ricochet_saw", False, 192),
        (0, 2, "orb_hellfire_trail", False, 192),
        (1, 0, "orb_cryo_nova", False, 192),
        (1, 1, "orb_gold_dozer", False, 192),
        (1, 2, "orb_drone_barrage", False, 192),
        (2, 0, "orb_gravity_vortex", False, 192),
        (2, 1, "orb_mega_magnet", False, 192),
        (2, 2, "ico_mutant_chip", True, 192),
    ]
    all_saved.extend(slice_3x3(SRC_ORBS_3X3, orb_specs))

    # 5. Protagonist Full-Body Illustration (512x768)
    fb_raw = Image.open(SRC_LEADER_FB).convert("RGBA")
    fb_clean = remove_white_bg(fb_raw, punch_pure_white_holes=True)
    fb_fit = crop_and_fit(fb_clean, 512, 768, pad_ratio=0.03)
    fb_out = OUT_DIR / "fullbody_leader.png"
    fb_fit.save(fb_out, format="PNG", optimize=True)
    all_saved.append(fb_out)

    # 6. Leader 6 Gear + 3 Active Skill Icons (192px)
    gear_specs = [
        (0, 0, "ico_ldr_goggles", True, 192),
        (0, 1, "ico_ldr_hazmat", False, 192),
        (0, 2, "ico_ldr_gloves", False, 192),
        (1, 0, "ico_ldr_boots", False, 192),
        (1, 1, "ico_ldr_belt", True, 192),
        (1, 2, "ico_ldr_scanner", False, 192),
        (2, 0, "ico_skill_thermobaric", False, 192),
        (2, 1, "ico_skill_nanowrench", True, 192),
        (2, 2, "ico_skill_overdrive", True, 192),
    ]
    all_saved.extend(slice_3x3(SRC_GEAR_3X3, gear_specs))

    # Build a dark checkerboard verification sheet so we can visually inspect every sliced sprite
    cols = 8
    rows = (len(all_saved) + cols - 1) // cols
    cell_px = 140
    chk = Image.new("RGBA", (cols * cell_px, rows * cell_px), (30, 34, 46, 255))
    chk_arr = np.array(chk)
    for y in range(chk.height):
        for x in range(chk.width):
            if ((x // 16) + (y // 16)) % 2 == 1:
                chk_arr[y, x, :3] = (44, 50, 66)
    chk = Image.fromarray(chk_arr, "RGBA")

    for idx, p in enumerate(all_saved):
        sp = Image.open(p).convert("RGBA")
        sp.thumbnail((cell_px - 12, cell_px - 12), Image.Resampling.LANCZOS)
        gx = (idx % cols) * cell_px + (cell_px - sp.width) // 2
        gy = (idx // cols) * cell_px + (cell_px - sp.height) // 2
        chk.paste(sp, (gx, gy), sp)

    preview_path = BRAIN_DIR / "scratch" / "city_vehicle_sliced_verify.png"
    preview_path.parent.mkdir(parents=True, exist_ok=True)
    chk.save(preview_path, format="PNG")
    print(f"Sliced {len(all_saved)} assets -> {OUT_DIR}")
    print(f"Verification contact sheet -> {preview_path}")


if __name__ == "__main__":
    main()
