using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 独立多点触控浮动虚拟摇杆接收层：
    /// 基于 EventSystem IPointerDownHandler / IDragHandler / IPointerUpHandler 按 pointerId 独立追踪左拇指摇杆，
    /// 彻底解决 ScreenSpaceCamera / Overlay 坐标坍缩问题以及右手同时按【氮气冲撞】/【车长绝技】时的触点冲突！
    /// </summary>
    public sealed class CityTouchJoystickZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Canvas OwnerCanvas;
        public RectTransform CanvasRt;
        public RectTransform JoyBaseRt;
        public RectTransform JoyKnobRt;
        public CanvasGroup JoyCg;
        public float MaxRadius = 68f;
        public float DeadzoneRatio = 0.12f;
        public Action<Vector2> OnDirectionChanged;

        int _activePointerId = -999;
        Vector2 _originCanvasPos;
        float _lastSyncedCanvasH;

        public bool IsTouchDragging => _activePointerId != -999;

        Camera EventCam => (OwnerCanvas != null && OwnerCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? OwnerCanvas.worldCamera
            : null;

        void LateUpdate()
        {
            if (_activePointerId != -999 || JoyBaseRt == null || CanvasRt == null) return;
            float curH = CanvasRt.rect.height;
            if (curH > 100f && Mathf.Abs(curH - _lastSyncedCanvasH) > 1f)
            {
                _lastSyncedCanvasH = curH;
                JoyBaseRt.anchoredPosition = GetRestBottomLeftPos();
            }
        }

        Vector2 GetRestBottomLeftPos()
        {
            float halfW = (CanvasRt != null && CanvasRt.rect.width > 100f) ? CanvasRt.rect.width * 0.5f : 360f;
            float halfH = (CanvasRt != null && CanvasRt.rect.height > 100f) ? CanvasRt.rect.height * 0.5f : 640f;
            return new Vector2(-halfW + 108f, -halfH + 124f);
        }

        public void ResetJoystick()
        {
            _activePointerId = -999;
            if (CanvasRt != null) _lastSyncedCanvasH = CanvasRt.rect.height;
            if (JoyBaseRt != null) JoyBaseRt.anchoredPosition = GetRestBottomLeftPos();
            if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = Vector2.zero;
            if (JoyCg != null) JoyCg.alpha = 0.34f;
            OnDirectionChanged?.Invoke(Vector2.zero);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -999) return;
            _activePointerId = eventData.pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRt, eventData.position, EventCam, out Vector2 lp))
            {
                float halfW = (CanvasRt != null && CanvasRt.rect.width > 100f) ? CanvasRt.rect.width * 0.5f : 360f;
                float halfH = (CanvasRt != null && CanvasRt.rect.height > 100f) ? CanvasRt.rect.height * 0.5f : 640f;
                lp.x = Mathf.Clamp(lp.x, -halfW + 84f, 60f);
                lp.y = Mathf.Clamp(lp.y, -halfH + 88f, 120f);
                _originCanvasPos = lp;
                if (JoyBaseRt != null) JoyBaseRt.anchoredPosition = lp;
                if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = Vector2.zero;
                if (JoyCg != null) JoyCg.alpha = 0.94f;
                OnDirectionChanged?.Invoke(Vector2.zero);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRt, eventData.position, EventCam, out Vector2 lp))
            {
                Vector2 delta = lp - _originCanvasPos;
                float radius = Mathf.Max(1f, MaxRadius);
                float dist = delta.magnitude;

                // 浮动跟随底座（Trailing Base）：手指拖出半径外时底座随手平滑平移，反打方向瞬间响应零粘滞！
                if (dist > radius)
                {
                    float halfW = (CanvasRt != null && CanvasRt.rect.width > 100f) ? CanvasRt.rect.width * 0.5f : 360f;
                    float halfH = (CanvasRt != null && CanvasRt.rect.height > 100f) ? CanvasRt.rect.height * 0.5f : 640f;
                    Vector2 shiftedOrigin = lp - (delta / dist) * radius;
                    shiftedOrigin.x = Mathf.Clamp(shiftedOrigin.x, -halfW + 76f, 80f);
                    shiftedOrigin.y = Mathf.Clamp(shiftedOrigin.y, -halfH + 80f, 160f);
                    _originCanvasPos = shiftedOrigin;
                    if (JoyBaseRt != null) JoyBaseRt.anchoredPosition = _originCanvasPos;
                    delta = lp - _originCanvasPos;
                    dist = delta.magnitude;
                }

                Vector2 clamped = Vector2.ClampMagnitude(delta, radius);
                if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = clamped;

                float raw01 = Mathf.Clamp01(dist / radius);
                if (raw01 <= DeadzoneRatio)
                {
                    OnDirectionChanged?.Invoke(Vector2.zero);
                }
                else
                {
                    // 微调精准、推满爆发的柔和非线性曲线
                    float curved01 = Mathf.Pow((raw01 - DeadzoneRatio) / Mathf.Max(0.01f, 1f - DeadzoneRatio), 1.22f);
                    OnDirectionChanged?.Invoke((delta / Mathf.Max(0.0001f, dist)) * curved01);
                }
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            ResetJoystick();
        }
    }

    /// <summary>
    /// 主动技能长按说明监听器：短按直接释放技能，长按 >= 0.35s 弹出紧凑技能数值说明卡并抑制松手误放。
    /// </summary>
    public sealed class CitySkillLongPressHint : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float HoldThresholdSec = 0.35f;
        public Action OnLongPressStart;
        public Action OnLongPressEnd;

        bool _holding;
        bool _tipShown;
        bool _suppressNextClick;
        float _holdTimer;

        void Update()
        {
            if (!_holding || _tipShown) return;
            _holdTimer += Time.unscaledDeltaTime;
            if (_holdTimer >= HoldThresholdSec)
            {
                _tipShown = true;
                _suppressNextClick = true;
                OnLongPressStart?.Invoke();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _holding = true;
            _tipShown = false;
            _suppressNextClick = false;
            _holdTimer = 0f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            EndHold();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            EndHold();
        }

        void EndHold()
        {
            _holding = false;
            if (_tipShown)
            {
                _tipShown = false;
                OnLongPressEnd?.Invoke();
            }
        }

        public bool ConsumeLongPressSuppress()
        {
            if (!_suppressNextClick) return false;
            _suppressNextClick = false;
            return true;
        }
    }

    public sealed partial class ForestSurvivalHud
    {
        // --- 5大递进城区选择弹窗字段 ---
        TextMeshProUGUI _csTopPowerSummaryTxt;
        readonly Image[] _csZoneCards = new Image[5];
        readonly TextMeshProUGUI[] _csZoneReqTxts = new TextMeshProUGUI[5];
        readonly Button[] _csSiteBtns = new Button[5];
        readonly TextMeshProUGUI[] _csSiteBtnLbls = new TextMeshProUGUI[5];

        // --- 3页签【战车改装 · 车长阿澈 · 英雄副驾】总车间弹窗字段 ---
        int _wgActiveTab;
        readonly GameObject[] _wgTabPages = new GameObject[3];
        readonly Image[] _wgTabBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _wgTabBtnTxts = new TextMeshProUGUI[3];
        TextMeshProUGUI _wgTopResourceTxt;

        // Tab 0: 战车改装
        Image _wgTruckPreviewImg;
        Image _wgTruckTurretMiniImg, _wgTruckSideMiniImg;
        TextMeshProUGUI _wgTruckStatsTxt;
        readonly TextMeshProUGUI[] _wgChassisTitleTxts = new TextMeshProUGUI[4];
        readonly TextMeshProUGUI[] _wgChassisDescTxts = new TextMeshProUGUI[4];
        readonly TextMeshProUGUI[] _wgChassisCostTxts = new TextMeshProUGUI[4];
        readonly Image[] _wgChassisBtnImgs = new Image[4];
        readonly TextMeshProUGUI[] _wgChassisBtnLbls = new TextMeshProUGUI[4];

        readonly TextMeshProUGUI[] _wgWeaponTitleTxts = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _wgWeaponCostTxts = new TextMeshProUGUI[6];
        readonly Image[] _wgWeaponBtnImgs = new Image[6];
        readonly TextMeshProUGUI[] _wgWeaponBtnLbls = new TextMeshProUGUI[6];

        // Tab 1: 车长阿澈 (全身像 + 骨骼换装试衣间 + 3主动绝技切换 + 3天赋树 + 6特战装备)
        Image _wgLeaderFullBodyImg;
        TextMeshProUGUI _wgLeaderSummaryTxt;
        TextMeshProUGUI _wgWardrobeStatusTxt;
        readonly Image[] _wgSuitBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _wgSuitBtnLbls = new TextMeshProUGUI[3];
        readonly Image[] _wgMixSlotBtnImgs = new Image[4];
        readonly TextMeshProUGUI[] _wgMixSlotBtnLbls = new TextMeshProUGUI[4];
        // 试衣间实时 8 部件定轴骨骼预览偶 (0=LegFar,1=ArmFar,2=LegNear,3=Torso,4=AccTail,5=Head,6=Tool,7=ArmNear)
        readonly Image[] _wgLiveRigImgs = new Image[8];
        readonly Image[] _wgSkillPickCards = new Image[3];
        readonly TextMeshProUGUI[] _wgSkillPickTagTxts = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _wgTalentTitleTxts = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _wgTalentDescTxts = new TextMeshProUGUI[3];
        readonly Image[] _wgTalentBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _wgTalentBtnLbls = new TextMeshProUGUI[3];
        readonly Image[] _wgLdrGearTiles = new Image[6];
        readonly TextMeshProUGUI[] _wgLdrGearNameTxts = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _wgLdrGearStatTxts = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _wgLdrGearCostTxts = new TextMeshProUGUI[6];
        readonly Image[] _wgLdrGearBtnImgs = new Image[6];
        readonly TextMeshProUGUI[] _wgLdrGearBtnLbls = new TextMeshProUGUI[6];

        // Tab 2: 英雄副驾 (三大阵营说明 + 9英雄动态折算卡片)
        TextMeshProUGUI _wgCoDriverActiveBannerTxt;
        readonly GameObject[] _wgCoHeroRows = new GameObject[9];
        readonly Image[] _wgCoHeroPortraits = new Image[9];
        readonly Image[] _wgCoHeroFactionIcons = new Image[9];
        readonly TextMeshProUGUI[] _wgCoHeroNameTxts = new TextMeshProUGUI[9];
        readonly TextMeshProUGUI[] _wgCoHeroBonusTxts = new TextMeshProUGUI[9];
        readonly Image[] _wgCoHeroBtnImgs = new Image[9];
        readonly TextMeshProUGUI[] _wgCoHeroBtnLbls = new TextMeshProUGUI[9];

        // --- 进城搜打撤极简一体化 HUD 与防裁切底边操控字段 ---
        CityTouchJoystickZone _cityTouchZone;
        RectTransform _joyBaseRt, _joyKnobRt;
        CanvasGroup _joyCg;
        TextMeshProUGUI _cdZoneTitleTxt, _cdCargoTxt, _cdArmorTxt, _cdAutoBtnLbl;
        Image _cdCargoFill, _cdArmorFill, _cdAutoBtnImg;

        // 左上对齐的单行动态进度条（复用承载：撤离绿条 / 商铺搜刮橙条 / 近战首领红条，绝不多条堆叠！）
        GameObject _cdStatusStripGo;
        Image _cdStatusStripFill;
        TextMeshProUGUI _cdStatusStripTxt;

        Button _cdNitroBtn, _cdLeaderSkillBtn;
        Image _cdNitroRing, _cdLeaderSkillRing, _cdLeaderSkillIco;
        Image _cdNitroCdMask, _cdLeaderCdMask;
        TextMeshProUGUI _cdNitroLbl, _cdLeaderSkillLbl;
        TextMeshProUGUI _cdNitroCdNum, _cdLeaderCdNum;
        GameObject _cdNitroIntroTag, _cdLeaderIntroTag;
        TextMeshProUGUI _cdLeaderIntroTxt;
        float _cdSkillIntroTimer;
        CitySkillLongPressHint _cdNitroPressHint, _cdLeaderPressHint;

        // 技能长按说明浮卡
        GameObject _cdSkillTipGo;
        TextMeshProUGUI _cdSkillTipTitleTxt, _cdSkillTipDescTxt;

        // 实时状态 Buff / Debuff 图标栏（最多 5 枚，附带扇形倒计时与层数）
        RectTransform _cdBuffBarRt;
        readonly GameObject[] _cdBuffSlots = new GameObject[5];
        readonly Image[] _cdBuffBgs = new Image[5];
        readonly Image[] _cdBuffIcons = new Image[5];
        readonly Image[] _cdBuffCdMasks = new Image[5];
        readonly TextMeshProUGUI[] _cdBuffNameTxts = new TextMeshProUGUI[5];
        readonly TextMeshProUGUI[] _cdBuffTimeTxts = new TextMeshProUGUI[5];
        readonly List<ActiveCityBuffView> _activeBuffBuf = new List<ActiveCityBuffView>(6);

        // 右上角微缩街区圆形点雷达
        RectTransform _cdRadarBoxRt;
        RectTransform _cdRadarPlayerDot;
        readonly List<Image> _cdRadarBlipPool = new List<Image>(24);
        readonly List<ForestCityScavengeArena.RadarBlip> _radarBlipBuf = new List<ForestCityScavengeArena.RadarBlip>(24);
        static Sprite _radarCircleDotSprite;

        // 世界空间搜刮据点常驻三态屋顶标牌池（待搜/读条中/已搜空）+ 青色超频舱浮标池
        readonly List<RectTransform> _cityPoiWorldTags = new List<RectTransform>(8);
        readonly List<Image> _cityPoiWorldTagBgs = new List<Image>(8);
        readonly List<Image> _cityPoiWorldTagIcons = new List<Image>(8);
        readonly List<TextMeshProUGUI> _cityPoiWorldTagTxts = new List<TextMeshProUGUI>(8);
        readonly List<TextMeshProUGUI> _cityPoiWorldTagSubTxts = new List<TextMeshProUGUI>(8);
        readonly List<Image> _cityPoiWorldTagFills = new List<Image>(8);
        readonly List<RectTransform> _cityPodWorldTags = new List<RectTransform>(4);
        readonly List<Vector2> _podPosBuf = new List<Vector2>(4);

        // 局内战车实时属性与已装超频芯片详情抽屉（点击左上战况卡暂停查看）
        GameObject _cityStatSheetModal;
        readonly TextMeshProUGUI[] _csStatVals = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _csStatSubs = new TextMeshProUGUI[6];
        TextMeshProUGUI _csLoadoutTxt;
        readonly GameObject[] _csChipSlots = new GameObject[9];
        readonly Image[] _csChipIcons = new Image[9];
        readonly TextMeshProUGUI[] _csChipNames = new TextMeshProUGUI[9];
        readonly TextMeshProUGUI[] _csChipLvs = new TextMeshProUGUI[9];
        TextMeshProUGUI _csChipEmptyTxt, _csChipPoolHintTxt;

        // 连斩徽章 + 轻量化飞入货斗飘字 + 单枚智能屏边指引箭
        GameObject _cdStreakBadgeGo;
        RectTransform _cdStreakBadgeRt;
        TextMeshProUGUI _cdStreakBadgeTxt;
        int _lastObservedKillStreak;
        float _streakPopTimer;

        sealed class CityLootPopItem
        {
            public RectTransform rt;
            public CanvasGroup cg;
            public Vector2 startPos;
            public float age;
        }
        readonly List<CityLootPopItem> _cityLootPops = new List<CityLootPopItem>(8);

        GameObject _cdTopRibbonGo;
        RectTransform _cdTopRibbonRt;
        CanvasGroup _cdTopRibbonCg;
        TextMeshProUGUI _cdTopRibbonTxt;
        float _cdTopRibbonTimer;

        RectTransform _cdNavSingleRt, _cdNavSingleArrow;
        Image _cdNavSingleArrowImg, _cdNavSingleBg;
        TextMeshProUGUI _cdNavSingleTxt;
        static Sprite _navChevronSprite;

        // 局内战地超频三选一弹窗 (_cityOverclockModal)
        GameObject _cityOverclockModal;
        TextMeshProUGUI _coPerkCountTxt;
        readonly Button[] _coCardBtns = new Button[3];
        readonly Image[] _coCardBgs = new Image[3];
        readonly Image[] _coCardIcons = new Image[3];
        readonly TextMeshProUGUI[] _coCardTitles = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _coCardTags = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _coCardLvBadges = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _coCardDescs = new TextMeshProUGUI[3];

        // 结算弹窗与中途放弃二次确认弹窗字段
        GameObject _cityAbandonConfirmModal;
        Image _lsModalBgImg;
        GameObject _lsCongratsBannerGo;
        GameObject _lsFailBannerGo;
        TextMeshProUGUI _lsFailBannerTxt;
        TextMeshProUGUI _lsHeadlineTxt, _lsSubHintTxt;
        readonly GameObject[] _lsCards = new GameObject[6];
        readonly Image[] _lsCardIcons = new Image[6];
        readonly TextMeshProUGUI[] _lsCardTxts = new TextMeshProUGUI[6];

        // =====================================================================
        // A. 构建【战车改装车间 · 车长阿澈养成 · 英雄副驾】三合一全功能面板
        // =====================================================================
        void BuildWarGarageAndLeaderModal()
        {
            _warGarageModal = MakeModalMask("WarGarageAndLeaderModal", 0.76f, CloseAllModals);
            Image shell = ForestUiWidgets.MakeSlicedImage("Shell", _warGarageModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(664f, 1020f), true);

            ForestUiWidgets.MakeText("HeaderTitle", shell.transform, "战车改装与车长整备", 26, Color.white, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(-120f, 36f));

            _wgTopResourceTxt = ForestUiWidgets.MakeText("ResInfo", shell.transform, "", 15, ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -52f), new Vector2(-100f, 26f));

            ForestUiWidgets.MakeJellyButton("BtnClose", shell.transform, ForestComicUiSkin.BtnRed, "×", 25,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(46f, 46f), CloseAllModals, out _);

            // 顶部三大页签按钮：[0] 战车改装  [1] 车长阿澈  [2] 英雄副驾
            string[] tabTitles = { "战车改装", "车长阿澈", "英雄副驾" };
            for (int t = 0; t < 3; t++)
            {
                int tabIdx = t;
                Button tb = ForestUiWidgets.MakeJellyButton("TabBtn_" + t, shell.transform, ForestComicUiSkin.BtnBlue, tabTitles[t], 19,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-204f + t * 204f, -108f), new Vector2(192f, 50f),
                    () => SwitchWarGarageTab(tabIdx), out _wgTabBtnTxts[t]);
                _wgTabBtnImgs[t] = tb.GetComponent<Image>();
            }

            Image sheet = ForestUiWidgets.MakeSlicedImage("LightSheet", shell.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(632f, 804f), false);

            BuildGarageTab0_TruckMods(sheet.transform);
            BuildGarageTab1_LeaderAche(sheet.transform);
            BuildGarageTab2_CoDriver(sheet.transform);

            // 底部快捷前往进城按钮
            ForestUiWidgets.MakeJellyButton("BtnGoCityFromGarage", shell.transform, ForestComicUiSkin.BtnGreen, "前往丧尸城搜刮", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(264f, 54f),
                () => OpenCityDistrictSelector(), out _);

            _sim.OnWarTruckOrLeaderChanged += () =>
            {
                if (_warGarageModal != null && _warGarageModal.activeSelf)
                    RefreshWarGarageModal();
            };

            _warGarageModal.SetActive(false);
        }

        void BuildGarageTab0_TruckMods(Transform sheetParent)
        {
            RectTransform page = ForestUiWidgets.Stretch("Tab0_TruckMods", sheetParent);
            _wgTabPages[0] = page.gameObject;

            // 上部战车实时展示台 (604x196)
            Image stage = ForestUiWidgets.MakeSlicedImage("TruckStage", page, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(604f, 196f), false);

            _wgTruckPreviewImg = ForestUiWidgets.MakeIcon("TruckBody", stage.transform, ForestComicUiSkin.GetArt("truck_active"),
                new Vector2(-176f, -6f), new Vector2(186f, 156f));
            _wgTruckTurretMiniImg = ForestUiWidgets.MakeIcon("TurretMini", _wgTruckPreviewImg.transform, ForestComicUiSkin.GetArt("mod_turret_mg"),
                new Vector2(-6f, 48f), new Vector2(72f, 72f));
            _wgTruckSideMiniImg = ForestUiWidgets.MakeIcon("SideMini", _wgTruckPreviewImg.transform, ForestComicUiSkin.GetArt("mod_side_saw"),
                new Vector2(-42f, -12f), new Vector2(58f, 58f));

            _wgTruckStatsTxt = ForestUiWidgets.MakeText("TruckStats", stage.transform, "", 15, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(126f, 0f), new Vector2(-268f, -18f));
            _wgTruckStatsTxt.lineSpacing = 1.26f;
            _wgTruckStatsTxt.richText = true;

            // 下部滚动列表：4大底盘核心 + 6项车载武器挂点 (总高 10 * 98 + 24 = 1004)
            RectTransform scrollContent = MakeVerticalScrollArea("TruckModScroll", page,
                new Vector2(0f, -104f), new Vector2(608f, 574f), 1030f);

            for (int i = 0; i < 4; i++)
            {
                TruckChassisSlot slot = (TruckChassisSlot)i;
                float y = -8f - i * 96f;
                Image row = ForestUiWidgets.MakeSlicedImage("ChassisRow_" + i, scrollContent, ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(592f, 88f), false);

                Image tile = ForestUiWidgets.MakeSlicedImage("Tile", row.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(68f, 68f), false);
                ForestUiWidgets.MakeIcon("Ico", tile.transform, ForestComicUiSkin.GetArt(ForestSurvivalSim.GetChassisSlotIconKey(slot), ForestComicUiSkin.GetArt("ico_hammer")),
                    Vector2.zero, new Vector2(52f, 52f));

                _wgChassisTitleTxts[i] = ForestUiWidgets.MakeText("Title", row.transform, "", 18, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(90f, -8f), new Vector2(-240f, 24f), outline: false);
                _wgChassisDescTxts[i] = ForestUiWidgets.MakeText("Desc", row.transform, "", 14, ForestComicUiSkin.AccentGreen, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(90f, -2f), new Vector2(-240f, 22f), outline: false);
                _wgChassisCostTxts[i] = ForestUiWidgets.MakeText("Cost", row.transform, "", 13, ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(90f, 8f), new Vector2(-240f, 20f), outline: false);

                Button btn = ForestUiWidgets.MakeJellyButton("BtnUp_" + i, row.transform, ForestComicUiSkin.BtnBlue, "改装升级", 17,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(132f, 54f),
                    () =>
                    {
                        if (_sim.TryUpgradeTruckChassis(slot, out string m)) SpawnScreenCenterBanner(m);
                        else SpawnScreenCenterBanner(m);
                        RefreshWarGarageModal();
                    }, out _wgChassisBtnLbls[i]);
                _wgChassisBtnImgs[i] = btn.GetComponent<Image>();
            }

            // 6项武器挂点：0..2 车顶三炮塔, 3..4 侧翼双武器, 5 车尾感应地雷
            string[] wIcons = { "mod_turret_mg", "mod_turret_grenade", "mod_turret_tesla", "mod_side_saw", "mod_side_flame", "mod_rear_mine" };
            for (int w = 0; w < 6; w++)
            {
                int wIdx = w;
                float y = -402f - w * 100f;
                Image row = ForestUiWidgets.MakeSlicedImage("WeaponRow_" + w, scrollContent, ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(592f, 92f), false);

                Image tile = ForestUiWidgets.MakeSlicedImage("Tile", row.transform, ForestComicUiSkin.ClippedCardOrange, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(68f, 68f), false);
                ForestUiWidgets.MakeIcon("Ico", tile.transform, ForestComicUiSkin.GetArt(wIcons[w], ForestComicUiSkin.GetArt("ico_hammer")),
                    Vector2.zero, new Vector2(54f, 54f));

                _wgWeaponTitleTxts[w] = ForestUiWidgets.MakeText("Title", row.transform, "", 17, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(90f, -10f), new Vector2(-246f, 40f), outline: false);
                _wgWeaponCostTxts[w] = ForestUiWidgets.MakeText("Cost", row.transform, "", 13, ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(90f, 10f), new Vector2(-246f, 24f), outline: false);

                Button btn = ForestUiWidgets.MakeJellyButton("BtnW_" + w, row.transform, ForestComicUiSkin.BtnOrange, "研发挂载", 16,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(138f, 54f),
                    () => OnGarageWeaponActionClicked(wIdx), out _wgWeaponBtnLbls[w]);
                _wgWeaponBtnImgs[w] = btn.GetComponent<Image>();
            }
        }

        void BuildGarageTab1_LeaderAche(Transform sheetParent)
        {
            RectTransform page = ForestUiWidgets.Stretch("Tab1_LeaderAche", sheetParent);
            _wgTabPages[1] = page.gameObject;

            // 顶部车长全身像 + 3主动绝技切换台 (604x224)
            Image heroBox = ForestUiWidgets.MakeSlicedImage("LeaderTopCard", page, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(604f, 224f), false);

            _wgLeaderFullBodyImg = ForestUiWidgets.MakeIcon("FullBodyLeader", heroBox.transform,
                ForestComicUiSkin.GetArt(_sim.ActiveLeaderFullBodyKey, ForestComicUiSkin.GetArt("bust_leader")),
                new Vector2(-214f, -4f), new Vector2(146f, 208f));
            _wgLeaderFullBodyImg.preserveAspect = true;

            _wgLeaderSummaryTxt = ForestUiWidgets.MakeText("LeaderSummary", heroBox.transform, "", 15, Color.white, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(174f, -12f), new Vector2(-190f, 62f));
            _wgLeaderSummaryTxt.lineSpacing = 1.22f;
            _wgLeaderSummaryTxt.richText = true;

            // 3枚车长主动绝技点选卡
            for (int s = 0; s < 3; s++)
            {
                LeaderActiveSkillId skId = (LeaderActiveSkillId)s;
                float sx = -32f + s * 136f;
                Image sc = ForestUiWidgets.MakeSlicedImage("SkillCard_" + s, heroBox.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(sx, 12f), new Vector2(126f, 126f), true);
                _wgSkillPickCards[s] = sc;
                sc.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _sim.SelectedLeaderSkill = skId;
                    SpawnScreenCenterBanner($"车长主动绝技已切换为【{ForestSurvivalSim.GetLeaderSkillName(skId)}】");
                    RefreshWarGarageModal();
                });

                ForestUiWidgets.MakeIcon("Ico", sc.transform, ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderSkillIconKey(skId)),
                    new Vector2(0f, 24f), new Vector2(52f, 52f));
                ForestUiWidgets.MakeText("Name", sc.transform, ForestSurvivalSim.GetLeaderSkillName(skId), 13, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(-4f, 22f));
                _wgSkillPickTagTxts[s] = ForestUiWidgets.MakeText("Tag", sc.transform, "装备中", 12, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-4f, 18f));
            }

            // 下部滚动区：顶部【骨骼换装试衣间 (202px)】 + 3系车长天赋树 + 6部位工坊特战装备 (总高 202 + 870 = 1072)
            RectTransform scrollContent = MakeVerticalScrollArea("LeaderProgScroll", page,
                new Vector2(0f, -118f), new Vector2(608f, 546f), 1084f);

            // --- 0. 骨骼外观试衣间（整套一键切换 + 四大定轴骨骼槽位自由混搭 + 实时 8 部件骨骼偶） ---
            Image wardrobeBox = ForestUiWidgets.MakeSlicedImage("LeaderWardrobeBox", scrollContent, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(592f, 194f), false);

            // 左侧 128x174 实机 8 部件定轴骨骼预览舱
            Image rigStage = ForestUiWidgets.MakeSlicedImage("LiveRigStage", wardrobeBox.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(128f, 174f), false);
            rigStage.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            Image rigShadow = ForestUiWidgets.MakeIcon("RigFloorShadow", rigStage.transform, ForestComicUiSkin.WhiteSoftCircle,
                new Vector2(0f, -66f), new Vector2(76f, 16f));
            rigShadow.preserveAspect = false;
            rigShadow.color = new Color(0.03f, 0.05f, 0.12f, 0.48f);

            RectTransform rigDollRoot = ForestUiWidgets.MakeRect("RigDollRoot", rigStage.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2f, -64f), Vector2.zero);
            var breather = rigDollRoot.gameObject.AddComponent<WwHeroIdleBreather>();
            breather.baseAnchoredPos = new Vector2(2f, -64f);

            BuildWardrobeLiveRigParts(rigDollRoot);

            ForestUiWidgets.MakeText("RigBadge", rigStage.transform, "实时骨骼", 11, ForestComicUiSkin.AccentGold, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(-6f, 16f));

            // 右侧标题 + 3套整装按钮 + 2x2 四部位混搭按钮
            _wgWardrobeStatusTxt = ForestUiWidgets.MakeText("WardrobeTitle", wardrobeBox.transform, "", 14, ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(148f, -8f), new Vector2(-158f, 24f));
            _wgWardrobeStatusTxt.richText = true;

            string[] suitNames = { "逃难初装", "羊羔绒装", "囤货王甲" };
            for (int st = 0; st < 3; st++)
            {
                OutfitTier tier = (OutfitTier)st;
                float bx = 148f + st * 148f;
                Button sb = ForestUiWidgets.MakeJellyButton("BtnSuit_" + st, wardrobeBox.transform, ForestComicUiSkin.BtnBlue, suitNames[st], 15,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(bx, -36f), new Vector2(138f, 44f),
                    () =>
                    {
                        _sim.EquipLeaderSuit(tier, manual: true);
                        OutfitTierDef def = PuppetRegistry.GetProfile("ache").GetTier(tier);
                        SpawnScreenCenterBanner($"阿澈已换装整套【{(def != null ? def.tierName : tier.ToString())}】！");
                        RefreshWarGarageModal();
                    }, out _wgSuitBtnLbls[st]);
                _wgSuitBtnImgs[st] = sb.GetComponent<Image>();
            }

            for (int sl = 0; sl < 4; sl++)
            {
                PuppetEquipSlot eqSlot = (PuppetEquipSlot)sl;
                int col = sl % 2;
                int row = sl / 2;
                float sx = 148f + col * 222f;
                float sy = -88f - row * 46f;
                Button mb = ForestUiWidgets.MakeJellyButton("BtnMixSlot_" + sl, wardrobeBox.transform, ForestComicUiSkin.BtnBlue, "", 13,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(sx, sy), new Vector2(212f, 40f),
                    () =>
                    {
                        OutfitTier next = _sim.CycleLeaderSlotTier(eqSlot);
                        SpawnScreenCenterBanner($"[{ForestSurvivalSim.GetLeaderOutfitSlotTitle(eqSlot)}] 混搭切换为【{ForestSurvivalSim.GetLeaderSlotItemShortName(eqSlot, next)}】");
                        RefreshWarGarageModal();
                    }, out _wgMixSlotBtnLbls[sl]);
                _wgMixSlotBtnImgs[sl] = mb.GetComponent<Image>();
            }

            const float progOffsetY = -206f;
            string[] tIcons = { "ico_skill_thermobaric", "orb_tesla_storm", "orb_mega_magnet" };
            for (int b = 0; b < 3; b++)
            {
                int br = b;
                float y = progOffsetY - 8f - b * 88f;
                Image row = ForestUiWidgets.MakeSlicedImage("TalentRow_" + b, scrollContent, ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(592f, 80f), false);

                Image tile = ForestUiWidgets.MakeSlicedImage("Tile", row.transform, ForestComicUiSkin.ClippedCardPurple, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(62f, 62f), false);
                ForestUiWidgets.MakeIcon("Ico", tile.transform, ForestComicUiSkin.GetArt(tIcons[b]), Vector2.zero, new Vector2(48f, 48f));

                _wgTalentTitleTxts[b] = ForestUiWidgets.MakeText("Title", row.transform, "", 17, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(84f, -10f), new Vector2(-240f, 26f), outline: false);
                _wgTalentDescTxts[b] = ForestUiWidgets.MakeText("Desc", row.transform, "", 14, ForestComicUiSkin.AccentPurple, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(84f, 10f), new Vector2(-240f, 24f), outline: false);

                Button btn = ForestUiWidgets.MakeJellyButton("BtnTal_" + b, row.transform, ForestComicUiSkin.BtnBlue, "升级", 15,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(142f, 52f),
                    () =>
                    {
                        if (_sim.TryUpgradeLeaderTalent(br, out string m)) SpawnScreenCenterBanner(m);
                        else SpawnScreenCenterBanner(m);
                        RefreshWarGarageModal();
                    }, out _wgTalentBtnLbls[b]);
                _wgTalentBtnImgs[b] = btn.GetComponent<Image>();
            }

            for (int g = 0; g < 6; g++)
            {
                LeaderGearSlot slot = (LeaderGearSlot)g;
                float y = progOffsetY - 282f - g * 94f;
                Image row = ForestUiWidgets.MakeSlicedImage("LdrGearRow_" + g, scrollContent, ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(592f, 86f), false);

                _wgLdrGearTiles[g] = ForestUiWidgets.MakeSlicedImage("Tile", row.transform, ForestComicUiSkin.ClippedCardGrey, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(66f, 66f), false);
                ForestUiWidgets.MakeIcon("Ico", _wgLdrGearTiles[g].transform,
                    ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderGearIconKey(slot)), Vector2.zero, new Vector2(50f, 50f));

                _wgLdrGearNameTxts[g] = ForestUiWidgets.MakeText("Name", row.transform, "", 17, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(88f, -8f), new Vector2(-242f, 24f), outline: false);
                _wgLdrGearStatTxts[g] = ForestUiWidgets.MakeText("Stat", row.transform, "", 14, ForestComicUiSkin.AccentGreen, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, -2f), new Vector2(-242f, 22f), outline: false);
                _wgLdrGearCostTxts[g] = ForestUiWidgets.MakeText("Cost", row.transform, "", 13, ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(88f, 8f), new Vector2(-242f, 20f), outline: false);

                Button btn = ForestUiWidgets.MakeJellyButton("BtnGear_" + g, row.transform, ForestComicUiSkin.BtnGreen, "打造穿戴", 16,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(136f, 52f),
                    () =>
                    {
                        if (_sim.TryUpgradeLeaderGear(slot, out string m)) SpawnScreenCenterBanner(m);
                        else SpawnScreenCenterBanner(m);
                        RefreshWarGarageModal();
                    }, out _wgLdrGearBtnLbls[g]);
                _wgLdrGearBtnImgs[g] = btn.GetComponent<Image>();
            }
        }

        void BuildWardrobeLiveRigParts(RectTransform rigRoot)
        {
            const float uiPpu = 172f;
            float cellSz = 320f * (uiPpu / 256f); // 215px

            Vector2[] worldOffsets =
            {
                new Vector2( 0.028f,  0.34f), // 0: LegFar
                new Vector2( 0.075f,  0.51f), // 1: ArmFar
                new Vector2(-0.026f,  0.34f), // 2: LegNear
                new Vector2( 0.000f,  0.31f), // 3: Torso
                new Vector2(-0.045f,  0.69f), // 4: AccTail
                new Vector2( 0.015f,  0.55f), // 5: Head
                new Vector2(-0.0095f, 0.307f),// 6: Tool (armNear + rot12(toolGrip))
                new Vector2(-0.065f,  0.52f), // 7: ArmNear
            };
            Vector2[] pivots =
            {
                new Vector2(0.50f, 0.86f), // LegFar
                new Vector2(0.50f, 0.84f), // ArmFar
                new Vector2(0.50f, 0.86f), // LegNear
                new Vector2(0.52f, 0.12f), // Torso
                new Vector2(0.88f, 0.58f), // AccTail
                new Vector2(0.48f, 0.10f), // Head
                new Vector2(0.46f, 0.16f), // Tool
                new Vector2(0.50f, 0.84f), // ArmNear
            };
            float[] degs = { 0f, -4f, 0f, 0f, 0f, 0f, -70f, 12f };
            string[] names = { "LegFar", "ArmFar", "LegNear", "Torso", "AccTail", "Head", "Tool", "ArmNear" };

            for (int i = 0; i < 8; i++)
            {
                RectTransform rt = ForestUiWidgets.MakeRect("Rig_" + names[i], rigRoot,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pivots[i],
                    worldOffsets[i] * uiPpu, new Vector2(cellSz, cellSz));
                rt.localRotation = Quaternion.Euler(0f, 0f, degs[i]);
                Image img = rt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = false;
                _wgLiveRigImgs[i] = img;
            }
        }

        void RefreshWardrobeLiveRigSprites(PuppetPartLoadout loadout)
        {
            if (_wgLiveRigImgs[0] == null) return;
            PuppetRigProfile prof = PuppetRegistry.GetProfile("ache");
            var headPack = ForestHeroPuppet.ResolveTierAtlasPack(prof, loadout.headTier, out _, out _, out _);
            var bodyPack = ForestHeroPuppet.ResolveTierAtlasPack(prof, loadout.bodyTier, out _, out _, out _);
            var legsPack = ForestHeroPuppet.ResolveTierAtlasPack(prof, loadout.legsTier, out _, out _, out _);
            var weapPack = ForestHeroPuppet.ResolveTierAtlasPack(prof, loadout.weaponTier, out _, out _, out _);

            if (legsPack != null)
            {
                _wgLiveRigImgs[0].sprite = legsPack.legFar;
                _wgLiveRigImgs[2].sprite = legsPack.legNear;
            }
            if (bodyPack != null)
            {
                _wgLiveRigImgs[1].sprite = bodyPack.armFar;
                _wgLiveRigImgs[3].sprite = bodyPack.torso;
                _wgLiveRigImgs[7].sprite = bodyPack.armNear;
            }
            if (headPack != null)
            {
                _wgLiveRigImgs[4].sprite = headPack.accTail;
                _wgLiveRigImgs[4].enabled = headPack.accTail != null;
                _wgLiveRigImgs[5].sprite = headPack.headOpen;
            }
            if (weapPack != null)
            {
                _wgLiveRigImgs[6].sprite = weapPack.tool;
            }
        }

        void BuildGarageTab2_CoDriver(Transform sheetParent)
        {
            RectTransform page = ForestUiWidgets.Stretch("Tab2_CoDriver", sheetParent);
            _wgTabPages[2] = page.gameObject;

            Image topBanner = ForestUiWidgets.MakeSlicedImage("FactionRuleCard", page, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(604f, 152f), false);

            _wgCoDriverActiveBannerTxt = ForestUiWidgets.MakeText("RuleTxt", topBanner.transform, "", 14, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -16f));
            _wgCoDriverActiveBannerTxt.lineSpacing = 1.26f;
            _wgCoDriverActiveBannerTxt.richText = true;

            RectTransform scrollContent = MakeVerticalScrollArea("CoDriverHeroScroll", page,
                new Vector2(0f, -82f), new Vector2(608f, 616f), 9 * 92f + 16f);

            for (int i = 0; i < 9; i++)
            {
                int hIdx = i;
                float y = -8f - i * 92f;
                Image row = ForestUiWidgets.MakeSlicedImage("CoHeroRow_" + i, scrollContent, ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(592f, 84f), false);
                _wgCoHeroRows[i] = row.gameObject;

                Image frame = ForestUiWidgets.MakeSlicedImage("Frame", row.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(66f, 66f), false);
                _wgCoHeroPortraits[i] = ForestUiWidgets.MakeIcon("Bust", frame.transform, ForestComicUiSkin.GetArt("bust_dachui"), Vector2.zero, new Vector2(58f, 58f));
                _wgCoHeroFactionIcons[i] = ForestUiWidgets.MakeIcon("Fac", frame.transform, ForestComicUiSkin.GetArt("ico_faction_iron"), new Vector2(-22f, 22f), new Vector2(24f, 24f));

                _wgCoHeroNameTxts[i] = ForestUiWidgets.MakeText("Name", row.transform, "", 17, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(88f, -10f), new Vector2(-232f, 26f), outline: false);
                _wgCoHeroBonusTxts[i] = ForestUiWidgets.MakeText("Bonus", row.transform, "", 13, ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(88f, 10f), new Vector2(-232f, 36f), outline: false);
                _wgCoHeroBonusTxts[i].richText = true;

                Button btn = ForestUiWidgets.MakeJellyButton("BtnPick_" + i, row.transform, ForestComicUiSkin.BtnBlue, "设为副驾", 16,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(128f, 50f),
                    () => OnPickCoDriverHeroClicked(hIdx), out _wgCoHeroBtnLbls[i]);
                _wgCoHeroBtnImgs[i] = btn.GetComponent<Image>();
            }
        }

        public void OpenWarGarageModal(int tabIdx = 0)
        {
            CloseAllModals();
            _warGarageModal.SetActive(true);
            SwitchWarGarageTab(tabIdx);
            ComicModalAnimator.PlayPopIn(_warGarageModal);
        }

        void SwitchWarGarageTab(int tabIdx)
        {
            _wgActiveTab = Mathf.Clamp(tabIdx, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                if (_wgTabPages[i] != null) _wgTabPages[i].SetActive(i == _wgActiveTab);
                if (_wgTabBtnImgs[i] != null)
                    _wgTabBtnImgs[i].sprite = (i == _wgActiveTab) ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnBlue;
            }
            RefreshWarGarageModal();
        }

        void OnGarageWeaponActionClicked(int wIdx)
        {
            string msg;
            bool ok;
            if (wIdx < 3)
            {
                TruckTurretType t = (TruckTurretType)wIdx;
                bool alreadyEquipped = _sim.TruckTurretLvs[wIdx] > 0 && _sim.EquippedTurret == t;
                ok = _sim.TryUpgradeOrEquipTurret(t, upgradeOnly: alreadyEquipped, out msg);
            }
            else if (wIdx < 5)
            {
                TruckSideWeaponType sw = wIdx == 3 ? TruckSideWeaponType.Buzzsaw : TruckSideWeaponType.Flamethrower;
                bool alreadyEquipped = _sim.TruckSideWeaponLvs[(int)sw] > 0 && _sim.EquippedSideWeapon == sw;
                ok = _sim.TryUpgradeOrEquipSideWeapon(sw, upgradeOnly: alreadyEquipped, out msg);
            }
            else
            {
                ok = _sim.TryUpgradeRearMine(out msg);
            }
            ForestAudioManager.Play(ok ? GameSfx.EquipWear : GameSfx.UiError, 0.85f, 0.04f, 0.08f);
            if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
            RefreshWarGarageModal();
        }

        void OnPickCoDriverHeroClicked(int hIdx)
        {
            if (hIdx < 0 || hIdx >= _sim.Heroes.Count) return;
            HeroSpec h = _sim.Heroes[hIdx];
            if (!h.unlocked)
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.10f);
                SpawnScreenCenterBanner($"尚未招募【{h.name}】，可前往短波电台招募");
                return;
            }
            _sim.CoDriverHeroId = h.id;
            ForestAudioManager.Play(GameSfx.EquipWear, 0.85f, 0.04f, 0.08f);
            SpawnScreenCenterBanner($"已指派【{h.name}】担任随车副驾驶！激活{ForestSurvivalSim.GetFactionCoDriverTitle(h.faction)}加成！");
            RefreshWarGarageModal();
        }

        static string FormatCostPairsInline(CostPair[] costs, int coinCost)
        {
            if (costs == null || costs.Length == 0) return "已升至满阶";
            var sb = new System.Text.StringBuilder();
            sb.Append($"铜币×{coinCost}");
            for (int i = 0; i < costs.Length; i++)
                sb.Append($" · {ForestSurvivalSim.ResName(costs[i].res)}×{costs[i].amount}");
            return sb.ToString();
        }

        void RefreshWarGarageModal()
        {
            if (_warGarageModal == null || !_warGarageModal.activeSelf) return;

            _wgTopResourceTxt.text = $"战车总评分 {_sim.WarTruckTotalPowerScore}   |   铜币 {_sim.Coins}  ·  废铁 {_sim.Get(SurvRes.Scrap)}  ·  电子件 {_sim.Get(SurvRes.Parts)}  ·  手稿 {_sim.Get(SurvRes.Blueprint)}  ·  战术芯片 {_sim.Get(SurvRes.MutantChip)}";

            // Tab 0: 战车改装刷新
            if (_wgActiveTab == 0)
            {
                _wgTruckPreviewImg.sprite = ForestComicUiSkin.GetArt(_sim.ActiveTruckBodySpriteKey, ForestComicUiSkin.GetArt("truck_active"));
                _wgTruckTurretMiniImg.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetTurretIconKey(_sim.EquippedTurret));
                bool hasSide = _sim.EquippedSideWeapon != TruckSideWeaponType.None;
                _wgTruckSideMiniImg.gameObject.SetActive(hasSide);
                if (hasSide) _wgTruckSideMiniImg.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetSideWeaponIconKey(_sim.EquippedSideWeapon));

                HeroSpec co = _sim.GetActiveCoDriverHero();
                _wgTruckStatsTxt.text =
                    $"<color=#FFD966><b>总改装等级 Lv.{_sim.TotalTruckModLevel}</b></color>  (车体自动进阶三阶重装外观)\n" +
                    $"战车总装甲：<b>{_sim.TruckMaxHp}</b>    最大载重：<b>{_sim.TruckMaxCargo}</b>\n" +
                    $"冲撞威力：<b>{Mathf.RoundToInt(_sim.TruckRamBaseDamage)}</b> (破{Mathf.Clamp(_sim.TruckBreakableBarricadeTier, 1, 5)}阶障)   毒雾抗性：<b>{_sim.LeaderHazardResistPct}%</b>\n" +
                    $"随车副驾：<color=#7AE582>{(co != null ? $"{co.name} ({ForestSurvivalSim.GetFactionCoDriverTitle(co.faction)})" : "未指派")}</color>";

                for (int i = 0; i < 4; i++)
                {
                    TruckChassisSlot s = (TruckChassisSlot)i;
                    int lv = _sim.TruckChassisLvs[i];
                    _wgChassisTitleTxts[i].text = $"{ForestSurvivalSim.GetChassisSlotName(s)}  Lv.{lv}/{ForestSurvivalSim.MaxTruckSlotLv}";
                    _wgChassisDescTxts[i].text = _sim.GetChassisSlotDesc(s);
                    CostPair[] costs = _sim.GetChassisUpgradeCosts(s, out int coinCost);
                    _wgChassisCostTxts[i].text = FormatCostPairsInline(costs, coinCost);
                    bool max = lv >= ForestSurvivalSim.MaxTruckSlotLv;
                    bool can = !max && _sim.Coins >= coinCost && _sim.CanAfford(costs);
                    _wgChassisBtnImgs[i].sprite = max ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                    _wgChassisBtnLbls[i].text = max ? "已满阶" : "改装升级";
                }

                // 6项武器挂点
                for (int w = 0; w < 6; w++)
                {
                    if (w < 3)
                    {
                        TruckTurretType t = (TruckTurretType)w;
                        int lv = _sim.TruckTurretLvs[w];
                        bool eq = lv > 0 && _sim.EquippedTurret == t;
                        _wgWeaponTitleTxts[w].text = $"[车顶主塔] {ForestSurvivalSim.GetTurretName(t)} {(lv > 0 ? $"Lv.{lv}" : "(未研发)")} {(eq ? "★已挂载" : "")}";
                        CostPair[] c = _sim.GetTurretUpgradeCosts(t, out int cc);
                        _wgWeaponCostTxts[w].text = lv >= ForestSurvivalSim.MaxTruckSlotLv ? "已升至满阶" : FormatCostPairsInline(c, cc);
                        bool can = lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c);
                        if (lv > 0 && !eq) { _wgWeaponBtnImgs[w].sprite = ForestComicUiSkin.BtnBlue; _wgWeaponBtnLbls[w].text = "切换挂载"; }
                        else if (lv >= ForestSurvivalSim.MaxTruckSlotLv) { _wgWeaponBtnImgs[w].sprite = ForestComicUiSkin.BtnGrey; _wgWeaponBtnLbls[w].text = "已满阶"; }
                        else { _wgWeaponBtnImgs[w].sprite = can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey; _wgWeaponBtnLbls[w].text = lv == 0 ? "研发挂载" : "武器升阶"; }
                    }
                    else if (w < 5)
                    {
                        TruckSideWeaponType sw = w == 3 ? TruckSideWeaponType.Buzzsaw : TruckSideWeaponType.Flamethrower;
                        int lv = _sim.TruckSideWeaponLvs[(int)sw];
                        bool eq = lv > 0 && _sim.EquippedSideWeapon == sw;
                        _wgWeaponTitleTxts[w].text = $"[左右侧翼] {ForestSurvivalSim.GetSideWeaponName(sw)} {(lv > 0 ? $"Lv.{lv}" : "(未研发)")} {(eq ? "★已挂载" : "")}";
                        CostPair[] c = _sim.GetSideWeaponUpgradeCosts(sw, out int cc);
                        _wgWeaponCostTxts[w].text = lv >= ForestSurvivalSim.MaxTruckSlotLv ? "已升至满阶" : FormatCostPairsInline(c, cc);
                        bool can = lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c);
                        if (lv > 0 && !eq) { _wgWeaponBtnImgs[w].sprite = ForestComicUiSkin.BtnBlue; _wgWeaponBtnLbls[w].text = "切换挂载"; }
                        else if (lv >= ForestSurvivalSim.MaxTruckSlotLv) { _wgWeaponBtnImgs[w].sprite = ForestComicUiSkin.BtnGrey; _wgWeaponBtnLbls[w].text = "已满阶"; }
                        else { _wgWeaponBtnImgs[w].sprite = can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey; _wgWeaponBtnLbls[w].text = lv == 0 ? "研发挂载" : "武器升阶"; }
                    }
                    else
                    {
                        int lv = _sim.TruckRearMineLv;
                        _wgWeaponTitleTxts[w].text = $"[车尾战术] 感应阔剑地雷 {(lv > 0 ? $"Lv.{lv} ★自动布雷" : "(未研发)")}";
                        CostPair[] c = _sim.GetRearMineUpgradeCosts(out int cc);
                        _wgWeaponCostTxts[w].text = lv >= ForestSurvivalSim.MaxTruckSlotLv ? "已升至满阶" : FormatCostPairsInline(c, cc);
                        bool can = lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c);
                        _wgWeaponBtnImgs[w].sprite = lv >= ForestSurvivalSim.MaxTruckSlotLv ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                        _wgWeaponBtnLbls[w].text = lv >= ForestSurvivalSim.MaxTruckSlotLv ? "已满阶" : (lv == 0 ? "研发激活" : "地雷升阶");
                    }
                }
            }
            // Tab 1: 车长阿澈刷新
            else if (_wgActiveTab == 1)
            {
                LeaderActiveSkillId curSk = _sim.SelectedLeaderSkill;
                PuppetPartLoadout lo = _sim.ActiveLeaderLoadout;
                OutfitTierDef bodyDef = PuppetRegistry.GetProfile("ache").GetTier(lo.bodyTier);
                string outfitTag = lo.IsUniform
                    ? $"整套·{(bodyDef != null ? bodyDef.tierName : lo.bodyTier.ToString())}"
                    : "自定义四槽混搭";

                if (_wgLeaderFullBodyImg != null)
                {
                    _wgLeaderFullBodyImg.sprite = ForestComicUiSkin.GetArt(_sim.ActiveLeaderFullBodyKey, ForestComicUiSkin.GetArt("bust_leader"));
                }

                _wgLeaderSummaryTxt.text =
                    $"<color=#FFD966><b>车长·阿澈 (Lv.{_sim.CampLevel})</b></color>  装束：<color=#7AE582><b>{outfitTag}</b></color>  抗毒：<b>{_sim.LeaderHazardResistPct}%</b>\n" +
                    $"当前绝技：<b>{ForestSurvivalSim.GetLeaderSkillName(curSk)}</b>（{ForestSurvivalSim.GetLeaderSkillShortDesc(curSk)}）";

                if (_wgWardrobeStatusTxt != null)
                {
                    _wgWardrobeStatusTxt.text = $"<b>骨骼外观衣橱</b> · <color=#FFFFFF>{outfitTag}</color> <size=12>(点选套装或单部位自由混搭)</size>";
                }

                string[] suitBaseNames = { "逃难初装", "羊羔绒装", "囤货王甲" };
                for (int st = 0; st < 3; st++)
                {
                    bool activeSuit = lo.IsUniform && (int)lo.bodyTier == st;
                    if (_wgSuitBtnImgs[st] != null)
                        _wgSuitBtnImgs[st].sprite = activeSuit ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnBlue;
                    if (_wgSuitBtnLbls[st] != null)
                        _wgSuitBtnLbls[st].text = activeSuit ? $"★{suitBaseNames[st]}" : suitBaseNames[st];
                }

                string[] slotShortTags = { "头饰", "胸甲", "战靴", "兵刃" };
                for (int sl = 0; sl < 4; sl++)
                {
                    PuppetEquipSlot eqSlot = (PuppetEquipSlot)sl;
                    OutfitTier stTier = lo.GetSlot(eqSlot);
                    if (_wgMixSlotBtnImgs[sl] != null)
                    {
                        _wgMixSlotBtnImgs[sl].sprite = stTier == OutfitTier.Armored
                            ? ForestComicUiSkin.BtnOrange
                            : (stTier == OutfitTier.Reinforced ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnBlue);
                    }
                    if (_wgMixSlotBtnLbls[sl] != null)
                    {
                        _wgMixSlotBtnLbls[sl].text = $"{slotShortTags[sl]}：{ForestSurvivalSim.GetLeaderSlotItemShortName(eqSlot, stTier)}";
                    }
                }

                RefreshWardrobeLiveRigSprites(lo);

                for (int s = 0; s < 3; s++)
                {
                    bool sel = (int)curSk == s;
                    _wgSkillPickCards[s].sprite = sel ? ForestComicUiSkin.ClippedCardOrange : ForestComicUiSkin.ClippedCardBlue;
                    _wgSkillPickTagTxts[s].text = sel ? "★已装备" : "点击切换";
                    _wgSkillPickTagTxts[s].color = sel ? (Color)ForestComicUiSkin.AccentGold : new Color(0.82f, 0.88f, 1f, 1f);
                }

                for (int b = 0; b < 3; b++)
                {
                    int lv = _sim.LeaderTalentLvs[b];
                    _wgTalentTitleTxts[b].text = $"[车长天赋] {ForestSurvivalSim.GetLeaderTalentName(b)}  Lv.{lv}/{ForestSurvivalSim.MaxLeaderTalentLv}";
                    _wgTalentDescTxts[b].text = _sim.GetLeaderTalentDesc(b);
                    _sim.GetLeaderTalentCost(b, out int chips, out int coins);
                    bool max = lv >= ForestSurvivalSim.MaxLeaderTalentLv;
                    bool can = !max && _sim.Get(SurvRes.MutantChip) >= chips && _sim.Coins >= coins;
                    _wgTalentBtnImgs[b].sprite = max ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                    _wgTalentBtnLbls[b].text = max ? "已满级" : $"芯片×{chips} 币{coins}";
                }

                for (int g = 0; g < 6; g++)
                {
                    LeaderGearSlot slot = (LeaderGearSlot)g;
                    int t = _sim.LeaderGearTiers[g];
                    _wgLdrGearTiles[g].sprite = ForestComicUiSkin.GetClippedCard(t);
                    _wgLdrGearNameTxts[g].text = $"{ForestSurvivalSim.GetLeaderGearName(slot, Mathf.Max(1, t))}  {(t == 0 ? "[未穿戴]" : $"[T{t}阶]")}";
                    _wgLdrGearStatTxts[g].text = _sim.GetLeaderGearStatLine(slot);
                    CostPair[] costs = _sim.GetLeaderGearUpgradeCosts(slot, out int coinCost);
                    _wgLdrGearCostTxts[g].text = FormatCostPairsInline(costs, coinCost);
                    bool max = t >= ForestSurvivalSim.MaxLeaderGearTier;
                    bool can = !max && _sim.Coins >= coinCost && _sim.CanAfford(costs);
                    _wgLdrGearBtnImgs[g].sprite = max ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                    _wgLdrGearBtnLbls[g].text = max ? "传奇满阶" : (t == 0 ? "工坊打造" : "升阶强化");
                }
            }
            // Tab 2: 英雄副驾刷新
            else
            {
                HeroSpec curCo = _sim.GetActiveCoDriverHero();
                _wgCoDriverActiveBannerTxt.text =
                    $"<color=#FFD966><b>当前随车副驾：{(curCo != null ? curCo.name : "无")}</b></color> —— {(curCo != null ? ForestSurvivalSim.GetHeroCoDriverBriefLine(curCo) : "")}\n" +
                    "• <b>铁卫团</b>：【铁壁死守】搜刮读条期间减免碰撞伤害并周期震退丧尸\n" +
                    "• <b>山林盟</b>：【巧手快搜】据点读条大幅提速 + 离圈保进度延长 + 尾箱双倍暴击\n" +
                    "• <b>废土科工</b>：【高能超频】宫爆技能球伤害时长提升 + 车载机械射速加快（随英雄品质/星级/属性自动成长！）";

                for (int i = 0; i < 9; i++)
                {
                    bool valid = i < _sim.Heroes.Count;
                    _wgCoHeroRows[i].SetActive(valid);
                    if (!valid) continue;

                    HeroSpec h = _sim.Heroes[i];
                    _wgCoHeroPortraits[i].sprite = ForestComicUiSkin.GetArt("bust_" + h.id, ForestComicUiSkin.GetArt("bust_dachui"));
                    string facKey = h.faction == HeroFaction.IronGuard ? "ico_faction_iron"
                                  : (h.faction == HeroFaction.ForestPact ? "ico_faction_forest" : "ico_faction_tech");
                    _wgCoHeroFactionIcons[i].sprite = ForestComicUiSkin.GetArt(facKey);

                    _wgCoHeroNameTxts[i].text = $"{h.name} · {h.RarityTag}  (Lv.{h.level} · {h.star}★)";
                    _wgCoHeroBonusTxts[i].text = ForestSurvivalSim.GetHeroCoDriverBriefLine(h);

                    bool isCur = curCo != null && curCo.id == h.id;
                    if (!h.unlocked)
                    {
                        _wgCoHeroBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                        _wgCoHeroBtnLbls[i].text = "未招募";
                    }
                    else if (isCur)
                    {
                        _wgCoHeroBtnImgs[i].sprite = ForestComicUiSkin.BtnGreen;
                        _wgCoHeroBtnLbls[i].text = "★随车中";
                    }
                    else
                    {
                        _wgCoHeroBtnImgs[i].sprite = ForestComicUiSkin.BtnBlue;
                        _wgCoHeroBtnLbls[i].text = "设为副驾";
                    }
                }
            }
        }

        // =====================================================================
        // B. 5大递进城区选择弹窗 + 双触控搜打撤驾驶 HUD + 迷你街区雷达 + 结算
        // =====================================================================
        void BuildCitySelectAndDriveHud()
        {
            // 1. 5大递进城区选择卡
            _citySelectModal = MakeModalMask("CityDistrictSelectModal", 0.72f, CloseAllModals);
            Image card = ForestUiWidgets.MakeSlicedImage("Card", _citySelectModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(660f, 960f), true);

            ForestUiWidgets.MakeIcon("BreakTruck", card.transform, ForestComicUiSkin.GetArt("truck_tier2", ForestComicUiSkin.GetArt("truck_active")),
                new Vector2(-224f, 444f), new Vector2(174f, 152f));
            ForestUiWidgets.MakeText("Title", card.transform, "丧尸城 · 飞车搜打撤", 27, Color.white, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(192f, -16f), new Vector2(-264f, 36f));
            _csTopPowerSummaryTxt = ForestUiWidgets.MakeText("Sub", card.transform, "", 14, ForestComicUiSkin.InkHeaderLight, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(192f, -52f), new Vector2(-248f, 44f), outline: false);

            ForestUiWidgets.MakeJellyButton("Close", card.transform, ForestComicUiSkin.BtnRed, "×", 25,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(46f, 46f), CloseAllModals, out _);

            // 顶部快捷打开【改装车间 / 车长整备】横幅按钮
            ForestUiWidgets.MakeJellyButton("BtnOpenGarage", card.transform, ForestComicUiSkin.BtnGreen, "战车改装 / 车长与副驾整备", 18,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(460f, 48f),
                () => OpenWarGarageModal(0), out _);

            Image paper = ForestUiWidgets.MakeSlicedImage("Paper", card.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -58f), new Vector2(624f, 768f), false);

            RectTransform zoneScroll = MakeVerticalScrollArea("ZoneScroll", paper.transform,
                Vector2.zero, new Vector2(604f, 744f), 5 * 150f + 16f);

            for (int i = 0; i < 5; i++)
            {
                int sIdx = i;
                CitySiteDef s = _sim.CitySites[i];
                Image row = ForestUiWidgets.MakeSlicedImage("Site_" + i, zoneScroll, ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - i * 150f), new Vector2(588f, 140f), false);
                _csZoneCards[i] = row;

                string starsOnly = s.dangerTag.Replace("危险 ", "");
                ForestUiWidgets.MakeIcon("Building", row.transform, ForestComicUiSkin.GetArt(s.spriteKey, ForestComicUiSkin.GetArt("city_market")),
                    new Vector2(-224f, 2f), new Vector2(114f, 114f));
                ForestUiWidgets.MakeText("Name", row.transform, $"Z{i + 1} · {s.name}  {starsOnly}", 17, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(132f, -10f), new Vector2(-282f, 26f), outline: false);
                ForestUiWidgets.MakeText("Loot", row.transform, s.lootSummary, 13, ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, 2f), new Vector2(-282f, 34f), outline: false);
                _csZoneReqTxts[i] = ForestUiWidgets.MakeText("EnvReq", row.transform, s.envFeatureDesc, 12, ForestComicUiSkin.AccentPurple, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(132f, 8f), new Vector2(-282f, 32f), outline: false);

                _csSiteBtns[i] = ForestUiWidgets.MakeJellyButton("BtnGo_" + i, row.transform, ForestComicUiSkin.BtnOrange, $"发车(粮×{s.rationCost})", 17,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(140f, 56f),
                    () => LaunchCityRunForSite(sIdx), out _csSiteBtnLbls[i]);
            }
            _citySelectModal.SetActive(false);

            // 2. 极简清爽双触控搜打撤 HUD（顶栏一体化单卡 + 底边严格锚定防裁切双技能区）
            _cityDriveHud = ForestUiWidgets.Stretch("CityJoystickDriveHud", _canvasRt).gameObject;

            // 2a. 底层世界商铺常驻三态搜刮屋顶标牌层（真实物资图标 + 建筑名 + 实时读条进度 + 向下指向尖角）
            RectTransform poiLabelLayer = ForestUiWidgets.Stretch("CityPoiWorldLabels", _cityDriveHud.transform);
            for (int i = 0; i < 8; i++)
            {
                Image tagBg = ForestUiWidgets.MakeSlicedImage("PoiTag_" + i, poiLabelLayer, ForestComicUiSkin.DarkPill, new Color32(28, 34, 52, 236),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(182f, 44f), false);
                tagBg.raycastTarget = false;

                Image ico = ForestUiWidgets.MakeIcon("ResIco", tagBg.transform, ForestComicUiSkin.ResIcon(SurvRes.Parts),
                    new Vector2(-68f, 1f), new Vector2(28f, 28f));
                ico.raycastTarget = false;

                TextMeshProUGUI pTxt = ForestUiWidgets.MakeText("Title", tagBg.transform, "急诊医疗药房", 13, Color.white, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -4f), new Vector2(-46f, 18f));
                pTxt.enableWordWrapping = false;
                pTxt.raycastTarget = false;

                Image barBg = ForestUiWidgets.MakeSlicedImage("BarBg", tagBg.transform, ForestComicUiSkin.SlimDarkPill, new Color32(14, 18, 28, 225),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(16f, 5f), new Vector2(-46f, 15f), false);
                barBg.raycastTarget = false;

                RectTransform pFillRt = ForestUiWidgets.MakeRect("Fill", barBg.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2f, -2f));
                Image pFill = pFillRt.gameObject.AddComponent<Image>();
                pFill.sprite = ForestComicUiSkin.BtnOrange;
                pFill.type = Image.Type.Filled;
                pFill.fillMethod = Image.FillMethod.Horizontal;
                pFill.raycastTarget = false;

                TextMeshProUGUI subTxt = ForestUiWidgets.MakeText("Sub", barBg.transform, "可搜刮 · 零件", 11, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f));
                subTxt.enableWordWrapping = false;
                subTxt.raycastTarget = false;

                // 底部朝下金色指向小三角，一眼绑定屋顶与停车位！
                RectTransform ptrRt = ForestUiWidgets.MakeRect("DownArrow", tagBg.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(14f, 14f));
                ptrRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
                Image ptrImg = ptrRt.gameObject.AddComponent<Image>();
                ptrImg.sprite = GetNavChevronSprite();
                ptrImg.color = ForestComicUiSkin.AccentGold;
                ptrImg.raycastTarget = false;

                tagBg.gameObject.SetActive(false);
                _cityPoiWorldTags.Add(tagBg.rectTransform);
                _cityPoiWorldTagBgs.Add(tagBg);
                _cityPoiWorldTagIcons.Add(ico);
                _cityPoiWorldTagTxts.Add(pTxt);
                _cityPoiWorldTagSubTxts.Add(subTxt);
                _cityPoiWorldTagFills.Add(pFill);
            }

            // 2a-2. 青色【超频芯片舱 · 3选1】世界浮标（与金色建筑搜刮标牌形成鲜明双轨视觉区分！）
            for (int i = 0; i < 4; i++)
            {
                Image podBg = ForestUiWidgets.MakeSlicedImage("OverclockPodTag_" + i, poiLabelLayer, ForestComicUiSkin.SlimDarkPill, new Color32(16, 62, 82, 238),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(148f, 28f), false);
                podBg.raycastTarget = false;
                Image pIco = ForestUiWidgets.MakeIcon("Ico", podBg.transform, ForestComicUiSkin.GetArt("orb_tesla_storm"),
                    new Vector2(-56f, 0f), new Vector2(20f, 20f));
                pIco.raycastTarget = false;
                TextMeshProUGUI podTxt = ForestUiWidgets.MakeText("Txt", podBg.transform, "★ 超频舱·3选1", 12, new Color32(132, 248, 255, 255), TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(-34f, 0f));
                podTxt.enableWordWrapping = false;
                podTxt.raycastTarget = false;
                podBg.gameObject.SetActive(false);
                _cityPodWorldTags.Add(podBg.rectTransform);
            }

            // 2b. 单枚智能屏边主目标指引箭（最多只显示 1 个最关键方向，绝不满屏贴标签！）
            RectTransform navLayer = ForestUiWidgets.Stretch("CityNavWaypoints", _cityDriveHud.transform);
            BuildCityNavPointer(navLayer, "NavPrimary", new Color32(255, 206, 68, 255), "目标",
                out _cdNavSingleRt, out _cdNavSingleArrow, out _cdNavSingleTxt, out _cdNavSingleBg);
            _cdNavSingleArrowImg = _cdNavSingleArrow.GetComponent<Image>();

            // 2c. 独立触控虚拟摇杆响应区（未按压时左下角半透明轻盈停靠，拖拽时高亮跟随，绝不抢戏！）
            RectTransform touchZoneRt = ForestUiWidgets.MakeRect("JoystickTouchArea", _cityDriveHud.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.80f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            var touchCatcherImg = touchZoneRt.gameObject.AddComponent<Image>();
            touchCatcherImg.color = new Color(0f, 0f, 0f, 0f);
            touchCatcherImg.raycastTarget = true;

            Image joyBase = ForestUiWidgets.MakeIcon("JoystickBase", _cityDriveHud.transform, ForestComicUiSkin.JoystickRing, new Vector2(-248f, -518f), new Vector2(118f, 118f));
            joyBase.raycastTarget = false;
            _joyBaseRt = joyBase.rectTransform;
            _joyCg = joyBase.gameObject.AddComponent<CanvasGroup>();
            _joyCg.blocksRaycasts = false;
            _joyCg.alpha = 0.34f;
            Image joyKnob = ForestUiWidgets.MakeIcon("JoystickKnob", _joyBaseRt, ForestComicUiSkin.JoystickThumb, Vector2.zero, new Vector2(52f, 52f));
            joyKnob.raycastTarget = false;
            _joyKnobRt = joyKnob.rectTransform;

            _cityTouchZone = touchZoneRt.gameObject.AddComponent<CityTouchJoystickZone>();
            _cityTouchZone.OwnerCanvas = _canvas;
            _cityTouchZone.CanvasRt = _canvasRt;
            _cityTouchZone.JoyBaseRt = _joyBaseRt;
            _cityTouchZone.JoyKnobRt = _joyKnobRt;
            _cityTouchZone.JoyCg = _joyCg;
            _cityTouchZone.OnDirectionChanged = dir => _cityArena?.SetJoystickInput(dir);

            float topY = -(_topSafePad + 14f);

            // 2d. 左上角【一体化紧凑战况主卡】（宽 396 × 高 76，右沿 x=408 100% 避让微信小游戏胶囊；点击右侧打开实时战车面板！）
            Image topCard = ForestUiWidgets.MakeSlicedImage("CityCompactTopCard", _cityDriveHud.transform, ForestComicUiSkin.WwHeaderShell, new Color(1f, 1f, 1f, 0.95f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY), new Vector2(396f, 76f), true);

            // 右侧透明热点区：点击暂停查看【战车实时实算属性 & 本局已装超频芯片】抽屉！
            RectTransform statHitRt = ForestUiWidgets.MakeRect("BtnOpenCityStatSheet", topCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(-58f, 0f));
            Image statHitImg = statHitRt.gameObject.AddComponent<Image>();
            statHitImg.color = new Color(0f, 0f, 0f, 0f);
            statHitImg.raycastTarget = true;
            Button statBtn = statHitRt.gameObject.AddComponent<Button>();
            statBtn.targetGraphic = statHitImg;
            statBtn.onClick.AddListener(OpenCityStatSheetModal);

            // 右上微标提示可点开实时数值面板
            Image statPill = ForestUiWidgets.MakeSlicedImage("StatSheetHintPill", topCard.transform, ForestComicUiSkin.SlimDarkPill, new Color32(44, 62, 102, 232),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(54f, 20f), false);
            statPill.raycastTarget = false;
            TextMeshProUGUI statPillTxt = ForestUiWidgets.MakeText("Txt", statPill.transform, "面板", 11, new Color32(144, 236, 255, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            statPillTxt.raycastTarget = false;

            // 卡内左侧集成原画漫画红返回钮（撤离结算），解放左下角视野！
            Sprite backSp = ForestComicUiSkin.GetArt("btn_back_red", ForestComicUiSkin.BtnRed);
            RectTransform exitRt = ForestUiWidgets.MakeRect("BtnCityExit", topCard.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(48f, 46f));
            Image exitImg = exitRt.gameObject.AddComponent<Image>();
            exitImg.sprite = backSp;
            exitImg.preserveAspect = (backSp != ForestComicUiSkin.BtnRed);
            var btnExit = exitRt.gameObject.AddComponent<Button>();
            btnExit.targetGraphic = exitImg;
            btnExit.onClick.AddListener(OnCityExitButtonClicked);

            // 第一行：城区名 + 热度星级 + 据点进度
            _cdZoneTitleTxt = ForestUiWidgets.MakeText("ZoneTxt", topCard.transform, "旧城商业步行街 ★1 · 0/7据点", 13, ForestComicUiSkin.AccentGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(62f, -7f), new Vector2(-124f, 24f));
            _cdZoneTitleTxt.raycastTarget = false;

            // 第二行左：战车装甲圆角条 (194×24)
            Image armorBg = ForestUiWidgets.MakeRoundedProgressBar("ArmorBarBg", topCard.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 8f), new Vector2(194f, 24f),
                new Color32(58, 212, 102, 255), out _cdArmorFill, innerPad: 2.5f);
            armorBg.raycastTarget = false;
            _cdArmorFill.raycastTarget = false;
            _cdArmorTxt = ForestUiWidgets.MakeText("ArmorNum", armorBg.transform, "1272/1272", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _cdArmorTxt.raycastTarget = false;

            // 第二行右：货斗载重圆角条 (112×24)
            Image cargoBg = ForestUiWidgets.MakeRoundedProgressBar("CargoBarBg", topCard.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(260f, 8f), new Vector2(112f, 24f),
                new Color32(255, 168, 46, 255), out _cdCargoFill, innerPad: 2.5f);
            cargoBg.raycastTarget = false;
            _cdCargoFill.raycastTarget = false;
            _cdCargoTxt = ForestUiWidgets.MakeText("CargoNum", cargoBg.transform, "货 0/220", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _cdCargoTxt.raycastTarget = false;

            // 2e. 主卡正下方齐平的【单行动态进度条】（396×30）
            Image stripBg = ForestUiWidgets.MakeSlicedImage("CitySingleStatusStrip", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color(1f, 1f, 1f, 0.94f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 80f), new Vector2(396f, 30f), false);
            RectTransform sFillRt = ForestUiWidgets.MakeRect("Fill", stripBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
            _cdStatusStripFill = sFillRt.gameObject.AddComponent<Image>();
            _cdStatusStripFill.sprite = ForestComicUiSkin.BtnOrange;
            _cdStatusStripFill.type = Image.Type.Filled;
            _cdStatusStripFill.fillMethod = Image.FillMethod.Horizontal;
            _cdStatusStripTxt = ForestUiWidgets.MakeText("Txt", stripBg.transform, "", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, 0f));
            _cdStatusStripGo = stripBg.gameObject;
            _cdStatusStripGo.SetActive(false);

            // 2e-2. 实时状态 Buff / Debuff 图标栏（最多 5 枚，附带扇形倒计时与增益/减益边框色，零遮挡！）
            _cdBuffBarRt = ForestUiWidgets.MakeRect("CityActiveBuffBar", _cityDriveHud.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 84f), new Vector2(280f, 48f));
            for (int b = 0; b < 5; b++)
            {
                Image bBg = ForestUiWidgets.MakeSlicedImage("BuffSlot_" + b, _cdBuffBarRt, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(b * 52f, 0f), new Vector2(46f, 46f), false);
                bBg.raycastTarget = false;

                Image bIco = ForestUiWidgets.MakeIcon("Ico", bBg.transform, ForestComicUiSkin.GetArt("ico_nitro"), new Vector2(0f, 2f), new Vector2(30f, 30f));
                bIco.raycastTarget = false;

                RectTransform cdRt = ForestUiWidgets.MakeRect("CdSweep", bBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
                Image cdMask = cdRt.gameObject.AddComponent<Image>();
                cdMask.sprite = ForestComicUiSkin.WhiteSoftCircle;
                cdMask.color = new Color(0.05f, 0.08f, 0.14f, 0.56f);
                cdMask.type = Image.Type.Filled;
                cdMask.fillMethod = Image.FillMethod.Radial360;
                cdMask.fillOrigin = (int)Image.Origin360.Top;
                cdMask.fillClockwise = false;
                cdMask.fillAmount = 0f;
                cdMask.raycastTarget = false;

                TextMeshProUGUI nmTxt = ForestUiWidgets.MakeText("Name", bBg.transform, "氮气", 10, ForestComicUiSkin.AccentGold, TextAnchor.UpperCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(0f, 14f));
                nmTxt.raycastTarget = false;

                TextMeshProUGUI tmTxt = ForestUiWidgets.MakeText("Time", bBg.transform, "2.1s", 10, Color.white, TextAnchor.LowerCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(0f, 14f));
                tmTxt.raycastTarget = false;

                bBg.gameObject.SetActive(false);
                _cdBuffSlots[b] = bBg.gameObject;
                _cdBuffBgs[b] = bBg;
                _cdBuffIcons[b] = bIco;
                _cdBuffCdMasks[b] = cdMask;
                _cdBuffNameTxts[b] = nmTxt;
                _cdBuffTimeTxts[b] = tmTxt;
            }

            // 关键节点快闪横条（播报搜空完整获得清单 / 技能施放 / 击毙首领，宽 436 附自动缩字绝不截断！）
            Image ribbonBg = ForestUiWidgets.MakeSlicedImage("CityTopTacticalRibbon", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color(0.96f, 0.98f, 1f, 0.94f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 134f), new Vector2(436f, 32f), false);
            _cdTopRibbonGo = ribbonBg.gameObject;
            _cdTopRibbonRt = ribbonBg.rectTransform;
            _cdTopRibbonCg = ribbonBg.gameObject.AddComponent<CanvasGroup>();
            _cdTopRibbonCg.blocksRaycasts = false;
            _cdTopRibbonTxt = ForestUiWidgets.MakeText("Txt", ribbonBg.transform, "", 14, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14f, 0f));
            _cdTopRibbonTxt.enableWordWrapping = false;
            _cdTopRibbonTxt.enableAutoSizing = true;
            _cdTopRibbonTxt.fontSizeMin = 10.5f;
            _cdTopRibbonTxt.fontSizeMax = 14f;
            _cdTopRibbonTxt.raycastTarget = false;
            _cdTopRibbonGo.SetActive(false);

            // 2f. 右上角精致圆点小雷达（108×108，严格避让微信胶囊 _capsuleClearPad + 10px！）
            Image radarFrame = ForestUiWidgets.MakeSlicedImage("CityMiniRadar", _cityDriveHud.transform, ForestComicUiSkin.WwHeaderShell, new Color(1f, 1f, 1f, 0.92f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -(_capsuleClearPad + 10f)), new Vector2(108f, 108f), false);
            _cdRadarBoxRt = radarFrame.rectTransform;
            // 雷达微弱十字刻度线（替代杂乱底字说明，质感更像战术终端！）
            Image rLineH = ForestUiWidgets.MakeSlicedImage("GridH", _cdRadarBoxRt, null, new Color(1f, 1f, 1f, 0.09f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 1.5f), false);
            Image rLineV = ForestUiWidgets.MakeSlicedImage("GridV", _cdRadarBoxRt, null, new Color(1f, 1f, 1f, 0.09f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1.5f, 88f), false);
            rLineH.raycastTarget = false;
            rLineV.raycastTarget = false;

            Sprite dotSp = GetRadarDotSprite();
            for (int b = 0; b < 24; b++)
            {
                RectTransform dotRt = ForestUiWidgets.MakeRect("Blip_" + b, _cdRadarBoxRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
                Image dImg = dotRt.gameObject.AddComponent<Image>();
                dImg.sprite = dotSp;
                dImg.raycastTarget = false;
                dotRt.gameObject.SetActive(false);
                _cdRadarBlipPool.Add(dImg);
            }
            _cdRadarPlayerDot = ForestUiWidgets.MakeRect("PlayerDot", _cdRadarBoxRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            var pDotImg = _cdRadarPlayerDot.gameObject.AddComponent<Image>();
            pDotImg.sprite = dotSp;
            pDotImg.color = Color.white;
            pDotImg.raycastTarget = false;

            // 雷达正下方紧凑【自动巡航】切换胶囊（108×36）
            Button autoBtn = ForestUiWidgets.MakeJellyButton("BtnAutoDrive", _cityDriveHud.transform, ForestComicUiSkin.BtnBlue, "自动:关", 15,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -(_capsuleClearPad + 124f)), new Vector2(108f, 36f),
                () => { _cityArena.AutoPilot = !_cityArena.AutoPilot; }, out _cdAutoBtnLbl);
            _cdAutoBtnImg = autoBtn.GetComponent<Image>();

            // 自动开关下方紧凑【连斩徽章】（114×28）
            Image streakBg = ForestUiWidgets.MakeSlicedImage("CityKillStreakBadge", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color(1f, 0.74f, 0.25f, 0.94f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -(_capsuleClearPad + 166f)), new Vector2(114f, 28f), false);
            _cdStreakBadgeGo = streakBg.gameObject;
            _cdStreakBadgeRt = streakBg.rectTransform;
            _cdStreakBadgeTxt = ForestUiWidgets.MakeText("Txt", streakBg.transform, "连斩×6", 12, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f));
            _cdStreakBadgeGo.SetActive(false);

            // 2g. 右下角双主动战斗技能键（抬高安全区 + 内嵌深色名牌永不裁切 + 360° 扇形冷却遮罩 + 按压弹性反馈 + 长按技能说明浮卡！）
            _cdNitroBtn = BuildCityActiveSkillCircleButton(
                "BtnNitroRam", _cityDriveHud.transform,
                new Vector2(-78f, 168f + _bottomSafePad), 112f,
                ForestComicUiSkin.GetArt("ico_nitro", ForestComicUiSkin.GetArt("ico_wheel_go")),
                "氮气冲撞", "霸体前冲",
                out _cdNitroRing, out _, out _cdNitroCdMask, out _cdNitroCdNum, out _cdNitroLbl, out _cdNitroIntroTag, out _, out _cdNitroPressHint);
            _cdNitroBtn.onClick.AddListener(() =>
            {
                if (_cdNitroPressHint != null && _cdNitroPressHint.ConsumeLongPressSuppress()) return;
                _cdSkillIntroTimer = 0f;
                if (_cdNitroIntroTag != null) _cdNitroIntroTag.SetActive(false);
                _cityArena.TriggerNitroBoost();
            });
            _cdNitroPressHint.OnLongPressStart = () => ShowCitySkillTooltip(isNitro: true);
            _cdNitroPressHint.OnLongPressEnd = HideCitySkillTooltip;

            _cdLeaderSkillBtn = BuildCityActiveSkillCircleButton(
                "BtnLeaderSkill", _cityDriveHud.transform,
                new Vector2(-204f, 128f + _bottomSafePad), 100f,
                ForestComicUiSkin.GetArt("ico_skill_thermobaric"),
                "温压集束雷", "三连爆雷",
                out _cdLeaderSkillRing, out _cdLeaderSkillIco, out _cdLeaderCdMask, out _cdLeaderCdNum, out _cdLeaderSkillLbl, out _cdLeaderIntroTag, out _cdLeaderIntroTxt, out _cdLeaderPressHint);
            _cdLeaderSkillBtn.onClick.AddListener(() =>
            {
                if (_cdLeaderPressHint != null && _cdLeaderPressHint.ConsumeLongPressSuppress()) return;
                _cdSkillIntroTimer = 0f;
                if (_cdLeaderIntroTag != null) _cdLeaderIntroTag.SetActive(false);
                _cityArena.TriggerLeaderActiveSkill();
            });
            _cdLeaderPressHint.OnLongPressStart = () => ShowCitySkillTooltip(isNitro: false);
            _cdLeaderPressHint.OnLongPressEnd = HideCitySkillTooltip;

            // 长按技能按钮弹出的紧凑说明浮卡（松手自动关闭）
            Image tipBox = ForestUiWidgets.MakeSlicedImage("CitySkillTooltip", _cityDriveHud.transform, ForestComicUiSkin.WwHeaderShell, new Color(1f, 1f, 1f, 0.96f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 256f + _bottomSafePad), new Vector2(292f, 114f), false);
            tipBox.raycastTarget = false;
            _cdSkillTipGo = tipBox.gameObject;
            _cdSkillTipTitleTxt = ForestUiWidgets.MakeText("Title", tipBox.transform, "氮气冲撞 · CD 6.5s", 16, ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(-28f, 24f));
            _cdSkillTipTitleTxt.raycastTarget = false;
            _cdSkillTipDescTxt = ForestUiWidgets.MakeText("Desc", tipBox.transform, "", 13, new Color32(236, 244, 255, 255), TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -40f), new Vector2(-28f, -50f));
            _cdSkillTipDescTxt.lineSpacing = 1.24f;
            _cdSkillTipDescTxt.raycastTarget = false;
            _cdSkillTipGo.SetActive(false);

            AttachCompactAudioButton(_cityDriveHud.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-134f, -(_capsuleClearPad + 20f)), new Vector2(54f, 50f), showSubLabel: false);

            _cityDriveHud.SetActive(false);

            // 3. 结算面板（清晰区分：100% 完美撤离 vs 紧急弃车 vs 战车损毁探索失败！）
            _lootSettleModal = MakeModalMask("LootSettleModal", 0.90f, () =>
            {
                _lootSettleModal.SetActive(false);
                _cityDriveHud.SetActive(false);
                ClearCityHudOverlays();
                _mainHudLayer.SetActive(true);
                _worldTrackLayer.SetActive(true);
                _cityArena.FinishAndReturnCamp();
                ForestAudioManager.SetBgm(GameBgm.CampDay, 0.75f);
                ForestAudioManager.SetAmbience(GameAmbience.ForestCamp, 0.75f);
            });
            _lsModalBgImg = _lootSettleModal.GetComponent<Image>();
            _lsModalBgImg.color = new Color32(18, 24, 52, 236);
            _lsSunburst = ForestUiWidgets.MakeIcon("Sunburst", _lootSettleModal.transform, ForestComicUiSkin.Sunburst, new Vector2(0f, 60f), new Vector2(660f, 660f));
            Image congratsBanner = ForestUiWidgets.MakeIcon("CongratsBanner", _lootSettleModal.transform, ForestComicUiSkin.GetUiArt("ww_banner_congrats"),
                new Vector2(0f, 340f), new Vector2(420f, 140f));
            _lsCongratsBannerGo = congratsBanner.gameObject;
            if (!HasRawForestArtAsset("ww_banner_congrats"))
            {
                ForestUiWidgets.MakeText("CongratsTitle", congratsBanner.transform, "搜刮结算", 42, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero);
            }

            // 探索失败 / 紧急弃车专用猩红警示标题横幅（绝不把“战车爆炸失败”套在金色 CONGRATS 上！）
            Image failBanner = ForestUiWidgets.MakeSlicedImage("FailBanner", _lootSettleModal.transform, ForestComicUiSkin.BtnRed, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 336f), new Vector2(448f, 92f), false);
            _lsFailBannerGo = failBanner.gameObject;
            _lsFailBannerTxt = ForestUiWidgets.MakeText("FailTitle", failBanner.transform, "探索失败 · 战车损毁", 32, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero);
            _lsFailBannerGo.SetActive(false);

            _lsHeadlineTxt = ForestUiWidgets.MakeText("Headline", _lootSettleModal.transform, "完美撤离 · 100% 满载入库", 22, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 224f), new Vector2(620f, 44f));

            for (int i = 0; i < 6; i++)
            {
                int col = i % 3;
                int row = i / 3;
                Vector2 pos = new Vector2(-150f + col * 150f, 88f - row * 134f);
                Image box = ForestUiWidgets.MakeSlicedImage("LootCard_" + i, _lootSettleModal.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(128f, 118f), false);
                _lsCards[i] = box.gameObject;
                _lsCardIcons[i] = ForestUiWidgets.MakeIcon("Ico", box.transform, ForestComicUiSkin.ResIcon(SurvRes.Scrap), new Vector2(0f, 14f), new Vector2(60f, 60f));
                _lsCardTxts[i] = ForestUiWidgets.MakeText("Cnt", box.transform, "+12", 15, Color.white, TextAnchor.LowerCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(-6f, -6f), outline: true);
            }

            _lsSubHintTxt = ForestUiWidgets.MakeText("Hint", _lootSettleModal.transform, "点击空白区域满载回营", 18, ForestComicUiSkin.InkHeaderLight, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 138f), new Vector2(600f, 64f));
            _lsSubHintTxt.lineSpacing = 1.25f;
            _lootSettleModal.SetActive(false);

            // 3b. 中途未到撤离口点击返回钮时的防误触确认弹窗
            BuildCityAbandonConfirmModal();

            // 4. 局内【战地超频改装 · 三选一】肉鸽芯片选择弹窗（与营地养成/战车车库联动！）
            BuildCityOverclockModal();

            // 5. 局内【战车实时数值面板 & 已装超频芯片】详情抽屉（点击左上战况卡查看！）
            BuildCityStatSheetModal();
        }

        Button BuildCityActiveSkillCircleButton(
            string name, Transform parent, Vector2 anchoredPos, float diameter, Sprite iconSp, string labelText, string introHint,
            out Image ringImg, out Image icoImg, out Image cdMaskImg, out TextMeshProUGUI cdNumTxt,
            out TextMeshProUGUI pillLbl, out GameObject introTagGo, out TextMeshProUGUI introTagTxt, out CitySkillLongPressHint pressHint)
        {
            RectTransform rt = ForestUiWidgets.MakeRect(name, parent,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, new Vector2(diameter, diameter));
            ringImg = rt.gameObject.AddComponent<Image>();
            ringImg.sprite = ForestComicUiSkin.CircleActionRing;
            ringImg.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = ringImg;
            ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: true);
            pressHint = rt.gameObject.AddComponent<CitySkillLongPressHint>();

            icoImg = ForestUiWidgets.MakeIcon("Ico", rt, iconSp, new Vector2(0f, 5f), new Vector2(diameter * 0.56f, diameter * 0.56f));
            icoImg.raycastTarget = false;

            // 360° 扇形冷却旋转遮罩 + 中央醒目秒数
            RectTransform cdRt = ForestUiWidgets.MakeRect("CdRadialMask", rt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(diameter * 0.84f, diameter * 0.84f));
            cdMaskImg = cdRt.gameObject.AddComponent<Image>();
            cdMaskImg.sprite = ForestComicUiSkin.WhiteSoftCircle;
            cdMaskImg.color = new Color(0.05f, 0.08f, 0.14f, 0.72f);
            cdMaskImg.type = Image.Type.Filled;
            cdMaskImg.fillMethod = Image.FillMethod.Radial360;
            cdMaskImg.fillOrigin = (int)Image.Origin360.Top;
            cdMaskImg.fillClockwise = false;
            cdMaskImg.fillAmount = 0f;
            cdMaskImg.raycastTarget = false;

            cdNumTxt = ForestUiWidgets.MakeText("CdNum", rt, "", 28, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), Vector2.zero);
            cdNumTxt.raycastTarget = false;

            // 内嵌底边深色名牌胶囊（完全位于圆钮下缘内侧安全区，绝不截断底字！）
            Image lblPill = ForestUiWidgets.MakeSlicedImage("LblPill", rt, ForestComicUiSkin.SlimDarkPill, new Color32(18, 24, 40, 238),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(diameter + 14f, 26f), false);
            lblPill.raycastTarget = false;
            pillLbl = ForestUiWidgets.MakeText("Lbl", lblPill.transform, labelText, 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, 0f));
            pillLbl.enableWordWrapping = false;
            pillLbl.raycastTarget = false;

            // 开局 4.5s 轻巧引导微标（让首次进城玩家 1 秒看懂两个键干嘛用，随后自动淡隐）
            Image introPill = ForestUiWidgets.MakeSlicedImage("IntroTag", rt, ForestComicUiSkin.SlimDarkPill, new Color32(42, 68, 114, 235),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(92f, 22f), false);
            introPill.raycastTarget = false;
            introTagTxt = ForestUiWidgets.MakeText("Txt", introPill.transform, introHint, 11, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f));
            introTagTxt.raycastTarget = false;
            introTagGo = introPill.gameObject;

            return btn;
        }

        void ShowCitySkillTooltip(bool isNitro)
        {
            if (_cdSkillTipGo == null || _cityArena == null) return;
            var st = _cityArena.Stats;
            if (isNitro)
            {
                _cdSkillTipTitleTxt.text = $"氮气冲撞 · 冷却 {st.NitroCooldownMax:0.0}s";
                _cdSkillTipDescTxt.text = $"立即霸体无敌并强力前冲 2.2 秒，撞击伤害翻倍至 {Mathf.RoundToInt(st.RamDamage * 2.15f)}，可直接撞碎高等级路障！";
            }
            else
            {
                var sk = _sim.SelectedLeaderSkill;
                _cdSkillTipTitleTxt.text = $"{ForestSurvivalSim.GetLeaderSkillName(sk)} · 冷却 {st.LeaderSkillCooldownMax:0.0}s";
                _cdSkillTipDescTxt.text = $"{ForestSurvivalSim.GetLeaderSkillShortDesc(sk)}（当前车长威力系数 {Mathf.RoundToInt(st.LeaderSkillPowerScale * 100)}%）";
            }
            _cdSkillTipGo.transform.SetAsLastSibling();
            _cdSkillTipGo.SetActive(true);
        }

        void HideCitySkillTooltip()
        {
            if (_cdSkillTipGo != null) _cdSkillTipGo.SetActive(false);
        }

        void BuildCityStatSheetModal()
        {
            _cityStatSheetModal = MakeModalMask("CityStatSheetModal", 0.80f, CloseCityStatSheetModal);
            Image panel = ForestUiWidgets.MakeSlicedImage("Panel", _cityStatSheetModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(648f, 846f), false);

            ForestUiWidgets.MakeText("Title", panel.transform, "战车实时战斗面板", 26, ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(-110f, 34f));
            ForestUiWidgets.MakeText("Sub", panel.transform, "单一数值真源实算 · 独立折算减伤封顶75% / 攻速3x溢出自动转增伤", 13, ForestComicUiSkin.InkHeaderLight, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -52f), new Vector2(-100f, 22f));

            ForestUiWidgets.MakeJellyButton("BtnClose", panel.transform, ForestComicUiSkin.BtnRed, "×", 25,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(46f, 46f), CloseCityStatSheetModal, out _);

            Image sheet = ForestUiWidgets.MakeSlicedImage("Inner", panel.transform, ForestComicUiSkin.WwLightSheet, new Color32(20, 29, 52, 245),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(-24f, -104f), false);

            // 1. 2x3 实时实算核心属性网格
            string[] statTitles = { "主炮实算秒伤", "耐久与总减伤", "冲撞与极速", "暴击与毒雾抗性", "搜刮与货斗", "主动技与信标" };
            for (int i = 0; i < 6; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float cx = -152f + col * 304f;
                float cy = 282f - row * 94f;
                Image cell = ForestUiWidgets.MakeSlicedImage("StatCell_" + i, sheet.transform, ForestComicUiSkin.DarkPill, new Color32(30, 42, 70, 238),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cx, cy), new Vector2(290f, 84f), false);
                ForestUiWidgets.MakeText("Lbl", cell.transform, statTitles[i], 12, new Color32(158, 198, 246, 255), TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -7f), new Vector2(-24f, 18f));
                _csStatVals[i] = ForestUiWidgets.MakeText("Val", cell.transform, "--", 19, ForestComicUiSkin.AccentGold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(-24f, 26f));
                _csStatSubs[i] = ForestUiWidgets.MakeText("Sub", cell.transform, "--", 11, new Color32(214, 228, 248, 255), TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(14f, 7f), new Vector2(-24f, 18f));
            }

            // 2. 当前实装挂载 & 副驾联动条
            Image loadBox = ForestUiWidgets.MakeSlicedImage("LoadoutBox", sheet.transform, ForestComicUiSkin.DarkPill, new Color32(26, 38, 62, 238),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(594f, 82f), false);
            _csLoadoutTxt = ForestUiWidgets.MakeText("LoadoutTxt", loadBox.transform, "", 13, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -10f));
            _csLoadoutTxt.lineSpacing = 1.28f;

            // 3. 本局已装超频芯片区 (3x3 格)
            ForestUiWidgets.MakeText("ChipHeader", sheet.transform, "本局已装配 · 战地超频芯片（空投舱 / 首领掉落 3 选 1）", 14, new Color32(138, 236, 255, 255), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, -72f), new Vector2(-36f, 24f));

            for (int c = 0; c < 9; c++)
            {
                int col = c % 3;
                int row = c / 3;
                float cx = -196f + col * 196f;
                float cy = -124f - row * 68f;
                Image slot = ForestUiWidgets.MakeSlicedImage("ChipSlot_" + c, sheet.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cx, cy), new Vector2(186f, 60f), false);
                _csChipIcons[c] = ForestUiWidgets.MakeIcon("Ico", slot.transform, ForestComicUiSkin.GetArt("orb_tesla_storm"), new Vector2(-64f, 0f), new Vector2(40f, 40f));
                _csChipNames[c] = ForestUiWidgets.MakeText("Nm", slot.transform, "双联磁暴", 13, Color.white, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(54f, -8f), new Vector2(-60f, 20f));
                _csChipLvs[c] = ForestUiWidgets.MakeText("Lv", slot.transform, "Lv.1/3", 12, ForestComicUiSkin.AccentGold, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(54f, 8f), new Vector2(-60f, 18f));
                slot.gameObject.SetActive(false);
                _csChipSlots[c] = slot.gameObject;
            }

            _csChipEmptyTxt = ForestUiWidgets.MakeText("ChipEmpty", sheet.transform, "本局暂未拾取超频芯片 — 驶过青色【超频空投舱】或击毙城区首领即可 3 选 1！", 14, new Color32(182, 204, 236, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -158f), new Vector2(560f, 52f));

            _csChipPoolHintTxt = ForestUiWidgets.MakeText("PoolHint", sheet.transform, "", 12, new Color32(255, 214, 118, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(-30f, 24f));

            ForestUiWidgets.MakeJellyButton("BtnResume", sheet.transform, ForestComicUiSkin.BtnGreen, "继续作战", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(228f, 48f), CloseCityStatSheetModal, out _);

            _cityStatSheetModal.SetActive(false);
        }

        public void OpenCityStatSheetModal()
        {
            if (_cityArena == null || !_cityArena.IsRunning || _cityArena.IsSettling || _cityArena.IsPausedForOverclock || _cityStatSheetModal == null) return;
            _cityTouchZone?.ResetJoystick();
            HideCitySkillTooltip();
            ClearFloatingPopupsAndBannerForModal();
            _cityArena.IsPausedForStats = true;

            var st = _cityArena.Stats;
            _csStatVals[0].text = $"{Mathf.RoundToInt(st.EstimatedTurretDps)} / 秒";
            _csStatSubs[0].text = st.OverflowFireRateToDmgBonus > 0.01f
                ? $"射速 {st.TurretFireRateMul:0.00}x (溢出+{Mathf.RoundToInt(st.OverflowFireRateToDmgBonus * 100)}%伤)"
                : $"射速 {st.TurretFireRateMul:0.00}x · 单发 {Mathf.RoundToInt(st.TurretDamageMul * 100)}%";

            _csStatVals[1].text = $"{Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(st.MaxHp)}";
            _csStatSubs[1].text = $"总减伤 {Mathf.RoundToInt(st.EffectiveTotalReducePct)}% (独立折算封顶75%)";

            _csStatVals[2].text = $"{Mathf.RoundToInt(st.RamDamage)} 撞伤";
            _csStatSubs[2].text = $"破障 Lv.{st.BreakableBarricadeTier} · 极速 {st.MoveSpeed:0.0}";

            _csStatVals[3].text = $"暴击 {Mathf.RoundToInt(st.CritChance * 100)}% ({st.CritDamageMul:0.00}x)";
            _csStatSubs[3].text = $"毒雾抗性 {st.HazardResistPct}% · {(st.OilSlipImmune ? "防滑胎生效" : "未装防滑胎")}";

            _csStatVals[4].text = $"搜刮 {st.ScavengeSpeedMul:0.00}x";
            _csStatSubs[4].text = $"货斗 {_cityArena.CurrentCargo}/{st.MaxCargo} · 尾箱暴击 {Mathf.RoundToInt(st.VaultDoubleChance * 100)}%";

            _csStatVals[5].text = $"氮气 {st.NitroCooldownMax:0.0}s · 绝技 {st.LeaderSkillCooldownMax:0.0}s";
            _csStatSubs[5].text = $"信标威力 {Mathf.RoundToInt(st.BeaconPowerMul * 100)}% · 时长 {st.BeaconDurationMul:0.00}x";

            string turretStr = $"{ForestSurvivalSim.GetTurretName(_sim.EquippedTurret)} Lv.{Mathf.Max(1, _sim.TruckTurretLvs[(int)_sim.EquippedTurret])}";
            string sideStr = _sim.EquippedSideWeapon == TruckSideWeaponType.None
                ? "未装配(车库解锁)"
                : $"{ForestSurvivalSim.GetSideWeaponName(_sim.EquippedSideWeapon)} Lv.{_sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon]}";
            string mineStr = (_sim.EquippedRearGadget == TruckRearGadgetType.ProximityMine && _sim.TruckRearMineLv > 0)
                ? $"感应阔剑雷 Lv.{_sim.TruckRearMineLv}" : "未装配";
            HeroSpec co = _sim.GetActiveCoDriverHero();
            string coStr = co != null
                ? $"{co.name} [{ForestSurvivalSim.GetFactionCoDriverTitle(co.faction)}] (被动 {st.CoDriverPassiveMul:0.00}x)"
                : "未指派副驾";
            _csLoadoutTxt.text = $"车载武装：{turretStr}  |  侧舷：{sideStr}  |  尾装：{mineStr}\n随车副驾：{coStr}";

            int shown = 0;
            for (int i = 0; i < CityRunModifierContext.AllPerks.Length && shown < _csChipSlots.Length; i++)
            {
                CityOverclockPerkId pid = (CityOverclockPerkId)i;
                int lv = _cityArena.RunMods.GetPerkLevel(pid);
                if (lv <= 0) continue;
                CityOverclockPerkDef def = CityRunModifierContext.GetDynamicDef(pid, _sim);
                _csChipSlots[shown].SetActive(true);
                _csChipIcons[shown].sprite = ForestComicUiSkin.GetArt(def.iconKey, ForestComicUiSkin.GetArt("orb_tesla_storm"));
                _csChipNames[shown].text = def.title;
                _csChipLvs[shown].text = $"Lv.{lv}/3";
                shown++;
            }
            for (int i = shown; i < _csChipSlots.Length; i++) _csChipSlots[i].SetActive(false);
            _csChipEmptyTxt.gameObject.SetActive(shown == 0);

            int lockedCnt = CityRunModifierContext.CountLockedEquipmentPerks(_sim);
            _csChipPoolHintTxt.text = lockedCnt > 0
                ? $"提示：在车库研发并装备侧舷武器 / 感应地雷，可额外解锁 {lockedCnt} 种专属局内超频芯片流派！"
                : "★ 全车改装挂点已齐备，全部 12 种战地超频芯片流派已进入本局随机池！";

            _cityStatSheetModal.transform.SetAsLastSibling();
            _cityStatSheetModal.SetActive(true);
        }

        public void CloseCityStatSheetModal()
        {
            if (_cityStatSheetModal != null) _cityStatSheetModal.SetActive(false);
            if (_cityArena != null) _cityArena.IsPausedForStats = false;
        }

        void BuildCityAbandonConfirmModal()
        {
            _cityAbandonConfirmModal = MakeModalMask("CityAbandonConfirmModal", 0.78f, () =>
            {
                if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
            });
            Image panel = ForestUiWidgets.MakeSlicedImage("Panel", _cityAbandonConfirmModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 344f), false);

            ForestUiWidgets.MakeText("Title", panel.transform, "确认放弃本次探索？", 26, new Color32(255, 118, 96, 255), TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(-32f, 40f));

            TextMeshProUGUI body = ForestUiWidgets.MakeText("Body", panel.transform,
                "当前尚未驶入【绿色安全撤离高速口】！\n强行弃车返营将遗失 100% 稀有蓝图/芯片，\n且仅能抢救带回 25% 基础散料！", 18,
                new Color32(236, 242, 255, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(-48f, 130f));
            body.lineSpacing = 1.32f;

            ForestUiWidgets.MakeJellyButton("BtnStay", panel.transform, ForestComicUiSkin.BtnGreen, "继续搜刮", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-128f, 28f), new Vector2(216f, 62f),
                () => { if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false); }, out _);

            ForestUiWidgets.MakeJellyButton("BtnConfirmAbandon", panel.transform, ForestComicUiSkin.BtnRed, "确认放弃", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(128f, 28f), new Vector2(216f, 62f),
                () =>
                {
                    if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
                    _cityArena?.TriggerManualSettlement();
                }, out _);

            _cityAbandonConfirmModal.SetActive(false);
        }

        void OnCityExitButtonClicked()
        {
            if (_cityArena == null || !_cityArena.IsRunning || _cityArena.IsSettling || _cityArena.IsWreckingCinematic) return;
            if (_cityArena.IsNearExtractionGate())
            {
                _cityArena.TriggerManualSettlement();
                return;
            }
            if (_cityAbandonConfirmModal != null)
            {
                _cityTouchZone?.ResetJoystick();
                ClearFloatingPopupsAndBannerForModal();
                _cityAbandonConfirmModal.transform.SetAsLastSibling();
                _cityAbandonConfirmModal.SetActive(true);
            }
            else
            {
                _cityArena.TriggerManualSettlement();
            }
        }

        void ClearFloatingPopupsAndBannerForModal()
        {
            for (int i = _dmgPopups.Count - 1; i >= 0; i--)
                if (_dmgPopups[i].rt != null) SafeDestroy(_dmgPopups[i].rt.gameObject);
            _dmgPopups.Clear();
            for (int i = _cityLootPops.Count - 1; i >= 0; i--)
                if (_cityLootPops[i].rt != null) SafeDestroy(_cityLootPops[i].rt.gameObject);
            _cityLootPops.Clear();
            for (int i = _worldToasts.Count - 1; i >= 0; i--)
                if (_worldToasts[i].rt != null) SafeDestroy(_worldToasts[i].rt.gameObject);
            _worldToasts.Clear();
        }

        void BuildCityOverclockModal()
        {
            _cityOverclockModal = MakeModalMask("CityOverclockModal", 0.84f, null);
            _cityOverclockModal.GetComponent<Image>().color = new Color32(10, 16, 34, 218);

            Image panel = ForestUiWidgets.MakeSlicedImage("Panel", _cityOverclockModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(664f, 842f), false);
            Image inner = ForestUiWidgets.MakeSlicedImage("Inner", panel.transform, ForestComicUiSkin.WwLightSheet, new Color32(20, 29, 52, 245),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(-24f, -108f), false);

            ForestUiWidgets.MakeText("Title", panel.transform, "战地超频改装 · 三选一", 28, ForestComicUiSkin.AccentGold, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-24f, 38f));
            ForestUiWidgets.MakeText("Sub", panel.transform, "择一战地芯片立刻装车生效（本局可叠加至 Lv.3）", 14, ForestComicUiSkin.InkHeaderLight, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(-24f, 24f));

            _coPerkCountTxt = ForestUiWidgets.MakeText("PerkCnt", inner.transform, "本局已装超频芯片：0 枚", 14, new Color32(138, 232, 255, 255), TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-20f, 24f));

            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                float cy = 204f - i * 204f;
                Image cardBg = ForestUiWidgets.MakeSlicedImage("OverclockCard_" + i, inner.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, cy), new Vector2(604f, 186f), true);
                Button btn = cardBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardBg;
                btn.onClick.AddListener(() => OnOverclockCardClicked(slotIdx));

                Image icoPlate = ForestUiWidgets.MakeSlicedImage("IconPlate", cardBg.transform, ForestComicUiSkin.DarkPill, new Color(1f, 1f, 1f, 0.92f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(114f, 114f), false);
                Image ico = ForestUiWidgets.MakeIcon("Ico", icoPlate.transform, ForestComicUiSkin.GetArt("orb_tesla_storm"), Vector2.zero, new Vector2(88f, 88f));
                ico.raycastTarget = false;

                TextMeshProUGUI titleTxt = ForestUiWidgets.MakeText("Title", cardBg.transform, "双联磁暴线圈", 22, Color.white, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(148f, -18f), new Vector2(-276f, 32f));
                titleTxt.raycastTarget = false;

                Image tagPill = ForestUiWidgets.MakeSlicedImage("TagPill", cardBg.transform, ForestComicUiSkin.SlimDarkPill, new Color(1f, 1f, 1f, 0.90f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(148f, -54f), new Vector2(120f, 26f), false);
                TextMeshProUGUI tagTxt = ForestUiWidgets.MakeText("TagTxt", tagPill.transform, "雷电连锁", 13, new Color32(122, 238, 255, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                tagTxt.raycastTarget = false;

                Image lvPill = ForestUiWidgets.MakeSlicedImage("LvPill", cardBg.transform, ForestComicUiSkin.SlimDarkPill, new Color(1f, 1f, 1f, 0.94f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(116f, 30f), false);
                TextMeshProUGUI lvTxt = ForestUiWidgets.MakeText("LvTxt", lvPill.transform, "NEW→Lv.1", 14, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                lvTxt.raycastTarget = false;

                TextMeshProUGUI descTxt = ForestUiWidgets.MakeText("Desc", cardBg.transform, "...", 16, new Color32(236, 244, 255, 255), TextAnchor.UpperLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(148f, -88f), new Vector2(-168f, -104f));
                descTxt.lineSpacing = 1.22f;
                descTxt.raycastTarget = false;

                Image ctaPill = ForestUiWidgets.MakeSlicedImage("CtaPill", cardBg.transform, ForestComicUiSkin.BtnOrange, Color.white,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 14f), new Vector2(118f, 34f), false);
                TextMeshProUGUI ctaTxt = ForestUiWidgets.MakeText("CtaTxt", ctaPill.transform, "装车超频 ▶", 14, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                ctaTxt.raycastTarget = false;

                _coCardBtns[i] = btn;
                _coCardBgs[i] = cardBg;
                _coCardIcons[i] = ico;
                _coCardTitles[i] = titleTxt;
                _coCardTags[i] = tagTxt;
                _coCardLvBadges[i] = lvTxt;
                _coCardDescs[i] = descTxt;
            }

            ForestUiWidgets.MakeText("AutoHint", inner.transform, "自动搜撤模式下约 2.8 秒后将自动择优装车", 13, new Color32(168, 188, 224, 255), TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-24f, 22f));

            _cityOverclockModal.SetActive(false);
        }

        void BuildCityNavPointer(Transform parent, string name, Color32 accent, string label,
            out RectTransform rootRt, out RectTransform arrowRt, out TextMeshProUGUI distTxt, out Image bgImg)
        {
            Image bg = ForestUiWidgets.MakeSlicedImage(name, parent, ForestComicUiSkin.DarkPill, new Color(0.95f, 0.98f, 1f, 0.88f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 30f), false);
            rootRt = bg.rectTransform;
            bgImg = bg;

            RectTransform aRt = ForestUiWidgets.MakeRect("Arrow", bg.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(20f, 20f));
            var aImg = aRt.gameObject.AddComponent<Image>();
            aImg.sprite = GetNavChevronSprite();
            aImg.color = accent;
            aImg.raycastTarget = false;
            arrowRt = aRt;

            distTxt = ForestUiWidgets.MakeText("Txt", bg.transform, label, 12, accent, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(-32f, 0f));
            distTxt.raycastTarget = false;
            rootRt.gameObject.SetActive(false);
        }

        static Sprite GetNavChevronSprite()
        {
            if (_navChevronSprite != null) return _navChevronSprite;
            int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    // 朝右尖角箭头 (+X 方向，方便用 atan2(dy, dx) 直接旋转对齐目标！)
                    float nx = (x + 0.5f) / s;
                    float ny = Mathf.Abs((y + 0.5f) / s - 0.5f) * 2f;
                    float edge = 1f - nx;
                    bool inside = nx >= 0.14f && ny <= edge * 0.92f && (nx >= 0.36f || ny >= (0.36f - nx) * 1.1f);
                    bool outline = !inside && nx >= 0.08f && ny <= edge * 1.05f && (nx >= 0.28f || ny >= (0.28f - nx) * 1.1f);
                    px[y * s + x] = inside ? new Color32(255, 255, 255, 255)
                                  : (outline ? new Color32(18, 22, 34, 240) : new Color32(0, 0, 0, 0));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _navChevronSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return _navChevronSprite;
        }

        static Sprite GetRadarDotSprite()
        {
            if (_radarCircleDotSprite != null) return _radarCircleDotSprite;
            int s = 24;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                    float a = Mathf.Clamp01((1.0f - d) * 3.5f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _radarCircleDotSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 24f, 0, SpriteMeshType.FullRect);
            return _radarCircleDotSprite;
        }

        public void OpenCityDistrictSelector()
        {
            CloseAllModals();
            if (!_sim.CanLaunchCityRun)
            {
                string tid = !_sim.TruckRepaired ? "relic_truck" : "relic_road_gate";
                JumpToNodeById(tid);
                return;
            }

            HeroSpec co = _sim.GetActiveCoDriverHero();
            _csTopPowerSummaryTxt.text =
                $"战车评分 {_sim.WarTruckTotalPowerScore} · 破障铲 Lv.{_sim.TruckBreakableBarricadeTier} · 车长毒抗 {_sim.LeaderHazardResistPct}%\n" +
                $"随车副驾：{(co != null ? $"{co.name} ({ForestSurvivalSim.GetFactionCoDriverTitle(co.faction)})" : "未指派")} · 战术芯片 {_sim.Get(SurvRes.MutantChip)}";

            for (int i = 0; i < 5; i++)
            {
                CitySiteDef s = _sim.CitySites[i];
                bool zoneUnlocked = _sim.IsCityZoneUnlocked(i);
                bool shelterOk = _sim.ShelterLevel >= s.requireShelterLv;
                bool canLaunch = zoneUnlocked && shelterOk;

                bool gearWarn = (_sim.TruckBreakableBarricadeTier < s.reqRamLv) || (_sim.LeaderHazardResistPct < s.reqHazardResistPct);
                _csZoneReqTxts[i].color = gearWarn ? new Color32(214, 92, 42, 255) : (Color)ForestComicUiSkin.AccentGreen;

                if (!zoneUnlocked)
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGrey;
                    _csSiteBtnLbls[i].text = $"通关Zone{i}开";
                }
                else if (!shelterOk)
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGrey;
                    _csSiteBtnLbls[i].text = $"需议事厅Lv.{s.requireShelterLv}";
                }
                else
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnOrange;
                    _csSiteBtnLbls[i].text = $"发车(粮×{s.rationCost})";
                }
            }
            _citySelectModal.SetActive(true);
        }

        public void LaunchCityRunForSite(int siteIdx)
        {
            int idx = Mathf.Clamp(siteIdx, 0, _sim.CitySites.Length - 1);
            CitySiteDef s = _sim.CitySites[idx];
            if (!_sim.IsCityZoneUnlocked(idx))
            {
                SpawnScreenCenterBanner($"请先在【Zone {idx} · {_sim.CitySites[idx - 1].name}】成功搜刮撤离以解锁本城区！");
                return;
            }
            if (_sim.ShelterLevel < s.requireShelterLv)
            {
                SpawnScreenCenterBanner($"需【避难所议事厅】升至 Lv.{s.requireShelterLv} 才可进入该高危区");
                return;
            }
            if (_sim.Get(SurvRes.Ration) >= s.rationCost)
                _sim.Add(SurvRes.Ration, -s.rationCost);

            if ((_world != null && _world.Arena != null && _world.Arena.IsBattleActive)
                || (_waveCombatHud != null && _waveCombatHud.activeSelf)
                || (_arenaResultModal != null && _arenaResultModal.activeSelf))
            {
                ExitArenaAndCloseResult();
            }

            CloseAllModals();
            if (_comicDialogOverlay != null) _comicDialogOverlay.SetActive(false);
            _dialogQueue.Clear();
            _mainHudLayer.SetActive(false);
            _worldTrackLayer.SetActive(false);
            _cityDriveHud.SetActive(true);
            _cityTouchZone?.ResetJoystick();
            ClearCityHudOverlays();

            // 同步本局车长主动绝技图标、短名与开局 4.5s 轻提示标签
            _cdLeaderSkillIco.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderSkillIconKey(_sim.SelectedLeaderSkill));
            _cdLeaderSkillLbl.text = GetLeaderSkillBtnShortName(_sim.SelectedLeaderSkill);
            _cdSkillIntroTimer = 4.5f;
            if (_cdNitroIntroTag != null) _cdNitroIntroTag.SetActive(true);
            if (_cdLeaderIntroTag != null)
            {
                _cdLeaderIntroTag.SetActive(true);
                if (_cdLeaderIntroTxt != null)
                    _cdLeaderIntroTxt.text = _sim.SelectedLeaderSkill == LeaderActiveSkillId.ThermobaricGrenade ? "三连爆雷"
                        : (_sim.SelectedLeaderSkill == LeaderActiveSkillId.NanoRepairWrench ? "瞬回护盾" : "射速超载");
            }
            HideCitySkillTooltip();
            if (_cityStatSheetModal != null) _cityStatSheetModal.SetActive(false);

            ForestAudioManager.SetBgm(GameBgm.CityScavenge, 0.70f);
            ForestAudioManager.SetAmbience(GameAmbience.TruckEngine, 0.60f);
            ForestAudioManager.Play(GameSfx.TruckNitro, 0.72f, 0.04f, 0.15f);
            _cityArena.StartRun(s);
        }

        static string GetLeaderSkillBtnShortName(LeaderActiveSkillId id)
        {
            switch (id)
            {
                case LeaderActiveSkillId.ThermobaricGrenade: return "温压集束雷";
                case LeaderActiveSkillId.NanoRepairWrench: return "纳米快修";
                default: return "全弹超载";
            }
        }

        void ClearCityHudOverlays()
        {
            for (int i = _cityLootPops.Count - 1; i >= 0; i--)
                if (_cityLootPops[i].rt != null) SafeDestroy(_cityLootPops[i].rt.gameObject);
            _cityLootPops.Clear();
            _cdTopRibbonTimer = 0f;
            _cdSkillIntroTimer = 0f;
            if (_cdTopRibbonGo != null) _cdTopRibbonGo.SetActive(false);
            if (_cdStatusStripGo != null) _cdStatusStripGo.SetActive(false);
            if (_cdStreakBadgeGo != null) _cdStreakBadgeGo.SetActive(false);
            if (_cdNavSingleRt != null) _cdNavSingleRt.gameObject.SetActive(false);
            if (_cityOverclockModal != null) _cityOverclockModal.SetActive(false);
            if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
            if (_cityStatSheetModal != null) _cityStatSheetModal.SetActive(false);
            if (_cdSkillTipGo != null) _cdSkillTipGo.SetActive(false);
            if (_cdNitroIntroTag != null) _cdNitroIntroTag.SetActive(false);
            if (_cdLeaderIntroTag != null) _cdLeaderIntroTag.SetActive(false);
            for (int i = 0; i < _cdBuffSlots.Length; i++)
                if (_cdBuffSlots[i] != null) _cdBuffSlots[i].SetActive(false);
            for (int i = 0; i < _cityPoiWorldTags.Count; i++)
                if (_cityPoiWorldTags[i] != null) _cityPoiWorldTags[i].gameObject.SetActive(false);
            for (int i = 0; i < _cityPodWorldTags.Count; i++)
                if (_cityPodWorldTags[i] != null) _cityPodWorldTags[i].gameObject.SetActive(false);
            _lastObservedKillStreak = 0;
            _streakPopTimer = 0f;
        }

        void EnqueueCityLootFeed(SurvRes res, int amount)
        {
            if (amount <= 0 || _cityDriveHud == null || _cityArena == null) return;
            if (_cityLootPops.Count >= 5) return;

            // 无黑底清爽小巧图标+数字直接从货斗上方轻盈飘起（0 深色胶囊条，彻底告别顶栏堆叠！）
            Vector2 cp = WorldToCanvas(_cityArena.TruckWorldPos + new Vector2(UnityEngine.Random.Range(-0.35f, 0.35f), 0.72f));
            RectTransform rt = ForestUiWidgets.MakeRect("LootMicroPop", _cityDriveHud.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), cp, new Vector2(96f, 26f));
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;

            Image ico = ForestUiWidgets.MakeIcon("Ico", rt, GetEconResIcon(res), new Vector2(-24f, 0f), new Vector2(22f, 22f));
            ico.raycastTarget = false;
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Val", rt, $"+{amount}", 15, new Color32(255, 232, 92, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(-36f, 0f), outline: true);
            txt.raycastTarget = false;

            _cityLootPops.Add(new CityLootPopItem { rt = rt, cg = cg, startPos = cp, age = 0f });
            ForestAudioManager.PlayCombo(GameSfx.CityLootFly, 0.72f, 0.045f, 7, 0.90f, 0.06f);
        }

        void ShowCityTopRibbon(string msg)
        {
            if (string.IsNullOrEmpty(msg) || _cdTopRibbonGo == null) return;
            // 仅过滤琐碎路障撞碎提示；保留搜空物资完整清单、主动技能释放、信标激活与击毙首领等核心即时正反馈！
            if (msg.Contains("前置破障铲")) return;
            _cdTopRibbonTxt.text = msg;
            _cdTopRibbonTimer = msg.Contains("搜空") ? 3.10f : 2.15f;
            _cdTopRibbonCg.alpha = 1f;
            _cdTopRibbonRt.localScale = new Vector3(1.03f, 1.03f, 1f);
            _cdTopRibbonGo.SetActive(true);
        }

        void ShowCityOverclockModal(CityOverclockPerkId[] choices)
        {
            if (choices == null || choices.Length < 3 || _cityOverclockModal == null) return;
            _cityTouchZone?.ResetJoystick();
            HideCitySkillTooltip();
            if (_cityStatSheetModal != null) _cityStatSheetModal.SetActive(false);
            if (_cityArena != null) _cityArena.IsPausedForStats = false;

            int locked = CityRunModifierContext.CountLockedEquipmentPerks(_sim);
            _coPerkCountTxt.text = locked > 0
                ? $"已装芯片：{_cityArena.RunMods.totalPicks} 枚 · 按当前实装配件精准抽取（车库改装可解锁更多流派）"
                : $"已装芯片：{_cityArena.RunMods.totalPicks} 枚 · 全改装流派已就绪，选中即刻生效";

            for (int i = 0; i < 3; i++)
            {
                CityOverclockPerkDef def = CityRunModifierContext.GetDynamicDef(choices[i], _sim);
                int curLv = _cityArena.RunMods.GetPerkLevel(choices[i]);
                _coCardBgs[i].sprite = ForestComicUiSkin.GetClippedCard(def.rarity);
                _coCardIcons[i].sprite = ForestComicUiSkin.GetArt(def.iconKey, ForestComicUiSkin.GetArt("orb_tesla_storm"));
                _coCardTitles[i].text = def.title;
                _coCardTags[i].text = def.tag;
                _coCardLvBadges[i].text = curLv == 0 ? "NEW → Lv.1" : $"Lv.{curLv} → Lv.{Mathf.Min(3, curLv + 1)}";
                _coCardLvBadges[i].color = curLv == 0 ? (Color)ForestComicUiSkin.AccentGold : new Color32(118, 255, 168, 255);
                _coCardDescs[i].text = def.desc;
            }
            ClearFloatingPopupsAndBannerForModal();
            _cityOverclockModal.transform.SetAsLastSibling();
            _cityOverclockModal.SetActive(true);
        }

        void OnOverclockCardClicked(int choiceIdx)
        {
            if (_cityArena == null || !_cityArena.IsPausedForOverclock) return;
            ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.88f, 0.04f, 0.08f);
            _cityArena.ApplyOverclockChoice(choiceIdx);
            if (_cityOverclockModal != null) _cityOverclockModal.SetActive(false);
        }

        void TickCityHudOverlays(float dt)
        {
            float topY = -(_topSafePad + 14f);
            bool hasStrip = _cdStatusStripGo != null && _cdStatusStripGo.activeSelf;
            bool hasBuffs = _activeBuffBuf.Count > 0;

            // 动态无重叠纵向排布：战况主卡 -> [单行进度条] -> [Buff/Debuff 图标栏] -> [轻量化战报横条]
            float nextY = hasStrip ? (topY - 116f) : (topY - 82f);
            if (_cdBuffBarRt != null)
            {
                _cdBuffBarRt.anchoredPosition = new Vector2(14f, nextY);
                if (hasBuffs) nextY -= 52f;
            }

            // 1. 轻量化关键事件条自动对齐下方并平滑消散
            if (_cdTopRibbonGo != null && _cdTopRibbonGo.activeSelf)
            {
                _cdTopRibbonTimer -= dt;
                _cdTopRibbonRt.anchoredPosition = new Vector2(14f, nextY);
                _cdTopRibbonRt.localScale = Vector3.Lerp(_cdTopRibbonRt.localScale, Vector3.one, Mathf.Min(1f, dt * 12f));
                _cdTopRibbonCg.alpha = Mathf.Clamp01(_cdTopRibbonTimer / 0.45f);
                if (_cdTopRibbonTimer <= 0f) _cdTopRibbonGo.SetActive(false);
            }

            // 1b. 开局 4.5s 双主动技能轻引导微标自动淡出
            if (_cdSkillIntroTimer > 0f)
            {
                _cdSkillIntroTimer -= dt;
                if (_cdSkillIntroTimer <= 0f)
                {
                    if (_cdNitroIntroTag != null) _cdNitroIntroTag.SetActive(false);
                    if (_cdLeaderIntroTag != null) _cdLeaderIntroTag.SetActive(false);
                }
            }

            // 2. 无底框轻盈货斗微飘字
            for (int i = _cityLootPops.Count - 1; i >= 0; i--)
            {
                var p = _cityLootPops[i];
                p.age += dt;
                p.rt.anchoredPosition = p.startPos + new Vector2(0f, p.age * 46f);
                p.cg.alpha = 1f - Mathf.Clamp01((p.age - 0.35f) / 0.30f);
                if (p.age >= 0.68f)
                {
                    SafeDestroy(p.rt.gameObject);
                    _cityLootPops.RemoveAt(i);
                }
            }

            // 3. 连斩徽章脉冲
            if (_cdStreakBadgeGo != null && _cityArena != null)
            {
                int ks = _cityArena.KillStreak;
                if (ks >= 3)
                {
                    if (!_cdStreakBadgeGo.activeSelf) _cdStreakBadgeGo.SetActive(true);
                    if (ks != _lastObservedKillStreak)
                    {
                        _lastObservedKillStreak = ks;
                        _streakPopTimer = 0.20f;
                        int bonus = _cityArena.KillStreakScavengeBonusPct;
                        _cdStreakBadgeTxt.text = bonus > 0 ? $"连斩×{ks} +{bonus}%" : $"连斩 ×{ks}";
                    }
                    if (_streakPopTimer > 0f)
                    {
                        _streakPopTimer = Mathf.Max(0f, _streakPopTimer - dt);
                        float s = 1f + Mathf.Sin((1f - _streakPopTimer / 0.20f) * Mathf.PI) * 0.14f;
                        _cdStreakBadgeRt.localScale = new Vector3(s, s, 1f);
                    }
                    else _cdStreakBadgeRt.localScale = Vector3.one;
                }
                else
                {
                    _lastObservedKillStreak = ks;
                    if (_cdStreakBadgeGo.activeSelf) _cdStreakBadgeGo.SetActive(false);
                }
            }

            // 4. 同步超频三选一弹窗开关
            if (_cityOverclockModal != null && _cityArena != null)
            {
                if (_cityOverclockModal.activeSelf && !_cityArena.IsPausedForOverclock)
                    _cityOverclockModal.SetActive(false);
                else if (!_cityOverclockModal.activeSelf && _cityArena.IsPausedForOverclock && _cityArena.PendingOverclockChoices != null)
                    ShowCityOverclockModal(_cityArena.PendingOverclockChoices);
            }
        }

        void TickCityJoystickInput()
        {
            if (_cityArena == null || _cityArena.IsSettling || _cityArena.IsPausedForOverclock || _cityArena.IsPausedForStats)
            {
                _cityArena?.SetJoystickInput(Vector2.zero);
                return;
            }

            // 桌面端 WASD / 方向键平滑兼容 + 摇杆未拖拽时自动贴左下停靠且维持轻柔低透明！
            if (_cityTouchZone == null || !_cityTouchZone.IsTouchDragging)
            {
                float kx = Input.GetAxisRaw("Horizontal");
                float ky = Input.GetAxisRaw("Vertical");
                if (Mathf.Abs(kx) > 0.01f || Mathf.Abs(ky) > 0.01f)
                {
                    Vector2 kd = Vector2.ClampMagnitude(new Vector2(kx, ky), 1f);
                    if (_joyKnobRt != null) _joyKnobRt.anchoredPosition = kd * 42f;
                    if (_joyCg != null) _joyCg.alpha = 0.88f;
                    _cityArena.SetJoystickInput(kd);
                }
                else
                {
                    if (_joyCg != null) _joyCg.alpha = Mathf.Lerp(_joyCg.alpha, 0.34f, 0.18f);
                    if (Input.GetKeyUp(KeyCode.W) || Input.GetKeyUp(KeyCode.S) || Input.GetKeyUp(KeyCode.A) || Input.GetKeyUp(KeyCode.D) ||
                        Input.GetKeyUp(KeyCode.UpArrow) || Input.GetKeyUp(KeyCode.DownArrow) || Input.GetKeyUp(KeyCode.LeftArrow) || Input.GetKeyUp(KeyCode.RightArrow))
                    {
                        if (_joyKnobRt != null) _joyKnobRt.anchoredPosition = Vector2.zero;
                        _cityArena.SetJoystickInput(Vector2.zero);
                    }
                }
            }
        }

        void RefreshCityDriveHud()
        {
            if (_cityArena == null) return;

            string siteName = _cityArena.CurrentSite != null ? _cityArena.CurrentSite.name : "丧尸城";
            _cdZoneTitleTxt.text = $"{siteName} ★{_cityArena.HeatLevel}  ·  据点 {_cityArena.ClearedPoiCount}/{_cityArena.TotalPoiCount}";

            _cdCargoFill.fillAmount = _cityArena.MaxCargo > 0 ? _cityArena.CurrentCargo / (float)_cityArena.MaxCargo : 0f;
            _cdCargoTxt.text = $"货 {_cityArena.CurrentCargo}/{_cityArena.MaxCargo}";

            float hpMax = Mathf.Max(1f, _cityArena.MaxTruckHp);
            float hpRatio = Mathf.Clamp01(_cityArena.TruckHp / hpMax);
            _cdArmorFill.fillAmount = hpRatio;
            _cdArmorFill.color = hpRatio >= 0.65f ? (Color)new Color32(58, 212, 102, 255)
                               : (hpRatio >= 0.35f ? (Color)new Color32(246, 178, 48, 255)
                                                   : (Color)new Color32(236, 62, 74, 255));

            if (_cityArena.NitroActiveTimer > 0f)
                _cdArmorTxt.text = $"★霸体 {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";
            else if (hpRatio < 0.35f)
                _cdArmorTxt.text = $"[危急] {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";
            else if (_cityArena.InToxicHazardNow && _sim.LeaderHazardResistPct < 100)
                _cdArmorTxt.text = $"[毒雾] {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";
            else
                _cdArmorTxt.text = $"装甲 {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";

            // 单行清爽进度条（三态合一：撤离 > 搜刮 > 近身首领，绝不同时叠多根横条！）
            if (_cityArena.IsInExtractGate && _cityArena.ExtractGateProgress01 > 0.01f)
            {
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.sprite = ForestComicUiSkin.BtnGreen;
                _cdStatusStripFill.fillAmount = _cityArena.ExtractGateProgress01;
                _cdStatusStripTxt.text = $"★ 正在驶出安全撤离高速口  {Mathf.RoundToInt(_cityArena.ExtractGateProgress01 * 100f)}%";
            }
            else if (_cityArena.ActivePoi != null)
            {
                var p = _cityArena.ActivePoi;
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.sprite = p.tier == 2 ? ForestComicUiSkin.BtnRed : ForestComicUiSkin.BtnOrange;
                _cdStatusStripFill.fillAmount = p.progress01;
                _cdStatusStripTxt.text = $"搜刮：{p.title}  {Mathf.RoundToInt(p.progress01 * 100f)}% · 读满获得";
            }
            else if (_cityArena.IsBossAlive && Vector2.Distance(_cityArena.TruckWorldPos, Vector2.zero) < 9.2f)
            {
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.sprite = ForestComicUiSkin.BtnRed;
                _cdStatusStripFill.fillAmount = _cityArena.BossHpRatio;
                _cdStatusStripTxt.text = $"首领：{(_cityArena.CurrentSite != null ? _cityArena.CurrentSite.bossName : "区域尸王")}";
            }
            else
            {
                _cdStatusStripGo.SetActive(false);
            }

            // 右下双主动技能按钮状态（360° 扇形冷却遮罩 + 中央醒目秒数 + 内嵌底名牌永不裁切！）
            if (_cityArena.NitroActiveTimer > 0.05f)
            {
                _cdNitroLbl.text = "冲撞中!";
                _cdNitroLbl.color = ForestComicUiSkin.AccentGold;
                _cdNitroRing.color = new Color(1f, 0.88f, 0.44f, 1f);
                if (_cdNitroCdMask != null) _cdNitroCdMask.fillAmount = 0f;
                if (_cdNitroCdNum != null) _cdNitroCdNum.text = $"{_cityArena.NitroActiveTimer:0.0}";
            }
            else if (_cityArena.NitroCooldown > 0.05f)
            {
                float maxCd = Mathf.Max(0.1f, _cityArena.NitroMaxCooldown);
                _cdNitroLbl.text = "氮气冲撞";
                _cdNitroLbl.color = new Color32(190, 200, 218, 255);
                _cdNitroRing.color = new Color(0.66f, 0.68f, 0.74f, 0.90f);
                if (_cdNitroCdMask != null) _cdNitroCdMask.fillAmount = Mathf.Clamp01(_cityArena.NitroCooldown / maxCd);
                if (_cdNitroCdNum != null) _cdNitroCdNum.text = $"{Mathf.CeilToInt(_cityArena.NitroCooldown)}s";
            }
            else
            {
                _cdNitroLbl.text = "氮气冲撞";
                _cdNitroLbl.color = Color.white;
                _cdNitroRing.color = Color.white;
                if (_cdNitroCdMask != null) _cdNitroCdMask.fillAmount = 0f;
                if (_cdNitroCdNum != null) _cdNitroCdNum.text = string.Empty;
            }

            if (_cityArena.LeaderSkillCooldown > 0.05f)
            {
                float maxCd = Mathf.Max(0.1f, _cityArena.LeaderSkillMaxCooldown);
                _cdLeaderSkillLbl.text = GetLeaderSkillBtnShortName(_sim.SelectedLeaderSkill);
                _cdLeaderSkillLbl.color = new Color32(190, 200, 218, 255);
                _cdLeaderSkillRing.color = new Color(0.66f, 0.68f, 0.74f, 0.90f);
                if (_cdLeaderCdMask != null) _cdLeaderCdMask.fillAmount = Mathf.Clamp01(_cityArena.LeaderSkillCooldown / maxCd);
                if (_cdLeaderCdNum != null) _cdLeaderCdNum.text = $"{Mathf.CeilToInt(_cityArena.LeaderSkillCooldown)}s";
            }
            else
            {
                _cdLeaderSkillLbl.text = GetLeaderSkillBtnShortName(_sim.SelectedLeaderSkill);
                _cdLeaderSkillLbl.color = Color.white;
                _cdLeaderSkillRing.color = Color.white;
                if (_cdLeaderCdMask != null) _cdLeaderCdMask.fillAmount = 0f;
                if (_cdLeaderCdNum != null) _cdLeaderCdNum.text = string.Empty;
            }

            // 刷新实时状态 Buff / Debuff 图标栏（增益蓝金边 / 减益红紫边 + 扇形倒计时）
            _cityArena.Buffs.FillActiveViews(_activeBuffBuf, 5);
            for (int b = 0; b < _cdBuffSlots.Length; b++)
            {
                bool show = b < _activeBuffBuf.Count;
                _cdBuffSlots[b].SetActive(show);
                if (!show) continue;
                var bv = _activeBuffBuf[b];
                _cdBuffBgs[b].sprite = bv.isDebuff ? ForestComicUiSkin.ClippedCardPurple : ForestComicUiSkin.ClippedCardBlue;
                _cdBuffBgs[b].color = bv.isDebuff ? new Color(1f, 0.72f, 0.78f, 1f) : Color.white;
                _cdBuffIcons[b].sprite = ForestComicUiSkin.GetArt(bv.iconKey, ForestComicUiSkin.GetArt("ico_nitro"));
                _cdBuffNameTxts[b].text = bv.shortName;
                _cdBuffNameTxts[b].color = bv.accentColor;
                if (bv.isTimed)
                {
                    _cdBuffCdMasks[b].fillAmount = 1f - Mathf.Clamp01(bv.remainingSec / Mathf.Max(0.01f, bv.maxSec));
                    _cdBuffTimeTxts[b].text = $"{bv.remainingSec:0.0}s";
                }
                else
                {
                    _cdBuffCdMasks[b].fillAmount = 0f;
                    _cdBuffTimeTxts[b].text = bv.stacks > 1 ? $"×{bv.stacks}" : (bv.isDebuff ? "警报" : "生效");
                }
            }

            _cdAutoBtnLbl.text = _cityArena.AutoPilot ? "自动:开" : "自动:关";
            if (_cdAutoBtnImg != null)
                _cdAutoBtnImg.sprite = _cityArena.AutoPilot ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnBlue;

            RefreshCityMiniRadarAndWorldTags();
        }

        void RefreshCityMiniRadarAndWorldTags()
        {
            // 1. 刷新右上角迷你雷达（104×104 精致圆点网格）
            float halfBox = 42f;
            Vector2 pUv = ForestCityVectorVfx.WorldToIso(_cityArena.TruckWorldPos) / 14.8f;
            Vector2 pNorm = new Vector2(Mathf.Clamp(pUv.x, -0.92f, 0.92f), Mathf.Clamp(pUv.y, -0.92f, 0.92f));
            _cdRadarPlayerDot.anchoredPosition = pNorm * halfBox;

            _cityArena.FillRadarBlips(_radarBlipBuf);
            for (int i = 0; i < _cdRadarBlipPool.Count; i++)
            {
                bool show = i < _radarBlipBuf.Count;
                _cdRadarBlipPool[i].gameObject.SetActive(show);
                if (!show) continue;
                var b = _radarBlipBuf[i];
                _cdRadarBlipPool[i].rectTransform.anchoredPosition = b.normPos * halfBox;
                float dotSz = b.kind == 5 ? 9f : 7.5f;
                _cdRadarBlipPool[i].rectTransform.sizeDelta = new Vector2(dotSz, dotSz);
                switch (b.kind)
                {
                    case 0: _cdRadarBlipPool[i].color = new Color32(255, 206, 68, 255); break;  // 黄:商店
                    case 1: _cdRadarBlipPool[i].color = new Color32(255, 86, 64, 255); break;   // 红橙:重宝金库
                    case 2: _cdRadarBlipPool[i].color = new Color32(46, 242, 118, 255); break;  // 绿:安全撤离门
                    case 3: _cdRadarBlipPool[i].color = new Color32(72, 226, 255, 255); break;  // 青:宫爆技能球
                    case 5: _cdRadarBlipPool[i].color = new Color32(168, 255, 248, 255); break; // 亮冰青:超频芯片舱
                    default: _cdRadarBlipPool[i].color = new Color32(218, 92, 255, 255); break; // 紫:区域首领
                }
            }

            // 2. 刷新全屏动态视野内商铺【常驻三态屋顶搜刮标牌】（待搜刮/搜刮读条中/已搜空，绝不再裁掉下半屏建筑！）
            float halfW = (_canvasRt != null && _canvasRt.rect.width > 100f) ? _canvasRt.rect.width * 0.5f : 360f;
            float halfH = (_canvasRt != null && _canvasRt.rect.height > 100f) ? _canvasRt.rect.height * 0.5f : 640f;
            float minY = -halfH + 175f + _bottomSafePad * 0.4f;
            float maxY = halfH - _topSafePad - 108f;

            var pois = _cityArena.Pois;
            for (int i = 0; i < _cityPoiWorldTags.Count; i++)
            {
                if (i >= pois.Count)
                {
                    _cityPoiWorldTags[i].gameObject.SetActive(false);
                    continue;
                }
                var p = pois[i];
                bool showJustDone = p.completed && p.completedAge < 1.8f;
                if ((p.completed && !showJustDone) || (p.tier == 2 && _cityArena.IsBossAlive && _cityArena.ActivePoi != p))
                {
                    _cityPoiWorldTags[i].gameObject.SetActive(false);
                    continue;
                }
                float roofY = p.tier == 2 ? 1.32f : 1.72f;
                Vector2 cp = WorldToCanvas(new Vector3(p.bldgPos.x, p.bldgPos.y + roofY, 0f));
                bool isScavenging = _cityArena.ActivePoi == p;
                bool onScreen = isScavenging
                    ? (Mathf.Abs(cp.x) < halfW + 140f && cp.y > -halfH + 90f && cp.y < halfH - _topSafePad - 40f)
                    : (Mathf.Abs(cp.x) < halfW + 24f && cp.y > minY && cp.y < maxY);
                _cityPoiWorldTags[i].gameObject.SetActive(onScreen);
                if (!onScreen) continue;

                float clampedX = Mathf.Clamp(cp.x, -halfW + 102f, halfW - 102f);
                float clampedY = Mathf.Clamp(cp.y, minY, maxY);
                float bobY = (isScavenging || showJustDone) ? 0f : Mathf.Sin(Time.time * 3.4f + i * 1.1f) * 3.5f;
                _cityPoiWorldTags[i].anchoredPosition = new Vector2(clampedX, clampedY + bobY);
                float tagScale = isScavenging ? 1.10f : 1.0f;
                _cityPoiWorldTags[i].localScale = new Vector3(tagScale, tagScale, 1f);

                _cityPoiWorldTagIcons[i].sprite = p.tier == 2
                    ? ForestComicUiSkin.ResIcon(SurvRes.MutantChip)
                    : ForestComicUiSkin.ResIcon(p.mainRes);
                _cityPoiWorldTagTxts[i].text = p.title;

                if (showJustDone)
                {
                    _cityPoiWorldTagBgs[i].color = new Color32(28, 66, 44, 232);
                    _cityPoiWorldTagFills[i].sprite = ForestComicUiSkin.BtnGreen;
                    _cityPoiWorldTagFills[i].fillAmount = 1f;
                    _cityPoiWorldTagSubTxts[i].text = "已搜空";
                    _cityPoiWorldTagSubTxts[i].color = Color.white;
                }
                else if (isScavenging || p.progress01 > 0.01f)
                {
                    _cityPoiWorldTagBgs[i].color = isScavenging ? new Color32(62, 30, 16, 244) : new Color32(64, 22, 24, 240);
                    _cityPoiWorldTagFills[i].sprite = isScavenging
                        ? (p.tier == 2 ? ForestComicUiSkin.BtnRed : ForestComicUiSkin.BtnOrange)
                        : ForestComicUiSkin.BtnRed;
                    _cityPoiWorldTagFills[i].fillAmount = p.progress01;
                    int pct = Mathf.RoundToInt(p.progress01 * 100f);
                    _cityPoiWorldTagSubTxts[i].text = isScavenging ? $"搜刮中 {pct}%" : $"未读满回退 {pct}%";
                    _cityPoiWorldTagSubTxts[i].color = Color.white;
                }
                else
                {
                    _cityPoiWorldTagBgs[i].color = p.tier == 2 ? new Color32(58, 26, 26, 238) : new Color32(28, 34, 52, 236);
                    _cityPoiWorldTagFills[i].fillAmount = 0f;
                    string rName = p.tier == 2 ? "芯片·手稿" : ForestSurvivalSim.ResName(p.mainRes);
                    _cityPoiWorldTagSubTxts[i].text = $"可搜刮 · {rName}";
                    _cityPoiWorldTagSubTxts[i].color = ForestComicUiSkin.AccentGold;
                }
            }

            // 2b. 刷新视野内青色【超频芯片舱 · 3选1】悬浮标识（让玩家清晰区分 3选1 与 物资搜刮！）
            _cityArena.FillOverclockPodPositions(_podPosBuf);
            for (int i = 0; i < _cityPodWorldTags.Count; i++)
            {
                if (i >= _podPosBuf.Count)
                {
                    _cityPodWorldTags[i].gameObject.SetActive(false);
                    continue;
                }
                Vector2 cp = WorldToCanvas(new Vector3(_podPosBuf[i].x, _podPosBuf[i].y + 0.85f, 0f));
                bool onScreen = Mathf.Abs(cp.x) < halfW + 40f && cp.y > minY - 40f && cp.y < maxY + 30f;
                _cityPodWorldTags[i].gameObject.SetActive(onScreen);
                if (!onScreen) continue;
                float clampedX = Mathf.Clamp(cp.x, -halfW + 84f, halfW - 84f);
                float clampedY = Mathf.Clamp(cp.y, minY, maxY);
                float bob = Mathf.Sin(Time.time * 4.2f + i) * 3.0f;
                _cityPodWorldTags[i].anchoredPosition = new Vector2(clampedX, clampedY + bob);
            }

            // 3. 刷新单枚智能主目标屏边指引（满载指绿门，未满指最近据点，最多仅显示 1 枚！）
            RefreshCityNavWaypoints();
        }

        void RefreshCityNavWaypoints()
        {
            if (_cityArena == null || _cdNavSingleRt == null) return;
            _cityArena.GetNearestNavigationTargets(out Vector2? nearPoi, out _, out Vector2? nearGate, out bool gateRec);

            Vector2? target = gateRec ? nearGate : (nearPoi ?? nearGate);
            bool isGate = gateRec || (!nearPoi.HasValue && nearGate.HasValue);
            Color32 col = isGate ? new Color32(58, 244, 132, 255) : new Color32(255, 208, 68, 255);
            if (_cdNavSingleArrowImg != null) _cdNavSingleArrowImg.color = col;
            if (_cdNavSingleTxt != null) _cdNavSingleTxt.color = col;

            UpdateOneCityNavPointer(_cdNavSingleRt, _cdNavSingleArrow, _cdNavSingleTxt, target, isGate ? "撤离" : "据点", alwaysShowOffscreen: true);
        }

        void UpdateOneCityNavPointer(RectTransform rootRt, RectTransform arrowRt, TextMeshProUGUI txt, Vector2? worldTarget, string prefix, bool alwaysShowOffscreen)
        {
            if (rootRt == null || !worldTarget.HasValue || !alwaysShowOffscreen)
            {
                if (rootRt != null) rootRt.gameObject.SetActive(false);
                return;
            }

            Vector2 tgt = worldTarget.Value;
            Vector2 cp = WorldToCanvas(new Vector3(tgt.x, tgt.y, 0f));
            bool onScreen = Mathf.Abs(cp.x) < 305f && cp.y > -310f && cp.y < 310f;
            if (onScreen)
            {
                rootRt.gameObject.SetActive(false);
                return;
            }

            // 投影到中腰安全边界矩形内（100% 避开上方战况卡/雷达 与 下方摇杆/双技能键！）
            Vector2 dir = cp.sqrMagnitude > 1f ? cp.normalized : Vector2.up;
            float maxX = 278f;
            float maxYTop = 265f;
            float maxYBot = 235f;
            float tx = Mathf.Abs(dir.x) > 0.001f ? maxX / Mathf.Abs(dir.x) : 9999f;
            float ty = dir.y > 0.001f ? maxYTop / dir.y : (dir.y < -0.001f ? maxYBot / -dir.y : 9999f);
            float t = Mathf.Min(tx, ty);
            Vector2 edgePos = dir * t;

            rootRt.gameObject.SetActive(true);
            rootRt.anchoredPosition = edgePos;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            arrowRt.localRotation = Quaternion.Euler(0f, 0f, ang);
            int distM = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(_cityArena.TruckWorldPos, tgt)));
            txt.text = $"{prefix} {distM}m";
        }

        void ShowCityLootSettlement()
        {
            if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
            ClearFloatingPopupsAndBannerForModal();
            bool ok = _cityArena.LastExtractSuccess;
            bool wrecked = _cityArena.IsWreckedFailure;

            if (_lsModalBgImg != null)
                _lsModalBgImg.color = ok ? new Color32(18, 24, 52, 236) : new Color32(42, 16, 22, 242);
            if (_lsSunburst != null)
                _lsSunburst.color = ok ? Color.white : new Color(0.88f, 0.18f, 0.22f, 0.36f);
            if (_lsCongratsBannerGo != null) _lsCongratsBannerGo.SetActive(ok);
            if (_lsFailBannerGo != null) _lsFailBannerGo.SetActive(!ok);
            if (_lsFailBannerTxt != null)
                _lsFailBannerTxt.text = wrecked ? "探索失败 · 战车损毁" : "中途放弃 · 紧急撤离";

            _lsHeadlineTxt.text = _cityArena.SettlementHeadline;
            _lsHeadlineTxt.color = ok
                ? (Color)ForestComicUiSkin.AccentGold
                : new Color32(255, 138, 108, 255);
            _lsSubHintTxt.text = ok
                ? "成功撤离！已解锁下一高危城区，点击空白处满载回营"
                : (wrecked
                    ? "战车耐久归零损毁，稀有蓝图/芯片已遗失，仅抢救回约 12% 极少量保底残骸。\n点击空白处返营，建议在车间升级装甲或携带【纳米快修】再战！"
                    : "未到达绿色撤离口，稀有蓝图/芯片已遗失，仅保留 25% 基础散料。\n点击空白处返回营地。");

            var pairs = new List<KeyValuePair<SurvRes, int>>(_cityArena.SessionGains);
            pairs.Sort((a, b) =>
            {
                int pa = a.Key == SurvRes.MutantChip ? 3000 : (a.Key == SurvRes.HeroMedal ? 2000 : (a.Key == SurvRes.Blueprint ? 1500 : a.Value));
                int pb = b.Key == SurvRes.MutantChip ? 3000 : (b.Key == SurvRes.HeroMedal ? 2000 : (b.Key == SurvRes.Blueprint ? 1500 : b.Value));
                return pb.CompareTo(pa);
            });
            int visibleCount = Mathf.Min(pairs.Count, _lsCards.Length);
            for (int i = 0; i < _lsCards.Length; i++)
            {
                bool show = i < visibleCount;
                _lsCards[i].SetActive(show);
                if (!show) continue;
                int row = i / 3;
                int col = i % 3;
                int rowCount = Mathf.Min(3, visibleCount - row * 3);
                float cx = (col - (rowCount - 1) * 0.5f) * 150f;
                float cy = (visibleCount <= 3 ? 28f : 88f) - row * 134f;
                var rt = _lsCards[i].GetComponent<RectTransform>();
                if (rt != null) rt.anchoredPosition = new Vector2(cx, cy);

                Image cardBg = _lsCards[i].GetComponent<Image>();
                if (cardBg != null)
                    cardBg.sprite = ForestComicUiSkin.GetClippedCard(GetEconResRarity(pairs[i].Key));
                _lsCardIcons[i].sprite = GetEconResIcon(pairs[i].Key);
                _lsCardTxts[i].text = $"{ForestSurvivalSim.ResName(pairs[i].Key)} +{pairs[i].Value}";
            }
            _lootSettleModal.transform.SetAsLastSibling();
            _lootSettleModal.SetActive(true);
        }
    }
}
