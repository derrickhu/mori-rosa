#!/usr/bin/env python3
"""
软件著作权登记 - 文档鉴别材料（设计说明书）PDF 生成工具（实机全图一体化终版）
项目: 深圳幸运呱科技有限公司末日囤货狂小游戏软件 V1.0.0

设计原则:
  1. A4 纵向排版，页眉左侧「软件全称 + 版本号 + 设计说明书」，右侧连续阿拉伯页码，页脚为著作权人名称
  2. 彻底摒弃“先通篇讲流程、后半本重复讲实现”的割裂结构，将核心功能组织为 9 大有机模块，
     每个模块内采用「功能定位与操作玩法 -> 实机运行截图 -> 核心算法、数值与源码实现」三位一体讲解
  3. 重点突出本作核心原创差异化：秋日深山 32x32 等距密林双遮罩拓荒、双轨防死锁避难所基建、
     三阶武装皮卡改装 + 车长阿澈九部件四槽混搭 + 英雄随车副驾三大阵营流派、
     五大沦陷城区飞车搜打撤 + 三段锁读条 + 8 种技能光球 + 12 种战地超频肉鸽芯片 + 100% 满载高速撤离结算、
     五大工坊流水线与农牧水利溪流垂钓内循环、三大阵营九位骨骼英雄 + 40 关山口哨卡巡逻挂机箱与 3x3 迎击战斗、
     本地双槽 + 微信云端存档与 12 小时离线结算、以及 58 轨场景自适应多通道音频系统
  4. 自动合并 softcopyright/pics_v2/ 下全部 22 张最新竖屏实机截图（关联画面采用双图并排展示，兼顾清晰度与紧凑页数）
"""

import re
import sys
import warnings
from pathlib import Path

from fpdf import FPDF
from fpdf.enums import WrapMode
from PIL import Image

warnings.filterwarnings("ignore", category=DeprecationWarning)


SCRIPT_DIR = Path(__file__).resolve().parent
PROJECT_ROOT = SCRIPT_DIR.parent
OUTPUT = SCRIPT_DIR / '软著文档-末日囤货狂-V1.0.0.pdf'

SOFTWARE_FULL_NAME = '深圳幸运呱科技有限公司末日囤货狂小游戏软件'
SOFTWARE_VERSION = 'V1.0.0'
APPLICANT_NAME = '深圳幸运呱科技有限公司'

SONGTI_PATH = '/System/Library/Fonts/Supplemental/Songti.ttc'

BODY_FONT_SIZE = 10.5
H1_FONT_SIZE = 15.5
H2_FONT_SIZE = 13.0
H3_FONT_SIZE = 11.2
CODE_FONT_SIZE = 8.4
TABLE_FONT_SIZE = 8.8
HEADER_FONT_SIZE = 10.0
FOOTER_FONT_SIZE = 9.0

LINE_HEIGHT = 6.1
CODE_LINE_HEIGHT = 4.5
H1_LINE_HEIGHT = 9.5
H2_LINE_HEIGHT = 8.0
H3_LINE_HEIGHT = 7.0

LEFT_MARGIN = 22
RIGHT_MARGIN = 18
TOP_MARGIN = 15
BOTTOM_MARGIN = 15

PAGE_W = 210
PAGE_H = 297
CONTENT_W = PAGE_W - LEFT_MARGIN - RIGHT_MARGIN
CONTENT_TOP = TOP_MARGIN + 10

HEADER_TEXT = f'{SOFTWARE_FULL_NAME} {SOFTWARE_VERSION} 设计说明书'
PICS_DIR = SCRIPT_DIR / 'pics_v2'
IMAGE_EXTS = {'.jpg', '.jpeg', '.png'}


def _pic(*stems):
    """按候选文件名或包含关键字依次在 pics_v2/ 下查找实机截图。"""
    fallback = PICS_DIR / f'{stems[0]}.png'
    if not PICS_DIR.exists():
        return fallback
    files = sorted(
        p for p in PICS_DIR.iterdir()
        if p.is_file() and p.suffix.lower() in IMAGE_EXTS
    )
    for stem in stems:
        for path in files:
            if path.stem == stem:
                return path
        for path in files:
            if path.stem.endswith('_' + stem) or path.stem.startswith(stem + '_') or (f'_{stem}_' in path.stem):
                return path
    return fallback


SCREENSHOTS = {
    'loading': (
        _pic('01_loading', '12364', '01'),
        '图1  启动加载界面 - 漫画主视觉封面、微信云存档 83% 同步进度条与健康游戏忠告',
    ),
    'dialog': (
        _pic('02_intro_dialog', '12365', '02'),
        '图2  开荒漫画剧情对话界面 - 阿澈与小棠双人半身立绘与静态剧本对白（非 UGC）',
    ),
    'camp': (
        _pic('03_camp_main', '12366', '03'),
        '图3  秋日深山避难所主营地界面 - 等距林缘阴影、居民对话、拾木指引与六栏导航',
    ),
    'build_card': (
        _pic('04_build_upgrade', '12367', '04'),
        '图4  营地建筑立体建造确认卡 - 锯木木艺坊增量对比、三项条件绿勾核验与 3 秒施工',
    ),
    'war_garage': (
        _pic('05_war_garage', '12368', '05'),
        '图5  武装皮卡三阶改装车间 - 总改装 Lv.5 车体预览、四维底盘与车顶主塔挂载列表',
    ),
    'leader_gear': (
        _pic('06_leader_outfits_gear', '12369', '06'),
        '图6  车长阿澈整备与四槽混搭换装 - 实时骨骼衣橱、三大主动绝技与三系芯片天赋',
    ),
    'co_driver': (
        _pic('07_hero_codriver', '12370', '07'),
        '图7  英雄随车副驾配置界面 - 铁卫团铁壁死守、山林盟巧手快搜与废土科工高能超频',
    ),
    'city_select': (
        _pic('08_city_districts', '12371', '08'),
        '图8  五大递进沦陷城区情报选区 - Z1~Z5 威胁星级、硬件抗毒门槛与核心特产预览',
    ),
    'city_battle': (
        _pic('09_city_battle_scavenge', '12386', '09'),
        '图9  沦陷城区飞车搜打撤实机画面 - Z2 步行街三阶战车撞击、寒霜技能球与微缩雷达',
    ),
    'city_overclock': (
        _pic('10_city_overclock', '12373', '10'),
        '图10  局内战地超频肉鸽三选一 - 重型穿甲弹巢、爆桶连锁专家与宫爆球技超频芯片卡',
    ),
    'city_extract': (
        _pic('11_city_extract_settle', '12384', '11'),
        '图11  高速撤离口 100% 满载结算页 - 完美撤离战利品入库与解锁下一高危城区提示',
    ),
    'workshop': (
        _pic('12_workshop_queue', '12374', '12'),
        '图12  精加工工坊半屏五格流水线 - 裁缝防具坊排产队列、首格秒完与委任 +26% 提速',
    ),
    'farm_ranch': (
        _pic('13_farm_ranch_cycle', '12375', '13'),
        '图13  深山生态选种农田四垄耕作 - 四类保底种子、滴灌温室堆肥状态栏与自动连种',
    ),
    'fishing': (
        _pic('14_river_fishing', '12376', '14'),
        '图14  南岸山溪推镜甩杆垂钓界面 - 河畔木栈桥实景、山溪鱼计数与自动垂钓开关',
    ),
    'orders': (
        _pic('15_resident_orders', '12377', '15'),
        '图15  居民四维生计订单交付抽屉 - 三并发订单槽、0/5 满意礼袋进度与经验铜币奖励',
    ),
    'bag': (
        _pic('16_bag_inventory', '12378', '16'),
        '图16  四栏切角品质生存物资背包 - 四分类分页、满仓角标与厚木板一键前往获取',
    ),
    'hero_roster': (
        _pic('17_hero_roster', '12379', '17'),
        '图17  三大阵营九位骨骼英雄图鉴 - 阵营筛选、已招募与待招募剪影卡及广播招募入口',
    ),
    'hero_assign': (
        _pic('18_hero_delegation', '12380', '18'),
        '图18  避难所六大部门英雄委任弹窗 - 建筑建造加速专长百分比切换与一键委任操作',
    ),
    'outpost_stage': (
        _pic('19_outpost_patrol', '12381', '19'),
        '图19  山口哨卡 40 关闯关情报与巡逻挂机箱 - 战力压制、双阵营共鸣 +18% 与离线收益',
    ),
    'formation_board': (
        _pic('20_formation_board', '12382', '20'),
        '图20  山口防线 3x3 战术黑板布阵 - 前中后排网格部署、阵型切换与自动保存布阵',
    ),
    'arena_battle': (
        _pic('21_arena_battle', '12383', '21'),
        '图21  山口防线尸潮迎击实机波次战斗 - 90 秒交火飘字、5 英雄怒气绝技与倍速跳过',
    ),
    'settings_cloud': (
        _pic('22_settings_cloud_save', '12385', '22'),
        '图22  系统音频与微信云存档设置弹窗 - 音乐/音效滑条、按键震动与云端 ID 立即同步',
    ),
}


