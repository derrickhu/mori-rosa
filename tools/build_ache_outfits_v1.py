#!/usr/bin/env python3
"""
构建主角【阿澈】(ache) V2 原版灵魂脸模 + 鲜亮波普囤货风换装资产包：
- 严格以 T0 原稿 (hero_refugee_puppet_parts_1795089387846.jpg) 的原位像素比例锁定缩放系数，
  确保戴上鲜橙防风镜 (T1) 或废铁黄金皇冠 (T2)、背上睡袋卷或购物篮背篓时，脸部与身体比例 100% 纹丝不动！
- 同步更新：
  1. hero_puppet_atlas_t1.png / hero_puppet_atlas_t2.png (1024x1024, 3x3x320 @ PPU=256)
  2. fullbody_leader.png (T0 同步原版脸模!) / fullbody_leader_t1.png / fullbody_leader_t2.png
  3. bust_leader_t1.png / bust_leader_t2.png (突出黑眼圈痞笑大脸 + 防风镜/黄金冠)
  4. ache_outfits_fk_verify_v2.jpg (4行 T0/T1/T2/混搭 × 6姿态 FK 正运动学校验图)
"""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

BRAIN = Path("/Users/rosa/.gemini/antigravity/brain/1b3cbc05-17b2-44a9-ba22-41684be97e65")
OUT = Path("/Users/rosa/rosa_games/mori-rosa/Assets/Mori/ForestSlice/Resources/ForestArt")
CHK = BRAIN / "scratch" / "puppet_check"

CELL = 320
PPU = 256.0

UV_HEAD    = (0.48, 0.10)
UV_BANDANA = (0.88, 0.58)
UV_TORSO   = (0.52, 0.12)
UV_ARM     = (0.50, 0.84)
UV_LEG     = (0.50, 0.86)
UV_AXE     = (0.46, 0.16)

T0_SHEET = BRAIN / "hero_refugee_puppet_parts_1795089387846.jpg"
T1_SHEET = BRAIN / "hero_outfit_t1_shearling_puppet_parts_1795969498532.jpg"
T2_SHEET = BRAIN / "hero_puppet_t2_hoarder_king_1795969501984.jpg"
LINEUP_SHEET = BRAIN / "ache_3_tier_lineup_spaced_1795969539226.jpg"


def matte_white_bg(rgb_im: Image.Image, white_thresh: int = 242) -> np.ndarray:
    """四周边框连通泛洪去纯白底，100% 保留阿澈的大白眼球、白创可贴、白绷带与羊羔绒高光！"""
    rgb = np.asarray(rgb_im)
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    white = (rgb[:, :, 0] > white_thresh) & (rgb[:, :, 1] > white_thresh) & (rgb[:, :, 2] > white_thresh) & ((mx - mn) < 22)
    lab, _ = ndimage.label(white)
    borders = set(lab[0, :]) | set(lab[-1, :]) | set(lab[:, 0]) | set(lab[:, -1])
    borders.discard(0)
    bg = np.isin(lab, list(borders))
    fg = ~bg

    flab, n = ndimage.label(fg)
    if n > 1:
        cnt = ndimage.sum(fg, flab, range(1, n + 1))
        for i, c in enumerate(cnt, 1):
            if c < 40:
                fg[flab == i] = False

    gray = np.asarray(rgb_im.convert("L")).astype(np.float32)
    eroded = ndimage.binary_erosion(fg, iterations=1)
    edge = fg & (~eroded)
    alpha = fg.astype(np.float32) * 255.0
    soft = np.clip((252.0 - gray) / 22.0, 0.18, 1.0) * 255.0
    alpha = np.where(edge, soft, alpha).astype(np.uint8)
    out = np.dstack([rgb, alpha]).copy()
    out[alpha == 0, :3] = 0
    return out


