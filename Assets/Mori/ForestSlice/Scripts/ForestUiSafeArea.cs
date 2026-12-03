using System;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 统一安全区与微信胶囊避让计算器（750 Width-First 逻辑坐标系）：
    /// - 微信小游戏真机：综合 WX.GetWindowInfo()/GetSystemInfoSync().safeArea、WX.GetMenuButtonBoundingClientRect() 与 Screen.safeArea 取最大安全内缩，彻底避免团结导出包在刘海机上退化成全屏的问题。
    /// - Unity Editor：支持通过 SimulateTallSafeArea 或窄长屏长宽比自动模拟 iPhone 刘海与 HomeBar 安全距。
    /// </summary>
    public static class ForestUiSafeArea
    {
        public static float EditorTopSafeOverride = -1f;
        public static float EditorBottomSafeOverride = -1f;

        static bool _wxCached;
        static float _wxTopFrac = -1f;
        static float _wxBottomFrac = -1f;
        static float _wxCapsuleBottomFrac = -1f;

        /// <summary>在 750 基准宽（matchWidthOrHeight=0）下的当前 Canvas 逻辑尺寸。</summary>
        public static Vector2 GetLogicalCanvasSize(RectTransform canvasRt = null)
        {
            if (canvasRt != null && canvasRt.rect.width > 10f && canvasRt.rect.height > 10f)
                return canvasRt.rect.size;
            float w = ForestUiDesignTokens.RefWidth;
            float aspect = Mathf.Max(0.35f, (float)Screen.width / Mathf.Max(1, Screen.height));
            return new Vector2(w, w / aspect);
        }

        /// <summary>顶部状态栏 + 刘海/灵动岛安全内缩（逻辑 px）。</summary>
        public static float GetTopSafePad(RectTransform canvasRt = null)
        {
            if (Application.isEditor && EditorTopSafeOverride >= 0f)
                return EditorTopSafeOverride;

            float logicalH = GetLogicalCanvasSize(canvasRt).y;
            float screenH = Mathf.Max(1f, Screen.height);
            float unitySafeTopFrac = Mathf.Max(0f, screenH - Screen.safeArea.yMax) / screenH;

            if (Application.isEditor)
            {
                float tallSim = ((float)Screen.width / screenH) < 0.50f ? 84f : 0f;
                return Mathf.Max(tallSim, Mathf.Clamp(unitySafeTopFrac * logicalH, 0f, 120f));
            }

            QueryWxInsets();
            float frac = Mathf.Max(unitySafeTopFrac, Mathf.Max(0f, _wxTopFrac));
            float fallback = IsMiniGamePlatform() ? 56f : 0f;
            return Mathf.Clamp(Mathf.Max(fallback, frac * logicalH), 0f, 136f);
        }

        /// <summary>包含微信右上角「··· ⊙」胶囊按钮底沿的安全内缩（所有右侧挂件/全宽顶栏避让此高度）。</summary>
        public static float GetCapsuleClearTopPad(RectTransform canvasRt = null)
        {
            float baseTop = GetTopSafePad(canvasRt);
            if (Application.isEditor)
            {
                if (EditorTopSafeOverride >= 0f) return Mathf.Max(baseTop, EditorTopSafeOverride);
                return ((float)Screen.width / Mathf.Max(1, Screen.height)) < 0.50f ? Mathf.Max(baseTop, 94f) : baseTop;
            }

            QueryWxInsets();
            float logicalH = GetLogicalCanvasSize(canvasRt).y;
            float capPx = _wxCapsuleBottomFrac > 0f ? _wxCapsuleBottomFrac * logicalH + 10f : 0f;
            float fallback = IsMiniGamePlatform() ? 104f : 0f;
            return Mathf.Clamp(Mathf.Max(baseTop, Mathf.Max(fallback, capPx)), 0f, 152f);
        }

        /// <summary>底部 Home Indicator / 手势条安全抬高（逻辑 px）。</summary>
        public static float GetBottomSafePad(RectTransform canvasRt = null)
        {
            if (Application.isEditor && EditorBottomSafeOverride >= 0f)
                return EditorBottomSafeOverride;

            float logicalH = GetLogicalCanvasSize(canvasRt).y;
            float screenH = Mathf.Max(1f, Screen.height);
            float unityBotFrac = Mathf.Max(0f, Screen.safeArea.yMin) / screenH;

            if (Application.isEditor)
            {
                float tallSim = ((float)Screen.width / screenH) < 0.50f ? 36f : 0f;
                return Mathf.Max(tallSim, Mathf.Clamp(unityBotFrac * logicalH, 0f, 72f));
            }

            QueryWxInsets();
            float frac = Mathf.Max(unityBotFrac, Mathf.Max(0f, _wxBottomFrac));
            float aspectBot = ((float)Screen.width / screenH) < 0.50f ? 34f : 0f;
            return Mathf.Clamp(Mathf.Max(aspectBot, frac * logicalH), 0f, 72f);
        }

        static bool IsMiniGamePlatform()
        {
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || WEIXINMINIGAME || UNITY_MINIGAME)
            return true;
#else
            string p = Application.platform.ToString();
            return p.IndexOf("MiniGame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.IndexOf("Weixin", StringComparison.OrdinalIgnoreCase) >= 0;
#endif
        }

        static void QueryWxInsets()
        {
            if (_wxCached) return;
            _wxCached = true;
            if (!IsMiniGamePlatform()) return;

            try
            {
                Type wx = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX");
                if (wx == null) return;

                object info = wx.GetMethod("GetWindowInfo", Type.EmptyTypes)?.Invoke(null, null)
                              ?? wx.GetMethod("GetSystemInfoSync", Type.EmptyTypes)?.Invoke(null, null);
                float winH = ReadNum(info, "windowHeight");
                if (winH <= 0f) winH = ReadNum(info, "screenHeight");

                object area = ReadMember(info, "safeArea");
                if (area != null && winH > 0f)
                {
                    float top = ReadNum(area, "top");
                    float bottom = ReadNum(area, "bottom");
                    if (top >= 0f && bottom > top && bottom <= winH + 1f)
                    {
                        _wxTopFrac = top / winH;
                        _wxBottomFrac = Mathf.Max(0f, (winH - bottom) / winH);
                    }
                }

                object rect = wx.GetMethod("GetMenuButtonBoundingClientRect", Type.EmptyTypes)?.Invoke(null, null);
                float capBottom = ReadNum(rect, "bottom");
                if (capBottom > 0f && winH > 0f)
                    _wxCapsuleBottomFrac = capBottom / winH;
            }
            catch
            {
                // 保持兜底值
            }
        }

        static object ReadMember(object o, string name)
        {
            if (o == null) return null;
            Type t = o.GetType();
            var f = t.GetField(name);
            if (f != null) return f.GetValue(o);
            var p = t.GetProperty(name);
            return p?.GetValue(o);
        }

        static float ReadNum(object o, string name)
        {
            object v = ReadMember(o, name);
            if (v is IConvertible c)
            {
                try { return Convert.ToSingle(c); }
                catch { return 0f; }
            }
            return 0f;
        }
    }
}