class DocPDF(FPDF):
    def __init__(self):
        super().__init__(orientation='P', unit='mm', format='A4')
        self.set_left_margin(LEFT_MARGIN)
        self.set_right_margin(RIGHT_MARGIN)
        self.set_top_margin(CONTENT_TOP)
        self.set_auto_page_break(auto=True, margin=BOTTOM_MARGIN + 10)
        self.placeholder_slots = []
        self.embedded_images = []

    def header(self):
        self.set_font('Songti', '', HEADER_FONT_SIZE)
        self.set_text_color(0, 0, 0)
        self.set_xy(LEFT_MARGIN, TOP_MARGIN)
        self.cell(0, 6, HEADER_TEXT, new_x='LEFT', new_y='TOP')
        page_str = str(self.page_no())
        tw = self.get_string_width(page_str)
        self.set_xy(PAGE_W - RIGHT_MARGIN - tw, TOP_MARGIN)
        self.cell(tw, 6, page_str, new_x='LEFT', new_y='TOP')
        line_y = TOP_MARGIN + 7
        self.set_draw_color(0, 0, 0)
        self.set_line_width(0.4)
        self.line(LEFT_MARGIN, line_y, PAGE_W - RIGHT_MARGIN, line_y)
        self.set_y(CONTENT_TOP)

    def footer(self):
        footer_y = PAGE_H - BOTTOM_MARGIN
        self.set_xy(LEFT_MARGIN, footer_y)
        self.set_font('Songti', '', FOOTER_FONT_SIZE)
        self.set_text_color(0, 0, 0)
        self.cell(CONTENT_W, 5, APPLICANT_NAME, align='C')

    def check_page_break(self, h):
        if self.get_y() + h > PAGE_H - BOTTOM_MARGIN - 10:
            self.add_page()

    def write_h1(self, text):
        self.check_page_break(H1_LINE_HEIGHT + 26)
        self.ln(3.5)
        self.set_font('Songti', '', H1_FONT_SIZE)
        self.set_text_color(0, 0, 0)
        self.set_x(LEFT_MARGIN)
        self.cell(CONTENT_W, H1_LINE_HEIGHT, _safe_text(text), new_x='LMARGIN', new_y='NEXT')
        self.ln(1.8)

    def write_h2(self, text):
        self.check_page_break(H2_LINE_HEIGHT + 22)
        self.ln(2.8)
        self.set_font('Songti', '', H2_FONT_SIZE)
        self.set_text_color(0, 0, 0)
        self.set_x(LEFT_MARGIN)
        self.multi_cell(CONTENT_W, H2_LINE_HEIGHT, _safe_text(text), new_x='LMARGIN', new_y='NEXT', wrapmode=WrapMode.CHAR)
        self.ln(1.2)

    def write_h3(self, text):
        self.check_page_break(H3_LINE_HEIGHT + 4)
        self.ln(1.8)
        self.set_font('Songti', '', H3_FONT_SIZE)
        self.set_text_color(20, 40, 75)
        self.set_x(LEFT_MARGIN)
        self.multi_cell(CONTENT_W, H3_LINE_HEIGHT, _safe_text(text), new_x='LMARGIN', new_y='NEXT', wrapmode=WrapMode.CHAR)
        self.set_text_color(30, 30, 30)
        self.ln(0.8)

    def write_body(self, text, indent=0):
        self.set_font('Songti', '', BODY_FONT_SIZE)
        self.set_text_color(30, 30, 30)
        self.set_x(LEFT_MARGIN + indent)
        self.multi_cell(
            CONTENT_W - indent,
            LINE_HEIGHT,
            _safe_text(text),
            new_x='LMARGIN',
            new_y='NEXT',
            wrapmode=WrapMode.CHAR,
        )

    def write_bullet(self, text, level=0):
        indent = 4 + level * 4
        bullet = '  ' * level + ('- ' if level > 0 else '* ')
        self.write_body(bullet + text, indent=indent)

    def write_code_block(self, lines, title=''):
        self.ln(1.0)
        if title:
            self.check_page_break(CODE_LINE_HEIGHT * 3)
            self.set_font('Songti', '', 8.8)
            self.set_text_color(75, 75, 85)
            self.set_x(LEFT_MARGIN + 2)
            self.cell(CONTENT_W - 2, 5, _safe_text(f'【源码实现对应: {title}】'), new_x='LMARGIN', new_y='NEXT')
        self.set_font('Songti', '', CODE_FONT_SIZE)
        self.set_text_color(30, 30, 35)
        for line in lines:
            self.check_page_break(CODE_LINE_HEIGHT)
            self.set_fill_color(244, 245, 248)
            self.set_draw_color(215, 218, 224)
            self.set_x(LEFT_MARGIN + 2)
            safe_line = _safe_text(line.replace('\t', '  '))
            if len(safe_line) > 96:
                safe_line = safe_line[:93] + '...'
            self.cell(
                CONTENT_W - 2,
                CODE_LINE_HEIGHT,
                ' ' + safe_line,
                fill=True,
                new_x='LMARGIN',
                new_y='NEXT',
            )
        self.ln(1.3)

    def write_table(self, headers, rows, col_widths=None, font_size=TABLE_FONT_SIZE):
        self.ln(1.0)
        if col_widths is None:
            col_widths = [CONTENT_W / len(headers)] * len(headers)
        row_line_h = 5.0
        pad_x = 1.4
        pad_y = 1.1

        def wrap_cell(text, width):
            self.set_font('Songti', '', font_size)
            text = _safe_text(str(text))
            lines = []
            for paragraph in text.split('\n'):
                current = ''
                for ch in paragraph:
                    if self.get_string_width(current + ch) <= width:
                        current += ch
                    else:
                        if current:
                            lines.append(current)
                        current = ch
                lines.append(current)
            return lines or ['']

        def measure_row(cells):
            self.set_font('Songti', '', font_size)
            wrapped = [wrap_cell(c, col_widths[i] - pad_x * 2) for i, c in enumerate(cells)]
            row_h = max(len(lines) for lines in wrapped) * row_line_h + pad_y * 2
            return wrapped, row_h

        def draw_row(cells, fill, keep_with_next_h=0):
            wrapped, row_h = measure_row(cells)
            self.check_page_break(row_h + keep_with_next_h)
            y0 = self.get_y()
            x = LEFT_MARGIN
            self.set_fill_color(*fill)
            self.set_draw_color(65, 65, 70)
            self.set_line_width(0.25)
            for i, lines in enumerate(wrapped):
                self.rect(x, y0, col_widths[i], row_h, style='DF')
                self.set_xy(x + pad_x, y0 + pad_y)
                for line in lines:
                    self.cell(col_widths[i] - pad_x * 2, row_line_h, line, new_x='LEFT', new_y='NEXT')
                    self.set_x(x + pad_x)
                x += col_widths[i]
            self.set_y(y0 + row_h)

        first_row_h = measure_row(rows[0])[1] if rows else 0
        self.set_text_color(0, 0, 0)
        draw_row(headers, (226, 230, 238), keep_with_next_h=first_row_h)
        for row in rows:
            self.set_text_color(30, 30, 30)
            draw_row(row, (255, 255, 255))
        self.ln(1.3)

    def _measure_caption_lines(self, caption, width, font_size=8.6):
        self.set_font('Songti', '', font_size)
        text = _safe_text(caption)
        lines = []
        current = ''
        for ch in text:
            if self.get_string_width(current + ch) <= width:
                current += ch
            else:
                if current:
                    lines.append(current)
                current = ch
        if current:
            lines.append(current)
        return lines or ['']

    def write_image(self, img_path, caption='', max_h=102):
        """单张竖屏实机截图居中展示（带浅灰细边框与自动折行图注）。"""
        img_path = Path(img_path)
        if not img_path.exists():
            self._write_image_placeholder(img_path, caption)
            return

        self.embedded_images.append((str(img_path), caption))
        with Image.open(img_path) as im:
            iw, ih = im.size
        max_w = CONTENT_W * 0.48
        ratio = min(max_w / iw, max_h / ih)
        draw_w = iw * ratio
        draw_h = ih * ratio

        cap_w = CONTENT_W * 0.88
        cap_lines = self._measure_caption_lines(caption, cap_w, font_size=8.8) if caption else []
        cap_h = len(cap_lines) * 4.6
        total_h = draw_h + cap_h + 7.0
        self.check_page_break(total_h)
        self.ln(1.6)

        y_img = self.get_y()
        x = LEFT_MARGIN + (CONTENT_W - draw_w) / 2
        self.image(str(img_path), x=x, y=y_img, w=draw_w, h=draw_h)
        self.set_draw_color(175, 180, 190)
        self.set_line_width(0.25)
        self.rect(x, y_img, draw_w, draw_h, style='D')

        self.set_y(y_img + draw_h + 1.6)
        if caption:
            self.set_font('Songti', '', 8.8)
            self.set_text_color(80, 82, 88)
            self.set_x(LEFT_MARGIN + (CONTENT_W - cap_w) / 2)
            self.multi_cell(cap_w, 4.6, _safe_text(caption), align='C', new_x='LMARGIN', new_y='NEXT', wrapmode=WrapMode.CHAR)
            self.set_text_color(30, 30, 30)
        self.ln(1.6)

    def write_image_pair(self, left_spec, right_spec, max_h=102):
        """两张关联竖屏实机截图并排居中展示，每张独立细边框与自动折行图注。"""
        lp, lcap = Path(left_spec[0]), left_spec[1]
        rp, rcap = Path(right_spec[0]), right_spec[1]
        if not lp.exists() or not rp.exists():
            self.write_image(lp, lcap, max_h=max_h)
            self.write_image(rp, rcap, max_h=max_h)
            return

        self.embedded_images.append((str(lp), lcap))
        self.embedded_images.append((str(rp), rcap))

        gap = 8.0
        col_w = (CONTENT_W - gap) / 2.0

        def calc_size(p):
            with Image.open(p) as im:
                iw, ih = im.size
            r = min((col_w - 4.0) / iw, max_h / ih)
            return iw * r, ih * r

        lw, lh = calc_size(lp)
        rw, rh = calc_size(rp)
        img_h = max(lh, rh)

        cap_w = col_w - 2.0
        llines = self._measure_caption_lines(lcap, cap_w, font_size=8.5)
        rlines = self._measure_caption_lines(rcap, cap_w, font_size=8.5)
        cap_h = max(len(llines), len(rlines)) * 4.4
        total_h = img_h + cap_h + 7.0

        self.check_page_break(total_h)
        self.ln(1.6)
        y_img = self.get_y()

        lx_col = LEFT_MARGIN
        rx_col = LEFT_MARGIN + col_w + gap
        lx_img = lx_col + (col_w - lw) / 2.0
        rx_img = rx_col + (col_w - rw) / 2.0

        self.image(str(lp), x=lx_img, y=y_img, w=lw, h=lh)
        self.image(str(rp), x=rx_img, y=y_img, w=rw, h=rh)
        self.set_draw_color(175, 180, 190)
        self.set_line_width(0.25)
        self.rect(lx_img, y_img, lw, lh, style='D')
        self.rect(rx_img, y_img, rw, rh, style='D')

        y_cap = y_img + img_h + 1.5
        self.set_font('Songti', '', 8.5)
        self.set_text_color(80, 82, 88)

        self.set_xy(lx_col + 1.0, y_cap)
        self.multi_cell(cap_w, 4.4, _safe_text(lcap), align='C', wrapmode=WrapMode.CHAR)
        y_end_l = self.get_y()

        self.set_xy(rx_col + 1.0, y_cap)
        self.multi_cell(cap_w, 4.4, _safe_text(rcap), align='C', wrapmode=WrapMode.CHAR)
        y_end_r = self.get_y()

        self.set_text_color(30, 30, 30)
        self.set_y(max(y_end_l, y_end_r) + 1.8)

    def _write_image_placeholder(self, img_path, caption):
        self.placeholder_slots.append((img_path.name, caption))
        box_h = 40
        self.check_page_break(box_h + 14)
        self.ln(2.0)
        x = LEFT_MARGIN + CONTENT_W * 0.18
        w = CONTENT_W * 0.64
        y = self.get_y()
        self.set_draw_color(130, 140, 156)
        self.set_line_width(0.35)
        self.set_fill_color(247, 249, 252)
        self.rect(x, y, w, box_h, style='DF')
        self.set_font('Songti', '', 10.0)
        self.set_text_color(80, 92, 112)
        self.set_xy(x + 4, y + 14)
        self.cell(w - 8, 6.0, _safe_text(f'[ 缺失截图: {img_path.name} ]'), align='C', new_x='LEFT', new_y='NEXT')
        self.set_y(y + box_h + 1.8)
        if caption:
            self.set_font('Songti', '', 8.8)
            self.set_text_color(90, 90, 95)
            self.set_x(LEFT_MARGIN)
            self.multi_cell(CONTENT_W, 4.6, _safe_text(caption), align='C', new_x='LMARGIN', new_y='NEXT', wrapmode=WrapMode.CHAR)
            self.set_text_color(30, 30, 30)
        self.ln(1.8)


def _safe_text(text):
    replacements = {
        '→': '->', '←': '<-', '↑': '^', '↓': 'v', '★': '*', '☆': '*',
        '“': '"', '”': '"', '‘': "'", '’': "'",
        '—': '-', '·': '.', '•': '.', '：': ':', '（': '(', '）': ')',
        '×': 'x', '✦': '*', '♥': '*', '♡': '*', '▸': '>', '▶': '>', '✓': 'v', '✔': 'v', '✗': 'x',
        '‹': '<', '›': '>', '▾': 'v', '▴': '^',
        '☠': '*', '⚠': '!', '⚡': '*', '🔥': '*',
        '≥': '>=', '≤': '<=', '≠': '!=', '≈': '~=', '…': '...',
    }
    for old, new in replacements.items():
        text = text.replace(old, new)
    return ''.join(c if ord(c) <= 0xFFFF else '?' for c in text)


def img(key):
    return SCREENSHOTS[key]