def extract_9_islands_with_boxes(sheet_path: Path) -> dict[tuple[int, int], tuple[Image.Image, tuple[int, int, int, int]]]:
    """连通域提取 3x3 独立部件，返回 (紧裁RGBA图, 原始1024画布包围盒(x0,y0,x1,y1))。"""
    rgb_im = Image.open(sheet_path).convert("RGB")
    if rgb_im.size != (1024, 1024):
        rgb_im = rgb_im.resize((1024, 1024), Image.LANCZOS)
    rgba = matte_white_bg(rgb_im)
    fg = rgba[:, :, 3] > 16
    merged = ndimage.binary_dilation(fg, iterations=6)
    lab, n = ndimage.label(merged)
    comps = []
    for i in range(1, n + 1):
        ys, xs = np.where((lab == i) & fg)
        if len(xs) < 200:
            continue
        x0, x1 = int(xs.min()), int(xs.max()) + 1
        y0, y1 = int(ys.min()), int(ys.max()) + 1
        comps.append((len(xs), 0.5 * (x0 + x1), 0.5 * (y0 + y1), x0, y0, x1, y1, i))

    comps.sort(key=lambda t: t[0], reverse=True)
    assert len(comps) >= 9, f"Expected >=9 parts in {sheet_path}, found {len(comps)}"
    top9 = comps[:9]
    top9.sort(key=lambda t: t[2])
    rows = [sorted(top9[0:3], key=lambda t: t[1]),
            sorted(top9[3:6], key=lambda t: t[1]),
            sorted(top9[6:9], key=lambda t: t[1])]

    parts = {}
    for r_idx in range(3):
        for c_idx in range(3):
            _, _, _, x0, y0, x1, y1, comp_id = rows[r_idx][c_idx]
            sub = rgba[y0:y1, x0:x1].copy()
            sub[lab[y0:y1, x0:x1] != comp_id] = 0
            sfg = sub[:, :, 3] > 16
            sclosed = ndimage.binary_dilation(sfg, iterations=3)
            slab, sn = ndimage.label(sclosed)
            if sn > 1:
                scnt = ndimage.sum(sfg, slab, range(1, sn + 1))
                main_id = int(np.argmax(scnt)) + 1
                sub[slab != main_id] = 0
            crop = Image.fromarray(sub, "RGBA")
            bb = crop.getbbox()
            if bb:
                crop = crop.crop(bb)
                box = (x0 + bb[0], y0 + bb[1], x0 + bb[2], y0 + bb[3])
            else:
                box = (x0, y0, x1, y1)
            parts[(c_idx, r_idx)] = (crop, box)
    return parts


def place_scaled_with_pivot_px(part: Image.Image, scale: float, pivot_px_in_part: tuple[float, float], cell_pivot_uv: tuple[float, float]) -> Image.Image:
    nw = max(1, round(part.width * scale))
    nh = max(1, round(part.height * scale))
    rs = part.resize((nw, nh), Image.LANCZOS)

    target_cx = round(cell_pivot_uv[0] * CELL)
    target_cy = round((1.0 - cell_pivot_uv[1]) * CELL)

    px_in_rs = round(pivot_px_in_part[0] * scale)
    py_in_rs = round(pivot_px_in_part[1] * scale)

    canvas = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
    canvas.paste(rs, (target_cx - px_in_rs, target_cy - py_in_rs), rs)
    return canvas


