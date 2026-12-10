using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 山林田园 3×3 实景互动种田全链路 UI（方案 E 清透溪水青蓝风格 + 方案 1 独立晴日田园舞台）：
    /// 1. 独立手绘 3×3 立体田园舞台：单指滑扫连播 / 浇水 / 撒肥 / 镰刀连割（Combo 暴击）+ 金蜂授粉微事件
    /// 2. 全屏奇花异果揭晓仪式：旋转品质放射光 + 盛放奇花大立绘 + 尺寸/重量纪录 + 丰收奖励
    /// 3. 【农具强化】弹窗：30 级 6 阶进度条 + 丰收暴击 / 暴击倍率 / 变异概率三卡实时 +Δ 预演
    /// 4. 【奇花图鉴】全屏页：20 种奇花异果 4×5 剪影/半调品质卡 + 点选植物详情条 + 7 档积分补给箱
    /// </summary>
    public sealed partial class ForestSurvivalHud : MonoBehaviour
    {
        enum FarmGardenTool
        {
            SeedVeggie = 0,
            SeedFlax = 1,
            SeedHerb = 2,
            SeedGolden = 3,
            Compost = 4,
        }

        sealed class FarmPlotUiCell
        {
            public int index;
            public Vector2 localCenter;
            public RectTransform rootRt;
            public Image bedImg;
            public Image cropImg;
            public RectTransform cropRt;
            public Image pollGlowImg;
            public GameObject timerRoot;
            public Image timerFill;
            public GameObject lockBadgeRoot;
            public TextMeshProUGUI lockBadgeTxt;
            public GameObject ripeBadgeRoot;
            public float bounceTimer;
        }

        sealed class FarmFloatPop
        {
            public RectTransform rt;
            public TextMeshProUGUI txt;
            public float timer;
            public float duration;
            public Vector2 startPos;
        }

        sealed class FloraCodexCellRef
        {
            public FloraSpeciesDef def;
            public Image frameImg;
            public Image floraImg;
            public TextMeshProUGUI nameTxt;
            public TextMeshProUGUI badgeTxt;
            public GameObject badgeRoot;
            public GameObject selectRing;
        }

        sealed class FarmGardenSwipePad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public Action<Vector2, bool> OnStrokePoint;
            public Action OnStrokeEnd;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (OnStrokePoint == null) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector2 lp))
                    OnStrokePoint(lp, true);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (OnStrokePoint == null) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector2 lp))
                    OnStrokePoint(lp, false);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                OnStrokeEnd?.Invoke();
            }
        }

        // --- 田园舞台状态 ---
        GameObject _farmGardenStage;
        bool _inFarmGardenMode;
        FarmGardenTool _activeFarmTool = FarmGardenTool.SeedVeggie;
        CropSeedKind _lastFarmSeedKind = CropSeedKind.Veggie;

        RectTransform _farmFieldRt;
        readonly FarmPlotUiCell[] _gardenPlots = new FarmPlotUiCell[ForestSurvivalSim.MaxFarmPlots];
        readonly HashSet<int> _swipedPlotsThisStroke = new HashSet<int>();
        int _swipeHarvestCombo;
        bool _hasPendingFloraReveal;
        FarmHarvestOutcome _pendingFloraReveal;
        bool _strokeDragging;
        RectTransform _swipeTrailDotRt;
        Image _swipeTrailDotImg;

        // 田间金蜂授粉事件
        int _beePlotIndex = -1;
        float _beeSpawnCooldown = 3.5f;
        float _beeLifeTimer;
        RectTransform _beeRt;
        Image _beeImg;

        // 浮字对象池（零 GC）
        readonly List<FarmFloatPop> _farmFloatPool = new List<FarmFloatPop>(12);
        float _autoFarmTickTimer;
        float _gardenAnimClock;

        // 顶部与底部控件引用
        TextMeshProUGUI _gdTopResTxt, _gdTopToolTxt, _gdModeHintTxt;
        GameObject _gdExpandBtnRoot;
        TextMeshProUGUI _gdExpandBtnTxt;
        readonly Image[] _gdToolBgs = new Image[5];
        readonly TextMeshProUGUI[] _gdToolCntTxts = new TextMeshProUGUI[5];
        readonly GameObject[] _gdToolSelectRings = new GameObject[5];
        GameObject _gdUpgradeDot, _gdCodexDot;
        Image _gdAutoCardBg;
        TextMeshProUGUI _gdAutoSubLbl;

        // --- 全屏奇花异果揭晓仪式 ---
        GameObject _floraRevealOverlay;
        Image _floraRevealSunburst, _floraRevealImg;
        RectTransform _floraRevealRt;
        TextMeshProUGUI _floraRevealBadgeTxt, _floraRevealNameTxt, _floraRevealMetaTxt, _floraRevealRewardTxt;
        float _floraRevealTimer;
        const float FloraRevealMinBlockSec = 0.35f;

        // --- 农具强化弹窗 ---
        GameObject _farmToolModal;
        TextMeshProUGUI _ftTitleTxt, _ftTierSubTxt, _ftTierProgTxt;
        Image _ftTierFill;
        TextMeshProUGUI _ftCritValTxt, _ftCritDeltaTxt;
        TextMeshProUGUI _ftMultValTxt, _ftMultDeltaTxt;
        TextMeshProUGUI _ftMutValTxt, _ftMutDeltaTxt;
        TextMeshProUGUI _ftCostTxt, _ftBtnLbl;
        Button _ftUpgradeBtn;
        GameObject _ftUpgradeBtnDot;
        int _ftRapidTapStreak;
        float _ftLastTapTime;

        // --- 奇花图鉴全屏页 ---
        GameObject _floraCodexModal;
        TextMeshProUGUI _flCodexCollectHeaderTxt, _flCodexDetailStripTxt;
        TextMeshProUGUI _flCodexPtsTxt, _flCodexCrateStatusTxt;
        Image _flCodexPtsFill, _flCodexCrateImg, _flCodexCrateStatusBg;
        RectTransform _flCodexCrateRt;
        GameObject _flCodexCrateRedDot;
        readonly List<FloraCodexCellRef> _floraCodexCells = new List<FloraCodexCellRef>(24);
        string _selectedFloraCodexId;
        float _floraCodexPulseClock;

        void BuildFarmGardenStage()
        {
            _farmGardenStage = ForestUiWidgets.Stretch("FarmGardenStageRoot", _canvasRt).gameObject;

            // 1. 全屏晴日山林田园实景底图（保持比例全铺，无拉伸变形）
            Image bgImg = ForestUiWidgets.MakeSlicedImage("GardenBackdrop", _farmGardenStage.transform,
                ForestComicUiSkin.GetArt("farm_garden_stage_bg"), new Color32(114, 174, 98, 255),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            if (bgImg.sprite != null)
            {
                bgImg.color = Color.white;
                bgImg.type = Image.Type.Simple;
                bgImg.preserveAspect = false;
                var arf = bgImg.gameObject.AddComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = (float)bgImg.sprite.rect.width / Mathf.Max(1f, bgImg.sprite.rect.height);
            }

            float topY = -(_topSafePad + 16f);

            // 2. 左上极简产量 + 农具等级胶囊
            Image topPill = ForestUiWidgets.MakeSlicedImage("GardenTopPill", _farmGardenStage.transform, ForestComicUiSkin.DarkPill, new Color(1f, 1f, 1f, 0.90f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, topY), new Vector2(368f, 48f), false);
            ForestUiWidgets.MakeIcon("VegIco", topPill.transform, ForestComicUiSkin.ResIcon(SurvRes.Veggie),
                new Vector2(-152f, 0f), new Vector2(34f, 34f));
            _gdTopResTxt = ForestUiWidgets.MakeText("ResTxt", topPill.transform, "蔬0 · 麻0 · 药0", 17, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(0f, 0.5f), new Vector2(50f, 0f), new Vector2(-50f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_gdTopResTxt);
            _gdTopToolTxt = ForestUiWidgets.MakeText("ToolTxt", topPill.transform, "Lv.1 木锄", 16, ForestComicUiSkin.AccentGold, TextAnchor.MiddleRight,
                new Vector2(0.60f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(-12f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_gdTopToolTxt);

            Image hintPill = ForestUiWidgets.MakeSlicedImage("GardenModeHint", _farmGardenStage.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.14f, 0.36f, 0.28f, 0.82f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, topY - 54f), new Vector2(368f, 32f), false);
            _gdModeHintTxt = ForestUiWidgets.MakeText("HintTxt", hintPill.transform, "单指滑扫播种收割 · 变异率翻倍 · 图鉴 0/20", 15, new Color32(236, 255, 240, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 0f), outline: false);

            // 右上音频钮 + 扩田快捷徽标（避让右上微信胶囊）
            AttachCompactAudioButton(_farmGardenStage.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -(_capsuleClearPad + 16f)), new Vector2(58f, 54f), showSubLabel: false);

            Button expandBtn = ForestUiWidgets.MakeJellyButton("BtnExpandFarm", _farmGardenStage.transform, ForestComicUiSkin.BtnGreen, "扩建良田", 17,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -(_capsuleClearPad + 18f)), new Vector2(126f, 48f),
                OnGardenExpandFarmClicked, out _gdExpandBtnTxt);
            _gdExpandBtnRoot = expandBtn.gameObject;

            // 3. 中央 3×3 真实等距立体田地交互区（全区支持一指滑扫 + 精准菱形命中）
            _farmFieldRt = ForestUiWidgets.MakeRect("FarmField3x3", _farmGardenStage.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 44f), new Vector2(740f, 560f));
            var padImg = _farmFieldRt.gameObject.AddComponent<Image>();
            padImg.color = new Color(1f, 1f, 1f, 0.002f);
            padImg.raycastTarget = true;
            var swipePad = _farmFieldRt.gameObject.AddComponent<FarmGardenSwipePad>();
            swipePad.OnStrokePoint = HandleFarmFieldStrokePoint;
            swipePad.OnStrokeEnd = HandleFarmFieldStrokeEnd;

            // 按等距深度 (r + c) 从后往前创建 9 块立体木框田地，带舒展草地走道间距与清晰透视层次！
            int[] drawOrder = { 0, 1, 3, 2, 4, 6, 5, 7, 8 };
            for (int d = 0; d < drawOrder.Length; d++)
            {
                int idx = drawOrder[d];
                int r = idx / 3;
                int c = idx % 3;
                // 舒展大气的 3×3 等距菱形排布（横向步距 124px，纵向步距 66px -> 精准 2:1 透视 + 6px 草道）
                float px = (c - r) * 124f;
                float py = (2 - (r + c)) * 66f + 6f;

                RectTransform cellRt = ForestUiWidgets.MakeRect("Plot_" + idx, _farmFieldRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(px, py), new Vector2(228f, 228f));

                // 授粉/丰产柔和金光底层环
                Image pollGlow = ForestUiWidgets.MakeIcon("PollGlow", cellRt, ForestComicUiSkin.WhiteSoftCircle,
                    new Vector2(0f, -6f), new Vector2(200f, 118f));
                pollGlow.color = new Color(1f, 0.88f, 0.25f, 0.52f);
                pollGlow.raycastTarget = false;
                pollGlow.gameObject.SetActive(false);

                Image bedImg = ForestUiWidgets.MakeIcon("Bed", cellRt, ForestComicUiSkin.GetArt("farm_plot_dry"),
                    Vector2.zero, new Vector2(222f, 222f));
                bedImg.raycastTarget = false;

                Image cropImg = ForestUiWidgets.MakeIcon("Crop", cellRt, ForestComicUiSkin.GetArt("farm_crop_veggie"),
                    new Vector2(0f, 24f), new Vector2(180f, 180f));
                cropImg.raycastTarget = false;
                cropImg.gameObject.SetActive(false);

                // 生长中紧凑同心圆角小进度条
                Image tTrack = ForestUiWidgets.MakeRoundedProgressBar("GrowBar", cellRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -48f), new Vector2(98f, 15f), new Color32(46, 204, 113, 255), out Image tFill, innerPad: 2f);
                tTrack.gameObject.SetActive(false);

                // 成熟可割亮暖黄漫画徽标（告别深底乘法发暗，在鲜绿作物上明快跳脱！）
                Image ripeBadge = ForestUiWidgets.MakeSlicedImage("RipeBadge", cellRt, ForestComicUiSkin.HudRewardTagFlat, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(68f, 26f), false);
                TextMeshProUGUI ripeTxt = ForestUiWidgets.MakeText("RTxt", ripeBadge.transform, "可割", 16, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                ripeBadge.gameObject.SetActive(false);

                // 未解锁荒地清晰深墨木牌提示
                Image lockBadge = ForestUiWidgets.MakeSlicedImage("LockBadge", cellRt, ForestComicUiSkin.SlimDarkPill, new Color(1f, 1f, 1f, 0.92f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(92f, 26f), false);
                TextMeshProUGUI lockTxt = ForestUiWidgets.MakeText("LTxt", lockBadge.transform, "Lv.2开", 15, new Color32(255, 232, 146, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                ForestUiWidgets.SetCrispButtonStyle(lockTxt);
                lockBadge.gameObject.SetActive(false);

                _gardenPlots[idx] = new FarmPlotUiCell
                {
                    index = idx,
                    localCenter = new Vector2(px, py),
                    rootRt = cellRt,
                    bedImg = bedImg,
                    cropImg = cropImg,
                    cropRt = cropImg.rectTransform,
                    pollGlowImg = pollGlow,
                    timerRoot = tTrack.gameObject,
                    timerFill = tFill,
                    lockBadgeRoot = lockBadge.gameObject,
                    lockBadgeTxt = lockTxt,
                    ripeBadgeRoot = ripeBadge.gameObject,
                };
            }

            // 田间金蜂授粉事件精灵（置于田块之上）
            _beeImg = ForestUiWidgets.MakeIcon("FieldGoldenBee", _farmFieldRt,
                ForestComicUiSkin.GetArt("ico_farm_bee", ForestComicUiSkin.RedDotBadge),
                Vector2.zero, new Vector2(78f, 78f));
            _beeImg.raycastTarget = false;
            _beeRt = _beeImg.rectTransform;
            _beeImg.gameObject.SetActive(false);

            // 滑扫光点反馈
            _swipeTrailDotImg = ForestUiWidgets.MakeIcon("SwipeTrailDot", _farmFieldRt, ForestComicUiSkin.WhiteSoftCircle,
                Vector2.zero, new Vector2(56f, 56f));
            _swipeTrailDotImg.color = new Color(1f, 0.96f, 0.65f, 0.65f);
            _swipeTrailDotImg.raycastTarget = false;
            _swipeTrailDotRt = _swipeTrailDotImg.rectTransform;
            _swipeTrailDotImg.gameObject.SetActive(false);

            // 预建 10 个零 GC 田间飘字槽
            _farmFloatPool.Clear();
            for (int i = 0; i < 10; i++)
            {
                TextMeshProUGUI ft = ForestUiWidgets.MakeText("FarmPop_" + i, _farmFieldRt, "", 22, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 36f), outline: true);
                ft.gameObject.SetActive(false);
                _farmFloatPool.Add(new FarmFloatPop { rt = ft.rectTransform, txt = ft });
            }

            // 4. 极简 5 格种子与堆肥手绘工具托盘（位于底部三钮上方，零冗字！）
            float footY = 20f + _bottomSafePad;
            Image toolTray = ForestUiWidgets.MakeSlicedImage("FarmToolTray", _farmGardenStage.transform, ForestComicUiSkin.ParchmentPanel, new Color(1f, 1f, 1f, 0.95f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, footY + 108f), new Vector2(692f, 122f), true);

            string[] tLabels = { "山薯", "亚麻", "草药", "金种", "堆肥" };
            SurvRes[] tRes = { SurvRes.SeedVeggie, SurvRes.SeedFlax, SurvRes.SeedHerb, SurvRes.SeedGolden, SurvRes.Compost };
            Sprite[] tCardSkins =
            {
                ForestComicUiSkin.ClippedCardGreen,
                ForestComicUiSkin.ClippedCardBlue,
                ForestComicUiSkin.ClippedCardPurple,
                ForestComicUiSkin.ClippedCardOrange,
                ForestComicUiSkin.SubSlot,
            };

            for (int i = 0; i < 5; i++)
            {
                int tIdx = i;
                float tx = -264f + i * 132f;
                Image slotBg = ForestUiWidgets.MakeSlicedImage("FarmTool_" + i, toolTray.transform, tCardSkins[i], Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(tx, 0f), new Vector2(118f, 100f), true);
                if (i < 4) { slotBg.type = Image.Type.Simple; slotBg.preserveAspect = false; }
                Button tBtn = slotBg.gameObject.AddComponent<Button>();
                tBtn.targetGraphic = slotBg;
                tBtn.onClick.AddListener(() => SelectFarmGardenTool((FarmGardenTool)tIdx));
                ForestUiWidgets.AttachButtonFeedback(tBtn, GameSfx.UiClick, haptic: false);
                _gdToolBgs[i] = slotBg;

                ForestUiWidgets.MakeIcon("Ico", slotBg.transform, ForestComicUiSkin.ResIcon(tRes[i]),
                    new Vector2(0f, 15f), new Vector2(48f, 48f));
                ForestUiWidgets.MakeText("Nm", slotBg.transform, tLabels[i], 16, i == 4 ? ForestComicUiSkin.InkDark : Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-4f, 22f), outline: i < 4);

                Image cntPill = ForestUiWidgets.MakeSlicedImage("Cnt", slotBg.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.08f, 0.16f, 0.22f, 0.90f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(46f, 22f), false);
                _gdToolCntTxts[i] = ForestUiWidgets.MakeText("Val", cntPill.transform, "0", 14, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);

                Image selRing = ForestUiWidgets.MakeSlicedImage("Sel", slotBg.transform, ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f), false);
                _gdToolSelectRings[i] = selRing.gameObject;
            }

            // 5. 底部统一三方钮（与钓鱼 100% 一致布局：左红返回 + 右【升级 / 图鉴 / 自动】）
            ForestUiWidgets.MakeRedBackButton(_farmGardenStage.transform, ExitFarmGardenMode, new Vector2(20f, footY));

            MakeFishingDockIconBtn("BtnFarmToolUpgrade", _farmGardenStage.transform, new Vector2(-224f, footY),
                ForestComicUiSkin.GetArt("ico_farm_tool_upgrade", ForestComicUiSkin.GetArt("ico_hammer")),
                "升级", OpenFarmToolUpgradeModal, out _, out _, out _gdUpgradeDot);

            MakeFishingDockIconBtn("BtnFloraCodex", _farmGardenStage.transform, new Vector2(-122f, footY),
                ForestComicUiSkin.GetArt("ico_farm_codex", ForestComicUiSkin.ResIcon(SurvRes.Herb)),
                "图鉴", OpenFloraCodexModal, out _, out _, out _gdCodexDot);

            MakeFishingDockIconBtn("BtnFarmAuto", _farmGardenStage.transform, new Vector2(-20f, footY),
                ForestComicUiSkin.GetArt("ico_fish_auto", ForestComicUiSkin.GetArt("ico_gear")),
                "自动", ToggleFarmGardenAuto, out _gdAutoCardBg, out _gdAutoSubLbl, out _);

            // 构建三大子界面
            BuildFloraRevealOverlay();
            BuildFarmToolUpgradeModal();
            BuildFloraCodexModal();

            _farmGardenStage.SetActive(false);
        }

        // =====================================================================
        // 全屏奇花异果揭晓仪式
        // =====================================================================
        void BuildFloraRevealOverlay()
        {
            RectTransform maskRt = ForestUiWidgets.Stretch("FloraRevealOverlay", _farmGardenStage.transform);
            Image maskImg = maskRt.gameObject.AddComponent<Image>();
            maskImg.color = new Color(0.04f, 0.12f, 0.10f, 0.82f);
            maskImg.raycastTarget = true;
            Button maskBtn = maskRt.gameObject.AddComponent<Button>();
            maskBtn.transition = Selectable.Transition.None;
            maskBtn.onClick.AddListener(OnFloraRevealDismissClicked);
            _floraRevealOverlay = maskRt.gameObject;

            _floraRevealSunburst = ForestUiWidgets.MakeIcon("Sunburst", _floraRevealOverlay.transform, ForestComicUiSkin.Sunburst,
                new Vector2(0f, 52f), new Vector2(820f, 820f));
            _floraRevealSunburst.raycastTarget = false;

            _floraRevealBadgeTxt = ForestUiWidgets.MakeText("BadgeTxt", _floraRevealOverlay.transform, "★ 稀有奇花新发现！★", 26, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 312f), new Vector2(580f, 44f), outline: true);

            _floraRevealNameTxt = ForestUiWidgets.MakeText("FloraName", _floraRevealOverlay.transform, "黄金太阳花王", 46, new Color32(255, 224, 96, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 248f), new Vector2(580f, 68f), outline: true);

            _floraRevealImg = ForestUiWidgets.MakeIcon("FloraSprite", _floraRevealOverlay.transform, ForestComicUiSkin.GetArt("flora_l01", ForestComicUiSkin.ResIcon(SurvRes.Veggie)),
                new Vector2(0f, 44f), new Vector2(360f, 360f));
            _floraRevealImg.raycastTarget = false;
            _floraRevealRt = _floraRevealImg.rectTransform;

            _floraRevealMetaTxt = ForestUiWidgets.MakeText("MetaTxt", _floraRevealOverlay.transform, "株高 168.5 cm · 图鉴积分 +30", 22, new Color32(236, 255, 244, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -142f), new Vector2(600f, 40f), outline: true);

            Image rwPill = ForestUiWidgets.MakeSlicedImage("RewardPill", _floraRevealOverlay.transform, ForestComicUiSkin.DarkPill, new Color(0.06f, 0.18f, 0.14f, 0.92f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -210f), new Vector2(450f, 64f), false);
            ForestUiWidgets.MakeIcon("RwIco", rwPill.transform, ForestComicUiSkin.ResIcon(SurvRes.Veggie),
                new Vector2(-176f, 0f), new Vector2(42f, 42f));
            _floraRevealRewardTxt = ForestUiWidgets.MakeText("RewardTxt", rwPill.transform, "奖励：鲜蔬 ×34  铜币 +180", 24, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-42f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_floraRevealRewardTxt);

            ForestUiWidgets.MakeText("TapCloseHint", _floraRevealOverlay.transform, "点击空白区域继续种田", 20, new Color(0.84f, 0.95f, 0.90f, 0.90f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -296f), new Vector2(400f, 36f), outline: false);

            _floraRevealOverlay.SetActive(false);
        }

        void ShowFloraCatchReveal(FarmHarvestOutcome outcome)
        {
            if (_floraRevealOverlay == null || outcome.flora == null) return;
            FloraSpeciesDef fl = outcome.flora;
            _floraRevealTimer = 0f;

            Color rayCol;
            Color nameCol;
            string rTag = ForestSurvivalSim.GetFloraRarityLabel(fl.rarity);
            if (fl.rarity == FloraRarity.Legendary)
            {
                rayCol = new Color(1.00f, 0.84f, 0.22f, 0.92f);
                nameCol = new Color32(255, 224, 96, 255);
            }
            else if (fl.rarity == FloraRarity.Epic)
            {
                rayCol = new Color(0.76f, 0.36f, 1.00f, 0.86f);
                nameCol = new Color32(226, 156, 255, 255);
            }
            else
            {
                rayCol = new Color(0.26f, 0.82f, 0.58f, 0.84f);
                nameCol = new Color32(118, 248, 184, 255);
            }

            _floraRevealSunburst.color = rayCol;
            _floraRevealNameTxt.text = fl.name;
            _floraRevealNameTxt.color = nameCol;

            string badge = outcome.isNewDiscovery
                ? $"★ {rTag}奇花 · 图鉴新发现！★"
                : (outcome.isNewSizeRecord ? $"★ {rTag}奇花 · 刷新纪录！★" : $"★ 变异收获{rTag}奇花！★");
            if (outcome.isCritMultiplier)
                badge += $"  暴击 ×{outcome.critMultiplierPct}%";
            _floraRevealBadgeTxt.text = badge;

            _floraRevealImg.sprite = ForestComicUiSkin.GetArt(fl.spriteKey, ForestComicUiSkin.ResIcon(SurvRes.Veggie));
            _floraRevealRt.localScale = Vector3.one * 0.25f;
            _floraRevealRt.localEulerAngles = Vector3.zero;

            string sizePrefix = fl.unitLabel == "kg" ? "重量" : "株高";
            string ptsNote = outcome.codexPointsDelta > 0
                ? $" · <color=#FFE878>图鉴积分 +{outcome.codexPointsDelta}</color>"
                : (outcome.wasPollinated ? " · <color=#9EFFAA>金蜂授粉加成</color>" : "");
            _floraRevealMetaTxt.text = $"{sizePrefix} {outcome.sizeVal:F1} {fl.unitLabel}{ptsNote}";
            _floraRevealRewardTxt.text = $"奖励：{ForestSurvivalSim.ResName(outcome.mainYieldRes)} <color=#FFE878>×{outcome.mainYieldAmount + fl.bonusVeggie}</color>  铜币 <color=#9EFFAA>+{outcome.bonusCoins}</color>";

            if (_farmGardenStage != null) _farmGardenStage.transform.SetAsLastSibling();
            _floraRevealOverlay.SetActive(true);
            _floraRevealOverlay.transform.SetAsLastSibling();

            ForestAudioManager.Play(outcome.isNewDiscovery || fl.rarity >= FloraRarity.Epic ? GameSfx.HeroReveal : GameSfx.FarmHarvest, 0.94f, 0.02f, 0.20f);
        }

        void OnFloraRevealDismissClicked()
        {
            if (_floraRevealTimer < FloraRevealMinBlockSec) return;
            _floraRevealOverlay.SetActive(false);
            SyncFarmGardenUi();
        }

        // =====================================================================
        // 【农具强化】弹窗（30 级 6 阶 · 丰收暴击 / 暴击倍率 / 奇花变异率）
        // =====================================================================
        void BuildFarmToolUpgradeModal()
        {
            _farmToolModal = MakeModalMask("FarmToolUpgradeModal", 0.62f, CloseFarmToolUpgradeModal);
            _farmToolModal.transform.SetParent(_farmGardenStage.transform, false);

            Image shell = ForestUiWidgets.MakeSlicedImage("FtShell", _farmToolModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(636f, 648f), true);
            ForestUiWidgets.MountShapedTopCap(shell.transform, widthExtra: 14f, capHeight: 146f, riseAboveTop: 58f, ribbonTag: "农具强化");

            ForestUiWidgets.MakeJellyButton("BtnClose", shell.transform, ForestComicUiSkin.BtnRed, "×", 26,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(14f, 22f), new Vector2(56f, 56f), CloseFarmToolUpgradeModal, out _);

            _ftTitleTxt = ForestUiWidgets.MakeText("FtTitle", shell.transform, "园艺等级 Lv.1 · 山林木锄水壶", 27, ForestComicUiSkin.InkHeaderLight, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-60f, 40f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_ftTitleTxt);

            Image body = ForestUiWidgets.MakeSlicedImage("FtBody", shell.transform, ForestComicUiSkin.ParchmentPanel, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
            body.rectTransform.offsetMin = new Vector2(18f, 18f);
            body.rectTransform.offsetMax = new Vector2(-18f, -74f);

            _ftTierSubTxt = ForestUiWidgets.MakeText("TierSub", body.transform, "进阶预览：【熟铁镰犁组】", 19, ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(-140f, 28f), outline: false);
            _ftTierProgTxt = ForestUiWidgets.MakeText("TierProg", body.transform, "1/5", 19, ForestComicUiSkin.InkDark, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -18f), new Vector2(-140f, 28f), outline: false);

            ForestUiWidgets.MakeRoundedProgressBar("FtTierBar", body.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(-44f, 24f),
                new Color32(46, 198, 118, 255), out _ftTierFill, innerPad: 3f);

            ForestUiWidgets.MakeText("CurEffLbl", body.transform, "当前效果", 21, ForestComicUiSkin.InkMuted, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(-24f, 30f), outline: false);

            MakeRodStatCard(body.transform, "丰收暴击", -186f, out _ftCritValTxt, out _ftCritDeltaTxt);
            MakeRodStatCard(body.transform, "暴击倍率", 0f, out _ftMultValTxt, out _ftMultDeltaTxt);
            MakeRodStatCard(body.transform, "变异概率", 186f, out _ftMutValTxt, out _ftMutDeltaTxt);

            Image tipStrip = ForestUiWidgets.MakeSlicedImage("TipStrip", body.transform, ForestComicUiSkin.SubSlot, new Color(0.92f, 0.99f, 0.95f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 148f), new Vector2(-36f, 44f), false);
            ForestUiWidgets.MakeText("TipTxt", tipStrip.transform, "滑扫连割+撒肥+金蜂授粉 · 变异暴涨 · 6收必出奇花", 17, new Color32(26, 112, 74, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f), outline: false);

            RectTransform costRow = ForestUiWidgets.MakeRect("CostRow", body.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 98f), new Vector2(300f, 38f));
            ForestUiWidgets.MakeIcon("CoinIco", costRow, ForestComicUiSkin.GetUiArt("ww_coin", ForestComicUiSkin.GetArt("ico_coin")),
                new Vector2(-72f, 0f), new Vector2(34f, 34f));
            _ftCostTxt = ForestUiWidgets.MakeText("CostTxt", costRow, "120 / 50", 23, ForestComicUiSkin.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-46f, 0f), new Vector2(210f, 34f), outline: false);

            _ftUpgradeBtn = ForestUiWidgets.MakeJellyButton("BtnDoUpgradeFarmTool", body.transform, ForestComicUiSkin.BtnOrange, "强化", 28,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(276f, 74f), OnFarmToolUpgradeClicked, out _ftBtnLbl);
            Image upDot = ForestUiWidgets.MakeIcon("UpDot", _ftUpgradeBtn.transform, ForestComicUiSkin.RedDotBadge,
                new Vector2(-6f, -6f), new Vector2(30f, 30f), new Vector2(1f, 1f));
            _ftUpgradeBtnDot = upDot.gameObject;

            _farmToolModal.SetActive(false);
        }

        public void OpenFarmToolUpgradeModal()
        {
            if (_farmToolModal == null) return;
            CloseFarmGardenSubModals();
            _farmToolModal.SetActive(true);
            _farmToolModal.transform.SetAsLastSibling();
            RefreshFarmToolUpgradeModal();
        }

        void CloseFarmToolUpgradeModal()
        {
            if (_farmToolModal != null) _farmToolModal.SetActive(false);
            SyncFarmGardenUi();
        }

        void RefreshFarmToolUpgradeModal()
        {
            if (_farmToolModal == null) return;
            int lv = _sim.FarmToolLevel;
            bool isMax = lv >= ForestSurvivalSim.MaxFarmToolLevel;
            string tierName = ForestSurvivalSim.GetFarmToolTierTitle(lv);

            _ftTitleTxt.text = $"园艺等级 Lv.{lv} · {tierName}";
            int stepInTier = ((lv - 1) % 5) + 1;
            int nextTierLv = ((lv - 1) / 5 + 1) * 5 + 1;
            if (isMax)
            {
                _ftTierSubTxt.text = "已达最高阶【传奇丰饶神器】";
                _ftTierProgTxt.text = "MAX";
                _ftTierFill.fillAmount = 1f;
            }
            else if (nextTierLv > ForestSurvivalSim.MaxFarmToolLevel)
            {
                _ftTierSubTxt.text = "冲刺满级农具巅峰";
                _ftTierProgTxt.text = $"{stepInTier}/5";
                _ftTierFill.fillAmount = stepInTier / 5f;
            }
            else
            {
                _ftTierSubTxt.text = $"进阶预览：【{ForestSurvivalSim.GetFarmToolTierTitle(nextTierLv)}】";
                _ftTierProgTxt.text = $"{stepInTier}/5";
                _ftTierFill.fillAmount = stepInTier / 5f;
            }

            _ftCritValTxt.text = $"{ForestSurvivalSim.GetFarmCritChancePct(lv)}%";
            _ftMultValTxt.text = $"{ForestSurvivalSim.GetFarmCritMultiplierPct(lv)}%";
            _ftMutValTxt.text = $"{ForestSurvivalSim.GetFarmMutantChancePct(lv):F1}%";

            if (isMax)
            {
                _ftCritDeltaTxt.text = "已满级";
                _ftMultDeltaTxt.text = "已满级";
                _ftMutDeltaTxt.text = "已满级";
                _ftCritDeltaTxt.color = ForestComicUiSkin.InkMuted;
                _ftMultDeltaTxt.color = ForestComicUiSkin.InkMuted;
                _ftMutDeltaTxt.color = ForestComicUiSkin.InkMuted;
                _ftCostTxt.text = "已满级";
                _ftCostTxt.color = ForestComicUiSkin.InkMuted;
                _ftBtnLbl.text = "已满级";
                _ftUpgradeBtn.interactable = false;
                _ftUpgradeBtnDot.SetActive(false);
            }
            else
            {
                int dCrit = ForestSurvivalSim.GetFarmCritChancePct(lv + 1) - ForestSurvivalSim.GetFarmCritChancePct(lv);
                int dMult = ForestSurvivalSim.GetFarmCritMultiplierPct(lv + 1) - ForestSurvivalSim.GetFarmCritMultiplierPct(lv);
                float dMut = ForestSurvivalSim.GetFarmMutantChancePct(lv + 1) - ForestSurvivalSim.GetFarmMutantChancePct(lv);
                _ftCritDeltaTxt.text = $"+{dCrit}%";
                _ftMultDeltaTxt.text = $"+{dMult}%";
                _ftMutDeltaTxt.text = $"+{dMut:F1}%";
                _ftCritDeltaTxt.color = ForestComicUiSkin.AccentGreen;
                _ftMultDeltaTxt.color = ForestComicUiSkin.AccentGreen;
                _ftMutDeltaTxt.color = ForestComicUiSkin.AccentGreen;

                int cost = ForestSurvivalSim.GetFarmToolUpgradeCoinCost(lv);
                bool canAfford = _sim.Coins >= cost;
                _ftCostTxt.text = $"{FormatEconCount(_sim.Coins)} / {cost}";
                _ftCostTxt.color = canAfford ? ForestComicUiSkin.InkDark : ForestComicUiSkin.AccentRed;
                _ftBtnLbl.text = canAfford ? "强化" : "铜币不足";
                _ftUpgradeBtn.interactable = true;
                _ftUpgradeBtnDot.SetActive(canAfford);
            }
        }

        void OnFarmToolUpgradeClicked()
        {
            if (_sim.TryUpgradeFarmTool(out string msg))
            {
                float now = Time.unscaledTime;
                _ftRapidTapStreak = (now - _ftLastTapTime < 0.85f) ? Mathf.Min(8, _ftRapidTapStreak + 1) : 0;
                _ftLastTapTime = now;
                ForestAudioManager.PlayPitched(GameSfx.UpgradeBurst, 0.96f + _ftRapidTapStreak * 0.055f, 0.88f, 0.05f);
                RefreshFarmToolUpgradeModal();
                SyncFarmGardenUi();
                ShowCenterToast(msg);
            }
            else
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.82f, 0.03f, 0.12f);
                ShowCenterToast(msg);
            }
        }

        // =====================================================================
        // 【奇花图鉴】全屏页（20 种山林奇花异果 4×5 剪影/半调卡 + 积分补给箱）
        // =====================================================================
        void BuildFloraCodexModal()
        {
            RectTransform rootRt = ForestUiWidgets.Stretch("FloraCodexFullModal", _farmGardenStage.transform);
            var backdrop = rootRt.gameObject.AddComponent<Image>();
            backdrop.color = ForestComicUiSkin.PageBackdropAqua;
            backdrop.raycastTarget = true;
            _floraCodexModal = rootRt.gameObject;

            Image topBar = ForestUiWidgets.MakeSlicedImage("FloraCodexHeader", rootRt, ForestComicUiSkin.GetUiArt("uikit_header_bag", ForestComicUiSkin.WwHeaderShell), Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 152f + _topSafePad), false);
            topBar.type = Image.Type.Simple;
            ForestUiWidgets.AttachHeaderBannerRibbonTag(topBar.transform, "山林奇花");

            TextMeshProUGUI titleTxt = ForestUiWidgets.MakeText("FloraCodexTitle", topBar.transform, "奇花图鉴", 32, ForestComicUiSkin.InkHeaderLight, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -(76f + _topSafePad)), new Vector2(170f, 46f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(titleTxt);

            Image cntPill = ForestUiWidgets.MakeSlicedImage("FloraCntPill", topBar.transform, ForestComicUiSkin.SlimDarkPill, new Color(1f, 1f, 1f, 0.92f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(196f, -(80f + _topSafePad)), new Vector2(168f, 38f), false);
            _flCodexCollectHeaderTxt = ForestUiWidgets.MakeText("CntTxt", cntPill.transform, "已收集 0/20", 18, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_flCodexCollectHeaderTxt);

            Image brokenFrame = ForestUiWidgets.MakeSlicedImage("FloraBrokenSheet", rootRt, ForestComicUiSkin.WwBrokenFrame, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            brokenFrame.pixelsPerUnitMultiplier = 1.0f;
            brokenFrame.rectTransform.offsetMin = new Vector2(16f, 198f + _bottomSafePad);
            brokenFrame.rectTransform.offsetMax = new Vector2(-16f, -(156f + _topSafePad));

            RectTransform scrollVp = ForestUiWidgets.Stretch("FloraScrollVp", brokenFrame.transform, 18f, 16f, 18f, 16f);
            var vpImg = scrollVp.gameObject.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.01f);
            scrollVp.gameObject.AddComponent<RectMask2D>();

            RectTransform contentRt = ForestUiWidgets.MakeRect("FloraGridContent", scrollVp,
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

            _floraCodexCells.Clear();
            for (int i = 0; i < ForestSurvivalSim.FloraCatalog.Length; i++)
            {
                FloraSpeciesDef def = ForestSurvivalSim.FloraCatalog[i];
                RectTransform cellRt = ForestUiWidgets.MakeRect("FloraCell_" + def.id, contentRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(158f, 192f));

                Image frameImg = ForestUiWidgets.MakeSlicedImage("Frame", cellRt, ForestComicUiSkin.ClippedCardGrey, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(152f, 152f), true);
                frameImg.type = Image.Type.Simple;
                frameImg.preserveAspect = true;

                Button btn = frameImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = frameImg;
                FloraSpeciesDef captured = def;
                btn.onClick.AddListener(() => OnFloraCodexCellClicked(captured));
                ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: false);

                Image floraImg = ForestUiWidgets.MakeIcon("FloraSprite", frameImg.transform, ForestComicUiSkin.GetArt(def.spriteKey, ForestComicUiSkin.ResIcon(SurvRes.Herb)),
                    Vector2.zero, new Vector2(124f, 124f));
                floraImg.raycastTarget = false;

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

                _floraCodexCells.Add(new FloraCodexCellRef
                {
                    def = def,
                    frameImg = frameImg,
                    floraImg = floraImg,
                    nameTxt = nameTxt,
                    badgeTxt = badgeTxt,
                    badgeRoot = badgePill.gameObject,
                    selectRing = selRing.gameObject,
                });
            }

            Image detailStrip = ForestUiWidgets.MakeSlicedImage("FloraDetailStrip", rootRt, ForestComicUiSkin.SubSlot, new Color(0.96f, 0.99f, 1f, 0.96f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 144f + _bottomSafePad), new Vector2(-32f, 44f), false);
            _flCodexDetailStripTxt = ForestUiWidgets.MakeText("DetailTxt", detailStrip.transform, "点击已解锁奇花查看尺寸纪录 · 手动滑扫收割与授粉可邂逅传说植物", 17, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, 0f), outline: false);
            _flCodexDetailStripTxt.enableWordWrapping = false;
            _flCodexDetailStripTxt.enableAutoSizing = true;
            _flCodexDetailStripTxt.fontSizeMin = 13f;
            _flCodexDetailStripTxt.fontSizeMax = 17f;

            Image footer = ForestUiWidgets.MakeSlicedImage("FloraCodexFooter", rootRt, ForestComicUiSkin.SolidWhite, ForestComicUiSkin.FooterAiryAqua,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 134f + _bottomSafePad), true);
            Image topHair = ForestUiWidgets.MakeSlicedImage("FooterHairline", footer.transform, ForestComicUiSkin.SolidWhite, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f), false);
            topHair.raycastTarget = false;

            float fY = 20f + _bottomSafePad;
            ForestUiWidgets.MakeRedBackButton(footer.transform, CloseFloraCodexModal, new Vector2(20f, fY));

            ForestUiWidgets.MakeText("PtsLbl", footer.transform, "图鉴积分", 18, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-8f, fY + 76f), new Vector2(240f, 26f), outline: false);

            Image ptsBar = ForestUiWidgets.MakeRoundedProgressBar("FloraPtsBar", footer.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-8f, fY + 40f), new Vector2(360f, 30f),
                new Color32(46, 204, 113, 255), out _flCodexPtsFill, innerPad: 3f);
            _flCodexPtsTxt = ForestUiWidgets.MakeText("PtsVal", ptsBar.transform, "0/20", 19, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            ForestUiWidgets.MakeText("PtsLegend", footer.transform,
                "<color=#2486D6>稀有+10</color>  ·  <color=#8A38C4>史诗+20</color>  ·  <color=#D68212>传说+30</color>", 17, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-8f, fY + 8f), new Vector2(380f, 26f), outline: false);

            _flCodexCrateRt = ForestUiWidgets.MakeRect("BtnFloraCrate", footer.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, fY + 12f), new Vector2(106f, 106f));
            _flCodexCrateImg = _flCodexCrateRt.gameObject.AddComponent<Image>();
            _flCodexCrateImg.sprite = ForestComicUiSkin.GetArt("ico_farm_crate", ForestComicUiSkin.GetArt("ico_choice_crate"));
            _flCodexCrateImg.preserveAspect = true;
            Button crateBtn = _flCodexCrateRt.gameObject.AddComponent<Button>();
            crateBtn.targetGraphic = _flCodexCrateImg;
            crateBtn.onClick.AddListener(OnFloraCodexCrateClicked);
            ForestUiWidgets.AttachButtonFeedback(crateBtn, GameSfx.UiClick, haptic: true);

            Image crateDot = ForestUiWidgets.MakeIcon("CrateDot", _flCodexCrateRt, ForestComicUiSkin.RedDotBadge,
                new Vector2(-4f, -4f), new Vector2(28f, 28f), new Vector2(1f, 1f));
            _flCodexCrateRedDot = crateDot.gameObject;

            _flCodexCrateStatusBg = ForestUiWidgets.MakeSlicedImage("CrateTag", _flCodexCrateRt, ForestComicUiSkin.SlimDarkPill, new Color32(28, 168, 92, 245),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(96f, 28f), false);
            _flCodexCrateStatusTxt = ForestUiWidgets.MakeText("TagTxt", _flCodexCrateStatusBg.transform, "可领取", 16, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_flCodexCrateStatusTxt);

            _floraCodexModal.SetActive(false);
        }

        public void OpenFloraCodexModal()
        {
            if (_floraCodexModal == null) return;
            CloseFarmGardenSubModals();
            _floraCodexModal.SetActive(true);
            _floraCodexModal.transform.SetAsLastSibling();
            RefreshFloraCodexModal();
        }

        void CloseFloraCodexModal()
        {
            if (_floraCodexModal != null) _floraCodexModal.SetActive(false);
            SyncFarmGardenUi();
        }

        void RefreshFloraCodexModal()
        {
            if (_floraCodexModal == null) return;
            int discovered = _sim.GetDiscoveredFloraCount();
            int total = ForestSurvivalSim.FloraCatalog.Length;
            _flCodexCollectHeaderTxt.text = $"已收集 {discovered}/{total}";

            for (int i = 0; i < _floraCodexCells.Count; i++)
            {
                FloraCodexCellRef cell = _floraCodexCells[i];
                bool unlocked = _sim.DiscoveredFloraRecords.TryGetValue(cell.def.id, out FloraRecord rec) && rec != null && rec.count > 0;
                if (unlocked)
                {
                    cell.frameImg.sprite = cell.def.rarity == FloraRarity.Legendary
                        ? ForestComicUiSkin.ClippedCardOrange
                        : (cell.def.rarity == FloraRarity.Epic ? ForestComicUiSkin.ClippedCardPurple : ForestComicUiSkin.ClippedCardBlue);
                    cell.frameImg.color = Color.white;
                    cell.floraImg.color = Color.white;
                    cell.nameTxt.text = cell.def.name;
                    cell.nameTxt.color = ForestComicUiSkin.InkDark;
                    cell.badgeRoot.SetActive(true);
                    cell.badgeTxt.text = $"×{rec.count}";
                }
                else
                {
                    cell.frameImg.sprite = ForestComicUiSkin.ClippedCardGrey;
                    cell.frameImg.color = cell.def.rarity == FloraRarity.Legendary
                        ? new Color32(190, 180, 160, 255)
                        : (cell.def.rarity == FloraRarity.Epic ? new Color32(180, 184, 198, 255) : new Color32(226, 232, 238, 255));
                    cell.floraImg.color = new Color(0.07f, 0.09f, 0.13f, 0.90f);
                    cell.nameTxt.text = "???";
                    cell.nameTxt.color = ForestComicUiSkin.InkMuted;
                    cell.badgeRoot.SetActive(false);
                }
                cell.selectRing.SetActive(unlocked && _selectedFloraCodexId == cell.def.id);
            }

            int pts = _sim.GetFloraCodexPoints();
            bool hasMore = _sim.HasNextFloraMilestone();
            bool canClaim = _sim.CanClaimFloraCodexMilestone();
            FloraMilestoneDef m = _sim.GetCurrentOrFinalFloraMilestone();
            int target = hasMore ? m.targetPoints : ForestSurvivalSim.GetMaxFloraCodexPoints();

            _flCodexPtsTxt.text = $"{pts}/{target}";
            _flCodexPtsFill.fillAmount = target > 0 ? Mathf.Clamp01((float)pts / target) : 1f;
            _flCodexCrateRedDot.SetActive(canClaim);

            if (!hasMore)
            {
                _flCodexCrateStatusBg.color = new Color32(118, 134, 148, 230);
                _flCodexCrateStatusTxt.text = "已全领";
            }
            else if (canClaim)
            {
                _flCodexCrateStatusBg.color = new Color32(26, 174, 86, 250);
                _flCodexCrateStatusTxt.text = "可领取";
            }
            else
            {
                _flCodexCrateStatusBg.color = new Color32(58, 92, 118, 230);
                _flCodexCrateStatusTxt.text = $"差{Mathf.Max(1, target - pts)}分";
            }
        }

        void OnFloraCodexCellClicked(FloraSpeciesDef def)
        {
            if (def == null) return;
            if (_sim.DiscoveredFloraRecords.TryGetValue(def.id, out FloraRecord rec) && rec != null && rec.count > 0)
            {
                _selectedFloraCodexId = def.id;
                string rTag = ForestSurvivalSim.GetFloraRarityLabel(def.rarity);
                string szPrefix = def.unitLabel == "kg" ? "最大" : "最高";
                _flCodexDetailStripTxt.text = $"【{def.name} · {rTag}】{szPrefix} {rec.maxSizeVal:F1}{def.unitLabel} · 已收 {rec.count} 次 — {def.botanicalNote}";
                RefreshFloraCodexModal();
            }
            else
            {
                string rTag = ForestSurvivalSim.GetFloraRarityLabel(def.rarity);
                string tip = def.rarity >= FloraRarity.Epic
                    ? $"未解锁【{rTag}奇花】· 手动滑扫收割、撒堆肥或金蜂授粉即可邂逅！（+{def.codexPoints} 积分）"
                    : $"未解锁【{rTag}奇花】· 田园滑扫丰收即有概率变异发现！（+{def.codexPoints} 积分）";
                _flCodexDetailStripTxt.text = tip;
            }
        }

        void OnFloraCodexCrateClicked()
        {
            if (_sim.TryClaimNextFloraCodexMilestone(out string summary))
            {
                ForestAudioManager.Play(GameSfx.QuestClaim, 0.95f, 0.03f, 0.12f);
                ShowCenterToast(summary);
                _flCodexDetailStripTxt.text = "已领取 " + summary;
                RefreshFloraCodexModal();
                SyncFarmGardenUi();
            }
            else if (_sim.HasNextFloraMilestone())
            {
                FloraMilestoneDef m = _sim.GetCurrentOrFinalFloraMilestone();
                string preview = $"下档【{m.crateTitle}】(需 {m.targetPoints} 分)：铜币+{m.rewardCoins} · 堆肥+{m.rewardCompost} · {ForestSurvivalSim.ResName(m.bonusItem)}×{m.bonusItemCount}";
                _flCodexDetailStripTxt.text = preview;
                ShowCenterToast(preview);
            }
            else
            {
                ShowCenterToast("全部 7 档奇花图鉴补给箱均已领完！");
            }
        }

        void CloseFarmGardenSubModals()
        {
            if (_floraRevealOverlay != null) _floraRevealOverlay.SetActive(false);
            if (_farmToolModal != null) _farmToolModal.SetActive(false);
            if (_floraCodexModal != null) _floraCodexModal.SetActive(false);
        }

        // =====================================================================
        // 进入/退出山林田园舞台 & 一指滑扫交互
        // =====================================================================
        public void EnterFarmGardenMode(CropSeedKind? focusSeed = null)
        {
            CampNode fn = _sim.Find("farm_a");
            if (fn == null) return;
            CloseAllModals();
            CloseFarmGardenSubModals();
            if (fn.state != NodeState.Active)
            {
                JumpToNodeById(fn.id);
                return;
            }

            if (focusSeed.HasValue)
            {
                _lastFarmSeedKind = focusSeed.Value;
                _activeFarmTool = (FarmGardenTool)(int)focusSeed.Value;
            }

            _inFarmGardenMode = true;
            _panning = false;
            _swipedPlotsThisStroke.Clear();
            _swipeHarvestCombo = 0;
            _hasPendingFloraReveal = false;
            _beePlotIndex = -1;
            _beeSpawnCooldown = 2.5f;

            _mainHudLayer.SetActive(false);
            _worldTrackLayer.SetActive(false);
            _farmGardenStage.SetActive(true);
            _farmGardenStage.transform.SetAsLastSibling();
            ForestAudioManager.Play(GameSfx.UiDrawer, 0.80f, 0.03f, 0.12f);
            SyncFarmGardenUi();
        }

        public void ExitFarmGardenMode()
        {
            if (!_inFarmGardenMode) return;
            CloseFarmGardenSubModals();
            _inFarmGardenMode = false;
            _farmGardenStage.SetActive(false);
            _mainHudLayer.SetActive(true);
            _worldTrackLayer.SetActive(true);
        }

        void SelectFarmGardenTool(FarmGardenTool tool)
        {
            _activeFarmTool = tool;
            if (tool != FarmGardenTool.Compost)
                _lastFarmSeedKind = (CropSeedKind)(int)tool;
            SyncFarmGardenUi();
        }

        void ToggleFarmGardenAuto()
        {
            _sim.AutoReplantFarm = !_sim.AutoReplantFarm;
            SyncFarmGardenUi();
            ShowCenterToast(_sim.AutoReplantFarm
                ? "稻草人托管已开启（自动续种与丰收；手动滑扫可出史诗/传说奇花）"
                : "已切回手动田园（单指滑扫连割 · 变异率翻倍）");
        }

        void OnGardenExpandFarmClicked()
        {
            CampNode fn = _sim.Find("farm_a");
            if (fn == null) return;
            ExitFarmGardenMode();
            OpenBuildConfirmCard(fn);
        }

        int HitTestGardenPlot(Vector2 localPos)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _gardenPlots.Length; i++)
            {
                FarmPlotUiCell cell = _gardenPlots[i];
                if (cell == null) continue;
                Vector2 d = localPos - cell.localCenter;
                // 精准 2:1 等距菱形曼哈顿命中距离，绝不误触相邻田块！
                float isoDist = Mathf.Abs(d.x) / 122f + Mathf.Abs(d.y) / 66f;
                if (isoDist <= 1.05f && isoDist < bestDist)
                {
                    bestDist = isoDist;
                    best = i;
                }
            }
            return best;
        }

        void HandleFarmFieldStrokePoint(Vector2 localPos, bool isDown)
        {
            if (_floraRevealOverlay != null && _floraRevealOverlay.activeSelf) return;
            if (_farmToolModal != null && _farmToolModal.activeSelf) return;
            if (_floraCodexModal != null && _floraCodexModal.activeSelf) return;

            if (isDown)
            {
                _swipedPlotsThisStroke.Clear();
                _swipeHarvestCombo = 0;
                _hasPendingFloraReveal = false;
                _strokeDragging = true;
            }

            if (_swipeTrailDotImg != null)
            {
                _swipeTrailDotImg.gameObject.SetActive(true);
                _swipeTrailDotRt.anchoredPosition = localPos;
            }

            int idx = HitTestGardenPlot(localPos);
            if (idx < 0 || _swipedPlotsThisStroke.Contains(idx)) return;
            _swipedPlotsThisStroke.Add(idx);

            InteractGardenPlot(idx, isDirectTap: isDown);
        }

        void HandleFarmFieldStrokeEnd()
        {
            _strokeDragging = false;
            if (_swipeTrailDotImg != null) _swipeTrailDotImg.gameObject.SetActive(false);
            if (_swipeHarvestCombo >= 3)
            {
                SpawnFarmFloatPop(new Vector2(0f, 195f), $"★ 镰刀连收 ×{_swipeHarvestCombo}！丰收暴击！★", ForestComicUiSkin.AccentGold, 1.45f);
            }
            if (_hasPendingFloraReveal)
            {
                _hasPendingFloraReveal = false;
                ShowFloraCatchReveal(_pendingFloraReveal);
            }
            _swipedPlotsThisStroke.Clear();
            _swipeHarvestCombo = 0;
        }

        void InteractGardenPlot(int plotIdx, bool isDirectTap)
        {
            int cap = _sim.GetFarmPlotCap();
            FarmPlotUiCell cell = _gardenPlots[plotIdx];

            // 1. 优先响应金蜂授粉微事件！
            if (_beePlotIndex == plotIdx && _beeLifeTimer > 0f)
            {
                if (_sim.TryPollinateFarmPlot(plotIdx, out string pMsg))
                {
                    _beePlotIndex = -1;
                    _beeLifeTimer = 0f;
                    _beeImg.gameObject.SetActive(false);
                    cell.bounceTimer = 0.28f;
                    ForestAudioManager.Play(GameSfx.PickupPop, 0.94f, 0.04f, 0.08f);
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 44f), "★ 金蜂授粉！变异率×2 ★", ForestComicUiSkin.AccentGold, 1.35f);
                    SyncFarmGardenUi();
                    return;
                }
            }

            // 2. 未解锁荒地：轻点即跳农田升级扩建卡
            if (plotIdx >= cap)
            {
                if (isDirectTap)
                {
                    CampNode fn = _sim.Find("farm_a");
                    int reqLv = plotIdx < 6 ? 2 : 3;
                    if (fn != null && fn.level < fn.maxLevel)
                    {
                        ShowCenterToast($"升级农田至 Lv.{reqLv} 解锁更多良田！");
                        OnGardenExpandFarmClicked();
                    }
                }
                return;
            }

            FarmPlotSlot sl = _sim.FarmPlots[plotIdx];

            // 3. 成熟作物 -> 镰刀连片收割！
            if (sl.phase == FarmPhase.Ripe)
            {
                _swipeHarvestCombo++;
                if (_sim.TryHarvestFarmPlotRich(plotIdx, isManual: true, _swipeHarvestCombo, out FarmHarvestOutcome outcome))
                {
                    cell.bounceTimer = 0.26f;
                    ForestAudioManager.PlayPitched(GameSfx.FarmHarvest, 0.94f + Mathf.Min(7, _swipeHarvestCombo - 1) * 0.06f, 0.86f, 0.04f);

                    string popText = outcome.isRareFlora
                        ? $"★ 变异【{outcome.flora.name}】!"
                        : (outcome.isCritMultiplier
                            ? $"暴击! {ForestSurvivalSim.ResName(outcome.mainYieldRes)}+{outcome.mainYieldAmount}"
                            : $"{ForestSurvivalSim.ResName(outcome.mainYieldRes)}+{outcome.mainYieldAmount}");
                    Color popCol = outcome.isRareFlora ? ForestComicUiSkin.AccentGold
                        : (outcome.isCritMultiplier ? new Color32(255, 224, 96, 255) : new Color32(158, 255, 178, 255));
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 38f), popText, popCol, 1.15f);

                    if (outcome.isRareFlora && outcome.flora != null)
                    {
                        // 若本次滑扫尚未结束，优先保留稀有度最高的一株在松手瞬间高光揭晓！
                        if (!_hasPendingFloraReveal || outcome.flora.rarity > _pendingFloraReveal.flora.rarity || outcome.isNewDiscovery)
                        {
                            _pendingFloraReveal = outcome;
                            _hasPendingFloraReveal = true;
                        }
                    }
                    SyncFarmGardenUi();
                }
                return;
            }

            // 4. 空土块 -> 滑扫播种当前所选种子！
            if (sl.phase == FarmPhase.DryTilled)
            {
                CropSeedKind seedToUse = _activeFarmTool == FarmGardenTool.Compost
                    ? _lastFarmSeedKind
                    : (CropSeedKind)(int)_activeFarmTool;
                if (_sim.TryPlantFarmPlot(plotIdx, seedToUse, allowCoinEmergencyBuy: true, out string pMsg))
                {
                    cell.bounceTimer = 0.24f;
                    ForestAudioManager.PlayPitched(GameSfx.FarmPlant, 0.94f + (_swipedPlotsThisStroke.Count % 6) * 0.055f, 0.84f, 0.04f);
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 32f), "播种完成！", new Color32(198, 255, 184, 255), 0.95f);
                    SyncFarmGardenUi();
                }
                else if (isDirectTap && !string.IsNullOrEmpty(pMsg))
                {
                    ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.12f);
                    ShowCenterToast(pMsg);
                }
                return;
            }

            // 5. 生长中田块 -> 撒堆肥催熟拉高变异，或浇水加速！
            if (sl.phase == FarmPhase.Growing)
            {
                if (_activeFarmTool == FarmGardenTool.Compost || (isDirectTap && !sl.fertilized && _sim.Get(SurvRes.Compost) > 0))
                {
                    if (_sim.TryFertilizeFarmPlot(plotIdx, out string fMsg))
                    {
                        cell.bounceTimer = 0.25f;
                        ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.86f, 0.04f, 0.08f);
                        SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 36f), "施肥催熟 +55% 变异↑", new Color32(255, 224, 118, 255), 1.15f);
                        SyncFarmGardenUi();
                    }
                    else if (isDirectTap && !string.IsNullOrEmpty(fMsg))
                    {
                        ShowCenterToast(fMsg);
                    }
                }
                else if (!sl.watered)
                {
                    if (_sim.TryWaterFarmPlot(plotIdx, out _))
                    {
                        cell.bounceTimer = 0.20f;
                        ForestAudioManager.Play(GameSfx.PickupPop, 0.80f, 0.04f, 0.08f);
                        SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 32f), "山泉浇灌 +40%", new Color32(138, 234, 255, 255), 1.0f);
                        SyncFarmGardenUi();
                    }
                }
            }
        }

        void SpawnFarmFloatPop(Vector2 pos, string text, Color col, float dur)
        {
            for (int i = 0; i < _farmFloatPool.Count; i++)
            {
                FarmFloatPop p = _farmFloatPool[i];
                if (p.timer <= 0f)
                {
                    p.startPos = pos;
                    p.rt.anchoredPosition = pos;
                    p.txt.text = text;
                    p.txt.color = col;
                    p.duration = dur;
                    p.timer = dur;
                    p.txt.gameObject.SetActive(true);
                    p.rt.SetAsLastSibling();
                    return;
                }
            }
        }

        void SyncFarmGardenUi()
        {
            if (_farmGardenStage == null) return;
            _gdTopResTxt.text = $"蔬{_sim.Get(SurvRes.Veggie)} · 麻{_sim.Get(SurvRes.Cloth)} · 药{_sim.Get(SurvRes.Herb)}";
            _gdTopToolTxt.text = $"Lv.{_sim.FarmToolLevel}";
            _gdModeHintTxt.text = _sim.AutoReplantFarm
                ? $"稻草人托管中 · 稳产原料 · 图鉴 {_sim.GetDiscoveredFloraCount()}/{ForestSurvivalSim.FloraCatalog.Length}"
                : $"单指滑扫播种收割 · 变异率翻倍 · 图鉴 {_sim.GetDiscoveredFloraCount()}/{ForestSurvivalSim.FloraCatalog.Length}";

            int cap = _sim.GetFarmPlotCap();
            CampNode fn = _sim.Find("farm_a");
            bool canExpand = cap < ForestSurvivalSim.MaxFarmPlots && fn != null && fn.level < fn.maxLevel;
            _gdExpandBtnRoot.SetActive(canExpand);
            if (canExpand)
                _gdExpandBtnTxt.text = $"扩田({cap}/9)";

            for (int i = 0; i < _gardenPlots.Length; i++)
            {
                FarmPlotUiCell cell = _gardenPlots[i];
                if (cell == null) continue;
                bool unlocked = i < cap && i < _sim.FarmPlots.Count;
                if (!unlocked)
                {
                    cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_locked");
                    cell.bedImg.color = Color.white;
                    cell.cropImg.gameObject.SetActive(false);
                    cell.pollGlowImg.gameObject.SetActive(false);
                    cell.timerRoot.SetActive(false);
                    cell.ripeBadgeRoot.SetActive(false);
                    cell.lockBadgeRoot.SetActive(true);
                    cell.lockBadgeTxt.text = i < 6 ? "农田Lv.2" : "农田Lv.3";
                    continue;
                }

                cell.lockBadgeRoot.SetActive(false);
                FarmPlotSlot sl = _sim.FarmPlots[i];
                cell.pollGlowImg.gameObject.SetActive(sl.pollinated || sl.fertilized);
                cell.pollGlowImg.color = sl.pollinated
                    ? new Color(1f, 0.88f, 0.22f, 0.56f)
                    : new Color(0.56f, 0.96f, 0.42f, 0.40f);

                if (sl.phase == FarmPhase.DryTilled)
                {
                    cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_dry");
                    cell.cropImg.gameObject.SetActive(false);
                    cell.timerRoot.SetActive(false);
                    cell.ripeBadgeRoot.SetActive(false);
                }
                else if (sl.phase == FarmPhase.Growing)
                {
                    float prog = sl.duration > 0.01f ? Mathf.Clamp01(sl.timer / sl.duration) : 0f;
                    cell.bedImg.sprite = ForestComicUiSkin.GetArt(prog >= 0.45f ? "farm_plot_grow" : "farm_plot_wet");
                    cell.cropImg.gameObject.SetActive(false);
                    cell.timerRoot.SetActive(true);
                    cell.timerFill.fillAmount = Mathf.Max(0.06f, prog);
                    cell.timerFill.color = sl.pollinated
                        ? new Color32(255, 204, 42, 255)
                        : (sl.fertilized ? new Color32(142, 234, 62, 255) : new Color32(46, 204, 113, 255));
                    cell.ripeBadgeRoot.SetActive(false);
                }
                else // Ripe
                {
                    cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_wet");
                    string cropKey = sl.seedKind == CropSeedKind.Flax ? "farm_crop_flax"
                        : (sl.seedKind == CropSeedKind.Herb ? "farm_crop_herb"
                        : (sl.seedKind == CropSeedKind.Golden ? "farm_crop_golden" : "farm_crop_veggie"));
                    cell.cropImg.sprite = ForestComicUiSkin.GetArt(cropKey, ForestComicUiSkin.GetArt("farm_plot_grow"));
                    cell.cropImg.gameObject.SetActive(true);
                    cell.timerRoot.SetActive(false);
                    cell.ripeBadgeRoot.SetActive(true);
                }
            }

            // 工具托盘计数与选中态
            SurvRes[] tRes = { SurvRes.SeedVeggie, SurvRes.SeedFlax, SurvRes.SeedHerb, SurvRes.SeedGolden, SurvRes.Compost };
            for (int i = 0; i < 5; i++)
            {
                _gdToolCntTxts[i].text = _sim.Get(tRes[i]).ToString();
                _gdToolSelectRings[i].SetActive((int)_activeFarmTool == i);
            }

            if (_gdUpgradeDot != null) _gdUpgradeDot.SetActive(_sim.CanUpgradeFarmTool());
            if (_gdCodexDot != null) _gdCodexDot.SetActive(_sim.CanClaimFloraCodexMilestone());
            if (_gdAutoCardBg != null)
                _gdAutoCardBg.color = _sim.AutoReplantFarm ? new Color32(186, 248, 224, 255) : Color.white;
            if (_gdAutoSubLbl != null)
                _gdAutoSubLbl.text = _sim.AutoReplantFarm ? "自动:开" : "自动";
        }

        void TickFarmGardenMode(float dt)
        {
            _gardenAnimClock += dt;

            // 1. 全屏奇花揭晓动画
            if (_floraRevealOverlay != null && _floraRevealOverlay.activeSelf)
            {
                _floraRevealTimer += dt;
                if (_floraRevealSunburst != null)
                    _floraRevealSunburst.rectTransform.Rotate(0f, 0f, 26f * dt);
                if (_floraRevealRt != null)
                {
                    float pop = Mathf.Clamp01(_floraRevealTimer / 0.28f);
                    float easeOutBack = 1f + 2.2f * Mathf.Pow(pop - 1f, 3f) + 1.2f * Mathf.Pow(pop - 1f, 2f);
                    float sc = Mathf.Lerp(0.25f, 1.0f, pop < 1f ? easeOutBack : 1f);
                    float sway = pop >= 1f ? Mathf.Sin(_floraRevealTimer * 3.4f) * 4.0f : 0f;
                    _floraRevealRt.localScale = Vector3.one * sc;
                    _floraRevealRt.localEulerAngles = new Vector3(0f, 0f, sway);
                }
                return;
            }

            // 2. 奇花图鉴补给箱脉动
            if (_floraCodexModal != null && _floraCodexModal.activeSelf)
            {
                _floraCodexPulseClock += dt;
                if (_flCodexCrateRt != null)
                {
                    float s = _sim.CanClaimFloraCodexMilestone()
                        ? 1f + Mathf.Sin(_floraCodexPulseClock * 6.5f) * 0.07f
                        : 1f;
                    _flCodexCrateRt.localScale = new Vector3(s, s, 1f);
                }
                return;
            }

            if (_farmToolModal != null && _farmToolModal.activeSelf)
                return;

            // 3. 田块动态摇曳、弹性缩放与进度条实时刷新
            int cap = _sim.GetFarmPlotCap();
            bool needFullSync = false;
            for (int i = 0; i < _gardenPlots.Length; i++)
            {
                FarmPlotUiCell cell = _gardenPlots[i];
                if (cell == null) continue;
                if (cell.bounceTimer > 0f)
                {
                    cell.bounceTimer = Mathf.Max(0f, cell.bounceTimer - dt);
                    float u = cell.bounceTimer / 0.25f;
                    float s = 1f + Mathf.Sin(u * Mathf.PI) * 0.12f;
                    cell.rootRt.localScale = new Vector3(s, s, 1f);
                }
                else if (cell.rootRt.localScale != Vector3.one)
                {
                    cell.rootRt.localScale = Vector3.one;
                }

                if (i < cap && i < _sim.FarmPlots.Count)
                {
                    FarmPlotSlot sl = _sim.FarmPlots[i];
                    if (sl.phase == FarmPhase.Growing)
                    {
                        float prog = sl.duration > 0.01f ? Mathf.Clamp01(sl.timer / sl.duration) : 0f;
                        if (cell.timerRoot.activeSelf) cell.timerFill.fillAmount = Mathf.Max(0.06f, prog);
                        else needFullSync = true;
                        if (prog >= 0.45f && cell.bedImg.sprite != ForestComicUiSkin.GetArt("farm_plot_grow"))
                            cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_grow");
                    }
                    else if (sl.phase == FarmPhase.Ripe)
                    {
                        if (!cell.cropImg.gameObject.activeSelf) needFullSync = true;
                        float sway = Mathf.Sin(_gardenAnimClock * 3.8f + i * 0.9f);
                        cell.cropRt.localScale = new Vector3(1f + sway * 0.03f, 1f - sway * 0.025f, 1f);
                        cell.cropRt.localEulerAngles = new Vector3(0f, 0f, sway * 3.0f);
                    }
                }
            }
            if (needFullSync) SyncFarmGardenUi();

            // 4. 金蜂授粉微事件调度
            if (_beePlotIndex >= 0 && _beeLifeTimer > 0f)
            {
                _beeLifeTimer -= dt;
                bool valid = _beePlotIndex < cap && _sim.FarmPlots[_beePlotIndex].phase != FarmPhase.DryTilled && !_sim.FarmPlots[_beePlotIndex].pollinated;
                if (_beeLifeTimer <= 0f || !valid)
                {
                    _beePlotIndex = -1;
                    _beeImg.gameObject.SetActive(false);
                    _beeSpawnCooldown = 4.5f;
                }
                else
                {
                    Vector2 baseP = _gardenPlots[_beePlotIndex].localCenter + new Vector2(0f, 52f);
                    _beeRt.anchoredPosition = baseP + new Vector2(Mathf.Sin(_gardenAnimClock * 4.5f) * 24f, Mathf.Sin(_gardenAnimClock * 9.0f) * 10f);
                    _beeRt.localScale = new Vector3(Mathf.Cos(_gardenAnimClock * 4.5f) >= 0f ? 1f : -1f, 1f, 1f);
                }
            }
            else
            {
                _beeSpawnCooldown -= dt;
                if (_beeSpawnCooldown <= 0f)
                {
                    _beeSpawnCooldown = 5.5f;
                    var cands = new List<int>(9);
                    for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                        if (_sim.FarmPlots[i].phase != FarmPhase.DryTilled && !_sim.FarmPlots[i].pollinated)
                            cands.Add(i);
                    if (cands.Count > 0)
                    {
                        _beePlotIndex = cands[UnityEngine.Random.Range(0, cands.Count)];
                        _beeLifeTimer = 7.5f;
                        _beeImg.gameObject.SetActive(true);
                        _beeRt.SetAsLastSibling();
                    }
                }
            }

            // 5. 自动稻草人温和托管（开自动时每 0.6s 顺手收 1 块熟田或补播 1 块空田）
            if (_sim.AutoReplantFarm && !_strokeDragging)
            {
                _autoFarmTickTimer -= dt;
                if (_autoFarmTickTimer <= 0f)
                {
                    _autoFarmTickTimer = 0.65f;
                    bool acted = false;
                    for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                    {
                        if (_sim.FarmPlots[i].phase == FarmPhase.Ripe)
                        {
                            if (_sim.TryHarvestFarmPlotRich(i, isManual: false, 1, out FarmHarvestOutcome o))
                            {
                                _gardenPlots[i].bounceTimer = 0.22f;
                                SpawnFarmFloatPop(_gardenPlots[i].localCenter + new Vector2(0f, 36f),
                                    $"{ForestSurvivalSim.ResName(o.mainYieldRes)}+{o.mainYieldAmount}", new Color32(186, 255, 198, 255), 0.95f);
                                acted = true;
                                break;
                            }
                        }
                    }
                    if (!acted)
                    {
                        for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                        {
                            if (_sim.FarmPlots[i].phase == FarmPhase.DryTilled)
                            {
                                CropSeedKind sk = _sim.FarmPlots[i].lastSeedKind;
                                if (_sim.Get(ForestSurvivalSim.SeedResFor(sk)) > 0 && _sim.TryPlantFarmPlot(i, sk, false, out _))
                                {
                                    _gardenPlots[i].bounceTimer = 0.20f;
                                    acted = true;
                                    break;
                                }
                            }
                        }
                    }
                    if (acted) SyncFarmGardenUi();
                }
            }

            // 6. 飘字动画更新
            for (int i = 0; i < _farmFloatPool.Count; i++)
            {
                FarmFloatPop p = _farmFloatPool[i];
                if (p.timer <= 0f) continue;
                p.timer -= dt;
                if (p.timer <= 0f)
                {
                    p.txt.gameObject.SetActive(false);
                }
                else
                {
                    float u = 1f - p.timer / Mathf.Max(0.01f, p.duration);
                    p.rt.anchoredPosition = p.startPos + new Vector2(0f, u * 54f);
                    Color c = p.txt.color;
                    c.a = u < 0.7f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.7f) / 0.3f);
                    p.txt.color = c;
                }
            }
        }
    }
}
