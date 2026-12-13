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
            public Image sproutImg;
            public RectTransform sproutRt;
            public Image midGrowImg;
            public RectTransform midGrowRt;
            public Image cropImg;
            public RectTransform cropRt;
            public Image pollGlowImg;
            public Image sparkleImg;
            public RectTransform sparkleRt;
            // 以下处于顶层 PlotHudLayer，永不被前景木框遮挡！
            public GameObject timerRoot;
            public Image timerFill;
            public GameObject lockBadgeRoot;
            public TextMeshProUGUI lockBadgeTxt;
            public GameObject ripePinRoot;
            public RectTransform ripePinRt;
            public Image ripePinIcon;
            public float bounceTimer;
            public float splashPulse;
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

        // --- 田园舞台状态 ---
        GameObject _farmGardenStage;
        bool _inFarmGardenMode;
        FarmGardenTool _activeFarmTool = FarmGardenTool.SeedVeggie;
        CropSeedKind _lastFarmSeedKind = CropSeedKind.Veggie;

        RectTransform _farmFieldRt;
        RectTransform _farmPlotHudLayer;
        RectTransform _farmVfxLayer;
        readonly FarmPlotUiCell[] _gardenPlots = new FarmPlotUiCell[ForestSurvivalSim.MaxFarmPlots];
        readonly HashSet<int> _swipedPlotsThisStroke = new HashSet<int>();
        int _swipeHarvestCombo;
        bool _hasPendingFloraReveal;
        FarmHarvestOutcome _pendingFloraReveal;
        bool _strokeDragging;
        float _manualIdleGuardTimer;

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

        // 营地同款 4 帧手绘农夫动画角色（立于左上木栈道，互动时同步挥锄助威！）
        Image _farmerImg;
        RectTransform _farmerRt;
        Sprite[] _farmerFrames;
        float _farmerActionTimer;
        float _farmerFrameClock;

        // 24 槽零 GC 物理特效粒子池（水花、种粒、丰收飞果、金星）
        readonly List<FarmVfxParticle> _farmVfxPool = new List<FarmVfxParticle>(24);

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
        readonly RectTransform[] _gdToolRts = new RectTransform[5];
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

            // 右上音频钮 + 扩田快捷徽标（严格采用 top-right pivot (1,1) 并额外留足微信胶囊下方 34px 安全净空！）
            float rightSafeTopY = -(_capsuleClearPad + 34f);
            AttachCompactAudioButton(_farmGardenStage.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, rightSafeTopY), new Vector2(58f, 54f), showSubLabel: false);

            Button expandBtn = ForestUiWidgets.MakeJellyButton("BtnExpandFarm", _farmGardenStage.transform, ForestComicUiSkin.BtnGreen, "扩建良田", 17,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, rightSafeTopY - 3f), new Vector2(130f, 48f),
                OnGardenExpandFarmClicked, out _gdExpandBtnTxt);
            var expRt = expandBtn.GetComponent<RectTransform>();
            expRt.pivot = new Vector2(1f, 1f);
            expRt.anchoredPosition = new Vector2(-84f, rightSafeTopY - 3f);
            _gdExpandBtnRoot = expandBtn.gameObject;

            // 3. 中央 3×3 真实等距立体田地交互区（锚定在底图木栈道庭院正中央 0.422 处，全分辨率与木栈道严丝合缝！）
            _farmFieldRt = ForestUiWidgets.MakeRect("FarmField3x3", bgImg.transform,
                new Vector2(0.5f, 0.422f), new Vector2(0.5f, 0.422f), new Vector2(0.5f, 0.422f),
                Vector2.zero, new Vector2(750f, 560f));
            var padImg = _farmFieldRt.gameObject.AddComponent<Image>();
            padImg.color = new Color(1f, 1f, 1f, 0.002f);
            padImg.raycastTarget = true;
            var swipePad = _farmFieldRt.gameObject.AddComponent<FarmGardenSwipePad>();
            swipePad.OnStrokePoint = HandleFarmFieldStrokePoint;
            swipePad.OnStrokeEnd = HandleFarmFieldStrokeEnd;

            // 3a. 营地原版粗墨线农夫立于左上木栈道上（零额外显存，100% 复用 anim_work_farming 四帧！）
            LoadCampFarmerFrames();
            if (_farmerFrames != null && _farmerFrames.Length > 0)
            {
                Image farmerShadow = ForestUiWidgets.MakeIcon("FarmerShadow", _farmFieldRt, ForestComicUiSkin.WhiteSoftCircle,
                    new Vector2(-232f, 152f), new Vector2(76f, 24f));
                farmerShadow.color = new Color(0.08f, 0.12f, 0.05f, 0.34f);
                farmerShadow.raycastTarget = false;

                _farmerImg = ForestUiWidgets.MakeIcon("GardenFarmer", _farmFieldRt, _farmerFrames[0],
                    new Vector2(-232f, 202f), new Vector2(148f, 148f));
                _farmerImg.raycastTarget = false;
                _farmerRt = _farmerImg.rectTransform;
            }

            // 3b. 独立三层渲染：Bed+LivingPlants 层 -> 永不遮挡的 PlotHudOverlay 层 -> 顶部交互特效层
            RectTransform bedsLayer = ForestUiWidgets.Stretch("BedsAndPlantsLayer", _farmFieldRt);
            _farmPlotHudLayer = ForestUiWidgets.Stretch("PlotHudOverlayLayer", _farmFieldRt);
            _farmVfxLayer = ForestUiWidgets.Stretch("FarmVfxOverlayLayer", _farmFieldRt);

            // 按等距深度 (r + c) 从后往前创建 9 块带落地投影的粗墨线立体耕地 + 3 阶段分品类活体植物！
            int[] drawOrder = { 0, 1, 3, 2, 4, 6, 5, 7, 8 };
            for (int d = 0; d < drawOrder.Length; d++)
            {
                int idx = drawOrder[d];
                int r = idx / 3;
                int c = idx % 3;
                float px = (c - r) * 124f;
                float py = (2 - (r + c)) * 66f + 6f;
                float flipX = ((idx % 2) == 1) ? -1f : 1f; // 错落镜像，彻底消除重复贴图呆板感！

                RectTransform cellRt = ForestUiWidgets.MakeRect("Plot_" + idx, bedsLayer,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(px, py), new Vector2(230f, 230f));

                // 落地接触阴影（让立体木框牢牢咬合在庭院草地上，告别漂浮贴纸感！）
                Image shadowImg = ForestUiWidgets.MakeIcon("GroundShadow", cellRt, ForestComicUiSkin.WhiteSoftCircle,
                    new Vector2(0f, -15f), new Vector2(232f, 124f));
                shadowImg.color = new Color(0.06f, 0.14f, 0.05f, 0.36f);
                shadowImg.raycastTarget = false;

                // 授粉/堆肥柔和金光底层环
                Image pollGlow = ForestUiWidgets.MakeIcon("PollGlow", cellRt, ForestComicUiSkin.WhiteSoftCircle,
                    new Vector2(0f, -4f), new Vector2(210f, 120f));
                pollGlow.color = new Color(1f, 0.88f, 0.25f, 0.52f);
                pollGlow.raycastTarget = false;
                pollGlow.gameObject.SetActive(false);

                Image bedImg = ForestUiWidgets.MakeIcon("Bed", cellRt, ForestComicUiSkin.GetArt("farm_plot_dry"),
                    Vector2.zero, new Vector2(224f, 224f));
                bedImg.raycastTarget = false;

                // 阶段 1：破土嫩芽（0%~35%）
                Image sproutImg = ForestUiWidgets.MakeIcon("Sprouts", cellRt, ForestComicUiSkin.GetArt("farm_sprouts_row"),
                    new Vector2(0f, 20f), new Vector2(156f, 156f));
                sproutImg.raycastTarget = false;
                sproutImg.rectTransform.localScale = new Vector3(flipX, 1f, 1f);
                sproutImg.gameObject.SetActive(false);

                // 阶段 2：4 品类独立中段枝叶（28%~99%）
                Image midGrowImg = ForestUiWidgets.MakeIcon("MidGrow", cellRt, ForestComicUiSkin.GetArt("farm_grow_veggie"),
                    new Vector2(0f, 26f), new Vector2(186f, 186f));
                midGrowImg.raycastTarget = false;
                midGrowImg.rectTransform.localScale = new Vector3(flipX, 1f, 1f);
                midGrowImg.gameObject.SetActive(false);

                // 阶段 3/4：结实膨大与满仓丰收果丛（72%~100%）
                Image cropImg = ForestUiWidgets.MakeIcon("Crop", cellRt, ForestComicUiSkin.GetArt("farm_crop_veggie"),
                    new Vector2(0f, 28f), new Vector2(196f, 196f));
                cropImg.raycastTarget = false;
                cropImg.rectTransform.localScale = new Vector3(flipX, 1f, 1f);
                cropImg.gameObject.SetActive(false);

                // 成熟/授粉晴日闪烁光星
                Image sparkleImg = ForestUiWidgets.MakeIcon("Sparkle", cellRt, ForestComicUiSkin.GetUiArt("ww_xp_star", ForestComicUiSkin.WhiteSoftCircle),
                    new Vector2(38f, 54f), new Vector2(28f, 28f));
                sparkleImg.color = new Color(1f, 0.96f, 0.65f, 0.90f);
                sparkleImg.raycastTarget = false;
                sparkleImg.gameObject.SetActive(false);

                // --- 以下均挂在 _farmPlotHudLayer（全田块最上层，绝不被前排木框挡住一半！） ---
                Image tTrack = ForestUiWidgets.MakeRoundedProgressBar("GrowBar_" + idx, _farmPlotHudLayer,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(px, py - 52f), new Vector2(90f, 14f), new Color32(46, 204, 113, 255), out Image tFill, innerPad: 2f);
                tTrack.gameObject.SetActive(false);

                // 水世界/主营地同款明黄水滴收获定位针 + 作物实图图标（100% 统一画风，一眼可收！）
                Image ripePin = ForestUiWidgets.MakeIcon("RipePin_" + idx, _farmPlotHudLayer,
                    ForestComicUiSkin.HarvestPinGold, new Vector2(px, py + 76f), new Vector2(62f, 70f));
                ripePin.raycastTarget = false;
                Image ripePinIco = ForestUiWidgets.MakeIcon("PinIco", ripePin.transform, ForestComicUiSkin.ResIcon(SurvRes.Veggie),
                    new Vector2(0f, 7f), new Vector2(36f, 36f));
                ripePinIco.raycastTarget = false;
                ripePin.gameObject.SetActive(false);

                // 未解锁荒地木牌提示
                Image lockBadge = ForestUiWidgets.MakeSlicedImage("LockBadge_" + idx, _farmPlotHudLayer, ForestComicUiSkin.SlimDarkPill, new Color(0.24f, 0.19f, 0.14f, 0.88f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(px, py - 6f), new Vector2(88f, 26f), false);
                TextMeshProUGUI lockTxt = ForestUiWidgets.MakeText("LTxt", lockBadge.transform, "农田Lv.2", 14, new Color32(255, 236, 168, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                ForestUiWidgets.SetCrispButtonStyle(lockTxt);
                lockBadge.gameObject.SetActive(false);

                _gardenPlots[idx] = new FarmPlotUiCell
                {
                    index = idx,
                    localCenter = new Vector2(px, py),
                    rootRt = cellRt,
                    shadowImg = shadowImg,
                    bedImg = bedImg,
                    sproutImg = sproutImg,
                    sproutRt = sproutImg.rectTransform,
                    midGrowImg = midGrowImg,
                    midGrowRt = midGrowImg.rectTransform,
                    cropImg = cropImg,
                    cropRt = cropImg.rectTransform,
                    pollGlowImg = pollGlow,
                    sparkleImg = sparkleImg,
                    sparkleRt = sparkleImg.rectTransform,
                    timerRoot = tTrack.gameObject,
                    timerFill = tFill,
                    lockBadgeRoot = lockBadge.gameObject,
                    lockBadgeTxt = lockTxt,
                    ripePinRoot = ripePin.gameObject,
                    ripePinRt = ripePin.rectTransform,
                    ripePinIcon = ripePinIco,
                };
            }

            // 田间金蜂授粉事件精灵（置于 _farmPlotHudLayer 最上层）
            _beeImg = ForestUiWidgets.MakeIcon("FieldGoldenBee", _farmPlotHudLayer,
                ForestComicUiSkin.GetArt("ico_farm_bee", ForestComicUiSkin.RedDotBadge),
                Vector2.zero, new Vector2(78f, 78f));
            _beeImg.raycastTarget = false;
            _beeRt = _beeImg.rectTransform;
            _beeImg.gameObject.SetActive(false);

            // 8 点金色漫画滑扫弧光拖尾
            for (int i = 0; i < _swipeRibbonRts.Length; i++)
            {
                Image dot = ForestUiWidgets.MakeIcon("SwipeRibbon_" + i, _farmVfxLayer, ForestComicUiSkin.WhiteSoftCircle,
                    Vector2.zero, new Vector2(36f, 36f));
                dot.color = new Color(1f, 0.96f, 0.68f, 0f);
                dot.raycastTarget = false;
                dot.gameObject.SetActive(false);
                _swipeRibbonImgs[i] = dot;
                _swipeRibbonRts[i] = dot.rectTransform;
            }

            // 24 槽零 GC 物理特效粒子（水花滴 / 撒种粒 / 飞果 / 金星）
            _farmVfxPool.Clear();
            for (int i = 0; i < 24; i++)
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

            // 预建 10 个零 GC 田间飘字槽
            _farmFloatPool.Clear();
            for (int i = 0; i < 10; i++)
            {
                TextMeshProUGUI ft = ForestUiWidgets.MakeText("FarmPop_" + i, _farmVfxLayer, "", 22, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280f, 38f), outline: true);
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
                _gdToolRts[i] = slotBg.rectTransform;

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
        void LoadCampFarmerFrames()
        {
            if (_farmerFrames != null && _farmerFrames.Length > 0) return;
            Texture2D tex = Resources.Load<Texture2D>("ForestArt/anim_work_farming");
            if (tex == null) return;
            int frames = 4;
            int fw = tex.width / frames;
            int fh = tex.height;
            if (fw <= 4 || fh <= 4) return;
            _farmerFrames = new Sprite[frames];
            for (int i = 0; i < frames; i++)
            {
                _farmerFrames[i] = Sprite.Create(tex, new Rect(i * fw, 0, fw, fh), new Vector2(0.5f, 0.15f), 100f);
            }
        }

        void ClearActiveCampOverlayFx()
        {
            for (int i = 0; i < _flyIcons.Count; i++)
                if (_flyIcons[i]?.img != null) Destroy(_flyIcons[i].img.gameObject);
            _flyIcons.Clear();
            for (int i = 0; i < _worldToasts.Count; i++)
                if (_worldToasts[i]?.rt != null) Destroy(_worldToasts[i].rt.gameObject);
            _worldToasts.Clear();
        }

        void TriggerFarmerAction()
        {
            _farmerActionTimer = 0.62f;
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

        void SpawnHarvestFlyBurst(Vector2 center, SurvRes mainRes)
        {
            Sprite ico = ForestComicUiSkin.ResIcon(mainRes);
            Vector2 topResTarget = new Vector2(-240f, 470f);
            for (int i = 0; i < 3; i++)
            {
                FarmVfxParticle p = AllocFarmVfx();
                if (p == null) break;
                p.img.sprite = ico;
                p.img.color = Color.white;
                p.pos = center + new Vector2((i - 1) * 26f, 22f);
                p.vel = new Vector2((i - 1) * 115f + UnityEngine.Random.Range(-25f, 25f), UnityEngine.Random.Range(210f, 290f));
                p.target = topResTarget;
                p.homing = true;
                p.gravity = -460f;
                p.duration = 0.66f + i * 0.06f;
                p.timer = p.duration;
                p.spinSpeed = (i - 1) * 260f;
                p.baseScale = 1.0f;
                p.rt.sizeDelta = new Vector2(46f, 46f);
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
            _manualIdleGuardTimer = 6.5f;
            _toolCursorVisibleTimer = 0f;
            if (_toolCursorImg != null) _toolCursorImg.gameObject.SetActive(false);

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
                ? "稻草人托管已开启（静置后温和协助收种，不抢手操熟田）"
                : "已切回纯手动田园（滑扫浇水连割 · 变异率翻倍）");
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
                float isoDist = Mathf.Abs(d.x) / 122f + Mathf.Abs(d.y) / 65f;
                if (isoDist <= 1.06f && isoDist < bestDist)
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

            _manualIdleGuardTimer = 8.5f;

            if (isDown)
            {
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
                    cell.bounceTimer = 0.30f;
                    TriggerFarmerAction();
                    SpawnSparkleBurst(cell.localCenter, new Color32(255, 224, 68, 255));
                    ForestAudioManager.Play(GameSfx.PickupPop, 0.94f, 0.04f, 0.08f);
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 52f), "★ 金蜂授粉！变异率×2 ★", ForestComicUiSkin.AccentGold, 1.35f);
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

            // 3. 成熟作物 -> 手绘镰刀弧光连割 + 飞果入仓！
            if (sl.phase == FarmPhase.Ripe)
            {
                _swipeHarvestCombo++;
                if (_sim.TryHarvestFarmPlotRich(plotIdx, isManual: true, _swipeHarvestCombo, out FarmHarvestOutcome outcome))
                {
                    cell.bounceTimer = 0.28f;
                    TriggerFarmerAction();
                    TriggerToolCursor(0, cell.localCenter);
                    SpawnHarvestFlyBurst(cell.localCenter, outcome.mainYieldRes);
                    if (outcome.isRareFlora || outcome.isCritMultiplier)
                        SpawnSparkleBurst(cell.localCenter, ForestComicUiSkin.AccentGold);
                    ForestAudioManager.PlayPitched(GameSfx.FarmHarvest, 0.94f + Mathf.Min(7, _swipeHarvestCombo - 1) * 0.06f, 0.86f, 0.04f);

                    string popText = outcome.isRareFlora
                        ? $"★ 变异【{outcome.flora.name}】!"
                        : (outcome.isCritMultiplier
                            ? $"暴击! {ForestSurvivalSim.ResName(outcome.mainYieldRes)}+{outcome.mainYieldAmount}"
                            : $"{ForestSurvivalSim.ResName(outcome.mainYieldRes)}+{outcome.mainYieldAmount}");
                    Color popCol = outcome.isRareFlora ? ForestComicUiSkin.AccentGold
                        : (outcome.isCritMultiplier ? new Color32(255, 224, 96, 255) : new Color32(158, 255, 178, 255));
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 46f), popText, popCol, 1.15f);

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
                return;
            }

            // 4. 空土块 -> 手绘种子袋倾倒播撒 + 破土嫩芽！
            if (sl.phase == FarmPhase.DryTilled)
            {
                CropSeedKind seedToUse = _activeFarmTool == FarmGardenTool.Compost
                    ? _lastFarmSeedKind
                    : (CropSeedKind)(int)_activeFarmTool;
                if (_sim.TryPlantFarmPlot(plotIdx, seedToUse, allowCoinEmergencyBuy: true, out string pMsg))
                {
                    cell.bounceTimer = 0.26f;
                    TriggerFarmerAction();
                    TriggerToolCursor(2, cell.localCenter);
                    SpawnSeedScatterVfx(cell.localCenter);
                    ForestAudioManager.PlayPitched(GameSfx.FarmPlant, 0.94f + (_swipedPlotsThisStroke.Count % 6) * 0.055f, 0.84f, 0.04f);
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 36f), "播种完成！", new Color32(198, 255, 184, 255), 0.95f);
                    SyncFarmGardenUi();
                }
                else if (isDirectTap && !string.IsNullOrEmpty(pMsg))
                {
                    ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.12f);
                    ShowCenterToast(pMsg);
                }
                return;
            }

            // 5. 生长中田块 -> 选堆肥则撒肥催熟；否则随时点/滑即可浇水照料（本轮免费提速 1 次）
            if (sl.phase == FarmPhase.Growing)
            {
                if (_activeFarmTool == FarmGardenTool.Compost && _sim.Get(SurvRes.Compost) > 0 && !sl.fertilized)
                {
                    if (_sim.TryFertilizeFarmPlot(plotIdx, out string fMsg))
                    {
                        cell.bounceTimer = 0.28f;
                        TriggerFarmerAction();
                        TriggerToolCursor(2, cell.localCenter);
                        SpawnSparkleBurst(cell.localCenter, new Color32(168, 248, 92, 255));
                        ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.86f, 0.04f, 0.08f);
                        SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 40f), "施肥催熟 +55% 变异↑", new Color32(255, 224, 118, 255), 1.15f);
                        SyncFarmGardenUi();
                    }
                    else if (isDirectTap && !string.IsNullOrEmpty(fMsg))
                    {
                        ShowCenterToast(fMsg);
                    }
                }
                else if (_sim.TryTendGrowingFarmPlot(plotIdx, out float prog01, out bool ripened, out bool becameWet))
                {
                    cell.bounceTimer = 0.24f;
                    cell.splashPulse = 0.35f;
                    TriggerFarmerAction();
                    TriggerToolCursor(1, cell.localCenter);
                    SpawnWaterSplashVfx(cell.localCenter);
                    ForestAudioManager.PlayPitched(GameSfx.PickupPop, 0.92f + prog01 * 0.25f, 0.82f, 0.04f);
                    if (ripened)
                    {
                        SpawnSparkleBurst(cell.localCenter, ForestComicUiSkin.AccentGold);
                        SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 44f), "成熟可割！", ForestComicUiSkin.AccentGold, 1.05f);
                    }
                    else
                    {
                        SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 36f),
                            becameWet ? "山泉浸润 +22%" : "浇水催长 +22%", new Color32(142, 236, 255, 255), 0.88f);
                    }
                    SyncFarmGardenUi();
                }
                else if (isDirectTap)
                {
                    SpawnFarmFloatPop(cell.localCenter + new Vector2(0f, 38f),
                        "本轮已免费浇水 · 施用堆肥可再催熟", new Color32(255, 226, 152, 255), 1.05f);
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
            if (!unlocked)
            {
                cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_locked");
                cell.bedImg.color = Color.white;
                cell.shadowImg.color = new Color(0.06f, 0.14f, 0.05f, 0.22f);
                cell.sproutImg.gameObject.SetActive(false);
                cell.midGrowImg.gameObject.SetActive(false);
                cell.cropImg.gameObject.SetActive(false);
                cell.pollGlowImg.gameObject.SetActive(false);
                cell.sparkleImg.gameObject.SetActive(false);
                cell.timerRoot.SetActive(false);
                cell.ripePinRoot.SetActive(false);
                cell.lockBadgeRoot.SetActive(true);
                cell.lockBadgeTxt.text = cell.index < 6 ? "农田Lv.2" : "农田Lv.3";
                return;
            }

            cell.lockBadgeRoot.SetActive(false);
            cell.shadowImg.color = new Color(0.06f, 0.14f, 0.05f, 0.36f);
            cell.pollGlowImg.gameObject.SetActive(sl.pollinated || sl.fertilized);
            cell.pollGlowImg.color = sl.pollinated
                ? new Color(1f, 0.88f, 0.22f, 0.54f)
                : new Color(0.56f, 0.96f, 0.42f, 0.38f);

            if (sl.phase == FarmPhase.DryTilled)
            {
                cell.bedImg.sprite = ForestComicUiSkin.GetArt("farm_plot_dry");
                cell.sproutImg.gameObject.SetActive(false);
                cell.midGrowImg.gameObject.SetActive(false);
                cell.cropImg.gameObject.SetActive(false);
                cell.sparkleImg.gameObject.SetActive(false);
                cell.timerRoot.SetActive(false);
                cell.ripePinRoot.SetActive(false);
            }
            else if (sl.phase == FarmPhase.Growing)
            {
                float prog = sl.duration > 0.01f ? Mathf.Clamp01(sl.timer / sl.duration) : 0f;
                string bedKey = sl.fertilized ? "farm_plot_fertilized" : (sl.watered ? "farm_plot_wet" : "farm_plot_dry");
                cell.bedImg.sprite = ForestComicUiSkin.GetArt(bedKey, ForestComicUiSkin.GetArt("farm_plot_dry"));

                // 真实三阶段活体生长：0~34% 破土双叶嫩芽 -> 28~99% 4品类独立枝叶 -> 70~99% 果实渐显膨大！
                bool showSprout = prog < 0.38f;
                bool showMid = prog >= 0.24f;
                bool showSwellCrop = prog >= 0.70f;

                cell.sproutImg.gameObject.SetActive(showSprout);
                if (showSprout)
                {
                    float sScale = Mathf.Lerp(0.45f, 0.96f, Mathf.Clamp01(prog / 0.30f));
                    float sAlpha = prog > 0.26f ? Mathf.Lerp(1f, 0f, (prog - 0.26f) / 0.12f) : 1f;
                    cell.sproutRt.localScale = new Vector3(flipX * sScale, sScale, 1f);
                    cell.sproutImg.color = new Color(1f, 1f, 1f, sAlpha);
                }

                cell.midGrowImg.gameObject.SetActive(showMid);
                if (showMid)
                {
                    cell.midGrowImg.sprite = ForestComicUiSkin.GetArt(GetGrowSpriteKey(sl.seedKind), ForestComicUiSkin.GetArt("farm_grow_veggie"));
                    float mScale = Mathf.Lerp(0.56f, 0.98f, Mathf.Clamp01((prog - 0.24f) / 0.62f));
                    float mAlpha = prog > 0.82f ? Mathf.Lerp(1f, 0.35f, (prog - 0.82f) / 0.18f) : 1f;
                    cell.midGrowRt.localScale = new Vector3(flipX * mScale, mScale, 1f);
                    cell.midGrowImg.color = new Color(1f, 1f, 1f, mAlpha);
                }

                cell.cropImg.gameObject.SetActive(showSwellCrop);
                if (showSwellCrop)
                {
                    cell.cropImg.sprite = ForestComicUiSkin.GetArt(GetRipeSpriteKey(sl.seedKind), ForestComicUiSkin.GetArt("farm_crop_veggie"));
                    float cU = Mathf.Clamp01((prog - 0.70f) / 0.30f);
                    float cScale = Mathf.Lerp(0.62f, 0.96f, cU);
                    cell.cropRt.localScale = new Vector3(flipX * cScale, cScale, 1f);
                    cell.cropImg.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.32f, 0.96f, cU));
                }

                cell.sparkleImg.gameObject.SetActive(sl.pollinated);
                cell.timerRoot.SetActive(true);
                cell.timerFill.fillAmount = Mathf.Max(0.06f, prog);
                cell.timerFill.color = sl.pollinated
                    ? new Color32(255, 204, 42, 255)
                    : (sl.fertilized ? new Color32(142, 234, 62, 255) : new Color32(46, 204, 113, 255));
                cell.ripePinRoot.SetActive(false);
            }
            else // Ripe
            {
                string bedKey = sl.fertilized ? "farm_plot_fertilized" : "farm_plot_wet";
                cell.bedImg.sprite = ForestComicUiSkin.GetArt(bedKey, ForestComicUiSkin.GetArt("farm_plot_wet"));
                cell.sproutImg.gameObject.SetActive(false);
                cell.midGrowImg.gameObject.SetActive(false);
                cell.cropImg.sprite = ForestComicUiSkin.GetArt(GetRipeSpriteKey(sl.seedKind), ForestComicUiSkin.GetArt("farm_crop_veggie"));
                cell.cropImg.color = Color.white;
                cell.cropRt.localScale = new Vector3(flipX, 1f, 1f);
                cell.cropImg.gameObject.SetActive(true);
                cell.sparkleImg.gameObject.SetActive(true);
                cell.timerRoot.SetActive(false);
                cell.ripePinRoot.SetActive(true);
                cell.ripePinIcon.sprite = ForestComicUiSkin.ResIcon(GetPinResForSeed(sl.seedKind));
            }
        }

        void SyncFarmGardenUi()
        {
            if (_farmGardenStage == null) return;
            _gdTopResTxt.text = $"蔬{_sim.Get(SurvRes.Veggie)} · 麻{_sim.Get(SurvRes.Cloth)} · 药{_sim.Get(SurvRes.Herb)}";
            _gdTopToolTxt.text = $"Lv.{_sim.FarmToolLevel}";
            _gdModeHintTxt.text = _sim.AutoReplantFarm
                ? $"点/滑浇水催熟 · 滑扫镰刀连割 · 图鉴 {_sim.GetDiscoveredFloraCount()}/{ForestSurvivalSim.FloraCatalog.Length}"
                : $"单指滑扫播种浇水连割 · 变异率翻倍 · 图鉴 {_sim.GetDiscoveredFloraCount()}/{ForestSurvivalSim.FloraCatalog.Length}";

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
                ApplyPlotVisualState(cell, unlocked ? _sim.FarmPlots[i] : null, unlocked);
            }

            // 工具托盘计数、选中抬升弹起态
            SurvRes[] tRes = { SurvRes.SeedVeggie, SurvRes.SeedFlax, SurvRes.SeedHerb, SurvRes.SeedGolden, SurvRes.Compost };
            for (int i = 0; i < 5; i++)
            {
                bool sel = (int)_activeFarmTool == i;
                _gdToolCntTxts[i].text = _sim.Get(tRes[i]).ToString();
                _gdToolSelectRings[i].SetActive(sel);
                if (_gdToolRts[i] != null)
                {
                    Vector2 p = _gdToolRts[i].anchoredPosition;
                    p.y = sel ? 8f : 0f;
                    _gdToolRts[i].anchoredPosition = p;
                }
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
            if (_manualIdleGuardTimer > 0f) _manualIdleGuardTimer = Mathf.Max(0f, _manualIdleGuardTimer - dt);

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

            // 2b. 营地手绘农夫待机呼吸与互动挥锄动画
            if (_farmerImg != null && _farmerFrames != null && _farmerFrames.Length > 0)
            {
                if (_farmerActionTimer > 0f)
                {
                    _farmerActionTimer = Mathf.Max(0f, _farmerActionTimer - dt);
                    _farmerFrameClock += dt * 11f;
                    int fi = Mathf.FloorToInt(_farmerFrameClock) % _farmerFrames.Length;
                    _farmerImg.sprite = _farmerFrames[fi];
                    float hop = Mathf.Abs(Mathf.Sin(_farmerFrameClock * 1.4f)) * 5f;
                    _farmerRt.anchoredPosition = new Vector2(-232f, 202f + hop);
                    _farmerRt.localScale = new Vector3(1.04f, 0.98f + hop * 0.008f, 1f);
                }
                else
                {
                    _farmerImg.sprite = _farmerFrames[0];
                    float br = Mathf.Sin(_gardenAnimClock * 2.4f);
                    _farmerRt.anchoredPosition = new Vector2(-232f, 202f);
                    _farmerRt.localScale = new Vector3(1f + br * 0.015f, 1f - br * 0.018f, 1f);
                }
            }

            // 3. 田块动态生长插值、风吹摇曳、水滴/星光与顶层定位针弹跳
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
                    float s = 1f + Mathf.Sin(u * Mathf.PI) * 0.11f;
                    cell.rootRt.localScale = new Vector3(s, 2f - s * 0.96f, 1f);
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
                        if (cell.midGrowImg.gameObject.activeSelf)
                            cell.midGrowRt.localEulerAngles = new Vector3(0f, 0f, sway * 2.6f);
                        if (cell.sproutImg.gameObject.activeSelf)
                            cell.sproutRt.localEulerAngles = new Vector3(0f, 0f, sway * 3.5f);
                    }
                    else if (sl.phase == FarmPhase.Ripe)
                    {
                        if (!cell.ripePinRoot.activeSelf) needFullSync = true;
                        float sway = Mathf.Sin(_gardenAnimClock * 3.6f + i * 0.95f);
                        cell.cropRt.localScale = new Vector3(flipX * (1f + sway * 0.03f), 1f - sway * 0.024f, 1f);
                        cell.cropRt.localEulerAngles = new Vector3(0f, 0f, sway * 2.8f);
                        float pinBob = Mathf.Sin(_gardenAnimClock * 4.4f + i * 0.8f) * 6.5f;
                        cell.ripePinRt.anchoredPosition = cell.localCenter + new Vector2(0f, 78f + pinBob);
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
                    _beeSpawnCooldown = 18.0f;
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
                    _beeSpawnCooldown = 18.0f;
                    var cands = new List<int>(9);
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

            // 5. 自动稻草人温和托管（尊重手操：玩家操作后暂停 8.5s 不抢田，静置后再温和协助！）
            if (_sim.AutoReplantFarm && !_strokeDragging && _manualIdleGuardTimer <= 0f)
            {
                _autoFarmTickTimer -= dt;
                if (_autoFarmTickTimer <= 0f)
                {
                    _autoFarmTickTimer = 2.6f;
                    bool acted = false;
                    for (int i = 0; i < cap && i < _sim.FarmPlots.Count; i++)
                    {
                        if (_sim.FarmPlots[i].phase == FarmPhase.Ripe)
                        {
                            if (_sim.TryHarvestFarmPlotRich(i, isManual: false, 1, out FarmHarvestOutcome o))
                            {
                                _gardenPlots[i].bounceTimer = 0.22f;
                                SpawnHarvestFlyBurst(_gardenPlots[i].localCenter, o.mainYieldRes);
                                SpawnFarmFloatPop(_gardenPlots[i].localCenter + new Vector2(0f, 40f),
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

            // 6. 农具动态挥舞光标 + 8 点滑扫弧光拖尾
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
                        ? Mathf.Sin(_toolCursorSwingClock * 22f) * 32f - 10f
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

            // 7. 物理粒子更新（水花抛物线 / 丰收飞果入仓 / 金星爆发）
            for (int i = 0; i < _farmVfxPool.Count; i++)
            {
                FarmVfxParticle p = _farmVfxPool[i];
                if (p.timer <= 0f) continue;
                p.timer -= dt;
                if (p.timer <= 0f)
                {
                    p.img.gameObject.SetActive(false);
                    continue;
                }
                float u = 1f - p.timer / Mathf.Max(0.01f, p.duration);
                if (p.homing && u > 0.32f)
                {
                    float hu = (u - 0.32f) / 0.68f;
                    p.pos = Vector2.Lerp(p.pos, p.target, Mathf.Clamp01(dt * (6f + hu * 12f)));
                }
                else
                {
                    p.vel.y += p.gravity * dt;
                    p.pos += p.vel * dt;
                }
                p.rt.anchoredPosition = p.pos;
                float sc = p.baseScale * (u > 0.72f ? Mathf.Lerp(1f, 0.25f, (u - 0.72f) / 0.28f) : 1f);
                p.rt.localScale = Vector3.one * sc;
                if (Mathf.Abs(p.spinSpeed) > 1f) p.rt.Rotate(0f, 0f, p.spinSpeed * dt);
            }

            // 8. 飘字动画更新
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