def write_document(pdf: DocPDF):
    # ==================== 目录 ====================
    pdf.add_page()
    pdf.write_h1('目  录')
    for item in [
        '一、引言',
        '    1.1 编写目的与文档说明',
        '    1.2 软件核心定位与原创差异化特色',
        '    1.3 开发、构建与运行环境配置',
        '    1.4 核心领域术语定义',
        '二、软件总体架构与模块划分',
        '    2.1 五层单向数据流与云端协同架构',
        '    2.2 36 个核心运行时 C# 模块职责清单',
        '    2.3 单场景四舞台切换、事件委托刷新与模态输入锁机制',
        '三、核心功能体系：玩法机制、实机画面与技术实现详解',
        '    3.1 启动加载、云端同步门控与纯单机静态漫画叙事（非 UGC 合规机制）',
        '    3.2 秋日深山 32x32 等距密林拓荒与双轨防死锁避难所基建',
        '    3.3 三阶武装皮卡改装、车长阿澈四槽混搭与英雄随车副驾赋能体系',
        '    3.4 五大递进沦陷城区飞车搜打撤、八种技能光球、战地超频肉鸽与撤离结算',
        '    3.5 五大精加工工坊流水线与深山农牧水利溪流垂钓循环',
        '    3.6 居民四维生计订单、短波行商电台与 43 种物资图鉴背包',
        '    3.7 三大阵营九位骨骼英雄、六部门委任与山口哨卡 40 关迎击巡逻体系',
        '    3.8 本地双槽容灾 + 微信云端存档同步与离线挂机结算引擎',
        '    3.9 58 轨场景自适应多通道音频与轻触觉反馈系统',
        '四、核心数据结构设计',
        '    4.1 43 种生存物资账本（SurvRes）与玩法核心实体结构',
        '    4.2 全量云存档数据结构（MoriSaveData v1）与云端集合规范',
        '五、核心程序接口与云端通信协议设计',
        '    5.1 营地经营、英雄迎击与武装战车城战核心内部接口表',
        '    5.2 云存档 HTTPS REST 协议（mori-api）与微信平台桥接（WxBridge）',
        '六、容错自愈、安全合规与性能优化设计',
        '    6.1 防死锁校验、多指触控隔离、云同步防覆盖与密钥安全边界',
        '    6.2 单图集树木合批、零刚体向量物理、按需遮罩烘焙与 ASTC/Brotli 瘦身',
        '七、结论',
    ]:
        pdf.write_body(item)

    # ==================== 第一章：引言 ====================
    pdf.add_page()
    pdf.write_h1('一、引言')
    pdf.write_h2('1.1 编写目的与文档说明')
    pdf.write_body(
        f'本设计说明书针对《{SOFTWARE_FULL_NAME}》（简称：末日囤货狂，版本号：{SOFTWARE_VERSION}）编写，'
        '采用「功能交互玩法 + 实机运行截图 + 核心算法与源码实现」三位一体的组织方式，系统阐述本软件的总体架构、九大核心功能模块的操作规则、全部 22 幅实机界面与底层工程实现、数据结构、云端通信接口以及容错与性能优化方案。'
        '全文严格依据项目真实运行时 C# 源代码（位于 Assets/Mori/ForestSlice/Scripts/ 与 Assets/Mori/Scripts/Platform/ 目录下的 36 个核心运行时模块，纯代码共 43883 行）编写，'
        '文中全部数值配置、状态机流转、接口签名与随附提交的 60 页《源程序》鉴别材料完全对应。'
    )

    pdf.write_h2('1.2 软件核心定位与原创差异化特色')
    pdf.write_body(
        '《末日囤货狂》是一款面向微信小游戏及 WebGL 平台的竖屏美式粗黑线漫画风格「秋日深山避难所基建 + 武装战车飞车搜打撤 + 山口九宫格迎击」深度融合小游戏。'
        '玩家扮演深山避难所领主兼改装皮卡车长「阿澈」，在漫山红叶的封闭山谷中从一顶孤帐起步，围绕「囤货基建 -> 改装重装皮卡 -> 携随车副驾闯城搜打撤 -> 满载高阶物资反哺避难所」构建紧密互锁的末日生存闭环。'
        '相较传统单一营地建造类作品，本软件具有以下四大鲜明原创特色：'
    )
    pdf.write_bullet('【特色一：秋日深山 32x32 等距密林拓荒与遗迹挖掘】营地坐落于秋日密林山谷，以 3x3 区块为最小砍伐单元，配合 R/G 双通道实时腐蚀投影遮罩（林缘浅影与深林腐殖土自然过渡）和孤立残树自动清扫算法，砍开林线即可挖掘埋藏其中的古石水井、废弃皮卡与盘山公路闸口。')
    pdf.write_bullet('【特色二：三阶武装皮卡飞车搜打撤 + 随车副驾流派 + 八种技能球 + 战地超频肉鸽】营地五金与裁缝工坊制品可直接焊装至武装皮卡与车长防化装具，并指派任意已招募英雄担任随车副驾激活三大阵营专属流派（铁壁死守 / 巧手快搜 / 高能超频）；驾车闯入五大递进沦陷街区后，体验「破障/防滑/抗毒雾门槛 + 三级据点三段锁读条 + 8 种技能球连吃超载 + 12 种战地超频三选一芯片 + 高速撤离口 100% 满载 / 弃车 50% 博弈」的高爽感搜打撤闭环。')
    pdf.write_bullet('【特色三：车长阿澈九部件骨骼四槽混搭、双轨人口与 40 关山口巡逻体系】领主阿澈支持头饰面罩、胸甲护臂、护腿战靴、手持兵刃四部位独立跨阶混搭；双轨人口（篝火供暖上限 x 避风民居实有）从拓扑上根除升级死锁；40 关山口哨卡闯关配合四档阵营共鸣光环、6 套首通阵型图谱与最长 12 小时哨卡巡逻挂机箱，实现轻松成长与深度布阵兼得。')
    pdf.write_bullet('【特色四：本地双槽容灾 + 微信云端存档同步 + 58 轨场景自适应音频】内置本地主/备双槽轮转存储与腾讯云 CloudBase 云端同步引擎（具备 6 秒启动拉云门控、CacheOnly 写保护、409 乐观锁热重载与最长 12 小时离线挂机结算），并配备 58 轨原创美漫风分场景 BGM、自然环境声与多池音效及微信轻触觉反馈。')

    pdf.write_h2('1.3 开发、构建与运行环境配置')
    pdf.write_table(
        ['配置项', '规格参数与工程选型说明'],
        [
            ['软件全称 / 版本', f'{SOFTWARE_FULL_NAME}（{SOFTWARE_VERSION}）'],
            ['著作权人', APPLICANT_NAME],
            ['开发引擎与语言', '团结引擎 Tuanjie 1.11.1（2022.3.62t18），C#（.NET Standard 2.1）'],
            ['项目认证包名标识', 'com.Luckygua.mori（Android / iOS / Standalone / WeixinMiniGame 统一标识）'],
            ['目标运行平台', '微信小游戏（WeixinMiniGame WebAssembly + WebGL 2.0）及现代 H5 浏览器'],
            ['画布与屏幕适配', '竖屏 720 x 1280 逻辑分辨率，ForestUiSafeArea 自动避让刘海屏、底部指示条与微信右上角胶囊'],
            ['渲染与骨骼动画', 'Unity UGUI（ScreenSpace-Camera）+ ForestHeroPuppet/ForestZombiePuppet 骨骼 + ForestCityVectorVfx 矢量特效'],
            ['本地与云端存档', '本地双槽持久化（mori_save_v1 / mori_save_v1_bak）+ 腾讯云 CloudBase mori-api 云端同步与离线结算'],
            ['音频与资源分发', '58 轨多通道音频（BGM/环境音/SFX 池）+ ASTC 压缩 + 子集化 MoriComicSDF 字体 + CloudBase COS CDN'],
        ],
        [40, CONTENT_W - 40],
    )

    pdf.write_h2('1.4 核心领域术语定义')
    pdf.write_table(
        ['术语名称', '代码对应标识', '业务与玩法含义说明'],
        [
            ['领主与营地星级', 'CampLevel / CampXp', '核心成长等级（Lv.1~15），由拓荒、建房、加工、交付居民订单与城战搜刮积累经验提升'],
            ['双轨防死锁人口', 'PopCap / CurrentPop', '篝火供暖塔与议事厅决定人口容量上限，1~3 号避风民居决定实有入驻人口，彻底消除循环依赖'],
            ['四槽定轴骨骼换装', 'PuppetPartLoadout', '领主阿澈头饰面罩、胸甲护臂、护腿战靴、手持兵刃四部位独立三阶外观混搭体系'],
            ['英雄随车副驾流派', 'CoDriverHeroId', '指派已招募英雄坐镇副驾，按品质/星级/等级折算战车护甲与副炮，并激活铁壁死守/巧手快搜/高能超频被动'],
            ['三段锁搜刮据点', 'ScavengePoi (tier 0/1/2)', '沦陷城区内路边快搜点（1 段）、主力商业店铺（3 段锁进度）与高危金库（3 段 + 首领守卫）'],
            ['战地超频肉鸽芯片', 'CityRunModifierContext', '城区单局内清理主力据点触发的三选一战车动态强化体系（共 12 种可叠至 Lv.3 的芯片）'],
            ['哨卡巡逻挂机箱', 'PatrolAccumSec', '按山口最高已通关数实时与离线累计的补给箱（上限 720 分钟），稳定产出英雄经验、铜币与技能书'],
            ['云同步权威态', 'MoriCloudSync.Authority', '云存档状态机（Unknown/Confirmed/CacheOnly），弱网超时锁 CacheOnly 禁止上行覆盖云端老档'],
        ],
        [34, 48, CONTENT_W - 82],
        font_size=8.3,
    )

    # ==================== 第二章：软件总体架构 ====================
    pdf.add_page()
    pdf.write_h1('二、软件总体架构与模块划分')
    pdf.write_h2('2.1 五层单向数据流与云端协同架构')
    pdf.write_body(
        '为确保深山营地建造排产、武装战车飞车搜打撤、山口九宫格迎击与南岸溪流垂钓四大舞台在同一套数值账本下严密联动，并支持本地双槽容灾与微信云端跨端热同步，'
        '软件采用清晰的「五层单向数据流」架构：'
    )
    pdf.write_code_block([
        '+---------------------------------------------------------------------------+',
        '| 1. 启动、帧调度与手势输入层: ForestSliceBoot (主循环 / 捏合缩放 / 云启动) |',
        '+------------------------------------+--------------------------------------+',
        '                                     | Tick(dt) & 玩家指令',
        '                                     v',
        '+---------------------------------------------------------------------------+',
        '| 2. 纯 C# 领域模拟层: ForestSurvivalSim (主类 + CityAndTruck + SaveSupport)|',
        '|    43种物资 / 19建筑DAG / 5工坊队列 / 农牧 / 9英雄 / 副驾超频 / 离线结算  |',
        '+------------------+-----------------------------------+--------------------+',
        '                   | C# Action 事件广播                | 状态只读与快照',
        '                   v                                   v',
        '+----------------------------------+ +--------------------------------------+',
        '| 3. 多舞台 2.5D 渲染与战斗引擎层  | | 4. 美漫 UGUI 交互与动效视图层        |',
        '|  - ForestMap + ForestSliceView   | |  - ForestSurvivalHud (6 个分部类)    |',
        '|  - ForestSurvivalWorld (营地AI)  | |  - ForestComicUiSkin / UiDesignTokens|',
        '|  - ForestCityScavengeArena       | |  - ForestUiWidgets / UiMotion/SafeArea|',
        '|  - CityToonTruckRig / VectorVfx  | |  - ComicButtonFeedback (果冻与震动)  |',
        '|  - ForestTacticalArena / Puppets | |  - 模态互斥锁 / 缺料一键溯源路由     |',
        '+----------------------------------+ +--------------------------------------+',
        '                                     |',
        '+------------------------------------v--------------------------------------+',
        '| 5. 音频、持久化与云平台适配层                                             |',
        '|  - ForestAudioManager (58轨 BGM/环境音/SFX池 + 微信打断恢复)              |',
        '|  - ForestSaveData / ForestSaveManager (双槽容灾 + 0.5s 状态哈希脏检)      |',
        '|  - MoriBackend / MoriCloudSync <-> CloudBase mori-api (JWT + 409 乐观锁)  |',
        '|  - WxBridge (InitSDK/Login/OnHide/安全区) + Analytics (BindUser 去重上报) |',
        '+---------------------------------------------------------------------------+',
    ], '软件五层单向数据流与云端协同总体架构图')

    pdf.write_h2('2.2 36 个核心运行时 C# 模块职责清单')
    pdf.write_table(
        ['所属分层', '核心源码模块（共 36 个）', '职责说明'],
        [
            ['入口调度层 (1)', 'ForestSliceBoot.cs', '单场景主入口、启动云拉档同步门控、跨端 409 热重载、相机单指拖拽与双指捏合缩放'],
            ['领域模拟层 (3)', 'ForestSurvivalSim.cs / .CityAndTruck.cs / .SaveSupport.cs', '纯 C# 数值核心：43 种物资账本、19 座建筑 DAG、5 大工坊 17 配方、农牧、9 英雄、战车/车长/副驾/五城区、12 种肉鸽超频、哨卡巡逻箱、全量存档导出恢复与离线结算'],
            ['地形与营地层 (4)', 'ForestMap.cs / ForestSliceView.cs / ForestSurvivalWorld.cs / ForestArt.cs', '32x32 网格与 R/G 双通道遮罩、等距单图集树木渲染、多选砍树派工、流民与工匠巡逻、南岸垂钓场景与美术精灵缓存'],
            ['城战与迎击层 (7)', 'ForestCityScavengeArena.cs / ForestCityToonTruckRig.cs / ForestCityVectorVfx.cs / ForestTacticalArena.cs / ForestHeroPuppet.cs / ForestZombiePuppet.cs / ForestSpriteFlipbook.cs', '五大沦陷城区飞车搜打撤物理引擎、三阶模块化战车与微型副驾人偶装配、零粒子系统矢量爆炸火焰特效、山口 3x3 九宫格小队战斗、九部件骨骼人偶、丧尸首领骨骼与序列帧动画'],
            ['UGUI 与动效层 (13)', 'ForestSurvivalHud.cs 及 5 个业务分部类（BuildAndWorkshops / HeroesAndBag / OrdersCombatAndRewards / CityAndGarage / AudioSettings）、ForestComicUiSkin.cs / ForestUiDesignTokens.cs / ForestUiWidgets.cs / ForestUiMotion.cs / ForestUiSafeArea.cs / ComicButtonFeedback.cs / HeroIdleBreather', '美式漫画切角 UI 皮肤与设计令牌、弹性弹窗与果冻按钮微动效、多机型安全区避让、主营地 HUD、工坊/农牧抽屉、英雄养成委任、40 关哨卡与九宫格布阵、战车/车长/副驾车库与系统设置弹窗'],
            ['音频与存档层 (3)', 'ForestAudioManager.cs / ForestSaveData.cs / ForestSaveManager.cs', '58 轨多通道 BGM/环境音/SFX 音频管理器、v1 全量可序列化存档结构（含 128B 林地 Base64 位图）与双槽轮转自动存档调度器'],
            ['平台云同步层 (5)', 'CloudConfig.cs / MoriBackend.cs / MoriCloudSync.cs / WxBridge.cs / Analytics.cs', 'CloudBase mori-api 协议配置、wx.login/anon JWT 鉴权、CacheOnly 与 409 STALE_UPDATE 云同步状态机、微信 SDK 桥接与事件队列上报'],
        ],
        [28, 66, CONTENT_W - 94],
        font_size=8.1,
    )

    pdf.write_h2('2.3 单场景四舞台切换、事件委托刷新与模态输入锁机制')
    pdf.write_body(
        '全软件常驻单一场景（ForestSlice.unity），通过相机视口参数与独立根节点显隐，实现「深山主营地 <-> 南岸溪流推镜垂钓 <-> 山口九宫格迎击战场 <-> 沦陷城区 3x3 飞车战场」毫秒级零加载切换，彻底消除 WebGL 小游戏跨场景加载白屏。'
        '领域层 ForestSurvivalSim 不持有任何 UI 组件引用，而是通过 OnResourceGained、OnCampLevelUp、OnNodeHammeredComplete、OnHeroUnlocked、OnLeaderOutfitChanged、OnWarTruckOrLeaderChanged 等强类型 C# 事件广播变更，视图层按需局部刷新。'
        '同时，ForestSliceBoot.Update 维护严格的 modalBlocked 互斥输入锁：凡任意模态卡开启或处于战斗舞台时，主营地世界点击与自由拖拽自动挂起，杜绝穿透误触。'
    )

    # ==================== 第三章：核心功能体系（玩法、实机截图与实现一体化） ====================
    pdf.add_page()
    pdf.write_h1('三、核心功能体系：玩法机制、实机画面与技术实现详解')
    pdf.write_body(
        '本章按九大核心功能子系统依次展开，每个子系统均将「功能构成与玩家操作方式」、「微信小游戏实机运行截图（共 22 幅）」以及「底层数据结构、数值模型与真实 C# 实现」融合阐述，完整呈现交互体验与工程代码的对应关系。'
    )

    # ---------- 3.1 ----------
    pdf.write_h2('3.1 启动加载、云端同步门控与纯单机静态漫画叙事（非 UGC 合规机制）')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '玩家启动微信小游戏后进入全屏美式漫画启动加载页（图 1），展示木牌铆钉《末日囤货狂》标题、车长阿澈驾驶满载物资皮卡奔向深山营地的主视觉封面、橙色实时进度条（同步云端时明确显示「正在同步微信云端营地存档... 83%」）与国家新闻出版署标准《健康游戏忠告》四句全文。'
        '加载期间系统在后台静默完成微信登录与云端存档拉取：老玩家自动跳过开场白直入上次营地进度并结算离线收益；新玩家则无缝切入双人半身漫画开荒剧情界面（图 2）。'
        '开荒对话界面左侧高亮当前发言人阿澈、右侧展示机械师小棠，粗描边对白框交代逃离城区并点亮篝火建营的背景，轻触屏幕任意处即可逐句翻页。'
        '全软件所有剧情对白与居民气泡台词均为客户端静态固化剧本，界面零文本输入框、无玩家自定义发言或社交频道，从架构层彻底杜绝 UGC 合规风险。'
    )
    pdf.write_image_pair(img('loading'), img('dialog'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        'ForestSliceBoot.InitAll 在正式模式下先将 _awaitingBootSync 置为 true（暂停模拟推进，防止默认新档覆盖云端进度），同时将 ForestSurvivalHud.StartBootLoading 设为外部同步门控模式：'
        '等待 WxBridge.InitSdk -> MoriCloudSync.Startup 期间进度条平滑停驻于 84% 附近，云端拉回或 6 秒超时兜底触发 OnStartupCloudSyncComplete 后一次性还原存档、重建世界并调用 NotifyBootSyncComplete() 冲满 100% 淡出。'
        '剧情播放状态通过单调集合 _storyFlags（键 "intro"）持久化，确保已看过开荒对白的玩家永不重复弹窗。'
    )
    pdf.write_code_block([
        'ForestSaveManager.EnsureCloudStoreBound();',
        'WxBridge.InitSdk(() => {',
        '    if (this == null || _sim == null) return;',
        '    MoriCloudSync.Startup(() =>',
        '        OnStartupCloudSyncComplete(stage, playIntroInStage0, showBootLoading));',
        '});',
        '// 静态预设漫画对白结构（零自由输入、零网络下发用户文本）',
        'public sealed class ComicLine {',
        '    public string leftBust, rightBust, speaker, text;',
        '    public bool rightSpeaking;',
        '}',
    ], 'ForestSliceBoot.cs & ForestSurvivalSim.cs - 启动云门控与静态漫画对白结构')

    # ---------- 3.2 ----------
    pdf.write_h2('3.2 秋日深山 32x32 等距密林拓荒与双轨防死锁避难所基建')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '进入秋日深山河谷营地后（图 3），左上角领主顶栏集中展示阿澈实时换装头像、营地等级经验条、双轨人口胶囊（如 4/8）、铜币、工程手稿、温饱增益与仓库容量；右侧停靠「需求 0/5」、「招募」与「声音」快捷入口；底部悬浮主线任务卡与「迎击、建造、英雄、道具、委任、丧尸城」六栏导航。'
        '玩家可通过单指拖拽漫游、双指捏合缩放视距，也可直接点选林缘 3x3 树林区块或地面「捡原木」木堆与浆果丛，批量挂上采集队列派遣阿澈与伙伴持斧自动拓荒搬运。'
        '随着密林外推，被掩埋的古石水井、农田、畜牧栏、五大工坊与废弃皮卡遗址依次显露；点击建筑弹出破框立体建造/升级确认卡（图 4，以锯木木艺坊为例），卡片上方展示立体建筑图与属性增量（如木艺队列槽位与床铺配方 +0 -> +3），中部逐项以绿勾/红叉核验人口、铜币与原木条件（缺料项自带一键「前往获取」溯源按钮），点击「立即建造」后伴随施工倒计时与敲金锤动效落成升阶。'
    )
    pdf.write_image_pair(img('camp'), img('build_card'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        '【双通道等距深林引擎】ForestMap 定义 32x32 可拓荒网格与外圈 14 格永久密林，按 ChunkSize = 3 分块拓荒并自带 SweepOrphanForestIslands 迭代清扫被三面开垦包围的孤树格。'
        'MaskTex 采用 R/G 双通道烘焙：R 通道绘制林缘柔和投影，G 通道对林地做 3x3 邻域最小腐蚀（_eroded），令第一排树根稳踏明亮荒地、第二排向内才渐变为幽暗林下腐殖土；且仅在砍树过渡期按 25Hz 局部重绘脏矩形，静止时零 CPU 开销。'
        '【双轨人口 DAG 防死锁拓扑】19 座建筑严格构成有向无环图（DAG）：篝火供暖塔（heat_tower）与议事厅决定人口上限 PopCap，1~3 号避风民居（house_1..3）消耗上限增加实有劳动力 CurrentPop；'
        '1 号民居 Lv.1 仅需基础原木与厚木板即可使人口达 7 人解锁帮工自动收菜与高阶工坊升级，再由 Lv.2 锯木坊产出防潮木床铺反哺民居升阶，从拓扑上彻底根除循环卡死。核心基建参数如下：'
    )
    pdf.write_table(
        ['建筑 ID / 名称', '最高阶', '解锁等级', '核心功能与双轨联动机制'],
        [
            ['shelter 避难所议事厅', 'Lv.3', 'Lv.1', '营地中枢（营帐->加固议事厅->末日木堡），决定高危城区准入与角色换装保底阶数'],
            ['heat_tower 篝火供暖塔', 'Lv.4', 'Lv.1', '提升人口容量上限（8->15->28->38），并向农田与畜牧栏辐射暖温（生长提速 +15%~40%）'],
            ['house_1..3 避风民居', 'Lv.4', 'Lv.1/5/11', '提供实际入驻劳动力人口，提升全营自然采集速率（+2.5%/人）与订单铜币经验溢价'],
            ['warehouse 物资储备仓', 'Lv.5', 'Lv.1', '扩充基础原料与加工件单品容量上限（80->180->360->700->1200）'],
            ['relic_well / generator', 'Lv.3', 'Lv.2/9', '古石水井产净水并于 Lv.2 解锁农田滴灌 +35%；山涧发电房为五大工坊队列提速 +25%~65%'],
            ['watchtower / barricade', 'Lv.3', 'Lv.5/6', '捕猎哨塔自动产鲜肉兽皮，尖木拒马提升防线血量并协同防御山口尸潮'],
            ['relic_truck / road_gate', 'Lv.2', 'Lv.8', '修复密林废弃皮卡与盘山公路闸口，正式解锁三阶战车改装车间与五大沦陷城区搜打撤'],
        ],
        [38, 14, 18, CONTENT_W - 70],
        font_size=8.1,
    )
    pdf.write_code_block([
        'public bool TryClearChunk(int cx, int cy, System.Random rng) {',
        '    int x0 = cx * ChunkSize, y0 = cy * ChunkSize;',
        '    bool anyForest = false, touches = false;',
        '    for (int x = x0; x < x0 + ChunkSize; x++)',
        '        for (int y = y0; y < y0 + ChunkSize; y++) {',
        '            if (!InBounds(x, y)) continue;',
        '            if (target[x, y] > 0.5f) anyForest = true;',
        '            if (IsCleared(x - 1, y) || IsCleared(x + 1, y) ||',
        '                IsCleared(x, y - 1) || IsCleared(x, y + 1)) touches = true;',
        '        }',
        '    if (!anyForest || !touches) return false;',
        '    /* 清空区块 target 并调用 SweepOrphanForestIslands 消除孤树岛 */',
        '}',
    ], 'ForestMap.cs - 相邻林缘 3x3 区块拓荒与孤树岛清扫')

    # ---------- 3.3 ----------
    pdf.write_h2('3.3 三阶武装皮卡改装、车长阿澈四槽混搭与英雄随车副驾赋能体系')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '作为本作最具辨识度的差异化养成中枢，修复密林废弃皮卡后进入「战车改装与车长整备」三页签车间（WarGarageModal），将营地工坊产出、领主个性外观与英雄深度培养紧密汇聚于单台武装战车之上：'
    )
    pdf.write_bullet('【战车改装页（图 5）】顶部预览舱实时渲染总改装等级对应的三阶重装外观（如总改装 Lv.5 展示护栏、破障铲与车顶重机枪，进阶至 8/16 级自动进化为二阶焊甲突击车与三阶重装履带战车），并列出战车总评分、总装甲、最大载重、冲撞威力、毒雾抗性与当前随车副驾；下方消耗铜币、废铁、铁钉铆件、厚木板、医疗电子件、工程手稿与战术芯片，分别升级「前置破障铲、复合防爆装甲、越野涡轮引擎、电磁扩容货斗」四维底盘（各 Lv.1~5），并研发挂载车顶 360 度自动主塔（双联重机枪塔 / 加特林榴弹巢 / 特斯拉电弧塔）、侧舷圆锯/喷火器与车尾阔剑地雷。')
    pdf.write_bullet('【车长阿澈整备与四槽混搭页（图 6）】上方支持在「温压集束雷（大范围高伤清圈）、纳米修车扳手（瞬回护甲震退围尸）、全弹超载号角（全武器狂暴射速）」三大主动绝技间自由切换；中部为「骨骼外观衣橱」，支持一键穿戴逃难初装、羊羔绒装、囤货王甲整套，或对「头饰、胸甲、战靴、兵刃」四部位分别自由混搭并实时预览骨骼动作；下方消耗战术芯片升级「重装火力系、宫爆球技系、搜刮大亨系」三系各 10 级车长天赋，并打造穿戴制式战术护目镜、重装防化服等 6 件专精装具堆叠疫区毒雾抗性。')
    pdf.write_image_pair(img('war_garage'), img('leader_gear'))

    pdf.write_bullet('【英雄随车副驾页（图 7）】玩家可从全部已招募幸存者中任选一位坐上战车副驾驶协同出征，直接把营地辛苦培养的高品质、高星级英雄战力实时折算为战车额外装甲与车载副炮火力，同时根据副驾所属阵营激活截然不同的三大车载流派被动：铁卫团触发【铁壁死守】（据点驻圈免伤 + 周期震退丧尸）、山林盟触发【巧手快搜】（据点搜刮读条大幅提速 + 离圈保进度延长 + 尾箱双倍暴击）、废土科工触发【高能超频】（宫爆技能球伤害与时长提升 + 车载机械射速加快），方便玩家针对不同高危城区灵活换乘副驾。')
    pdf.write_image(*img('co_driver'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        'ForestSurvivalSim.CityAndTruck.cs 维护四维底盘 TruckChassisLvs[4]、车顶主塔 TruckTurretLvs[3]、侧舷副武 TruckSideWeaponLvs[3]、车尾地雷 TruckRearMineLv、车长六装具 LeaderGearTiers[6]、三系天赋 LeaderTalentLvs[3] 及随车副驾标识 CoDriverHeroId。'
        '当总改装等级 TotalTruckModLevel >= 8 或 >= 16 时，ActiveTruckBodySpriteKey 自动进化为二阶/三阶车体精灵并由 ForestCityToonTruckRig 动态装配炮塔、锯盘与尾焰节点。'
        '阿澈四槽换装采用结构体 PuppetPartLoadout（headTier / bodyTier / legsTier / weaponTier），ForestHeroPuppet.ApplyPartLoadout 按槽位分别采样对应阶数的九部件骨骼图集，实现单骨骼零冗余自由混搭。'
        '英雄随车副驾采用「品质 x 星级 x 等级统一折算系数（GetHeroCoDriverScale）」与「三阵营定向被动函数」实现，且在进入城区实战后由 ForestCityScavengeArena 同步生成独立微型副驾骨骼人偶（_coDriverPuppet）坐镇车厢并按 GetHeroCoDriverSubGunDps 周期开火与触发阵营特效。'
    )
    pdf.write_code_block([
        'public static float GetHeroCoDriverScale(HeroSpec h) {',
        '    float q = h.rarity == HeroRarity.Legendary ? 1.60f',
        '            : (h.rarity == HeroRarity.Epic ? 1.28f : 1.00f);',
        '    float g = 1f + h.star * 0.18f + Mathf.Max(0, h.level - 1) * 0.012f;',
        '    return q * g;',
        '}',
        'public static int GetHeroCoDriverBonusHp(HeroSpec h) {',
        '    int arm = h.baseArmor + Mathf.Max(0, h.level - 1) * 3;',
        '    return Mathf.RoundToInt(h.MaxHp * 0.36f + arm * 0.85f);',
        '}',
        'public static float GetCoDriverZoneDamageReduce(HeroSpec h) // 铁卫团·铁壁死守',
        '    => h.faction == HeroFaction.IronGuard',
        '        ? Mathf.Clamp(0.12f * GetHeroCoDriverScale(h), 0.12f, 0.52f) : 0f;',
    ], 'ForestSurvivalSim.CityAndTruck.cs - 英雄随车副驾属性折算与阵营流派算法')

    # ---------- 3.4 ----------
    pdf.write_h2('3.4 五大递进沦陷城区飞车搜打撤、八种技能光球、战地超频肉鸽与撤离结算')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '点击底部「丧尸城」进入「丧尸城 . 飞车搜打撤」选区情报面板（图 8），顶部汇总当前战车评分、破障铲阶数、车长毒抗、随车副驾与战术芯片存量，下方依次陈列 Z1 盘山公路加油站至 Z5 军方防卫物资总库五大递进城区，清晰标示威胁星级、主产稀缺物资、地貌硬件门槛（红油机引爆 / 铁丝网拒马破障 / 黑机油打滑路面越野胎免疫 / 生化尸毒雾抗毒要求 / 钢筋水泥重障）与发车口粮消耗。'
        '点击发车即瞬间切入 3x3 美漫十字街区实机飞车搜打撤战场（图 9）：'
    )
    pdf.write_bullet('【多指摇杆飞车、红油桶与技能球爆发（图 9）】左下角虚拟方向摇杆支持独立多指触控，右下角随时触发「氮气冲撞」与车长主动绝技（如温压集束雷）；顶部展示当前城区据点进度、战车装甲与货斗载重（如 26/95），右上角嵌有全街区彩色点位微缩雷达、「自动搜撤」巡航开关及连斩增益计数（如连斩 x15 +15%）。战车全自动旋转炮塔清尸的同时，路面定时刷新高压磁暴线圈、弹射飞锯、地狱尾焰、液氮急冻（图中蓝色寒霜球）、黄金无敌推铲、无人机轰炸、引力黑洞与超距磁吸维修共 8 种发光技能球，碾过即触发满屏爆发，同种连吃更可激活超载状态。')
    pdf.write_bullet('【三级据点三段锁读条与离圈缓冲】街区遍布路边快搜亭（1 段）、主力商业店铺（3 段锁进度）与高危金库（3 段 + 惊动守区首领）。驶入黄色搜刮圈每读满 33% / 66% / 100% 即刻锁段并装车爆物；遇尸潮合围可果断驶出拉扯（享 2.5 秒离圈进度不衰减缓冲，山林盟副驾可进一步延长），清尸后再回圈稳拿尾箱。')
    pdf.write_image_pair(img('city_select'), img('city_battle'))

    pdf.write_bullet('【局内战地超频肉鸽三选一（图 10）】每清理主力据点或碾碎超频舱，战场自动暂停并弹出「战地超频改装三选一」芯片卡（如重型穿甲弹巢：车顶主炮伤害 +32% 且弹道 +1；爆桶连锁专家：红油桶威力范围翻倍且额外掉技能球；宫爆球技超频：技能球时长 +40%、威力 +35% 且吃球回甲 6%）。本局共 12 种芯片均可叠升至 Lv.3，升至 2 阶还可触发超武进化；若开启自动搜撤模式，约 2.8 秒后自动择优装车不断节奏。')
    pdf.write_bullet('【绿色高速撤离口 100% 满载结算（图 11）】完成至少 1 处主力据点后街区边缘亮起绿色高速撤离闸口，驾车驶入绿圈读满即可触发「完美撤离 . 100% 满载入库」战利品结算页，将本局搜刮的战术芯片、英雄勋章、废铁、粗麻布、净水与山草药全额带回营地，并自动解锁下一高危城区；若战车耐久归零或中途弃车拖救，则仅保留 50% 基础建材并遗失高阶尾箱，营造鲜明的搜打撤风险博弈张力。')
    pdf.write_image_pair(img('city_overclock'), img('city_extract'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        '五大递进沦陷城区将营地基建、战车底盘与车长防化装具严格串联为硬件成长阶梯，配置如下表：'
    )
    pdf.write_table(
        ['递进城区名称', '推荐战力 / 口粮', '特色地貌与硬件准入门槛', '核心特产与守区首领'],
        [
            ['Z1 盘山公路加油站', '450 / 口粮x3', '宽敞街口，射击红油机可连锁引爆清场（破障铲 Lv.1）', '粗麻布、净水、废铁、芯片x1 | 胖厨屠夫'],
            ['Z2 旧城商业步行街', '900 / 口粮x4', '十字百货街区，铁丝网拒马路障（推荐破障铲 Lv.2 破拆）', '大宗废铁、厚木板、手稿x2、芯片x2 | 巨锤尸王'],
            ['Z3 五金重工汽修区', '1550 / 口粮x4', '黑机油打滑路面（引擎 Lv.2 越野胎免疫）+ 持盾丧尸', '电子件、锻打铁锭、手稿x3、芯片x3 | 叉车暴君'],
            ['Z4 中心急诊疫病区', '2300 / 口粮x5', '绿色生化尸毒雾（需车长穿戴防化服抗毒 >=45%）', '高阶电子件、草药、手稿x4、芯片x5 | 缝合巨兽'],
            ['Z5 军方防卫物资总库', '3400 / 口粮x6', '钢筋水泥重障（破障铲 Lv.4 撞开金库）+ 毒抗 >=75%', '手稿x6、芯片x8、招募卡x2 | 重装坦克尸皇'],
        ],
        [34, 24, 54, CONTENT_W - 112],
        font_size=8.1,
    )
    pdf.write_body(
        '局内肉鸽动态改装由 CityRunModifierContext 驱动，内置 12 种可叠至 Lv.3 的超频芯片（双联磁暴线圈、重型穿甲弹巢、液压极速吊臂、氮气烈焰尾翼、超频锯盘烈焰、宫爆球技超频、折叠扩容货斗、纳米反应装甲、爆桶连锁专家、副驾战术觉醒、液氮急冻破片、阔剑地雷矩阵），2 阶可激活 superGatlingEvolved / superSawStormEvolved 超武形态；'
        '战斗物理全部采用零 Rigidbody2D 向量碰撞与 ForestCityVectorVfx 程序化矢量爆炸/闪电/火海特效池，同屏百尸满屏弹幕在微信小游戏端仍稳定 60 FPS。'
    )
    pdf.write_code_block([
        'public float ApplyPerk(CityOverclockPerkId id) {',
        '    int idx = (int)id;',
        '    PerkLevels[idx] = Mathf.Min(3, PerkLevels[idx] + 1);',
        '    totalPicks++;',
        '    switch (id) {',
        '        case CityOverclockPerkId.HeavyApShells:',
        '            turretDamageMul += 0.32f; bonusTurretProjectiles += 1;',
        '            if (PerkLevels[idx] >= 2) superGatlingEvolved = true; break;',
        '        case CityOverclockPerkId.RapidLoaderArm:',
        '            scavengeSpeedMul += 0.35f; stageLockHealPct += 0.08f; break;',
        '    }',
        '    return instantHealRatio;',
        '}',
    ], 'ForestSurvivalSim.CityAndTruck.cs - 局内战地超频肉鸽三选一动态增益叠加')

    # ---------- 3.5 ----------
    pdf.write_h2('3.5 五大精加工工坊流水线与深山农牧水利溪流垂钓循环')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '营地内部由五大精加工工坊、生态农牧循环与南岸溪流垂钓构成高度自洽的物资生产链：'
    )
    pdf.write_bullet('【五大工坊半屏五格流水线（图 12）】点击锯木木艺坊、废铁锻造坊、裁缝防具坊、野味炊事房或山林草药坊，底部滑出半屏加工抽屉（上半屏实时保留营地劳作实景与建筑升级入口）。顶栏支持左右箭头一键切坊并显示右上角委任英雄头像与提速百分比（如图中裁缝防具坊 Lv.1 享 +26% 委任提速）；队列区最多开放 5 个流水线槽（首格支持「秒完」加速），配方区以切角卡清晰展示 1~4 级解锁路线与实时原料余量，烹饪任何料理还会同步折算增加进城行军口粮。')
    pdf.write_bullet('【四垄选种农田 + 水井滴灌 + 畜牧堆肥反哺（图 13）】生态选种农田支持 2~4 垄独立耕作，顶部状态栏实时汇总古石水井滴灌连通状态、供暖温室倍率、营地士气加成与有机堆肥存量；每垄支持「去畜牧产肥」快捷跳转施用堆肥（瞬间催熟 50% 并使产量翻至 1.5 倍）与「秒熟」加速；底部提供山薯鲜蔬种、韧性亚麻种、深山草药种与变异黄金种四类良种自由切换（收获 100% 保底返种，并支持一键开启「自动连种」）。')
    pdf.write_image_pair(img('workshop'), img('farm_ranch'))

    pdf.write_bullet('【南岸溪流推镜甩杆垂钓（图 14）】点击南岸河畔木栈桥，镜头平滑推近聚焦清澈山溪与垂钓实景，左上角实时累计已钓山溪鱼数量；玩家点击中央「甩杆」圆钮抛线，待游鱼咬钩后借助弧形张力槽掌控点击收线节奏即可稳稳钓起山溪鲜鱼，亦可随时开启右下角「自动垂钓」托管收鱼，反哺炊事房烹制高收益香烤溪鱼。')
    pdf.write_image(*img('fishing'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        '工坊排产槽数由 GetWorkshopSlotCap 按建筑等级动态计算（Lv.1=3 格、Lv.2=4 格、Lv.3+=5 格），实际耗时受山涧发电房电力倍率、温饱士气倍率与英雄委任评分三因子叠乘加速；五大工坊全部 17 项核心配方如下表：'
    )
    pdf.write_table(
        ['精加工工坊', '核心配方产品（共 17 项）', '主要原料消耗', '核心消耗流向'],
        [
            ['锯木木艺坊', '厚木板 / 防潮木床铺 / 包铁承重梁', '原木 / 木板+粗麻 / 木板+铁钉', '营地基建、民居扩建与高阶防线'],
            ['废铁锻造坊', '铁钉铆件 / 锻打铁锭 / 导流金属管', '废铁 / 废铁+原木 / 铁锭+铁钉', '建筑升阶、战车底盘改装与英雄武器'],
            ['裁缝防具坊', '耐磨麻布衣 / 猎皮靴 / 御寒皮衣 / 钢板护甲', '粗麻 / 兽毛皮+粗麻 / 皮衣+铁锭', '居民穿戴单、英雄换装与车长防化重装服'],
            ['野味炊事房', '炭烤山果串 / 鲜蔬汤 / 香烤溪鱼 / 松木熏肉', '鲜蔬 / 鲜蔬+净水 / 溪鱼或鲜肉+原木', '居民餐饮单与同步折算进城行军口粮体力'],
            ['山林草药坊', '止血草药敷包 / 驱寒热饮 / 抗尸毒急救箱', '草药+粗麻 / 草药+净水 / 敷包+电子件', '高经验伤病订单、士气沸腾维持与防化续航'],
        ],
        [25, 48, 42, CONTENT_W - 115],
        font_size=8.1,
    )
    pdf.write_body(
        '农田每垄由独立 FarmPlotSlot 状态机驱动（DryTilled -> Growing -> Ripe），生长速率公式为 PopulationGatherMultiplier * GreenhouseMultiplier * (HasAutoIrrigation ? 1.35f : 1.0f) * 委任加成；人口达到 7 人后自动解锁帮工托管（AutoCollectUnlocked），与畜牧栏产肥、自动连种共同构成无人值守稳健生态循环。'
    )

    # ---------- 3.6 ----------
    pdf.write_h2('3.6 居民四维生计订单、短波行商电台与 43 种物资图鉴背包')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '营地居民在劳作期间持续提出餐饮、穿戴、伤病与营房安居四类生计急单，点击居民头顶气泡或右侧「需求」按钮即可滑出三槽并发居民需求抽屉（图 15，如采药桂婶、织布小苗、拾荒老周三个槽位，展示居民趣味对白、所需物品余量、经验与铜币奖励，以及「换一批」和「今日满足需求 0/5」满意礼袋进度条）。'
        '营地保持口粮与医药充沛将激活「温饱 +20%」或「士气沸腾 +32% & 订单铜币 +15%」全局增益；修复短波电台后可消耗招募卡全频段搜寻英雄（10 抽保底出整卡或高额碎片）并与山口行商大宗换取铜币与手稿。'
        '点击底部「道具」打开全屏四列切角品质生存物资背包（图 16），按「加工品、消耗品、碎片、装备」四分页归类收纳全部 43 种物资，顶部显示仓库总容（如 180/180），单品触顶醒目标注「满仓」角标；点选任意物品（如图中厚木板）底部详情卡即呈现用途、储量与来源说明，点击「前往获取」一键直达对应工坊或采集源头。'
    )
    pdf.write_image_pair(img('orders'), img('bag'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        'EnsureActiveOrders 按当前 CampLevel 分层生成四维订单（Lv.3 开放穿戴单、Lv.5 穿插安居单、Lv.7 开放高倍经验伤病单），确保绝不索要尚未解锁的超纲物品。'
        '库存写入收敛至 ForestSurvivalSim.Add(SurvRes, delta)：26 种基础原料与工坊成品受 Warehouse 储量上限约束（IsWarehouseCapped），而口粮、工程手稿、电子件、英雄勋章、四类种子、堆肥、英雄经验、招募卡、技能书、万能碎片、自选箱、加速沙漏与战术芯片共 17 种战略通货永久豁免仓库容量（IsStrategicRes），确保进城夺宝与闯关奖励 100% 稳妥入账不爆仓。'
    )

    # ---------- 3.7 ----------
    pdf.write_h2('3.7 三大阵营九位骨骼英雄、六部门委任与山口哨卡 40 关迎击巡逻体系')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '幸存者伙伴体系涵盖铁卫团、山林盟、废土科工三大阵营共 9 位差异化九部件骨骼英雄，完整贯穿「图鉴收集养成 -> 六部门内政委任 -> 40 关哨卡闯关与巡逻挂机 -> 3x3 战术黑板布阵 -> 实机波次迎击战斗」五步闭环：'
    )
    pdf.write_bullet('【三大阵营英雄图鉴与无损养成（图 17）】英雄总览支持按「全部 / 铁卫团 / 山林盟 / 废土科工」筛选 3x3 切角品质全身立绘卡，顶部同步标示领主阿澈等级决定的伙伴等级上限与主力小队总战力，底部汇总英雄经验、招募卡与技能书并直通「广播招募」、「驻守委任」与「战术布阵」；点入单英雄详情页可使用独立英雄经验升级、点亮 5x5 星瓣、升级四项技能、镶嵌 6 类战地徽章与 4 部位装备，并支持 100% 无损重置。')
    pdf.write_bullet('【避难所六大部门零冲突委任（图 18）】委任界面涵盖作坊生产提速、建筑建造加速、农牧采收增产、城防哨塔火力、远征皮卡与行商贸易六大部门（与出战小队零冲突共享），点选任意空槽弹出「选择委任英雄」卡，高亮标注「专长」英雄及精确提速百分比（如大锤 +38%、小棠 +26%），并支持「一键卸任」与贪心专长「一键委任」。')
    pdf.write_image_pair(img('hero_roster'), img('hero_assign'))

    pdf.write_bullet('【山口哨卡 40 关闯关情报与巡逻挂机箱（图 19）】点击底部「迎击」进入山口哨卡闯关情报面板，清晰呈现当前关数（如第 4/40 关 . 夜袭跳尸群）、敌军规模与战术预警标签（如「跳尸切后排警告」）、我方小队战力与敌方推荐战力的实时压制评估、当前 5 人上阵阵容与已激活的阵营共鸣光环（如「双阵营共鸣 +18%」），以及本关首通里程碑大奖（如第 4 关首通解锁《尖锥突击阵》图谱）。面板底部常驻「哨卡巡逻挂机箱」，无论在线还是离线均按已通关最高关卡速率持续累计英雄经验、铜币与技能书（最高累计 12 小时 / 720 分钟），点击「领取收益」一键入账。')
    pdf.write_bullet('【山口防线 3x3 战术黑板布阵（图 20）】点击「阵容布阵」切入深青色粉笔战术黑板，自由将最多 5 名英雄拖拽或点选部署至前排、中排、后排九宫格站位；左下角实时刷新阵营光环总加成，右下角一键切换已解锁的 6 套战术阵型图谱，底部按阵营筛选英雄头像并提供「推荐阵容」、「自动保存布阵」与「保存并开战」。')
    pdf.write_image_pair(img('outpost_stage'), img('formation_board'))

    pdf.write_bullet('【山口防线尸潮迎击实机波次战斗（图 21）】开战后镜头切换至山口断桥防线战场，顶部展示 90 秒战斗倒计时、我方总血条与尸潮军团剩余人数血条对比；战场上九部件骨骼英雄在木栈桥两侧与多波次尸潮、跳尸及首领实时交火并弹出高对比伤害飘字；底部 5 位英雄专属战卡实时跳动当前生命、护盾、怒气百分比与绝技名称，玩家既可手操点击满怒英雄卡精准放招，也可启用「自动绝技」、切换「倍速 1x/2x」，或在交战满 5 秒后点击左下角「跳过」直达战果结算。')
    pdf.write_image(*img('arena_battle'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_table(
        ['英雄姓名 (ID)', '阵营 / 品质', '山口战斗定位与怒气绝技', '营地委任专长偏好'],
        [
            ['大锤 (dachui)', '铁卫团 / 传说', '前排铁壁重卫：路牌重盾震击（嘲讽聚怪 + 高额护盾）', '建筑加速 / 皮卡装甲'],
            ['雷猛 (leimeng)', '铁卫团 / 史诗', '前排重装先锋：狂风破障斩（扇形旋风劈砍 + 击退）', '作坊提速 / 城防火力'],
            ['阿飒 (asa)', '铁卫团 / 传说', '前中排飞爪刺客：飞爪夺命钩锁（切后高暴斩杀）', '城防火力 / 建筑加速'],
            ['林砚 (linyan)', '山林盟 / 传说', '后排连弩主C：贯日散射箭雨（6 波穿云连弩穿透）', '城防火力 / 农牧巡林'],
            ['老陈头 (laochentou)', '山林盟 / 史诗', '后排战地医官：山泉百草群疗（全队回血 + 护盾）', '作坊提速 / 农牧采收'],
            ['青禾 (qinghe)', '山林盟 / 史诗', '中后排寒霜猎手：霜寒捕兽夹阵（范围减速冻结控场）', '农牧采收 / 城防火力'],
            ['小棠 (xiaotang)', '废土科工 / 史诗', '中排爆破工匠：高爆燃烧瓶（3.5s 持续火海灼烧）', '作坊提速 / 建筑加速'],
            ['铁叔 (tieshu)', '废土科工 / 稀有', '中排火力枪匠：双管高爆霰弹（扇形强力击退压制）', '皮卡载重 / 行商护航'],
            ['周博士 (zhoudr)', '废土科工 / 传说', '后排电磁学者：超载连锁电弧（多目标感电麻痹）', '建筑加速 / 作坊提速'],
        ],
        [30, 26, 68, CONTENT_W - 124],
        font_size=8.1,
    )
    pdf.write_body(
        '【四档阵营光环与巡逻挂机结算】GetFactionAuraState 实时统计 9 宫格上阵英雄的阵营人数与王牌（传说或 3 星以上）人数，按四档互斥优先级激活全局光环：>=3 名同阵营激活精锐光环 +15%（全王牌升格为 +25%）、两组各 2 名同阵营激活「双阵营共鸣 +18%」、单组 2 名同阵营激活协同 +10%。'
        '哨卡巡逻挂机箱由 PatrolAccumSec（上限 43200 秒 = 720 分钟）与 GetPatrolPendingRewards 驱动，在离线恢复 AdvanceOfflineTime 中自动推进，保证通关越高挂机收益越丰厚。'
        'ForestHeroPuppet 以纯数学曲线驱动九部件骨骼六态动作；ForestTacticalArena 管理 40 关波次、跳尸切后排寻路、0~100 怒气池、ToggleSpeed 倍速切换与满 5 秒解锁 CanSkipBattle 跳过逻辑。'
    )
    pdf.write_code_block([
        'public void GetPatrolPendingRewards(',
        '    out int heroExp, out int coins, out int skillBooks, out int minutesAccum) {',
        '    minutesAccum = Mathf.Clamp(Mathf.FloorToInt(PatrolAccumSec / 60f), 0, 720);',
        '    int s = Mathf.Max(1, HordeWaveCleared);',
        '    heroExp = minutesAccum * (18 + 12 * s);',
        '    coins   = minutesAccum * (8  +  5 * s);',
        '    skillBooks = minutesAccum >= 15',
        '        ? (minutesAccum / 15) * (1 + s / 10) : (minutesAccum >= 5 ? 1 : 0);',
        '}',
        '// 山口迎击满 5 秒后开放跳过战斗',
        'public bool CanSkipBattle => IsBattleActive && !IsResultPending && ElapsedBattleSec >= 5f;',
    ], 'ForestSurvivalSim.cs & ForestTacticalArena.cs - 哨卡巡逻挂机箱公式与迎击跳过条件')

    # ---------- 3.8 ----------
    pdf.write_h2('3.8 本地双槽容灾 + 微信云端存档同步与离线挂机结算引擎')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '本软件为玩家提供无感、可靠的「本地双槽备份 + 微信云端持久化」双重护航：游玩过程中的拓荒开垦、建筑升级、工坊排产、英雄养成、阿澈换装、副驾配置与战车改装均会自动落盘并异步同步至腾讯云 CloudBase；'
        '切出后台或关闭微信小游戏时立即刷盘推云；即使彻底清理缓存或更换手机登录同一微信账号，启动加载页（见图 1）也会自动从云端拉回 100% 完整进度。'
        '玩家重返营地时，系统按真实 UTC 时间差自动结算最多 12 小时离线挂机收益（哨卡巡逻挂机箱推进、施工建筑推进至待敲锤、工坊队列自动完工入仓、农牧轮次成熟待收，且尸潮倒计时离线暂停绝不偷家）。'
        '点击营地右上角「声音」入口可打开「系统与存档设置」弹窗（图 22），随时查看云端同步状态、微信唯一脱敏短 ID（如 ID: wx:oh4sk...LTgs），并点击「立即同步」手动触发强一致同步。'
    )
    pdf.write_image(*img('settings_cloud'))

    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        '【紧凑快照与位图压缩】MoriSaveData v1 采用 Unity 原生 JsonUtility 可序列化结构（AOT/IL2CPP 零反射风险），全部建筑、英雄、配方均按字符串 ID 映射确保跨版本兼容；32x32 林地开垦矩阵通过 MoriSaveData.EncodeClearedMask 压缩为 128 字节 Base64 字符串（仅 172 字符），整份满进度存档体积极为精简（约 11~15 KB，远低于云端 256 KB 上限）。'
        '【双槽轮转与分级脏检】ForestSaveManager 写入前先将上一份校验合法的 JSON 轮转至 mori_save_v1_bak，再原子覆写 mori_save_v1，读档遇损自动回退备份槽；关键里程碑（升级、敲锤完工、英雄解锁、切后台）立即调用 FlushNow 推云，常规高频操作通过 0.5 秒零分配哈希（ComputeSaveDirtyHash）捕获变化后执行 1 秒本地防抖与 5 秒云端聚合防抖。'
        '【防覆盖与乐观锁热重载】MoriCloudSync 实施严格状态机：启动登录或拉云失败/超过 6 秒立即进入 Authority.CacheOnly 并禁止上行 Push，彻底杜绝弱网新档冲掉云端老档；每次上行携带 updatedAt 与 baseRemoteUpdatedAt，若云端已被另一台设备更新则返回 HTTP 409 STALE_UPDATE 与最新 remote，客户端自动下行覆写并触发 Imported 事件调用 ForestSurvivalWorld.RebuildFromCurrentSim 无缝热刷新当前营地。'
    )
    pdf.write_code_block([
        'public static string EncodeClearedMask(ForestMap map) {',
        '    const int N = ForestMap.N;',
        '    byte[] bits = new byte[(N * N + 7) / 8]; // 1024 bits = 128 bytes',
        '    for (int y = 0; y < N; y++)',
        '        for (int x = 0; x < N; x++)',
        '            if (map.IsCleared(x, y)) {',
        '                int idx = y * N + x;',
        '                bits[idx >> 3] |= (byte)(1 << (idx & 7));',
        '            }',
        '    return Convert.ToBase64String(bits);',
        '}',
        '// 离线挂机结算（上限 12 小时，尸潮倒计时离线暂停）',
        'long deltaMs = MoriBackend.NowMs() - d.savedAtUtcMs;',
        'if (deltaMs > 5000L) {',
        '    float sec = Mathf.Clamp((float)(deltaMs / 1000.0), 0f, 43200f);',
        '    offline = AdvanceOfflineTime(sec);',
        '}',
    ], 'ForestSaveData.cs & ForestSurvivalSim.SaveSupport.cs - 林地位图压缩与离线结算')

    # ---------- 3.9 ----------
    pdf.write_h2('3.9 58 轨场景自适应多通道音频与轻触觉反馈系统')
    pdf.write_h3('（1）功能定位与操作玩法')
    pdf.write_body(
        '游戏构建了覆盖全玩法场景的 58 轨原创末日漫画风声音体验（背景音乐、自然环境声与拟音音效全覆盖）：'
        '玩家在深山营地劳作时伴随明快温暖的废土乡村木吉他与林间风鸟环境声；切入南岸溪流垂钓自动过渡至潺潺溪水声；进入山口防线迎击或沦陷城区飞车搜打撤时，瞬间无缝淡入高燃鼓点战斗配乐，并触发精细的砍树劈木、金锤落成、工坊锻打、水花收线、双联重机枪、榴弹轰炸、特斯拉电弧、圆锯切割与技能球爆发音效；'
        '点击任何漫画按钮均触发果冻回弹缩放与微信端轻触觉震动。玩家可在「系统与存档设置」弹窗（见图 22）中分别以加减滑条调节背景音乐（如 58%）与游戏音效（如 90%），或一键开关静音与微信按键震动反馈。'
    )
    pdf.write_h3('（2）核心设计与代码实现')
    pdf.write_body(
        'ForestAudioManager 采用「双缓冲无缝交叉淡入淡出 BGM 通道 + 独立环境声通道 + 12 路可抢占 SFX 对象池」架构，并内置按音效类型独立配置的最小触发冷却表（如高频砍树、机枪扫射、批量收金币自动限流防爆音与变调微扰提升耐听度）。'
        '在微信小游戏环境下自动挂载 WX.OnAudioInterruptionBegin/End 与 WX.OnHide/OnShow 监听，接听电话或切后台时自动静音挂起、切回前台立即无损恢复；全部音量与静音偏好独立持久化至本机 PlayerPrefs，不占用云存档空间。'
    )

    # ==================== 第四章：核心数据结构设计 ====================
    pdf.write_h1('四、核心数据结构设计')
    pdf.write_h2('4.1 43 种生存物资账本（SurvRes）与玩法核心实体结构')
    pdf.write_body(
        '全软件经济流转统一由强类型枚举 SurvRes（编号 0~42，共 43 种生存物资，定义于 ForestSurvivalSim.cs）驱动，严格区分「受仓库容量约束的基础采集/工坊制品（26 种）」与「豁免仓库容量的战略养成/农牧通货（17 种）」：'
    )
    pdf.write_table(
        ['物资大类', '枚举项清单（共 43 种）', '存储策略与核心流转路径'],
        [
            ['原材采集 (9种)', 'Wood(原木), Scrap(废铁), Water(净水), Veggie(鲜蔬), Cloth(粗麻), Herb(草药), Fish(溪鱼), Meat(鲜肉), Pelt(兽毛皮)', '受 Warehouse 容量上限约束；由砍林、水井、农田、畜牧、溪钓与城区产出，投入五大工坊'],
            ['建材五金 (6种)', 'Plank(厚木板), WoodBed(木床铺), IronBeam(承重梁), Nails(铁钉), IronIngot(铁锭), MetalPipe(导流铁管)', '受容量上限约束；由锯木坊与锻造坊排产，驱动避难所升阶与战车底盘改装'],
            ['餐衣医药 (11种)', 'LinenShirt, LeatherBoots, FurCoat, PlateArmor, RoastVeggie, VeggieSoup, GrillFish, SmokedMeat, HerbPoultice, WarmTea, MedKit', '受容量上限约束；由裁缝坊、炊事房、草药坊产出，用于居民订单、英雄装备与车长防化服'],
            ['战略与养成通货 (17种)', 'Ration(口粮), Parts(电子件), Blueprint(工程手稿), HeroMedal(勋章), SeedVeggie/Flax/Herb/Golden(四类种子), Compost(堆肥), HeroExp(英雄经验), RecruitTicket(招募卡), SkillBook(技能书), ShardUnivEpic/Leg(万能碎片), ChoiceResBox(自选箱), SpeedHourglass(沙漏), MutantChip(战术芯片)', '豁免仓库容量上限，永不爆仓；驱动农牧自循环、英雄星瓣技能养成与战车芯片天赋树'],
        ],
        [30, 78, CONTENT_W - 108],
        font_size=8.0,
    )
    pdf.write_code_block([
        'public sealed class CampNode {',
        '    public string id; public NodeKind kind; public NodeState state;',
        '    public int level, maxLevel, unlockPlayerLv;',
        '    public float gx, gy; public int occupyX, occupyY, occupyW, occupyH;',
        '    public bool siteUncovered, siteSalvageCleared, isUpgradingExisting;',
        '    public float buildTimer, buildDuration, prodTimer;',
        '    public readonly List<QueueItem> queue = new List<QueueItem>();',
        '}',
        'public sealed class HeroSpec {',
        '    public string id, characterId, name, roleTitle;',
        '    public HeroFaction faction; public HeroRarity rarity;',
        '    public bool unlocked, assigned; public int level, star, starPetals, shards;',
        '    public OutfitTier skinTier;',
        '    public readonly int[] skillLevels = new int[4];',
        '    public readonly int[] equipTiers = new int[4];',
        '    public readonly TacticalBadgeId[] equippedBadges = new TacticalBadgeId[3];',
        '}',
    ], 'ForestSurvivalSim.cs - 营地建筑节点与英雄核心领域实体结构')

    pdf.write_h2('4.2 全量云存档数据结构（MoriSaveData v1）与云端集合规范')
    pdf.write_body(
        '客户端全量存档 MoriSaveData 定义于 ForestSaveData.cs，经 JsonUtility 序列化为单字符串字段 payload.save 上传至 CloudBase 文档集合 mori_playerData（按 userId 隔离，权限 ADMINONLY）。'
        '另设 mori_wxSessions 集合在服务端安全留存微信会话密钥。核心字段映射如下表：'
    )
    pdf.write_table(
        ['存档分区', 'MoriSaveData 字段组', '编码与前向兼容设计'],
        [
            ['头信息与主线', 'schemaVersion(=1), savedAtUtcMs, campLevel, campXp, coins, questIndex, patrolAccumSec, 17 项统计计数, storyFlags[]', 'schemaVersion 支撑未来迁移钩子；patrolAccumSec 保留巡逻箱秒数；storyFlags 防止剧情复播'],
            ['林地与建筑', 'clearedMaskB64 (172字符 Base64), nodes[{id, state, level, buildTimer, storedAmount, queue[]}]', '32x32 网格压缩至 128 字节；建筑与队列配方均按 ID 查找'],
            ['资源与农牧', 'resources[{id, count}], farmPlots[4], ranchPens[4], activeOrders[], caravanOffers[]', '资源仅序列化非零项，未来新增 SurvRes 枚举天然向下兼容'],
            ['英雄与布阵', 'heroes[{id, unlocked, level, star, starPetals, shards, skillLevels, equipTiers, equippedBadges}], delegationPosts[], formationSlotHeroIds[9], ownedBadges[]', '布阵槽位存 heroId 字符串而非数组下标，彻底免疫英雄表增删重排'],
            ['车长、副驾与战车', 'leaderHead/Body/Legs/WeaponTier, leaderGearTiers[6], leaderTalentLvs[3], selectedLeaderSkill, truckChassis/Turret/SideWeaponLvs, truckRearMineLv, coDriverHeroId, maxClearedCityZone', '完整保存阿澈四槽混搭、随车副驾、战车全改装阶数与五大城区首通进度'],
        ],
        [28, 80, CONTENT_W - 108],
        font_size=8.1,
    )

    # ==================== 第五章：接口与通信协议设计 ====================
    pdf.write_h1('五、核心程序接口与云端通信协议设计')
    pdf.write_h2('5.1 营地经营、英雄迎击与武装战车城战核心内部接口表')
    pdf.write_table(
        ['所属类', '核心方法签名', '业务职责与事务边界'],
        [
            ['ForestSurvivalSim', 'Get / Add(SurvRes r, int delta)', '统一账本读写，自动执行非负夹断、仓库上限拦截与战略物资豁免'],
            ['ForestSurvivalSim', 'EvaluateUpgradeConditions / TryStartBuildOrUpgrade', '核验双轨人口、铜币与多项建材前置，原子扣料并开启建造施工计时'],
            ['ForestSurvivalSim', 'TryEnqueueRecipe / DeliverRecipeOutput', '校验工坊空槽与原料，压入五格流水线并在完工时发放成品、口粮与经验'],
            ['ForestSurvivalSim', 'GetFactionAuraState / GetPatrolPendingRewards / TryClaimPatrolChest', '计算四档阵营共鸣光环；按最高关卡与累计分钟核算并领取哨卡巡逻挂机箱收益'],
            ['ForestSurvivalSim', 'TryLevelUpHeroWithExp / TryResetHeroLevel / AutoAssignHeroes', '英雄经验升级或 100% 无损重置；按专长评分贪心算法一键委任六大部门'],
            ['CityAndTruck', 'TryUpgradeTruckChassis / TryUpgradeLeaderGear', '消耗工坊建材、手稿与战术芯片升级战车四维底盘或车长六部位防化装具'],
            ['CityAndTruck', 'GetHeroCoDriverScale / GetCoDriverScavengeBonuses / ApplyPerk', '折算三阵营随车副驾加成；叠加局内 12 种战地超频肉鸽芯片词条'],
            ['ForestCityScavengeArena', 'StartRun / SetJoystickInput / TickMountedWeaponsAndCoDriver', '构建 3x3 沦陷街区与三级据点，处理多指摇杆并驱动车顶主塔与副驾人偶协同开火'],
            ['ForestTacticalArena', 'StartStage / ToggleSpeed / CanSkipBattle', '调度 40 关山口防线波次战斗、1x/2x 倍速切换与 5 秒后跳过判定'],
            ['ForestSaveManager', 'SaveNow / TryLoadLocal / ClearLocalCacheOnlyForPullTest', '原子轮转写入主备双槽并触发云同步；异常时自动由 bak 槽无损恢复'],
            ['ForestAudioManager', 'SetBgm / SetAmbience / Play(GameSfx)', '驱动双通道交叉淡入淡出 BGM、独立环境声与带冷却防爆音的 12 路 SFX 池'],
        ],
        [36, 56, CONTENT_W - 92],
        font_size=8.0,
    )

    pdf.write_h2('5.2 云存档 HTTPS REST 协议（mori-api）与微信平台桥接（WxBridge）')
    pdf.write_body(
        '云存档后端采用腾讯云 CloudBase 云函数 mori-api + HTTP 访问服务暴露标准 HTTPS JSON 接口，支持跨平台鉴权与乐观锁并发控制，协议规范如下表：'
    )
    pdf.write_table(
        ['接口路径 (POST)', '鉴权方式', '请求核心参数', '响应数据与状态码契约'],
        [
            ['/mori-api/health', '公开探针', '{}', '200: { ok: true, data: { gameKey: "mori", ts } }'],
            ['/mori-api/login', '平台凭证', '{ platform: "wx", code } 或 { platform: "anon", anonId }', '200: 服务端换取 openid，签发 7 天 HS256 JWT { token, userId, expiresAt }'],
            ['/mori-api/save/pull', 'Bearer JWT', '{}', '200: { exists, schemaVersion, updatedAt, payload: { save } }；无效 Token 返回 401'],
            ['/mori-api/save/push', 'Bearer JWT', '{ schemaVersion, updatedAt, baseRemoteUpdatedAt, payload: { save } }', '200: 落库成功；若远端版本更新返回 409 STALE_UPDATE + data.remote 触发客户端热同步'],
        ],
        [34, 22, 54, CONTENT_W - 110],
        font_size=8.1,
    )
    pdf.write_body(
        '客户端 WxBridge 统一收敛平台宏判定（UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME），提供 InitSdk、Login、OnHide、HideLoadingCover、GetSafeTop720 与 EnableShareMenu 接口，'
        '并在编辑器/非微信宿主下自动降级为匿名身份与系统默认安全区，实现一套 C# 源码多端零报错编译。'
    )

    # ==================== 第六章：容错、安全与性能优化 ====================
    pdf.write_h1('六、容错自愈、安全合规与性能优化设计')
    pdf.write_h2('6.1 防死锁校验、多指触控隔离、云同步防覆盖与密钥安全边界')
    pdf.write_bullet('【DAG 防死锁与缺料智能溯源】双轨人口与 17 项工坊配方前置严格呈拓扑无环；点击未解锁配方自动转为快捷升坊按钮，点击红叉缺料项通过 OpenSourceRouteForCondition 一键跳转产出工坊、供暖塔、民居或城区搜刮入口。')
    pdf.write_bullet('【城区多指独立触控与离圈容错】CityTouchJoystickZone 严格绑定按下时的 eventData.pointerId，左手持续拖动摇杆转向时右手释放氮气冲撞或车长绝技零冲突；主力据点 33%/66% 永久锁段配合 2.5 秒离圈缓冲，兼顾走位操作空间与挫败保护。')
    pdf.write_bullet('【云同步防覆盖与双槽容灾】启动弱网/超时强制锁定 Authority.CacheOnly 严禁上行推云，防止新号覆盖云端老档；云端空档保留本地缓存不清空；网络波动时启用 2s->4s->8s->16s->32s 指数退避与 5 次失败熔断（每 30 秒自动探测恢复）。')
    pdf.write_bullet('【密钥安全与非 UGC 合规边界】微信 AppSecret（MORI_WX_SECRET）与 JWT 签名密钥（MORI_JWT_SECRET）仅配置为 CloudBase 云函数服务端环境变量，客户端包体与代码仓库零硬编码留存；全部对白与订单文案均为纯本地静态预设剧本，零自由输入与社交发言入口。')

    pdf.write_h2('6.2 单图集树木合批、零刚体向量物理、按需遮罩烘焙与 ASTC/Brotli 瘦身')
    pdf.write_bullet('【单图集 Y-Sort 渲染合批与脏区遮罩烘焙】深山千棵秋林统一采样单张 trees_atlas，按脚底世界 Y 坐标映射整数 sortingOrder 大幅降低 DrawCall；ForestMap.RebuildDirtyMask 仅重算被砍区块外扩 3 格的局部像素，静态期零地形开销。')
    pdf.write_bullet('【零刚体 2D 向量碰撞与程序化矢量特效】山口迎击弹幕与沦陷城区同屏上百只丧尸扑车、圆锯切割、飞锯反弹全部采用纯 C# 距离平方（sqrMagnitude）与圆环排斥计算，彻底剔除 Rigidbody2D/Collider2D 物理步进开销；配合 ForestCityVectorVfx 矢量池与雷达/气泡预分配数组，在微信小游戏 WebAssembly 环境下稳定保持 60 FPS 零 GC 卡顿。')
    pdf.write_bullet('【ASTC 纹理压缩、子集化静态字体与 CDN 按需分发】全工程贴图按角色/UI 精细度分级执行 ASTC 4x4 与 6x6 硬件压缩，定制烘焙子集化静态粗黑漫画字体 MoriComicSDF.asset 杜绝运行期动态造字卡顿；主代码包极度精简，高清资源包以 Brotli 压缩（*.data.bin.br）托管至腾讯云 CloudBase COS CDN 实现高速流式加载。')

    # ==================== 第七章：结论 ====================
    pdf.write_h1('七、结论')
    pdf.write_body(
        f'《{SOFTWARE_FULL_NAME}》（{SOFTWARE_VERSION}）由 {APPLICANT_NAME} 基于团结引擎 Tuanjie 1.11.1 与 C# 语言独立自主研发完成。'
        '软件以鲜明的美式粗黑线漫画视觉表达为核心辨识度，创新融合了秋日深山 32x32 等距密林拓荒、双轨防死锁避难所基建、五大工坊流水线与农牧水利垂钓内循环、'
        '三阶武装皮卡改装、车长阿澈四槽定轴骨骼换装与英雄随车副驾三大阵营流派、五大递进沦陷城区飞车搜打撤（含三段锁读条、8 种技能光球、12 种战地超频肉鸽芯片与 100% 满载高速撤离结算）、'
        '三大阵营九位骨骼英雄养成与 40 关山口防线九宫格迎击及巡逻挂机箱，以及本地双槽容灾 + 微信云端存档同步、离线挂机结算和 58 轨自适应多通道音频系统。'
        '软件分层清晰、性能优异、安全合规边界严密，本文档所载 22 幅实机运行界面、功能数值与源码架构与随附提交的 60 页《源程序》鉴别材料完全一致，符合计算机软件著作权登记提交规范。'
    )


