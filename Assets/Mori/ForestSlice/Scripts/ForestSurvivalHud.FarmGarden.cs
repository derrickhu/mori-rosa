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
            public Image shadowImg;
            public Image bedImg;
            public Image mutantHaloImg;
            public RectTransform mutantHaloRt;
            public Image sproutImg;
            public RectTransform sproutRt;
            public Image cropImg;
            public RectTransform cropRt;
            public Image sparkleImg;
            public RectTransform sparkleRt;
            // 以下处于顶层 PlotHudLayer，永不被前排作物遮挡
            public GameObject timerRoot;
            public Image timerFill;
            public GameObject lockBadgeRoot;
            public TextMeshProUGUI lockBadgeTxt;
            public GameObject mutantTagRoot;
            public RectTransform mutantTagRt;
            public Image mutantTagBg;
            public TextMeshProUGUI mutantTagTxt;
            public float bounceTimer;
            public float splashPulse;
            public bool isVisibleMutant;
            public FloraRarity mutantRarity;
        }

        sealed class FarmVfxParticle
        {
            public RectTransform rt;
            public Image img;
            public Vector2 pos;
            public Vector2 vel;
            public Vector2 target;
            public bool homing;
            public float gravity;
            public float timer;
            public float duration;
            public float spinSpeed;
            public float baseScale;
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

        // --- 田园舞台状态（v2 3×4 连片沃土 + 巨物变异直出田间 + 丰收筐即时变现） ---
        GameObject _farmGardenStage;
        bool _inFarmGardenMode;
        CropSeedKind _lastFarmSeedKind = CropSeedKind.Veggie;

        RectTransform _farmFieldRt;
        RectTransform _farmPlotHudLayer;
        RectTransform _farmVfxLayer;
        readonly FarmPlotUiCell[] _gardenPlots = new FarmPlotUiCell[ForestSurvivalSim.MaxFarmPlots];
        readonly HashSet<int> _swipedPlotsThisStroke = new HashSet<int>();
        readonly Queue<int> _cascadeReapQueue = new Queue<int>(16);
        float _cascadeReapTimer;
        int _swipeHarvestCombo;
        bool _hasPendingFloraReveal;
        FarmHarvestOutcome _pendingFloraReveal;
        bool _strokeDragging;
        float _farmHitStopTimer;

        static readonly float[] HarvestMusicalScale =
        {
            1.00f, 1.06f, 1.12f, 1.19f, 1.26f, 1.33f,
            1.41f, 1.50f, 1.59f, 1.68f, 1.78f, 1.89f,
        };

        // 活跃动态农具跟随光标（镰刀挥割 / 水壶浇灌 / 麻袋播撒）+ 8 点顺滑拖尾
        RectTransform _toolCursorRt;
        Image _toolCursorImg;
        float _toolCursorVisibleTimer;
        float _toolCursorSwingClock;
        int _toolCursorKind; // 0=sickle, 1=watercan, 2=seedbag
        readonly RectTransform[] _swipeRibbonRts = new RectTransform[8];
        readonly Image[] _swipeRibbonImgs = new Image[8];
        readonly float[] _swipeRibbonAges = new float[8];
        int _swipeRibbonHead;

        // 36 槽零 GC 物理特效粒子池（水花、种粒、飞果进丰收筐、变异金星）
        readonly List<FarmVfxParticle> _farmVfxPool = new List<FarmVfxParticle>(36);

        // 田间金蜂授粉事件
        int _beePlotIndex = -1;
        float _beeSpawnCooldown = 5.0f;
        float _beeLifeTimer;
        RectTransform _beeRt;
        Image _beeImg;

        // 浮字对象池（零 GC）
        readonly List<FarmFloatPop> _farmFloatPool = new List<FarmFloatPop>(12);
        float _gardenAnimClock;

        // 顶部精简状态、实体丰收筐与单层白纸底栏控件
        TextMeshProUGUI _gdTopResTxt, _gdTopToolTxt;
        GameObject _gdExpandBtnRoot;
        TextMeshProUGUI _gdExpandBtnTxt;

        // 右上实体藤编丰收筐（接住所有飞果，满 12 格一键装车爆奖！）
        RectTransform _gdBasketRt;
        Image _gdBasketIconImg;
        RectTransform _gdBasketHaloRt;
        Image _gdBasketFillImg;
        Image _gdBasketPillBg;
        TextMeshProUGUI _gdBasketTxt;
        GameObject _gdBasketRedDot;
        float _gdBasketBounceTimer;

        // 底部单层手绘白纸底栏 + 4 种子弹出选择条
        Image _gdSeedBtnBg, _gdSeedBtnIcon;
        TextMeshProUGUI _gdSeedBtnTxt;
        GameObject _gdSeedPopover;
        readonly Image[] _gdSeedOptBgs = new Image[4];
        readonly TextMeshProUGUI[] _gdSeedOptCntTxts = new TextMeshProUGUI[4];
        readonly GameObject[] _gdSeedOptRings = new GameObject[4];

        Image _gdQuickActionBg, _gdQuickActionIcon;
        TextMeshProUGUI _gdQuickActionTxt;
        TextMeshProUGUI _gdCodexCountTag;
        GameObject _gdUpgradeDot, _gdCodexDot;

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

            // 1. 全屏开阔晴日草坪田园实景底图（上部树林木栏+石井，中下部 75% 全开阔草坪！）
            Image bgImg = ForestUiWidgets.MakeSlicedImage("GardenBackdrop", _farmGardenStage.transform,
                ForestComicUiSkin.GetArt("farm_garden_stage_bg"), new Color32(114, 178, 96, 255),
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

            // 2. 左上极简单行深靛胶囊（与主营地 HUD 视觉完全统一，删除杂乱二行说明条！）
            Image topPill = ForestUiWidgets.MakeSlicedImage("GardenTopPill", _farmGardenStage.transform, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, topY), new Vector2(364f, 44f), false);
            ForestUiWidgets.MakeIcon("VegIco", topPill.transform, ForestComicUiSkin.ResIcon(SurvRes.Veggie),
                new Vector2(-156f, 0f), new Vector2(30f, 30f));
            _gdTopResTxt = ForestUiWidgets.MakeText("ResTxt", topPill.transform, "蔬0 · 麻0 · 药0", 16, new Color32(244, 248, 255, 255), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.72f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(-44f, 0f), outline: false);
            _gdTopResTxt.enableWordWrapping = false;
            _gdTopToolTxt = ForestUiWidgets.MakeText("ToolTxt", topPill.transform, "农具Lv.1", 15, ForestComicUiSkin.AccentGold, TextAnchor.MiddleRight,
                new Vector2(0.64f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(-12f, 0f), outline: false);
            _gdTopToolTxt.enableWordWrapping = false;

            // 右上音频钮 + 扩田快捷钮（严格避开微信胶囊）
            float rightSafeTopY = -(_capsuleClearPad + 30f);
            AttachCompactAudioButton(_farmGardenStage.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, rightSafeTopY), new Vector2(54f, 50f), showSubLabel: false);

            Button expandBtn = ForestUiWidgets.MakeJellyButton("BtnExpandFarm", _farmGardenStage.transform, ForestComicUiSkin.BtnGreen, "扩田(6/12)", 16,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-78f, rightSafeTopY - 2f), new Vector2(126f, 46f),
                OnGardenExpandFarmClicked, out _gdExpandBtnTxt);
            var expRt = expandBtn.GetComponent<RectTransform>();
            expRt.pivot = new Vector2(1f, 1f);
            expRt.anchoredPosition = new Vector2(-78f, rightSafeTopY - 2f);
            _gdExpandBtnRoot = expandBtn.gameObject;

            // 3. 中央 3×4 (12 块) 无缝连片沃土大农田（宽阔大气，占幅近 60%！）
            _farmFieldRt = ForestUiWidgets.MakeRect("FarmField3x4", _farmGardenStage.transform,
                new Vector2(0.5f, 0.485f), new Vector2(0.5f, 0.485f), new Vector2(0.5f, 0.485f),
                Vector2.zero, new Vector2(750f, 700f));
            var padImg = _farmFieldRt.gameObject.AddComponent<Image>();
            padImg.color = new Color(1f, 1f, 1f, 0.002f);
            padImg.raycastTarget = true;
            var swipePad = _farmFieldRt.gameObject.AddComponent<FarmGardenSwipePad>();
            swipePad.OnStrokePoint = HandleFarmFieldStrokePoint;
            swipePad.OnStrokeEnd = HandleFarmFieldStrokeEnd;

            // 独立三层渲染：Bed+LivingPlants 层 -> 永不遮挡的 PlotHudOverlay 层 -> 顶部交互特效层
            RectTransform bedsLayer = ForestUiWidgets.Stretch("BedsAndPlantsLayer", _farmFieldRt);
            _farmPlotHudLayer = ForestUiWidgets.Stretch("PlotHudOverlayLayer", _farmFieldRt);
            _farmVfxLayer = ForestUiWidgets.Stretch("FarmVfxOverlayLayer", _farmFieldRt);

            // 按等距深度 (r + c) 从后往前创建 3×4 = 12 块无缝连片沃土田块
            var orderList = new List<int>(ForestSurvivalSim.MaxFarmPlots);
            for (int idx = 0; idx < ForestSurvivalSim.MaxFarmPlots; idx++) orderList.Add(idx);
            orderList.Sort((a, b) =>
            {
                int da = (a / 4) + (a % 4);
                int db = (b / 4) + (b % 4);
                return da != db ? da.CompareTo(db) : a.CompareTo(b);
            });

            for (int d = 0; d < orderList.Count; d++)
            {
                int idx = orderList[d];
                int r = idx / 4; // 0..2 (3行)
                int c = idx % 4; // 0..3 (4列)
                float u = c - 1.5f;
                float v = r - 1.0f;
                float px = (u - v) * 102f;
                float py = -(u + v) * 54f - 14f;
                float flipX = ((idx % 2) == 1) ? -1f : 1f;

                RectTransform cellRt = ForestUiWidgets.MakeRect("Plot_" + idx, bedsLayer,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(px, py), new Vector2(226f, 226f));

                // 柔和接地阴影
                Image shadowImg = ForestUiWidgets.MakeIcon("GroundShadow", cellRt, ForestComicUiSkin.WhiteSoftCircle,
                    new Vector2(0f, -8f), new Vector2(214f, 110f));
                shadowImg.color = new Color(0.06f, 0.14f, 0.04f, 0.24f);
                shadowImg.raycastTarget = false;

                Image bedImg = ForestUiWidgets.MakeIcon("Bed", cellRt, ForestComicUiSkin.GetArt("farm_plot_dry"),
                    Vector2.zero, new Vector2(222f, 222f));
                bedImg.raycastTarget = false;

                // 巨型变异奇花底层旋转放射光环（平时隐藏，出巨物时大放异彩！）
                Image mutantHalo = ForestUiWidgets.MakeIcon("MutantHalo", cellRt, ForestComicUiSkin.Sunburst,
                    new Vector2(0f, 32f), new Vector2(236f, 236f));
                mutantHalo.color = new Color(1f, 0.88f, 0.28f, 0.72f);
                mutantHalo.raycastTarget = false;
                mutantHalo.gameObject.SetActive(false);

                // 阶段 1：破土嫩芽（0%~45%）
                Image sproutImg = ForestUiWidgets.MakeIcon("Sprouts", cellRt, ForestComicUiSkin.GetArt("farm_sprouts_row"),
                    new Vector2(0f, 16f), new Vector2(138f, 138f));
                sproutImg.raycastTarget = false;
                sproutImg.rectTransform.localScale = new Vector3(flipX, 1f, 1f);
                sproutImg.gameObject.SetActive(false);

                // 生长进度条紧贴本块沃土内部（严禁挂在全局顶层，彻底杜绝压在前排大花脸上！）
                Image tTrack = ForestUiWidgets.MakeRoundedProgressBar("GrowBar_" + idx, cellRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -38f), new Vector2(78f, 12f), new Color32(46, 208, 112, 255), out Image tFill, innerPad: 1.5f);
                tTrack.gameObject.SetActive(false);

                // 阶段 2/3：饱满大主体成熟作物 / 破土而出的巨型变异奇花！
                Image cropImg = ForestUiWidgets.MakeIcon("Crop", cellRt, ForestComicUiSkin.GetArt("farm_crop_veggie"),
                    new Vector2(0f, 30f), new Vector2(194f, 194f));
                cropImg.raycastTarget = false;
                cropImg.rectTransform.localScale = new Vector3(flipX, 1f, 1f);
                cropImg.gameObject.SetActive(false);

                // 熟果/变异晴日闪烁光星
                Image sparkleImg = ForestUiWidgets.MakeIcon("Sparkle", cellRt, ForestComicUiSkin.GetUiArt("ww_xp_star", ForestComicUiSkin.WhiteSoftCircle),
                    new Vector2(46f, 74f), new Vector2(30f, 30f));
                sparkleImg.color = new Color(1f, 0.96f, 0.62f, 0.95f);
                sparkleImg.raycastTarget = false;
                sparkleImg.gameObject.SetActive(false);

                // --- 以下均挂在 _farmPlotHudLayer（巨型变异顶标与未解锁木牌，永不被作物遮挡） ---
                Image mTagBg = ForestUiWidgets.MakeSlicedImage("MutantTag_" + idx, _farmPlotHudLayer, ForestComicUiSkin.HudGlassStrip, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(px, py + 124f), new Vector2(96f, 26f), false);
                mTagBg.raycastTarget = false;
                TextMeshProUGUI mTagTxt = ForestUiWidgets.MakeText("MTxt", mTagBg.transform, "★传说", 14, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                mTagTxt.enableWordWrapping = false;
                mTagBg.gameObject.SetActive(false);

                // 未解锁草坪柔和木牌（清爽小巧不刺眼）
                Image lockBadge = ForestUiWidgets.MakeSlicedImage("LockBadge_" + idx, _farmPlotHudLayer, ForestComicUiSkin.SlimDarkPill, new Color32(62, 46, 30, 198),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(px, py - 4f), new Vector2(64f, 22f), false);
                TextMeshProUGUI lockTxt = ForestUiWidgets.MakeText("LTxt", lockBadge.transform, "Lv.2", 13, new Color32(255, 240, 186, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                lockBadge.gameObject.SetActive(false);

                _gardenPlots[idx] = new FarmPlotUiCell
                {
                    index = idx,
                    localCenter = new Vector2(px, py),
                    rootRt = cellRt,
                    shadowImg = shadowImg,
                    bedImg = bedImg,
                    mutantHaloImg = mutantHalo,
                    mutantHaloRt = mutantHalo.rectTransform,
                    sproutImg = sproutImg,
                    sproutRt = sproutImg.rectTransform,
                    cropImg = cropImg,
                    cropRt = cropImg.rectTransform,
                    sparkleImg = sparkleImg,
                    sparkleRt = sparkleImg.rectTransform,
                    timerRoot = tTrack.gameObject,
                    timerFill = tFill,
                    lockBadgeRoot = lockBadge.gameObject,
                    lockBadgeTxt = lockTxt,
                    mutantTagRoot = mTagBg.gameObject,
                    mutantTagRt = mTagBg.rectTransform,
                    mutantTagBg = mTagBg,
                    mutantTagTxt = mTagTxt,
                };
            }

            // 3b. 左侧晴日草坪【实体丰收大花篮】（安放在木栅栏前方的开阔草坪上，彻底避开右上石井屋顶与全田块！）
            RectTransform basketRoot = ForestUiWidgets.MakeRect("HarvestBasketWidget", _farmGardenStage.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -(_topSafePad + 286f)), new Vector2(142f, 146f));
            _gdBasketRt = basketRoot;
            Image basketHalo = ForestUiWidgets.MakeIcon("BasketHalo", basketRoot, ForestComicUiSkin.Sunburst,
                new Vector2(0f, 12f), new Vector2(158f, 158f));
            basketHalo.color = new Color(1f, 0.88f, 0.30f, 0.78f);
            basketHalo.raycastTarget = false;
            basketHalo.gameObject.SetActive(false);
            _gdBasketHaloRt = basketHalo.rectTransform;

            Image basketShadow = ForestUiWidgets.MakeIcon("BasketShadow", basketRoot, ForestComicUiSkin.WhiteSoftCircle,
                new Vector2(0f, -26f), new Vector2(106f, 26f));
            basketShadow.color = new Color(0.06f, 0.14f, 0.04f, 0.34f);
            basketShadow.raycastTarget = false;

            _gdBasketIconImg = ForestUiWidgets.MakeIcon("BasketIco", basketRoot,
                ForestComicUiSkin.GetArt("ico_farm_basket", ForestComicUiSkin.ResIcon(SurvRes.Veggie)),
                new Vector2(0f, 14f), new Vector2(108f, 108f));
            _gdBasketIconImg.raycastTarget = true;
            var basketBtn = _gdBasketIconImg.gameObject.AddComponent<Button>();
            basketBtn.targetGraphic = _gdBasketIconImg;
            basketBtn.onClick.AddListener(OnFarmBasketClicked);
            ForestUiWidgets.AttachButtonFeedback(basketBtn, GameSfx.CoinChime, haptic: true);

            _gdBasketRedDot = ForestUiWidgets.MakeIcon("BasketDot", basketRoot, ForestComicUiSkin.HudBangDiamond,
                new Vector2(44f, 52f), new Vector2(28f, 28f)).gameObject;
            _gdBasketRedDot.SetActive(false);

            // 丰收筐进度胶囊
            _gdBasketPillBg = ForestUiWidgets.MakeSlicedImage("BasketPill", basketRoot, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(134f, 32f), true);
            var bPillBtn = _gdBasketPillBg.gameObject.AddComponent<Button>();
            bPillBtn.targetGraphic = _gdBasketPillBg;
            bPillBtn.onClick.AddListener(OnFarmBasketClicked);

            RectTransform bfTrack = ForestUiWidgets.MakeRect("FillTrack", _gdBasketPillBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(-10f, 5f));
            Image bfTrackImg = bfTrack.gameObject.AddComponent<Image>();
            bfTrackImg.color = new Color(0f, 0f, 0f, 0.35f);
            bfTrackImg.raycastTarget = false;
            _gdBasketFillImg = ForestUiWidgets.MakeRect("Fill", bfTrack, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            _gdBasketFillImg.sprite = ForestComicUiSkin.WhiteSoftCircle;
            _gdBasketFillImg.type = Image.Type.Filled;
            _gdBasketFillImg.fillMethod = Image.FillMethod.Horizontal;
            _gdBasketFillImg.color = new Color32(255, 206, 62, 255);
            _gdBasketFillImg.raycastTarget = false;

            _gdBasketTxt = ForestUiWidgets.MakeText("BasketTxt", _gdBasketPillBg.transform, "丰收 0/12", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(-8f, -4f), outline: false);
            _gdBasketTxt.enableWordWrapping = false;

            // 田间金蜂授粉事件精灵
            _beeImg = ForestUiWidgets.MakeIcon("FieldGoldenBee", _farmPlotHudLayer,
                ForestComicUiSkin.GetArt("ico_farm_bee", ForestComicUiSkin.RedDotBadge),
                Vector2.zero, new Vector2(74f, 74f));
            _beeImg.raycastTarget = false;
            _beeRt = _beeImg.rectTransform;
            _beeImg.gameObject.SetActive(false);

            // 8 点金色漫画滑扫弧光拖尾
            for (int i = 0; i < _swipeRibbonRts.Length; i++)
            {
                Image dot = ForestUiWidgets.MakeIcon("SwipeRibbon_" + i, _farmVfxLayer, ForestComicUiSkin.WhiteSoftCircle,
                    Vector2.zero, new Vector2(34f, 34f));
                dot.color = new Color(1f, 0.96f, 0.68f, 0f);
                dot.raycastTarget = false;
                dot.gameObject.SetActive(false);
                _swipeRibbonImgs[i] = dot;
                _swipeRibbonRts[i] = dot.rectTransform;
            }

            // 36 槽零 GC 物理特效粒子（水花 / 撒种 / 飞果砸筐 / 金星）
            _farmVfxPool.Clear();
            for (int i = 0; i < 36; i++)
            {
                Image pi = ForestUiWidgets.MakeIcon("FarmVfx_" + i, _farmVfxLayer, ForestComicUiSkin.WhiteSoftCircle,
                    Vector2.zero, new Vector2(32f, 32f));
                pi.raycastTarget = false;
                pi.gameObject.SetActive(false);
                _farmVfxPool.Add(new FarmVfxParticle { rt = pi.rectTransform, img = pi });
            }

            // 手绘跟随农具光标（镰刀挥割 / 水壶倾倒 / 种子袋播撒）
            _toolCursorImg = ForestUiWidgets.MakeIcon("ActiveToolCursor", _farmVfxLayer,
                ForestComicUiSkin.GetArt("ico_farm_sickle", ForestComicUiSkin.WhiteSoftCircle),
                Vector2.zero, new Vector2(96f, 96f));
            _toolCursorImg.raycastTarget = false;
            _toolCursorRt = _toolCursorImg.rectTransform;
            _toolCursorImg.gameObject.SetActive(false);

            // 预建 12 个零 GC 田间飘字槽
            _farmFloatPool.Clear();
            for (int i = 0; i < 12; i++)
            {
                TextMeshProUGUI ft = ForestUiWidgets.MakeText("FarmPop_" + i, _farmVfxLayer, "", 22, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 38f), outline: true);
                ft.gameObject.SetActive(false);
                _farmFloatPool.Add(new FarmFloatPop { rt = ft.rectTransform, txt = ft });
            }

            // 4. 极简单层手绘白纸底栏（告别重重叠叠双层花哨底条，与主营地白纸底栏 100% 呼应！）
            float barH = 104f + _bottomSafePad;
            RectTransform barRt = ForestUiWidgets.MakeRect("FarmCleanBottomBar", _farmGardenStage.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, barH));
            Image barBg = barRt.gameObject.AddComponent<Image>();
            barBg.color = new Color32(246, 249, 255, 250);
            barBg.raycastTarget = true;

            RectTransform topLineRt = ForestUiWidgets.MakeRect("InkTopBorder", barRt,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3.5f));
            Image topLineImg = topLineRt.gameObject.AddComponent<Image>();
            topLineImg.color = new Color32(24, 30, 52, 255);
            topLineImg.raycastTarget = false;

            float rowY = 52f + _bottomSafePad;

            // 4a. 左：红色返回按钮
            Button backBtn = ForestUiWidgets.MakeJellyButton("BtnFarmBack", barRt, ForestComicUiSkin.BtnRed, "", 24,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-316f, rowY), new Vector2(82f, 68f),
                ExitFarmGardenMode, out _);
            Image backImg = backBtn.GetComponent<Image>();
            Sprite backArt = ForestComicUiSkin.GetUiArt("ww_btn_back_red");
            if (backArt != null) { backImg.sprite = backArt; backImg.type = Image.Type.Simple; backImg.preserveAspect = true; }
            else ForestUiWidgets.MakeText("Arr", backBtn.transform, "↩", 30, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // 4b. 中左：种子快捷选择胶囊（点击弹出 4 种子气泡，零常驻杂乱色块！）
            _gdSeedBtnBg = ForestUiWidgets.MakeSlicedImage("BtnSeedPicker", barRt, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-162f, rowY), new Vector2(186f, 68f), true);
            Button seedPickBtn = _gdSeedBtnBg.gameObject.AddComponent<Button>();
            seedPickBtn.targetGraphic = _gdSeedBtnBg;
            seedPickBtn.onClick.AddListener(ToggleSeedPopover);
            ForestUiWidgets.AttachButtonFeedback(seedPickBtn, GameSfx.UiClick, haptic: true);

            _gdSeedBtnIcon = ForestUiWidgets.MakeIcon("SeedIco", _gdSeedBtnBg.transform, ForestComicUiSkin.ResIcon(SurvRes.SeedVeggie),
                new Vector2(-60f, 0f), new Vector2(44f, 44f));
            _gdSeedBtnIcon.raycastTarget = false;
            _gdSeedBtnTxt = ForestUiWidgets.MakeText("SeedTxt", _gdSeedBtnBg.transform, "山薯 ×0 ▼", 18, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(-64f, 0f), outline: false);
            _gdSeedBtnTxt.enableWordWrapping = false;
            _gdSeedBtnTxt.enableAutoSizing = true;
            _gdSeedBtnTxt.fontSizeMin = 14f;
            _gdSeedBtnTxt.fontSizeMax = 18f;

            // 4c. 中右：智能爽点主钮（堆肥一键催熟 / 一键播满 / 一键音乐连割）
            Button quickBtn = ForestUiWidgets.MakeJellyButton("BtnFarmSmartAction", barRt, ForestComicUiSkin.BtnGreen, "", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(54f, rowY), new Vector2(210f, 70f),
                OnFarmSmartActionClicked, out _);
            _gdQuickActionBg = quickBtn.GetComponent<Image>();
            _gdQuickActionIcon = ForestUiWidgets.MakeIcon("ActIco", quickBtn.transform, ForestComicUiSkin.ResIcon(SurvRes.Compost),
                new Vector2(-68f, 2f), new Vector2(40f, 40f));
            _gdQuickActionIcon.raycastTarget = false;
            _gdQuickActionTxt = ForestUiWidgets.MakeText("ActTxt", quickBtn.transform, "堆肥催熟", 20, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 2f), new Vector2(-46f, 0f), outline: true);
            _gdQuickActionTxt.enableWordWrapping = false;
            _gdQuickActionTxt.enableAutoSizing = true;
            _gdQuickActionTxt.fontSizeMin = 15f;
            _gdQuickActionTxt.fontSizeMax = 20f;

            // 4d. 右侧二钮：【升级】+【图鉴】
            MakeCompactFarmDockBtn(barRt, "BtnFarmUpgrade", new Vector2(216f, rowY),
                ForestComicUiSkin.GetArt("ico_farm_tool_upgrade", ForestComicUiSkin.GetArt("ico_hammer")),
                "升级", OpenFarmToolUpgradeModal, out _, out _gdUpgradeDot);

            MakeCompactFarmDockBtn(barRt, "BtnFarmCodex", new Vector2(304f, rowY),
                ForestComicUiSkin.GetArt("ico_farm_codex", ForestComicUiSkin.ResIcon(SurvRes.Herb)),
                "图鉴", OpenFloraCodexModal, out _gdCodexCountTag, out _gdCodexDot);

            // 4e. 悬浮 4 种子选择气泡条（点【种子胶囊】时弹出，选完即收起）
            Image popBg = ForestUiWidgets.MakeSlicedImage("SeedPopover", _farmGardenStage.transform, ForestComicUiSkin.ParchmentPanel, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-28f, barH + 14f), new Vector2(536f, 118f), true);
            _gdSeedPopover = popBg.gameObject;

            string[] sLabels = { "山薯", "亚麻", "草药", "金种" };
            SurvRes[] sRes = { SurvRes.SeedVeggie, SurvRes.SeedFlax, SurvRes.SeedHerb, SurvRes.SeedGolden };
            Sprite[] sSkins =
            {
                ForestComicUiSkin.ClippedCardGreen,
                ForestComicUiSkin.ClippedCardBlue,
                ForestComicUiSkin.ClippedCardPurple,
                ForestComicUiSkin.ClippedCardOrange,
            };
            for (int i = 0; i < 4; i++)
            {
                int sIdx = i;
                float sx = -192f + i * 128f;
                Image sCard = ForestUiWidgets.MakeSlicedImage("SeedOpt_" + i, popBg.transform, sSkins[i], Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(sx, 0f), new Vector2(114f, 94f), true);
                sCard.type = Image.Type.Simple;
                sCard.preserveAspect = false;
                Button sb = sCard.gameObject.AddComponent<Button>();
                sb.targetGraphic = sCard;
                sb.onClick.AddListener(() => SelectSeedFromPopover((CropSeedKind)sIdx));
                ForestUiWidgets.AttachButtonFeedback(sb, GameSfx.UiClick, haptic: true);
                _gdSeedOptBgs[i] = sCard;

                ForestUiWidgets.MakeIcon("Ico", sCard.transform, ForestComicUiSkin.ResIcon(sRes[i]), new Vector2(0f, 14f), new Vector2(46f, 46f));
                ForestUiWidgets.MakeText("Nm", sCard.transform, sLabels[i], 16, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-4f, 22f), outline: true);

                Image cntPill = ForestUiWidgets.MakeSlicedImage("Cnt", sCard.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.08f, 0.14f, 0.24f, 0.92f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(46f, 22f), false);
                _gdSeedOptCntTxts[i] = ForestUiWidgets.MakeText("Val", cntPill.transform, "0", 13, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);

                Image ring = ForestUiWidgets.MakeSlicedImage("Sel", sCard.transform, ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f), false);
                _gdSeedOptRings[i] = ring.gameObject;
            }
            _gdSeedPopover.SetActive(false);

            // 构建三大子界面（保留既有品质弹窗）
            BuildFloraRevealOverlay();
            BuildFarmToolUpgradeModal();
            BuildFloraCodexModal();

            _farmGardenStage.SetActive(false);
        }

        void MakeCompactFarmDockBtn(Transform parent, string name, Vector2 pos, Sprite icon, string label, Action onClick, out TextMeshProUGUI lblOut, out GameObject dotOut)
        {
            RectTransform rt = ForestUiWidgets.MakeRect(name, parent,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), pos, new Vector2(76f, 76f));
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.002f);
            bg.raycastTarget = true;
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
            ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: true);

            Image ico = ForestUiWidgets.MakeIcon("Ico", rt, icon, new Vector2(0f, 12f), new Vector2(52f, 52f));
            ico.raycastTarget = false;

            lblOut = ForestUiWidgets.MakeText("Lbl", rt, label, 16, ForestComicUiSkin.InkDark, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 24f), outline: false);
            lblOut.enableWordWrapping = false;

            Image dot = ForestUiWidgets.MakeIcon("Dot", rt, ForestComicUiSkin.HudBangDiamond, new Vector2(24f, 30f), new Vector2(22f, 22f));
            dot.raycastTarget = false;
            dotOut = dot.gameObject;
            dotOut.SetActive(false);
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
        void ClearActiveCampOverlayFx()
        {
            for (int i = 0; i < _flyIcons.Count; i++)
                if (_flyIcons[i]?.img != null) Destroy(_flyIcons[i].img.gameObject);
            _flyIcons.Clear();
            for (int i = 0; i < _worldToasts.Count; i++)
                if (_worldToasts[i]?.rt != null) Destroy(_worldToasts[i].rt.gameObject);
            _worldToasts.Clear();
        }

        void TriggerToolCursor(int kind, Vector2 localPos)
        {
            if (_toolCursorImg == null) return;
            _toolCursorKind = kind;
            string spKey = kind == 0 ? "ico_farm_sickle" : (kind == 1 ? "ico_farm_watercan" : "ico_farm_seedbag_pour");
            _toolCursorImg.sprite = ForestComicUiSkin.GetArt(spKey, ForestComicUiSkin.WhiteSoftCircle);
            _toolCursorRt.anchoredPosition = localPos + new Vector2(28f, 32f);
            _toolCursorVisibleTimer = 0.45f;
            _toolCursorSwingClock = 0f;
            _toolCursorImg.gameObject.SetActive(true);
            _toolCursorRt.SetAsLastSibling();
        }

        FarmVfxParticle AllocFarmVfx()
        {
            for (int i = 0; i < _farmVfxPool.Count; i++)
                if (_farmVfxPool[i].timer <= 0f) return _farmVfxPool[i];
            return _farmVfxPool.Count > 0 ? _farmVfxPool[0] : null;
        }

        void SpawnWaterSplashVfx(Vector2 center)
        {
            for (int i = 0; i < 6; i++)
            {
                FarmVfxParticle p = AllocFarmVfx();
                if (p == null) break;
                float ang = Mathf.Lerp(45f, 135f, i / 5f) + UnityEngine.Random.Range(-10f, 10f);
                float spd = UnityEngine.Random.Range(150f, 250f);
                p.img.sprite = ForestComicUiSkin.WhiteSoftCircle;
                p.img.color = (i % 2 == 0) ? new Color32(72, 212, 255, 245) : new Color32(198, 246, 255, 245);
                p.pos = center + new Vector2(UnityEngine.Random.Range(-24f, 24f), 12f);
                p.vel = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad) * spd, Mathf.Sin(ang * Mathf.Deg2Rad) * spd);
                p.gravity = -580f;
                p.homing = false;
                p.duration = 0.48f;
                p.timer = p.duration;
                p.spinSpeed = 0f;
                p.baseScale = UnityEngine.Random.Range(0.42f, 0.72f);
                p.rt.sizeDelta = new Vector2(24f, 30f);
                p.rt.anchoredPosition = p.pos;
                p.rt.localEulerAngles = Vector3.zero;
                p.img.gameObject.SetActive(true);
            }
        }

        void SpawnSeedScatterVfx(Vector2 center)
        {
            for (int i = 0; i < 5; i++)
            {
                FarmVfxParticle p = AllocFarmVfx();
                if (p == null) break;
                p.img.sprite = ForestComicUiSkin.WhiteSoftCircle;
                p.img.color = (i % 2 == 0) ? new Color32(252, 216, 106, 255) : new Color32(168, 232, 92, 255);
                p.pos = center + new Vector2(UnityEngine.Random.Range(-22f, 22f), 38f);
                p.vel = new Vector2(UnityEngine.Random.Range(-85f, 85f), UnityEngine.Random.Range(75f, 145f));
                p.gravity = -520f;
                p.homing = false;
                p.duration = 0.42f;
                p.timer = p.duration;
                p.spinSpeed = 0f;
                p.baseScale = 0.46f;
                p.rt.sizeDelta = new Vector2(20f, 20f);
                p.rt.anchoredPosition = p.pos;
                p.img.gameObject.SetActive(true);
            }
        }

        Vector2 GetHarvestBasketVfxTarget()
        {
            if (_gdBasketIconImg != null && _farmVfxLayer != null)
            {
                Vector3 wp = _gdBasketIconImg.rectTransform.TransformPoint(_gdBasketIconImg.rectTransform.rect.center);
                return (Vector2)_farmVfxLayer.InverseTransformPoint(wp);
            }
            return new Vector2(280f, 360f);
        }

        void SpawnHarvestFlyBurst(Vector2 center, Sprite customSprite, SurvRes mainRes, int count = 3)
        {
            Sprite ico = customSprite != null ? customSprite : ForestComicUiSkin.ResIcon(mainRes);
            Vector2 basketTarget = GetHarvestBasketVfxTarget();
            for (int i = 0; i < count; i++)
            {
                FarmVfxParticle p = AllocFarmVfx();
                if (p == null) break;
                p.img.sprite = ico;
                p.img.color = Color.white;
                float fan = (i - (count - 1) * 0.5f);
                p.pos = center + new Vector2(fan * 22f, 24f);
                p.vel = new Vector2(fan * 120f + UnityEngine.Random.Range(-25f, 25f), UnityEngine.Random.Range(220f, 310f));
                p.target = basketTarget;
                p.homing = true;
                p.gravity = -480f;
                p.duration = 0.56f + i * 0.055f;
                p.timer = p.duration;
                p.spinSpeed = fan * 220f;
                p.baseScale = customSprite != null ? 1.18f : 1.0f;
                p.rt.sizeDelta = new Vector2(48f, 48f);
                p.rt.anchoredPosition = p.pos;
                p.img.gameObject.SetActive(true);
            }
        }

        void SpawnSparkleBurst(Vector2 center, Color col)
        {
            Sprite star = ForestComicUiSkin.GetUiArt("ww_xp_star", ForestComicUiSkin.WhiteSoftCircle);
            for (int i = 0; i < 6; i++)
            {
                FarmVfxParticle p = AllocFarmVfx();
                if (p == null) break;
                float ang = i * 60f + UnityEngine.Random.Range(-15f, 15f);
                float spd = UnityEngine.Random.Range(110f, 195f);
                p.img.sprite = star;
                p.img.color = col;
                p.pos = center + new Vector2(0f, 20f);
                p.vel = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad) * spd, Mathf.Sin(ang * Mathf.Deg2Rad) * spd + 40f);
                p.gravity = -180f;
                p.homing = false;
                p.duration = 0.56f;
                p.timer = p.duration;
                p.spinSpeed = 220f;
                p.baseScale = 0.85f;
                p.rt.sizeDelta = new Vector2(30f, 30f);
                p.rt.anchoredPosition = p.pos;
                p.img.gameObject.SetActive(true);
            }
        }

        static string GetGrowSpriteKey(CropSeedKind seed)
        {
            switch (seed)
            {
                case CropSeedKind.Flax: return "farm_grow_flax";
                case CropSeedKind.Herb: return "farm_grow_herb";
                case CropSeedKind.Golden: return "farm_grow_golden";
                default: return "farm_grow_veggie";
            }
        }

        static string GetRipeSpriteKey(CropSeedKind seed)
        {
            switch (seed)
            {
                case CropSeedKind.Flax: return "farm_crop_flax";
                case CropSeedKind.Herb: return "farm_crop_herb";
                case CropSeedKind.Golden: return "farm_crop_golden";
                default: return "farm_crop_veggie";
            }
        }

        static SurvRes GetPinResForSeed(CropSeedKind seed)
        {
            switch (seed)
            {
                case CropSeedKind.Flax: return SurvRes.Cloth;
                case CropSeedKind.Herb: return SurvRes.Herb;
                case CropSeedKind.Golden: return SurvRes.SeedGolden;
                default: return SurvRes.Veggie;
            }
        }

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
                _lastFarmSeedKind = focusSeed.Value;

            _sim.EnsureRipePlotsRolledForDisplay();

            _inFarmGardenMode = true;
            _panning = false;
            _swipedPlotsThisStroke.Clear();
            _cascadeReapQueue.Clear();
            _cascadeReapTimer = 0f;
            _swipeHarvestCombo = 0;
            _hasPendingFloraReveal = false;
            _farmHitStopTimer = 0f;
            _beePlotIndex = -1;
            _beeSpawnCooldown = 4.0f;
            _toolCursorVisibleTimer = 0f;
            if (_toolCursorImg != null) _toolCursorImg.gameObject.SetActive(false);
            if (_gdSeedPopover != null) _gdSeedPopover.SetActive(false);

            ClearActiveCampOverlayFx();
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
            if (_gdSeedPopover != null) _gdSeedPopover.SetActive(false);
            _cascadeReapQueue.Clear();
            _inFarmGardenMode = false;
            _farmGardenStage.SetActive(false);
            _mainHudLayer.SetActive(true);
            _worldTrackLayer.SetActive(true);
        }

        void ToggleSeedPopover()
        {
            if (_gdSeedPopover == null) return;
            bool next = !_gdSeedPopover.activeSelf;
            _gdSeedPopover.SetActive(next);
            if (next) SyncFarmGardenUi();
        }

        void SelectSeedFromPopover(CropSeedKind seed)
        {
            _lastFarmSeedKind = seed;
            if (_gdSeedPopover != null) _gdSeedPopover.SetActive(false);
            SyncFarmGardenUi();
        }

        void OnFarmSmartActionClicked()
        {
            if (_gdSeedPopover != null && _gdSeedPopover.activeSelf)
                _gdSeedPopover.SetActive(false);

            int cap = _sim.GetFarmPlotCap();
            int growingCnt = 0, emptyCnt = 0, ripeCnt = 0;
            for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
            {
                var ph = _sim.FarmPlots[i].phase;
                if (ph == FarmPhase.Growing) growingCnt++;
                else if (ph == FarmPhase.DryTilled) emptyCnt++;
                else ripeCnt++;
            }

            // 1. 有生长中田块且有堆肥 -> 一键撒肥催熟全田（把仓库堆肥直接转化为满田金光熟果+巨型变异！）
            if (growingCnt > 0 && _sim.Get(SurvRes.Compost) > 0)
            {
                if (_sim.TryCompostBoostAllFarmPlots(out int boosted, out int ripened, out _, out string msg))
                {
                    int mutantSpawns = 0;
                    for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                    {
                        var sl = _sim.FarmPlots[i];
                        var cell = _gardenPlots[i];
                        if (cell == null) continue;
                        if (sl.phase == FarmPhase.Ripe || sl.fertilized)
                        {
                            cell.bounceTimer = 0.28f;
                            bool isMut = sl.phase == FarmPhase.Ripe && !string.IsNullOrEmpty(sl.mutantFloraId);
                            if (isMut) mutantSpawns++;
                            SpawnSparkleBurst(cell.localCenter, isMut ? ForestComicUiSkin.AccentGold : new Color32(166, 246, 98, 255));
                        }
                    }
                    ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.90f, 0.04f, 0.06f);
                    if (mutantSpawns > 0)
                        SpawnFarmFloatPop(new Vector2(0f, 188f), $"★ 催熟爆出 {mutantSpawns} 株巨型奇花！快划过收割！★", ForestComicUiSkin.AccentGold, 1.45f);
                    else if (ripened > 0)
                        SpawnFarmFloatPop(new Vector2(0f, 188f), $"★ {ripened} 块良田瞬间成熟！一划连割！★", new Color32(182, 255, 168, 255), 1.25f);
                    else
                        ShowCenterToast(msg);
                    SyncFarmGardenUi();
                }
                return;
            }

            // 2. 有空地 -> 一键播满全田！
            if (emptyCnt > 0)
            {
                if (_sim.TryPlantAllEmptyFarmPlots(_lastFarmSeedKind, out int planted, out string msg))
                {
                    for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                    {
                        if (_sim.FarmPlots[i].phase == FarmPhase.Growing && _gardenPlots[i] != null)
                        {
                            _gardenPlots[i].bounceTimer = 0.26f;
                            SpawnSeedScatterVfx(_gardenPlots[i].localCenter);
                        }
                    }
                    ForestAudioManager.Play(GameSfx.FarmPlant, 0.88f, 0.05f, 0.06f);
                    SpawnFarmFloatPop(new Vector2(0f, 178f), $"已播满 {planted} 块良田！", new Color32(194, 255, 176, 255), 1.05f);
                    SyncFarmGardenUi();
                }
                else
                {
                    ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.10f);
                    ShowCenterToast(msg);
                }
                return;
            }

            // 3. 有成熟作物 -> 触发 0.08s 间隔音阶镰刀连割波浪（不抢手操，同样享受 Do-Re-Mi 连割飞果入筐！）
            if (ripeCnt > 0)
            {
                _cascadeReapQueue.Clear();
                _swipeHarvestCombo = 0;
                _hasPendingFloraReveal = false;
                for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                {
                    if (_sim.FarmPlots[i].phase == FarmPhase.Ripe)
                        _cascadeReapQueue.Enqueue(i);
                }
                _cascadeReapTimer = 0f;
                return;
            }

            // 4. 全部生长中但无堆肥 -> 顺手给全部未浇水田块洒泉水
            int wateredAny = 0;
            for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
            {
                if (_sim.TryTendGrowingFarmPlot(i, out _, out _, out _))
                {
                    wateredAny++;
                    if (_gardenPlots[i] != null)
                    {
                        _gardenPlots[i].bounceTimer = 0.24f;
                        SpawnWaterSplashVfx(_gardenPlots[i].localCenter);
                    }
                }
            }
            if (wateredAny > 0)
            {
                ForestAudioManager.Play(GameSfx.PickupPop, 0.85f, 0.05f, 0.06f);
                SpawnFarmFloatPop(new Vector2(0f, 178f), $"山泉浇灌 {wateredAny} 块田 +25%！", new Color32(138, 234, 255, 255), 1.05f);
                SyncFarmGardenUi();
            }
            else
            {
                ShowCenterToast("作物正在茁壮成长，前往畜牧栏可产堆肥秒催熟");
            }
        }

        void OnFarmBasketClicked()
        {
            if (_gdSeedPopover != null && _gdSeedPopover.activeSelf)
                _gdSeedPopover.SetActive(false);

            if (_sim.TryClaimFarmBasketReward(out int coins, out int gSeeds, out int hg, out string msg))
            {
                _gdBasketBounceTimer = 0.34f;
                Vector2 bPos = GetHarvestBasketVfxTarget();
                SpawnSparkleBurst(bPos, ForestComicUiSkin.AccentGold);
                ForestAudioManager.Play(GameSfx.QuestClaim, 0.94f, 0.03f, 0.08f);
                string pop = hg > 0
                    ? $"★ 丰收大卖！铜币+{coins} 金种+{gSeeds} 沙漏+{hg} ★"
                    : $"★ 丰收大卖！铜币+{coins} 黄金种+{gSeeds} ★";
                SpawnFarmFloatPop(new Vector2(0f, 200f), pop, ForestComicUiSkin.AccentGold, 1.55f);
                SyncFarmGardenUi();
            }
            else
            {
                _gdBasketBounceTimer = 0.18f;
                ShowCenterToast(msg);
            }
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
                // 精准 2:1 等距菱形曼哈顿命中距离（适配 3×4 步长 102×54）
                float isoDist = Mathf.Abs(d.x) / 104f + Mathf.Abs(d.y) / 56f;
                if (isoDist <= 1.08f && isoDist < bestDist)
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
                if (_gdSeedPopover != null && _gdSeedPopover.activeSelf)
                    _gdSeedPopover.SetActive(false);
                _cascadeReapQueue.Clear();
                _swipedPlotsThisStroke.Clear();
                _swipeHarvestCombo = 0;
                _hasPendingFloraReveal = false;
                _strokeDragging = true;
            }

            // 推进 8 点金色弧光拖尾
            _swipeRibbonHead = (_swipeRibbonHead + 1) % _swipeRibbonRts.Length;
            _swipeRibbonRts[_swipeRibbonHead].anchoredPosition = localPos;
            _swipeRibbonAges[_swipeRibbonHead] = 0.24f;
            _swipeRibbonImgs[_swipeRibbonHead].gameObject.SetActive(true);

            if (_toolCursorImg != null && _toolCursorVisibleTimer > 0f)
                _toolCursorRt.anchoredPosition = localPos + new Vector2(28f, 32f);

            int idx = HitTestGardenPlot(localPos);
            if (idx < 0 || _swipedPlotsThisStroke.Contains(idx)) return;
            _swipedPlotsThisStroke.Add(idx);

            InteractGardenPlot(idx, isDirectTap: isDown);
        }

        void HandleFarmFieldStrokeEnd()
        {
            _strokeDragging = false;
            FinalizeHarvestStrokeFeedback();
            _swipedPlotsThisStroke.Clear();
            _swipeHarvestCombo = 0;
        }

        void FinalizeHarvestStrokeFeedback()
        {
            if (_swipeHarvestCombo >= 3)
            {
                SpawnFarmFloatPop(new Vector2(0f, 198f), $"★ 镰刀连割 ×{_swipeHarvestCombo}！丰收暴击！★", ForestComicUiSkin.AccentGold, 1.45f);
            }
            if (_hasPendingFloraReveal)
            {
                _hasPendingFloraReveal = false;
                ShowFloraCatchReveal(_pendingFloraReveal);
            }
        }

        void ExecuteReapOnPlot(int plotIdx)
        {
            FarmPlotUiCell cell = _gardenPlots[plotIdx];
            _swipeHarvestCombo++;
            if (!_sim.TryHarvestFarmPlotRich(plotIdx, isManual: true, _swipeHarvestCombo, out FarmHarvestOutcome outcome, allowAutoReplant: false))
                return;

            cell.bounceTimer = 0.28f;
            TriggerToolCursor(0, cell.localCenter);
            Sprite mutantSp = (outcome.isRareFlora && outcome.flora != null)
                ? ForestComicUiSkin.GetArt(outcome.flora.spriteKey)
                : null;
            SpawnHarvestFlyBurst(cell.localCenter, mutantSp, outcome.mainYieldRes, outcome.isRareFlora ? 5 : 3);

            if (outcome.isRareFlora)
            {
                // 巨型变异收获微顿帧 + 金光大爆发！
                _farmHitStopTimer = 0.065f;
                SpawnSparkleBurst(cell.localCenter, ForestComicUiSkin.AccentGold);
                ForestAudioManager.Play(GameSfx.CoinChime, 0.96f, 0.02f, 0.04f);
            }
            else if (outcome.isCritMultiplier)
            {
                SpawnSparkleBurst(cell.localCenter, ForestComicUiSkin.AccentGold);
            }

            float notePitch = HarvestMusicalScale[Mathf.Clamp(_swipeHarvestCombo - 1, 0, HarvestMusicalScale.Length - 1)];
            ForestAudioManager.PlayPitched(GameSfx.FarmHarvest, notePitch, 0.88f, 0.03f);

            string popText = outcome.isRareFlora
                ? $"★ 巨型【{outcome.flora.name}】!"
                : (outcome.isCritMultiplier
                    ? $"暴击! {ForestSurvivalSim.ResName(outcome.mainYieldRes)}+{outcome.mainYieldAmount}"
                    : $"+{outcome.mainYieldAmount}");
            Color popCol = outcome.isRareFlora ? ForestComicUiSkin.AccentGold
                : (outcome.isCritMultiplier ? new Color32(255, 224, 96, 255) : new Color32(236, 255, 208, 255));
            SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 44f), popText, popCol, outcome.isRareFlora ? 1.35f : 0.92f);

            if (outcome.isRareFlora && outcome.flora != null)
            {
                if (!_hasPendingFloraReveal || outcome.flora.rarity > _pendingFloraReveal.flora.rarity || outcome.isNewDiscovery)
                {
                    _pendingFloraReveal = outcome;
                    _hasPendingFloraReveal = true;
                }
            }
            SyncFarmGardenUi();
        }

        void InteractGardenPlot(int plotIdx, bool isDirectTap)
        {
            int cap = _sim.GetFarmPlotCap();
            FarmPlotUiCell cell = _gardenPlots[plotIdx];

            // 1. 优先响应金蜂授粉微事件！
            if (_beePlotIndex == plotIdx && _beeLifeTimer > 0f)
            {
                if (_sim.TryPollinateFarmPlot(plotIdx, out _))
                {
                    _beePlotIndex = -1;
                    _beeLifeTimer = 0f;
                    _beeImg.gameObject.SetActive(false);
                    cell.bounceTimer = 0.30f;
                    SpawnSparkleBurst(cell.localCenter, new Color32(255, 224, 68, 255));
                    ForestAudioManager.Play(GameSfx.PickupPop, 0.94f, 0.04f, 0.08f);
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 52f), "★ 金蜂授粉！变异率翻倍 ★", ForestComicUiSkin.AccentGold, 1.35f);
                    SyncFarmGardenUi();
                    return;
                }
            }

            // 2. 未解锁草坪：轻点即跳农田升级扩建卡
            if (plotIdx >= cap)
            {
                if (isDirectTap)
                {
                    CampNode fn = _sim.Find("farm_a");
                    int reqLv = plotIdx < 9 ? 2 : 3;
                    if (fn != null && fn.level < fn.maxLevel)
                    {
                        ShowCenterToast($"升级农田至 Lv.{reqLv} 解锁更多连片沃土！");
                        OnGardenExpandFarmClicked();
                    }
                }
                return;
            }

            FarmPlotSlot sl = _sim.FarmPlots[plotIdx];

            // 3. 成熟作物 -> 亮银镰刀音阶连割，飞果抛入实体丰收筐！
            if (sl.phase == FarmPhase.Ripe)
            {
                ExecuteReapOnPlot(plotIdx);
                return;
            }

            // 4. 空土块 -> 智能一笔连播当前选中种子！
            if (sl.phase == FarmPhase.DryTilled)
            {
                if (_sim.TryPlantFarmPlot(plotIdx, _lastFarmSeedKind, allowCoinEmergencyBuy: true, out string pMsg))
                {
                    cell.bounceTimer = 0.25f;
                    TriggerToolCursor(2, cell.localCenter);
                    SpawnSeedScatterVfx(cell.localCenter);
                    float notePitch = HarvestMusicalScale[Mathf.Clamp((_swipedPlotsThisStroke.Count - 1) % 8, 0, HarvestMusicalScale.Length - 1)];
                    ForestAudioManager.PlayPitched(GameSfx.FarmPlant, notePitch, 0.82f, 0.03f);
                    SyncFarmGardenUi();
                }
                else if (isDirectTap && !string.IsNullOrEmpty(pMsg))
                {
                    ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.12f);
                    ShowCenterToast(pMsg);
                }
                return;
            }

            // 5. 生长中田块 -> 智能二合一加速（先免费洒泉水+25%，已浇水则顺手自动撒1份堆肥+55%催熟，绝不切工具、绝不报错！）
            if (sl.phase == FarmPhase.Growing)
            {
                if (_sim.TryTendGrowingFarmPlot(plotIdx, out float prog01, out bool ripened, out _))
                {
                    cell.bounceTimer = 0.22f;
                    cell.splashPulse = 0.35f;
                    TriggerToolCursor(1, cell.localCenter);
                    SpawnWaterSplashVfx(cell.localCenter);
                    ForestAudioManager.PlayPitched(GameSfx.PickupPop, 0.95f + prog01 * 0.25f, 0.80f, 0.04f);
                    if (ripened)
                    {
                        bool isMut = !string.IsNullOrEmpty(sl.mutantFloraId);
                        SpawnSparkleBurst(cell.localCenter, ForestComicUiSkin.AccentGold);
                        SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 46f),
                            isMut ? "★ 巨型奇花现世！★" : "成熟可割！", ForestComicUiSkin.AccentGold, 1.15f);
                    }
                    SyncFarmGardenUi();
                }
                else if (!sl.fertilized && _sim.Get(SurvRes.Compost) > 0 && _sim.TryFertilizeFarmPlot(plotIdx, out _))
                {
                    cell.bounceTimer = 0.26f;
                    TriggerToolCursor(2, cell.localCenter);
                    SpawnSparkleBurst(cell.localCenter, new Color32(168, 248, 92, 255));
                    ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.84f, 0.04f, 0.06f);
                    bool isMut = sl.phase == FarmPhase.Ripe && !string.IsNullOrEmpty(sl.mutantFloraId);
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 44f),
                        isMut ? "★ 堆肥催出巨型奇花！★" : (sl.phase == FarmPhase.Ripe ? "堆肥秒熟！" : "堆肥催长 +55%"),
                        isMut ? ForestComicUiSkin.AccentGold : new Color32(198, 255, 138, 255), 1.10f);
                    SyncFarmGardenUi();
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

        void ApplyPlotVisualState(FarmPlotUiCell cell, FarmPlotSlot sl, bool unlocked)
        {
            float flipX = ((cell.index % 2) == 1) ? -1f : 1f;
            cell.isVisibleMutant = false;
            if (!unlocked)
            {
                cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_locked");
                cell.bedImg.color = Color.white;
                cell.shadowImg.color = new Color(0.06f, 0.14f, 0.04f, 0.14f);
                cell.mutantHaloImg.gameObject.SetActive(false);
                cell.sproutImg.gameObject.SetActive(false);
                cell.cropImg.gameObject.SetActive(false);
                cell.sparkleImg.gameObject.SetActive(false);
                cell.timerRoot.SetActive(false);
                cell.mutantTagRoot.SetActive(false);
                cell.lockBadgeRoot.SetActive(true);
                cell.lockBadgeTxt.text = cell.index < 9 ? "Lv.2" : "Lv.3";
                return;
            }

            cell.lockBadgeRoot.SetActive(false);
            cell.shadowImg.color = new Color(0.06f, 0.14f, 0.04f, 0.24f);

            if (sl.phase == FarmPhase.DryTilled)
            {
                cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_dry");
                cell.mutantHaloImg.gameObject.SetActive(false);
                cell.sproutImg.gameObject.SetActive(false);
                cell.cropImg.gameObject.SetActive(false);
                cell.sparkleImg.gameObject.SetActive(false);
                cell.timerRoot.SetActive(false);
                cell.mutantTagRoot.SetActive(false);
            }
            else if (sl.phase == FarmPhase.Growing)
            {
                float prog = sl.duration > 0.01f ? Mathf.Clamp01(sl.timer / sl.duration) : 0f;
                string bedKey = sl.fertilized ? "farm_plot_fertilized" : (sl.watered ? "farm_plot_wet" : "farm_plot_dry");
                cell.bedImg.sprite = ForestComicUiSkin.GetArt(bedKey, ForestComicUiSkin.GetArt("farm_plot_dry"));
                cell.mutantHaloImg.gameObject.SetActive(false);
                cell.mutantTagRoot.SetActive(false);

                // 清爽两段成长：0~48% 翠绿嫩芽破土 -> 42~99% 饱满主果顺滑膨大（告别糊成一团的杂叶图！）
                bool showSprout = prog < 0.52f;
                bool showSwellCrop = prog >= 0.40f;

                cell.sproutImg.gameObject.SetActive(showSprout);
                if (showSprout)
                {
                    float sScale = Mathf.Lerp(0.48f, 0.96f, Mathf.Clamp01(prog / 0.36f));
                    float sAlpha = prog > 0.40f ? Mathf.Lerp(1f, 0f, (prog - 0.40f) / 0.12f) : 1f;
                    cell.sproutRt.localScale = new Vector3(flipX * sScale, sScale, 1f);
                    cell.sproutImg.color = new Color(1f, 1f, 1f, sAlpha);
                }

                cell.cropImg.gameObject.SetActive(showSwellCrop);
                if (showSwellCrop)
                {
                    cell.cropImg.sprite = ForestComicUiSkin.GetArt(GetRipeSpriteKey(sl.seedKind), ForestComicUiSkin.GetArt("farm_crop_veggie"));
                    cell.cropRt.sizeDelta = new Vector2(194f, 194f);
                    cell.cropRt.anchoredPosition = new Vector2(0f, 28f);
                    float cU = Mathf.Clamp01((prog - 0.40f) / 0.58f);
                    float cScale = Mathf.Lerp(0.46f, 0.92f, cU);
                    cell.cropRt.localScale = new Vector3(flipX * cScale, cScale, 1f);
                    cell.cropImg.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.45f, 0.98f, cU));
                }

                cell.sparkleImg.gameObject.SetActive(sl.pollinated);
                cell.timerRoot.SetActive(true);
                cell.timerFill.fillAmount = Mathf.Max(0.06f, prog);
                cell.timerFill.color = sl.pollinated
                    ? new Color32(255, 204, 42, 255)
                    : (sl.fertilized ? new Color32(142, 234, 62, 255) : new Color32(46, 208, 112, 255));
            }
            else // Ripe
            {
                if (!sl.mutantRolled)
                    _sim.RollMutantOnRipen(sl, allowHighRarity: true);

                string bedKey = sl.fertilized ? "farm_plot_fertilized" : "farm_plot_wet";
                cell.bedImg.sprite = ForestComicUiSkin.GetArt(bedKey, ForestComicUiSkin.GetArt("farm_plot_wet"));
                cell.sproutImg.gameObject.SetActive(false);
                cell.timerRoot.SetActive(false);

                FloraSpeciesDef mut = ForestSurvivalSim.FindFloraById(sl.mutantFloraId);
                if (mut != null)
                {
                    // 所见即所得：20 种手绘奇花异果巨物直接破土矗立在田块中央，光环旋转+顶标闪耀！
                    cell.isVisibleMutant = true;
                    cell.mutantRarity = mut.rarity;
                    cell.cropImg.sprite = ForestComicUiSkin.GetArt(mut.spriteKey, ForestComicUiSkin.GetArt(GetRipeSpriteKey(sl.seedKind)));
                    cell.cropImg.color = Color.white;
                    cell.cropRt.sizeDelta = new Vector2(236f, 236f);
                    cell.cropRt.anchoredPosition = new Vector2(0f, 48f);
                    cell.cropRt.localScale = new Vector3(flipX, 1f, 1f);
                    cell.cropImg.gameObject.SetActive(true);

                    Color haloCol = mut.rarity == FloraRarity.Legendary
                        ? new Color(1f, 0.86f, 0.22f, 0.82f)
                        : (mut.rarity == FloraRarity.Epic ? new Color(0.76f, 0.42f, 1f, 0.78f) : new Color(0.36f, 0.82f, 1f, 0.72f));
                    cell.mutantHaloImg.color = haloCol;
                    cell.mutantHaloImg.gameObject.SetActive(true);

                    cell.sparkleImg.color = mut.rarity == FloraRarity.Legendary ? new Color32(255, 240, 120, 255) : Color.white;
                    cell.sparkleImg.gameObject.SetActive(true);

                    cell.mutantTagRoot.SetActive(true);
                    cell.mutantTagTxt.text = mut.rarity == FloraRarity.Legendary ? "★传说奇花" : (mut.rarity == FloraRarity.Epic ? "★史诗变异" : "★稀有变异");
                    cell.mutantTagTxt.color = mut.rarity == FloraRarity.Legendary
                        ? (Color)new Color32(255, 224, 92, 255)
                        : (mut.rarity == FloraRarity.Epic ? (Color)new Color32(232, 186, 255, 255) : (Color)new Color32(158, 232, 255, 255));
                }
                else
                {
                    cell.cropImg.sprite = ForestComicUiSkin.GetArt(GetRipeSpriteKey(sl.seedKind), ForestComicUiSkin.GetArt("farm_crop_veggie"));
                    cell.cropImg.color = Color.white;
                    cell.cropRt.sizeDelta = new Vector2(196f, 196f);
                    cell.cropRt.anchoredPosition = new Vector2(0f, 32f);
                    cell.cropRt.localScale = new Vector3(flipX, 1f, 1f);
                    cell.cropImg.gameObject.SetActive(true);

                    cell.mutantHaloImg.gameObject.SetActive(false);
                    cell.mutantTagRoot.SetActive(false);
                    cell.sparkleImg.color = new Color(1f, 0.96f, 0.68f, 0.88f);
                    cell.sparkleImg.gameObject.SetActive(true);
                }
            }
        }

        void SyncFarmGardenUi()
        {
            if (_farmGardenStage == null) return;
            _gdTopResTxt.text = $"蔬{_sim.Get(SurvRes.Veggie)} · 麻{_sim.Get(SurvRes.Cloth)} · 药{_sim.Get(SurvRes.Herb)}";
            _gdTopToolTxt.text = $"农具Lv.{_sim.FarmToolLevel}";

            int cap = _sim.GetFarmPlotCap();
            CampNode fn = _sim.Find("farm_a");
            bool canExpand = cap < ForestSurvivalSim.MaxFarmPlots && fn != null && fn.level < fn.maxLevel;
            _gdExpandBtnRoot.SetActive(canExpand);
            if (canExpand)
                _gdExpandBtnTxt.text = $"扩田({cap}/12)";

            int growingCnt = 0, emptyCnt = 0, ripeCnt = 0;
            for (int i = 0; i < _gardenPlots.Length; i++)
            {
                FarmPlotUiCell cell = _gardenPlots[i];
                if (cell == null) continue;
                bool unlocked = i < cap && i < _sim.FarmPlots.Count;
                FarmPlotSlot sl = unlocked ? _sim.FarmPlots[i] : null;
                if (unlocked && sl != null)
                {
                    if (sl.phase == FarmPhase.Growing) growingCnt++;
                    else if (sl.phase == FarmPhase.DryTilled) emptyCnt++;
                    else ripeCnt++;
                }
                ApplyPlotVisualState(cell, sl, unlocked);
            }

            // 刷新右上实体丰收筐进度
            int bCur = _sim.FarmBasketCount;
            int bCap = ForestSurvivalSim.FarmBasketCap;
            bool bReady = _sim.CanClaimFarmBasket();
            if (_gdBasketFillImg != null)
                _gdBasketFillImg.fillAmount = Mathf.Clamp01(bCur / (float)bCap);
            if (_gdBasketHaloRt != null)
                _gdBasketHaloRt.gameObject.SetActive(bReady);
            if (_gdBasketRedDot != null)
                _gdBasketRedDot.SetActive(bReady);
            if (_gdBasketPillBg != null)
                _gdBasketPillBg.sprite = bReady ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.HudGlassStrip;
            if (_gdBasketTxt != null)
            {
                _gdBasketTxt.text = bReady ? "丰收领奖!" : $"丰收 {bCur}/{bCap}";
                _gdBasketTxt.color = bReady ? Color.white : (Color)new Color32(255, 240, 178, 255);
            }

            // 刷新底部种子选择器 + 悬浮 4 种子条
            string[] sNames = { "山薯", "亚麻", "草药", "金种" };
            SurvRes[] sRes = { SurvRes.SeedVeggie, SurvRes.SeedFlax, SurvRes.SeedHerb, SurvRes.SeedGolden };
            int selIdx = Mathf.Clamp((int)_lastFarmSeedKind, 0, 3);
            if (_gdSeedBtnIcon != null) _gdSeedBtnIcon.sprite = ForestComicUiSkin.ResIcon(sRes[selIdx]);
            if (_gdSeedBtnTxt != null) _gdSeedBtnTxt.text = $"{sNames[selIdx]} ×{_sim.Get(sRes[selIdx])} ▼";

            for (int i = 0; i < 4; i++)
            {
                if (_gdSeedOptCntTxts[i] != null) _gdSeedOptCntTxts[i].text = _sim.Get(sRes[i]).ToString();
                if (_gdSeedOptRings[i] != null) _gdSeedOptRings[i].SetActive(i == selIdx);
            }

            // 刷新底部智能主钮（有生长+堆肥=一键催熟 / 有空地=一键播满 / 全熟=一键音阶连割）
            int compostCnt = _sim.Get(SurvRes.Compost);
            if (growingCnt > 0 && compostCnt > 0)
            {
                _gdQuickActionBg.sprite = ForestComicUiSkin.BtnOrange;
                _gdQuickActionIcon.sprite = ForestComicUiSkin.ResIcon(SurvRes.Compost);
                _gdQuickActionTxt.text = $"催熟 ({compostCnt})";
            }
            else if (emptyCnt > 0)
            {
                _gdQuickActionBg.sprite = ForestComicUiSkin.BtnBlue;
                _gdQuickActionIcon.sprite = ForestComicUiSkin.ResIcon(sRes[selIdx]);
                _gdQuickActionTxt.text = $"一键播满({emptyCnt})";
            }
            else if (ripeCnt > 0)
            {
                _gdQuickActionBg.sprite = ForestComicUiSkin.BtnGreen;
                _gdQuickActionIcon.sprite = ForestComicUiSkin.GetArt("ico_farm_sickle", ForestComicUiSkin.ResIcon(SurvRes.Veggie));
                _gdQuickActionTxt.text = $"一键连割({ripeCnt})";
            }
            else
            {
                _gdQuickActionBg.sprite = ForestComicUiSkin.BtnBlue;
                _gdQuickActionIcon.sprite = ForestComicUiSkin.GetArt("ico_farm_watercan", ForestComicUiSkin.ResIcon(SurvRes.Water));
                _gdQuickActionTxt.text = "浇水提速";
            }

            if (_gdUpgradeDot != null) _gdUpgradeDot.SetActive(_sim.CanUpgradeFarmTool());
            if (_gdCodexDot != null) _gdCodexDot.SetActive(_sim.CanClaimFloraCodexMilestone());
            if (_gdCodexCountTag != null) _gdCodexCountTag.text = $"图鉴{_sim.GetDiscoveredFloraCount()}/{ForestSurvivalSim.FloraCatalog.Length}";
        }

        void TickFarmGardenMode(float dt)
        {
            if (_farmHitStopTimer > 0f)
            {
                _farmHitStopTimer = Mathf.Max(0f, _farmHitStopTimer - dt);
                return;
            }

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

            // 2b. 一键连割音阶波浪队列（每隔 0.075s 依次优雅收割，完整呈现 Do-Re-Mi 连割飞果入筐！）
            if (_cascadeReapQueue.Count > 0)
            {
                _cascadeReapTimer -= dt;
                if (_cascadeReapTimer <= 0f)
                {
                    _cascadeReapTimer = 0.075f;
                    int nextPlot = _cascadeReapQueue.Dequeue();
                    if (nextPlot >= 0 && nextPlot < _sim.FarmPlots.Count && _sim.FarmPlots[nextPlot].phase == FarmPhase.Ripe)
                        ExecuteReapOnPlot(nextPlot);
                    if (_cascadeReapQueue.Count == 0)
                    {
                        FinalizeHarvestStrokeFeedback();
                        _swipeHarvestCombo = 0;
                    }
                }
            }

            // 2c. 实体丰收筐弹性接果缩放 + 满筐旋转金光晃动
            if (_gdBasketIconImg != null)
            {
                if (_gdBasketBounceTimer > 0f)
                {
                    _gdBasketBounceTimer = Mathf.Max(0f, _gdBasketBounceTimer - dt);
                    float u = _gdBasketBounceTimer / 0.26f;
                    float s = 1f + Mathf.Sin(u * Mathf.PI) * 0.16f;
                    _gdBasketIconImg.rectTransform.localScale = new Vector3(s, 2f - s * 0.92f, 1f);
                }
                else if (_sim.CanClaimFarmBasket())
                {
                    float wob = Mathf.Sin(_gardenAnimClock * 6.2f);
                    _gdBasketIconImg.rectTransform.localScale = Vector3.one * (1.04f + wob * 0.04f);
                    _gdBasketIconImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, wob * 6f);
                }
                else
                {
                    _gdBasketIconImg.rectTransform.localScale = Vector3.one;
                    _gdBasketIconImg.rectTransform.localEulerAngles = Vector3.zero;
                }
            }
            if (_gdBasketHaloRt != null && _gdBasketHaloRt.gameObject.activeSelf)
                _gdBasketHaloRt.Rotate(0f, 0f, 24f * dt);

            // 3. 3×4 田块动态生长、饱满果丛微风摇摆、巨型变异光环旋转与顶标浮沉
            int cap = _sim.GetFarmPlotCap();
            bool needFullSync = false;
            for (int i = 0; i < _gardenPlots.Length; i++)
            {
                FarmPlotUiCell cell = _gardenPlots[i];
                if (cell == null) continue;
                float flipX = ((i % 2) == 1) ? -1f : 1f;

                if (cell.bounceTimer > 0f)
                {
                    cell.bounceTimer = Mathf.Max(0f, cell.bounceTimer - dt);
                    float u = cell.bounceTimer / 0.28f;
                    float s = 1f + Mathf.Sin(u * Mathf.PI) * 0.12f;
                    cell.rootRt.localScale = new Vector3(s, 2f - s * 0.95f, 1f);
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
                        if (!cell.timerRoot.activeSelf) needFullSync = true;
                        else ApplyPlotVisualState(cell, sl, unlocked: true);
                        float sway = Mathf.Sin(_gardenAnimClock * 3.1f + i * 1.15f);
                        if (cell.sproutImg.gameObject.activeSelf)
                            cell.sproutRt.localEulerAngles = new Vector3(0f, 0f, sway * 3.5f);
                        if (cell.cropImg.gameObject.activeSelf)
                            cell.cropRt.localEulerAngles = new Vector3(0f, 0f, sway * 2.2f);
                    }
                    else if (sl.phase == FarmPhase.Ripe)
                    {
                        if (cell.timerRoot.activeSelf || !cell.cropImg.gameObject.activeSelf) needFullSync = true;
                        float sway = Mathf.Sin(_gardenAnimClock * (cell.isVisibleMutant ? 4.4f : 3.4f) + i * 0.95f);
                        float amp = cell.isVisibleMutant ? 0.055f : 0.028f;
                        cell.cropRt.localScale = new Vector3(flipX * (1f + sway * amp), 1f - sway * (amp * 0.85f), 1f);
                        cell.cropRt.localEulerAngles = new Vector3(0f, 0f, sway * (cell.isVisibleMutant ? 4.2f : 2.4f));

                        if (cell.mutantHaloImg.gameObject.activeSelf)
                            cell.mutantHaloRt.Rotate(0f, 0f, (cell.mutantRarity == FloraRarity.Legendary ? 34f : 22f) * dt);

                        if (cell.mutantTagRoot.activeSelf)
                        {
                            float tagBob = Mathf.Sin(_gardenAnimClock * 4.8f + i * 0.7f) * 4.5f;
                            cell.mutantTagRt.anchoredPosition = cell.localCenter + new Vector2(0f, 126f + tagBob);
                        }

                        if (cell.sparkleImg.gameObject.activeSelf)
                        {
                            float tw = 0.55f + 0.45f * Mathf.Sin(_gardenAnimClock * 6.0f + i * 1.7f);
                            cell.sparkleRt.localScale = Vector3.one * tw;
                            cell.sparkleRt.Rotate(0f, 0f, 65f * dt);
                        }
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
                    _beeSpawnCooldown = 16.0f;
                }
                else
                {
                    Vector2 baseP = _gardenPlots[_beePlotIndex].localCenter + new Vector2(0f, 54f);
                    _beeRt.anchoredPosition = baseP + new Vector2(Mathf.Sin(_gardenAnimClock * 4.5f) * 26f, Mathf.Sin(_gardenAnimClock * 9.0f) * 11f);
                    _beeRt.localScale = new Vector3(Mathf.Cos(_gardenAnimClock * 4.5f) >= 0f ? 1f : -1f, 1f, 1f);
                }
            }
            else
            {
                _beeSpawnCooldown -= dt;
                if (_beeSpawnCooldown <= 0f)
                {
                    _beeSpawnCooldown = 16.0f;
                    var cands = new List<int>(12);
                    for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                        if (_sim.FarmPlots[i].phase != FarmPhase.DryTilled && !_sim.FarmPlots[i].pollinated)
                            cands.Add(i);
                    if (cands.Count > 0)
                    {
                        _beePlotIndex = cands[UnityEngine.Random.Range(0, cands.Count)];
                        _beeLifeTimer = 8.5f;
                        _beeImg.gameObject.SetActive(true);
                        _beeRt.SetAsLastSibling();
                    }
                }
            }

            // 5. 农具动态挥舞光标 + 8 点滑扫弧光拖尾
            if (_toolCursorImg != null && _toolCursorVisibleTimer > 0f)
            {
                _toolCursorVisibleTimer = Mathf.Max(0f, _toolCursorVisibleTimer - dt);
                _toolCursorSwingClock += dt;
                if (_toolCursorVisibleTimer <= 0f && !_strokeDragging)
                {
                    _toolCursorImg.gameObject.SetActive(false);
                }
                else
                {
                    float ang = _toolCursorKind == 0
                        ? Mathf.Sin(_toolCursorSwingClock * 24f) * 34f - 10f
                        : (_toolCursorKind == 1 ? -14f + Mathf.Sin(_toolCursorSwingClock * 16f) * 10f : -18f + Mathf.Sin(_toolCursorSwingClock * 18f) * 12f);
                    _toolCursorRt.localEulerAngles = new Vector3(0f, 0f, ang);
                }
            }

            for (int i = 0; i < _swipeRibbonAges.Length; i++)
            {
                if (_swipeRibbonAges[i] <= 0f) continue;
                _swipeRibbonAges[i] -= dt;
                if (_swipeRibbonAges[i] <= 0f)
                {
                    _swipeRibbonImgs[i].gameObject.SetActive(false);
                }
                else
                {
                    float u = _swipeRibbonAges[i] / 0.24f;
                    _swipeRibbonRts[i].localScale = Vector3.one * (0.4f + u * 0.9f);
                    _swipeRibbonImgs[i].color = new Color(1f, 0.96f, 0.65f, u * 0.68f);
                }
            }

            // 6. 物理粒子更新（水花抛物线 / 飞果砸入实体丰收筐并触发弹跳 / 金星爆发）
            for (int i = 0; i < _farmVfxPool.Count; i++)
            {
                FarmVfxParticle p = _farmVfxPool[i];
                if (p.timer <= 0f) continue;
                p.timer -= dt;
                if (p.timer <= 0f)
                {
                    p.img.gameObject.SetActive(false);
                    if (p.homing) _gdBasketBounceTimer = 0.24f;
                    continue;
                }
                float u = 1f - p.timer / Mathf.Max(0.01f, p.duration);
                if (p.homing && u > 0.30f)
                {
                    float hu = (u - 0.30f) / 0.70f;
                    p.pos = Vector2.Lerp(p.pos, p.target, Mathf.Clamp01(dt * (7f + hu * 14f)));
                }
                else
                {
                    p.vel.y += p.gravity * dt;
                    p.pos += p.vel * dt;
                }
                p.rt.anchoredPosition = p.pos;
                float sc = p.baseScale * (u > 0.75f ? Mathf.Lerp(1f, 0.30f, (u - 0.75f) / 0.25f) : 1f);
                p.rt.localScale = Vector3.one * sc;
                if (Mathf.Abs(p.spinSpeed) > 1f) p.rt.Rotate(0f, 0f, p.spinSpeed * dt);
            }

            // 7. 飘字动画更新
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
                    p.rt.anchoredPosition = p.startPos + new Vector2(0f, u * 56f);
                    Color c = p.txt.color;
                    c.a = u < 0.7f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.7f) / 0.3f);
                    p.txt.color = c;
                }
            }
        }
    }
}
