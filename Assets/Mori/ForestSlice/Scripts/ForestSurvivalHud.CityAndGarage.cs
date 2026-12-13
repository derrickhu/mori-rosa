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
        public bool DirectHorizontalSwipeMode = true;
        public Action<Vector2> OnDirectionChanged;
        public Action OnHorizontalSwipeBegin;
        public Action<float> OnHorizontalSwipeDeltaNormalized;

        int _activePointerId = -999;
        Vector2 _originCanvasPos;
        float _lastSwipeCanvasX;
        float _lastSyncedCanvasH;

        public bool IsTouchDragging => _activePointerId != -999;

        Camera EventCam => (OwnerCanvas != null && OwnerCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? OwnerCanvas.worldCamera
            : null;

        void LateUpdate()
        {
            if (DirectHorizontalSwipeMode)
            {
                if (JoyBaseRt != null && JoyBaseRt.gameObject.activeSelf)
                    JoyBaseRt.gameObject.SetActive(false);
                return;
            }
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
            if (JoyBaseRt != null)
            {
                JoyBaseRt.gameObject.SetActive(!DirectHorizontalSwipeMode);
                JoyBaseRt.anchoredPosition = GetRestBottomLeftPos();
            }
            if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = Vector2.zero;
            if (JoyCg != null) JoyCg.alpha = 0.56f;
            OnDirectionChanged?.Invoke(Vector2.zero);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -999) return;
            _activePointerId = eventData.pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRt, eventData.position, EventCam, out Vector2 lp))
            {
                if (DirectHorizontalSwipeMode)
                {
                    _lastSwipeCanvasX = lp.x;
                    OnHorizontalSwipeBegin?.Invoke();
                    return;
                }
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
                if (DirectHorizontalSwipeMode)
                {
                    float dx = lp.x - _lastSwipeCanvasX;
                    _lastSwipeCanvasX = lp.x;
                    float canvasW = (CanvasRt != null && CanvasRt.rect.width > 100f) ? CanvasRt.rect.width : 720f;
                    OnHorizontalSwipeDeltaNormalized?.Invoke(dx / canvasW);
                    return;
                }
                Vector2 delta = lp - _originCanvasPos;
                float radius = Mathf.Max(1f, MaxRadius);
                float dist = delta.magnitude;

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
                    float curved01 = Mathf.Pow((raw01 - DeadzoneRatio) / Mathf.Max(0.01f, 1f - DeadzoneRatio), 1.22f);
                    OnDirectionChanged?.Invoke((delta / Mathf.Max(0.0001f, dist)) * curved01);
                }
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            _activePointerId = -999;
            if (!DirectHorizontalSwipeMode)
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

    /// <summary>
    /// 车库 3D 实车展示台单指 360° 自由旋转交互层：按住拖动实时旋转战车角度，松手后平稳缓动。
    /// </summary>
    public sealed class GarageTurntableDragZone : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<float> OnDragDeltaX;
        public Action OnDragStarted;
        public Action OnDragEnded;

        public void OnBeginDrag(PointerEventData eventData) => OnDragStarted?.Invoke();
        public void OnDrag(PointerEventData eventData) => OnDragDeltaX?.Invoke(eventData.delta.x);
        public void OnEndDrag(PointerEventData eventData) => OnDragEnded?.Invoke();
    }

    public sealed partial class ForestSurvivalHud
    {
        // --- 5大递进城区选择弹窗字段 ---
        TextMeshProUGUI _csTopPowerSummaryTxt;
        TextMeshProUGUI _csFuelTxt, _csFuelAdBtnLbl;
        Image _csFuelAdBtnImg;
        readonly Image[] _csThreatBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _csThreatBtnLbls = new TextMeshProUGUI[3];
        GameObject _lsAdReviveBtnGo;
        readonly Image[] _csZoneCards = new Image[5];
        readonly TextMeshProUGUI[] _csZoneReqTxts = new TextMeshProUGUI[5];
        readonly Button[] _csSiteBtns = new Button[5];
        readonly TextMeshProUGUI[] _csSiteBtnLbls = new TextMeshProUGUI[5];

        // --- 全屏沉浸式【战车改装 · 车长装备 · 英雄副驾】工坊展示台字段 ---
        int _wgActiveTab;
        readonly GameObject[] _wgStagePages = new GameObject[3];
        readonly GameObject[] _wgDrawerPages = new GameObject[3];
        readonly Image[] _wgTabBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _wgTabBtnTxts = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _wgTopResVals = new TextMeshProUGUI[4]; // 0=铜币 1=废铁 2=电子件 3=芯片
        TextMeshProUGUI _wgBottomScoreTxt;
        Image _wgStageBgImg;

        // Tab 0: 战车改装 — 实时 3D 展车 + 环绕 7 改装槽 + 底部聚焦升级卡
        ForestCityToonTruckRig _garageTruckRig;
        Material _garageTruckUiMat;
        RawImage _wgTruck3DRawImg;
        Image _wgTruckFallbackImg;
        Image _wgTruckBurstImg;
        float _wgTruckBurstTimer;
        int _wgTruckCachedTier = -1;
        TruckTurretType _wgTruckCachedTurret = (TruckTurretType)(-1);
        TruckSideWeaponType _wgTruckCachedSide = (TruckSideWeaponType)(-1);
        float _wgTruckYawDeg = 142f;
        float _wgTruckTargetYawDeg = 142f;
        float _wgTruckPauseSpinTimer = 3.5f;
        bool _wgTruckDragging;
        bool _wgTruckAutoTargetYaw;

        int _wgSelectedTruckSlot; // 0..3 底盘4槽, 4=车顶炮, 5=侧翼刃, 6=车尾雷
        int _wgSelectedTurretIdx; // 0..2
        int _wgSelectedSideIdx;   // 0=电锯, 1=喷火
        readonly Image[] _wgTruckSlotFrames = new Image[7];
        readonly Image[] _wgTruckSlotIcons = new Image[7];
        readonly TextMeshProUGUI[] _wgTruckSlotLvs = new TextMeshProUGUI[7];
        readonly GameObject[] _wgTruckSlotDots = new GameObject[7];
        readonly GameObject[] _wgTruckSlotSels = new GameObject[7];
        TextMeshProUGUI _wgTruckPowerRibbonTxt;
        TextMeshProUGUI _wgTruckTierRibbonTxt;
        readonly Image[] _wgPaintSwatchImgs = new Image[5];
        readonly Image[] _wgPaintSwatchRings = new Image[5];
        readonly TextMeshProUGUI[] _wgPaintSwatchLbls = new TextMeshProUGUI[5];

        // Tab 0 下方聚焦单部件升级区（Mode A: 底盘/车尾雷 | Mode B: 车顶/侧翼多武器点选）
        GameObject _wgTruckSingleModeGo;
        Image _wgSingleIconFrame, _wgSingleIconImg, _wgSingleProgFill, _wgSingleActionBtnImg;
        TextMeshProUGUI _wgSingleNameTxt, _wgSingleLvTxt, _wgSingleStatTxt, _wgSingleVisualHintTxt, _wgSingleActionLbl;
        readonly GameObject[] _wgSingleCostChips = new GameObject[4];
        readonly Image[] _wgSingleCostIcons = new Image[4];
        readonly TextMeshProUGUI[] _wgSingleCostTxts = new TextMeshProUGUI[4];
        GameObject _wgSingleMaxBadgeGo;

        GameObject _wgTruckWeaponModeGo;
        readonly GameObject[] _wgWpnPickGos = new GameObject[3];
        readonly Image[] _wgWpnPickFrames = new Image[3];
        readonly Image[] _wgWpnPickIcons = new Image[3];
        readonly TextMeshProUGUI[] _wgWpnPickNames = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _wgWpnPickTags = new TextMeshProUGUI[3];
        readonly GameObject[] _wgWpnPickSels = new GameObject[3];
        TextMeshProUGUI _wgWpnSelectedStatTxt;
        readonly GameObject[] _wgWpnCostChips = new GameObject[4];
        readonly Image[] _wgWpnCostIcons = new Image[4];
        readonly TextMeshProUGUI[] _wgWpnCostTxts = new TextMeshProUGUI[4];
        GameObject _wgWpnMaxBadgeGo;
        Image _wgWpnActionBtnImg;
        TextMeshProUGUI _wgWpnActionLbl;

        // Tab 1: 车长装备 — 1:1 人物纸娃娃环绕 2x3 装备格 + 4 文件夹子页签
        int _wgLeaderSubTab;        // 0=装备, 1=时装, 2=天赋, 3=绝技
        int _wgSelectedLeaderGear;  // 0..5
        readonly Image[] _wgLiveRigImgs = new Image[8];
        WwHeroIdleBreather _wgLeaderRigBreather;
        Image _wgLeaderBurstImg;
        float _wgLeaderBurstTimer;
        Image _wgLeaderQuickSkillIco, _wgLeaderQuickCoIco;
        TextMeshProUGUI _wgLeaderPowerRibbonTxt, _wgLeaderOutfitChipTxt;
        readonly Image[] _wgLdrSlotFrames = new Image[6];
        readonly Image[] _wgLdrSlotIcons = new Image[6];
        readonly TextMeshProUGUI[] _wgLdrSlotTierTxts = new TextMeshProUGUI[6];
        readonly GameObject[] _wgLdrSlotDots = new GameObject[6];
        readonly GameObject[] _wgLdrSlotSels = new GameObject[6];

        readonly Image[] _wgLdrSubTabImgs = new Image[4];
        readonly TextMeshProUGUI[] _wgLdrSubTabTxts = new TextMeshProUGUI[4];
        readonly GameObject[] _wgLdrSubPages = new GameObject[4];

        // Tab 1 Sub 0: 单件装备详情与打造/升阶
        Image _wgLdrGearDetailFrame, _wgLdrGearDetailIco, _wgLdrGearDetailProgFill, _wgLdrGearDetailBtnImg;
        TextMeshProUGUI _wgLdrGearDetailNameTxt, _wgLdrGearDetailTierTxt, _wgLdrGearDetailStatTxt, _wgLdrGearDetailHintTxt, _wgLdrGearDetailBtnLbl;
        readonly GameObject[] _wgLdrGearCostChips = new GameObject[4];
        readonly Image[] _wgLdrGearCostIcons = new Image[4];
        readonly TextMeshProUGUI[] _wgLdrGearCostTxts = new TextMeshProUGUI[4];

        // Tab 1 Sub 1: 时装整套与四槽骨骼自由混搭
        readonly Image[] _wgSuitCardFrames = new Image[3];
        readonly TextMeshProUGUI[] _wgSuitCardTags = new TextMeshProUGUI[3];
        readonly GameObject[] _wgSuitCardSels = new GameObject[3];
        readonly Image[] _wgMixSlotFrames = new Image[4];
        readonly TextMeshProUGUI[] _wgMixSlotItemTxts = new TextMeshProUGUI[4];

        // Tab 1 Sub 2: 三系天赋视觉卡
        readonly TextMeshProUGUI[] _wgTalentTitleTxts = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _wgTalentLvTxts = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _wgTalentDescTxts = new TextMeshProUGUI[3];
        readonly Image[] _wgTalentBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _wgTalentBtnLbls = new TextMeshProUGUI[3];

        // Tab 1 Sub 3: 车长三绝技视觉卡
        readonly Image[] _wgSkillPickCards = new Image[3];
        readonly GameObject[] _wgSkillPickSels = new GameObject[3];
        readonly TextMeshProUGUI[] _wgSkillPickTagTxts = new TextMeshProUGUI[3];

        // Tab 2: 英雄副驾 (上方全身立绘展示台 + 下方清爽卡片列表)
        Image _wgCoStageFullBodyImg;
        Image _wgCoStageFactionIco;
        TextMeshProUGUI _wgCoStageNameTxt, _wgCoStageSkillTxt, _wgCoStageStatTxt;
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
        TextMeshProUGUI _cdZoneTitleTxt, _cdCargoTxt, _cdArmorTxt, _cdAutoBtnLbl, _cdZoomBtnLbl;
        Image _cdCargoFill, _cdArmorFill, _cdAutoBtnImg, _cdZoomBtnImg;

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

        // 右上角手绘金属雷达（136×136：手绘十字街区底图 + 36枚柔和热力尸潮红点 + 淡青视野扫框 + 铆钉金属外框 + 点击展开全城总览！）
        RectTransform _cdRadarBoxRt;
        RectTransform _cdRadarPlayerDot;
        RectTransform _cdRadarCamFrameRt;
        TextMeshProUGUI _cdRadarHordeCntTxt;
        readonly List<Image> _cdRadarZombiePool = new List<Image>(36);
        readonly List<Image> _cdRadarBlipPool = new List<Image>(24);
        readonly List<ForestCityScavengeArena.RadarBlip> _radarBlipBuf = new List<ForestCityScavengeArena.RadarBlip>(24);
        readonly List<Vector2> _radarZombiePosBuf = new List<Vector2>(48);
        static Sprite _radarCircleDotSprite;
        static Sprite _radarRingedDotSprite;
        static Sprite _radarHeatDotSprite;

        // 全城战术总览浮层（点击右上角小地图展开，暂停作战：手绘街区底图 + 真实物资图标据点徽章 + 柔光尸潮热区 + 视野扫区！）
        GameObject _cityTacMapModal;
        TextMeshProUGUI _tacMapSubTxt;
        RectTransform _tacMapBoardRt;
        RectTransform _tacMapCamFrameRt;
        RectTransform _tacMapPlayerDot;
        readonly List<Image> _tacMapZombiePool = new List<Image>(48);
        readonly List<RectTransform> _tacMapPoiRoots = new List<RectTransform>(8);
        readonly List<Image> _tacMapPoiDots = new List<Image>(8);
        readonly List<Image> _tacMapPoiIcons = new List<Image>(8);
        readonly List<TextMeshProUGUI> _tacMapPoiLbls = new List<TextMeshProUGUI>(8);
        readonly List<RectTransform> _tacMapGateRoots = new List<RectTransform>(4);
        readonly List<RectTransform> _tacMapPodRoots = new List<RectTransform>(4);
        RectTransform _tacMapBossRoot;

        // 世界空间搜刮据点常驻三态屋顶标牌池（待搜/读条中/已搜空）+ 青色超频舱浮标池
        readonly List<RectTransform> _cityPoiWorldTags = new List<RectTransform>(8);
        readonly List<Image> _cityPoiWorldTagBgs = new List<Image>(8);
        readonly List<Image> _cityPoiWorldTagIcons = new List<Image>(8);
        readonly List<TextMeshProUGUI> _cityPoiWorldTagTxts = new List<TextMeshProUGUI>(8);
        readonly List<TextMeshProUGUI> _cityPoiWorldTagSubTxts = new List<TextMeshProUGUI>(8);
        readonly List<Image> _cityPoiWorldTagFills = new List<Image>(8);
        readonly List<RectTransform> _cityPodWorldTags = new List<RectTransform>(4);
        readonly List<Vector2> _podPosBuf = new List<Vector2>(4);

        // 公路推进式专享 HUD 字段（右上大号 KILL! 计数 + 掉率倍率 + 左右滑动引导 + 高清投影门/箱标签池）
        RectTransform _cdKillRoot;
        TextMeshProUGUI _cdKillNumTxt;
        TextMeshProUGUI _cdKillLblTxt;
        float _cdKillPopTimer;
        Image _cdLootMultBg;
        TextMeshProUGUI _cdLootMultTxt;
        GameObject _cdSwipeHintGo;
        CanvasGroup _cdSwipeHintCg;
        float _cdSwipeHintTimer;

        struct HighwayGateLabelSlot
        {
            public RectTransform rt;
            public CanvasGroup cg;
            public Image headerBg;
            public TextMeshProUGUI headerTxt;
            public TextMeshProUGUI valTxt;
            public TextMeshProUGUI subTxt;
        }
        struct HighwayCrateLabelSlot
        {
            public RectTransform rt;
            public CanvasGroup cg;
            public Image bg;
            public Image icon;
            public TextMeshProUGUI labelTxt;
        }
        readonly HighwayGateLabelSlot[] _hwGateLabels = new HighwayGateLabelSlot[8];
        readonly HighwayCrateLabelSlot[] _hwCrateLabels = new HighwayCrateLabelSlot[8];
        readonly List<ForestCityScavengeArena.HighwayGateHudView> _hwGateViewBuf = new List<ForestCityScavengeArena.HighwayGateHudView>(8);
        readonly List<ForestCityScavengeArena.HighwayCrateHudView> _hwCrateViewBuf = new List<ForestCityScavengeArena.HighwayCrateHudView>(8);

        // 战车头顶专属实时搜刮/接入/撤离进度条（紧随战车上方，视线零转移！）
        RectTransform _cdTruckProgRoot;
        Image _cdTruckProgFill;
        Image _cdTruckProgIco;
        TextMeshProUGUI _cdTruckProgTxt;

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

        // 多目标智能屏边战术指引（最多 4 枚互不重叠：主目标据点/撤离、首领、超频舱、次要撤离门）+ 屏外尸潮来袭红警弧
        struct CityEdgeNavPin
        {
            public RectTransform rootRt;
            public RectTransform arrowRt;
            public Image arrowImg;
            public Image bgImg;
            public TextMeshProUGUI txt;
        }
        readonly CityEdgeNavPin[] _cdNavPins = new CityEdgeNavPin[4];
        RectTransform _cdHordeThreatRt;
        RectTransform _cdHordeThreatArrowRt;
        Image _cdHordeThreatBgImg;
        Image _cdHordeThreatArrowImg;
        TextMeshProUGUI _cdHordeThreatTxt;
        readonly List<Vector2> _placedEdgePinBuf = new List<Vector2>(6);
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
        // A. 全屏视觉中心化【战车改装车间 · 车长纸娃娃装备 · 英雄副驾】
        //    去青蓝弹窗化 + 巨幅实时 3D 展车/实时 8 部件骨骼偶 + 环绕直观装备格 + 底部聚焦单槽改装台
        // =====================================================================
        void BuildWarGarageAndLeaderModal()
        {
            RectTransform rootRt = ForestUiWidgets.Stretch("WarGarageAndLeaderModal", _canvasRt);
            rootRt.gameObject.AddComponent<RectMask2D>();
            var rootBg = rootRt.gameObject.AddComponent<Image>();
            rootBg.color = new Color32(18, 22, 34, 255);
            rootBg.raycastTarget = true;
            _warGarageModal = rootRt.gameObject;

            const float lowerDrawerH = 472f;
            float drawerTotalH = lowerDrawerH + _bottomSafePad;

            // --- 1. 上半屏全出血沉浸工坊/安全屋舞台（彻底砍掉丑青蓝弹窗壳！） ---
            RectTransform stageRt = ForestUiWidgets.MakeRect("WorkshopUpperStage", rootRt,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            stageRt.offsetMin = new Vector2(0f, drawerTotalH);
            stageRt.offsetMax = Vector2.zero;
            stageRt.gameObject.AddComponent<RectMask2D>();

            RectTransform bgRt = ForestUiWidgets.Stretch("StageRoomBg", stageRt);
            _wgStageBgImg = bgRt.gameObject.AddComponent<Image>();
            _wgStageBgImg.sprite = ForestComicUiSkin.GetUiArt("ww_hero_cabin_bg", ForestComicUiSkin.GetUiArt("crisis_horde_bg"));
            _wgStageBgImg.color = Color.white;
            _wgStageBgImg.raycastTarget = false;
            var bgFit = bgRt.gameObject.AddComponent<AspectRatioFitter>();
            bgFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bgFit.aspectRatio = 1f;

            // 顶部/底部柔和聚焦渐暗遮罩（保留中央聚光灯高亮，稳稳托起顶栏与底端战力条）
            RectTransform vigRt = ForestUiWidgets.Stretch("StageVignette", stageRt);
            var vigImg = vigRt.gameObject.AddComponent<Image>();
            vigImg.sprite = ForestComicUiSkin.BattlePosterVignette;
            vigImg.color = new Color(1f, 1f, 1f, 0.82f);
            vigImg.raycastTarget = false;

            // --- 2. 顶部清爽资源条（图标+数字，严格避让微信右上胶囊！） + 3 页签切换 ---
            float topRowY = -12f - _topSafePad;
            Image resBar = ForestUiWidgets.MakeSlicedImage("TopResourceStrip", stageRt,
                ForestComicUiSkin.BattleDarkSquareBtn, new Color32(24, 30, 48, 224),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, topRowY), new Vector2(494f, 40f), false);
            Sprite[] topResSprites =
            {
                ForestComicUiSkin.GetArt("ico_coin"),
                ForestComicUiSkin.ResIcon(SurvRes.Scrap),
                ForestComicUiSkin.ResIcon(SurvRes.Parts),
                ForestComicUiSkin.ResIcon(SurvRes.MutantChip),
            };
            for (int r = 0; r < 4; r++)
            {
                float rx = 14f + r * 120f;
                ForestUiWidgets.MakeIcon("ResIco_" + r, resBar.transform,
                    topResSprites[r],
                    new Vector2(rx + 12f, 0f), new Vector2(26f, 26f), anchor: new Vector2(0f, 0.5f));
                _wgTopResVals[r] = ForestUiWidgets.MakeText("ResVal_" + r, resBar.transform, "0", 16,
                    r == 0 ? ForestComicUiSkin.AccentGold : Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(rx + 30f, 0f), new Vector2(86f, 28f), outline: true);
                _wgTopResVals[r].enableWordWrapping = false;
                _wgTopResVals[r].enableAutoSizing = true;
                _wgTopResVals[r].fontSizeMin = 12f;
                _wgTopResVals[r].fontSizeMax = 16f;
            }

            float tabRowY = Mathf.Min(-(_capsuleClearPad + 4f), -58f - _topSafePad);
            string[] tabTitles = { "战车改装", "车长装备", "英雄副驾" };
            for (int t = 0; t < 3; t++)
            {
                int tabIdx = t;
                Image tbImg = ForestUiWidgets.MakeSlicedImage("TopTab_" + t, stageRt,
                    ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-232f + t * 232f, tabRowY), new Vector2(218f, 46f), true);
                _wgTabBtnImgs[t] = tbImg;
                var tbBtn = tbImg.gameObject.AddComponent<Button>();
                tbBtn.targetGraphic = tbImg;
                ForestUiWidgets.AttachButtonFeedback(tbBtn, GameSfx.UiClick, haptic: true);
                tbBtn.onClick.AddListener(() => SwitchWarGarageTab(tabIdx));
                _wgTabBtnTxts[t] = ForestUiWidgets.MakeText("Lbl", tbImg.transform, tabTitles[t], 19,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            }

            // 上半屏舞台主工作区（严格避开顶栏与底部抽屉缝）
            RectTransform stageContentRt = ForestUiWidgets.MakeRect("StageShowcaseContent", stageRt,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            stageContentRt.offsetMin = new Vector2(0f, 0f);
            stageContentRt.offsetMax = new Vector2(0f, tabRowY - 52f);

            // --- 3. 下半屏浅雾干净聚焦操作抽屉（高对比浅底 #EDF1FA + 深炭底栏） ---
            Image drawerBg = ForestUiWidgets.MakeSlicedImage("LowerInspectorDrawer", rootRt,
                ForestComicUiSkin.SolidWhite, new Color32(236, 240, 249, 255),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, drawerTotalH), true);
            ForestUiWidgets.MakeSlicedImage("DrawerTopInkLine", drawerBg.transform,
                ForestComicUiSkin.SolidWhite, new Color32(24, 30, 48, 245),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 4f), false);

            // 底部沉稳深炭操作条（左红返回 + 战车总评 + 右绿进城搜刮）
            float botBarH = 84f + _bottomSafePad;
            Image botBar = ForestUiWidgets.MakeSlicedImage("GarageBottomBar", drawerBg.transform,
                ForestComicUiSkin.SolidWhite, new Color32(42, 48, 66, 255),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, botBarH), true);
            ForestUiWidgets.MakeSlicedImage("BotEdge", botBar.transform,
                ForestComicUiSkin.SolidWhite, new Color32(22, 26, 38, 255),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), false);

            MakeWwBackRedButton(botBar.transform, CloseAllModals, new Vector2(18f, 10f + _bottomSafePad), new Vector2(96f, 64f));

            _wgBottomScoreTxt = ForestUiWidgets.MakeText("BottomPowerScore", botBar.transform, "总评分 1168", 19,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(130f, 42f + _bottomSafePad), new Vector2(260f, 36f), outline: true);

            ForestUiWidgets.MakeJellyButton("BtnGoCityFromGarage", botBar.transform, ForestComicUiSkin.BtnGreen, "前往丧尸城搜刮 ▶", 20,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 10f + _bottomSafePad), new Vector2(268f, 64f),
                () => OpenCityDistrictSelector(), out _);

            // 抽屉有效内容区（高度 = 472 - 84 = 388px，放单部件聚焦改装台干净宽敞！）
            RectTransform drawerContentRt = ForestUiWidgets.MakeRect("DrawerContentArea", drawerBg.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            drawerContentRt.offsetMin = new Vector2(0f, botBarH);
            drawerContentRt.offsetMax = new Vector2(0f, -4f);

            // 构建三大页签的「上半屏舞台 + 下半屏抽屉」
            BuildGarageTab0_TruckMods(stageContentRt, drawerContentRt);
            BuildGarageTab1_LeaderAche(stageContentRt, drawerContentRt, drawerBg.transform);
            BuildGarageTab2_CoDriver(stageContentRt, drawerContentRt);

            _sim.OnWarTruckOrLeaderChanged += () =>
            {
                if (_warGarageModal != null && _warGarageModal.activeSelf)
                    RefreshWarGarageModal();
            };

            _warGarageModal.SetActive(false);
        }

        // 辅助：构建一行最多 4 枚「真实图标 + 持有/消耗」视觉成本标签（彻底替代密密麻麻文字串！）
        void BuildVisualCostChipRow(Transform parent, Vector2 anchor, Vector2 pos,
            GameObject[] chipGos, Image[] chipIcons, TextMeshProUGUI[] chipTxts)
        {
            RectTransform rowRt = ForestUiWidgets.MakeRect("CostChipRow", parent,
                anchor, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(680f, 48f));
            for (int i = 0; i < 4; i++)
            {
                float cx = -246f + i * 164f;
                Image bg = ForestUiWidgets.MakeSlicedImage("CostChip_" + i, rowRt,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(cx, 0f), new Vector2(154f, 44f), false);
                chipGos[i] = bg.gameObject;
                chipIcons[i] = ForestUiWidgets.MakeIcon("Ico", bg.transform, ForestComicUiSkin.GetArt("ico_coin"),
                    new Vector2(22f, 0f), new Vector2(30f, 30f), anchor: new Vector2(0f, 0.5f));
                chipTxts[i] = ForestUiWidgets.MakeText("Val", bg.transform, "0/0", 16, ForestComicUiSkin.InkDark,
                    TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(44f, 0f), new Vector2(-48f, 0f), outline: false);
                SetOutlineEnabled(chipTxts[i], false);
                chipTxts[i].enableWordWrapping = false;
                chipTxts[i].enableAutoSizing = true;
                chipTxts[i].fontSizeMin = 12f;
                chipTxts[i].fontSizeMax = 16f;
                chipGos[i].SetActive(false);
            }
        }

        void RefreshVisualCostChipRow(CostPair[] costs, int coinCost, bool isMax,
            GameObject[] chipGos, Image[] chipIcons, TextMeshProUGUI[] chipTxts)
        {
            if (isMax)
            {
                for (int i = 0; i < 4; i++) chipGos[i].SetActive(false);
                return;
            }
            var entries = new List<(Sprite ico, int own, int need)>(4);
            if (coinCost > 0)
                entries.Add((ForestComicUiSkin.GetArt("ico_coin"), _sim.Coins, coinCost));
            if (costs != null)
            {
                for (int i = 0; i < costs.Length && entries.Count < 4; i++)
                    entries.Add((ForestComicUiSkin.ResIcon(costs[i].res), _sim.Get(costs[i].res), costs[i].amount));
            }
            int cnt = entries.Count;
            float stride = 164f;
            float startX = -(cnt - 1) * stride * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                bool show = i < cnt;
                chipGos[i].SetActive(show);
                if (!show) continue;
                var rt = chipGos[i].GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(startX + i * stride, 0f);
                chipIcons[i].sprite = entries[i].ico;
                bool ok = entries[i].own >= entries[i].need;
                chipTxts[i].text = $"{FormatEconCount(entries[i].own)}/{entries[i].need}";
                chipTxts[i].color = ok ? new Color32(22, 134, 62, 255) : new Color32(214, 52, 56, 255);
            }
        }

        // ---------------------------------------------------------------------
        // TAB 0: 【战车改装 — 中央巨幅 360° 实时 3D 展车 + 环绕 7 改装槽 + 单槽聚焦台】
        // ---------------------------------------------------------------------
        void BuildGarageTab0_TruckMods(Transform stageParent, Transform drawerParent)
        {
            RectTransform stagePage = ForestUiWidgets.Stretch("Tab0_TruckStage", stageParent);
            _wgStagePages[0] = stagePage.gameObject;

            // A. 中央巨幅 3D 实时战车转盘展示舱（落地木屋地毯聚光中心 + 单指 360° 自由拖动旋转！）
            _wgTruckBurstImg = ForestUiWidgets.MakeIcon("TruckUpgradeBurst", stagePage, ForestComicUiSkin.Sunburst,
                new Vector2(0f, -14f), new Vector2(420f, 420f), anchor: new Vector2(0.5f, 0.45f));
            _wgTruckBurstImg.color = new Color(1f, 0.88f, 0.36f, 0f);

            Image truckFloorShadow = ForestUiWidgets.MakeIcon("TruckFloorShadow", stagePage, ForestComicUiSkin.SoftGroundShadow,
                new Vector2(0f, -118f), new Vector2(360f, 92f), anchor: new Vector2(0.5f, 0.45f));
            truckFloorShadow.preserveAspect = false;
            truckFloorShadow.color = new Color(0.05f, 0.04f, 0.08f, 0.52f);

            RectTransform truckViewRt = ForestUiWidgets.MakeRect("Truck3DShowcaseBox", stagePage,
                new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -14f), new Vector2(476f, 476f));
            _wgTruck3DRawImg = truckViewRt.gameObject.AddComponent<RawImage>();
            _wgTruck3DRawImg.color = Color.white;
            _wgTruck3DRawImg.raycastTarget = true;

            // 备用 2D 精绘战车图（仅当 3D RT 尚未就绪时兜底）
            _wgTruckFallbackImg = ForestUiWidgets.MakeIcon("Truck2DFallback", truckViewRt,
                ForestComicUiSkin.GetArt("truck_active"), Vector2.zero, new Vector2(340f, 276f));
            _wgTruckFallbackImg.gameObject.SetActive(false);

            var dragZone = truckViewRt.gameObject.AddComponent<GarageTurntableDragZone>();
            dragZone.OnDragStarted = () =>
            {
                _wgTruckDragging = true;
                _wgTruckAutoTargetYaw = false;
                _wgTruckPauseSpinTimer = 4.0f;
            };
            dragZone.OnDragDeltaX = (dx) =>
            {
                _wgTruckYawDeg = (_wgTruckYawDeg - dx * 0.55f) % 360f;
            };
            dragZone.OnDragEnded = () =>
            {
                _wgTruckDragging = false;
                _wgTruckPauseSpinTimer = 3.0f;
            };

            ForestUiWidgets.MakeText("RotateHint", stagePage, "◀ 拖动旋转 360° ▶", 14,
                new Color32(238, 244, 255, 198), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 76f), new Vector2(200f, 24f), outline: true);

            // B. 左右环绕 7 枚直观改装槽（左 4 底盘核心 + 右 3 武装挂点，点哪格车就自动转向哪格并高亮展示！）
            string[] slotShortNames = { "破障铲", "防爆甲", "涡轮机", "大货斗", "车顶炮", "侧翼刃", "车尾雷" };
            string[] defaultIcons =
            {
                "mod_ram_sawroller", "ico_armor", "ico_skill_overdrive", "orb_mega_magnet",
                "mod_turret_mg", "mod_side_saw", "mod_rear_mine"
            };
            for (int i = 0; i < 7; i++)
            {
                int sIdx = i;
                bool isLeft = i < 4;
                int row = isLeft ? i : (i - 4);
                float sx = isLeft ? 16f : -16f;
                float sy = isLeft ? (141f - row * 94f) : (104f - row * 106f);

                Image fr = ForestUiWidgets.MakeSlicedImage("TruckSlot_" + i, stagePage,
                    isLeft ? ForestComicUiSkin.ClippedCardBlue : ForestComicUiSkin.ClippedCardOrange, Color.white,
                    new Vector2(isLeft ? 0f : 1f, 0.46f), new Vector2(isLeft ? 0f : 1f, 0.46f), new Vector2(isLeft ? 0f : 1f, 0.5f),
                    new Vector2(sx, sy), new Vector2(88f, 88f), true);
                _wgTruckSlotFrames[i] = fr;
                var btn = fr.gameObject.AddComponent<Button>();
                btn.targetGraphic = fr;
                ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: false);
                btn.onClick.AddListener(() => SelectTruckModSlot(sIdx));

                _wgTruckSlotIcons[i] = ForestUiWidgets.MakeIcon("Ico", fr.transform,
                    ForestComicUiSkin.GetArt(defaultIcons[i], ForestComicUiSkin.GetArt("ico_hammer")),
                    new Vector2(0f, 6f), new Vector2(52f, 52f));

                Image lvBadge = ForestUiWidgets.MakeSlicedImage("LvBg", fr.transform,
                    ForestComicUiSkin.SolidWhite, new Color32(16, 22, 34, 210),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(4f, -4f), new Vector2(46f, 20f), false);
                _wgTruckSlotLvs[i] = ForestUiWidgets.MakeText("Lv", lvBadge.transform, "Lv.1", 12,
                    ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, outline: true);

                Image nmBar = ForestUiWidgets.MakeSlicedImage("NmBg", fr.transform,
                    ForestComicUiSkin.SolidWhite, new Color32(16, 22, 34, 212),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 4f), new Vector2(-8f, 21f), false);
                ForestUiWidgets.MakeText("Nm", nmBar.transform, slotShortNames[i], 13,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, outline: true);

                Image dot = ForestUiWidgets.MakeIcon("UpDot", fr.transform, ForestComicUiSkin.RedDotBadge,
                    new Vector2(36f, 36f), new Vector2(20f, 20f));
                _wgTruckSlotDots[i] = dot.gameObject;
                dot.gameObject.SetActive(false);

                Image sel = ForestUiWidgets.MakeSlicedImage("Sel", fr.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f), false);
                sel.raycastTarget = false;
                _wgTruckSlotSels[i] = sel.gameObject;
                sel.gameObject.SetActive(i == 0);
            }

            // C. 舞台底端左：深红漫画战力飘带（对标图3！） + 舞台底端右：5 枚圆形配色色点（即点即换 3D 车身烤漆！）
            Image pwrRib = ForestUiWidgets.MakeSlicedImage("TruckPowerRibbon", stagePage,
                ForestComicUiSkin.BattleDiagonalRibbon, new Color32(198, 42, 62, 236),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(14f, 14f), new Vector2(288f, 46f), false);
            pwrRib.type = Image.Type.Simple;
            ForestUiWidgets.MakeIcon("Fist", pwrRib.transform, ForestComicUiSkin.GetUiArt("ww_badge_power_fist"),
                new Vector2(26f, 0f), new Vector2(32f, 32f), anchor: new Vector2(0f, 0.5f));
            _wgTruckPowerRibbonTxt = ForestUiWidgets.MakeText("Val", pwrRib.transform, "1168", 22,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(52f, 0f), new Vector2(-58f, 0f), outline: true);
            _wgTruckPowerRibbonTxt.enableWordWrapping = false;
            _wgTruckPowerRibbonTxt.enableAutoSizing = true;
            _wgTruckPowerRibbonTxt.fontSizeMin = 14f;
            _wgTruckPowerRibbonTxt.fontSizeMax = 22f;

            _wgTruckTierRibbonTxt = ForestUiWidgets.MakeText("TierSub", stagePage, "一阶战车 · 装甲584 · 载重95", 14,
                new Color32(255, 232, 168, 255), TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(18f, 64f), new Vector2(320f, 22f), outline: true);

            // 右下 5 枚圆润实心烤漆配色按钮（实心色盘 + 高亮金环，点哪个色点 3D 战车立刻换漆！）
            for (int p = 0; p < 5; p++)
            {
                TruckPaintSkin skin = (TruckPaintSkin)p;
                float px = -244f + p * 54f;
                Image ring = ForestUiWidgets.MakeIcon("PaintDotRing_" + p, stagePage,
                    ForestComicUiSkin.SolidCircle, new Vector2(px, 14f), new Vector2(46f, 46f),
                    anchor: new Vector2(1f, 0f));
                ring.rectTransform.pivot = new Vector2(1f, 0f);
                ring.color = new Color32(28, 34, 48, 240);
                _wgPaintSwatchRings[p] = ring;

                Image dot = ForestUiWidgets.MakeIcon("DotFill_" + p, ring.transform,
                    ForestComicUiSkin.SolidCircle, Vector2.zero, new Vector2(36f, 36f), raycast: true);
                dot.color = ForestSurvivalSim.GetTruckPaintPrimaryColor(skin);
                _wgPaintSwatchImgs[p] = dot;

                var swBtn = dot.gameObject.AddComponent<Button>();
                swBtn.targetGraphic = dot;
                ForestUiWidgets.AttachButtonFeedback(swBtn, GameSfx.EquipWear, haptic: true);
                swBtn.onClick.AddListener(() =>
                {
                    if (_sim.TrySelectTruckPaint(skin, out string msg))
                    {
                        _cityArena?.RefreshTruckPaintSkin();
                        SyncGarage3DTruckVisuals(triggerUpgradeFx: true);
                        SpawnScreenCenterBanner(msg);
                    }
                    else
                    {
                        ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.10f);
                        SpawnScreenCenterBanner(msg);
                    }
                    RefreshWarGarageModal();
                });

                _wgPaintSwatchLbls[p] = ForestUiWidgets.MakeText("Lbl", dot.transform, "", 12, Color.white,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
                _wgPaintSwatchLbls[p].raycastTarget = false;
            }

            // --- D. 下半屏抽屉：只展示「当前选中的 1 个部位」，清晰无废话！ ---
            RectTransform drawerPage = ForestUiWidgets.Stretch("Tab0_TruckDrawer", drawerParent);
            _wgDrawerPages[0] = drawerPage.gameObject;

            // Mode A: 单个底盘核心 / 车尾地雷聚焦改装卡
            _wgTruckSingleModeGo = ForestUiWidgets.Stretch("TruckSingleModPanel", drawerPage).gameObject;

            Image infoCard = ForestUiWidgets.MakeSlicedImage("SingleInfoCard", _wgTruckSingleModeGo.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(704f, 148f), false);

            _wgSingleIconFrame = ForestUiWidgets.MakeSlicedImage("IconFr", infoCard.transform,
                ForestComicUiSkin.ClippedCardBlue, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(110f, 110f), false);
            _wgSingleIconImg = ForestUiWidgets.MakeIcon("Ico", _wgSingleIconFrame.transform,
                ForestComicUiSkin.GetArt("mod_ram_sawroller"), Vector2.zero, new Vector2(78f, 78f));

            _wgSingleNameTxt = ForestUiWidgets.MakeText("Name", infoCard.transform, "前置破障铲", 24,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(146f, -14f), new Vector2(-280f, 34f), outline: false);
            SetOutlineEnabled(_wgSingleNameTxt, false);

            _wgSingleLvTxt = ForestUiWidgets.MakeText("Lv", infoCard.transform, "Lv.1 / 5", 20,
                ForestComicUiSkin.AccentPurple, TextAnchor.UpperRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -16f), new Vector2(-160f, 30f), outline: false);
            SetOutlineEnabled(_wgSingleLvTxt, false);

            ForestUiWidgets.MakeRoundedProgressBar("LvProg", infoCard.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(146f, -52f), new Vector2(-168f, 18f),
                new Color32(250, 174, 42, 255), out _wgSingleProgFill, innerPad: 2f);

            _wgSingleStatTxt = ForestUiWidgets.MakeText("Stat", infoCard.transform, "", 18,
                new Color32(22, 134, 62, 255), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(146f, 40f), new Vector2(-168f, 28f), outline: false);
            SetOutlineEnabled(_wgSingleStatTxt, false);

            _wgSingleVisualHintTxt = ForestUiWidgets.MakeText("VisHint", infoCard.transform, "", 15,
                new Color32(48, 86, 178, 255), TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(146f, 12f), new Vector2(-168f, 24f), outline: false);
            SetOutlineEnabled(_wgSingleVisualHintTxt, false);

            BuildVisualCostChipRow(_wgTruckSingleModeGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0f, -206f),
                _wgSingleCostChips, _wgSingleCostIcons, _wgSingleCostTxts);

            Image singleMaxPill = ForestUiWidgets.MakeSlicedImage("SingleMaxBadge", _wgTruckSingleModeGo.transform,
                ForestComicUiSkin.WwSubPanel, new Color32(224, 248, 232, 255),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -206f), new Vector2(560f, 46f), false);
            TextMeshProUGUI singleMaxTxt = ForestUiWidgets.MakeText("Txt", singleMaxPill.transform,
                "★ 该部件已改装至顶阶 · 全套 3D 实装外挂已激活", 17,
                new Color32(20, 128, 58, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            SetOutlineEnabled(singleMaxTxt, false);
            _wgSingleMaxBadgeGo = singleMaxPill.gameObject;
            _wgSingleMaxBadgeGo.SetActive(false);

            Button singleActBtn = ForestUiWidgets.MakeJellyButton("BtnSingleModUpgrade", _wgTruckSingleModeGo.transform,
                ForestComicUiSkin.BtnGreen, "改装升级", 24,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(360f, 68f),
                OnSelectedTruckSingleUpgradeClicked, out _wgSingleActionLbl);
            _wgSingleActionBtnImg = singleActBtn.GetComponent<Image>();

            // Mode B: 车顶炮(3选1) / 侧翼刃(2选1) 视觉武器切换与升阶区
            _wgTruckWeaponModeGo = ForestUiWidgets.Stretch("TruckWeaponModPanel", drawerPage).gameObject;
            for (int w = 0; w < 3; w++)
            {
                int pickIdx = w;
                Image wc = ForestUiWidgets.MakeSlicedImage("WpnPick_" + w, _wgTruckWeaponModeGo.transform,
                    ForestComicUiSkin.WwLightSheet, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-224f + w * 224f, -12f), new Vector2(208f, 138f), true);
                _wgWpnPickGos[w] = wc.gameObject;
                _wgWpnPickFrames[w] = wc;
                var wBtn = wc.gameObject.AddComponent<Button>();
                wBtn.targetGraphic = wc;
                ForestUiWidgets.AttachButtonFeedback(wBtn, GameSfx.UiClick, haptic: false);
                wBtn.onClick.AddListener(() => OnTruckWeaponCardPicked(pickIdx));

                _wgWpnPickIcons[w] = ForestUiWidgets.MakeIcon("Ico", wc.transform,
                    ForestComicUiSkin.GetArt("mod_turret_mg"), new Vector2(0f, 20f), new Vector2(68f, 68f));
                _wgWpnPickNames[w] = ForestUiWidgets.MakeText("Nm", wc.transform, "双联机枪", 17,
                    ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 28f), new Vector2(-10f, 24f), outline: false);
                SetOutlineEnabled(_wgWpnPickNames[w], false);
                _wgWpnPickTags[w] = ForestUiWidgets.MakeText("Tag", wc.transform, "★已挂载 Lv.1", 14,
                    ForestComicUiSkin.AccentGreen, TextAnchor.LowerCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 6f), new Vector2(-10f, 20f), outline: false);
                SetOutlineEnabled(_wgWpnPickTags[w], false);

                Image wSel = ForestUiWidgets.MakeSlicedImage("Sel", wc.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), false);
                wSel.raycastTarget = false;
                _wgWpnPickSels[w] = wSel.gameObject;
            }

            _wgWpnSelectedStatTxt = ForestUiWidgets.MakeText("WpnStat", _wgTruckWeaponModeGo.transform, "", 16,
                ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -162f), new Vector2(-40f, 26f), outline: false);
            SetOutlineEnabled(_wgWpnSelectedStatTxt, false);

            BuildVisualCostChipRow(_wgTruckWeaponModeGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0f, -216f),
                _wgWpnCostChips, _wgWpnCostIcons, _wgWpnCostTxts);

            Image wpnMaxPill = ForestUiWidgets.MakeSlicedImage("WpnMaxBadge", _wgTruckWeaponModeGo.transform,
                ForestComicUiSkin.WwSubPanel, new Color32(224, 248, 232, 255),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -216f), new Vector2(540f, 44f), false);
            TextMeshProUGUI wpnMaxTxt = ForestUiWidgets.MakeText("Txt", wpnMaxPill.transform,
                "★ 该武装已升至顶阶 · 顶级火力与 3D 形态已激活", 17,
                new Color32(20, 128, 58, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            SetOutlineEnabled(wpnMaxTxt, false);
            _wgWpnMaxBadgeGo = wpnMaxPill.gameObject;
            _wgWpnMaxBadgeGo.SetActive(false);

            Button wpnActBtn = ForestUiWidgets.MakeJellyButton("BtnWpnAction", _wgTruckWeaponModeGo.transform,
                ForestComicUiSkin.BtnGreen, "武器升阶", 23,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(360f, 66f),
                OnSelectedTruckWeaponActionClicked, out _wgWpnActionLbl);
            _wgWpnActionBtnImg = wpnActBtn.GetComponent<Image>();

            _wgTruckWeaponModeGo.SetActive(false);
        }

        // ---------------------------------------------------------------------
        // TAB 1: 【车长装备 — 1:1 对标图3：居中巨幅实时 8 部件纸娃娃 + 环绕 2x3 装备格 + 4 文件夹抽屉】
        // ---------------------------------------------------------------------
        void BuildGarageTab1_LeaderAche(Transform stageParent, Transform drawerParent, Transform drawerRootForTabs)
        {
            RectTransform stagePage = ForestUiWidgets.Stretch("Tab1_LeaderStage", stageParent);
            _wgStagePages[1] = stagePage.gameObject;

            // A. 中左巨幅实时 8 部件骨骼纸娃娃阿澈（430 PPU 巨幅落地地毯聚光中心，1:1 对标图3英雄比例！）
            _wgLeaderBurstImg = ForestUiWidgets.MakeIcon("LeaderUpgradeBurst", stagePage, ForestComicUiSkin.Sunburst,
                new Vector2(-72f, 200f), new Vector2(420f, 420f), anchor: new Vector2(0.5f, 0.16f));
            _wgLeaderBurstImg.color = new Color(1f, 0.88f, 0.36f, 0f);

            Image rigShadow = ForestUiWidgets.MakeIcon("LeaderStageShadow", stagePage, ForestComicUiSkin.SoftGroundShadow,
                new Vector2(-72f, 0f), new Vector2(224f, 52f), anchor: new Vector2(0.5f, 0.16f));
            rigShadow.preserveAspect = false;
            rigShadow.color = new Color(0.05f, 0.04f, 0.08f, 0.56f);

            RectTransform rigDollRoot = ForestUiWidgets.MakeRect("LeaderPaperdollRoot", stagePage,
                new Vector2(0.5f, 0.16f), new Vector2(0.5f, 0.16f), new Vector2(0.5f, 0.5f),
                new Vector2(-72f, 0f), Vector2.zero);
            _wgLeaderRigBreather = rigDollRoot.gameObject.AddComponent<WwHeroIdleBreather>();
            _wgLeaderRigBreather.baseAnchoredPos = new Vector2(-72f, 0f);
            _wgLeaderRigBreather.hopHeight = 16f;
            BuildWardrobeLiveRigParts(rigDollRoot, uiPpu: 430f);

            // B. 最左侧 2 枚极简快捷挂槽（对标图3左翼【枪械】槽：绝技快捷格 + 随车副驾快捷格！）
            Image qSkill = ForestUiWidgets.MakeSlicedImage("QuickSkillSocket", stagePage,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(0f, 0.42f), new Vector2(0f, 0.42f), new Vector2(0f, 0.5f),
                new Vector2(14f, 52f), new Vector2(82f, 92f), true);
            var qsBtn = qSkill.gameObject.AddComponent<Button>();
            qsBtn.targetGraphic = qSkill;
            ForestUiWidgets.AttachButtonFeedback(qsBtn, GameSfx.UiClick, haptic: false);
            qsBtn.onClick.AddListener(() => SwitchLeaderSubTab(3));
            _wgLeaderQuickSkillIco = ForestUiWidgets.MakeIcon("Ico", qSkill.transform,
                ForestComicUiSkin.GetArt("ico_skill_thermobaric"), new Vector2(0f, 10f), new Vector2(54f, 54f));
            ForestUiWidgets.MakeText("Lbl", qSkill.transform, "绝技", 14, Color.white, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), Vector2.zero, outline: true);

            Image qCo = ForestUiWidgets.MakeSlicedImage("QuickCoDriverSocket", stagePage,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(0f, 0.42f), new Vector2(0f, 0.42f), new Vector2(0f, 0.5f),
                new Vector2(14f, -54f), new Vector2(82f, 92f), true);
            var qcBtn = qCo.gameObject.AddComponent<Button>();
            qcBtn.targetGraphic = qCo;
            ForestUiWidgets.AttachButtonFeedback(qcBtn, GameSfx.UiClick, haptic: false);
            qcBtn.onClick.AddListener(() => SwitchWarGarageTab(2));
            _wgLeaderQuickCoIco = ForestUiWidgets.MakeIcon("Ico", qCo.transform,
                ForestComicUiSkin.GetArt("bust_dachui"), new Vector2(0f, 10f), new Vector2(54f, 54f));
            ForestUiWidgets.MakeText("Lbl", qCo.transform, "副驾", 14, Color.white, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), Vector2.zero, outline: true);

            // C. 右侧 1:1 对标图3的 2×3 装备格矩阵（6 大特战装备环绕人物，底部深色名条+左上阶数徽标高对比！）
            string[] gearShortNames = { "护目镜", "防化服", "机械手", "越野靴", "战术带", "探测仪" };
            for (int g = 0; g < 6; g++)
            {
                int gIdx = g;
                int col = g % 2;
                int row = g / 2;
                float gx = -124f + col * 108f; // right-anchored: col0=-124, col1=-16 (size 100 -> spans -224..-16)
                float gy = 116f - row * 114f;

                Image slotFr = ForestUiWidgets.MakeSlicedImage("LdrEqSlot_" + g, stagePage,
                    ForestComicUiSkin.ClippedCardGrey, Color.white,
                    new Vector2(1f, 0.46f), new Vector2(1f, 0.46f), new Vector2(1f, 0.5f),
                    new Vector2(gx, gy), new Vector2(100f, 100f), true);
                _wgLdrSlotFrames[g] = slotFr;
                var sBtn = slotFr.gameObject.AddComponent<Button>();
                sBtn.targetGraphic = slotFr;
                ForestUiWidgets.AttachButtonFeedback(sBtn, GameSfx.UiClick, haptic: false);
                sBtn.onClick.AddListener(() =>
                {
                    _wgSelectedLeaderGear = gIdx;
                    if (_wgLeaderSubTab != 0) _wgLeaderSubTab = 0;
                    RefreshWarGarageModal();
                });

                _wgLdrSlotIcons[g] = ForestUiWidgets.MakeIcon("Ico", slotFr.transform,
                    ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderGearIconKey((LeaderGearSlot)g)),
                    new Vector2(0f, 5f), new Vector2(58f, 58f));

                Image tierPill = ForestUiWidgets.MakeSlicedImage("TierBg", slotFr.transform,
                    ForestComicUiSkin.SolidWhite, new Color32(16, 22, 34, 212),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(4f, -4f), new Vector2(46f, 20f), false);
                _wgLdrSlotTierTxts[g] = ForestUiWidgets.MakeText("Tier", tierPill.transform, "未装", 12,
                    ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, outline: true);

                Image gNmBar = ForestUiWidgets.MakeSlicedImage("NmBg", slotFr.transform,
                    ForestComicUiSkin.SolidWhite, new Color32(16, 22, 34, 214),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 4f), new Vector2(-8f, 22f), false);
                ForestUiWidgets.MakeText("Nm", gNmBar.transform, gearShortNames[g], 13,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, outline: true);

                Image dot = ForestUiWidgets.MakeIcon("UpDot", slotFr.transform, ForestComicUiSkin.RedDotBadge,
                    new Vector2(40f, 40f), new Vector2(22f, 22f));
                _wgLdrSlotDots[g] = dot.gameObject;
                dot.gameObject.SetActive(false);

                Image sel = ForestUiWidgets.MakeSlicedImage("Sel", slotFr.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f), false);
                sel.raycastTarget = false;
                _wgLdrSlotSels[g] = sel.gameObject;
                sel.gameObject.SetActive(g == 0);
            }

            // D. 舞台底端左：1:1 图3深红战力飘带 + 右侧当前装束快捷标签
            Image lPwrRib = ForestUiWidgets.MakeSlicedImage("LeaderPowerRibbon", stagePage,
                ForestComicUiSkin.BattleDiagonalRibbon, new Color32(198, 42, 62, 236),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(14f, 16f), new Vector2(352f, 46f), false);
            lPwrRib.type = Image.Type.Simple;
            ForestUiWidgets.MakeIcon("Fist", lPwrRib.transform, ForestComicUiSkin.GetUiArt("ww_badge_power_fist"),
                new Vector2(26f, 0f), new Vector2(32f, 32f), anchor: new Vector2(0f, 0.5f));
            _wgLeaderPowerRibbonTxt = ForestUiWidgets.MakeText("Val", lPwrRib.transform, "1168 · 抗毒 0%", 20,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(52f, 0f), new Vector2(-58f, 0f), outline: true);

            Image outfitChip = ForestUiWidgets.MakeSlicedImage("OutfitQuickChip", stagePage,
                ForestComicUiSkin.BattleDarkSquareBtn, new Color32(36, 44, 66, 228),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-16f, 16f), new Vector2(226f, 44f), true);
            var outBtn = outfitChip.gameObject.AddComponent<Button>();
            outBtn.targetGraphic = outfitChip;
            ForestUiWidgets.AttachButtonFeedback(outBtn, GameSfx.UiClick, haptic: false);
            outBtn.onClick.AddListener(() => SwitchLeaderSubTab(1));
            _wgLeaderOutfitChipTxt = ForestUiWidgets.MakeText("Lbl", outfitChip.transform, "羊羔绒装 ▶", 16,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, 0f), outline: true);

            // --- E. 下半屏抽屉：1:1 图3 顶部文件夹式 4 子页签 [装备 | 时装 | 天赋 | 绝技] ---
            RectTransform drawerPage = ForestUiWidgets.Stretch("Tab1_LeaderDrawer", drawerParent);
            _wgDrawerPages[1] = drawerPage.gameObject;

            string[] subNames = { "装备", "时装", "天赋", "绝技" };
            for (int st = 0; st < 4; st++)
            {
                int subIdx = st;
                Image stImg = ForestUiWidgets.MakeSlicedImage("LdrSubTab_" + st, drawerPage,
                    ForestComicUiSkin.SolidWhite, Color.white,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(18f + st * 144f, 0f), new Vector2(136f, 46f), true);
                _wgLdrSubTabImgs[st] = stImg;
                var stBtn = stImg.gameObject.AddComponent<Button>();
                stBtn.targetGraphic = stImg;
                ForestUiWidgets.AttachButtonFeedback(stBtn, GameSfx.UiClick, haptic: false);
                stBtn.onClick.AddListener(() => SwitchLeaderSubTab(subIdx));
                _wgLdrSubTabTxts[st] = ForestUiWidgets.MakeText("Lbl", stImg.transform, subNames[st], 19,
                    ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            }

            RectTransform subBodyRt = ForestUiWidgets.MakeRect("LeaderSubBody", drawerPage,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            subBodyRt.offsetMin = new Vector2(0f, 0f);
            subBodyRt.offsetMax = new Vector2(0f, -52f);

            // Sub 0: 选中装备的单槽聚焦打造/升阶卡
            _wgLdrSubPages[0] = ForestUiWidgets.Stretch("Sub0_GearDetail", subBodyRt).gameObject;
            Image gCard = ForestUiWidgets.MakeSlicedImage("GearInfoCard", _wgLdrSubPages[0].transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(704f, 138f), false);

            _wgLdrGearDetailFrame = ForestUiWidgets.MakeSlicedImage("IconFr", gCard.transform,
                ForestComicUiSkin.ClippedCardBlue, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(104f, 104f), false);
            _wgLdrGearDetailIco = ForestUiWidgets.MakeIcon("Ico", _wgLdrGearDetailFrame.transform,
                ForestComicUiSkin.GetArt("ico_ldr_goggles"), Vector2.zero, new Vector2(74f, 74f));

            _wgLdrGearDetailNameTxt = ForestUiWidgets.MakeText("Name", gCard.transform, "制式战术护目镜", 22,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(138f, -12f), new Vector2(-260f, 30f), outline: false);
            SetOutlineEnabled(_wgLdrGearDetailNameTxt, false);

            _wgLdrGearDetailTierTxt = ForestUiWidgets.MakeText("Tier", gCard.transform, "T1 / T4", 19,
                ForestComicUiSkin.AccentPurple, TextAnchor.UpperRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -14f), new Vector2(-160f, 28f), outline: false);
            SetOutlineEnabled(_wgLdrGearDetailTierTxt, false);

            ForestUiWidgets.MakeRoundedProgressBar("TierProg", gCard.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(138f, -48f), new Vector2(-160f, 16f),
                new Color32(82, 198, 122, 255), out _wgLdrGearDetailProgFill, innerPad: 2f);

            _wgLdrGearDetailStatTxt = ForestUiWidgets.MakeText("Stat", gCard.transform, "", 18,
                new Color32(22, 134, 62, 255), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(138f, 36f), new Vector2(-160f, 26f), outline: false);
            SetOutlineEnabled(_wgLdrGearDetailStatTxt, false);

            _wgLdrGearDetailHintTxt = ForestUiWidgets.MakeText("Hint", gCard.transform, "★ 打造升阶自动同步升级阿澈穿戴外观", 14,
                new Color32(48, 86, 178, 255), TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(138f, 10f), new Vector2(-160f, 22f), outline: false);
            SetOutlineEnabled(_wgLdrGearDetailHintTxt, false);

            BuildVisualCostChipRow(_wgLdrSubPages[0].transform,
                new Vector2(0.5f, 1f), new Vector2(0f, -184f),
                _wgLdrGearCostChips, _wgLdrGearCostIcons, _wgLdrGearCostTxts);

            Button gearActBtn = ForestUiWidgets.MakeJellyButton("BtnLeaderGearAct", _wgLdrSubPages[0].transform,
                ForestComicUiSkin.BtnGreen, "升阶强化", 23,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(360f, 64f),
                () =>
                {
                    LeaderGearSlot sl = (LeaderGearSlot)_wgSelectedLeaderGear;
                    bool ok = _sim.TryUpgradeLeaderGear(sl, out string m);
                    if (ok) TriggerLeaderVisualUpgradeFx();
                    if (!string.IsNullOrEmpty(m)) SpawnScreenCenterBanner(m);
                    RefreshWarGarageModal();
                }, out _wgLdrGearDetailBtnLbl);
            _wgLdrGearDetailBtnImg = gearActBtn.GetComponent<Image>();

            // Sub 1: 时装衣橱（上排 3 套可视化整装头像卡 + 下排 4 部位自由混搭图标卡！）
            _wgLdrSubPages[1] = ForestUiWidgets.Stretch("Sub1_Wardrobe", subBodyRt).gameObject;
            string[] suitNames = { "逃难初装", "羊羔绒装", "囤货王甲" };
            string[] suitBustKeys = { "bust_leader", "bust_leader_t1", "bust_leader_t2" };
            for (int st = 0; st < 3; st++)
            {
                OutfitTier tier = (OutfitTier)st;
                Image sc = ForestUiWidgets.MakeSlicedImage("SuitCard_" + st, _wgLdrSubPages[1].transform,
                    ForestComicUiSkin.WwLightSheet, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-224f + st * 224f, -10f), new Vector2(208f, 152f), true);
                _wgSuitCardFrames[st] = sc;
                var sBtn = sc.gameObject.AddComponent<Button>();
                sBtn.targetGraphic = sc;
                ForestUiWidgets.AttachButtonFeedback(sBtn, GameSfx.EquipWear, haptic: true);
                sBtn.onClick.AddListener(() =>
                {
                    if (!_sim.IsLeaderOutfitTierUnlocked(tier))
                    {
                        ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.10f);
                        SpawnScreenCenterBanner(tier == OutfitTier.Reinforced
                            ? "累计打造或升阶 2 阶车长装备即可解锁【羊羔绒装】！"
                            : "累计打造或升阶 8 阶车长装备即可解锁【囤货王甲】！");
                        return;
                    }
                    _sim.EquipLeaderSuit(tier, manual: true);
                    TriggerLeaderVisualUpgradeFx();
                    RefreshWarGarageModal();
                });

                Image bFr = ForestUiWidgets.MakeSlicedImage("BustFr", sc.transform,
                    st == 2 ? ForestComicUiSkin.ClippedCardOrange : (st == 1 ? ForestComicUiSkin.ClippedCardPurple : ForestComicUiSkin.ClippedCardBlue),
                    Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f), new Vector2(82f, 82f), false);
                ForestUiWidgets.MakeIcon("Bust", bFr.transform, ForestComicUiSkin.GetArt(suitBustKeys[st], ForestComicUiSkin.GetArt("bust_leader")),
                    Vector2.zero, new Vector2(70f, 70f));

                TextMeshProUGUI sn = ForestUiWidgets.MakeText("Nm", sc.transform, suitNames[st], 17,
                    ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 30f), new Vector2(-10f, 24f), outline: false);
                SetOutlineEnabled(sn, false);

                _wgSuitCardTags[st] = ForestUiWidgets.MakeText("Tag", sc.transform, "点击换装", 14,
                    ForestComicUiSkin.AccentGreen, TextAnchor.LowerCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 8f), new Vector2(-10f, 20f), outline: false);
                SetOutlineEnabled(_wgSuitCardTags[st], false);

                Image sel = ForestUiWidgets.MakeSlicedImage("Sel", sc.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), false);
                sel.raycastTarget = false;
                _wgSuitCardSels[st] = sel.gameObject;
            }

            string[] mixSlotLabels = { "头饰", "胸甲", "战靴", "兵刃" };
            string[] mixIcons = { "ico_gear_goggles", "ico_gear_armor", "ico_gear_boots", "ico_gear_weapon" };
            for (int sl = 0; sl < 4; sl++)
            {
                PuppetEquipSlot eqSlot = (PuppetEquipSlot)sl;
                Image mc = ForestUiWidgets.MakeSlicedImage("MixPart_" + sl, _wgLdrSubPages[1].transform,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(-261f + sl * 174f, 16f), new Vector2(164f, 132f), true);
                _wgMixSlotFrames[sl] = mc;
                var mBtn = mc.gameObject.AddComponent<Button>();
                mBtn.targetGraphic = mc;
                ForestUiWidgets.AttachButtonFeedback(mBtn, GameSfx.EquipWear, haptic: true);
                mBtn.onClick.AddListener(() =>
                {
                    _sim.CycleLeaderSlotTier(eqSlot);
                    TriggerLeaderVisualUpgradeFx();
                    RefreshWarGarageModal();
                });

                ForestUiWidgets.MakeIcon("Ico", mc.transform, ForestComicUiSkin.GetArt(mixIcons[sl], ForestComicUiSkin.GetArt("ico_armor")),
                    new Vector2(0f, 22f), new Vector2(54f, 54f));
                TextMeshProUGUI ml = ForestUiWidgets.MakeText("Slot", mc.transform, mixSlotLabels[sl], 14,
                    ForestComicUiSkin.InkMuted, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 34f), new Vector2(-8f, 20f), outline: false);
                SetOutlineEnabled(ml, false);
                _wgMixSlotItemTxts[sl] = ForestUiWidgets.MakeText("Item", mc.transform, "", 15,
                    ForestComicUiSkin.InkDark, TextAnchor.LowerCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 10f), new Vector2(-8f, 22f), outline: false);
                SetOutlineEnabled(_wgMixSlotItemTxts[sl], false);
            }

            // Sub 2: 三系车长天赋（3 列竖向清爽视觉卡，一目了然！）
            _wgLdrSubPages[2] = ForestUiWidgets.Stretch("Sub2_Talents", subBodyRt).gameObject;
            string[] tIcons = { "ico_skill_thermobaric", "orb_tesla_storm", "orb_mega_magnet" };
            for (int b = 0; b < 3; b++)
            {
                int br = b;
                Image tc = ForestUiWidgets.MakeSlicedImage("TalentCard_" + b, _wgLdrSubPages[2].transform,
                    ForestComicUiSkin.WwLightSheet, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-230f + b * 230f, 0f), new Vector2(216f, 296f), false);

                Image icoFr = ForestUiWidgets.MakeSlicedImage("IcoFr", tc.transform,
                    ForestComicUiSkin.ClippedCardPurple, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -14f), new Vector2(82f, 82f), false);
                ForestUiWidgets.MakeIcon("Ico", icoFr.transform, ForestComicUiSkin.GetArt(tIcons[b]), Vector2.zero, new Vector2(58f, 58f));

                _wgTalentTitleTxts[b] = ForestUiWidgets.MakeText("Title", tc.transform, "", 18,
                    ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -104f), new Vector2(-12f, 26f), outline: false);
                SetOutlineEnabled(_wgTalentTitleTxts[b], false);

                _wgTalentLvTxts[b] = ForestUiWidgets.MakeText("Lv", tc.transform, "Lv.0 / 10", 15,
                    ForestComicUiSkin.AccentPurple, TextAnchor.MiddleCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -132f), new Vector2(-12f, 22f), outline: false);
                SetOutlineEnabled(_wgTalentLvTxts[b], false);

                _wgTalentDescTxts[b] = ForestUiWidgets.MakeText("Desc", tc.transform, "", 14,
                    new Color32(22, 134, 62, 255), TextAnchor.MiddleCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -158f), new Vector2(-16f, 52f), outline: false);
                SetOutlineEnabled(_wgTalentDescTxts[b], false);

                Button tBtn = ForestUiWidgets.MakeJellyButton("BtnTal_" + b, tc.transform, ForestComicUiSkin.BtnGreen, "升级", 16,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(180f, 54f),
                    () =>
                    {
                        bool ok = _sim.TryUpgradeLeaderTalent(br, out string m);
                        if (ok) TriggerLeaderVisualUpgradeFx();
                        if (!string.IsNullOrEmpty(m)) SpawnScreenCenterBanner(m);
                        RefreshWarGarageModal();
                    }, out _wgTalentBtnLbls[b]);
                _wgTalentBtnImgs[b] = tBtn.GetComponent<Image>();
            }

            // Sub 3: 3 枚车长主动绝技（3 列可视化漫画大卡，一键切换！）
            _wgLdrSubPages[3] = ForestUiWidgets.Stretch("Sub3_ActiveSkills", subBodyRt).gameObject;
            for (int s = 0; s < 3; s++)
            {
                LeaderActiveSkillId skId = (LeaderActiveSkillId)s;
                Image sc = ForestUiWidgets.MakeSlicedImage("SkillCard_" + s, _wgLdrSubPages[3].transform,
                    ForestComicUiSkin.WwLightSheet, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-230f + s * 230f, 0f), new Vector2(216f, 296f), true);
                _wgSkillPickCards[s] = sc;
                var sBtn = sc.gameObject.AddComponent<Button>();
                sBtn.targetGraphic = sc;
                ForestUiWidgets.AttachButtonFeedback(sBtn, GameSfx.EquipWear, haptic: true);
                sBtn.onClick.AddListener(() =>
                {
                    _sim.SelectedLeaderSkill = skId;
                    TriggerLeaderVisualUpgradeFx();
                    SpawnScreenCenterBanner($"车长主动绝技已切换为【{ForestSurvivalSim.GetLeaderSkillName(skId)}】");
                    RefreshWarGarageModal();
                });

                Image sFr = ForestUiWidgets.MakeSlicedImage("IcoFr", sc.transform,
                    ForestComicUiSkin.ClippedCardOrange, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -18f), new Vector2(92f, 92f), false);
                ForestUiWidgets.MakeIcon("Ico", sFr.transform, ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderSkillIconKey(skId)),
                    Vector2.zero, new Vector2(68f, 68f));

                TextMeshProUGUI sNm = ForestUiWidgets.MakeText("Nm", sc.transform, ForestSurvivalSim.GetLeaderSkillName(skId), 18,
                    ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -120f), new Vector2(-12f, 28f), outline: false);
                SetOutlineEnabled(sNm, false);

                TextMeshProUGUI sDesc = ForestUiWidgets.MakeText("Desc", sc.transform, ForestSurvivalSim.GetLeaderSkillShortDesc(skId), 14,
                    ForestComicUiSkin.InkMuted, TextAnchor.UpperCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -152f), new Vector2(-18f, 72f), outline: false);
                SetOutlineEnabled(sDesc, false);

                _wgSkillPickTagTxts[s] = ForestUiWidgets.MakeText("Tag", sc.transform, "★已装备", 17,
                    ForestComicUiSkin.AccentGreen, TextAnchor.LowerCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 18f), new Vector2(-12f, 28f), outline: false);
                SetOutlineEnabled(_wgSkillPickTagTxts[s], false);

                Image sSel = ForestUiWidgets.MakeSlicedImage("Sel", sc.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), false);
                sSel.raycastTarget = false;
                _wgSkillPickSels[s] = sSel.gameObject;
            }
        }

        void BuildWardrobeLiveRigParts(RectTransform rigRoot, float uiPpu = 172f)
        {
            float cellSz = 320f * (uiPpu / 256f);

            Vector2[] worldOffsets =
            {
                new Vector2( 0.028f,  0.34f), // 0: LegFar
                new Vector2( 0.075f,  0.51f), // 1: ArmFar
                new Vector2(-0.026f,  0.34f), // 2: LegNear
                new Vector2( 0.000f,  0.31f), // 3: Torso
                new Vector2(-0.045f,  0.69f), // 4: AccTail
                new Vector2( 0.015f,  0.55f), // 5: Head
                new Vector2(-0.0095f, 0.307f),// 6: Tool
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

        // ---------------------------------------------------------------------
        // TAB 2: 【英雄副驾 — 统一暗屋聚光全身展台 + 下方清爽英雄列表】
        // ---------------------------------------------------------------------
        void BuildGarageTab2_CoDriver(Transform stageParent, Transform drawerParent)
        {
            RectTransform stagePage = ForestUiWidgets.Stretch("Tab2_CoDriverStage", stageParent);
            _wgStagePages[2] = stagePage.gameObject;

            Image sh = ForestUiWidgets.MakeIcon("CoShadow", stagePage, ForestComicUiSkin.SoftGroundShadow,
                new Vector2(-148f, 0f), new Vector2(226f, 52f), anchor: new Vector2(0.5f, 0.16f));
            sh.preserveAspect = false;
            sh.color = new Color(0.05f, 0.04f, 0.08f, 0.56f);

            _wgCoStageFullBodyImg = ForestUiWidgets.MakeIcon("CoFullBody", stagePage,
                GetEconArt("fullbody_dachui", ForestComicUiSkin.GetArt("bust_dachui")),
                new Vector2(-148f, 194f), new Vector2(368f, 412f), anchor: new Vector2(0.5f, 0.16f));
            _wgCoStageFullBodyImg.preserveAspect = true;

            Image infoGlass = ForestUiWidgets.MakeSlicedImage("CoInfoGlass", stagePage,
                ForestComicUiSkin.BattleGlassPanel, Color.white,
                new Vector2(1f, 0.44f), new Vector2(1f, 0.44f), new Vector2(1f, 0.5f),
                new Vector2(-18f, 0f), new Vector2(368f, 224f), false);

            _wgCoStageFactionIco = ForestUiWidgets.MakeIcon("Fac", infoGlass.transform,
                ForestComicUiSkin.GetArt("ico_faction_iron"),
                new Vector2(36f, -34f), new Vector2(44f, 44f), anchor: new Vector2(0f, 1f));
            _wgCoStageNameTxt = ForestUiWidgets.MakeText("Name", infoGlass.transform, "大锤", 24,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(68f, -14f), new Vector2(-84f, 38f), outline: true);
            _wgCoStageSkillTxt = ForestUiWidgets.MakeText("Skill", infoGlass.transform, "铁壁死守", 18,
                new Color32(134, 252, 178, 255), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -66f), new Vector2(-36f, 28f), outline: true);
            _wgCoStageStatTxt = ForestUiWidgets.MakeText("Stat", infoGlass.transform, "", 16,
                new Color32(232, 240, 255, 245), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -100f), new Vector2(-36f, 108f), outline: false);
            SetOutlineEnabled(_wgCoStageStatTxt, false);
            _wgCoStageStatTxt.lineSpacing = 1.32f;

            RectTransform drawerPage = ForestUiWidgets.Stretch("Tab2_CoDriverDrawer", drawerParent);
            _wgDrawerPages[2] = drawerPage.gameObject;

            RectTransform scrollContent = MakeVerticalScrollArea("CoDriverHeroScroll", drawerPage,
                new Vector2(0f, 0f), new Vector2(716f, 368f), 9 * 92f + 16f);

            for (int i = 0; i < 9; i++)
            {
                int hIdx = i;
                float y = -8f - i * 92f;
                Image row = ForestUiWidgets.MakeSlicedImage("CoHeroRow_" + i, scrollContent, ForestComicUiSkin.WwLightSheet, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(692f, 84f), false);
                _wgCoHeroRows[i] = row.gameObject;

                Image frame = ForestUiWidgets.MakeSlicedImage("Frame", row.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(66f, 66f), false);
                _wgCoHeroPortraits[i] = ForestUiWidgets.MakeIcon("Bust", frame.transform, ForestComicUiSkin.GetArt("bust_dachui"), Vector2.zero, new Vector2(58f, 58f));
                _wgCoHeroFactionIcons[i] = ForestUiWidgets.MakeIcon("Fac", frame.transform, ForestComicUiSkin.GetArt("ico_faction_iron"), new Vector2(-22f, 22f), new Vector2(24f, 24f));

                _wgCoHeroNameTxts[i] = ForestUiWidgets.MakeText("Name", row.transform, "", 18, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(92f, -10f), new Vector2(-236f, 26f), outline: false);
                SetOutlineEnabled(_wgCoHeroNameTxts[i], false);
                _wgCoHeroBonusTxts[i] = ForestUiWidgets.MakeText("Bonus", row.transform, "", 14, ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(92f, 10f), new Vector2(-236f, 34f), outline: false);
                SetOutlineEnabled(_wgCoHeroBonusTxts[i], false);
                _wgCoHeroBonusTxts[i].richText = true;

                Button btn = ForestUiWidgets.MakeJellyButton("BtnPick_" + i, row.transform, ForestComicUiSkin.BtnBlue, "设为副驾", 16,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(132f, 52f),
                    () => OnPickCoDriverHeroClicked(hIdx), out _wgCoHeroBtnLbls[i]);
                _wgCoHeroBtnImgs[i] = btn.GetComponent<Image>();
            }
        }

        // ---------------------------------------------------------------------
        // 3D 展车与实时视觉反馈控制器
        // ---------------------------------------------------------------------
        void EnsureGarage3DTruckRig()
        {
            int curTier = _sim.TotalTruckModLevel >= 24 ? 3
                        : (_sim.TotalTruckModLevel >= 16 ? 2
                        : (_sim.TotalTruckModLevel >= 8 ? 1 : 0));
            TruckTurretType curTurret = _sim.EquippedTurret;
            TruckSideWeaponType curSide = _sim.EquippedSideWeapon;

            bool needRebuild = _garageTruckRig == null
                            || _garageTruckRig.OutputRenderTexture == null
                            || curTier != _wgTruckCachedTier
                            || curTurret != _wgTruckCachedTurret
                            || curSide != _wgTruckCachedSide;

            if (needRebuild)
            {
                if (_garageTruckRig == null) _garageTruckRig = new ForestCityToonTruckRig();
                _garageTruckRig.BuildForGarageShowcase(
                    curTier,
                    _sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam],
                    curTurret,
                    curSide,
                    _sim.SelectedTruckPaint);
                _wgTruckCachedTier = curTier;
                _wgTruckCachedTurret = curTurret;
                _wgTruckCachedSide = curSide;

                if (_wgTruck3DRawImg != null && _garageTruckRig.OutputRenderTexture != null)
                {
                    if (_garageTruckUiMat == null)
                        _garageTruckUiMat = _garageTruckRig.CreatePremulUiMaterial();
                    _wgTruck3DRawImg.material = _garageTruckUiMat;
                    _wgTruck3DRawImg.texture = _garageTruckRig.OutputRenderTexture;
                    _wgTruck3DRawImg.gameObject.SetActive(true);
                    if (_wgTruckFallbackImg != null) _wgTruckFallbackImg.gameObject.SetActive(false);
                }
            }
            _garageTruckRig?.SetCameraEnabled(_warGarageModal != null && _warGarageModal.activeSelf && _wgActiveTab == 0);
        }

        void SyncGarage3DTruckVisuals(bool triggerUpgradeFx)
        {
            EnsureGarage3DTruckRig();
            if (_garageTruckRig == null) return;
            int eqTurretLv = _sim.TruckTurretLvs[Mathf.Clamp((int)_sim.EquippedTurret, 0, 2)];
            _garageTruckRig.ApplyGarageModLevels(
                _sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam],
                _sim.TruckChassisLvs[(int)TruckChassisSlot.BodyArmor],
                _sim.TruckChassisLvs[(int)TruckChassisSlot.TurboEngine],
                _sim.TruckChassisLvs[(int)TruckChassisSlot.CargoMagnet],
                eqTurretLv,
                _sim.TruckRearMineLv,
                _sim.SelectedTruckPaint);

            if (triggerUpgradeFx)
            {
                _garageTruckRig.TriggerPowerUpPulse(new Color(1f, 0.90f, 0.36f, 0.82f), 0.22f, 0.44f);
                _garageTruckRig.TriggerCargoSlamDip(0.16f);
                _wgTruckBurstTimer = 0.48f;
            }
        }

        void TriggerLeaderVisualUpgradeFx()
        {
            _wgLeaderBurstTimer = 0.48f;
            _wgLeaderRigBreather?.TriggerHop();
        }

        void OnWarGarageClosed()
        {
            _garageTruckRig?.SetCameraEnabled(false);
        }

        void DisposeGarage3DTruckRig()
        {
            if (_garageTruckRig != null)
            {
                _garageTruckRig.Cleanup();
                _garageTruckRig = null;
            }
            if (_garageTruckUiMat != null)
            {
                Destroy(_garageTruckUiMat);
                _garageTruckUiMat = null;
            }
        }

        void TickWarGarageShowcase(float dt)
        {
            if (_warGarageModal == null || !_warGarageModal.activeSelf) return;

            if (_wgActiveTab == 0 && _garageTruckRig != null)
            {
                if (_wgTruckAutoTargetYaw && !_wgTruckDragging)
                {
                    _wgTruckYawDeg = Mathf.LerpAngle(_wgTruckYawDeg, _wgTruckTargetYawDeg, Mathf.Min(1f, dt * 6.5f));
                    if (Mathf.Abs(Mathf.DeltaAngle(_wgTruckYawDeg, _wgTruckTargetYawDeg)) < 0.6f)
                        _wgTruckAutoTargetYaw = false;
                }
                else if (!_wgTruckDragging)
                {
                    if (_wgTruckPauseSpinTimer > 0f)
                        _wgTruckPauseSpinTimer = Mathf.Max(0f, _wgTruckPauseSpinTimer - dt);
                    else
                        _wgTruckYawDeg = (_wgTruckYawDeg + dt * 6.5f) % 360f;
                }
                _garageTruckRig.SyncGarageShowcaseFrame(dt, _wgTruckYawDeg);
            }

            if (_wgTruckBurstImg != null)
            {
                if (_wgTruckBurstTimer > 0f)
                {
                    _wgTruckBurstTimer = Mathf.Max(0f, _wgTruckBurstTimer - dt);
                    float t = _wgTruckBurstTimer / 0.48f;
                    _wgTruckBurstImg.color = new Color(1f, 0.88f, 0.38f, t * 0.65f);
                    _wgTruckBurstImg.rectTransform.localScale = Vector3.one * (0.85f + (1f - t) * 0.35f);
                    _wgTruckBurstImg.rectTransform.Rotate(0f, 0f, 75f * dt);
                }
                else if (_wgTruckBurstImg.color.a > 0.001f)
                {
                    _wgTruckBurstImg.color = new Color(1f, 0.88f, 0.38f, 0f);
                }
            }

            if (_wgLeaderBurstImg != null)
            {
                if (_wgLeaderBurstTimer > 0f)
                {
                    _wgLeaderBurstTimer = Mathf.Max(0f, _wgLeaderBurstTimer - dt);
                    float t = _wgLeaderBurstTimer / 0.48f;
                    _wgLeaderBurstImg.color = new Color(1f, 0.88f, 0.38f, t * 0.65f);
                    _wgLeaderBurstImg.rectTransform.localScale = Vector3.one * (0.85f + (1f - t) * 0.35f);
                    _wgLeaderBurstImg.rectTransform.Rotate(0f, 0f, 75f * dt);
                }
                else if (_wgLeaderBurstImg.color.a > 0.001f)
                {
                    _wgLeaderBurstImg.color = new Color(1f, 0.88f, 0.38f, 0f);
                }
            }
        }

        void SelectTruckModSlot(int slotIdx)
        {
            _wgSelectedTruckSlot = Mathf.Clamp(slotIdx, 0, 6);
            if (_wgSelectedTruckSlot == 4)
                _wgSelectedTurretIdx = Mathf.Clamp((int)_sim.EquippedTurret, 0, 2);
            else if (_wgSelectedTruckSlot == 5)
                _wgSelectedSideIdx = _sim.EquippedSideWeapon == TruckSideWeaponType.Flamethrower ? 1 : 0;

            // 点选不同改装槽，3D 展车自动丝滑转向最佳观赏视角（正前 3/4、侧翼、尾箱等），并停驻 3.5s 供细赏！
            float[] bestYaws = { 148f, 112f, 132f, 38f, 152f, 104f, 22f };
            _wgTruckTargetYawDeg = bestYaws[_wgSelectedTruckSlot];
            _wgTruckAutoTargetYaw = true;
            _wgTruckPauseSpinTimer = 3.5f;
            RefreshWarGarageModal();
        }

        void OnTruckWeaponCardPicked(int pickIdx)
        {
            if (_wgSelectedTruckSlot == 4)
            {
                _wgSelectedTurretIdx = Mathf.Clamp(pickIdx, 0, 2);
                TruckTurretType t = (TruckTurretType)_wgSelectedTurretIdx;
                if (_sim.TruckTurretLvs[_wgSelectedTurretIdx] > 0 && _sim.EquippedTurret != t)
                {
                    if (_sim.TryUpgradeOrEquipTurret(t, upgradeOnly: false, out string msg))
                    {
                        ForestAudioManager.Play(GameSfx.EquipWear, 0.85f, 0.04f, 0.08f);
                        SyncGarage3DTruckVisuals(triggerUpgradeFx: true);
                        if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
                    }
                }
            }
            else if (_wgSelectedTruckSlot == 5)
            {
                _wgSelectedSideIdx = Mathf.Clamp(pickIdx, 0, 1);
                TruckSideWeaponType sw = _wgSelectedSideIdx == 0 ? TruckSideWeaponType.Buzzsaw : TruckSideWeaponType.Flamethrower;
                if (_sim.TruckSideWeaponLvs[(int)sw] > 0 && _sim.EquippedSideWeapon != sw)
                {
                    if (_sim.TryUpgradeOrEquipSideWeapon(sw, upgradeOnly: false, out string msg))
                    {
                        ForestAudioManager.Play(GameSfx.EquipWear, 0.85f, 0.04f, 0.08f);
                        SyncGarage3DTruckVisuals(triggerUpgradeFx: true);
                        if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
                    }
                }
            }
            RefreshWarGarageModal();
        }

        void OnSelectedTruckSingleUpgradeClicked()
        {
            bool ok;
            string msg;
            if (_wgSelectedTruckSlot < 4)
                ok = _sim.TryUpgradeTruckChassis((TruckChassisSlot)_wgSelectedTruckSlot, out msg);
            else
                ok = _sim.TryUpgradeRearMine(out msg);

            ForestAudioManager.Play(ok ? GameSfx.EquipWear : GameSfx.UiError, 0.85f, 0.04f, 0.08f);
            if (ok) SyncGarage3DTruckVisuals(triggerUpgradeFx: true);
            if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
            RefreshWarGarageModal();
        }

        void OnSelectedTruckWeaponActionClicked()
        {
            int wIdx = _wgSelectedTruckSlot == 4 ? _wgSelectedTurretIdx : (3 + _wgSelectedSideIdx);
            OnGarageWeaponActionClicked(wIdx);
        }

        void SwitchLeaderSubTab(int subIdx)
        {
            _wgLeaderSubTab = Mathf.Clamp(subIdx, 0, 3);
            RefreshWarGarageModal();
        }

        public void OpenWarGarageModal(int tabIdx = 0)
        {
            CloseAllModals();
            _warGarageModal.SetActive(true);
            SwitchWarGarageTab(tabIdx);
        }

        void SwitchWarGarageTab(int tabIdx)
        {
            _wgActiveTab = Mathf.Clamp(tabIdx, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                if (_wgStagePages[i] != null) _wgStagePages[i].SetActive(i == _wgActiveTab);
                if (_wgDrawerPages[i] != null) _wgDrawerPages[i].SetActive(i == _wgActiveTab);
                if (_wgTabBtnImgs[i] != null)
                {
                    bool act = i == _wgActiveTab;
                    _wgTabBtnImgs[i].sprite = act ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BattleDarkSquareBtn;
                    _wgTabBtnImgs[i].color = act ? Color.white : new Color32(210, 220, 240, 230);
                }
            }
            if (_wgStageBgImg != null)
                _wgStageBgImg.color = _wgActiveTab == 0 ? new Color32(218, 228, 246, 255) : Color.white;

            if (_wgActiveTab == 0)
                SyncGarage3DTruckVisuals(triggerUpgradeFx: false);
            else
                _garageTruckRig?.SetCameraEnabled(false);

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
            if (ok) SyncGarage3DTruckVisuals(triggerUpgradeFx: true);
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
            SpawnScreenCenterBanner($"已指派【{h.name}】担任随车副驾驶！");
            RefreshWarGarageModal();
        }

        static string GetTruckModVisualFeedbackHint(int slotIdx, int curLv)
        {
            switch (slotIdx)
            {
                case 0: return curLv < 2 ? "★ Lv.2 解锁实车外挂：3D 黄金破障尖刺铲" : "★ 3D 破障尖刺铲已实装，升阶持续加宽加厚！";
                case 1: return curLv < 2 ? "★ Lv.2 解锁实车外挂：3D 侧裙重甲与防爆护架" : "★ 3D 防爆重甲已实装，总改装达标解锁高阶车型！";
                case 2: return curLv < 2 ? "★ Lv.2 解锁实车外挂：3D 涡轮双排气管与进气口" : "★ 3D 涡轮增压排气管已实装，引擎马力视觉拉满！";
                case 3: return "★ 升级实时增加车尾货斗 3D 补给箱与水桶堆叠层数！";
                default: return curLv < 1 ? "★ 研发后立即在车尾加装 3D 感应阔剑地雷发射舱！" : "★ 3D 车尾布雷舱已实装，升阶扩大威慑范围！";
            }
        }

        void RefreshWarGarageModal()
        {
            if (_warGarageModal == null || !_warGarageModal.activeSelf) return;

            if (_wgTopResVals[0] != null) _wgTopResVals[0].text = FormatEconCount(_sim.Coins);
            if (_wgTopResVals[1] != null) _wgTopResVals[1].text = FormatEconCount(_sim.Get(SurvRes.Scrap));
            if (_wgTopResVals[2] != null) _wgTopResVals[2].text = FormatEconCount(_sim.Get(SurvRes.Parts));
            if (_wgTopResVals[3] != null) _wgTopResVals[3].text = FormatEconCount(_sim.Get(SurvRes.MutantChip));
            if (_wgBottomScoreTxt != null) _wgBottomScoreTxt.text = $"战车总评 {_sim.WarTruckTotalPowerScore}";

            // === TAB 0: 战车改装刷新 ===
            if (_wgActiveTab == 0)
            {
                SyncGarage3DTruckVisuals(triggerUpgradeFx: false);

                string tierTag = _sim.TotalTruckModLevel >= 24 ? "四阶堡垒"
                               : (_sim.TotalTruckModLevel >= 16 ? "三阶重装"
                               : (_sim.TotalTruckModLevel >= 8 ? "二阶装甲" : "一阶战车"));
                if (_wgTruckPowerRibbonTxt != null)
                    _wgTruckPowerRibbonTxt.text = $"{_sim.WarTruckTotalPowerScore}";
                if (_wgTruckTierRibbonTxt != null)
                    _wgTruckTierRibbonTxt.text = $"{tierTag} Lv.{_sim.TotalTruckModLevel} · 装甲 {_sim.TruckMaxHp} · 载重 {_sim.TruckMaxCargo}";

                // 刷新 5 枚圆形车身配色按钮
                for (int p = 0; p < 5; p++)
                {
                    TruckPaintSkin sk = (TruckPaintSkin)p;
                    bool unlocked = _sim.IsTruckPaintUnlocked(sk);
                    bool selected = _sim.SelectedTruckPaint == sk;
                    if (_wgPaintSwatchRings[p] != null)
                        _wgPaintSwatchRings[p].color = selected ? new Color32(255, 224, 72, 255) : new Color32(28, 34, 48, 220);
                    if (_wgPaintSwatchImgs[p] != null)
                        _wgPaintSwatchImgs[p].color = unlocked ? ForestSurvivalSim.GetTruckPaintPrimaryColor(sk) : new Color32(102, 110, 122, 220);
                    if (_wgPaintSwatchLbls[p] != null)
                        _wgPaintSwatchLbls[p].text = unlocked ? (selected ? "✓" : "") : $"Lv.{ForestSurvivalSim.GetTruckPaintUnlockModLv(sk)}";
                }

                // 刷新左右 7 枚环绕改装槽
                for (int i = 0; i < 7; i++)
                {
                    _wgTruckSlotSels[i].SetActive(i == _wgSelectedTruckSlot);
                    if (i < 4)
                    {
                        TruckChassisSlot cs = (TruckChassisSlot)i;
                        int lv = _sim.TruckChassisLvs[i];
                        _wgTruckSlotFrames[i].sprite = ForestComicUiSkin.GetClippedCard(Mathf.Clamp(lv, 1, 4));
                        _wgTruckSlotIcons[i].sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetChassisSlotIconKey(cs));
                        _wgTruckSlotIcons[i].color = Color.white;
                        _wgTruckSlotLvs[i].text = $"Lv.{lv}";
                        CostPair[] c = _sim.GetChassisUpgradeCosts(cs, out int cc);
                        _wgTruckSlotDots[i].SetActive(lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c));
                    }
                    else if (i == 4)
                    {
                        int tIdx = Mathf.Clamp((int)_sim.EquippedTurret, 0, 2);
                        int lv = _sim.TruckTurretLvs[tIdx];
                        _wgTruckSlotFrames[i].sprite = ForestComicUiSkin.GetClippedCard(Mathf.Clamp(lv + 1, 2, 4));
                        _wgTruckSlotIcons[i].sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetTurretIconKey(_sim.EquippedTurret));
                        _wgTruckSlotIcons[i].color = Color.white;
                        _wgTruckSlotLvs[i].text = $"Lv.{lv}";
                        CostPair[] c = _sim.GetTurretUpgradeCosts(_sim.EquippedTurret, out int cc);
                        _wgTruckSlotDots[i].SetActive(lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c));
                    }
                    else if (i == 5)
                    {
                        bool hasSide = _sim.EquippedSideWeapon != TruckSideWeaponType.None;
                        int lv = hasSide ? _sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon] : 0;
                        _wgTruckSlotFrames[i].sprite = hasSide ? ForestComicUiSkin.GetClippedCard(Mathf.Clamp(lv + 1, 2, 4)) : ForestComicUiSkin.ClippedCardGrey;
                        _wgTruckSlotIcons[i].sprite = ForestComicUiSkin.GetArt(hasSide ? ForestSurvivalSim.GetSideWeaponIconKey(_sim.EquippedSideWeapon) : "mod_side_saw");
                        _wgTruckSlotIcons[i].color = hasSide ? Color.white : new Color(0.50f, 0.54f, 0.62f, 0.78f);
                        _wgTruckSlotLvs[i].text = hasSide ? $"Lv.{lv}" : "未装";
                        TruckSideWeaponType chkSw = hasSide ? _sim.EquippedSideWeapon : TruckSideWeaponType.Buzzsaw;
                        CostPair[] c = _sim.GetSideWeaponUpgradeCosts(chkSw, out int cc);
                        _wgTruckSlotDots[i].SetActive(lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c));
                    }
                    else
                    {
                        int lv = _sim.TruckRearMineLv;
                        _wgTruckSlotFrames[i].sprite = lv > 0 ? ForestComicUiSkin.GetClippedCard(Mathf.Clamp(lv + 1, 2, 4)) : ForestComicUiSkin.ClippedCardGrey;
                        _wgTruckSlotIcons[i].sprite = ForestComicUiSkin.GetArt("mod_rear_mine");
                        _wgTruckSlotIcons[i].color = lv > 0 ? Color.white : new Color(0.50f, 0.54f, 0.62f, 0.78f);
                        _wgTruckSlotLvs[i].text = lv > 0 ? $"Lv.{lv}" : "未装";
                        CostPair[] c = _sim.GetRearMineUpgradeCosts(out int cc);
                        _wgTruckSlotDots[i].SetActive(lv < ForestSurvivalSim.MaxTruckSlotLv && _sim.Coins >= cc && _sim.CanAfford(c));
                    }
                }

                // 刷新下方聚焦抽屉
                bool weaponMode = _wgSelectedTruckSlot == 4 || _wgSelectedTruckSlot == 5;
                _wgTruckSingleModeGo.SetActive(!weaponMode);
                _wgTruckWeaponModeGo.SetActive(weaponMode);

                if (!weaponMode)
                {
                    int lv;
                    CostPair[] costs;
                    int coinCost;
                    if (_wgSelectedTruckSlot < 4)
                    {
                        TruckChassisSlot s = (TruckChassisSlot)_wgSelectedTruckSlot;
                        lv = _sim.TruckChassisLvs[_wgSelectedTruckSlot];
                        _wgSingleIconFrame.sprite = ForestComicUiSkin.GetClippedCard(Mathf.Clamp(lv, 1, 4));
                        _wgSingleIconImg.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetChassisSlotIconKey(s));
                        _wgSingleNameTxt.text = ForestSurvivalSim.GetChassisSlotName(s);
                        _wgSingleStatTxt.text = _sim.GetChassisSlotDesc(s);
                        costs = _sim.GetChassisUpgradeCosts(s, out coinCost);
                    }
                    else
                    {
                        lv = _sim.TruckRearMineLv;
                        _wgSingleIconFrame.sprite = lv > 0 ? ForestComicUiSkin.GetClippedCard(Mathf.Clamp(lv + 1, 2, 4)) : ForestComicUiSkin.ClippedCardGrey;
                        _wgSingleIconImg.sprite = ForestComicUiSkin.GetArt("mod_rear_mine");
                        _wgSingleNameTxt.text = "感应阔剑地雷";
                        _wgSingleStatTxt.text = lv > 0 ? $"Lv.{lv} 自动尾箱布雷 · 高爆击退追兵" : "研发后在车尾自动布设高爆阔剑地雷";
                        costs = _sim.GetRearMineUpgradeCosts(out coinCost);
                    }
                    bool max = lv >= ForestSurvivalSim.MaxTruckSlotLv;
                    bool can = !max && _sim.Coins >= coinCost && _sim.CanAfford(costs);
                    _wgSingleLvTxt.text = $"Lv.{lv} / {ForestSurvivalSim.MaxTruckSlotLv}";
                    _wgSingleProgFill.fillAmount = Mathf.Clamp01((float)lv / ForestSurvivalSim.MaxTruckSlotLv);
                    _wgSingleVisualHintTxt.text = GetTruckModVisualFeedbackHint(_wgSelectedTruckSlot, lv);
                    RefreshVisualCostChipRow(costs, coinCost, max, _wgSingleCostChips, _wgSingleCostIcons, _wgSingleCostTxts);
                    if (_wgSingleMaxBadgeGo != null) _wgSingleMaxBadgeGo.SetActive(max);
                    _wgSingleActionBtnImg.sprite = max ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                    _wgSingleActionLbl.text = max ? "已满阶" : (lv == 0 ? "研发激活" : "改装升级");
                }
                else if (_wgSelectedTruckSlot == 4)
                {
                    // 车顶主塔 3 选 1
                    string[] tIcons = { "mod_turret_mg", "mod_turret_grenade", "mod_turret_tesla" };
                    for (int w = 0; w < 3; w++)
                    {
                        _wgWpnPickGos[w].SetActive(true);
                        _wgWpnPickGos[w].GetComponent<RectTransform>().anchoredPosition = new Vector2(-224f + w * 224f, -12f);
                        TruckTurretType t = (TruckTurretType)w;
                        int lv = _sim.TruckTurretLvs[w];
                        bool eq = lv > 0 && _sim.EquippedTurret == t;
                        _wgWpnPickIcons[w].sprite = ForestComicUiSkin.GetArt(tIcons[w]);
                        _wgWpnPickIcons[w].color = lv > 0 ? Color.white : new Color(0.55f, 0.58f, 0.65f, 0.80f);
                        _wgWpnPickNames[w].text = ForestSurvivalSim.GetTurretName(t);
                        _wgWpnPickTags[w].text = eq ? $"★已挂载 Lv.{lv}" : (lv > 0 ? $"Lv.{lv} 点击切换" : "未研发");
                        _wgWpnPickTags[w].color = eq ? ForestComicUiSkin.AccentGreen : (lv > 0 ? new Color32(48, 86, 178, 255) : ForestComicUiSkin.InkMuted);
                        _wgWpnPickSels[w].SetActive(w == _wgSelectedTurretIdx);
                    }
                    TruckTurretType selT = (TruckTurretType)_wgSelectedTurretIdx;
                    int selLv = _sim.TruckTurretLvs[_wgSelectedTurretIdx];
                    bool selEq = selLv > 0 && _sim.EquippedTurret == selT;
                    bool max = selLv >= ForestSurvivalSim.MaxTruckSlotLv;
                    CostPair[] c = _sim.GetTurretUpgradeCosts(selT, out int cc);
                    bool can = !max && _sim.Coins >= cc && _sim.CanAfford(c);
                    _wgWpnSelectedStatTxt.text = $"[车顶主塔] {ForestSurvivalSim.GetTurretName(selT)} · {(selLv >= 3 ? "★3D能量双翼已激活" : "Lv.3 解锁炮塔3D能量双翼")}";
                    RefreshVisualCostChipRow(c, cc, max, _wgWpnCostChips, _wgWpnCostIcons, _wgWpnCostTxts);
                    if (_wgWpnMaxBadgeGo != null) _wgWpnMaxBadgeGo.SetActive(max && selEq);
                    if (selLv > 0 && !selEq) { _wgWpnActionBtnImg.sprite = ForestComicUiSkin.BtnBlue; _wgWpnActionLbl.text = "切换挂载"; }
                    else if (max) { _wgWpnActionBtnImg.sprite = ForestComicUiSkin.BtnGrey; _wgWpnActionLbl.text = "已满阶"; }
                    else { _wgWpnActionBtnImg.sprite = can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey; _wgWpnActionLbl.text = selLv == 0 ? "研发挂载" : "武器升阶"; }
                }
                else
                {
                    // 左右侧翼 2 选 1
                    string[] sIcons = { "mod_side_saw", "mod_side_flame" };
                    TruckSideWeaponType[] sTypes = { TruckSideWeaponType.Buzzsaw, TruckSideWeaponType.Flamethrower };
                    for (int w = 0; w < 3; w++)
                    {
                        bool show = w < 2;
                        _wgWpnPickGos[w].SetActive(show);
                        if (!show) continue;
                        _wgWpnPickGos[w].GetComponent<RectTransform>().anchoredPosition = new Vector2(-128f + w * 256f, -12f);
                        TruckSideWeaponType sw = sTypes[w];
                        int lv = _sim.TruckSideWeaponLvs[(int)sw];
                        bool eq = lv > 0 && _sim.EquippedSideWeapon == sw;
                        _wgWpnPickIcons[w].sprite = ForestComicUiSkin.GetArt(sIcons[w]);
                        _wgWpnPickIcons[w].color = lv > 0 ? Color.white : new Color(0.55f, 0.58f, 0.65f, 0.80f);
                        _wgWpnPickNames[w].text = ForestSurvivalSim.GetSideWeaponName(sw);
                        _wgWpnPickTags[w].text = eq ? $"★已挂载 Lv.{lv}" : (lv > 0 ? $"Lv.{lv} 点击切换" : "未研发");
                        _wgWpnPickTags[w].color = eq ? ForestComicUiSkin.AccentGreen : (lv > 0 ? new Color32(48, 86, 178, 255) : ForestComicUiSkin.InkMuted);
                        _wgWpnPickSels[w].SetActive(w == _wgSelectedSideIdx);
                    }
                    TruckSideWeaponType selSw = sTypes[_wgSelectedSideIdx];
                    int selLv = _sim.TruckSideWeaponLvs[(int)selSw];
                    bool selEq = selLv > 0 && _sim.EquippedSideWeapon == selSw;
                    bool max = selLv >= ForestSurvivalSim.MaxTruckSlotLv;
                    CostPair[] c = _sim.GetSideWeaponUpgradeCosts(selSw, out int cc);
                    bool can = !max && _sim.Coins >= cc && _sim.CanAfford(c);
                    _wgWpnSelectedStatTxt.text = $"[左右侧翼] {ForestSurvivalSim.GetSideWeaponName(selSw)} · 挂载立即实装于 3D 车身双侧！";
                    RefreshVisualCostChipRow(c, cc, max, _wgWpnCostChips, _wgWpnCostIcons, _wgWpnCostTxts);
                    if (_wgWpnMaxBadgeGo != null) _wgWpnMaxBadgeGo.SetActive(max && selEq);
                    if (selLv > 0 && !selEq) { _wgWpnActionBtnImg.sprite = ForestComicUiSkin.BtnBlue; _wgWpnActionLbl.text = "切换挂载"; }
                    else if (max) { _wgWpnActionBtnImg.sprite = ForestComicUiSkin.BtnGrey; _wgWpnActionLbl.text = "已满阶"; }
                    else { _wgWpnActionBtnImg.sprite = can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey; _wgWpnActionLbl.text = selLv == 0 ? "研发挂载" : "武器升阶"; }
                }
            }
            // === TAB 1: 车长纸娃娃装备刷新 ===
            else if (_wgActiveTab == 1)
            {
                PuppetPartLoadout lo = _sim.ActiveLeaderLoadout;
                RefreshWardrobeLiveRigSprites(lo);

                OutfitTierDef bodyDef = PuppetRegistry.GetProfile("ache").GetTier(lo.bodyTier);
                string outfitTag = lo.IsUniform
                    ? (bodyDef != null ? bodyDef.tierName : lo.bodyTier.ToString())
                    : "自由混搭";
                if (_wgLeaderPowerRibbonTxt != null)
                    _wgLeaderPowerRibbonTxt.text = $"{_sim.WarTruckTotalPowerScore}  ·  抗毒 {_sim.LeaderHazardResistPct}%";
                if (_wgLeaderOutfitChipTxt != null)
                    _wgLeaderOutfitChipTxt.text = $"{outfitTag} ▶";

                if (_wgLeaderQuickSkillIco != null)
                    _wgLeaderQuickSkillIco.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderSkillIconKey(_sim.SelectedLeaderSkill));
                HeroSpec co = _sim.GetActiveCoDriverHero();
                if (_wgLeaderQuickCoIco != null && co != null)
                    _wgLeaderQuickCoIco.sprite = ForestComicUiSkin.GetArt("bust_" + co.id, ForestComicUiSkin.GetArt("bust_dachui"));

                // 刷新右侧 2x3 装备格矩阵
                for (int g = 0; g < 6; g++)
                {
                    LeaderGearSlot sl = (LeaderGearSlot)g;
                    int t = _sim.LeaderGearTiers[g];
                    _wgLdrSlotFrames[g].sprite = ForestComicUiSkin.GetClippedCard(t);
                    _wgLdrSlotIcons[g].color = t > 0 ? Color.white : new Color(0.50f, 0.54f, 0.62f, 0.78f);
                    _wgLdrSlotTierTxts[g].text = t > 0 ? $"T{t}" : "未装";
                    _wgLdrSlotTierTxts[g].color = t > 0 ? ForestComicUiSkin.AccentGold : new Color32(210, 218, 232, 200);
                    CostPair[] c = _sim.GetLeaderGearUpgradeCosts(sl, out int cc);
                    _wgLdrSlotDots[g].SetActive(t < ForestSurvivalSim.MaxLeaderGearTier && _sim.Coins >= cc && _sim.CanAfford(c));
                    _wgLdrSlotSels[g].SetActive(_wgLeaderSubTab == 0 && g == _wgSelectedLeaderGear);
                }

                // 刷新 4 个文件夹子页签外观
                for (int st = 0; st < 4; st++)
                {
                    bool act = st == _wgLeaderSubTab;
                    _wgLdrSubPages[st].SetActive(act);
                    _wgLdrSubTabImgs[st].color = act ? new Color32(236, 240, 249, 255) : new Color32(58, 66, 92, 255);
                    _wgLdrSubTabTxts[st].color = act ? (Color)ForestComicUiSkin.InkDark : new Color(0.86f, 0.90f, 0.98f, 1f);
                }

                if (_wgLeaderSubTab == 0)
                {
                    LeaderGearSlot sl = (LeaderGearSlot)_wgSelectedLeaderGear;
                    int t = _sim.LeaderGearTiers[_wgSelectedLeaderGear];
                    bool max = t >= ForestSurvivalSim.MaxLeaderGearTier;
                    CostPair[] costs = _sim.GetLeaderGearUpgradeCosts(sl, out int coinCost);
                    bool can = !max && _sim.Coins >= coinCost && _sim.CanAfford(costs);
                    _wgLdrGearDetailFrame.sprite = ForestComicUiSkin.GetClippedCard(t);
                    _wgLdrGearDetailIco.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderGearIconKey(sl));
                    _wgLdrGearDetailNameTxt.text = ForestSurvivalSim.GetLeaderGearName(sl, Mathf.Max(1, t));
                    _wgLdrGearDetailTierTxt.text = t == 0 ? "未打造" : $"T{t} / T{ForestSurvivalSim.MaxLeaderGearTier}";
                    _wgLdrGearDetailProgFill.fillAmount = Mathf.Clamp01((float)t / ForestSurvivalSim.MaxLeaderGearTier);
                    _wgLdrGearDetailStatTxt.text = _sim.GetLeaderGearStatLine(sl);
                    RefreshVisualCostChipRow(costs, coinCost, max, _wgLdrGearCostChips, _wgLdrGearCostIcons, _wgLdrGearCostTxts);
                    _wgLdrGearDetailBtnImg.sprite = max ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                    _wgLdrGearDetailBtnLbl.text = max ? "已满阶" : (t == 0 ? "工坊打造" : "升阶强化");
                }
                else if (_wgLeaderSubTab == 1)
                {
                    for (int st = 0; st < 3; st++)
                    {
                        OutfitTier tier = (OutfitTier)st;
                        bool unlockedSuit = _sim.IsLeaderOutfitTierUnlocked(tier);
                        bool activeSuit = unlockedSuit && lo.IsUniform && (int)lo.bodyTier == st;
                        _wgSuitCardSels[st].SetActive(activeSuit);
                        _wgSuitCardFrames[st].color = unlockedSuit ? Color.white : new Color(0.80f, 0.82f, 0.88f, 0.88f);
                        if (!unlockedSuit)
                        {
                            _wgSuitCardTags[st].text = tier == OutfitTier.Reinforced ? "打造2阶解锁" : "打造8阶解锁";
                            _wgSuitCardTags[st].color = ForestComicUiSkin.AccentRed;
                        }
                        else
                        {
                            _wgSuitCardTags[st].text = activeSuit ? "★穿戴中" : "点击换装";
                            _wgSuitCardTags[st].color = activeSuit ? ForestComicUiSkin.AccentGreen : ForestComicUiSkin.InkMuted;
                        }
                    }
                    for (int sl = 0; sl < 4; sl++)
                    {
                        PuppetEquipSlot eqSlot = (PuppetEquipSlot)sl;
                        OutfitTier stTier = lo.GetSlot(eqSlot);
                        _wgMixSlotItemTxts[sl].text = ForestSurvivalSim.GetLeaderSlotItemShortName(eqSlot, stTier);
                        _wgMixSlotItemTxts[sl].color = stTier == OutfitTier.Armored
                            ? new Color32(216, 112, 24, 255)
                            : (stTier == OutfitTier.Reinforced ? new Color32(24, 134, 68, 255) : ForestComicUiSkin.InkDark);
                    }
                }
                else if (_wgLeaderSubTab == 2)
                {
                    for (int b = 0; b < 3; b++)
                    {
                        int lv = _sim.LeaderTalentLvs[b];
                        _wgTalentTitleTxts[b].text = ForestSurvivalSim.GetLeaderTalentName(b);
                        _wgTalentLvTxts[b].text = $"Lv.{lv} / {ForestSurvivalSim.MaxLeaderTalentLv}";
                        _wgTalentDescTxts[b].text = _sim.GetLeaderTalentDesc(b);
                        _sim.GetLeaderTalentCost(b, out int chips, out int coins);
                        bool max = lv >= ForestSurvivalSim.MaxLeaderTalentLv;
                        bool can = !max && _sim.Get(SurvRes.MutantChip) >= chips && _sim.Coins >= coins;
                        _wgTalentBtnImgs[b].sprite = max ? ForestComicUiSkin.BtnGrey : (can ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey);
                        _wgTalentBtnLbls[b].text = max ? "已满级" : $"芯片{chips} 币{coins}";
                    }
                }
                else
                {
                    LeaderActiveSkillId curSk = _sim.SelectedLeaderSkill;
                    for (int s = 0; s < 3; s++)
                    {
                        bool sel = (int)curSk == s;
                        _wgSkillPickSels[s].SetActive(sel);
                        _wgSkillPickTagTxts[s].text = sel ? "★已装备" : "点击切换";
                        _wgSkillPickTagTxts[s].color = sel ? ForestComicUiSkin.AccentGreen : new Color32(48, 86, 178, 255);
                    }
                }
            }
            // === TAB 2: 英雄副驾刷新 ===
            else
            {
                HeroSpec curCo = _sim.GetActiveCoDriverHero();
                if (curCo != null)
                {
                    ApplyHeroFullBodySprite(_wgCoStageFullBodyImg, curCo);
                    string facKey = curCo.faction == HeroFaction.IronGuard ? "ico_faction_iron"
                                  : (curCo.faction == HeroFaction.ForestPact ? "ico_faction_forest" : "ico_faction_tech");
                    _wgCoStageFactionIco.sprite = ForestComicUiSkin.GetArt(facKey);
                    _wgCoStageNameTxt.text = $"{curCo.name} · Lv.{curCo.level}";
                    _wgCoStageSkillTxt.text = $"★ {ForestSurvivalSim.GetFactionCoDriverTitle(curCo.faction)}";
                    _wgCoStageStatTxt.text = ForestSurvivalSim.GetHeroCoDriverBriefLine(curCo);
                }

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

                    _wgCoHeroNameTxts[i].text = $"{h.name} · {h.RarityTag}  Lv.{h.level}";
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

            // 顶部：战车车库快捷钮 + 战车燃油轻体力条 + 视频补油
            ForestUiWidgets.MakeJellyButton("BtnOpenGarage", card.transform, ForestComicUiSkin.BtnGreen, "战车改装 / 整备", 17,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-180f, -104f), new Vector2(252f, 44f),
                () => OpenWarGarageModal(0), out _);

            Image fuelPill = ForestUiWidgets.MakeSlicedImage("FuelPill", card.transform, ForestComicUiSkin.DarkPill, new Color32(28, 38, 62, 236),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(64f, -104f), new Vector2(204f, 44f), false);
            _csFuelTxt = ForestUiWidgets.MakeText("FuelTxt", fuelPill.transform, "燃油 6/6", 17, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, 0f), outline: true);

            Button fuelAdBtn = ForestUiWidgets.MakeJellyButton("BtnAdFuel", card.transform, ForestComicUiSkin.BtnOrange, "视频+2油", 16,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(236f, -104f), new Vector2(126f, 44f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.CityFuelRefill, "丧尸城-补战车燃油",
                        () => { SpawnScreenCenterBanner(_sim.ApplyAdCityFuelRefill()); RefreshCityDistrictSelector(); },
                        err => SpawnScreenCenterBanner(err));
                }, out _csFuelAdBtnLbl);
            _csFuelAdBtnImg = fuelAdBtn.GetComponent<Image>();

            // 三阶威胁难度切换条（普通 1× / 精英 1.55× / 极危 2.25×）
            string[] tierTitles = { "普通 (1.0×掉宝)", "精英 (1.55×掉宝)", "极危 (2.25×掉宝)" };
            for (int tt = 0; tt < 3; tt++)
            {
                int tierCopy = tt;
                float tx = -204f + tt * 204f;
                Button tBtn = ForestUiWidgets.MakeJellyButton("BtnTier_" + tt, card.transform,
                    tt == 0 ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey, tierTitles[tt], 16,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(tx, -156f), new Vector2(194f, 40f),
                    () =>
                    {
                        _sim.SelectedCityThreatTier = tierCopy;
                        RefreshCityDistrictSelector();
                    }, out _csThreatBtnLbls[tt]);
                _csThreatBtnImgs[tt] = tBtn.GetComponent<Image>();
            }

            Image paper = ForestUiWidgets.MakeSlicedImage("Paper", card.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(624f, 720f), false);

            RectTransform zoneScroll = MakeVerticalScrollArea("ZoneScroll", paper.transform,
                Vector2.zero, new Vector2(604f, 698f), 5 * 150f + 16f);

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
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, 6f), new Vector2(-282f, 30f), outline: false);
                string perkLine = !string.IsNullOrEmpty(s.zonePerkTitle) ? $"★ 地图加成【{s.zonePerkTitle}】{s.zonePerkDesc}" : s.envFeatureDesc;
                _csZoneReqTxts[i] = ForestUiWidgets.MakeText("EnvReq", row.transform, perkLine, 12, ForestComicUiSkin.AccentPurple, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(132f, 8f), new Vector2(-282f, 34f), outline: false);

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

                Image barBg = ForestUiWidgets.MakeRoundedProgressBar("BarBg", tagBg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(16f, 5f), new Vector2(-46f, 15f),
                    new Color32(222, 138, 56, 255), out Image pFill, innerPad: 1.5f);
                barBg.raycastTarget = false;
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
                TextMeshProUGUI podTxt = ForestUiWidgets.MakeText("Txt", podBg.transform, "★ 超频舱·驶入改装", 12, new Color32(132, 248, 255, 255), TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(-34f, 0f));
                podTxt.enableWordWrapping = false;
                podTxt.raycastTarget = false;
                podBg.gameObject.SetActive(false);
                _cityPodWorldTags.Add(podBg.rectTransform);
            }

            // 2a-3. 战车头顶专属实时搜刮 / 接入 / 撤离进度条（紧贴战车上方，视线聚焦不迷路！）
            Image truckProgBg = ForestUiWidgets.MakeSlicedImage("TruckOverheadProgress", poiLabelLayer, ForestComicUiSkin.DarkPill, new Color32(18, 22, 34, 240),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(216f, 40f), false);
            truckProgBg.raycastTarget = false;
            _cdTruckProgRoot = truckProgBg.rectTransform;
            _cdTruckProgIco = ForestUiWidgets.MakeIcon("Ico", truckProgBg.transform, ForestComicUiSkin.ResIcon(SurvRes.Water),
                new Vector2(-86f, 0f), new Vector2(26f, 26f));
            _cdTruckProgIco.raycastTarget = false;
            Image tpBarBg = ForestUiWidgets.MakeRoundedProgressBar("BarBg", truckProgBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(14f, 20f), new Vector2(-42f, 22f),
                new Color32(222, 138, 56, 255), out _cdTruckProgFill, innerPad: 2f);
            tpBarBg.raycastTarget = false;
            _cdTruckProgFill.raycastTarget = false;
            _cdTruckProgTxt = ForestUiWidgets.MakeText("Txt", tpBarBg.transform, "搜刮中 0%", 12, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f), outline: false);
            _cdTruckProgTxt.enableWordWrapping = false;
            _cdTruckProgTxt.raycastTarget = false;
            _cdTruckProgRoot.gameObject.SetActive(false);

            // 2b. 多目标智能屏边战术指引（最多 4 枚互不重叠：主目标据点/撤离、首领、超频舱、次要撤离口）+ 屏外尸潮红警指示
            RectTransform navLayer = ForestUiWidgets.Stretch("CityNavWaypoints", _cityDriveHud.transform);
            Color32[] pinAccents =
            {
                new Color32(255, 208, 68, 255),  // 0: 主目标（金据点 / 橙金库 / 绿撤离）
                new Color32(220, 112, 255, 255), // 1: 区域首领
                new Color32(118, 244, 255, 255), // 2: 超频芯片舱
                new Color32(58, 244, 132, 255),  // 3: 次要安全撤离门
            };
            string[] pinNames = { "NavPrimary", "NavBoss", "NavPod", "NavSecondaryGate" };
            for (int p = 0; p < _cdNavPins.Length; p++)
            {
                BuildCityNavPointer(navLayer, pinNames[p], pinAccents[p], "据点",
                    out _cdNavPins[p].rootRt, out _cdNavPins[p].arrowRt, out _cdNavPins[p].txt, out _cdNavPins[p].bgImg);
                _cdNavPins[p].arrowImg = _cdNavPins[p].arrowRt.GetComponent<Image>();
            }
            BuildCityHordeThreatPointer(navLayer);

            // 2b-hw. 公路推进式高清世界投影浮标层（位于所有 HUD 与触控层下方，零遮挡、零 GC！）
            RectTransform hwOverlayLayer = ForestUiWidgets.Stretch("HighwayWorldOverlays", _cityDriveHud.transform);
            for (int i = 0; i < _hwGateLabels.Length; i++)
            {
                RectTransform gRt = ForestUiWidgets.MakeRect("HwGateLbl_" + i, hwOverlayLayer,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 118f));
                var gCg = gRt.gameObject.AddComponent<CanvasGroup>();
                gCg.blocksRaycasts = false;

                // 顶部牌匾标签精准锁死在手绘钢架拱门中央铆钉牌匾上！
                Image hBg = ForestUiWidgets.MakeSlicedImage("HeaderBg", gRt, ForestComicUiSkin.SlimDarkPill, new Color32(24, 34, 48, 240),
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 4f), new Vector2(118f, 25f), false);
                hBg.raycastTarget = false;
                TextMeshProUGUI hTxt = ForestUiWidgets.MakeText("HTxt", hBg.transform, "火力", 14, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, 0f), outline: true);
                hTxt.enableWordWrapping = false;
                hTxt.raycastTarget = false;

                // 超醒目粗斜体数值稳居手绘钢门玻璃正中！
                TextMeshProUGUI vTxt = ForestUiWidgets.MakeText("ValTxt", gRt, "+25%", 38, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(-18f, 48f), outline: true);
                vTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;
                vTxt.enableWordWrapping = false;
                vTxt.enableAutoSizing = true;
                vTxt.fontSizeMin = 20f;
                vTxt.fontSizeMax = 40f;
                vTxt.raycastTarget = false;

                TextMeshProUGUI sTxt = ForestUiWidgets.MakeText("SubTxt", gRt, "射击转正", 13, new Color32(255, 244, 182, 255), TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-18f, 20f), outline: true);
                sTxt.enableWordWrapping = false;
                sTxt.raycastTarget = false;

                gRt.gameObject.SetActive(false);
                _hwGateLabels[i] = new HighwayGateLabelSlot
                {
                    rt = gRt,
                    cg = gCg,
                    headerBg = hBg,
                    headerTxt = hTxt,
                    valTxt = vTxt,
                    subTxt = sTxt,
                };
            }

            for (int i = 0; i < _hwCrateLabels.Length; i++)
            {
                RectTransform cRt = ForestUiWidgets.MakeRect("HwCrateLbl_" + i, hwOverlayLayer,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(142f, 30f));
                var cCg = cRt.gameObject.AddComponent<CanvasGroup>();
                cCg.blocksRaycasts = false;
                Image cBg = ForestUiWidgets.MakeSlicedImage("Bg", cRt, ForestComicUiSkin.SlimDarkPill, new Color32(18, 26, 42, 220),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
                cBg.raycastTarget = false;
                Image cIco = ForestUiWidgets.MakeIcon("Ico", cRt, ForestComicUiSkin.ResIcon(SurvRes.Scrap), new Vector2(-50f, 0f), new Vector2(24f, 24f));
                cIco.raycastTarget = false;
                TextMeshProUGUI cTxt = ForestUiWidgets.MakeText("Txt", cRt, "补给箱", 13, Color.white, TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-34f, 0f), outline: true);
                cTxt.enableWordWrapping = false;
                cTxt.enableAutoSizing = true;
                cTxt.fontSizeMin = 10f;
                cTxt.fontSizeMax = 13f;
                cTxt.raycastTarget = false;
                cRt.gameObject.SetActive(false);
                _hwCrateLabels[i] = new HighwayCrateLabelSlot { rt = cRt, cg = cCg, bg = cBg, icon = cIco, labelTxt = cTxt };
            }

            // 2c. 全屏单指 1:1 水平滑动响应区（零死区、零转弯延迟，不放摇杆圆圈遮视野！）
            RectTransform touchZoneRt = ForestUiWidgets.MakeRect("JoystickTouchArea", _cityDriveHud.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.84f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            var touchCatcherImg = touchZoneRt.gameObject.AddComponent<Image>();
            touchCatcherImg.color = new Color(0f, 0f, 0f, 0f);
            touchCatcherImg.raycastTarget = true;

            Image joyBase = ForestUiWidgets.MakeIcon("JoystickBase", _cityDriveHud.transform, ForestComicUiSkin.JoystickRing, new Vector2(-248f, -518f), new Vector2(126f, 126f));
            joyBase.raycastTarget = false;
            _joyBaseRt = joyBase.rectTransform;
            _joyCg = joyBase.gameObject.AddComponent<CanvasGroup>();
            _joyCg.blocksRaycasts = false;
            _joyCg.alpha = 0f;
            Image joyKnob = ForestUiWidgets.MakeIcon("JoystickKnob", _joyBaseRt, ForestComicUiSkin.JoystickThumb, Vector2.zero, new Vector2(58f, 58f));
            joyKnob.raycastTarget = false;
            _joyKnobRt = joyKnob.rectTransform;
            joyBase.gameObject.SetActive(false);

            _cityTouchZone = touchZoneRt.gameObject.AddComponent<CityTouchJoystickZone>();
            _cityTouchZone.OwnerCanvas = _canvas;
            _cityTouchZone.CanvasRt = _canvasRt;
            _cityTouchZone.JoyBaseRt = _joyBaseRt;
            _cityTouchZone.JoyKnobRt = _joyKnobRt;
            _cityTouchZone.JoyCg = _joyCg;
            _cityTouchZone.DirectHorizontalSwipeMode = true;
            _cityTouchZone.OnDirectionChanged = dir => _cityArena?.SetJoystickInput(dir);
            _cityTouchZone.OnHorizontalSwipeBegin = () =>
            {
                _cityArena?.SyncDragTargetToCurrent();
                if (_cdSwipeHintTimer > 0f)
                {
                    _cdSwipeHintTimer = 0f;
                    if (_cdSwipeHintGo != null) _cdSwipeHintGo.SetActive(false);
                }
            };
            _cityTouchZone.OnHorizontalSwipeDeltaNormalized = normDx => _cityArena?.SetHighwayDragDeltaNormalized(normDx);

            // 开局 3.5s 轻盈左右滑动引导胶囊（手指一滑立刻消失！）
            Image swipeBg = ForestUiWidgets.MakeSlicedImage("HighwaySwipeHint", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(14, 24, 42, 214),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f + _bottomSafePad), new Vector2(304f, 40f), false);
            swipeBg.raycastTarget = false;
            _cdSwipeHintGo = swipeBg.gameObject;
            _cdSwipeHintCg = swipeBg.gameObject.AddComponent<CanvasGroup>();
            _cdSwipeHintCg.blocksRaycasts = false;
            TextMeshProUGUI swipeTxt = ForestUiWidgets.MakeText("Txt", swipeBg.transform, "◀  左右滑动操控战车  ▶", 17, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            swipeTxt.enableWordWrapping = false;
            swipeTxt.raycastTarget = false;
            _cdSwipeHintGo.SetActive(false);

            float topY = -(_topSafePad + 14f);

            // 2d. 左上角【一体化紧凑战况主卡】（方案 E 清透溪水青蓝平涂 + 清晰大字，宽 404 × 高 84，右沿 100% 避让微信小游戏胶囊！）
            Image topCard = ForestUiWidgets.MakeSlicedImage("CityCompactTopCard", _cityDriveHud.transform, ForestComicUiSkin.WwHeaderShell, new Color(1f, 1f, 1f, 0.98f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY), new Vector2(404f, 84f), true);

            // 右侧透明热点区：点击暂停查看【战车实时实算属性 & 本局已装超频芯片】抽屉！
            RectTransform statHitRt = ForestUiWidgets.MakeRect("BtnOpenCityStatSheet", topCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(-58f, 0f));
            Image statHitImg = statHitRt.gameObject.AddComponent<Image>();
            statHitImg.color = new Color(0f, 0f, 0f, 0f);
            statHitImg.raycastTarget = true;
            Button statBtn = statHitRt.gameObject.AddComponent<Button>();
            statBtn.targetGraphic = statHitImg;
            statBtn.onClick.AddListener(OpenCityStatSheetModal);

            // 右上微标提示可点开实时数值面板（溪水深青平涂胶囊）
            Image statPill = ForestUiWidgets.MakeSlicedImage("StatSheetHintPill", topCard.transform, ForestComicUiSkin.SlimDarkPill, new Color32(28, 82, 98, 242),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(56f, 22f), false);
            statPill.raycastTarget = false;
            TextMeshProUGUI statPillTxt = ForestUiWidgets.MakeText("Txt", statPill.transform, "面板", 12, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ForestUiWidgets.SetCrispButtonStyle(statPillTxt);
            statPillTxt.raycastTarget = false;

            // 卡内左侧集成原画漫画红返回钮（撤离结算），解放左下角视野！
            Sprite backSp = ForestComicUiSkin.GetArt("btn_back_red", ForestComicUiSkin.BtnRed);
            RectTransform exitRt = ForestUiWidgets.MakeRect("BtnCityExit", topCard.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(48f, 48f));
            Image exitImg = exitRt.gameObject.AddComponent<Image>();
            exitImg.sprite = backSp;
            exitImg.preserveAspect = (backSp != ForestComicUiSkin.BtnRed);
            var btnExit = exitRt.gameObject.AddComponent<Button>();
            btnExit.targetGraphic = exitImg;
            btnExit.onClick.AddListener(OnCityExitButtonClicked);

            // 第一行：城区名 + 热度星级 + 据点进度（升级清晰大字 + 零糊边描边）
            _cdZoneTitleTxt = ForestUiWidgets.MakeText("ZoneTxt", topCard.transform, "旧城商业步行街 · 0/7据点", 15, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(62f, -7f), new Vector2(-132f, 26f));
            _cdZoneTitleTxt.enableWordWrapping = false;
            _cdZoneTitleTxt.enableAutoSizing = true;
            _cdZoneTitleTxt.fontSizeMin = 12f;
            _cdZoneTitleTxt.fontSizeMax = 15f;
            ForestUiWidgets.SetCrispButtonStyle(_cdZoneTitleTxt);
            _cdZoneTitleTxt.raycastTarget = false;

            // 第二行左：战车装甲圆角条 (204×28，更醒目易读！)
            Image armorBg = ForestUiWidgets.MakeRoundedProgressBar("ArmorBarBg", topCard.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(62f, 10f), new Vector2(204f, 28f),
                new Color32(58, 212, 102, 255), out _cdArmorFill, innerPad: 2.5f);
            armorBg.raycastTarget = false;
            _cdArmorFill.raycastTarget = false;
            _cdArmorTxt = ForestUiWidgets.MakeText("ArmorNum", armorBg.transform, "1272/1272", 15, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ForestUiWidgets.SetCrispButtonStyle(_cdArmorTxt);
            _cdArmorTxt.raycastTarget = false;

            // 第二行右：货斗载重圆角条 (120×28)
            Image cargoBg = ForestUiWidgets.MakeRoundedProgressBar("CargoBarBg", topCard.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(272f, 10f), new Vector2(120f, 28f),
                new Color32(255, 168, 46, 255), out _cdCargoFill, innerPad: 2.5f);
            cargoBg.raycastTarget = false;
            _cdCargoFill.raycastTarget = false;
            _cdCargoTxt = ForestUiWidgets.MakeText("CargoNum", cargoBg.transform, "货 0/220", 15, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ForestUiWidgets.SetCrispButtonStyle(_cdCargoTxt);
            _cdCargoTxt.raycastTarget = false;

            // 2e. 主卡正下方齐平的【单行动态进度条】（404×32）
            Image stripBg = ForestUiWidgets.MakeRoundedProgressBar("CitySingleStatusStrip", _cityDriveHud.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 88f), new Vector2(404f, 32f),
                new Color32(222, 138, 56, 255), out _cdStatusStripFill, innerPad: 2.5f);
            _cdStatusStripTxt = ForestUiWidgets.MakeText("Txt", stripBg.transform, "", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_cdStatusStripTxt);
            _cdStatusStripGo = stripBg.gameObject;
            _cdStatusStripGo.SetActive(false);

            // 2e-2. 精简高质感八边切角金属 Buff / Debuff 徽章栏（纯图标 + 切角钢框 + 扇形冷却 + 底部微标，彻底告别圆球挤框！）
            _cdBuffBarRt = ForestUiWidgets.MakeRect("CityActiveBuffBar", _cityDriveHud.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 84f), new Vector2(266f, 48f));
            for (int b = 0; b < 5; b++)
            {
                Image bBg = ForestUiWidgets.MakeSlicedImage("BuffSlot_" + b, _cdBuffBarRt, ForestComicUiSkin.BuffSocket, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(b * 50f, 0f), new Vector2(46f, 46f), false);
                bBg.type = Image.Type.Simple;
                bBg.preserveAspect = true;
                bBg.raycastTarget = false;

                Image bIco = ForestUiWidgets.MakeIcon("Ico", bBg.transform, ForestComicUiSkin.GetArt("ico_nitro"), new Vector2(0f, 6f), new Vector2(30f, 30f));
                bIco.raycastTarget = false;

                RectTransform cdRt = ForestUiWidgets.MakeRect("CdSweep", bBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(-8f, -10f));
                Image cdMask = cdRt.gameObject.AddComponent<Image>();
                cdMask.sprite = ForestComicUiSkin.WhiteSoftCircle;
                cdMask.color = new Color(0.04f, 0.07f, 0.14f, 0.62f);
                cdMask.type = Image.Type.Filled;
                cdMask.fillMethod = Image.FillMethod.Radial360;
                cdMask.fillOrigin = (int)Image.Origin360.Top;
                cdMask.fillClockwise = false;
                cdMask.fillAmount = 0f;
                cdMask.raycastTarget = false;

                // 隐藏旧版压在图标上的顶字，保留字段零空引用
                TextMeshProUGUI nmTxt = ForestUiWidgets.MakeText("Name", bBg.transform, "", 9, ForestComicUiSkin.AccentGold, TextAnchor.UpperCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(0f, 10f));
                nmTxt.gameObject.SetActive(false);

                Image tmPill = ForestUiWidgets.MakeSlicedImage("TimeBg", bBg.transform, ForestComicUiSkin.SlimDarkPill, new Color32(10, 14, 26, 232),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(36f, 14f), false);
                tmPill.raycastTarget = false;
                TextMeshProUGUI tmTxt = ForestUiWidgets.MakeText("Time", tmPill.transform, "2.1s", 10, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
                tmTxt.enableWordWrapping = false;
                tmTxt.raycastTarget = false;

                bBg.gameObject.SetActive(false);
                _cdBuffSlots[b] = bBg.gameObject;
                _cdBuffBgs[b] = bBg;
                _cdBuffIcons[b] = bIco;
                _cdBuffCdMasks[b] = cdMask;
                _cdBuffNameTxts[b] = nmTxt;
                _cdBuffTimeTxts[b] = tmTxt;
            }

            // 轻量化关键事件快闪条（精巧半透深蓝底，自动退让，绝不压战区！）
            Image ribbonBg = ForestUiWidgets.MakeSlicedImage("CityTopTacticalRibbon", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(18, 28, 52, 218),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 130f), new Vector2(376f, 28f), false);
            _cdTopRibbonGo = ribbonBg.gameObject;
            _cdTopRibbonRt = ribbonBg.rectTransform;
            _cdTopRibbonCg = ribbonBg.gameObject.AddComponent<CanvasGroup>();
            _cdTopRibbonCg.blocksRaycasts = false;
            _cdTopRibbonTxt = ForestUiWidgets.MakeText("Txt", ribbonBg.transform, "", 13, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14f, 0f));
            _cdTopRibbonTxt.enableWordWrapping = false;
            _cdTopRibbonTxt.enableAutoSizing = true;
            _cdTopRibbonTxt.fontSizeMin = 9.2f;
            _cdTopRibbonTxt.fontSizeMax = 12.5f;
            _cdTopRibbonTxt.raycastTarget = false;
            _cdTopRibbonGo.SetActive(false);

            // 2f. 右上角手绘金属铆钉战术小地图（136×136：手绘俯视街区底图 + 柔光尸潮热区 + 淡青等距视野框 + 手绘铆钉外框 + 点击展开全城总览！）
            RectTransform radarRoot = ForestUiWidgets.MakeRect("CityMiniRadar", _cityDriveHud.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -(_capsuleClearPad + 8f)), new Vector2(136f, 136f));
            _cdRadarBoxRt = radarRoot;

            // 内嵌手绘地图视窗（106×104，严丝合缝卡进 ui_radar_bezel 的透明窗格并开启 RectMask2D 裁切！）
            RectTransform radarMapArea = ForestUiWidgets.MakeRect("RadarMapArea", radarRoot,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(106f, 104f));
            radarMapArea.gameObject.AddComponent<RectMask2D>();
            BuildRadarStreetUnderlay(radarMapArea, 52f, isFullMap: false);

            // 当前屏幕视野淡青等距扫描区（置于所有据点/尸潮标记下方，柔和指示绝不刺眼！）
            _cdRadarCamFrameRt = BuildHollowRectFrame("RadarCamViewport", radarMapArea, new Vector2(36f, 44f), 1.3f,
                new Color(0.68f, 0.94f, 1f, 0.44f), new Color(0.52f, 0.88f, 1f, 0.08f));
            _cdRadarCamFrameRt.localRotation = Quaternion.Euler(0f, 0f, -45f);

            Sprite heatDotSp = GetRadarHeatDotSprite();
            Sprite ringedDotSp = GetRadarRingedDotSprite();
            // 36 枚柔和红热力尸潮光点
            for (int z = 0; z < 36; z++)
            {
                RectTransform zRt = ForestUiWidgets.MakeRect("ZombieBlip_" + z, radarMapArea,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8.5f, 8.5f));
                Image zImg = zRt.gameObject.AddComponent<Image>();
                zImg.sprite = heatDotSp;
                zImg.color = new Color32(255, 68, 72, 224);
                zImg.raycastTarget = false;
                zRt.gameObject.SetActive(false);
                _cdRadarZombiePool.Add(zImg);
            }

            // 据点/撤离口/信标/超频舱/首领带暗墨描边高清标记点池
            for (int b = 0; b < 24; b++)
            {
                RectTransform dotRt = ForestUiWidgets.MakeRect("Blip_" + b, radarMapArea,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9.5f, 9.5f));
                Image dImg = dotRt.gameObject.AddComponent<Image>();
                dImg.sprite = ringedDotSp;
                dImg.raycastTarget = false;
                dotRt.gameObject.SetActive(false);
                _cdRadarBlipPool.Add(dImg);
            }

            // 实时随车头转向的明亮白金战车箭头
            _cdRadarPlayerDot = ForestUiWidgets.MakeRect("PlayerArrow", radarMapArea,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15f, 15f));
            var pDotImg = _cdRadarPlayerDot.gameObject.AddComponent<Image>();
            pDotImg.sprite = GetNavChevronSprite();
            pDotImg.color = new Color32(255, 252, 212, 255);
            pDotImg.raycastTarget = false;

            // 覆盖顶层手绘美漫铆钉金属外框（自带透明窗格 + 底部内嵌铭牌凹槽，点击打开全城战术总览！）
            Sprite bezelSp = ForestComicUiSkin.GetArt("ui_radar_bezel");
            Image bezelImg = ForestUiWidgets.Stretch("BezelOverlay", radarRoot).gameObject.AddComponent<Image>();
            bezelImg.sprite = bezelSp != null ? bezelSp : ForestComicUiSkin.WwHeaderShell;
            bezelImg.type = bezelSp != null ? Image.Type.Simple : Image.Type.Sliced;
            bezelImg.preserveAspect = bezelSp != null;
            bezelImg.raycastTarget = true;
            Button radarBtn = radarRoot.gameObject.AddComponent<Button>();
            radarBtn.targetGraphic = bezelImg;
            radarBtn.onClick.AddListener(OpenCityTacMapModal);
            ForestUiWidgets.AttachButtonFeedback(radarBtn, GameSfx.UiClick, haptic: false);

            // 严丝合缝嵌入金属雷达底部凹槽的紧凑状态铭牌（尸潮实时数 + 全图展开提示，绝不撞角落铆钉！）
            _cdRadarHordeCntTxt = ForestUiWidgets.MakeText("HordeCnt", radarRoot, "尸潮0·全图", 9, new Color32(255, 198, 128, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(76f, 15f), outline: true);
            _cdRadarHordeCntTxt.enableWordWrapping = false;
            _cdRadarHordeCntTxt.enableAutoSizing = true;
            _cdRadarHordeCntTxt.fontSizeMin = 8f;
            _cdRadarHordeCntTxt.fontSizeMax = 10f;
            _cdRadarHordeCntTxt.raycastTarget = false;

            radarRoot.gameObject.SetActive(false); // 公路推进模式隐藏小地图，视野 100% 让给高架公路与尸潮！

            // 2f-hw. 右上角【大号 KILL! 爽感计数器 + 掉率倍率 + 自动托管】（安全避让微信胶囊！）
            _cdKillRoot = ForestUiWidgets.MakeRect("HighwayKillCounter", _cityDriveHud.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -(_capsuleClearPad + 4f)), new Vector2(142f, 70f));
            _cdKillNumTxt = ForestUiWidgets.MakeText("KillNum", _cdKillRoot, "0", 46, Color.white, TextAnchor.UpperRight,
                new Vector2(0f, 0.34f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, outline: true);
            _cdKillNumTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _cdKillNumTxt.enableWordWrapping = false;
            _cdKillNumTxt.raycastTarget = false;
            _cdKillLblTxt = ForestUiWidgets.MakeText("KillTag", _cdKillRoot, "KILL!", 17, ForestComicUiSkin.AccentGold, TextAnchor.LowerRight,
                new Vector2(0f, 0f), new Vector2(1f, 0.38f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero, outline: true);
            _cdKillLblTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _cdKillLblTxt.enableWordWrapping = false;
            _cdKillLblTxt.raycastTarget = false;

            // 掉率倍率胶囊（×1.0 / ×1.4 / ×1.8）
            _cdLootMultBg = ForestUiWidgets.MakeSlicedImage("HighwayLootMultBadge", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(28, 86, 108, 240),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -(_capsuleClearPad + 78f)), new Vector2(136f, 28f), false);
            _cdLootMultBg.raycastTarget = false;
            _cdLootMultTxt = ForestUiWidgets.MakeText("Txt", _cdLootMultBg.transform, "掉率 ×1.0", 14, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            ForestUiWidgets.SetCrispButtonStyle(_cdLootMultTxt);
            _cdLootMultTxt.raycastTarget = false;

            // 紧贴掉率下方的精简自动托管开关（136×32，彻底删去不再需要的广角缩放键！）
            Image autoBg = ForestUiWidgets.MakeSlicedImage("BtnAutoDrive", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(52, 156, 178, 248),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -(_capsuleClearPad + 112f)), new Vector2(136f, 32f), true);
            var autoBtn = autoBg.gameObject.AddComponent<Button>();
            autoBtn.targetGraphic = autoBg;
            autoBtn.onClick.AddListener(() => { if (_cityArena != null) _cityArena.AutoPilot = !_cityArena.AutoPilot; });
            ForestUiWidgets.AttachButtonFeedback(autoBtn, GameSfx.UiClick, haptic: false);
            _cdAutoBtnImg = autoBg;
            _cdAutoBtnLbl = ForestUiWidgets.MakeText("Lbl", autoBg.transform, "自动:关", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, 0f), outline: true);
            _cdAutoBtnLbl.enableWordWrapping = false;
            _cdAutoBtnLbl.enableAutoSizing = true;
            _cdAutoBtnLbl.fontSizeMin = 11f;
            _cdAutoBtnLbl.fontSizeMax = 14f;
            ForestUiWidgets.SetCrispButtonStyle(_cdAutoBtnLbl);
            _cdAutoBtnLbl.raycastTarget = false;

            Image zoomBg = ForestUiWidgets.MakeSlicedImage("BtnCameraZoom", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(74, 184, 206, 252),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -(_capsuleClearPad + 148f)), new Vector2(60f, 32f), true);
            _cdZoomBtnImg = zoomBg;
            _cdZoomBtnLbl = ForestUiWidgets.MakeText("Lbl", zoomBg.transform, "广角", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f), outline: true);
            zoomBg.gameObject.SetActive(false);

            // 自动开关下方紧凑【连斩徽章】（136×28）
            Image streakBg = ForestUiWidgets.MakeSlicedImage("CityKillStreakBadge", _cityDriveHud.transform, ForestComicUiSkin.SlimDarkPill, new Color32(28, 76, 92, 240),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -(_capsuleClearPad + 150f)), new Vector2(136f, 28f), false);
            _cdStreakBadgeGo = streakBg.gameObject;
            _cdStreakBadgeRt = streakBg.rectTransform;
            _cdStreakBadgeTxt = ForestUiWidgets.MakeText("Txt", streakBg.transform, "连斩×6", 13, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f), outline: true);
            ForestUiWidgets.SetCrispButtonStyle(_cdStreakBadgeTxt);
            _cdStreakBadgeGo.SetActive(false);

            // 2g. 底部左右对称双主动战斗技能键（把中路 460px 黄金区域 100% 留给战车与手指横滑！）
            _cdNitroBtn = BuildCityActiveSkillCircleButton(
                "BtnNitroRam", _cityDriveHud.transform,
                new Vector2(-74f, 146f + _bottomSafePad), 116f,
                ForestComicUiSkin.GetArt("ui_skill_socket_nitro", ForestComicUiSkin.CircleActionRing),
                ForestComicUiSkin.GetArt("ico_nitro", ForestComicUiSkin.GetArt("ico_wheel_go")),
                "氮气冲撞", "霸体前冲", -0.315f,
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
                new Vector2(74f, 146f + _bottomSafePad), 112f,
                ForestComicUiSkin.GetArt("ui_skill_socket_leader", ForestComicUiSkin.CircleActionRing),
                ForestComicUiSkin.GetArt("ico_skill_thermobaric"),
                "温压集束雷", "三连爆雷", -0.302f,
                out _cdLeaderSkillRing, out _cdLeaderSkillIco, out _cdLeaderCdMask, out _cdLeaderCdNum, out _cdLeaderSkillLbl, out _cdLeaderIntroTag, out _cdLeaderIntroTxt, out _cdLeaderPressHint);
            // 将车长绝技锚定至左下角与右下氮气对称，彻底解放中路视野！
            var leaderRt = _cdLeaderSkillBtn.GetComponent<RectTransform>();
            if (leaderRt != null)
            {
                leaderRt.anchorMin = new Vector2(0f, 0f);
                leaderRt.anchorMax = new Vector2(0f, 0f);
                leaderRt.anchoredPosition = new Vector2(74f, 146f + _bottomSafePad);
            }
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

            // 音量入口同步八边切角深钢金属底槽，与雷达及 Buff 芯片质感 100% 一体！
            RectTransform cityAudioRt = AttachCompactAudioButton(_cityDriveHud.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-156f, -(_capsuleClearPad + 12f)), new Vector2(48f, 48f), showSubLabel: false);
            Image cityAudioBg = cityAudioRt != null ? cityAudioRt.GetComponent<Image>() : null;
            if (cityAudioBg != null)
            {
                cityAudioBg.sprite = ForestComicUiSkin.BuffSocket;
                cityAudioBg.type = Image.Type.Simple;
                cityAudioBg.preserveAspect = true;
                cityAudioBg.color = new Color(1f, 1f, 1f, 0.96f);
            }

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

            Button reviveBtn = ForestUiWidgets.MakeJellyButton("BtnHighwayReviveAd", _lootSettleModal.transform,
                ForestComicUiSkin.BtnGreen, "视频紧急修车复活（保 100% 蓝图芯片）", 19,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(488f, 68f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.CityHighwayRevive, "丧尸城-战车原地复活",
                        () =>
                        {
                            if (_cityArena != null && _cityArena.TryReviveOnHighway())
                            {
                                _lootSettleModal.SetActive(false);
                                ForestAudioManager.Play(GameSfx.HeroReveal, 0.90f, 0.03f, 0.12f);
                                SpawnScreenCenterBanner("紧急抢修完成！战车满甲复活，冲向撤离点！");
                            }
                        },
                        err => SpawnScreenCenterBanner(err));
                }, out _);
            _lsAdReviveBtnGo = reviveBtn.gameObject;
            _lsAdReviveBtnGo.SetActive(false);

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

            // 6. 局内【全城战术总览】可展开大地图浮层（点击右上小雷达展开，暂停作战，一屏掌控全城街区/据点/撤离口/首领与尸潮热区！）
            BuildCityTacMapModal();
        }

        Button BuildCityActiveSkillCircleButton(
            string name, Transform parent, Vector2 anchoredPos, float diameter, Sprite socketSp, Sprite iconSp, string labelText, string introHint, float labelYOffsetRatio,
            out Image ringImg, out Image icoImg, out Image cdMaskImg, out TextMeshProUGUI cdNumTxt,
            out TextMeshProUGUI pillLbl, out GameObject introTagGo, out TextMeshProUGUI introTagTxt, out CitySkillLongPressHint pressHint)
        {
            RectTransform rt = ForestUiWidgets.MakeRect(name, parent,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, new Vector2(diameter, diameter));
            ringImg = rt.gameObject.AddComponent<Image>();
            ringImg.sprite = socketSp != null ? socketSp : ForestComicUiSkin.CircleActionRing;
            ringImg.preserveAspect = true;
            ringImg.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = ringImg;
            ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, haptic: true);
            pressHint = rt.gameObject.AddComponent<CitySkillLongPressHint>();

            // 居中嵌入凹陷深蓝战术镜片正中，精准避开底部一体集成金属铭牌！
            icoImg = ForestUiWidgets.MakeIcon("Ico", rt, iconSp, new Vector2(0f, diameter * 0.065f), new Vector2(diameter * 0.50f, diameter * 0.50f));
            icoImg.raycastTarget = false;

            // 360° 扇形冷却旋转遮罩（严丝合缝贴合内圆镜片）+ 醒目倒计时秒数
            RectTransform cdRt = ForestUiWidgets.MakeRect("CdRadialMask", rt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, diameter * 0.06f), new Vector2(diameter * 0.66f, diameter * 0.66f));
            cdMaskImg = cdRt.gameObject.AddComponent<Image>();
            cdMaskImg.sprite = ForestComicUiSkin.WhiteSoftCircle;
            cdMaskImg.color = new Color(0.04f, 0.07f, 0.14f, 0.74f);
            cdMaskImg.type = Image.Type.Filled;
            cdMaskImg.fillMethod = Image.FillMethod.Radial360;
            cdMaskImg.fillOrigin = (int)Image.Origin360.Top;
            cdMaskImg.fillClockwise = false;
            cdMaskImg.fillAmount = 0f;
            cdMaskImg.raycastTarget = false;

            cdNumTxt = ForestUiWidgets.MakeText("CdNum", rt, "", 26, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, diameter * 0.07f), Vector2.zero, outline: true);
            cdNumTxt.raycastTarget = false;

            // 直接坐落于手绘平面底座自带的一体铭牌槽中，升级 2048 锐利字效！
            pillLbl = ForestUiWidgets.MakeText("Lbl", rt, labelText, 13, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, diameter * labelYOffsetRatio), new Vector2(diameter * 0.62f, 22f), outline: true);
            pillLbl.enableWordWrapping = false;
            pillLbl.enableAutoSizing = true;
            pillLbl.fontSizeMin = 9.5f;
            pillLbl.fontSizeMax = 13.5f;
            ForestUiWidgets.SetCrispButtonStyle(pillLbl);
            pillLbl.raycastTarget = false;

            // 开局 4.5s 轻巧引导微标（溪水深青平涂胶囊）
            Image introPill = ForestUiWidgets.MakeSlicedImage("IntroTag", rt, ForestComicUiSkin.SlimDarkPill, new Color32(28, 82, 98, 240),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(92f, 22f), false);
            introPill.raycastTarget = false;
            introTagTxt = ForestUiWidgets.MakeText("Txt", introPill.transform, introHint, 11, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f));
            ForestUiWidgets.SetCrispButtonStyle(introTagTxt);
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
            if (_cityTacMapModal != null) _cityTacMapModal.SetActive(false);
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

        // =====================================================================
        // 全城战术总览浮层（点击右上角手绘雷达展开：手绘俯视街区 + 真实物资图标据点 + 柔光尸潮热区 + 视野扫区！）
        // =====================================================================
        static void BuildRadarStreetUnderlay(Transform parent, float mapHalf, bool isFullMap)
        {
            Sprite artBg = ForestComicUiSkin.GetArt("city_tactical_map_bg");
            if (artBg != null)
            {
                RectTransform artRt = ForestUiWidgets.Stretch("TacticalMapArtBg", parent);
                Image artImg = artRt.gameObject.AddComponent<Image>();
                artImg.sprite = artBg;
                artImg.color = isFullMap ? new Color(0.96f, 0.98f, 1f, 1f) : new Color(0.92f, 0.95f, 1f, 1f);
                artImg.raycastTarget = false;
                return;
            }

            float span = mapHalf * 2f;
            Image bg = ForestUiWidgets.MakeSlicedImage("AsphaltBg", parent, null, new Color32(16, 22, 36, 232),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
            bg.raycastTarget = false;

            float roadW = span * 0.22f;
            Color32 roadCol = new Color32(34, 46, 68, 240);
            Image roadH = ForestUiWidgets.MakeSlicedImage("RoadH", parent, null, roadCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(span, roadW), false);
            Image roadV = ForestUiWidgets.MakeSlicedImage("RoadV", parent, null, roadCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(roadW, span), false);
            roadH.raycastTarget = roadV.raycastTarget = false;
        }

        static RectTransform BuildHollowRectFrame(string name, Transform parent, Vector2 size, float thickness, Color borderColor, Color? fillColor = null)
        {
            RectTransform rt = ForestUiWidgets.MakeRect(name, parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            if (fillColor.HasValue && fillColor.Value.a > 0.001f)
            {
                Image fill = ForestUiWidgets.MakeSlicedImage("Fill", rt, null, fillColor.Value,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false);
                fill.raycastTarget = false;
            }
            Image top = ForestUiWidgets.MakeSlicedImage("Top", rt, null, borderColor,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, thickness), false);
            Image bot = ForestUiWidgets.MakeSlicedImage("Bot", rt, null, borderColor,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, thickness), false);
            Image left = ForestUiWidgets.MakeSlicedImage("Left", rt, null, borderColor,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(thickness, 0f), false);
            Image right = ForestUiWidgets.MakeSlicedImage("Right", rt, null, borderColor,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(thickness, 0f), false);
            top.raycastTarget = bot.raycastTarget = left.raycastTarget = right.raycastTarget = false;
            return rt;
        }

        void BuildCityTacMapModal()
        {
            _cityTacMapModal = MakeModalMask("CityTacMapModal", 0.80f, CloseCityTacMapModal);
            Image panel = ForestUiWidgets.MakeSlicedImage("Panel", _cityTacMapModal.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(640f, 764f), true);

            ForestUiWidgets.MakeText("Title", panel.transform, "全城战术总览", 25, ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(-100f, 34f));

            _tacMapSubTxt = ForestUiWidgets.MakeText("Sub", panel.transform, "丧尸城 · 尸潮 0只 · 据点 0/7", 13, ForestComicUiSkin.InkHeaderLight, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -52f), new Vector2(-100f, 22f));

            ForestUiWidgets.MakeJellyButton("BtnClose", panel.transform, ForestComicUiSkin.BtnRed, "×", 25,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(46f, 46f), CloseCityTacMapModal, out _);

            // 中央 528×528 手绘铆钉金属雷达大棋盘（内部 408×398 手绘俯视街区窗格 + RectMask2D 严格裁切！）
            RectTransform boardShell = ForestUiWidgets.MakeRect("TacMapShell", panel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(528f, 528f));

            _tacMapBoardRt = ForestUiWidgets.MakeRect("TacMapBoard", boardShell,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(410f, 400f));
            _tacMapBoardRt.gameObject.AddComponent<RectMask2D>();
            BuildRadarStreetUnderlay(_tacMapBoardRt, 205f, isFullMap: true);

            // 1. 当前屏幕视野淡青等距扫描区（置于所有据点/文字下方，柔和不刺眼且绝不割字！）
            _tacMapCamFrameRt = BuildHollowRectFrame("TacCamViewport", _tacMapBoardRt, new Vector2(140f, 180f), 1.8f,
                new Color(0.68f, 0.94f, 1f, 0.36f), new Color(0.48f, 0.88f, 1f, 0.08f));
            _tacMapCamFrameRt.localRotation = Quaternion.Euler(0f, 0f, -45f);

            Sprite heatDotSp = GetRadarHeatDotSprite();
            Sprite ringedDotSp = GetRadarRingedDotSprite();

            // 2. 48 枚柔和红热力尸潮光点
            for (int z = 0; z < 48; z++)
            {
                RectTransform zRt = ForestUiWidgets.MakeRect("TacZombie_" + z, _tacMapBoardRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
                Image zImg = zRt.gameObject.AddComponent<Image>();
                zImg.sprite = heatDotSp;
                zImg.color = new Color32(255, 62, 68, 224);
                zImg.raycastTarget = false;
                zRt.gameObject.SetActive(false);
                _tacMapZombiePool.Add(zImg);
            }

            // 3. 7 座搜刮据点标牌（圆形漫画图标徽章 + 真实物资图标 + 紧凑深色底标，在细腻屋顶图上 100% 清晰！）
            for (int i = 0; i < 8; i++)
            {
                RectTransform pRoot = ForestUiWidgets.MakeRect("TacPoi_" + i, _tacMapBoardRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 46f));
                RectTransform badgeRt = ForestUiWidgets.MakeRect("Badge", pRoot,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(28f, 28f));
                Image badgeImg = badgeRt.gameObject.AddComponent<Image>();
                badgeImg.sprite = ringedDotSp;
                badgeImg.color = new Color32(255, 206, 68, 255);
                badgeImg.raycastTarget = false;
                Image resIco = ForestUiWidgets.MakeIcon("ResIco", badgeRt, ForestComicUiSkin.ResIcon(SurvRes.Scrap), Vector2.zero, new Vector2(18f, 18f));
                resIco.raycastTarget = false;

                Image lblPill = ForestUiWidgets.MakeSlicedImage("LblBg", pRoot, ForestComicUiSkin.SlimDarkPill, new Color32(12, 18, 32, 224),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(92f, 18f), false);
                lblPill.raycastTarget = false;
                TextMeshProUGUI lbl = ForestUiWidgets.MakeText("Lbl", lblPill.transform, "据点", 11, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, 0f), outline: true);
                lbl.enableWordWrapping = false;
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 9f;
                lbl.fontSizeMax = 11f;
                lbl.raycastTarget = false;

                pRoot.gameObject.SetActive(false);
                _tacMapPoiRoots.Add(pRoot);
                _tacMapPoiDots.Add(badgeImg);
                _tacMapPoiIcons.Add(resIco);
                _tacMapPoiLbls.Add(lbl);
            }

            // 4. 双侧高速撤离门绿标（亮翠绿徽章 + 深色绿边底标）
            for (int g = 0; g < 4; g++)
            {
                RectTransform gRoot = ForestUiWidgets.MakeRect("TacGate_" + g, _tacMapBoardRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 42f));
                RectTransform dRt = ForestUiWidgets.MakeRect("Dot", gRoot,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(24f, 24f));
                Image dImg = dRt.gameObject.AddComponent<Image>();
                dImg.sprite = ringedDotSp;
                dImg.color = new Color32(46, 242, 118, 255);
                dImg.raycastTarget = false;
                Image gIco = ForestUiWidgets.MakeIcon("Ico", dRt, ForestComicUiSkin.GetArt("ico_wheel_go", GetNavChevronSprite()), Vector2.zero, new Vector2(15f, 15f));
                gIco.raycastTarget = false;

                Image gPill = ForestUiWidgets.MakeSlicedImage("LblBg", gRoot, ForestComicUiSkin.SlimDarkPill, new Color32(14, 48, 28, 232),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(46f, 17f), false);
                gPill.raycastTarget = false;
                TextMeshProUGUI lbl = ForestUiWidgets.MakeText("Lbl", gPill.transform, "撤离", 11, new Color32(124, 255, 176, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
                lbl.enableWordWrapping = false;
                lbl.raycastTarget = false;
                gRoot.gameObject.SetActive(false);
                _tacMapGateRoots.Add(gRoot);
            }

            // 5. 青色超频芯片舱标（电磁图标徽章 + 深青底标）
            for (int c = 0; c < 4; c++)
            {
                RectTransform cRoot = ForestUiWidgets.MakeRect("TacPod_" + c, _tacMapBoardRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 38f));
                RectTransform dRt = ForestUiWidgets.MakeRect("Dot", cRoot,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(22f, 22f));
                Image dImg = dRt.gameObject.AddComponent<Image>();
                dImg.sprite = ringedDotSp;
                dImg.color = new Color32(118, 246, 255, 255);
                dImg.raycastTarget = false;
                Image cIco = ForestUiWidgets.MakeIcon("Ico", dRt, ForestComicUiSkin.GetArt("orb_tesla_storm"), Vector2.zero, new Vector2(15f, 15f));
                cIco.raycastTarget = false;

                Image cPill = ForestUiWidgets.MakeSlicedImage("LblBg", cRoot, ForestComicUiSkin.SlimDarkPill, new Color32(14, 44, 58, 228),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(44f, 16f), false);
                cPill.raycastTarget = false;
                TextMeshProUGUI lbl = ForestUiWidgets.MakeText("Lbl", cPill.transform, "超频", 10, new Color32(154, 248, 255, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
                lbl.enableWordWrapping = false;
                lbl.raycastTarget = false;
                cRoot.gameObject.SetActive(false);
                _tacMapPodRoots.Add(cRoot);
            }

            // 6. 区域首领紫标（狂暴徽章 + 深紫底标）
            _tacMapBossRoot = ForestUiWidgets.MakeRect("TacBoss", _tacMapBoardRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 46f));
            RectTransform bDotRt = ForestUiWidgets.MakeRect("Dot", _tacMapBossRoot,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(28f, 28f));
            Image bDotImg = bDotRt.gameObject.AddComponent<Image>();
            bDotImg.sprite = ringedDotSp;
            bDotImg.color = new Color32(218, 86, 255, 255);
            bDotImg.raycastTarget = false;
            Image bIco = ForestUiWidgets.MakeIcon("Ico", bDotRt, ForestComicUiSkin.GetArt("ico_badge_berserk"), Vector2.zero, new Vector2(18f, 18f));
            bIco.raycastTarget = false;

            Image bPill = ForestUiWidgets.MakeSlicedImage("LblBg", _tacMapBossRoot, ForestComicUiSkin.SlimDarkPill, new Color32(48, 16, 62, 236),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(46f, 17f), false);
            bPill.raycastTarget = false;
            TextMeshProUGUI bLbl = ForestUiWidgets.MakeText("Lbl", bPill.transform, "首领", 11, new Color32(246, 176, 255, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            bLbl.enableWordWrapping = false;
            bLbl.raycastTarget = false;
            _tacMapBossRoot.gameObject.SetActive(false);

            // 7. 战车当前方位大箭头（附柔和白金定位光环）
            _tacMapPlayerDot = ForestUiWidgets.MakeRect("TacPlayerArrow", _tacMapBoardRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            Image pHalo = ForestUiWidgets.MakeRect("Halo", _tacMapPlayerDot,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f)).gameObject.AddComponent<Image>();
            pHalo.sprite = heatDotSp;
            pHalo.color = new Color32(255, 238, 138, 135);
            pHalo.raycastTarget = false;
            Image pImg = _tacMapPlayerDot.gameObject.AddComponent<Image>();
            pImg.sprite = GetNavChevronSprite();
            pImg.color = new Color32(255, 252, 218, 255);
            pImg.raycastTarget = false;

            // 覆盖手绘美漫铆钉金属外框（528×528，透明内窗严密框住手绘街区地图！）
            Sprite modalBezelSp = ForestComicUiSkin.GetArt("ui_radar_bezel");
            Image modalBezel = ForestUiWidgets.Stretch("TacBezelOverlay", boardShell).gameObject.AddComponent<Image>();
            modalBezel.sprite = modalBezelSp != null ? modalBezelSp : ForestComicUiSkin.DarkPill;
            modalBezel.type = modalBezelSp != null ? Image.Type.Simple : Image.Type.Sliced;
            modalBezel.preserveAspect = modalBezelSp != null;
            modalBezel.raycastTarget = false;

            // 底部清晰带描边圆点图例栏
            Color32[] legCols =
            {
                new Color32(255, 206, 68, 255),
                new Color32(46, 242, 118, 255),
                new Color32(255, 62, 70, 255),
                new Color32(218, 92, 255, 255),
                new Color32(118, 246, 255, 255),
            };
            string[] legTxts = { "据点", "撤离", "尸潮", "首领", "超频" };
            for (int l = 0; l < legTxts.Length; l++)
            {
                float lx = -208f + l * 104f;
                RectTransform itemRt = ForestUiWidgets.MakeRect("Legend_" + l, panel.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(lx, -276f), new Vector2(96f, 24f));
                RectTransform dotL = ForestUiWidgets.MakeRect("Dot", itemRt,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(14f, 14f));
                Image dL = dotL.gameObject.AddComponent<Image>();
                dL.sprite = ringedDotSp;
                dL.color = legCols[l];
                dL.raycastTarget = false;
                TextMeshProUGUI tL = ForestUiWidgets.MakeText("Txt", itemRt, legTxts[l], 14, new Color32(236, 244, 255, 255), TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(15f, 0f), new Vector2(-28f, 0f));
                tL.enableWordWrapping = false;
                tL.raycastTarget = false;
            }

            ForestUiWidgets.MakeJellyButton("BtnResumeFromMap", panel.transform, ForestComicUiSkin.BtnGreen, "继续作战", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(228f, 48f), CloseCityTacMapModal, out _);

            _cityTacMapModal.SetActive(false);
        }

        public void OpenCityTacMapModal()
        {
            if (_cityArena == null || !_cityArena.IsRunning || _cityArena.IsSettling || _cityArena.IsPausedForOverclock || _cityTacMapModal == null) return;
            if (_cityStatSheetModal != null) _cityStatSheetModal.SetActive(false);
            _cityTouchZone?.ResetJoystick();
            HideCitySkillTooltip();
            ClearFloatingPopupsAndBannerForModal();
            _cityArena.IsPausedForStats = true;
            RefreshCityTacMapModal();
            _cityTacMapModal.transform.SetAsLastSibling();
            _cityTacMapModal.SetActive(true);
            RefreshCityNavWaypoints();
        }

        public void CloseCityTacMapModal()
        {
            if (_cityTacMapModal != null) _cityTacMapModal.SetActive(false);
            if (_cityArena != null) _cityArena.IsPausedForStats = false;
        }

        void RefreshCityTacMapModal()
        {
            if (_cityArena == null || _tacMapBoardRt == null) return;
            const float halfBoard = 186f;
            string siteName = _cityArena.CurrentSite != null ? _cityArena.CurrentSite.name : "丧尸城";
            _tacMapSubTxt.text = $"{siteName} ★{_cityArena.HeatLevel}  ·  尸潮 {_cityArena.LiveZombieCount}只  ·  据点 {_cityArena.ClearedPoiCount}/{_cityArena.TotalPoiCount}";

            // 1. 尸潮热力红点分布
            _cityArena.FillZombieHeatBlips(_radarZombiePosBuf, _tacMapZombiePool.Count);
            for (int i = 0; i < _tacMapZombiePool.Count; i++)
            {
                bool show = i < _radarZombiePosBuf.Count;
                _tacMapZombiePool[i].gameObject.SetActive(show);
                if (show) _tacMapZombiePool[i].rectTransform.anchoredPosition = _radarZombiePosBuf[i] * halfBoard;
            }

            // 2. 当前屏幕可见视野淡青扫描区
            _cityArena.GetCameraRadarViewport(out Vector2 camC, out Vector2 camHalf);
            if (_tacMapCamFrameRt != null)
            {
                _tacMapCamFrameRt.anchoredPosition = camC * halfBoard;
                _tacMapCamFrameRt.sizeDelta = new Vector2(
                    Mathf.Clamp(camHalf.x * 2f * halfBoard, 44f, halfBoard * 1.92f),
                    Mathf.Clamp(camHalf.y * 2f * halfBoard, 44f, halfBoard * 1.92f));
            }

            // 3. 所有 7 座搜刮据点（配真实物资图标徽章，已搜空变暗绿灰）
            var pois = _cityArena.Pois;
            for (int i = 0; i < _tacMapPoiRoots.Count; i++)
            {
                if (i >= pois.Count) { _tacMapPoiRoots[i].gameObject.SetActive(false); continue; }
                var p = pois[i];
                _tacMapPoiRoots[i].gameObject.SetActive(true);
                Vector2 uv = ForestCityVectorVfx.WorldToIso(p.pos) / ForestCityScavengeArena.IsoClamp;
                Vector2 norm = new Vector2(Mathf.Clamp(uv.x, -0.82f, 0.82f), Mathf.Clamp(uv.y, -0.82f, 0.82f));
                _tacMapPoiRoots[i].anchoredPosition = norm * halfBoard;
                if (i < _tacMapPoiIcons.Count && _tacMapPoiIcons[i] != null)
                {
                    _tacMapPoiIcons[i].sprite = p.tier == 2
                        ? ForestComicUiSkin.ResIcon(SurvRes.MutantChip)
                        : ForestComicUiSkin.ResIcon(p.mainRes);
                    _tacMapPoiIcons[i].color = p.completed ? new Color(0.65f, 0.72f, 0.70f, 0.65f) : Color.white;
                }
                if (p.completed)
                {
                    _tacMapPoiDots[i].color = new Color32(96, 126, 118, 196);
                    _tacMapPoiLbls[i].color = new Color32(150, 184, 174, 210);
                    _tacMapPoiLbls[i].text = "已搜空";
                }
                else if (p.tier == 2)
                {
                    _tacMapPoiDots[i].color = new Color32(255, 86, 64, 255);
                    _tacMapPoiLbls[i].color = new Color32(255, 196, 152, 255);
                    _tacMapPoiLbls[i].text = "重宝金库";
                }
                else
                {
                    _tacMapPoiDots[i].color = new Color32(255, 206, 68, 255);
                    _tacMapPoiLbls[i].color = new Color32(255, 240, 178, 255);
                    _tacMapPoiLbls[i].text = p.title;
                }
            }

            // 4. 撤离口、超频舱、首领
            _cityArena.FillRadarBlips(_radarBlipBuf);
            int gateIdx = 0, podIdx = 0;
            bool bossShown = false;
            for (int i = 0; i < _radarBlipBuf.Count; i++)
            {
                var b = _radarBlipBuf[i];
                if (b.kind == 2 && gateIdx < _tacMapGateRoots.Count)
                {
                    _tacMapGateRoots[gateIdx].gameObject.SetActive(true);
                    Vector2 clamped = new Vector2(Mathf.Clamp(b.normPos.x, -0.84f, 0.84f), Mathf.Clamp(b.normPos.y, -0.84f, 0.84f));
                    _tacMapGateRoots[gateIdx].anchoredPosition = clamped * halfBoard;
                    gateIdx++;
                }
                else if (b.kind == 5 && podIdx < _tacMapPodRoots.Count)
                {
                    _tacMapPodRoots[podIdx].gameObject.SetActive(true);
                    Vector2 clamped = new Vector2(Mathf.Clamp(b.normPos.x, -0.84f, 0.84f), Mathf.Clamp(b.normPos.y, -0.84f, 0.84f));
                    _tacMapPodRoots[podIdx].anchoredPosition = clamped * halfBoard;
                    podIdx++;
                }
                else if (b.kind == 4 && _tacMapBossRoot != null)
                {
                    _tacMapBossRoot.gameObject.SetActive(true);
                    _tacMapBossRoot.anchoredPosition = b.normPos * halfBoard + new Vector2(0f, 18f);
                    bossShown = true;
                }
            }
            for (int g = gateIdx; g < _tacMapGateRoots.Count; g++) _tacMapGateRoots[g].gameObject.SetActive(false);
            for (int c = podIdx; c < _tacMapPodRoots.Count; c++) _tacMapPodRoots[c].gameObject.SetActive(false);
            if (_tacMapBossRoot != null && !bossShown) _tacMapBossRoot.gameObject.SetActive(false);

            // 5. 玩家战车位置与精准等距朝向箭头
            Vector2 pUv = ForestCityVectorVfx.WorldToIso(_cityArena.TruckWorldPos) / ForestCityScavengeArena.IsoClamp;
            Vector2 pNorm = new Vector2(Mathf.Clamp(pUv.x, -0.88f, 0.88f), Mathf.Clamp(pUv.y, -0.88f, 0.88f));
            _tacMapPlayerDot.anchoredPosition = pNorm * halfBoard;
            Vector2 isoFacing = ForestCityVectorVfx.WorldToIso(_cityArena.TruckFacingDir);
            if (isoFacing.sqrMagnitude > 1e-4f)
                _tacMapPlayerDot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(isoFacing.y, isoFacing.x) * Mathf.Rad2Deg);
        }

        void BuildCityHordeThreatPointer(Transform parent)
        {
            Image bg = ForestUiWidgets.MakeSlicedImage("NavHordeThreat", parent, ForestComicUiSkin.SlimDarkPill, new Color32(148, 22, 32, 232),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 28f), false);
            bg.raycastTarget = false;
            _cdHordeThreatRt = bg.rectTransform;
            _cdHordeThreatBgImg = bg;

            RectTransform aRt = ForestUiWidgets.MakeRect("Arrow", bg.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(15f, 0f), new Vector2(18f, 18f));
            _cdHordeThreatArrowImg = aRt.gameObject.AddComponent<Image>();
            _cdHordeThreatArrowImg.sprite = GetNavChevronSprite();
            _cdHordeThreatArrowImg.color = new Color32(255, 92, 92, 255);
            _cdHordeThreatArrowImg.raycastTarget = false;
            _cdHordeThreatArrowRt = aRt;

            _cdHordeThreatTxt = ForestUiWidgets.MakeText("Txt", bg.transform, "尸潮 12", 12, new Color32(255, 222, 214, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(-30f, 0f));
            _cdHordeThreatTxt.enableWordWrapping = false;
            _cdHordeThreatTxt.raycastTarget = false;
            _cdHordeThreatRt.gameObject.SetActive(false);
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

            ForestUiWidgets.MakeJellyButton("BtnStay", panel.transform, ForestComicUiSkin.BtnGreen, "继续突围", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-128f, 28f), new Vector2(216f, 62f),
                () =>
                {
                    if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
                    if (_cityArena != null) _cityArena.IsPausedForStats = false;
                }, out _);

            ForestUiWidgets.MakeJellyButton("BtnConfirmAbandon", panel.transform, ForestComicUiSkin.BtnRed, "确认放弃", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(128f, 28f), new Vector2(216f, 62f),
                () =>
                {
                    if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
                    if (_cityArena != null) _cityArena.IsPausedForStats = false;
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
                _cityArena.IsPausedForStats = true;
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

        static Sprite GetRadarRingedDotSprite()
        {
            if (_radarRingedDotSprite != null) return _radarRingedDotSprite;
            int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                    if (d <= 0.72f)
                    {
                        float spec = Mathf.Clamp01(1f - d * 0.45f);
                        byte c = (byte)Mathf.RoundToInt(Mathf.Lerp(218f, 255f, spec));
                        px[y * s + x] = new Color32(c, c, c, 255);
                    }
                    else if (d <= 0.94f)
                    {
                        float a = Mathf.Clamp01((0.96f - d) * 18f);
                        px[y * s + x] = new Color32(16, 22, 36, (byte)Mathf.RoundToInt(a * 245f));
                    }
                    else
                    {
                        px[y * s + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _radarRingedDotSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return _radarRingedDotSprite;
        }

        static Sprite GetRadarHeatDotSprite()
        {
            if (_radarHeatDotSprite != null) return _radarHeatDotSprite;
            int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 1.9f) * 0.65f;
                    float core = Mathf.Clamp01((0.46f - d) * 6.5f);
                    float a = Mathf.Clamp01(halo + core * 0.85f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _radarHeatDotSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return _radarHeatDotSprite;
        }

        public void OpenCityDistrictSelector()
        {
            CloseAllModals();
            if (!_sim.CanLaunchCityRun)
            {
                JumpToNodeById("relic_truck");
                return;
            }
            RefreshCityDistrictSelector();
            _citySelectModal.SetActive(true);
        }

        void RefreshCityDistrictSelector()
        {
            if (_citySelectModal == null) return;
            _sim.EnsureDailyReset();

            HeroSpec co = _sim.GetActiveCoDriverHero();
            int haloPct = Mathf.RoundToInt(_sim.GetTruckCampHaloPct() * 100f);
            _csTopPowerSummaryTxt.text =
                $"战车评分 {_sim.WarTruckTotalPowerScore} (营地光环+{haloPct}%) · 破障Lv.{_sim.TruckBreakableBarricadeTier} · 毒抗{_sim.LeaderHazardResistPct}%\n" +
                $"副驾：{(co != null ? co.name : "未指派")} · 口粮 {_sim.Get(SurvRes.Ration)} · 芯片 {_sim.Get(SurvRes.MutantChip)}";

            if (_csFuelTxt != null)
                _csFuelTxt.text = $"战车燃油 {_sim.DieselFuel}/{ForestSurvivalSim.MaxDieselFuel}";
            if (_csFuelAdBtnImg != null && _csFuelAdBtnLbl != null)
            {
                bool canFuelAd = _sim.CanWatchAd(MoriAdPlacement.CityFuelRefill, out _);
                _csFuelAdBtnImg.sprite = canFuelAd ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
                _csFuelAdBtnLbl.text = canFuelAd ? "视频+2油" : "已满次";
            }

            int selTier = Mathf.Clamp(_sim.SelectedCityThreatTier, 0, 2);
            string[] tierTitles = { "普通 (1.0×掉宝)", "精英 (1.55×掉宝)", "极危 (2.25×掉宝)" };
            for (int tt = 0; tt < 3; tt++)
            {
                if (_csThreatBtnImgs[tt] != null)
                    _csThreatBtnImgs[tt].sprite = tt == selTier ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
                if (_csThreatBtnLbls[tt] != null)
                    _csThreatBtnLbls[tt].text = tt == selTier ? $"★{tierTitles[tt]}" : tierTitles[tt];
            }

            for (int i = 0; i < 5; i++)
            {
                CitySiteDef s = _sim.CitySites[i];
                bool zoneUnlocked = _sim.IsCityZoneUnlocked(i);
                bool tierUnlocked = _sim.IsCityThreatTierUnlocked(i, selTier);
                bool shelterOk = _sim.ShelterLevel >= s.requireShelterLv;
                bool canNow = _sim.CanStartCityRun(i, selTier, out _);

                bool gearWarn = (_sim.TruckBreakableBarricadeTier < s.reqRamLv) || (_sim.LeaderHazardResistPct < s.reqHazardResistPct);
                _csZoneReqTxts[i].color = gearWarn ? new Color32(214, 92, 42, 255) : (Color)ForestComicUiSkin.AccentGreen;

                if (!zoneUnlocked)
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGrey;
                    _csSiteBtnLbls[i].text = (i > 0 && !_sim.RoadOpened) ? "需开出山路障" : $"通关Z{i}首领开";
                }
                else if (!shelterOk)
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGrey;
                    _csSiteBtnLbls[i].text = $"需议事厅Lv.{s.requireShelterLv}";
                }
                else if (!tierUnlocked)
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGrey;
                    _csSiteBtnLbls[i].text = selTier == 1 ? "先通本区普通" : "先通本区精英";
                }
                else
                {
                    _csSiteBtns[i].GetComponent<Image>().sprite = canNow ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
                    _csSiteBtnLbls[i].text = $"油1 粮{s.rationCost}";
                }
            }
        }

        public void LaunchCityRunForSite(int siteIdx)
        {
            int idx = Mathf.Clamp(siteIdx, 0, _sim.CitySites.Length - 1);
            CitySiteDef s = _sim.CitySites[idx];
            int tier = Mathf.Clamp(_sim.SelectedCityThreatTier, 0, 2);
            if (!_sim.TryConsumeCityRunEntryCost(idx, tier, out string denyReason))
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.10f);
                SpawnScreenCenterBanner(denyReason);
                RefreshCityDistrictSelector();
                return;
            }

            if ((_world != null && _world.Arena != null && _world.Arena.IsBattleActive)
                || (_waveCombatHud != null && _waveCombatHud.activeSelf)
                || (_arenaResultModal != null && _arenaResultModal.activeSelf))
            {
                ExitArenaAndCloseResult();
            }

            CloseAllModals();
            if (_lootSettleModal != null) _lootSettleModal.SetActive(false);
            if (_comicDialogOverlay != null) _comicDialogOverlay.SetActive(false);
            _dialogQueue.Clear();
            _mainHudLayer.SetActive(false);
            _worldTrackLayer.SetActive(false);
            _cityDriveHud.SetActive(true);
            _cityTouchZone?.ResetJoystick();
            ClearCityHudOverlays();
            ClearFloatingPopupsAndBannerForModal();

            // 同步本局车长主动绝技图标、短名与开局 4.5s 轻提示标签
            _cdLeaderSkillIco.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderSkillIconKey(_sim.SelectedLeaderSkill));
            _cdLeaderSkillLbl.text = GetLeaderSkillBtnShortName(_sim.SelectedLeaderSkill);
            _cdSkillIntroTimer = 4.2f;
            _cdSwipeHintTimer = 3.8f;
            if (_cdSwipeHintGo != null)
            {
                _cdSwipeHintGo.SetActive(true);
                if (_cdSwipeHintCg != null) _cdSwipeHintCg.alpha = 1f;
            }
            if (_cdKillNumTxt != null) _cdKillNumTxt.text = "0";
            if (_cdKillRoot != null) _cdKillRoot.localScale = Vector3.one;
            _cdKillPopTimer = 0f;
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
            if (_cityTacMapModal != null) _cityTacMapModal.SetActive(false);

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
            _cdSwipeHintTimer = 0f;
            _cdKillPopTimer = 0f;
            if (_cdSwipeHintGo != null) _cdSwipeHintGo.SetActive(false);
            for (int i = 0; i < _hwGateLabels.Length; i++)
                if (_hwGateLabels[i].rt != null) _hwGateLabels[i].rt.gameObject.SetActive(false);
            for (int i = 0; i < _hwCrateLabels.Length; i++)
                if (_hwCrateLabels[i].rt != null) _hwCrateLabels[i].rt.gameObject.SetActive(false);
            if (_cdTopRibbonGo != null) _cdTopRibbonGo.SetActive(false);
            if (_cdStatusStripGo != null) _cdStatusStripGo.SetActive(false);
            if (_cdStreakBadgeGo != null) _cdStreakBadgeGo.SetActive(false);
            for (int p = 0; p < _cdNavPins.Length; p++)
                if (_cdNavPins[p].rootRt != null) _cdNavPins[p].rootRt.gameObject.SetActive(false);
            if (_cdHordeThreatRt != null) _cdHordeThreatRt.gameObject.SetActive(false);
            if (_cityOverclockModal != null) _cityOverclockModal.SetActive(false);
            if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
            if (_cityStatSheetModal != null) _cityStatSheetModal.SetActive(false);
            if (_cityTacMapModal != null) _cityTacMapModal.SetActive(false);
            if (_cdSkillTipGo != null) _cdSkillTipGo.SetActive(false);
            if (_cdNitroIntroTag != null) _cdNitroIntroTag.SetActive(false);
            if (_cdLeaderIntroTag != null) _cdLeaderIntroTag.SetActive(false);
            for (int i = 0; i < _cdBuffSlots.Length; i++)
                if (_cdBuffSlots[i] != null) _cdBuffSlots[i].SetActive(false);
            for (int i = 0; i < _cityPoiWorldTags.Count; i++)
                if (_cityPoiWorldTags[i] != null) _cityPoiWorldTags[i].gameObject.SetActive(false);
            for (int i = 0; i < _cityPodWorldTags.Count; i++)
                if (_cityPodWorldTags[i] != null) _cityPodWorldTags[i].gameObject.SetActive(false);
            if (_cdTruckProgRoot != null) _cdTruckProgRoot.gameObject.SetActive(false);
            _lastObservedKillStreak = 0;
            _streakPopTimer = 0f;
        }

        void EnqueueCityLootFeed(SurvRes res, int amount)
        {
            if (amount <= 0 || _cityDriveHud == null || _cityArena == null) return;
            if (_cityLootPops.Count >= 5) return;

            // 清晰展示获得物资图标 + 物资中文名 + 数量，直接从战车上方清晰飘起不压炮塔
            Vector2 cp = WorldToCanvas(_cityArena.TruckWorldPos + new Vector2(UnityEngine.Random.Range(-0.48f, 0.48f), 1.38f));
            RectTransform rt = ForestUiWidgets.MakeRect("LootMicroPop", _cityDriveHud.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), cp, new Vector2(156f, 30f));
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;

            Image ico = ForestUiWidgets.MakeIcon("Ico", rt, GetEconResIcon(res), new Vector2(-56f, 0f), new Vector2(26f, 26f));
            ico.raycastTarget = false;
            string resLabel = ForestSurvivalSim.ResName(res);
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Val", rt, $"{resLabel} +{amount}", 15, new Color32(255, 236, 98, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(-36f, 0f), outline: true);
            txt.enableWordWrapping = false;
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
            if (_cityTacMapModal != null) _cityTacMapModal.SetActive(false);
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

            // 1b. 开局 4.2s 双主动技能轻引导 & 左右滑动提示自然淡出
            if (_cdSkillIntroTimer > 0f)
            {
                _cdSkillIntroTimer -= dt;
                if (_cdSkillIntroTimer <= 0f)
                {
                    if (_cdNitroIntroTag != null) _cdNitroIntroTag.SetActive(false);
                    if (_cdLeaderIntroTag != null) _cdLeaderIntroTag.SetActive(false);
                }
            }
            if (_cdSwipeHintTimer > 0f && _cdSwipeHintGo != null && _cdSwipeHintGo.activeSelf)
            {
                _cdSwipeHintTimer -= dt;
                if (_cdSwipeHintCg != null) _cdSwipeHintCg.alpha = Mathf.Clamp01(_cdSwipeHintTimer / 0.8f);
                if (_cdSwipeHintTimer <= 0f) _cdSwipeHintGo.SetActive(false);
            }
            if (_cdKillPopTimer > 0f && _cdKillRoot != null)
            {
                _cdKillPopTimer = Mathf.Max(0f, _cdKillPopTimer - dt);
                float ksPop = 1f + Mathf.Sin((_cdKillPopTimer / 0.18f) * Mathf.PI) * 0.24f;
                _cdKillRoot.localScale = new Vector3(ksPop, ksPop, 1f);
            }
            else if (_cdKillRoot != null)
            {
                _cdKillRoot.localScale = Vector3.one;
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
                    if (_joyCg != null) _joyCg.alpha = Mathf.Lerp(_joyCg.alpha, 0.56f, 0.18f);
                    if (Input.GetKeyUp(KeyCode.W) || Input.GetKeyUp(KeyCode.S) || Input.GetKeyUp(KeyCode.A) || Input.GetKeyUp(KeyCode.D) ||
                        Input.GetKeyUp(KeyCode.UpArrow) || Input.GetKeyUp(KeyCode.DownArrow) || Input.GetKeyUp(KeyCode.LeftArrow) || Input.GetKeyUp(KeyCode.RightArrow))
                    {
                        if (_joyKnobRt != null) _joyKnobRt.anchoredPosition = Vector2.zero;
                        _cityArena.SetJoystickInput(Vector2.zero);
                    }
                }
            }
        }

        void OnHighwayKillCountChanged(int totalKills, int streak)
        {
            if (_cdKillNumTxt != null)
                _cdKillNumTxt.text = totalKills.ToString();
            _cdKillPopTimer = 0.18f;
            if (_cdKillLblTxt != null)
                _cdKillLblTxt.color = streak >= 15 ? (Color)new Color32(255, 118, 68, 255) : (Color)ForestComicUiSkin.AccentGold;
        }

        void RefreshCityDriveHud()
        {
            if (_cityArena == null) return;

            string siteName = _cityArena.CurrentSite != null ? _cityArena.CurrentSite.name : "丧尸城";
            int seg = _cityArena.CurrentSegment;
            string segTag = seg == 3 ? "<color=#FF6E64>第3段·尸王战</color>"
                          : (seg == 2 ? "<color=#FFC84A>第2段·中危</color>"
                                      : "<color=#76F29E>第1段·外环</color>");
            _cdZoneTitleTxt.text = $"{siteName} · {segTag} · {Mathf.RoundToInt(_cityArena.TotalDistanceMeters)}m";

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

            // 单行清爽进度条：优先 Boss 血条 > 撤离岔口抉择 > 当前路段推进倒计时！
            if (_cityArena.IsInExtractGate && _cityArena.ExtractGateProgress01 > 0.01f)
            {
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.color = new Color32(54, 214, 118, 255);
                _cdStatusStripFill.fillAmount = _cityArena.ExtractGateProgress01;
                _cdStatusStripTxt.text = $"★ 安全撤离高速口 · 100% 满载归营!";
            }
            else if (_cityArena.IsBossAlive)
            {
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.color = new Color32(226, 66, 78, 255);
                _cdStatusStripFill.fillAmount = _cityArena.BossHpRatio;
                _cdStatusStripTxt.text = $"首领：{(_cityArena.CurrentSite != null ? _cityArena.CurrentSite.bossName : "区域尸王")}  {Mathf.RoundToInt(_cityArena.BossHpRatio * 100f)}%";
            }
            else if (_cityArena.IsForkActive)
            {
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.color = new Color32(246, 174, 46, 255);
                _cdStatusStripFill.fillAmount = 1f;
                _cdStatusStripTxt.text = "★ 撤离分路口！左滑安全撤离 · 右滑深入加倍";
            }
            else
            {
                _cdStatusStripGo.SetActive(true);
                _cdStatusStripFill.color = seg == 2 ? (Color)new Color32(244, 166, 52, 255) : (Color)new Color32(58, 198, 224, 255);
                _cdStatusStripFill.fillAmount = _cityArena.SegmentProgress01;
                int remainSec = Mathf.Max(0, Mathf.CeilToInt(_cityArena.SegmentDurationSec - _cityArena.SegmentElapsedSec));
                _cdStatusStripTxt.text = seg <= 2
                    ? $"第 {seg}/3 段推进 · 距撤离路口 {remainSec}s"
                    : "第 3/3 段 · 即将迎战区域尸王!";
            }

            if (_cdLootMultTxt != null)
            {
                _cdLootMultTxt.text = $"掉率 ×{_cityArena.LootMultiplier:0.0}";
                if (_cdLootMultBg != null)
                {
                    _cdLootMultBg.color = seg == 3 ? new Color32(154, 44, 52, 244)
                                        : (seg == 2 ? new Color32(156, 98, 28, 244)
                                                    : new Color32(28, 86, 108, 240));
                }
            }

            if (_cdTruckProgRoot != null && _cdTruckProgRoot.gameObject.activeSelf)
                _cdTruckProgRoot.gameObject.SetActive(false);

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

            // 刷新精简高质感 Buff / Debuff 徽章栏（纯图标 + 深色底框 + 扇形倒计时，无压字糊团！）
            _cityArena.Buffs.FillActiveViews(_activeBuffBuf, 5);
            for (int b = 0; b < _cdBuffSlots.Length; b++)
            {
                bool show = b < _activeBuffBuf.Count;
                _cdBuffSlots[b].SetActive(show);
                if (!show) continue;
                var bv = _activeBuffBuf[b];
                _cdBuffBgs[b].sprite = ForestComicUiSkin.BuffSocket;
                _cdBuffBgs[b].color = bv.isDebuff ? new Color32(255, 134, 146, 255) : Color.white;
                _cdBuffIcons[b].sprite = ForestComicUiSkin.GetArt(bv.iconKey, ForestComicUiSkin.GetArt("ico_nitro"));
                if (bv.isTimed)
                {
                    _cdBuffCdMasks[b].fillAmount = 1f - Mathf.Clamp01(bv.remainingSec / Mathf.Max(0.01f, bv.maxSec));
                    _cdBuffTimeTxts[b].text = $"{bv.remainingSec:0.0}s";
                    _cdBuffTimeTxts[b].color = Color.white;
                }
                else
                {
                    _cdBuffCdMasks[b].fillAmount = 0f;
                    _cdBuffTimeTxts[b].text = bv.stacks > 1 ? $"×{bv.stacks}" : (bv.isDebuff ? "警报" : "生效");
                    _cdBuffTimeTxts[b].color = bv.isDebuff ? (Color)new Color32(255, 138, 138, 255) : (Color)ForestComicUiSkin.AccentGold;
                }
            }

            _cdAutoBtnLbl.text = _cityArena.AutoPilot ? "自动:开" : "自动:关";
            _cdAutoBtnLbl.color = Color.white;
            if (_cdAutoBtnImg != null)
                _cdAutoBtnImg.color = _cityArena.AutoPilot ? new Color32(72, 214, 126, 255) : new Color32(56, 162, 184, 248);

            if (_cdZoomBtnLbl != null)
            {
                _cdZoomBtnLbl.text = _cityArena.WideCameraMode ? "广角" : "近景";
                _cdZoomBtnLbl.color = Color.white;
            }
            if (_cdZoomBtnImg != null)
                _cdZoomBtnImg.color = _cityArena.WideCameraMode ? new Color32(76, 192, 214, 252) : new Color32(246, 174, 62, 255);

            RefreshCityMiniRadarAndWorldTags();
        }

        void RefreshCityMiniRadarAndWorldTags()
        {
            if (_cityArena == null) return;

            bool anyModalOpen = (_cityTacMapModal != null && _cityTacMapModal.activeSelf)
                || (_cityStatSheetModal != null && _cityStatSheetModal.activeSelf)
                || (_cityOverclockModal != null && _cityOverclockModal.activeSelf)
                || (_lootSettleModal != null && _lootSettleModal.activeSelf)
                || (_cityAbandonConfirmModal != null && _cityAbandonConfirmModal.activeSelf);

            // 公路推进模式：仅刷新高清投影的【红转蓝策略门 / 岔口大字】与【补给箱标签】，彻底隐藏旧雷达与屏边箭头！
            _cityArena.FillHighwayGateHudViews(_hwGateViewBuf);
            float halfH = (_canvasRt != null && _canvasRt.rect.height > 100f) ? _canvasRt.rect.height * 0.5f : 640f;
            float maxTopY = halfH - (_topSafePad + 148f);

            for (int i = 0; i < _hwGateLabels.Length; i++)
            {
                var slot = _hwGateLabels[i];
                if (slot.rt == null) continue;
                if (anyModalOpen || i >= _hwGateViewBuf.Count)
                {
                    if (slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(false);
                    continue;
                }
                var v = _hwGateViewBuf[i];
                Vector2 cp = WorldToCanvas(v.worldPos);
                if (cp.y > maxTopY || cp.y < -halfH + 60f)
                {
                    if (slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(false);
                    continue;
                }
                if (!slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(true);
                slot.rt.anchoredPosition = cp;
                float s = Mathf.Clamp(v.scale * (v.isFork ? 1.04f : 0.96f), 0.46f, 1.18f) * (1f + v.hitPop01 * 0.20f);
                slot.rt.localScale = new Vector3(s, s, 1f);
                slot.cg.alpha = v.alpha;
                slot.headerTxt.text = v.headerText;
                slot.headerBg.color = new Color(v.accentColor.r * 0.28f, v.accentColor.g * 0.28f, v.accentColor.b * 0.32f, 0.92f);
                slot.valTxt.text = v.mainValueText;
                slot.valTxt.color = v.isFork ? Color.white : (v.isPositive ? Color.white : (Color)new Color32(255, 224, 224, 255));
                slot.subTxt.text = v.subText;
                slot.subTxt.color = v.isFork ? (Color)new Color32(255, 242, 168, 255) : Color.white;
            }

            _cityArena.FillHighwayCrateHudViews(_hwCrateViewBuf);
            for (int i = 0; i < _hwCrateLabels.Length; i++)
            {
                var slot = _hwCrateLabels[i];
                if (slot.rt == null) continue;
                if (anyModalOpen || i >= _hwCrateViewBuf.Count)
                {
                    if (slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(false);
                    continue;
                }
                var v = _hwCrateViewBuf[i];
                Vector2 cp = WorldToCanvas(v.worldPos);
                if (cp.y > maxTopY || cp.y < -halfH + 80f)
                {
                    if (slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(false);
                    continue;
                }
                if (!slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(true);
                slot.rt.anchoredPosition = cp;
                float s = Mathf.Clamp(v.scale * 0.92f, 0.56f, 1.08f) * (1f + v.hitPop01 * 0.16f);
                slot.rt.localScale = new Vector3(s, s, 1f);
                slot.cg.alpha = v.alpha;
                slot.icon.sprite = GetEconResIcon(v.iconRes);
                slot.labelTxt.text = v.label;
                slot.labelTxt.color = v.isRare ? (Color)ForestComicUiSkin.AccentGold : Color.white;
                slot.bg.color = v.isRare ? new Color32(72, 42, 14, 228) : new Color32(18, 28, 46, 218);
            }

            // 隐藏旧版屋顶/空投/屏边箭头
            for (int i = 0; i < _cityPoiWorldTags.Count; i++)
                if (_cityPoiWorldTags[i] != null && _cityPoiWorldTags[i].gameObject.activeSelf)
                    _cityPoiWorldTags[i].gameObject.SetActive(false);
            for (int i = 0; i < _cityPodWorldTags.Count; i++)
                if (_cityPodWorldTags[i] != null && _cityPodWorldTags[i].gameObject.activeSelf)
                    _cityPodWorldTags[i].gameObject.SetActive(false);
            for (int p = 0; p < _cdNavPins.Length; p++)
                if (_cdNavPins[p].rootRt != null && _cdNavPins[p].rootRt.gameObject.activeSelf)
                    _cdNavPins[p].rootRt.gameObject.SetActive(false);
            if (_cdHordeThreatRt != null && _cdHordeThreatRt.gameObject.activeSelf)
                _cdHordeThreatRt.gameObject.SetActive(false);
        }

        void RefreshCityNavWaypoints()
        {
            if (_cityArena == null || _cdNavPins[0].rootRt == null) return;
            // 任意局内大弹窗开启时自动隐藏屏边指示牌，避免箭头从弹窗遮罩外露头干扰视觉！
            bool anyModalOpen = (_cityTacMapModal != null && _cityTacMapModal.activeSelf)
                || (_cityStatSheetModal != null && _cityStatSheetModal.activeSelf)
                || (_cityOverclockModal != null && _cityOverclockModal.activeSelf)
                || (_lootSettleModal != null && _lootSettleModal.activeSelf)
                || (_cityAbandonConfirmModal != null && _cityAbandonConfirmModal.activeSelf);
            if (anyModalOpen)
            {
                for (int p = 0; p < _cdNavPins.Length; p++)
                    if (_cdNavPins[p].rootRt != null) _cdNavPins[p].rootRt.gameObject.SetActive(false);
                if (_cdHordeThreatRt != null) _cdHordeThreatRt.gameObject.SetActive(false);
                return;
            }
            _cityArena.GetOffscreenTacticalTargets(
                out Vector2? nearPoi,
                out bool nearPoiIsVault,
                out Vector2? nearGate,
                out bool gateRec,
                out Vector2? bossPos,
                out Vector2? nearPod,
                out Vector2 threatDirWorld,
                out int offscreenThreatCnt);

            _placedEdgePinBuf.Clear();

            // Pin 0: 主目标（满载/残血/全清指绿撤离门，否则指最近据点或重宝金库）
            Vector2? primaryTarget = gateRec ? nearGate : (nearPoi ?? nearGate);
            bool primaryIsGate = gateRec || (!nearPoi.HasValue && nearGate.HasValue);
            Color32 col0 = primaryIsGate
                ? new Color32(58, 244, 132, 255)
                : (nearPoiIsVault ? new Color32(255, 112, 74, 255) : new Color32(255, 208, 68, 255));
            string lbl0 = primaryIsGate ? "撤离" : (nearPoiIsVault ? "金库" : "据点");
            SetNavPinColor(0, col0);
            UpdateOneCityNavPointer(_cdNavPins[0], primaryTarget, lbl0);

            // Pin 1: 区域首领（存活且在屏外时始终提示方位）
            UpdateOneCityNavPointer(_cdNavPins[1], bossPos, "首领");

            // Pin 2: 战地超频空投舱（场上有未拾取超频舱且在屏外时提示）
            UpdateOneCityNavPointer(_cdNavPins[2], nearPod, "超频");

            // Pin 3: 次要安全撤离门（当货斗 >= 35% 或 耐久 < 50% 且主目标尚未指向撤离门时，让玩家随时知道退路！）
            bool showSecondaryGate = !primaryIsGate && nearGate.HasValue &&
                (_cityArena.CurrentCargo >= Mathf.Max(1, _cityArena.MaxCargo) * 0.35f ||
                 _cityArena.TruckHp < Mathf.Max(1f, _cityArena.MaxTruckHp) * 0.50f ||
                 _cityArena.ClearedPoiCount >= 1);
            UpdateOneCityNavPointer(_cdNavPins[3], showSecondaryGate ? nearGate : null, "撤离");

            // 屏外尸潮来袭红警指示（>= 6 只屏外近邻尸潮逼近时脉动预警！）
            if (_cdHordeThreatRt != null)
            {
                if (offscreenThreatCnt >= 6 && threatDirWorld.sqrMagnitude > 0.04f)
                {
                    Vector2 fakeFar = _cityArena.TruckWorldPos + threatDirWorld.normalized * 12f;
                    Vector2 cp = WorldToCanvas(new Vector3(fakeFar.x, fakeFar.y, 0f));
                    Vector2 edgePos = ProjectAndSeparateEdgePin(cp, out float angDeg);
                    _cdHordeThreatRt.gameObject.SetActive(true);
                    _cdHordeThreatRt.anchoredPosition = edgePos;
                    if (_cdHordeThreatArrowRt != null)
                        _cdHordeThreatArrowRt.localRotation = Quaternion.Euler(0f, 0f, angDeg);
                    if (_cdHordeThreatTxt != null)
                        _cdHordeThreatTxt.text = $"尸潮 {offscreenThreatCnt}";
                    float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 9.5f);
                    if (_cdHordeThreatBgImg != null)
                        _cdHordeThreatBgImg.color = new Color(0.68f * pulse + 0.14f, 0.10f, 0.14f, 0.92f);
                    _cdHordeThreatRt.localScale = new Vector3(0.96f + 0.06f * pulse, 0.96f + 0.06f * pulse, 1f);
                }
                else
                {
                    _cdHordeThreatRt.gameObject.SetActive(false);
                }
            }
        }

        void SetNavPinColor(int idx, Color32 col)
        {
            if (idx < 0 || idx >= _cdNavPins.Length) return;
            if (_cdNavPins[idx].arrowImg != null) _cdNavPins[idx].arrowImg.color = col;
            if (_cdNavPins[idx].txt != null) _cdNavPins[idx].txt.color = col;
        }

        void UpdateOneCityNavPointer(CityEdgeNavPin pin, Vector2? worldTarget, string prefix)
        {
            if (pin.rootRt == null || !worldTarget.HasValue)
            {
                if (pin.rootRt != null) pin.rootRt.gameObject.SetActive(false);
                return;
            }

            float halfW = (_canvasRt != null && _canvasRt.rect.width > 100f) ? _canvasRt.rect.width * 0.5f : 360f;
            float halfH = (_canvasRt != null && _canvasRt.rect.height > 100f) ? _canvasRt.rect.height * 0.5f : 640f;

            Vector2 tgt = worldTarget.Value;
            Vector2 cp = WorldToCanvas(new Vector3(tgt.x, tgt.y, 0f));
            bool onScreen = Mathf.Abs(cp.x) < halfW - 10f
                         && cp.y > -halfH + 110f + _bottomSafePad * 0.4f
                         && cp.y < halfH - _topSafePad - 76f;
            if (onScreen)
            {
                pin.rootRt.gameObject.SetActive(false);
                return;
            }

            Vector2 edgePos = ProjectAndSeparateEdgePin(cp, out float ang);
            pin.rootRt.gameObject.SetActive(true);
            pin.rootRt.anchoredPosition = edgePos;
            pin.arrowRt.localRotation = Quaternion.Euler(0f, 0f, ang);
            int distM = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(_cityArena.TruckWorldPos, tgt)));
            pin.txt.text = $"{prefix} {distM}m";
        }

        Vector2 ProjectAndSeparateEdgePin(Vector2 canvasTargetPos, out float angDeg)
        {
            float halfW = (_canvasRt != null && _canvasRt.rect.width > 100f) ? _canvasRt.rect.width * 0.5f : 360f;
            float halfH = (_canvasRt != null && _canvasRt.rect.height > 100f) ? _canvasRt.rect.height * 0.5f : 640f;

            // 投影到中腰安全边界矩形内（动态适配 16:9 与 19.5:9，100% 避让上方战况卡/雷达与下方摇杆/技能钮！）
            Vector2 dir = canvasTargetPos.sqrMagnitude > 1f ? canvasTargetPos.normalized : Vector2.up;
            float maxX = halfW - 62f;
            float maxYTop = Mathf.Max(220f, halfH - (_capsuleClearPad + 206f));
            float maxYBot = Mathf.Max(215f, halfH - (262f + _bottomSafePad));
            float tx = Mathf.Abs(dir.x) > 0.001f ? maxX / Mathf.Abs(dir.x) : 9999f;
            float ty = dir.y > 0.001f ? maxYTop / dir.y : (dir.y < -0.001f ? maxYBot / -dir.y : 9999f);
            float t = Mathf.Min(tx, ty);
            Vector2 edgePos = dir * t;

            // 与已放置的其它屏边指示牌做轻量级防重叠错位
            bool onVertEdge = tx < ty;
            for (int iter = 0; iter < 3; iter++)
            {
                bool collided = false;
                for (int j = 0; j < _placedEdgePinBuf.Count; j++)
                {
                    Vector2 other = _placedEdgePinBuf[j];
                    if (Mathf.Abs(edgePos.x - other.x) < 92f && Mathf.Abs(edgePos.y - other.y) < 36f)
                    {
                        collided = true;
                        if (onVertEdge)
                            edgePos.y += (edgePos.y >= other.y ? 40f : -40f);
                        else
                            edgePos.x += (edgePos.x >= other.x ? 102f : -102f);
                        edgePos.x = Mathf.Clamp(edgePos.x, -maxX, maxX);
                        edgePos.y = Mathf.Clamp(edgePos.y, -maxYBot, maxYTop);
                    }
                }
                if (!collided) break;
            }
            _placedEdgePinBuf.Add(edgePos);
            angDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            return edgePos;
        }

        void ShowCityLootSettlement()
        {
            if (_cityAbandonConfirmModal != null) _cityAbandonConfirmModal.SetActive(false);
            if (_cityTacMapModal != null) _cityTacMapModal.SetActive(false);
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
            if (_lsAdReviveBtnGo != null)
                _lsAdReviveBtnGo.SetActive(wrecked && !_cityArena.UsedHighwayReviveThisRun);

            _lootSettleModal.transform.SetAsLastSibling();
            _lootSettleModal.SetActive(true);
        }
    }
}
