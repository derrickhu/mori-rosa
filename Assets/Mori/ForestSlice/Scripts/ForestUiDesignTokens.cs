using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》全局 UI 设计 Token（750×1334 竖屏 Width-First 基准）：
    /// - 严格限定字号阶梯（彻底消灭 11~15px 蚂蚁字，最低可读辅助字 >= 18px）
    /// - 统一拇指最小触控热区、屏幕边距、卡片留白与高对比漫画色板
    /// </summary>
    public static class ForestUiDesignTokens
    {
        public const float RefWidth = 750f;
        public const float RefHeight = 1334f;

        // ---------------- 严格字号阶梯 ----------------
        public const int FontHeroTitle = 36;
        public const int FontModalTitle = 30;
        public const int FontButtonPrimary = 26;
        public const int FontButtonSecondary = 22;
        public const int FontBody = 22;
        public const int FontSubBody = 20;
        public const int FontCaption = 18; // 全游戏可读字号硬底线

        // ---------------- 触控与留白规范 ----------------
        public const float MinTouchSize = 88f;
        public const float PrimaryBtnHeight = 78f;
        public const float SecondaryBtnHeight = 64f;
        public const float ScreenEdgeMargin = 24f;
        public const float CardInnerPad = 20f;
        public const float CardGap = 16f;

        // ---------------- 方案 E · 清透溪水青蓝 & 冰白漫画色板 ----------------
        public static readonly Color32 BgBackdropNavy = new Color32(204, 240, 246, 255);    // #CCF0F6 清透溪水浅雾全屏底（告别旧深蓝沉闷）
        public static readonly Color32 BgChalkboardTeal = new Color32(20, 54, 72, 255);     // 战术黑板保留深青黑板底
        public static readonly Color32 HeaderTitleLight = new Color32(255, 255, 254, 255);  // 溪水青蓝顶饰纯白标题字
        public static readonly Color32 InkDark = new Color32(36, 30, 24, 255);              // #241E18 暖炭黑正文（对齐主场景墨线）
        public static readonly Color32 InkMuted = new Color32(98, 92, 84, 255);             // #625C54 清爽次级灰墨字
        public static readonly Color32 AccentGold = new Color32(255, 234, 118, 255);        // 明亮暖金高光字
        public static readonly Color32 AccentGreen = new Color32(22, 152, 64, 255);         // 鲜明翠绿满足字
        public static readonly Color32 AccentRed = new Color32(218, 46, 56, 255);           // 清晰朱红警示字
        public static readonly Color32 AccentPurple = new Color32(126, 56, 188, 255);       // 浆果紫稀有度标签字
        public static readonly Color32 AccentCyan = new Color32(38, 174, 192, 255);         // 溪水青蓝主点缀色
        public static readonly Color32 DividerSoft = new Color32(182, 222, 228, 255);       // #B6DEE4 清透水蓝分割线

        public static float ClampFontSize(int size) => Mathf.Max(FontCaption, size);
    }
}