def build_locked_atlas(parts: dict, t0_parts: dict) -> Image.Image:
    """
    以 T0 部件原始高度计算精确缩放比 scale，并按每个部件的底部/顶部真实解剖锚点对齐，
    即使头顶加了皇冠、背包加了睡袋卷，人脸与躯干尺寸也与 T0 分毫不差！
    """
    def t0_scale(key, target_h):
        im0, _ = t0_parts[key]
        return target_h / float(im0.height)

    # 1. 头部：锚点固定在颈底 (距底端 10% 脖子高度处，横向对齐脖子中心)
    sc_head = t0_scale((0, 0), 74)
    def make_head_cell(key):
        im, _ = parts[key]
        a = np.asarray(im)[:, :, 3] > 32
        # 取底部 12% 高度区域的横向中点作为颈部中心，y 取 h - 0.10 * t0_head_h
        h0 = t0_parts[key][0].height
        y_neck = im.height - 0.10 * h0
        ys_bot = np.arange(max(0, round(im.height - 0.16 * h0)), im.height)
        xs_bot = np.where(a[ys_bot, :])[1]
        x_neck = float(np.mean(xs_bot)) if len(xs_bot) > 0 else im.width * 0.36
        return place_scaled_with_pivot_px(im, sc_head, (x_neck, y_neck), UV_HEAD)

    c_head_open = make_head_cell((0, 0))
    c_head_effort = make_head_cell((1, 0))

    # 2. 头巾飘带：与 build_hero_puppet_atlas.py 完全一致，裁掉绳结右侧多余的一截宽带（只留左 66% 飘带+绳结）
    band_full, _ = parts[(2, 0)]
    band_crop = band_full.crop((0, 0, int(band_full.width * 0.66), band_full.height))
    bb = band_crop.getbbox()
    if bb:
        band_crop = band_crop.crop(bb)
    sc_band = 36.0 / float(band_crop.height)
    c_bandana = place_scaled_with_pivot_px(band_crop, sc_band, (band_crop.width * 0.94, band_crop.height * 0.24), UV_BANDANA)

    # 3. 躯干：锚点固定在腰部下摆 (距底端 0.12 * t0_torso_h，横向取底部下摆中点！绝不受背部购物篮/睡袋高度影响)
    sc_torso = t0_scale((0, 1), 82)
    im_torso, _ = parts[(0, 1)]
    h0_torso = t0_parts[(0, 1)][0].height
    a_torso = np.asarray(im_torso)[:, :, 3] > 32
    ys_hem = np.arange(max(0, round(im_torso.height - 0.16 * h0_torso)), im_torso.height)
    xs_hem = np.where(a_torso[ys_hem, :])[1]
    x_waist = float(np.mean(xs_hem)) if len(xs_hem) > 0 else im_torso.width * 0.60
    y_waist = im_torso.height - 0.12 * h0_torso
    c_torso = place_scaled_with_pivot_px(im_torso, sc_torso, (x_waist, y_waist), UV_TORSO)

    # 4. 左右手臂：锚点在肩部圆顶 (距顶端 0.12 * h，横向取顶部 18% 肩头中心)
    def make_limb_top_cell(key, t0_h, cell_uv, top_frac=0.12):
        sc = t0_scale(key, t0_h)
        im, _ = parts[key]
        h0 = t0_parts[key][0].height
        a = np.asarray(im)[:, :, 3] > 32
        ys_top = np.arange(0, min(im.height, max(4, round(0.18 * h0))))
        xs_top = np.where(a[ys_top, :])[1]
        x_top = float(np.mean(xs_top)) if len(xs_top) > 0 else im.width * 0.50
        return place_scaled_with_pivot_px(im, sc, (x_top, top_frac * h0), cell_uv)

    c_arm_near = make_limb_top_cell((1, 1), 72, UV_ARM, 0.12)
    c_arm_far  = make_limb_top_cell((2, 1), 70, UV_ARM, 0.12)

    # 5. 左右腿：锚点在髋关节圆顶 (距顶端 0.10 * h)
    c_leg_near = make_limb_top_cell((0, 2), 92, UV_LEG, 0.10)
    c_leg_far  = make_limb_top_cell((1, 2), 90, UV_LEG, 0.10)

    # 6. 手持武器：总高约 84~88px，握柄中心取底部 14%~24% 高度处的握把横向中点
    im_tool, _ = parts[(2, 2)]
    sc_tool = 86.0 / float(im_tool.height)
    a_tool = np.asarray(im_tool)[:, :, 3] > 32
    y_grip = im_tool.height * 0.84
    ys_grip = np.arange(max(0, round(im_tool.height * 0.76)), min(im_tool.height, round(im_tool.height * 0.92)))
    xs_grip = np.where(a_tool[ys_grip, :])[1]
    x_grip = float(np.mean(xs_grip)) if len(xs_grip) > 0 else im_tool.width * 0.44
    c_hatchet = place_scaled_with_pivot_px(im_tool, sc_tool, (x_grip, y_grip), UV_AXE)

    atlas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    grid = {
        (0, 2): c_head_open,   (1, 2): c_head_effort, (2, 2): c_bandana,
        (0, 1): c_torso,       (1, 1): c_arm_near,    (2, 1): c_arm_far,
        (0, 0): c_leg_near,    (1, 0): c_leg_far,     (2, 0): c_hatchet,
    }
    for (col, row), cim in grid.items():
        atlas.paste(cim, (col * CELL, 1024 - (row + 1) * CELL))
    return atlas


