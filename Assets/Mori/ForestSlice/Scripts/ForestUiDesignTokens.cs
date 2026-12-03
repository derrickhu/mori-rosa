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

        // ---------------- 漫画高对比色板 ----------------
        public static readonly Color32 BgBackdropNavy = new Color32(22, 27, 62, 255);
        public static readonly Color32 BgChalkboardTeal = new Color32(20, 54, 72, 255);
        public static readonly Color32 HeaderTitleLight = new Color32(248, 250, 255, 255);
        public static readonly Color32 InkDark = new Color32(32, 39, 66, 255);
        public static readonly Color32 InkMuted = new Color32(92, 104, 140, 255);
        public static readonly Color32 AccentGold = new Color32(255, 214, 76, 255);
        public static readonly Color32 AccentGreen = new Color32(36, 184, 82, 255);
        public static readonly Color32 AccentRed = new Color32(232, 62, 68, 255);
        public static readonly Color32 AccentPurple = new Color32(107, 92, 231, 255);
        public static readonly Color32 AccentCyan = new Color32(104, 218, 255, 255);
        public static readonly Color32 DividerSoft = new Color32(184, 195, 226, 255);

        public static float ClampFontSize(int size) => Mathf.Max(FontCaption, size);
    }
}
