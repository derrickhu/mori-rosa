using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 漫画风 UGUI 构件工厂与全局反馈动效池（TextMeshPro SDF + 全按钮弹性反馈版）：
    /// - 统一创建九宫格面板、TMP SDF 锐利漫画文字（共享 Outline/Clean 材质保持合批）、果冻立体按钮（自动挂载 ComicButtonFeedback）
    /// </summary>
    public static class ForestUiWidgets
    {
        public static readonly Color32 InkDark = ForestUiDesignTokens.InkDark;
        public static readonly Color32 InkMuted = ForestUiDesignTokens.InkMuted;
        public static readonly Color32 CreamLight = new Color32(252, 246, 232, 255);
        public static readonly Color32 WarmGold = ForestUiDesignTokens.AccentGold;
        public static readonly Color32 LushGreen = ForestUiDesignTokens.AccentGreen;
        public static readonly Color32 AlertRed = ForestUiDesignTokens.AccentRed;

        public static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent, float padL = 0f, float padB = 0f, float padR = 0f, float padT = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padL, padB);
            rt.offsetMax = new Vector2(-padR, -padT);
            return rt;
        }

        public static Image MakeSlicedImage(string name, Transform parent, Sprite sprite, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast = true)
        {
            RectTransform rt = MakeRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = (sprite != null && sprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = raycast;
            return img;
        }

        public static Image MakeIcon(string name, Transform parent, Sprite sp, Vector2 pos, Vector2 size, Vector2? anchor = null, bool raycast = false)
        {
            Vector2 a = anchor ?? new Vector2(0.5f, 0.5f);
            RectTransform rt = MakeRect(name, parent, a, a, new Vector2(0.5f, 0.5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextAlignmentOptions ToTmpAlign(TextAnchor align)
        {
            switch (align)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }

        public static FontStyles ToTmpStyle(FontStyle style)
        {
            // MoriBold.ttf 本身已是 ExtraBold 漫画黑体，严禁再叠加合成 FontStyles.Bold 导致汉字内白糊成一团！
            switch (style)
            {
                case FontStyle.Italic:
                case FontStyle.BoldAndItalic:
                    return FontStyles.Italic;
                default:
                    return FontStyles.Normal;
            }
        }

        public static void SetComicOutline(TMP_Text txt, bool enabled)
        {
            if (txt == null) return;
            Material targetMat = enabled ? ForestComicUiSkin.UiTmpMatOutline : ForestComicUiSkin.UiTmpMatClean;
            if (targetMat != null && txt.fontSharedMaterial != targetMat)
                txt.fontSharedMaterial = targetMat;
        }

        public static void SetCrispButtonStyle(TMP_Text txt)
        {
            if (txt == null) return;
            Material targetMat = ForestComicUiSkin.UiTmpMatBtnCrisp;
            if (targetMat != null && txt.fontSharedMaterial != targetMat)
                txt.fontSharedMaterial = targetMat;
        }

        public static ComicButtonFeedback AttachButtonFeedback(Button btn, GameSfx sfx = GameSfx.UiClick, bool haptic = true)
        {
            if (btn == null) return null;
            var fb = btn.gameObject.GetComponent<ComicButtonFeedback>();
            if (fb == null) fb = btn.gameObject.AddComponent<ComicButtonFeedback>();
            fb.clickSfx = sfx;
            fb.lightHaptic = haptic;
            return fb;
        }

        public static TextMeshProUGUI MakeText(string name, Transform parent, string content, int fontSize, Color color,
            TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool outline = true, FontStyle style = FontStyle.Bold)
        {
            RectTransform rt = MakeRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            var txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset fontAsset = ForestComicUiSkin.UiTmpFont;
            if (fontAsset != null) txt.font = fontAsset;
            SetComicOutline(txt, outline);

            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = ToTmpStyle(style);
            txt.color = color;
            txt.alignment = ToTmpAlign(align);
            txt.enableWordWrapping = true;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.richText = true;
            txt.raycastTarget = false;
            return txt;
        }

        public static Button MakeJellyButton(string name, Transform parent, Sprite skin, string label, int fontSize,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, UnityAction onClick, out TextMeshProUGUI labelOut)
        {
            // 全域自动升级小号方形 "×" 关闭钮：彻底消灭长条 BtnRed 缩成 46×46 圆鼓红团的问题！
            bool useCustomCloseX = skin == ForestComicUiSkin.BtnRed
                && label == "×"
                && size.x <= 60f && size.y <= 60f
                && ForestComicUiSkin.BtnCloseX != null
                && ForestComicUiSkin.BtnCloseX != ForestComicUiSkin.BtnRed;

            // 全域自动升级小号方形 "+/-" 微调钮为硬朗切角金属底槽
            bool useSmallSquareSocket = !useCustomCloseX
                && skin == ForestComicUiSkin.BtnBlue
                && (label == "+" || label == "-")
                && size.x <= 56f && size.y <= 56f
                && ForestComicUiSkin.BuffSocket != null
                && ForestComicUiSkin.BuffSocket != ForestComicUiSkin.DarkPill;

            Sprite actualSkin = useCustomCloseX
                ? ForestComicUiSkin.BtnCloseX
                : (useSmallSquareSocket ? ForestComicUiSkin.BuffSocket : skin);
            Color tint = useSmallSquareSocket ? new Color32(158, 212, 255, 255) : Color.white;

            Image img = MakeSlicedImage(name, parent, actualSkin, tint, anchor, anchor, pivot, pos, size, true);
            if (useCustomCloseX || useSmallSquareSocket)
            {
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
            }
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cols = btn.colors;
            cols.highlightedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            cols.pressedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
            btn.colors = cols;
            if (onClick != null) btn.onClick.AddListener(onClick);
            AttachButtonFeedback(btn, useCustomCloseX ? GameSfx.UiBack : GameSfx.UiClick, true);

            float labelOffsetY = 0.5f;
            int effFont = size.y >= 62f
                ? Mathf.Max(fontSize, 24)
                : (size.y >= 46f ? Mathf.Max(fontSize, 21) : (size.y >= 36f ? Mathf.Max(fontSize, 19) : Mathf.Max(fontSize, 16)));
            labelOut = MakeText("Label", img.transform, useCustomCloseX ? "" : label, effFont, new Color32(255, 255, 252, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, labelOffsetY), new Vector2(-12f, -4f), outline: false);
            SetCrispButtonStyle(labelOut);
            if (!useCustomCloseX && (string.IsNullOrEmpty(label) || !label.Contains("\n")))
            {
                labelOut.enableWordWrapping = false;
                labelOut.enableAutoSizing = true;
                labelOut.fontSizeMin = Mathf.Max(14f, effFont - 5f);
                labelOut.fontSizeMax = effFont;
            }
            return btn;
        }

        /// <summary>
        /// 商业级标准同心圆角进度条：Sliced 圆角底槽 (ProgressTrack) + 同心圆角 Sliced Mask (ProgressFill) + 无圆角纯白 Filled 矩形 (SolidWhite)，
        /// 彻底杜绝 Unity Image.Type.Filled 无视九宫格把圆角横向拉成橄榄球尖头与三角漏边！
        /// </summary>
        public static Image MakeRoundedProgressBar(string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size,
            Color fillColor, out Image fillOut, float innerPad = 2f, Image.OriginHorizontal fillOrigin = Image.OriginHorizontal.Left)
        {
            Image track = MakeSlicedImage(name, parent, ForestComicUiSkin.ProgressTrack, Color.white,
                anchorMin, anchorMax, pivot, pos, size, false);

            Image maskImg = MakeSlicedImage("Mask", track.transform, ForestComicUiSkin.ProgressFill, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-innerPad * 2f, -innerPad * 2f), false);
            var mask = maskImg.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            RectTransform fillRt = Stretch("Fill", maskImg.transform);
            fillOut = fillRt.gameObject.AddComponent<Image>();
            fillOut.sprite = ForestComicUiSkin.SolidWhite;
            fillOut.color = fillColor;
            fillOut.type = Image.Type.Filled;
            fillOut.fillMethod = Image.FillMethod.Horizontal;
            fillOut.fillOrigin = (int)fillOrigin;
            fillOut.raycastTarget = false;
            return track;
        }

        // 方案 E · 清透溪水青蓝异形破框顶饰挂载器（木路牌 + 嫩芽 + 水滴 + 斜倾丝带标题牌 + 蕨叶自由探出面板上沿）
        public static Image MountShapedTopCap(Transform panelParent, float widthExtra = 10f, float capHeight = 148f, float riseAboveTop = 58f, bool asFirstSibling = false, string ribbonTag = null)
        {
            Sprite capSp = ForestComicUiSkin.ShapedTopCapAqua;
            if (capSp == null || panelParent == null) return null;
            RectTransform rt = MakeRect("ShapedTopCapAqua", panelParent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, riseAboveTop), new Vector2(widthExtra, capHeight));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = capSp;
            img.color = Color.white;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            if (asFirstSibling) rt.SetAsFirstSibling();

            if (!string.IsNullOrEmpty(ribbonTag))
            {
                // 精准贴合顶饰左上斜倾米白丝带的居中标题（深溪水青墨色 + 2.4° 俏皮漫画微倾）
                int fontSz = capHeight >= 130f ? 19 : 17;
                TextMeshProUGUI tag = MakeText("RibbonTag", rt, ribbonTag, fontSz, new Color32(18, 86, 100, 255), TextAnchor.MiddleCenter,
                    new Vector2(0.356f, 0.695f), new Vector2(0.356f, 0.695f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(142f, 32f), outline: false);
                tag.enableWordWrapping = false;
                tag.enableAutoSizing = true;
                tag.fontSizeMin = 13f;
                tag.fontSizeMax = fontSz;
                tag.rectTransform.localEulerAngles = new Vector3(0f, 0f, 2.4f);
            }
            return img;
        }

        /// <summary>在 uikit_header_bag 全屏横幅顶饰的斜倾米白丝带内居中贴合页面主标签。</summary>
        public static TextMeshProUGUI AttachHeaderBannerRibbonTag(Transform headerBanner, string ribbonTag)
        {
            if (headerBanner == null || string.IsNullOrEmpty(ribbonTag)) return null;
            TextMeshProUGUI tag = MakeText("BannerRibbonTag", headerBanner, ribbonTag, 20, new Color32(18, 86, 100, 255), TextAnchor.MiddleCenter,
                new Vector2(0.356f, 0.625f), new Vector2(0.356f, 0.625f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(148f, 34f), outline: false);
            tag.enableWordWrapping = false;
            tag.enableAutoSizing = true;
            tag.fontSizeMin = 14f;
            tag.fontSizeMax = 20f;
            tag.rectTransform.localEulerAngles = new Vector3(0f, 0f, 2.4f);
            return tag;
        }

        /// <summary>左下角标志性的红底圆角返回弯箭头按钮。</summary>
        public static Button MakeRedBackButton(Transform parent, UnityAction onClick, Vector2? customPos = null)
        {
            Vector2 pos = customPos ?? new Vector2(20f, 18f);
            Sprite sp = ForestComicUiSkin.GetUiArt("ww_btn_back_red", ForestComicUiSkin.GetArt("btn_back_red", ForestComicUiSkin.BtnRed));
            RectTransform rt = MakeRect("BtnBackRed", parent, Vector2.zero, Vector2.zero, Vector2.zero, pos, new Vector2(96f, 84f));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = (sp != ForestComicUiSkin.BtnRed);
            img.type = (sp == ForestComicUiSkin.BtnRed) ? Image.Type.Sliced : Image.Type.Simple;

            if (sp == ForestComicUiSkin.BtnRed)
            {
                MakeText("Arrow", rt, "←", 38, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);
            AttachButtonFeedback(btn, GameSfx.UiBack, true);
            return btn;
        }
    }

    /// <summary>
    /// 全局漫画白手套引导组件（呼吸弹跳 + 点击波纹圈）。
    /// </summary>
    public sealed class ComicGlovePointer
    {
        public readonly RectTransform Root;
        readonly RectTransform _handRt;
        readonly Image _rippleImg;
        float _t;

        public ComicGlovePointer(Transform parent, string name = "GlovePointer")
        {
            Root = ForestUiWidgets.MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
            var cg = Root.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            _rippleImg = ForestUiWidgets.MakeIcon("Ripple", Root, ForestComicUiSkin.WhiteSoftCircle, Vector2.zero, new Vector2(58f, 58f));
            Image hand = ForestUiWidgets.MakeIcon("Hand", Root, ForestComicUiSkin.GetArt("ico_glove", ForestComicUiSkin.RedDotBadge), new Vector2(20f, -24f), new Vector2(68f, 68f));
            _handRt = hand.rectTransform;
            Root.gameObject.SetActive(false);
        }

        public void ShowAt(Vector2 canvasPos, float dt)
        {
            if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
            Root.anchoredPosition = canvasPos;
            TickAnim(dt);
        }

        public void Hide()
        {
            if (Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        }

        public void TickAnim(float dt)
        {
            if (!Root.gameObject.activeSelf) return;
            _t += dt * 4.2f;
            float tap = Mathf.Sin(_t);
            _handRt.anchoredPosition = new Vector2(20f - tap * 5f, -24f + tap * 7f);
            float sc = 0.94f + tap * 0.08f;
            _handRt.localScale = new Vector3(sc, sc, 1f);

            float rip = Mathf.Repeat(_t * 0.35f, 1f);
            _rippleImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.35f, rip);
            _rippleImg.color = new Color(1f, 0.95f, 0.72f, (1f - rip) * 0.85f);
        }
    }
}