def save_3_tier_portraits(lineup_path: Path):
    """用连通域精确分离 3 阶同框立绘表，零裁剪保留斧头两端与披风边角！"""
    rgb_im = Image.open(lineup_path).convert("RGB")
    rgba = matte_white_bg(rgb_im)
    fg = rgba[:, :, 3] > 16
    merged = ndimage.binary_dilation(fg, iterations=4)
    lab, n = ndimage.label(merged)
    comps = []
    for i in range(1, n + 1):
        ys, xs = np.where((lab == i) & fg)
        if len(xs) < 1000:
            continue
        comps.append((len(xs), float(np.mean(xs)), int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1, i))
    comps.sort(key=lambda t: t[0], reverse=True)
    top3 = sorted(comps[:3], key=lambda t: t[1])

    suffixes = ["", "_t1", "_t2"]
    for suffix, (_, _, x0, y0, x1, y1, cid) in zip(suffixes, top3):
        sub = rgba[y0:y1, x0:x1].copy()
        sub[lab[y0:y1, x0:x1] != cid] = 0
        fb = Image.fromarray(sub, "RGBA")
        bb = fb.getbbox()
        if bb:
            fb = fb.crop(bb)
        sc = 700.0 / fb.height
        fb_rs = fb.resize((round(fb.width * sc), 700), Image.LANCZOS)
        fb_pad = Image.new("RGBA", (fb_rs.width + 24, 724), (0, 0, 0, 0))
        fb_pad.paste(fb_rs, (12, 12), fb_rs)
        fb_name = f"fullbody_leader{suffix}.png"
        fb_pad.save(OUT / fb_name, "PNG")
        print(f"Saved {fb_name} {fb_pad.size}")

        if suffix in ("_t1", "_t2"):
            # 截取上半身头像 (聚焦阿澈标志性黑眼圈大眼痞笑 + 防风镜/废铁金皇冠 + 羊羔绒领/路牌护胸)
            crop_h = round(fb.height * 0.45)
            # 找头顶区域横向中心聚焦人脸，避免过宽肩膀武器稀释 78x78 头像框内五官占比
            top_arr = np.asarray(fb.crop((0, 0, fb.width, round(fb.height * 0.24))))[:, :, 3] > 32
            xs_head = np.where(top_arr)[1]
            cx_face = int(np.mean(xs_head)) if len(xs_head) > 0 else fb.width // 2
            half_w = round(crop_h * 0.46)
            bx0 = max(0, cx_face - half_w)
            bx1 = min(fb.width, cx_face + half_w)
            bust_crop = fb.crop((bx0, 0, bx1, crop_h))
            bb = bust_crop.getbbox()
            if bb:
                bust_crop = bust_crop.crop(bb)
            bsc = 400.0 / bust_crop.height
            bust_rs = bust_crop.resize((round(bust_crop.width * bsc), 400), Image.LANCZOS)
            bust_pad = Image.new("RGBA", (bust_rs.width + 12, 412), (0, 0, 0, 0))
            bust_pad.paste(bust_rs, (6, 6), bust_rs)
            bust_name = f"bust_leader{suffix}.png"
            bust_pad.save(OUT / bust_name, "PNG")
            print(f"Saved {bust_name} {bust_pad.size}")


def load_cells_from_atlas(atlas_im: Image.Image) -> dict[str, Image.Image]:
    def cell(col: int, row: int) -> Image.Image:
        return atlas_im.crop((col * CELL, 1024 - (row + 1) * CELL, (col + 1) * CELL, 1024 - row * CELL))
    return {
        "headOpen": cell(0, 2), "headEffort": cell(1, 2), "accTail": cell(2, 2),
        "torso": cell(0, 1),    "armNear": cell(1, 1),    "armFar": cell(2, 1),
        "legNear": cell(0, 0),  "legFar": cell(1, 0),     "tool": cell(2, 0),
    }


