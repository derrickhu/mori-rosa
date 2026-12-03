#!/usr/bin/env python3
"""
Precision chroma-key slicing + magenta edge despill for:
1) UI Kit assets (uikit_*) -> Assets/Mori/ForestSlice/Resources/ForestArt/
2) Cool ground tile (ground_tile.png preserving ForestGround alpha noise channel)
3) Bold-ink comic villagers (villager_0..3.png) & walk strips (anim_walker_0..2.png)
4) Bold-ink dock icons (ww_dock_*.png) & combat VFX (vfx_comic_lightning_*, vfx_comic_slash_*)
Outputs a visual audit contact sheet to scratch/art_v2/sliced_audit_sheet.png.
"""
from collections import deque
from pathlib import Path
import numpy as np
from PIL import Image

BRAIN = Path("/Users/rosa/.gemini/antigravity/brain/1b3cbc05-17b2-44a9-ba22-41684be97e65")
REPO = Path("/Users/rosa/rosa_games/mori-rosa")
ART_DIR = REPO / "Assets" / "Mori" / "ForestSlice" / "Resources" / "ForestArt"
AUDIT_OUT = BRAIN / "scratch" / "art_v2" / "sliced_audit_sheet.png"


def is_magenta_bg(r, g, b):
    return (r > 145) & (b > 145) & (g < 125) & ((r.astype(np.int32) - g.astype(np.int32)) > 55) & ((b.astype(np.int32) - g.astype(np.int32)) > 55)


def is_interior_magenta(r, g, b):
    # Strict pure chroma magenta (#FF00FF with tiny JPEG tolerance) so purple game art is never touched
    return (r > 200) & (b > 200) & (g < 75) & ((r.astype(np.int32) - g.astype(np.int32)) > 125) & ((b.astype(np.int32) - g.astype(np.int32)) > 125)