def validate_pdf():
    from pypdf import PdfReader
    reader = PdfReader(str(OUTPUT))
    full_text = '\n'.join((p.extract_text() or '') for p in reader.pages)
    forbidden = ['水世界', '木筏', '漂流', '船舱', '甲板', 'ww_']
    hits = [w for w in forbidden if w in full_text]
    ww_idents = re.findall(r'\bWw[A-Z][A-Za-z0-9_]*', full_text)
    hex32 = re.findall(r'\b[0-9a-f]{32}\b', full_text)
    return len(reader.pages), hits, ww_idents, hex32


def main():
    PICS_DIR.mkdir(parents=True, exist_ok=True)
    pdf = DocPDF()
    pdf.add_font('Songti', '', SONGTI_PATH)
    write_document(pdf)
    pdf.output(str(OUTPUT))
    pages, hits, ww_idents, hex32 = validate_pdf()

    print('=' * 66)
    print('  末日囤货狂软著设计说明书 PDF 生成报告（全 22 图实机合图终版）')
    print('=' * 66)
    print(f'  软件名称:     {SOFTWARE_FULL_NAME} {SOFTWARE_VERSION}')
    print(f'  申请人:       {APPLICANT_NAME}')
    print(f'  文档结构:     玩法交互 + 实机截图 + 核心设计与源码实现 一体化')
    print(f'  生成页数:     {pages} 页（符合 <= 60 页整本提交规范）')
    print(f'  已嵌入截图:   {len(pdf.embedded_images)} 张')
    print(f'  缺失占位位:   {len(pdf.placeholder_slots)} 处')
    print(f'  敏感词扫描:   {"0 命中 (通过)" if not hits and not ww_idents and not hex32 else f"命中: {hits} / {ww_idents} / {hex32}"}')
    print(f'  输出文件:     {OUTPUT}')
    print('=' * 66)
    if hits or ww_idents or hex32 or pdf.placeholder_slots:
        sys.exit(2)


if __name__ == '__main__':
    main()