def render_fk_strip(cells_list: list[tuple[str, dict[str, Image.Image]]], out_path: Path):
    poses = [
        (0,    0,   0,    0,    0,   12,   -4,  -82, False, True),   # 1. Idle
        (-12,  8,  28,   40,  -40,  -36,   42,  -55, False, True),   # 2. Run A
        (-12,  6,  18,  -40,   40,   48,  -38,  -95, False, True),   # 3. Run B
        (22, -10, -22,   18,  -12,  148,  136, -135, False, True),   # 4. Chop Windup
        (-24, 10,  28,  -16,   10,   42,   34, -102, True,  True),   # 5. Chop Impact
        (-6,   4,  20,   34,  -34,  166,  156,    0, False, False),  # 6. Carry
    ]
    pelvis = (0.0, 0.33)
    leg_near_off = (-0.026, 0.01)
    leg_far_off  = ( 0.028, 0.01)
    torso_off    = ( 0.00, -0.02)
    head_off     = ( 0.015, 0.24)
    band_off     = (-0.06,  0.14)
    arm_near_off = (-0.065, 0.21)
    arm_far_off  = ( 0.075, 0.20)
    axe_grip     = ( 0.01, -0.22)

    def rot2d(v, deg):
        rad = math.radians(deg)
        cs, sn = math.cos(rad), math.sin(rad)
        return (v[0] * cs - v[1] * sn, v[0] * sn + v[1] * cs)

    def add2(a, b):
        return (a[0] + b[0], a[1] + b[1])

    def comp(board, rx, ry, woff, cim, uv, deg):
        cx = uv[0] * CELL
        cy = (1.0 - uv[1]) * CELL
        rot = cim.rotate(deg, resample=Image.BICUBIC, center=(cx, cy), expand=False)
        wx = round(rx + woff[0] * PPU) - round(cx)
        wy = round(ry - woff[1] * PPU) - round(cy)
        board.alpha_composite(rot, (wx, wy))

    row_h, col_w = 270, 224
    board = Image.new("RGBA", (len(poses) * col_w, len(cells_list) * row_h), (222, 194, 136, 255))
    draw = ImageDraw.Draw(board)

    for r_i, (_, c) in enumerate(cells_list):
        ground_y = r_i * row_h + 234
        draw.line([(0, ground_y), (len(poses) * col_w, ground_y)], fill=(145, 118, 72, 255), width=2)
        if r_i > 0:
            draw.line([(0, r_i * row_h), (len(poses) * col_w, r_i * row_h)], fill=(95, 78, 48, 255), width=3)

        for p_i, (tA, hA, bA, lnA, lfA, anA, afA, axA, eff, showAxe) in enumerate(poses):
            if r_i == 0 and p_i > 0:
                draw.line([(p_i * col_w, 0), (p_i * col_w, len(cells_list) * row_h)], fill=(175, 148, 96, 255), width=1)
            rx, ry = p_i * col_w + 112, ground_y
            p_leg_f = add2(pelvis, leg_far_off)
            p_leg_n = add2(pelvis, leg_near_off)
            p_torso = add2(pelvis, torso_off)
            p_arm_f = add2(p_torso, rot2d(arm_far_off, tA))
            p_head  = add2(p_torso, rot2d(head_off, tA))
            tot_hA  = tA + hA
            p_band  = add2(p_head, rot2d(band_off, tot_hA))
            p_arm_n = add2(p_torso, rot2d(arm_near_off, tA))
            tot_anA = tA + anA
            p_axe   = add2(p_arm_n, rot2d(axe_grip, tot_anA))

            comp(board, rx, ry, p_leg_f, c["legFar"], UV_LEG, lfA)
            comp(board, rx, ry, p_arm_f, c["armFar"], UV_ARM, tA + afA)
            comp(board, rx, ry, p_leg_n, c["legNear"], UV_LEG, lnA)
            comp(board, rx, ry, p_torso, c["torso"], UV_TORSO, tA)
            comp(board, rx, ry, p_band, c["accTail"], UV_BANDANA, tot_hA + bA)
            comp(board, rx, ry, p_head, c["headEffort"] if eff else c["headOpen"], UV_HEAD, tot_hA)
            if showAxe:
                comp(board, rx, ry, p_axe, c["tool"], UV_AXE, tot_anA + axA)
            comp(board, rx, ry, p_arm_n, c["armNear"], UV_ARM, tot_anA)

    board.convert("RGB").save(out_path, quality=93)
    print("Saved V2 FK rig verification ->", out_path)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    CHK.mkdir(parents=True, exist_ok=True)

    t0_parts = extract_9_islands_with_boxes(T0_SHEET)
    t1_parts = extract_9_islands_with_boxes(T1_SHEET)
    t2_parts = extract_9_islands_with_boxes(T2_SHEET)

    atlas_t1 = build_locked_atlas(t1_parts, t0_parts)
    atlas_t2 = build_locked_atlas(t2_parts, t0_parts)
    atlas_t1.save(OUT / "hero_puppet_atlas_t1.png", "PNG")
    atlas_t2.save(OUT / "hero_puppet_atlas_t2.png", "PNG")
    print("Saved V2 hero_puppet_atlas_t1.png & hero_puppet_atlas_t2.png!")

    save_3_tier_portraits(LINEUP_SHEET)

    c_t0 = load_cells_from_atlas(Image.open(OUT / "hero_puppet_atlas.png").convert("RGBA"))
    c_t1 = load_cells_from_atlas(atlas_t1)
    c_t2 = load_cells_from_atlas(atlas_t2)
    c_mix = {
        "headOpen": c_t2["headOpen"], "headEffort": c_t2["headEffort"], "accTail": c_t2["accTail"],
        "torso": c_t1["torso"], "armNear": c_t1["armNear"], "armFar": c_t1["armFar"],
        "legNear": c_t2["legNear"], "legFar": c_t2["legFar"],
        "tool": c_t2["tool"],
    }
    fk_out = BRAIN / "ache_outfits_fk_verify_v2.jpg"
    render_fk_strip([
        ("T0", c_t0),
        ("T1", c_t1),
        ("T2", c_t2),
        ("Mix (T2 Crown/Shoes/Buzzsaw + T1 Shearling)", c_mix),
    ], fk_out)


if __name__ == "__main__":
    main()