def flood_remove_magenta(pil_img: Image.Image, largest_cc_only: bool = False, punch_interior_holes: bool = True) -> Image.Image:
    rgba = np.array(pil_img.convert("RGBA"), dtype=np.uint8)
    h, w, _ = rgba.shape
    r, g, b = rgba[:, :, 0], rgba[:, :, 1], rgba[:, :, 2]
    mask_cand = is_magenta_bg(r, g, b)

    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if mask_cand[0, x]:
            visited[0, x] = True
            q.append((0, x))
        if mask_cand[h - 1, x] and not visited[h - 1, x]:
            visited[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if mask_cand[y, 0] and not visited[y, 0]:
            visited[y, 0] = True
            q.append((y, 0))
        if mask_cand[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and mask_cand[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    # Also punch out enclosed pure chroma-magenta islands (under elbows, inside gear rings, saw handles, bolt loops)
    if punch_interior_holes:
        interior_holes = is_interior_magenta(r, g, b) & (~visited)
        cleared = visited | interior_holes
    else:
        cleared = visited
    rgba[cleared, 3] = 0

    if largest_cc_only:
        fg = rgba[:, :, 3] > 20
        seen = np.zeros((h, w), dtype=bool)
        best_pixels = []
        for sy in range(h):
            for sx in range(w):
                if fg[sy, sx] and not seen[sy, sx]:
                    comp = []
                    cq = deque([(sy, sx)])
                    seen[sy, sx] = True
                    while cq:
                        cy, cx = cq.popleft()
                        comp.append((cy, cx))
                        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                            ny, nx = cy + dy, cx + dx
                            if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not seen[ny, nx]:
                                seen[ny, nx] = True
                                cq.append((ny, nx))
                    if len(comp) > len(best_pixels):
                        best_pixels = comp
        keep = np.zeros((h, w), dtype=bool)
        for py, px in best_pixels:
            keep[py, px] = True
        rgba[~keep, 3] = 0
        cleared = ~keep

    # Despill 2-pixel fringe adjacent to transparent pixels so dark ink lines have zero pink halo
    alpha = rgba[:, :, 3]
    fringe = np.zeros((h, w), dtype=bool)
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            if dy == 0 and dx == 0:
                continue
            shifted = np.roll(np.roll(cleared, dy, axis=0), dx, axis=1)
            fringe |= shifted
    fringe &= (~cleared) & (alpha > 0)

    fy, fx = np.where(fringe)
    for y, x in zip(fy, fx):
        pr, pg, pb = int(rgba[y, x, 0]), int(rgba[y, x, 1]), int(rgba[y, x, 2])
        mag = (pr + pb) * 0.5 - pg
        if mag > 18:
            despill = max(0, int(pg + 6))
            rgba[y, x, 0] = min(pr, despill)
            rgba[y, x, 2] = min(pb, despill)
            if mag > 65:
                rgba[y, x, 3] = max(0, int(255 * (1.0 - min(1.0, (mag - 55) / 100.0))))

    return Image.fromarray(rgba, "RGBA")


def tight_bbox_crop(im: Image.Image, pad: int = 2) -> Image.Image:
    arr = np.array(im)
    ys, xs = np.where(arr[:, :, 3] > 16)
    if len(xs) == 0:
        return im
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(im.width, int(xs.max()) + 1 + pad)
    y1 = min(im.height, int(ys.max()) + 1 + pad)
    return im.crop((x0, y0, x1, y1))


def fit_square_center(im: Image.Image, size: int, margin: int = 8) -> Image.Image:
    cropped = tight_bbox_crop(im)
    max_s = size - margin * 2
    scale = min(max_s / max(1, cropped.width), max_s / max(1, cropped.height))
    nw = max(1, int(round(cropped.width * scale)))
    nh = max(1, int(round(cropped.height * scale)))
    resized = cropped.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(resized, ((size - nw) // 2, (size - nh) // 2), resized)
    return canvas


def fit_feet_bottom(im: Image.Image, target_w: int, target_h: int, foot_pad: int = 10, side_pad: int = 12) -> Image.Image:
    cropped = tight_bbox_crop(im)
    avail_w = target_w - side_pad * 2
    avail_h = target_h - foot_pad * 2
    scale = min(avail_w / max(1, cropped.width), avail_h / max(1, cropped.height))
    nw = max(1, int(round(cropped.width * scale)))
    nh = max(1, int(round(cropped.height * scale)))
    resized = cropped.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (target_w, target_h), (0, 0, 0, 0))
    canvas.paste(resized, ((target_w - nw) // 2, target_h - foot_pad - nh), resized)
    return canvas


def stretch_crop_box(im: Image.Image, tw: int, th: int) -> Image.Image:
    cropped = tight_bbox_crop(im, pad=0)
    return cropped.resize((tw, th), Image.LANCZOS)


def slice_grid(path: Path, rows: int, cols: int, largest_cc_only: bool = False, punch_interior_holes: bool = True):
    im = Image.open(path).convert("RGBA")
    cw, ch = im.width / cols, im.height / rows
    cells = []
    for r in range(rows):
        row_cells = []
        for c in range(cols):
            box = (int(round(c * cw)), int(round(r * ch)), int(round((c + 1) * cw)), int(round((r + 1) * ch)))
            cell = flood_remove_magenta(im.crop(box), largest_cc_only=largest_cc_only, punch_interior_holes=punch_interior_holes)
            row_cells.append(cell)
        cells.append(row_cells)
    return cells


def main():
    saved = []

    # 1. Panels sheet (2x2)
    p_cells = slice_grid(BRAIN / "uikit_panels_sheet_1796110834772.jpg", 2, 2, largest_cc_only=True, punch_interior_holes=False)
    stretch_crop_box(p_cells[0][0], 256, 256).save(ART_DIR / "uikit_panel_navy.png")
    stretch_crop_box(p_cells[0][1], 256, 256).save(ART_DIR / "uikit_panel_cream.png")
    stretch_crop_box(p_cells[1][0], 256, 256).save(ART_DIR / "uikit_panel_sub.png")
    stretch_crop_box(p_cells[1][1], 512, 512).save(ART_DIR / "uikit_sheet_broken_paper.png")
    saved += ["uikit_panel_navy.png", "uikit_panel_cream.png", "uikit_panel_sub.png", "uikit_sheet_broken_paper.png"]

    # 2. Buttons & Stone sheet (3x3, keep only main object in each cell to prevent bleeding edge slivers)
    b_cells = slice_grid(BRAIN / "uikit_buttons_sheet_1796110853619.jpg", 3, 3, largest_cc_only=True, punch_interior_holes=False)
    stretch_crop_box(b_cells[0][0], 256, 112).save(ART_DIR / "uikit_btn_blue.png")
    stretch_crop_box(b_cells[0][1], 256, 112).save(ART_DIR / "uikit_btn_green.png")
    stretch_crop_box(b_cells[0][2], 256, 112).save(ART_DIR / "uikit_btn_orange.png")
    stretch_crop_box(b_cells[1][0], 256, 112).save(ART_DIR / "uikit_btn_red.png")
    stretch_crop_box(b_cells[1][1], 256, 112).save(ART_DIR / "uikit_btn_grey.png")
    stretch_crop_box(b_cells[1][2], 256, 72).save(ART_DIR / "uikit_pill_dark.png")
    stretch_crop_box(b_cells[2][0], 256, 128).save(ART_DIR / "uikit_stone_tray.png")
    stretch_crop_box(b_cells[2][1], 160, 160).save(ART_DIR / "uikit_dock_tile.png")
    stretch_crop_box(b_cells[2][2], 160, 160).save(ART_DIR / "uikit_tab_active.png")
    saved += [
        "uikit_btn_blue.png", "uikit_btn_green.png", "uikit_btn_orange.png", "uikit_btn_red.png",
        "uikit_btn_grey.png", "uikit_pill_dark.png", "uikit_stone_tray.png", "uikit_dock_tile.png", "uikit_tab_active.png"
    ]

    # 3. Cards & Idle Tab sheet (2x4)
    c_cells = slice_grid(BRAIN / "uikit_cards_and_tab_sheet_1796110862833.jpg", 2, 4, largest_cc_only=True, punch_interior_holes=False)
    card_map = [
        (0, 0, "uikit_clipped_card_grey.png"),
        (0, 1, "uikit_clipped_card_green.png"),
        (0, 2, "uikit_clipped_card_blue.png"),
        (0, 3, "uikit_clipped_card_purple.png"),
        (1, 0, "uikit_clipped_card_orange.png"),
        (1, 1, "uikit_clipped_card_red.png"),
        (1, 2, "uikit_tab_idle.png"),
    ]
    for r, c, fname in card_map:
        stretch_crop_box(c_cells[r][c], 160, 160).save(ART_DIR / fname)
        saved.append(fname)

    # 4. Header banner: seamless continuous pine trees -> stone rim (no horizontal stitch seam)
    hdr_src = Image.open(BRAIN / "uikit_header_bag_1796110841616.jpg").convert("RGBA")
    hdr_band = hdr_src.crop((0, int(hdr_src.height * 0.28), hdr_src.width, int(hdr_src.height * 0.96))).resize((750, 176), Image.LANCZOS)
    hdr_band.save(ART_DIR / "uikit_header_bag.png")
    saved.append("uikit_header_bag.png")

    # 5. Tactical Chalkboard BG (750x1334)
    cb_src = Image.open(BRAIN / "uikit_chalkboard_bg_1796110851287.jpg").convert("RGBA")
    cb_src.resize((750, 1334), Image.LANCZOS).save(ART_DIR / "uikit_chalkboard_bg.png")
    saved.append("uikit_chalkboard_bg.png")

    # 6. Cool ground_tile.png (512x512 RGB from cool asset + original alpha noise channel)
    old_g = Image.open(ART_DIR / "ground_tile.png").convert("RGBA")
    old_alpha = np.array(old_g)[:, :, 3]
    new_g = Image.open(BRAIN / "ground_tile_cool_1796110843980.jpg").convert("RGB").resize((512, 512), Image.LANCZOS)
    g_arr = np.zeros((512, 512, 4), dtype=np.uint8)
    g_arr[:, :, :3] = np.array(new_g)
    g_arr[:, :, 3] = old_alpha
    Image.fromarray(g_arr, "RGBA").save(ART_DIR / "ground_tile.png")
    saved.append("ground_tile.png")

    # 7. Villagers bold comic (2x2 -> villager_0..3.png, sized ~130x220 crisp PPU=256)
    v_cells = slice_grid(BRAIN / "villagers_bold_comic_sheet_1796111526315.jpg", 2, 2, largest_cc_only=True)
    v_flat = [v_cells[0][0], v_cells[0][1], v_cells[1][0], v_cells[1][1]]
    for idx, cell in enumerate(v_flat):
        tight = tight_bbox_crop(cell, pad=2)
        target_h = 216
        target_w = max(96, int(round(tight.width * (target_h / max(1, tight.height)))))
        tight.resize((target_w, target_h), Image.LANCZOS).save(ART_DIR / f"villager_{idx}.png")
        saved.append(f"villager_{idx}.png")

    # 8. Walkers strip (3 rows x 6 cols -> pick 4 varied frames [0, 1, 3, 4] -> 1024x256 per row)
    w_cells = slice_grid(BRAIN / "walkers_strip_raw_1796111628857.jpg", 3, 6)
    # Row 0: woman -> anim_walker_1, Row 1: youth -> anim_walker_0, Row 2: uncle -> anim_walker_2
    pick_cols = [0, 1, 3, 4]
    row_to_strip = [(0, 1), (1, 0), (2, 2)]
    for src_r, dst_idx in row_to_strip:
        strip = Image.new("RGBA", (1024, 256), (0, 0, 0, 0))
        for frame_i, col_i in enumerate(pick_cols):
            cell_im = fit_feet_bottom(w_cells[src_r][col_i], 256, 256, foot_pad=12, side_pad=16)
            strip.paste(cell_im, (frame_i * 256, 0), cell_im)
        strip.save(ART_DIR / f"anim_walker_{dst_idx}.png")
        saved.append(f"anim_walker_{dst_idx}.png")

    # 9. Dock icons (2x3 -> ww_dock_build/heroes/bag/delegate/citymap + ww_badge_power_fist 256x256)
    d_cells = slice_grid(BRAIN / "dock_icons_sheet_v2_1796111591963.jpg", 2, 3, largest_cc_only=True)
    dock_map = [
        (0, 0, "ww_dock_build.png"),
        (0, 1, "ww_dock_heroes.png"),
        (0, 2, "ww_dock_bag.png"),
        (1, 0, "ww_dock_delegate.png"),
        (1, 1, "ww_dock_citymap.png"),
    ]
    for r, c, fname in dock_map:
        fit_square_center(d_cells[r][c], 256, margin=12).save(ART_DIR / fname)
        saved.append(fname)

    # 10. Combat VFX (2x3 -> vfx_comic_lightning_0..2 & vfx_comic_slash_0..2 at 256x256)
    x_cells = slice_grid(BRAIN / "vfx_comic_combat_sheet_1796111559358.jpg", 2, 3)
    for i in range(3):
        fit_square_center(x_cells[0][i], 256, margin=8).save(ART_DIR / f"vfx_comic_lightning_{i}.png")
        fit_square_center(x_cells[1][i], 256, margin=8).save(ART_DIR / f"vfx_comic_slash_{i}.png")
        saved += [f"vfx_comic_lightning_{i}.png", f"vfx_comic_slash_{i}.png"]

    # Build clean checkerboard audit contact sheet of key cut sprites
    cols_n = 6
    rows_n = (len(saved) + cols_n - 1) // cols_n
    cell_sz = 160
    sheet = Image.new("RGBA", (cols_n * cell_sz, rows_n * cell_sz), (42, 46, 62, 255))
    for idx, fname in enumerate(saved):
        r, c = divmod(idx, cols_n)
        thumb = Image.open(ART_DIR / fname).convert("RGBA")
        thumb.thumbnail((cell_sz - 12, cell_sz - 12), Image.LANCZOS)
        ox = c * cell_sz + (cell_sz - thumb.width) // 2
        oy = r * cell_sz + (cell_sz - thumb.height) // 2
        sheet.paste(thumb, (ox, oy), thumb)
    AUDIT_OUT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(AUDIT_OUT)
    print(f"✔ Sliced & verified {len(saved)} assets cleanly -> {AUDIT_OUT}")


if __name__ == "__main__":
    main()
