using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 南岸溪流趣味垂钓全链路 UI（方案 E 清透溪水青蓝风格，对标《水世界》升级体验）：
    /// 1. 推镜实景垂钓操作台：居中大圆【甩杆/收线】主钮 + 完美提竿提示 + 同心圆角张力条 + 右下【升级 / 图鉴 / 自动】三键
    /// 2. 全屏稀有/史诗/传说鱼获揭晓仪式：旋转品质放射光束 + 弹性大鱼展示 + 体重/新发现/暴击倍率 + 鲜鱼铜币奖励
    /// 3. 【鱼竿强化】弹窗：30 级 6 阶进度条 + 加倍概率 / 加倍倍率 / 大鱼概率三卡实时 +Δ 预演 + 零卡顿连点强化
    /// 4. 【钓鱼图鉴】全屏页：20 种山溪奇鱼 4×5 半调品质卡（未解锁真实剪影）+ 点选鱼种详情条 + 积分里程碑补给箱
    /// </summary>
    public sealed partial class ForestSurvivalHud : MonoBehaviour
    {
        // --- 推镜垂钓主 HUD ---
        GameObject _fishingHud;
        bool _inFishingMode;
        int _fishPhase; // 0=待甩杆, 1=等咬钩, 2=咬钩搏斗收线
        float _fishWaitTimer;
        float _fishBiteElapsed;
        float _fishTension;
        bool _fishAuto;
        bool _fishPerfectHook;
        FishHookPreview _currentFishHook;
        Vector3 _savedPreFishCamPos;
        float _savedPreFishOrtho;

        TextMeshProUGUI _fishTopCountTxt, _fishTopRodTxt, _fishModeHintTxt, _fishBaitPillTxt;
        TextMeshProUGUI _fishBtnMainLbl, _fishAlertTxt, _fishFloatBannerTxt;
        Image _fishBtnRingImg, _fishBtnIcon, _fishTensionFill, _fishAlertBg;
        GameObject _fishTensionRoot, _fishAlertRoot, _fishFloatBannerRoot;
        float _fishFloatBannerTimer;
        float _fishBtnPunchTimer;
        RectTransform _fishCastBtnRt;

        // 底部三方钮（升级 / 图鉴 / 自动）
        GameObject _fishUpgradeDot, _fishCodexDot;
        Image _fishAutoCardBg;
        TextMeshProUGUI _fishAutoSubLbl;

        // --- 稀有鱼全屏揭晓仪式 ---
        GameObject _fishRevealOverlay;
        Image _fishRevealSunburst, _fishRevealFishImg;
        RectTransform _fishRevealFishRt;
        TextMeshProUGUI _fishRevealBadgeTxt, _fishRevealNameTxt, _fishRevealMetaTxt, _fishRevealRewardTxt;
        float _fishRevealTimer;
        float _fishRevealAutoDismissAt;
        const float FishRevealMinBlockSec = 0.35f;

        // --- 鱼竿强化弹窗 ---
        GameObject _fishRodModal;
        TextMeshProUGUI _rodTitleTxt, _rodTierSubTxt, _rodTierProgTxt;
        Image _rodTierFill;
        TextMeshProUGUI _rodCritValTxt, _rodCritDeltaTxt;
        TextMeshProUGUI _rodMultValTxt, _rodMultDeltaTxt;
        TextMeshProUGUI _rodBigValTxt, _rodBigDeltaTxt;
        TextMeshProUGUI _rodCostTxt, _rodBtnLbl;
        Button _rodUpgradeBtn;
        GameObject _rodUpgradeBtnDot;
        int _rodRapidTapStreak;
        float _rodLastTapTime;

        // --- 钓鱼图鉴全屏页 ---
        GameObject _fishCodexModal;
        TextMeshProUGUI _codexCollectHeaderTxt, _codexDetailStripTxt;
        TextMeshProUGUI _codexPtsTxt, _codexCrateStatusTxt;
        Image _codexPtsFill, _codexCrateImg, _codexCrateStatusBg;
        RectTransform _codexCrateRt;
        GameObject _codexCrateRedDot;
        readonly List<FishCodexCellRef> _codexCells = new List<FishCodexCellRef>(24);
        string _selectedCodexFishId;
        float _codexPulseClock;

        sealed class FishCodexCellRef
        {
            public FishSpeciesDef def;
            public Image frameImg;
            public Image fishImg;
            public TextMeshProUGUI nameTxt;
            public TextMeshProUGUI badgeTxt;
            public GameObject badgeRoot;
            public GameObject selectRing;
        }

        void BuildFishingPushInHud()
        {
            _fishingHud = ForestUiWidgets.Stretch("FishingPushInHud", _canvasRt).gameObject;

            float topY = -(_topSafePad + 16f);

            // 左上清透鱼篓数量 + 当前鱼竿阶位胶囊
            Image topPill = ForestUiWidgets.MakeSlicedImage("FishTopPill", _fishingHud.transform, ForestComicUiSkin.DarkPill, new Color(1f, 1f, 1f, 0.90f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, topY), new Vector2(318f, 48f), false);
            ForestUiWidgets.MakeIcon("FishIco", topPill.transform, ForestComicUiSkin.GetArt("ico_fish", ForestComicUiSkin.ResIcon(SurvRes.Fish)),
                new Vector2(-128f, 0f), new Vector2(38f, 38f));
            _fishTopCountTxt = ForestUiWidgets.MakeText("CountTxt", topPill.transform, "鲜鱼: 0", 20, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(-54f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_fishTopCountTxt);
            _fishTopRodTxt = ForestUiWidgets.MakeText("RodTxt", topPill.transform, "Lv.1 竹木竿", 17, ForestComicUiSkin.AccentGold, TextAnchor.MiddleRight,
                new Vector2(0.45f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(-14f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_fishTopRodTxt);

            // 左上次级提示条：清晰传达手动垂钓翻倍珍稀优势
            Image hintPill = ForestUiWidgets.MakeSlicedImage("FishModeHintPill", _fishingHud.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.14f, 0.34f, 0.44f, 0.80f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, topY - 56f), new Vector2(318f, 32f), false);
            _fishModeHintTxt = ForestUiWidgets.MakeText("HintTxt", hintPill.transform, "手动垂钓 · 大鱼概率翻倍 · 可钓传说鱼", 15, new Color32(232, 250, 255, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 0f), outline: false);

            // 左上第 3 行：万能鱼饵轻体力条 + 【鱼市/补饵】直达按钮
            Image baitPill = ForestUiWidgets.MakeSlicedImage("FishBaitPill", _fishingHud.transform, ForestComicUiSkin.DarkPill, new Color32(24, 38, 56, 232),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, topY - 96f), new Vector2(174f, 40f), false);
            _fishBaitPillTxt = ForestUiWidgets.MakeText("BaitTxt", baitPill.transform, "鱼饵: 15/20", 17, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, 0f), outline: true);

            ForestUiWidgets.MakeJellyButton("BtnFishMarket", _fishingHud.transform, ForestComicUiSkin.BtnGreen, "鱼市 / 补饵", 16,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(202f, topY - 96f), new Vector2(134f, 40f),
                OpenFishMarketModal, out _);

            // 咬钩实时警示胶囊（位于大圆钮上方，按稀有度变色）
            _fishAlertBg = ForestUiWidgets.MakeSlicedImage("FishAlertPill", _fishingHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(36, 134, 214, 245),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 342f + _bottomSafePad), new Vector2(360f, 44f), false);
            _fishAlertTxt = ForestUiWidgets.MakeText("AlertTxt", _fishAlertBg.transform, "咬钩了！快速点击收线！", 21, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-18f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_fishAlertTxt);
            _fishAlertRoot = _fishAlertBg.gameObject;

            // 普通鱼获/暴击/完美提竿轻量弹字浮条
            Image floatBg = ForestUiWidgets.MakeSlicedImage("FishFloatBanner", _fishingHud.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.08f, 0.16f, 0.24f, 0.86f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 136f), new Vector2(390f, 46f), false);
            _fishFloatBannerTxt = ForestUiWidgets.MakeText("FloatTxt", floatBg.transform, "", 22, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_fishFloatBannerTxt);
            _fishFloatBannerRoot = floatBg.gameObject;
            _fishFloatBannerRoot.SetActive(false);

            // 居中大圆【甩杆 / 收线】核心交互钮（参考《水世界》亮蓝大圆钮清爽手绘风）
            _fishCastBtnRt = ForestUiWidgets.MakeRect("BtnCastReel", _fishingHud.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 224f + _bottomSafePad), new Vector2(168f, 168f));
            Image castFillDisc = ForestUiWidgets.MakeIcon("FillDisc", _fishCastBtnRt, ForestComicUiSkin.WhiteSoftCircle,
                new Vector2(0f, 6f), new Vector2(142f, 142f));
            castFillDisc.color = new Color32(74, 178, 232, 235);
            castFillDisc.raycastTarget = false;
            _fishBtnRingImg = _fishCastBtnRt.gameObject.AddComponent<Image>();
            _fishBtnRingImg.sprite = ForestComicUiSkin.GetArt("ui_skill_socket_leader", ForestComicUiSkin.CircleActionRing);
            _fishBtnRingImg.preserveAspect = true;
            Button castBtn = _fishCastBtnRt.gameObject.AddComponent<Button>();
            castBtn.targetGraphic = _fishBtnRingImg;
            ForestUiWidgets.AttachButtonFeedback(castBtn, GameSfx.UiClick, haptic: true);
            _fishBtnIcon = ForestUiWidgets.MakeIcon("Ico", _fishCastBtnRt, ForestComicUiSkin.GetArt("ico_fish_rod_upgrade", ForestComicUiSkin.GetArt("ico_fish_cast")),
                new Vector2(0f, 16f), new Vector2(82f, 82f));
            _fishBtnIcon.raycastTarget = false;
            _fishBtnMainLbl = ForestUiWidgets.MakeText("Lbl", _fishCastBtnRt, "甩杆", 26, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(128f, 34f), outline: true);
            _fishBtnMainLbl.enableWordWrapping = false;
            _fishBtnMainLbl.raycastTarget = false;
            castBtn.onClick.AddListener(OnFishingMainBtnClicked);

            // 搏斗收线同心圆角张力进度条（位于大圆钮正下方，零拉伸变形）
            Image tensionTrack = ForestUiWidgets.MakeRoundedProgressBar("FishTensionBar", _fishingHud.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 126f + _bottomSafePad), new Vector2(268f, 22f),
                new Color32(46, 204, 113, 255), out _fishTensionFill, innerPad: 3f);
            _fishTensionRoot = tensionTrack.gameObject;
            _fishTensionRoot.SetActive(false);

            // 左下角红色手绘返回弯箭头
            float footY = 20f + _bottomSafePad;
            ForestUiWidgets.MakeRedBackButton(_fishingHud.transform, ExitFishingMode, new Vector2(20f, footY));

            // 右下角 3 枚清透手绘功能方钮：【升级】【图鉴】【自动】（对标《水世界》布局 + 方案 E 溪水风）
            MakeFishingDockIconBtn("BtnFishRodUpgrade", _fishingHud.transform, new Vector2(-224f, footY),
                ForestComicUiSkin.GetArt("ico_fish_rod_upgrade", ForestComicUiSkin.GetArt("ico_fish_cast")),
                "升级", OpenFishRodUpgradeModal, out _, out _, out _fishUpgradeDot);

            MakeFishingDockIconBtn("BtnFishCodex", _fishingHud.transform, new Vector2(-122f, footY),
                ForestComicUiSkin.GetArt("ico_fish_codex", ForestComicUiSkin.GetArt("ico_fish")),
                "图鉴", OpenFishCodexModal, out _, out _, out _fishCodexDot);

            MakeFishingDockIconBtn("BtnFishAuto", _fishingHud.transform, new Vector2(-20f, footY),
                ForestComicUiSkin.GetArt("ico_fish_auto", ForestComicUiSkin.GetArt("ico_gear")),
                "自动", ToggleFishingAuto, out _fishAutoCardBg, out _fishAutoSubLbl, out _);

            // 右上静音开关（避让微信右上胶囊）
            AttachCompactAudioButton(_fishingHud.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -(_capsuleClearPad + 16f)), new Vector2(58f, 54f), showSubLabel: false);

            // 构建三大子界面（全屏稀有揭晓 / 鱼竿强化弹窗 / 钓鱼图鉴全屏页）
            BuildFishCatchRevealOverlay();
            BuildFishRodUpgradeModal();
            BuildFishCodexModal();

            _fishingHud.SetActive(false);
        }

        void MakeFishingDockIconBtn(string name, Transform parent, Vector2 bottomRightPos, Sprite iconSp, string label,
            UnityEngine.Events.UnityAction onClick, out Image bgOut, out TextMeshProUGUI lblOut, out GameObject redDotOut)
        {
            bgOut = ForestUiWidgets.MakeSlicedImage(name, parent, ForestComicUiSkin.ParchmentPanel, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), bottomRightPos, new Vector2(90f, 90f), true);
            Button btn = bgOut.gameObject.AddComponent<Button>();
            btn.targetGraphic = bgOut;
            btn.onClick.AddListener(onClick);
            ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: true);

            Image ico = ForestUiWidgets.MakeIcon("Ico", bgOut.transform, iconSp, new Vector2(0f, 10f), new Vector2(56f, 56f));
            ico.raycastTarget = false;

            lblOut = ForestUiWidgets.MakeText("Lbl", bgOut.transform, label, 18, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-6f, 24f), outline: false);
            lblOut.enableWordWrapping = false;

            Image dot = ForestUiWidgets.MakeIcon("RedDot", bgOut.transform, ForestComicUiSkin.RedDotBadge,
                new Vector2(-4f, -4f), new Vector2(28f, 28f), new Vector2(1f, 1f));
            redDotOut = dot.gameObject;
            redDotOut.SetActive(false);
        }

        // =====================================================================
        // 全屏稀有/史诗/传说鱼获揭晓仪式（深海聚光暗幕 + 旋转品质放射光 + 弹性大鱼 + 奖励）
        // =====================================================================
        void BuildFishCatchRevealOverlay()
        {
            RectTransform maskRt = ForestUiWidgets.Stretch("FishCatchRevealOverlay", _fishingHud.transform);
            Image maskImg = maskRt.gameObject.AddComponent<Image>();
            maskImg.color = new Color(0.04f, 0.09f, 0.16f, 0.82f);
            maskImg.raycastTarget = true;
            Button maskBtn = maskRt.gameObject.AddComponent<Button>();
            maskBtn.transition = Selectable.Transition.None;
            maskBtn.onClick.AddListener(OnFishRevealDismissClicked);
            _fishRevealOverlay = maskRt.gameObject;

            _fishRevealSunburst = ForestUiWidgets.MakeIcon("Sunburst", _fishRevealOverlay.transform, ForestComicUiSkin.Sunburst,
                new Vector2(0f, 52f), new Vector2(820f, 820f));
            _fishRevealSunburst.raycastTarget = false;

            _fishRevealBadgeTxt = ForestUiWidgets.MakeText("BadgeTxt", _fishRevealOverlay.transform, "★ 稀有新发现！", 26, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 290f), new Vector2(560f, 44f), outline: true);

            _fishRevealNameTxt = ForestUiWidgets.MakeText("FishNameTxt", _fishRevealOverlay.transform, "溪涧虎鱼", 46, new Color32(106, 214, 255, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 224f), new Vector2(580f, 68f), outline: true);

            _fishRevealFishImg = ForestUiWidgets.MakeIcon("FishSprite", _fishRevealOverlay.transform, ForestComicUiSkin.GetArt("fish_r03", ForestComicUiSkin.GetArt("ico_fish")),
                new Vector2(0f, 44f), new Vector2(360f, 360f));
            _fishRevealFishImg.raycastTarget = false;
            _fishRevealFishRt = _fishRevealFishImg.rectTransform;

            _fishRevealMetaTxt = ForestUiWidgets.MakeText("MetaTxt", _fishRevealOverlay.transform, "重量 4.2 kg · 图鉴积分 +10", 22, new Color32(236, 248, 255, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -142f), new Vector2(600f, 40f), outline: true);

            Image rewardPill = ForestUiWidgets.MakeSlicedImage("RewardPill", _fishRevealOverlay.transform, ForestComicUiSkin.DarkPill, new Color(0.08f, 0.16f, 0.26f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -210f), new Vector2(440f, 64f), false);
            ForestUiWidgets.MakeIcon("FishRwIco", rewardPill.transform, ForestComicUiSkin.GetArt("ico_fish", ForestComicUiSkin.ResIcon(SurvRes.Fish)),
                new Vector2(-170f, 0f), new Vector2(44f, 44f));
            _fishRevealRewardTxt = ForestUiWidgets.MakeText("RewardTxt", rewardPill.transform, "奖励：鲜鱼 ×16  ·  铜币 +26", 24, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-42f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_fishRevealRewardTxt);

            ForestUiWidgets.MakeText("TapCloseHint", _fishRevealOverlay.transform, "点击空白区域继续垂钓", 20, new Color(0.84f, 0.92f, 0.98f, 0.90f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -296f), new Vector2(400f, 36f), outline: false);

            _fishRevealOverlay.SetActive(false);
        }

        void ShowFishCatchReveal(FishCatchOutcome outcome)
        {
            if (_fishRevealOverlay == null || outcome.species == null) return;
            FishSpeciesDef sp = outcome.species;
            _fishRevealTimer = 0f;
            _fishRevealAutoDismissAt = outcome.isManual ? 0f : 2.2f;

            Color rayCol;
            Color nameCol;
            string rarityTag = ForestSurvivalSim.GetFishRarityLabel(sp.rarity);
            if (sp.rarity == FishRarity.Legendary)
            {
                rayCol = new Color(1.00f, 0.82f, 0.22f, 0.92f);
                nameCol = new Color32(255, 224, 96, 255);
            }
            else if (sp.rarity == FishRarity.Epic)
            {
                rayCol = new Color(0.76f, 0.36f, 1.00f, 0.85f);
                nameCol = new Color32(224, 152, 255, 255);
            }
            else
            {
                rayCol = new Color(0.24f, 0.72f, 1.00f, 0.82f);
                nameCol = new Color32(104, 218, 255, 255);
            }

            _fishRevealSunburst.color = rayCol;
            _fishRevealNameTxt.text = sp.name;
            _fishRevealNameTxt.color = nameCol;

            string badge = outcome.isNewDiscovery
                ? $"★ {rarityTag} · 图鉴新发现！★"
                : (outcome.isNewWeightRecord ? $"★ {rarityTag} · 刷新重量纪录！★" : $"★ 钓获{rarityTag}奇鱼！★");
            if (outcome.isCritMultiplier)
                badge += $"  暴击 ×{outcome.critMultiplierPct}%";
            _fishRevealBadgeTxt.text = badge;

            Sprite fishSp = ForestComicUiSkin.GetArt(sp.spriteKey, ForestComicUiSkin.GetArt("ico_fish"));
            _fishRevealFishImg.sprite = fishSp;
            _fishRevealFishRt.localScale = Vector3.one * 0.25f;
            _fishRevealFishRt.localEulerAngles = Vector3.zero;

            string ptsNote = outcome.codexPointsDelta > 0
                ? $" · <color=#FFE878>图鉴积分 +{outcome.codexPointsDelta}</color>"
                : (outcome.isPerfectHook ? " · <color=#8EFFA8>完美提竿加成</color>" : "");
            _fishRevealMetaTxt.text = $"重量 {outcome.weightKg:F1} kg{ptsNote}";
            _fishRevealRewardTxt.text = $"奖励：鲜鱼 <color=#FFE878>×{outcome.totalFishYield}</color>  铜币 <color=#9EFFAA>+{outcome.bonusCoins}</color>";

            if (_fishingHud != null) _fishingHud.transform.SetAsLastSibling();
            _fishRevealOverlay.SetActive(true);
            _fishRevealOverlay.transform.SetAsLastSibling();
        }

        void OnFishRevealDismissClicked()
        {
            if (_fishRevealTimer < FishRevealMinBlockSec) return;
            _fishRevealOverlay.SetActive(false);
            SyncFishingUiState();
        }

        // =====================================================================
        // 【鱼竿强化】弹窗（方案 E 清透溪水青蓝 + 3 维数值 + 零卡顿连点强化）
        // =====================================================================
        void BuildFishRodUpgradeModal()
        {
            _fishRodModal = MakeModalMask("FishRodUpgradeModal", 0.62f, CloseFishRodUpgradeModal);
            _fishRodModal.transform.SetParent(_fishingHud.transform, false);

            Image shell = ForestUiWidgets.MakeSlicedImage("RodShell", _fishRodModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(636f, 648f), true);
            ForestUiWidgets.MountShapedTopCap(shell.transform, widthExtra: 14f, capHeight: 146f, riseAboveTop: 58f, ribbonTag: "鱼竿强化");

            ForestUiWidgets.MakeJellyButton("BtnClose", shell.transform, ForestComicUiSkin.BtnRed, "×", 26,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(14f, 22f), new Vector2(56f, 56f), CloseFishRodUpgradeModal, out _);

            _rodTitleTxt = ForestUiWidgets.MakeText("RodTitle", shell.transform, "钓鱼等级 Lv.1 · 山林竹木竿", 27, ForestComicUiSkin.InkHeaderLight, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-60f, 40f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_rodTitleTxt);

            // 冰川白呼吸内衬纸底
            Image body = ForestUiWidgets.MakeSlicedImage("RodBody", shell.transform, ForestComicUiSkin.ParchmentPanel, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
            body.rectTransform.offsetMin = new Vector2(18f, 18f);
            body.rectTransform.offsetMax = new Vector2(-18f, -74f);

            // 鱼竿进阶进度条（同心圆角零变形）
            _rodTierSubTxt = ForestUiWidgets.MakeText("TierSub", body.transform, "距离进阶【韧性碳素竿】", 19, ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(-140f, 28f), outline: false);
            _rodTierProgTxt = ForestUiWidgets.MakeText("TierProg", body.transform, "1/5", 19, ForestComicUiSkin.InkDark, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -18f), new Vector2(-140f, 28f), outline: false);

            ForestUiWidgets.MakeRoundedProgressBar("RodTierBar", body.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(-44f, 24f),
                new Color32(52, 188, 212, 255), out _rodTierFill, innerPad: 3f);

            ForestUiWidgets.MakeText("CurEffLbl", body.transform, "当前效果", 21, ForestComicUiSkin.InkMuted, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(-24f, 30f), outline: false);

            // 3 列等宽属性卡片：加倍概率 / 加倍倍率 / 大鱼概率
            MakeRodStatCard(body.transform, "加倍概率", -186f, out _rodCritValTxt, out _rodCritDeltaTxt);
            MakeRodStatCard(body.transform, "加倍倍率", 0f, out _rodMultValTxt, out _rodMultDeltaTxt);
            MakeRodStatCard(body.transform, "大鱼概率", 186f, out _rodBigValTxt, out _rodBigDeltaTxt);

            // 手动加成轻提示
            Image tipStrip = ForestUiWidgets.MakeSlicedImage("TipStrip", body.transform, ForestComicUiSkin.SubSlot, new Color(0.92f, 0.98f, 1f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 148f), new Vector2(-36f, 44f), false);
            ForestUiWidgets.MakeText("TipTxt", tipStrip.transform, "手动垂钓触发完美提竿 · 大鱼率翻倍 · 6竿必出珍稀鱼", 17, new Color32(28, 102, 126, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f), outline: false);

            // 消耗行 + 金色强化主 CTA
            RectTransform costRow = ForestUiWidgets.MakeRect("CostRow", body.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 98f), new Vector2(300f, 38f));
            ForestUiWidgets.MakeIcon("CoinIco", costRow, ForestComicUiSkin.GetUiArt("ww_coin", ForestComicUiSkin.GetArt("ico_coin")),
                new Vector2(-72f, 0f), new Vector2(34f, 34f));
            _rodCostTxt = ForestUiWidgets.MakeText("CostTxt", costRow, "120 / 50", 23, ForestComicUiSkin.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-46f, 0f), new Vector2(210f, 34f), outline: false);

            _rodUpgradeBtn = ForestUiWidgets.MakeJellyButton("BtnDoUpgradeRod", body.transform, ForestComicUiSkin.BtnOrange, "强化", 28,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(276f, 74f), OnRodUpgradeClicked, out _rodBtnLbl);
            Image upDot = ForestUiWidgets.MakeIcon("UpDot", _rodUpgradeBtn.transform, ForestComicUiSkin.RedDotBadge,
                new Vector2(-6f, -6f), new Vector2(30f, 30f), new Vector2(1f, 1f));
            _rodUpgradeBtnDot = upDot.gameObject;

            _fishRodModal.SetActive(false);
        }

        void MakeRodStatCard(Transform parent, string title, float xPos, out TextMeshProUGUI valOut, out TextMeshProUGUI deltaOut)
        {
            Image card = ForestUiWidgets.MakeSlicedImage("Stat_" + title, parent, ForestComicUiSkin.SubSlot, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(xPos, -134f), new Vector2(174f, 210f), false);

            ForestUiWidgets.MakeText("Title", card.transform, title, 20, ForestComicUiSkin.InkMuted, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-12f, 30f), outline: false);

            valOut = ForestUiWidgets.MakeText("Val", card.transform, "0%", 32, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(-12f, 44f), outline: false);

            deltaOut = ForestUiWidgets.MakeText("Delta", card.transform, "+2%", 23, ForestComicUiSkin.AccentGreen, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(-12f, 34f), outline: false);
        }

        public void OpenFishRodUpgradeModal()
        {
            if (_fishRodModal == null) return;
            CloseFishingSubModals();
            _fishRodModal.SetActive(true);
            _fishRodModal.transform.SetAsLastSibling();
            RefreshFishRodUpgradeModal();
        }

        void CloseFishRodUpgradeModal()
        {
            if (_fishRodModal != null) _fishRodModal.SetActive(false);
            SyncFishingUiState();
        }

        void RefreshFishRodUpgradeModal()
        {
            if (_fishRodModal == null) return;
            int lv = _sim.FishRodLevel;
            bool isMax = lv >= ForestSurvivalSim.MaxFishRodLevel;
            string tierName = ForestSurvivalSim.GetFishRodTierTitle(lv);

            _rodTitleTxt.text = $"钓鱼等级 Lv.{lv} · {tierName}";
            int stepInTier = ((lv - 1) % 5) + 1;
            int nextTierLv = ((lv - 1) / 5 + 1) * 5 + 1;
            if (isMax)
            {
                _rodTierSubTxt.text = "已达最高阶【传奇深潭王竿】";
                _rodTierProgTxt.text = "MAX";
                _rodTierFill.fillAmount = 1f;
            }
            else if (nextTierLv > ForestSurvivalSim.MaxFishRodLevel)
            {
                _rodTierSubTxt.text = "冲刺满级鱼竿巅峰";
                _rodTierProgTxt.text = $"{stepInTier}/5";
                _rodTierFill.fillAmount = stepInTier / 5f;
            }
            else
            {
                _rodTierSubTxt.text = $"进阶预览：【{ForestSurvivalSim.GetFishRodTierTitle(nextTierLv)}】";
                _rodTierProgTxt.text = $"{stepInTier}/5";
                _rodTierFill.fillAmount = stepInTier / 5f;
            }

            _rodCritValTxt.text = $"{ForestSurvivalSim.GetRodCritChancePct(lv)}%";
            _rodMultValTxt.text = $"{ForestSurvivalSim.GetRodCritMultiplierPct(lv)}%";
            _rodBigValTxt.text = $"{ForestSurvivalSim.GetRodBigFishChancePct(lv):0.0}%";

            if (isMax)
            {
                _rodCritDeltaTxt.text = "已满级";
                _rodMultDeltaTxt.text = "已满级";
                _rodBigDeltaTxt.text = "已满级";
                _rodCritDeltaTxt.color = ForestComicUiSkin.InkMuted;
                _rodMultDeltaTxt.color = ForestComicUiSkin.InkMuted;
                _rodBigDeltaTxt.color = ForestComicUiSkin.InkMuted;
                _rodCostTxt.text = "已满级";
                _rodCostTxt.color = ForestComicUiSkin.InkMuted;
                _rodBtnLbl.text = "已满级";
                _rodUpgradeBtn.interactable = false;
                _rodUpgradeBtnDot.SetActive(false);
            }
            else
            {
                int dCrit = ForestSurvivalSim.GetRodCritChancePct(lv + 1) - ForestSurvivalSim.GetRodCritChancePct(lv);
                int dMult = ForestSurvivalSim.GetRodCritMultiplierPct(lv + 1) - ForestSurvivalSim.GetRodCritMultiplierPct(lv);
                float dBig = ForestSurvivalSim.GetRodBigFishChancePct(lv + 1) - ForestSurvivalSim.GetRodBigFishChancePct(lv);
                _rodCritDeltaTxt.text = $"+{dCrit}%";
                _rodMultDeltaTxt.text = $"+{dMult}%";
                _rodBigDeltaTxt.text = $"+{dBig:F1}%";
                _rodCritDeltaTxt.color = ForestComicUiSkin.AccentGreen;
                _rodMultDeltaTxt.color = ForestComicUiSkin.AccentGreen;
                _rodBigDeltaTxt.color = ForestComicUiSkin.AccentGreen;

                int cost = ForestSurvivalSim.GetRodUpgradeCoinCost(lv);
                bool canAfford = _sim.Coins >= cost;
                _rodCostTxt.text = $"{FormatEconCount(_sim.Coins)} / {cost}";
                _rodCostTxt.color = canAfford ? ForestComicUiSkin.InkDark : ForestComicUiSkin.AccentRed;
                _rodBtnLbl.text = canAfford ? "强化" : "铜币不足";
                _rodUpgradeBtn.interactable = true;
                _rodUpgradeBtnDot.SetActive(canAfford);
            }
        }

        void OnRodUpgradeClicked()
        {
            if (_sim.TryUpgradeFishRod(out string msg))
            {
                float now = Time.unscaledTime;
                _rodRapidTapStreak = (now - _rodLastTapTime < 0.85f) ? Mathf.Min(8, _rodRapidTapStreak + 1) : 0;
                _rodLastTapTime = now;
                ForestAudioManager.PlayPitched(GameSfx.UpgradeBurst, 0.96f + _rodRapidTapStreak * 0.055f, 0.88f, 0.05f);
                RefreshFishRodUpgradeModal();
                SyncFishingUiState();
                ShowCenterToast(msg);
            }
            else
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.82f, 0.03f, 0.12f);
                ShowCenterToast(msg);
            }
        }

        // =====================================================================
        // 【钓鱼图鉴】全屏页（20 种山溪奇鱼 4×5 剪影/半调卡 + 积分补给箱）
        // =====================================================================
        void BuildFishCodexModal()
        {
            RectTransform rootRt = ForestUiWidgets.Stretch("FishCodexFullModal", _canvasRt);
            rootRt.SetParent(_fishingHud.transform, false);
            var backdrop = rootRt.gameObject.AddComponent<Image>();
            backdrop.color = ForestComicUiSkin.PageBackdropAqua;
            backdrop.raycastTarget = true;
            _fishCodexModal = rootRt.gameObject;

            // 方案 E 顶部清透溪水青蓝异形横幅（避开刘海与右上微信胶囊）
            Image topBar = ForestUiWidgets.MakeSlicedImage("CodexHeader", rootRt, ForestComicUiSkin.GetUiArt("uikit_header_bag", ForestComicUiSkin.WwHeaderShell), Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 152f + _topSafePad), false);
            topBar.type = Image.Type.Simple;
            ForestUiWidgets.AttachHeaderBannerRibbonTag(topBar.transform, "溪流奇鱼");

            TextMeshProUGUI titleTxt = ForestUiWidgets.MakeText("CodexTitle", topBar.transform, "钓鱼图鉴", 32, ForestComicUiSkin.InkHeaderLight, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -(76f + _topSafePad)), new Vector2(170f, 46f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(titleTxt);

            Image cntPill = ForestUiWidgets.MakeSlicedImage("CodexCntPill", topBar.transform, ForestComicUiSkin.SlimDarkPill, new Color(1f, 1f, 1f, 0.92f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(196f, -(80f + _topSafePad)), new Vector2(168f, 38f), false);
            _codexCollectHeaderTxt = ForestUiWidgets.MakeText("CntTxt", cntPill.transform, "已收集 0/20", 18, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_codexCollectHeaderTxt);

            // 主体手绘断线漫画纸框
            Image brokenFrame = ForestUiWidgets.MakeSlicedImage("CodexBrokenSheet", rootRt, ForestComicUiSkin.WwBrokenFrame, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            brokenFrame.pixelsPerUnitMultiplier = 1.0f;
            brokenFrame.rectTransform.offsetMin = new Vector2(16f, 198f + _bottomSafePad);
            brokenFrame.rectTransform.offsetMax = new Vector2(-16f, -(156f + _topSafePad));

            // 4 列滚动网格视口
            RectTransform scrollVp = ForestUiWidgets.Stretch("CodexScrollVp", brokenFrame.transform, 18f, 16f, 18f, 16f);
            var vpImg = scrollVp.gameObject.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.01f);
            scrollVp.gameObject.AddComponent<RectMask2D>();

            RectTransform contentRt = ForestUiWidgets.MakeRect("CodexGridContent", scrollVp,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1080f));
            var grid = contentRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.cellSize = new Vector2(158f, 192f);
            grid.spacing = new Vector2(10f, 14f);
            grid.padding = new RectOffset(8, 8, 8, 16);
            grid.childAlignment = TextAnchor.UpperCenter;
            var csf = contentRt.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollVp.gameObject.AddComponent<ScrollRect>();
            sr.viewport = scrollVp;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.elasticity = 0.12f;
            sr.scrollSensitivity = 28f;

            _codexCells.Clear();
            for (int i = 0; i < ForestSurvivalSim.FishCatalog.Length; i++)
            {
                FishSpeciesDef def = ForestSurvivalSim.FishCatalog[i];
                RectTransform cellRt = ForestUiWidgets.MakeRect("FishCell_" + def.id, contentRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(158f, 192f));

                Image frameImg = ForestUiWidgets.MakeSlicedImage("Frame", cellRt, ForestComicUiSkin.ClippedCardGrey, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(152f, 152f), true);
                frameImg.type = Image.Type.Simple;
                frameImg.preserveAspect = true;

                Button btn = frameImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = frameImg;
                FishSpeciesDef captured = def;
                btn.onClick.AddListener(() => OnCodexFishCellClicked(captured));
                ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: false);

                Image fishImg = ForestUiWidgets.MakeIcon("FishSprite", frameImg.transform, ForestComicUiSkin.GetArt(def.spriteKey, ForestComicUiSkin.GetArt("ico_fish")),
                    Vector2.zero, new Vector2(124f, 124f));
                fishImg.raycastTarget = false;

                Image selRing = ForestUiWidgets.MakeSlicedImage("SelRing", frameImg.transform, ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), false);
                selRing.gameObject.SetActive(false);

                Image badgePill = ForestUiWidgets.MakeSlicedImage("CntBadge", frameImg.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.08f, 0.16f, 0.24f, 0.86f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(54f, 24f), false);
                TextMeshProUGUI badgeTxt = ForestUiWidgets.MakeText("BTxt", badgePill.transform, "×1", 14, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);

                TextMeshProUGUI nameTxt = ForestUiWidgets.MakeText("Name", cellRt, "???", 18, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(0f, 30f), outline: false);
                nameTxt.enableWordWrapping = false;

                _codexCells.Add(new FishCodexCellRef
                {
                    def = def,
                    frameImg = frameImg,
                    fishImg = fishImg,
                    nameTxt = nameTxt,
                    badgeTxt = badgeTxt,
                    badgeRoot = badgePill.gameObject,
                    selectRing = selRing.gameObject,
                });
            }

            // 鱼种点选轻详情条（位于图鉴网格与底栏之间，一眼看体重纪录与栖息说明）
            Image detailStrip = ForestUiWidgets.MakeSlicedImage("CodexDetailStrip", rootRt, ForestComicUiSkin.SubSlot, new Color(0.96f, 0.99f, 1f, 0.96f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 144f + _bottomSafePad), new Vector2(-32f, 44f), false);
            _codexDetailStripTxt = ForestUiWidgets.MakeText("DetailTxt", detailStrip.transform, "点击已解锁奇鱼查看重量纪录 · 手动垂钓可邂逅史诗与传说鱼王", 17, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, 0f), outline: false);
            _codexDetailStripTxt.enableWordWrapping = false;
            _codexDetailStripTxt.enableAutoSizing = true;
            _codexDetailStripTxt.fontSizeMin = 13f;
            _codexDetailStripTxt.fontSizeMax = 17f;

            // 底部清透积分里程碑与补给箱底栏
            Image footer = ForestUiWidgets.MakeSlicedImage("CodexFooter", rootRt, ForestComicUiSkin.SolidWhite, ForestComicUiSkin.FooterAiryAqua,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 134f + _bottomSafePad), true);
            Image topHair = ForestUiWidgets.MakeSlicedImage("FooterHairline", footer.transform, ForestComicUiSkin.SolidWhite, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f), false);
            topHair.raycastTarget = false;

            float fY = 20f + _bottomSafePad;
            ForestUiWidgets.MakeRedBackButton(footer.transform, CloseFishCodexModal, new Vector2(20f, fY));

            // 中央图鉴积分同心圆角进度条 + 稀有/史诗/传说分值图例
            ForestUiWidgets.MakeText("PtsLbl", footer.transform, "图鉴积分", 18, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-8f, fY + 76f), new Vector2(240f, 26f), outline: false);

            Image ptsBar = ForestUiWidgets.MakeRoundedProgressBar("CodexPtsBar", footer.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-8f, fY + 40f), new Vector2(360f, 30f),
                new Color32(46, 204, 113, 255), out _codexPtsFill, innerPad: 3f);
            _codexPtsTxt = ForestUiWidgets.MakeText("PtsVal", ptsBar.transform, "0/20", 19, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            ForestUiWidgets.MakeText("PtsLegend", footer.transform,
                "<color=#2486D6>稀有+10</color>  ·  <color=#8A38C4>史诗+20</color>  ·  <color=#D68212>传说+30</color>", 17, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-8f, fY + 8f), new Vector2(380f, 26f), outline: false);

            // 右侧里程碑补给箱（满分解锁可领取！）
            _codexCrateRt = ForestUiWidgets.MakeRect("BtnCodexCrate", footer.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, fY + 12f), new Vector2(106f, 106f));
            _codexCrateImg = _codexCrateRt.gameObject.AddComponent<Image>();
            _codexCrateImg.sprite = ForestComicUiSkin.GetArt("ico_fish_crate", ForestComicUiSkin.GetArt("ico_choice_crate"));
            _codexCrateImg.preserveAspect = true;
            Button crateBtn = _codexCrateRt.gameObject.AddComponent<Button>();
            crateBtn.targetGraphic = _codexCrateImg;
            crateBtn.onClick.AddListener(OnFishCodexCrateClicked);
            ForestUiWidgets.AttachButtonFeedback(crateBtn, GameSfx.UiClick, haptic: true);

            Image crateDot = ForestUiWidgets.MakeIcon("CrateDot", _codexCrateRt, ForestComicUiSkin.RedDotBadge,
                new Vector2(-4f, -4f), new Vector2(28f, 28f), new Vector2(1f, 1f));
            _codexCrateRedDot = crateDot.gameObject;

            _codexCrateStatusBg = ForestUiWidgets.MakeSlicedImage("CrateTag", _codexCrateRt, ForestComicUiSkin.SlimDarkPill, new Color32(28, 168, 92, 245),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(96f, 28f), false);
            _codexCrateStatusTxt = ForestUiWidgets.MakeText("TagTxt", _codexCrateStatusBg.transform, "可领取", 16, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_codexCrateStatusTxt);

            _fishCodexModal.SetActive(false);
        }

        public void OpenFishCodexModal()
        {
            if (_fishCodexModal == null) return;
            CloseFishingSubModals();
            _fishCodexModal.SetActive(true);
            _fishCodexModal.transform.SetAsLastSibling();
            RefreshFishCodexModal();
        }

        void CloseFishCodexModal()
        {
            if (_fishCodexModal != null) _fishCodexModal.SetActive(false);
            SyncFishingUiState();
        }

        void RefreshFishCodexModal()
        {
            if (_fishCodexModal == null) return;
            int discovered = _sim.GetDiscoveredFishCount();
            int total = ForestSurvivalSim.FishCatalog.Length;
            _codexCollectHeaderTxt.text = $"已收集 {discovered}/{total}";

            for (int i = 0; i < _codexCells.Count; i++)
            {
                FishCodexCellRef cell = _codexCells[i];
                bool unlocked = _sim.CaughtFishRecords.TryGetValue(cell.def.id, out FishCatchRecord rec) && rec != null && rec.count > 0;
                if (unlocked)
                {
                    cell.frameImg.sprite = cell.def.rarity == FishRarity.Legendary
                        ? ForestComicUiSkin.ClippedCardOrange
                        : (cell.def.rarity == FishRarity.Epic ? ForestComicUiSkin.ClippedCardPurple : ForestComicUiSkin.ClippedCardBlue);
                    cell.frameImg.color = Color.white;
                    cell.fishImg.color = Color.white;
                    cell.nameTxt.text = cell.def.name;
                    cell.nameTxt.color = ForestComicUiSkin.InkDark;
                    cell.badgeRoot.SetActive(true);
                    cell.badgeTxt.text = $"×{rec.count}";
                }
                else
                {
                    cell.frameImg.sprite = ForestComicUiSkin.ClippedCardGrey;
                    cell.frameImg.color = cell.def.rarity == FishRarity.Legendary
                        ? new Color32(190, 180, 160, 255)
                        : (cell.def.rarity == FishRarity.Epic ? new Color32(180, 184, 198, 255) : new Color32(226, 232, 238, 255));
                    // 真实手绘鱼类纯黑轮廓剪影（零额外剪影贴图！）
                    cell.fishImg.color = new Color(0.07f, 0.09f, 0.13f, 0.90f);
                    cell.nameTxt.text = "???";
                    cell.nameTxt.color = ForestComicUiSkin.InkMuted;
                    cell.badgeRoot.SetActive(false);
                }
                cell.selectRing.SetActive(unlocked && _selectedCodexFishId == cell.def.id);
            }

            int pts = _sim.GetFishCodexPoints();
            bool hasMore = _sim.HasNextFishMilestone();
            bool canClaim = _sim.CanClaimFishCodexMilestone();
            FishMilestoneDef m = _sim.GetCurrentOrFinalFishMilestone();
            int target = hasMore ? m.targetPoints : ForestSurvivalSim.GetMaxFishCodexPoints();

            _codexPtsTxt.text = $"{pts}/{target}";
            _codexPtsFill.fillAmount = target > 0 ? Mathf.Clamp01((float)pts / target) : 1f;
            _codexCrateRedDot.SetActive(canClaim);

            if (!hasMore)
            {
                _codexCrateStatusBg.color = new Color32(118, 134, 148, 230);
                _codexCrateStatusTxt.text = "已全领";
            }
            else if (canClaim)
            {
                _codexCrateStatusBg.color = new Color32(26, 174, 86, 250);
                _codexCrateStatusTxt.text = "可领取";
            }
            else
            {
                _codexCrateStatusBg.color = new Color32(58, 92, 118, 230);
                _codexCrateStatusTxt.text = $"差{Mathf.Max(1, target - pts)}分";
            }
        }

        void OnCodexFishCellClicked(FishSpeciesDef def)
        {
            if (def == null) return;
            if (_sim.CaughtFishRecords.TryGetValue(def.id, out FishCatchRecord rec) && rec != null && rec.count > 0)
            {
                _selectedCodexFishId = def.id;
                string rTag = ForestSurvivalSim.GetFishRarityLabel(def.rarity);
                _codexDetailStripTxt.text = $"【{def.name} · {rTag}】最大 {rec.maxWeightKg:F1}kg · 已钓 {rec.count} 次 — {def.habitatNote}";
                RefreshFishCodexModal();
            }
            else
            {
                string rTag = ForestSurvivalSim.GetFishRarityLabel(def.rarity);
                string tip = def.rarity >= FishRarity.Epic
                    ? $"未解锁【{rTag}奇鱼】· 手动垂钓并升级鱼竿即可邂逅！（解锁 +{def.codexPoints} 积分）"
                    : $"未解锁【{rTag}奇鱼】· 河畔甩杆垂钓即有概率发现！（解锁 +{def.codexPoints} 积分）";
                _codexDetailStripTxt.text = tip;
            }
        }

        void OnFishCodexCrateClicked()
        {
            if (_sim.TryClaimNextFishCodexMilestone(out string summary))
            {
                ForestAudioManager.Play(GameSfx.QuestClaim, 0.95f, 0.03f, 0.12f);
                ShowCenterToast(summary);
                _codexDetailStripTxt.text = "已领取 " + summary;
                RefreshFishCodexModal();
                SyncFishingUiState();
            }
            else if (_sim.HasNextFishMilestone())
            {
                FishMilestoneDef m = _sim.GetCurrentOrFinalFishMilestone();
                string preview = $"下档【{m.crateTitle}】(需 {m.targetPoints} 积分)：铜币+{m.rewardCoins} · 鲜鱼+{m.rewardFish} · {ForestSurvivalSim.ResName(m.bonusItem)}×{m.bonusItemCount}";
                _codexDetailStripTxt.text = preview;
                ShowCenterToast(preview);
            }
            else
            {
                ShowCenterToast("全部 7 档钓鱼图鉴补给箱均已领完！");
            }
        }

        void CloseFishingSubModals()
        {
            if (_fishRevealOverlay != null) _fishRevealOverlay.SetActive(false);
            if (_fishRodModal != null) _fishRodModal.SetActive(false);
            if (_fishCodexModal != null) _fishCodexModal.SetActive(false);
        }

        // =====================================================================
        // 推镜垂钓流程主循环（甩杆 -> 等待咬钩 -> 完美提竿/搏斗收线 -> 揭晓）
        // =====================================================================
        public void EnterFishingMode()
        {
            CloseAllModals();
            CloseFishingSubModals();
            _inFishingMode = true;
            _fishPhase = 0;
            _fishTension = 0f;
            _fishBiteElapsed = 0f;
            _fishAuto = false;
            _fishPerfectHook = false;
            _fishFloatBannerTimer = 0f;
            _panning = false;

            _savedPreFishCamPos = _cam.transform.position;
            _savedPreFishOrtho = _cam.orthographicSize;

            Vector3 focus = ForestSliceView.Iso(12.95f, 3.65f);
            _cam.transform.position = new Vector3(focus.x, focus.y, -20f);
            _cam.orthographicSize = 2.85f;

            _mainHudLayer.SetActive(false);
            _worldTrackLayer.SetActive(false);
            _world.SetFishingStageActive(true);
            _fishingHud.SetActive(true);
            _fishingHud.transform.SetAsLastSibling();
            ForestAudioManager.SetBgm(GameBgm.CampFishing, 0.75f);
            ForestAudioManager.SetAmbience(GameAmbience.RiverBrook, 0.75f);
            SyncFishingUiState();
        }

        public void ExitFishingMode()
        {
            if (!_inFishingMode) return;
            CloseFishingSubModals();
            _inFishingMode = false;
            _world.SetFishingStageActive(false);
            _fishingHud.SetActive(false);
            _mainHudLayer.SetActive(true);
            _worldTrackLayer.SetActive(true);

            _cam.transform.position = _savedPreFishCamPos;
            _cam.orthographicSize = _savedPreFishOrtho;
            ForestAudioManager.SetBgm(GameBgm.CampDay, 0.75f);
            ForestAudioManager.SetAmbience(GameAmbience.ForestCamp, 0.75f);
        }

        void ToggleFishingAuto()
        {
            _fishAuto = !_fishAuto;
            SyncFishingUiState();
            ShowCenterToast(_fishAuto
                ? "已开启自动挂机垂钓（稳收鲜鱼；手动垂钓可钓史诗/传说鱼王）"
                : "已切回手动垂钓（大鱼概率翻倍 · 6 竿必出珍稀）");
        }

        void OnFishingMainBtnClicked()
        {
            if (_fishRevealOverlay != null && _fishRevealOverlay.activeSelf) return;

            if (_fishPhase == 0)
            {
                if (!_sim.TryConsumeFishBaitForCast(out string baitErr))
                {
                    bool wasAuto = _fishAuto;
                    if (_fishAuto) _fishAuto = false;
                    ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.10f);
                    ShowFishFloatBanner(baitErr, new Color32(255, 148, 128, 255), 2.0f);
                    SyncFishingUiState();
                    if (!wasAuto) OpenFishMarketModal();
                    return;
                }
                _fishPhase = 1;
                _fishPerfectHook = false;
                _fishBiteElapsed = 0f;
                _currentFishHook = _sim.RollIncomingFishHook(isManual: !_fishAuto);
                _fishWaitTimer = _currentFishHook.isSpecial
                    ? UnityEngine.Random.Range(1.05f, 1.45f)
                    : UnityEngine.Random.Range(0.85f, 1.25f);
                _world.CastFishingBobber(_currentFishHook.isSpecial ? _currentFishHook.species.rarity : FishRarity.Common);
                ForestAudioManager.Play(GameSfx.FishCast, 0.86f, 0.05f, 0.12f);
                _fishBtnPunchTimer = 0.18f;
                SyncFishingUiState();
            }
            else if (_fishPhase == 2)
            {
                if (!_fishAuto && !_fishPerfectHook && _fishBiteElapsed <= 0.70f)
                {
                    _fishPerfectHook = true;
                    ForestAudioManager.Play(GameSfx.CombatCrit, 0.78f, 0.04f, 0.10f);
                    ShowFishFloatBanner("★ 完美提竿！暴击+珍稀率飙升 ★", new Color32(132, 255, 168, 255), 1.35f);
                }

                float tapStep = (_currentFishHook.isSpecial && _currentFishHook.species != null && _currentFishHook.species.rarity >= FishRarity.Epic)
                    ? 0.21f : 0.27f;
                _fishTension += tapStep;
                _fishBtnPunchTimer = 0.14f;
                _world.UpdateFishReelTension(_fishTension);
                ForestAudioManager.PlayPitched(GameSfx.FishReel, 0.90f + Mathf.Clamp01(_fishTension) * 0.52f, 0.80f, 0.05f);
                if (_fishTension >= 1f)
                    CompleteOneFishCatch();
            }
        }

        void CompleteOneFishCatch()
        {
            FishCatchOutcome outcome = _sim.ResolveFishCatch(_currentFishHook, _fishPerfectHook);
            Sprite leapSp = outcome.isSpecial && outcome.species != null
                ? ForestComicUiSkin.GetArt(outcome.species.spriteKey, ForestComicUiSkin.GetArt("fx_fish_big"))
                : ForestComicUiSkin.GetArt("fx_fish_big");
            FishRarity leapRarity = outcome.isSpecial && outcome.species != null ? outcome.species.rarity : FishRarity.Common;
            _world.PlayCatchFishLeap(leapSp, leapRarity);

            _fishPhase = 0;
            _fishTension = 0f;
            _fishPerfectHook = false;

            if (outcome.isSpecial && outcome.species != null && (outcome.isManual || outcome.isNewDiscovery))
            {
                if (outcome.isNewDiscovery || outcome.species.rarity >= FishRarity.Epic)
                    ForestAudioManager.Play(GameSfx.HeroReveal, 0.94f, 0.02f, 0.20f);
                else
                    ForestAudioManager.Play(GameSfx.FishCatch, 0.95f, 0.04f, 0.18f);
                ShowFishCatchReveal(outcome);
            }
            else
            {
                ForestAudioManager.Play(outcome.isCritMultiplier ? GameSfx.CombatCrit : GameSfx.FishCatch, 0.90f, 0.04f, 0.16f);
                string line = outcome.isCritMultiplier
                    ? $"★ 暴击 ×{outcome.critMultiplierPct}%！鲜鱼 +{outcome.totalFishYield} · 铜币 +{outcome.bonusCoins}"
                    : $"钓获山溪鲜鱼 +{outcome.totalFishYield} · 铜币 +{outcome.bonusCoins}";
                ShowFishFloatBanner(line, outcome.isCritMultiplier ? ForestComicUiSkin.AccentGold : Color.white, 1.5f);
            }

            SyncFishingUiState();
        }

        void ShowFishFloatBanner(string text, Color col, float duration)
        {
            if (_fishFloatBannerRoot == null) return;
            _fishFloatBannerTxt.text = text;
            _fishFloatBannerTxt.color = col;
            _fishFloatBannerRoot.SetActive(true);
            _fishFloatBannerTimer = duration;
        }

        void SyncFishingUiState()
        {
            if (_fishingHud == null) return;
            _fishTopCountTxt.text = $"鲜鱼: {_sim.Get(SurvRes.Fish)}";
            _fishTopRodTxt.text = $"Lv.{_sim.FishRodLevel} {ForestSurvivalSim.GetFishRodTierTitle(_sim.FishRodLevel)}";
            if (_fishBaitPillTxt != null)
            {
                _fishBaitPillTxt.text = $"鱼饵: {_sim.FishBait}/{ForestSurvivalSim.MaxFishBait}";
                _fishBaitPillTxt.color = _sim.FishBait <= 2 ? (Color)new Color32(255, 120, 110, 255) : (Color)ForestComicUiSkin.AccentGold;
            }
            _fishModeHintTxt.text = _fishAuto
                ? "自动挂机中 · 稳产鲜鱼（切手动可钓史诗/传说）"
                : $"手动垂钓 · 大鱼率翻倍 · 图鉴 {_sim.GetDiscoveredFishCount()}/{ForestSurvivalSim.FishCatalog.Length}";

            bool biting = _fishPhase == 2;
            _fishTensionRoot.SetActive(biting);
            _fishAlertRoot.SetActive(biting);

            if (biting)
            {
                _fishBtnRingImg.sprite = ForestComicUiSkin.GetArt("ui_skill_socket_nitro", ForestComicUiSkin.CircleActionRing);
                _fishBtnMainLbl.text = "收线!";
                if (_currentFishHook.isSpecial && _currentFishHook.species != null)
                {
                    FishRarity r = _currentFishHook.species.rarity;
                    _fishAlertBg.color = r == FishRarity.Legendary ? new Color32(218, 146, 18, 250)
                        : (r == FishRarity.Epic ? new Color32(142, 56, 204, 250) : new Color32(30, 138, 218, 250));
                    _fishAlertTxt.text = r == FishRarity.Legendary ? "★★★ 传说鱼王咬钩！全力连点！★★★"
                        : (r == FishRarity.Epic ? "★★ 史诗奇鱼上钩！快点收线！★★" : "★ 稀有大鱼咬钩！快速点击！★");
                }
                else
                {
                    _fishAlertBg.color = new Color32(34, 154, 178, 240);
                    _fishAlertTxt.text = "咬钩了！快速点击收线！";
                }
            }
            else
            {
                _fishBtnRingImg.sprite = ForestComicUiSkin.GetArt("ui_skill_socket_leader", ForestComicUiSkin.CircleActionRing);
                _fishBtnMainLbl.text = _fishPhase == 0 ? "甩杆" : "等咬钩";
            }

            if (_fishUpgradeDot != null) _fishUpgradeDot.SetActive(_sim.CanUpgradeFishRod());
            if (_fishCodexDot != null) _fishCodexDot.SetActive(_sim.CanClaimFishCodexMilestone());
            if (_fishAutoCardBg != null)
                _fishAutoCardBg.color = _fishAuto ? new Color32(186, 248, 224, 255) : Color.white;
            if (_fishAutoSubLbl != null)
                _fishAutoSubLbl.text = _fishAuto ? "自动:开" : "自动";
        }

        void TickFishingMode(float dt)
        {
            // 1. 全屏稀有鱼揭晓动画（旋转放射光 + 弹性弹入 + 轻盈游动）
            if (_fishRevealOverlay != null && _fishRevealOverlay.activeSelf)
            {
                _fishRevealTimer += dt;
                if (_fishRevealSunburst != null)
                    _fishRevealSunburst.rectTransform.Rotate(0f, 0f, 26f * dt);
                if (_fishRevealFishRt != null)
                {
                    float pop = Mathf.Clamp01(_fishRevealTimer / 0.28f);
                    float easeOutBack = 1f + 2.2f * Mathf.Pow(pop - 1f, 3f) + 1.2f * Mathf.Pow(pop - 1f, 2f);
                    float sc = Mathf.Lerp(0.25f, 1.0f, pop < 1f ? easeOutBack : 1f);
                    float breathe = pop >= 1f ? (1f + Mathf.Sin(_fishRevealTimer * 3.8f) * 0.03f) : 1f;
                    _fishRevealFishRt.localScale = Vector3.one * (sc * breathe);
                    _fishRevealFishRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(_fishRevealTimer * 3.2f) * 4.5f);
                }
                if (_fishRevealAutoDismissAt > 0f && _fishRevealTimer >= _fishRevealAutoDismissAt)
                    OnFishRevealDismissClicked();
                return;
            }

            // 2. 图鉴补给箱脉动动画
            if (_fishCodexModal != null && _fishCodexModal.activeSelf)
            {
                _codexPulseClock += dt;
                if (_codexCrateRt != null)
                {
                    if (_sim.CanClaimFishCodexMilestone())
                    {
                        float s = 1f + Mathf.Sin(_codexPulseClock * 6.5f) * 0.07f;
                        _codexCrateRt.localScale = new Vector3(s, s, 1f);
                    }
                    else
                    {
                        _codexCrateRt.localScale = Vector3.one;
                    }
                }
                return;
            }

            if (_fishRodModal != null && _fishRodModal.activeSelf)
                return;

            // 3. 轻量浮字与主按钮微震
            if (_fishFloatBannerTimer > 0f)
            {
                _fishFloatBannerTimer -= dt;
                if (_fishFloatBannerTimer <= 0f && _fishFloatBannerRoot != null)
                    _fishFloatBannerRoot.SetActive(false);
            }

            if (_fishCastBtnRt != null)
            {
                if (_fishBtnPunchTimer > 0f)
                {
                    _fishBtnPunchTimer = Mathf.Max(0f, _fishBtnPunchTimer - dt);
                    float u = _fishBtnPunchTimer / 0.16f;
                    float s = 1f + Mathf.Sin(u * Mathf.PI) * 0.11f;
                    _fishCastBtnRt.localScale = new Vector3(s, s, 1f);
                }
                else if (_fishPhase == 2)
                {
                    float pulse = 1f + Mathf.Sin(Time.unscaledTime * 9.5f) * 0.045f;
                    _fishCastBtnRt.localScale = new Vector3(pulse, pulse, 1f);
                }
                else
                {
                    _fishCastBtnRt.localScale = Vector3.one;
                }
            }

            // 4. 自动甩杆 & 咬钩推进
            if (_fishAuto && _fishPhase == 0)
                OnFishingMainBtnClicked();

            if (_fishPhase == 1)
            {
                _fishWaitTimer -= dt;
                if (_fishWaitTimer <= 0f)
                {
                    _fishPhase = 2;
                    _fishBiteElapsed = 0f;
                    _fishTension = 0.28f;
                    _world.SetFishBitingState(true, _fishTension);
                    ForestAudioManager.Play(GameSfx.FishBite, 0.90f, 0.04f, 0.18f);
                    if (_currentFishHook.isSpecial && _currentFishHook.species != null && _currentFishHook.species.rarity >= FishRarity.Epic)
                        ForestAudioManager.PlayPitched(GameSfx.CombatCrit, 1.15f, 0.72f, 0.12f);
                    SyncFishingUiState();
                }
            }
            else if (_fishPhase == 2)
            {
                _fishBiteElapsed += dt;
                float decay = 0.14f * Mathf.Max(1f, _currentFishHook.struggleSpeed);
                _fishTension = Mathf.Max(0f, _fishTension - dt * decay);
                if (_fishAuto)
                {
                    _fishTension += dt * 0.66f;
                    _world.UpdateFishReelTension(_fishTension);
                    if (_fishTension >= 1f) CompleteOneFishCatch();
                }
                else
                {
                    if (_fishTension <= 0.001f)
                    {
                        _fishPhase = 0;
                        _fishTension = 0f;
                        _fishPerfectHook = false;
                        _world.SetFishBitingState(false, 0f);
                        _sim.TryRefundBaitOnEscape();
                        ForestAudioManager.Play(GameSfx.UiError, 0.82f, 0.04f, 0.12f);
                        ShowFishFloatBanner("鱼儿甩钩跑走了！（已返还 1 枚鱼饵）", new Color32(255, 168, 132, 255), 1.8f);
                        SyncFishingUiState();
                        return;
                    }
                    _world.UpdateFishReelTension(_fishTension);
                }

                if (_fishTensionFill != null)
                {
                    float t01 = Mathf.Clamp01(_fishTension);
                    _fishTensionFill.fillAmount = t01;
                    _fishTensionFill.color = t01 >= 0.75f
                        ? new Color32(255, 198, 42, 255)
                        : (t01 >= 0.42f ? new Color32(46, 204, 113, 255) : new Color32(62, 192, 224, 255));
                }
            }
        }
    }
}
