using System;
using System.Collections.Generic;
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
        public float MaxRadius = 60f;
        public Vector2 DefaultBasePos = new Vector2(-168f, -365f);
        public Action<Vector2> OnDirectionChanged;

        int _activePointerId = -999;
        Vector2 _originCanvasPos;

        public bool IsTouchDragging => _activePointerId != -999;

        Camera EventCam => (OwnerCanvas != null && OwnerCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? OwnerCanvas.worldCamera
            : null;

        public void ResetJoystick()
        {
            _activePointerId = -999;
            if (JoyBaseRt != null) JoyBaseRt.anchoredPosition = DefaultBasePos;
            if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = Vector2.zero;
            OnDirectionChanged?.Invoke(Vector2.zero);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -999) return;
            _activePointerId = eventData.pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRt, eventData.position, EventCam, out Vector2 lp))
            {
                lp.x = Mathf.Clamp(lp.x, -260f, 140f);
                lp.y = Mathf.Clamp(lp.y, -520f, 160f);
                _originCanvasPos = lp;
                if (JoyBaseRt != null) JoyBaseRt.anchoredPosition = lp;
                if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = Vector2.zero;
                OnDirectionChanged?.Invoke(Vector2.zero);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRt, eventData.position, EventCam, out Vector2 lp))
            {
                Vector2 delta = lp - _originCanvasPos;
                Vector2 clamped = Vector2.ClampMagnitude(delta, MaxRadius);
                if (JoyKnobRt != null) JoyKnobRt.anchoredPosition = clamped;
                OnDirectionChanged?.Invoke(clamped / Mathf.Max(1f, MaxRadius));
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            ResetJoystick();
        }
    }

    public sealed partial class ForestSurvivalHud
    {
        // --- 5大递进城区选择弹窗字段 ---
        Text _csTopPowerSummaryTxt;
        readonly Image[] _csZoneCards = new Image[5];
        readonly Text[] _csZoneReqTxts = new Text[5];
        readonly Button[] _csSiteBtns = new Button[5];
        readonly Text[] _csSiteBtnLbls = new Text[5];

        // --- 3页签【战车改装 · 车长阿澈 · 英雄副驾】总车间弹窗字段 ---
        int _wgActiveTab;
        readonly GameObject[] _wgTabPages = new GameObject[3];
        readonly Image[] _wgTabBtnImgs = new Image[3];
        readonly Text[] _wgTabBtnTxts = new Text[3];
        Text _wgTopResourceTxt;

        // Tab 0: 战车改装
        Image _wgTruckPreviewImg;
        Image _wgTruckTurretMiniImg, _wgTruckSideMiniImg;
        Text _wgTruckStatsTxt;
        readonly Text[] _wgChassisTitleTxts = new Text[4];
        readonly Text[] _wgChassisDescTxts = new Text[4];
        readonly Text[] _wgChassisCostTxts = new Text[4];
        readonly Image[] _wgChassisBtnImgs = new Image[4];
        readonly Text[] _wgChassisBtnLbls = new Text[4];

        readonly Text[] _wgWeaponTitleTxts = new Text[6];
        readonly Text[] _wgWeaponCostTxts = new Text[6];
        readonly Image[] _wgWeaponBtnImgs = new Image[6];
        readonly Text[] _wgWeaponBtnLbls = new Text[6];

        // Tab 1: 车长阿澈 (全身像 + 3主动绝技切换 + 3天赋树 + 6特战装备)
        Text _wgLeaderSummaryTxt;
        readonly Image[] _wgSkillPickCards = new Image[3];
        readonly Text[] _wgSkillPickTagTxts = new Text[3];
        readonly Text[] _wgTalentTitleTxts = new Text[3];
        readonly Text[] _wgTalentDescTxts = new Text[3];
        readonly Image[] _wgTalentBtnImgs = new Image[3];
        readonly Text[] _wgTalentBtnLbls = new Text[3];
        readonly Image[] _wgLdrGearTiles = new Image[6];
        readonly Text[] _wgLdrGearNameTxts = new Text[6];
        readonly Text[] _wgLdrGearStatTxts = new Text[6];
        readonly Text[] _wgLdrGearCostTxts = new Text[6];
        readonly Image[] _wgLdrGearBtnImgs = new Image[6];
        readonly Text[] _wgLdrGearBtnLbls = new Text[6];

        // Tab 2: 英雄副驾 (三大阵营说明 + 9英雄动态折算卡片)
        Text _wgCoDriverActiveBannerTxt;
        readonly GameObject[] _wgCoHeroRows = new GameObject[9];
        readonly Image[] _wgCoHeroPortraits = new Image[9];
        readonly Image[] _wgCoHeroFactionIcons = new Image[9];
        readonly Text[] _wgCoHeroNameTxts = new Text[9];
        readonly Text[] _wgCoHeroBonusTxts = new Text[9];
        readonly Image[] _wgCoHeroBtnImgs = new Image[9];
        readonly Text[] _wgCoHeroBtnLbls = new Text[9];

        // --- 进城搜打撤双触控 HUD 与街区雷达字段 ---
        CityTouchJoystickZone _cityTouchZone;
        RectTransform _joyBaseRt, _joyKnobRt;
        Text _cdZoneTitleTxt, _cdCargoTxt, _cdArmorTxt, _cdLootSummaryTxt, _cdAutoBtnLbl;
        Image _cdCargoFill, _cdArmorFill, _cdBossFill;
        GameObject _cdBossBox;
        Text _cdBossNameLbl;

        GameObject _cdScavengeBarBox;
        Image _cdScavengeBarFill;
        Text _cdScavengeBarTitleTxt, _cdScavengeBarSubTxt;

        Button _cdNitroBtn, _cdLeaderSkillBtn;
        Image _cdNitroRing, _cdLeaderSkillRing, _cdLeaderSkillIco;
        Text _cdNitroLbl, _cdLeaderSkillLbl;

        // 右上角微缩街区雷达点池
        RectTransform _cdRadarBoxRt;
        RectTransform _cdRadarPlayerDot;
        readonly List<Image> _cdRadarBlipPool = new List<Image>(24);
        readonly List<ForestCityScavengeArena.RadarBlip> _radarBlipBuf = new List<ForestCityScavengeArena.RadarBlip>(24);

        // 世界空间搜刮据点悬浮头顶标签池
        readonly List<RectTransform> _cityPoiWorldTags = new List<RectTransform>(8);
        readonly List<Text> _cityPoiWorldTagTxts = new List<Text>(8);
        readonly List<Image> _cityPoiWorldTagFills = new List<Image>(8);

        // 结算弹窗字段
        Text _lsHeadlineTxt, _lsSubHintTxt;
        readonly GameObject[] _lsCards = new GameObject[6];
        readonly Image[] _lsCardIcons = new Image[6];
        readonly Text[] _lsCardTxts = new Text[6];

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
            _wgTruckStatsTxt.supportRichText = true;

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

            Image ldrFb = ForestUiWidgets.MakeIcon("FullBodyLeader", heroBox.transform,
                ForestComicUiSkin.GetArt("fullbody_leader", ForestComicUiSkin.GetArt("bust_leader")),
                new Vector2(-214f, -4f), new Vector2(146f, 208f));
            ldrFb.preserveAspect = true;

            _wgLeaderSummaryTxt = ForestUiWidgets.MakeText("LeaderSummary", heroBox.transform, "", 15, Color.white, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(174f, -12f), new Vector2(-190f, 62f));
            _wgLeaderSummaryTxt.lineSpacing = 1.22f;
            _wgLeaderSummaryTxt.supportRichText = true;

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

            // 下部滚动区：3系车长天赋树 + 6部位工坊特战装备 (总高 3*88 + 6*92 + 40 = 856)
            RectTransform scrollContent = MakeVerticalScrollArea("LeaderProgScroll", page,
                new Vector2(0f, -118f), new Vector2(608f, 546f), 870f);

            string[] tIcons = { "ico_skill_thermobaric", "orb_tesla_storm", "orb_mega_magnet" };
            for (int b = 0; b < 3; b++)
            {
                int br = b;
                float y = -8f - b * 88f;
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
                float y = -282f - g * 94f;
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

        void BuildGarageTab2_CoDriver(Transform sheetParent)
        {
            RectTransform page = ForestUiWidgets.Stretch("Tab2_CoDriver", sheetParent);
            _wgTabPages[2] = page.gameObject;

            Image topBanner = ForestUiWidgets.MakeSlicedImage("FactionRuleCard", page, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(604f, 152f), false);

            _wgCoDriverActiveBannerTxt = ForestUiWidgets.MakeText("RuleTxt", topBanner.transform, "", 14, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -16f));
            _wgCoDriverActiveBannerTxt.lineSpacing = 1.26f;
            _wgCoDriverActiveBannerTxt.supportRichText = true;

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
                _wgCoHeroBonusTxts[i].supportRichText = true;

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
            if (wIdx < 3)
            {
                TruckTurretType t = (TruckTurretType)wIdx;
                bool alreadyEquipped = _sim.TruckTurretLvs[wIdx] > 0 && _sim.EquippedTurret == t;
                _sim.TryUpgradeOrEquipTurret(t, upgradeOnly: alreadyEquipped, out msg);
            }
            else if (wIdx < 5)
            {
                TruckSideWeaponType sw = wIdx == 3 ? TruckSideWeaponType.Buzzsaw : TruckSideWeaponType.Flamethrower;
                bool alreadyEquipped = _sim.TruckSideWeaponLvs[(int)sw] > 0 && _sim.EquippedSideWeapon == sw;
                _sim.TryUpgradeOrEquipSideWeapon(sw, upgradeOnly: alreadyEquipped, out msg);
            }
            else
            {
                _sim.TryUpgradeRearMine(out msg);
            }
            if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
            RefreshWarGarageModal();
        }

        void OnPickCoDriverHeroClicked(int hIdx)
        {
            if (hIdx < 0 || hIdx >= _sim.Heroes.Count) return;
            HeroSpec h = _sim.Heroes[hIdx];
            if (!h.unlocked)
            {
                SpawnScreenCenterBanner($"尚未招募【{h.name}】，可前往短波电台招募");
                return;
            }
            _sim.CoDriverHeroId = h.id;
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
                _wgLeaderSummaryTxt.text =
                    $"<color=#FFD966><b>车长·阿澈 (Lv.{_sim.CampLevel})</b></color>   毒雾抗性：<color=#7AE582><b>{_sim.LeaderHazardResistPct}%</b></color>\n" +
                    $"当前绝技：<b>{ForestSurvivalSim.GetLeaderSkillName(curSk)}</b>（{ForestSurvivalSim.GetLeaderSkillShortDesc(curSk)}）";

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

            // 2. 搜打撤双触控驾驶 HUD（严格适配顶部刘海 _topSafePad 与右上微信胶囊避让！）
            _cityDriveHud = ForestUiWidgets.Stretch("CityJoystickDriveHud", _canvasRt).gameObject;

            // 先创建底层世界据点悬浮标签层（不拦截触控）
            RectTransform poiLabelLayer = ForestUiWidgets.Stretch("CityPoiWorldLabels", _cityDriveHud.transform);
            for (int i = 0; i < 8; i++)
            {
                Image tagBg = ForestUiWidgets.MakeSlicedImage("PoiTag_" + i, poiLabelLayer, ForestComicUiSkin.DarkPill, new Color(1f, 1f, 1f, 0.92f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(168f, 34f), false);
                RectTransform pFillRt = ForestUiWidgets.MakeRect("Fill", tagBg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(-8f, 6f));
                Image pFill = pFillRt.gameObject.AddComponent<Image>();
                pFill.sprite = ForestComicUiSkin.BtnOrange;
                pFill.type = Image.Type.Filled;
                pFill.fillMethod = Image.FillMethod.Horizontal;
                pFill.raycastTarget = false;

                Text pTxt = ForestUiWidgets.MakeText("Txt", tagBg.transform, "", 13, Color.white, TextAnchor.UpperCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(-8f, -6f));
                pTxt.raycastTarget = false;

                tagBg.gameObject.SetActive(false);
                _cityPoiWorldTags.Add(tagBg.rectTransform);
                _cityPoiWorldTagTxts.Add(pTxt);
                _cityPoiWorldTagFills.Add(pFill);
            }

            // 创建独立触控虚拟摇杆响应区（置于技能按钮下方，左/下半屏任意位置落指即唤出摇杆！）
            RectTransform touchZoneRt = ForestUiWidgets.MakeRect("JoystickTouchArea", _cityDriveHud.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.82f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            var touchCatcherImg = touchZoneRt.gameObject.AddComponent<Image>();
            touchCatcherImg.color = new Color(0f, 0f, 0f, 0f);
            touchCatcherImg.raycastTarget = true;

            Image joyBase = ForestUiWidgets.MakeIcon("JoystickBase", _cityDriveHud.transform, ForestComicUiSkin.JoystickRing, new Vector2(-168f, -365f), new Vector2(154f, 154f));
            joyBase.raycastTarget = false;
            _joyBaseRt = joyBase.rectTransform;
            Image joyKnob = ForestUiWidgets.MakeIcon("JoystickKnob", _joyBaseRt, ForestComicUiSkin.JoystickThumb, Vector2.zero, new Vector2(68f, 68f));
            joyKnob.raycastTarget = false;
            _joyKnobRt = joyKnob.rectTransform;

            _cityTouchZone = touchZoneRt.gameObject.AddComponent<CityTouchJoystickZone>();
            _cityTouchZone.OwnerCanvas = _canvas;
            _cityTouchZone.CanvasRt = _canvasRt;
            _cityTouchZone.JoyBaseRt = _joyBaseRt;
            _cityTouchZone.JoyKnobRt = _joyKnobRt;
            _cityTouchZone.OnDirectionChanged = dir => _cityArena?.SetJoystickInput(dir);

            float topY = -14f - _topSafePad;

            // 左上紧凑状态组（右沿 x <= 386，100% 避开右上角微信小游戏胶囊！）
            Image zonePill = ForestUiWidgets.MakeSlicedImage("ZoneTitlePill", _cityDriveHud.transform, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY), new Vector2(368f, 32f), false);
            _cdZoneTitleTxt = ForestUiWidgets.MakeText("ZoneTxt", zonePill.transform, "盘山公路加油站 · 警戒★", 15, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 0f));

            Image armorBg = ForestUiWidgets.MakeSlicedImage("ArmorBarBg", _cityDriveHud.transform, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 38f), new Vector2(368f, 30f), false);
            RectTransform af = ForestUiWidgets.MakeRect("ArmorFill", armorBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
            _cdArmorFill = af.gameObject.AddComponent<Image>();
            _cdArmorFill.sprite = ForestComicUiSkin.BtnGreen;
            _cdArmorFill.type = Image.Type.Filled;
            _cdArmorFill.fillMethod = Image.FillMethod.Horizontal;
            _cdArmorTxt = ForestUiWidgets.MakeText("ArmorNum", armorBg.transform, "战车装甲  400 / 400", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            Image cargoBg = ForestUiWidgets.MakeSlicedImage("CargoBarBg", _cityDriveHud.transform, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 74f), new Vector2(368f, 28f), false);
            RectTransform cf = ForestUiWidgets.MakeRect("CargoFill", cargoBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
            _cdCargoFill = cf.gameObject.AddComponent<Image>();
            _cdCargoFill.sprite = ForestComicUiSkin.BtnOrange;
            _cdCargoFill.type = Image.Type.Filled;
            _cdCargoFill.fillMethod = Image.FillMethod.Horizontal;
            _cdCargoTxt = ForestUiWidgets.MakeText("CargoNum", cargoBg.transform, "车斗载重  0 / 95", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            Image sumPill = ForestUiWidgets.MakeSlicedImage("LootSumPill", _cityDriveHud.transform, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, topY - 108f), new Vector2(536f, 28f), false);
            _cdLootSummaryTxt = ForestUiWidgets.MakeText("LootSum", sumPill.transform, "", 13, new Color32(228, 240, 255, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-18f, 0f));

            // 右上角微缩街区雷达（置于 y = topY - 82f，完全避开顶部微信胶囊！）
            Image radarFrame = ForestUiWidgets.MakeSlicedImage("CityMiniRadar", _cityDriveHud.transform, ForestComicUiSkin.WwHeaderShell, new Color(1f, 1f, 1f, 0.92f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, topY - 82f), new Vector2(138f, 138f), false);
            _cdRadarBoxRt = radarFrame.rectTransform;
            ForestUiWidgets.MakeText("RadarHint", radarFrame.transform, "绿:撤离 黄:店 青:球", 11, ForestComicUiSkin.InkHeaderLight, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(0f, 16f));

            for (int b = 0; b < 22; b++)
            {
                RectTransform dotRt = ForestUiWidgets.MakeRect("Blip_" + b, _cdRadarBoxRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f));
                Image dImg = dotRt.gameObject.AddComponent<Image>();
                dImg.raycastTarget = false;
                dotRt.gameObject.SetActive(false);
                _cdRadarBlipPool.Add(dImg);
            }
            _cdRadarPlayerDot = ForestUiWidgets.MakeRect("PlayerDot", _cdRadarBoxRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f));
            var pDotImg = _cdRadarPlayerDot.gameObject.AddComponent<Image>();
            pDotImg.color = new Color32(255, 255, 255, 255);
            pDotImg.raycastTarget = false;

            // 中上方动态【驻点搜刮 3段锁进度条 / 绿色撤离读条】卡片
            Image scavCard = ForestUiWidgets.MakeSlicedImage("ActiveScavengeCard", _cityDriveHud.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-58f, topY - 144f), new Vector2(448f, 76f), false);
            _cdScavengeBarTitleTxt = ForestUiWidgets.MakeText("Title", scavCard.transform, "正在搜刮【生鲜超市】", 16, ForestComicUiSkin.AccentGold, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 22f));
            Image scavTrack = ForestUiWidgets.MakeSlicedImage("Track", scavCard.transform, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(416f, 24f), false);
            RectTransform sfRt = ForestUiWidgets.MakeRect("Fill", scavTrack.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
            _cdScavengeBarFill = sfRt.gameObject.AddComponent<Image>();
            _cdScavengeBarFill.sprite = ForestComicUiSkin.BtnOrange;
            _cdScavengeBarFill.type = Image.Type.Filled;
            _cdScavengeBarFill.fillMethod = Image.FillMethod.Horizontal;
            _cdScavengeBarSubTxt = ForestUiWidgets.MakeText("Sub", scavCard.transform, "每满 33%/66% 自动锁进度入袋！出圈吃技能球 2.5s 内不掉进度", 12, Color.white, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(-12f, 18f));
            _cdScavengeBarBox = scavCard.gameObject;
            _cdScavengeBarBox.SetActive(false);

            // 首领血条
            Image cBossBg = ForestUiWidgets.MakeSlicedImage("CityBossBar", _cityDriveHud.transform, ForestComicUiSkin.DarkPill, new Color(1f, 0.85f, 0.85f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-58f, topY - 226f), new Vector2(420f, 26f), false);
            RectTransform cbf = ForestUiWidgets.MakeRect("Fill", cBossBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
            _cdBossFill = cbf.gameObject.AddComponent<Image>();
            _cdBossFill.sprite = ForestComicUiSkin.BtnRed;
            _cdBossFill.type = Image.Type.Filled;
            _cdBossFill.fillMethod = Image.FillMethod.Horizontal;
            _cdBossNameLbl = ForestUiWidgets.MakeText("Lbl", cBossBg.transform, "区域尸王", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _cdBossBox = cBossBg.gameObject;

            // 右下双主动按键（置于触控层之上，独立点击零冲突！）
            _cdNitroBtn = CreateCircleActionBtn("BtnNitroRam", _cityDriveHud.transform, new Vector2(248f, -365f), 114f, out Image nitroIco, out _cdNitroLbl);
            _cdNitroRing = _cdNitroBtn.GetComponent<Image>();
            nitroIco.sprite = ForestComicUiSkin.GetArt("ico_nitro", ForestComicUiSkin.GetArt("ico_wheel_go"));
            _cdNitroLbl.text = "氮气冲撞";
            _cdNitroBtn.onClick.AddListener(() => _cityArena.TriggerNitroBoost());

            _cdLeaderSkillBtn = CreateCircleActionBtn("BtnLeaderSkill", _cityDriveHud.transform, new Vector2(118f, -438f), 106f, out _cdLeaderSkillIco, out _cdLeaderSkillLbl);
            _cdLeaderSkillRing = _cdLeaderSkillBtn.GetComponent<Image>();
            _cdLeaderSkillIco.sprite = ForestComicUiSkin.GetArt("ico_skill_thermobaric");
            _cdLeaderSkillLbl.text = "温压集束雷";
            _cdLeaderSkillBtn.onClick.AddListener(() => _cityArena.TriggerLeaderActiveSkill());

            ForestUiWidgets.MakeRedBackButton(_cityDriveHud.transform, () => _cityArena.TriggerManualSettlement(), new Vector2(22f, 22f));
            ForestUiWidgets.MakeJellyButton("BtnAutoDrive", _cityDriveHud.transform, ForestComicUiSkin.BtnBlue, "自动搜撤", 19,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 24f), new Vector2(142f, 62f),
                () => { _cityArena.AutoPilot = !_cityArena.AutoPilot; }, out _cdAutoBtnLbl);

            _cityDriveHud.SetActive(false);

            // 3. 结算面板（区分 100% 完美撤离 vs 紧急弃车折损）
            _lootSettleModal = MakeModalMask("LootSettleModal", 0.90f, () =>
            {
                _lootSettleModal.SetActive(false);
                _cityDriveHud.SetActive(false);
                _mainHudLayer.SetActive(true);
                _worldTrackLayer.SetActive(true);
                _cityArena.FinishAndReturnCamp();
            });
            _lootSettleModal.GetComponent<Image>().color = new Color32(18, 24, 52, 236);
            _lsSunburst = ForestUiWidgets.MakeIcon("Sunburst", _lootSettleModal.transform, ForestComicUiSkin.Sunburst, new Vector2(0f, 60f), new Vector2(660f, 660f));
            Image congratsBanner = ForestUiWidgets.MakeIcon("CongratsBanner", _lootSettleModal.transform, ForestComicUiSkin.GetUiArt("ww_banner_congrats"),
                new Vector2(0f, 340f), new Vector2(420f, 140f));
            if (!HasRawForestArtAsset("ww_banner_congrats"))
            {
                ForestUiWidgets.MakeText("CongratsTitle", congratsBanner.transform, "搜刮结算", 42, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero);
            }

            _lsHeadlineTxt = ForestUiWidgets.MakeText("Headline", _lootSettleModal.transform, "完美撤离 · 100% 满载入库", 24, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(600f, 40f));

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

            _lsSubHintTxt = ForestUiWidgets.MakeText("Hint", _lootSettleModal.transform, "点击空白区域满载回营", 20, ForestComicUiSkin.InkHeaderLight, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 160f), new Vector2(0f, 36f));
            _lootSettleModal.SetActive(false);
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

            CloseAllModals();
            _mainHudLayer.SetActive(false);
            _worldTrackLayer.SetActive(false);
            _cityDriveHud.SetActive(true);
            _cityTouchZone?.ResetJoystick();

            // 同步本局车长主动绝技图标与名称
            _cdLeaderSkillIco.sprite = ForestComicUiSkin.GetArt(ForestSurvivalSim.GetLeaderSkillIconKey(_sim.SelectedLeaderSkill));
            _cdLeaderSkillLbl.text = ForestSurvivalSim.GetLeaderSkillName(_sim.SelectedLeaderSkill);

            _cityArena.StartRun(s);
        }

        void TickCityJoystickInput()
        {
            if (_cityArena == null || _cityArena.IsSettling)
            {
                _cityArena?.SetJoystickInput(Vector2.zero);
                return;
            }

            // 桌面端 WASD / 方向键平滑兼容（触屏拖拽由 CityTouchJoystickZone 按 pointerId 独立驱动！）
            if (_cityTouchZone == null || !_cityTouchZone.IsTouchDragging)
            {
                float kx = Input.GetAxisRaw("Horizontal");
                float ky = Input.GetAxisRaw("Vertical");
                if (Mathf.Abs(kx) > 0.01f || Mathf.Abs(ky) > 0.01f)
                {
                    Vector2 kd = Vector2.ClampMagnitude(new Vector2(kx, ky), 1f);
                    if (_joyKnobRt != null) _joyKnobRt.anchoredPosition = kd * 52f;
                    _cityArena.SetJoystickInput(kd);
                }
                else if (Input.GetKeyUp(KeyCode.W) || Input.GetKeyUp(KeyCode.S) || Input.GetKeyUp(KeyCode.A) || Input.GetKeyUp(KeyCode.D) ||
                         Input.GetKeyUp(KeyCode.UpArrow) || Input.GetKeyUp(KeyCode.DownArrow) || Input.GetKeyUp(KeyCode.LeftArrow) || Input.GetKeyUp(KeyCode.RightArrow))
                {
                    if (_joyKnobRt != null) _joyKnobRt.anchoredPosition = Vector2.zero;
                    _cityArena.SetJoystickInput(Vector2.zero);
                }
            }
        }

        void RefreshCityDriveHud()
        {
            if (_cityArena == null) return;

            string heatStars = new string('★', Mathf.Clamp(_cityArena.HeatLevel, 1, 5));
            string siteName = _cityArena.CurrentSite != null ? _cityArena.CurrentSite.name : "丧尸城";
            _cdZoneTitleTxt.text = $"{siteName} · 警戒{heatStars} ({_cityArena.ClearedPoiCount}/{_cityArena.TotalPoiCount}点)";

            _cdCargoFill.fillAmount = _cityArena.MaxCargo > 0 ? _cityArena.CurrentCargo / (float)_cityArena.MaxCargo : 0f;
            _cdCargoTxt.text = $"车斗载重  {_cityArena.CurrentCargo} / {_cityArena.MaxCargo}";

            float hpMax = Mathf.Max(1f, _cityArena.MaxTruckHp);
            float hpRatio = Mathf.Clamp01(_cityArena.TruckHp / hpMax);
            _cdArmorFill.fillAmount = hpRatio;
            _cdArmorFill.sprite = hpRatio > 0.32f ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnRed;

            if (!string.IsNullOrEmpty(_cityArena.ActiveOrbBannerText))
                _cdArmorTxt.text = $"{_cityArena.ActiveOrbBannerText}  {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";
            else if (_cityArena.NitroActiveTimer > 0f)
                _cdArmorTxt.text = $"★ 氮气霸体冲撞  {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";
            else if (_cityArena.InToxicHazardNow && _sim.LeaderHazardResistPct < 100)
                _cdArmorTxt.text = $"☠ 尸毒腐蚀中(抗{_sim.LeaderHazardResistPct}%)  {Mathf.CeilToInt(_cityArena.TruckHp)}/{Mathf.CeilToInt(hpMax)}";
            else
                _cdArmorTxt.text = $"战车装甲  {Mathf.CeilToInt(_cityArena.TruckHp)} / {Mathf.CeilToInt(hpMax)}";

            // 驻点搜刮进度卡片 / 绿色撤离高速口读条
            if (_cityArena.IsInExtractGate && _cityArena.ExtractGateProgress01 > 0.01f)
            {
                _cdScavengeBarBox.SetActive(true);
                _cdScavengeBarTitleTxt.text = $"★ 正在驶出安全撤离高速口... {Mathf.RoundToInt(_cityArena.ExtractGateProgress01 * 100f)}%";
                _cdScavengeBarFill.sprite = ForestComicUiSkin.BtnGreen;
                _cdScavengeBarFill.fillAmount = _cityArena.ExtractGateProgress01;
                _cdScavengeBarSubTxt.text = "保持在绿圈内即可 100% 完好带走全部战利品与蓝图芯片！";
            }
            else if (_cityArena.ActivePoi != null)
            {
                var p = _cityArena.ActivePoi;
                _cdScavengeBarBox.SetActive(true);
                string stageStr = p.stages > 1 ? $" ({p.grantedStages}/{p.stages}段已锁)" : "";
                _cdScavengeBarTitleTxt.text = $"正在搜刮【{p.title}】 {Mathf.RoundToInt(p.progress01 * 100f)}%{stageStr}";
                _cdScavengeBarFill.sprite = p.tier == 2 ? ForestComicUiSkin.BtnRed : ForestComicUiSkin.BtnOrange;
                _cdScavengeBarFill.fillAmount = p.progress01;
                _cdScavengeBarSubTxt.text = hpRatio < 0.28f
                    ? "⚠ 装甲告警！请抉择：开修车/氮气硬抢尾箱，或立刻加速弃点冲向南北绿门撤离！"
                    : "尸潮扑圈中！可短暂冲出圈外吃【宫爆技能球】反手清屏再回圈拿满 100% 尾箱！";
            }
            else
            {
                _cdScavengeBarBox.SetActive(false);
            }

            // 首领血条
            if (_cdBossBox != null)
            {
                bool showBoss = _cityArena.IsBossAlive && !_cdScavengeBarBox.activeSelf;
                _cdBossBox.SetActive(showBoss);
                if (showBoss)
                {
                    _cdBossFill.fillAmount = _cityArena.BossHpRatio;
                    _cdBossNameLbl.text = $"{(_cityArena.CurrentSite != null ? _cityArena.CurrentSite.bossName : "区域尸王")} · 镇守中心重宝金库";
                }
            }

            // 右下双主动技能按钮状态
            if (_cityArena.NitroActiveTimer > 0.05f)
            {
                _cdNitroLbl.text = "冲撞中!";
                _cdNitroRing.color = new Color(1f, 0.85f, 0.42f, 1f);
            }
            else if (_cityArena.NitroCooldown > 0.05f)
            {
                _cdNitroLbl.text = $"冷却 {Mathf.CeilToInt(_cityArena.NitroCooldown)}s";
                _cdNitroRing.color = new Color(0.6f, 0.6f, 0.6f, 0.85f);
            }
            else
            {
                _cdNitroLbl.text = "氮气冲撞";
                _cdNitroRing.color = Color.white;
            }

            if (_cityArena.LeaderSkillCooldown > 0.05f)
            {
                _cdLeaderSkillLbl.text = $"冷却 {Mathf.CeilToInt(_cityArena.LeaderSkillCooldown)}s";
                _cdLeaderSkillRing.color = new Color(0.6f, 0.6f, 0.6f, 0.85f);
            }
            else
            {
                _cdLeaderSkillLbl.text = ForestSurvivalSim.GetLeaderSkillName(_sim.SelectedLeaderSkill);
                _cdLeaderSkillRing.color = Color.white;
            }

            _cdAutoBtnLbl.text = _cityArena.AutoPilot ? "自动中:开" : "自动搜撤";

            if (_cityArena.SessionGains.Count > 0)
            {
                var parts = new List<string>();
                int shown = 0;
                foreach (var kv in _cityArena.SessionGains)
                {
                    if (shown < 4) parts.Add($"{ForestSurvivalSim.ResName(kv.Key)}+{kv.Value}");
                    shown++;
                }
                string extra = shown > 4 ? $" (+{shown - 4}项)" : "";
                _cdLootSummaryTxt.text = "已装车：" + string.Join("  ", parts) + extra;
            }
            else
            {
                _cdLootSummaryTxt.text = "驶入店铺黄圈读条搬货！拾取街头【发光技能球】清屏割草，装满后冲向南北绿门撤离！";
            }

            RefreshCityMiniRadarAndWorldTags();
        }

        void RefreshCityMiniRadarAndWorldTags()
        {
            // 1. 刷新右上角迷你雷达
            float halfBox = 54f;
            Vector2 pNorm = Vector2.ClampMagnitude(_cityArena.TruckWorldPos / ForestCityScavengeArena.HalfBound, 0.96f);
            _cdRadarPlayerDot.anchoredPosition = pNorm * halfBox;

            _cityArena.FillRadarBlips(_radarBlipBuf);
            for (int i = 0; i < _cdRadarBlipPool.Count; i++)
            {
                bool show = i < _radarBlipBuf.Count;
                _cdRadarBlipPool[i].gameObject.SetActive(show);
                if (!show) continue;
                var b = _radarBlipBuf[i];
                _cdRadarBlipPool[i].rectTransform.anchoredPosition = b.normPos * halfBox;
                switch (b.kind)
                {
                    case 0: _cdRadarBlipPool[i].color = new Color32(255, 206, 68, 255); break;  // 黄:商店
                    case 1: _cdRadarBlipPool[i].color = new Color32(255, 86, 64, 255); break;   // 红橙:重宝金库
                    case 2: _cdRadarBlipPool[i].color = new Color32(46, 242, 118, 255); break;  // 绿:安全撤离门
                    case 3: _cdRadarBlipPool[i].color = new Color32(72, 226, 255, 255); break;  // 青:宫爆技能球
                    default: _cdRadarBlipPool[i].color = new Color32(218, 92, 255, 255); break; // 紫:区域首领
                }
            }

            // 2. 刷新视野内搜刮据点悬浮头顶进度牌
            var pois = _cityArena.Pois;
            for (int i = 0; i < _cityPoiWorldTags.Count; i++)
            {
                if (i >= pois.Count)
                {
                    _cityPoiWorldTags[i].gameObject.SetActive(false);
                    continue;
                }
                var p = pois[i];
                Vector2 cp = WorldToCanvas(new Vector3(p.pos.x, p.pos.y + 2.85f, 0f));
                bool onScreen = Mathf.Abs(cp.x) < 350f && cp.y > -520f && cp.y < 430f;
                _cityPoiWorldTags[i].gameObject.SetActive(onScreen);
                if (!onScreen) continue;

                _cityPoiWorldTags[i].anchoredPosition = cp;
                if (p.completed)
                {
                    _cityPoiWorldTagTxts[i].text = $"✓ {p.title} (已搜空)";
                    _cityPoiWorldTagFills[i].fillAmount = 1f;
                    _cityPoiWorldTagFills[i].sprite = ForestComicUiSkin.BtnGrey;
                }
                else
                {
                    string rewardTag = p.tier == 2 ? "★手稿·芯片" : ForestSurvivalSim.ResName(p.mainRes);
                    _cityPoiWorldTagTxts[i].text = $"{p.title} · {rewardTag}";
                    _cityPoiWorldTagFills[i].fillAmount = p.progress01;
                    _cityPoiWorldTagFills[i].sprite = p.tier == 2 ? ForestComicUiSkin.BtnRed : ForestComicUiSkin.BtnOrange;
                }
            }
        }

        void ShowCityLootSettlement()
        {
            _lsHeadlineTxt.text = _cityArena.SettlementHeadline;
            _lsHeadlineTxt.color = _cityArena.LastExtractSuccess
                ? (Color)ForestComicUiSkin.AccentGold
                : new Color32(255, 132, 98, 255);
            _lsSubHintTxt.text = _cityArena.LastExtractSuccess
                ? "成功撤离！已解锁下一高危城区，点击空白处满载回营"
                : "提示：前往改装车间强化装甲/防化服或携带【纳米修车扳手】可稳抢尾箱安全撤离！";

            var pairs = new List<KeyValuePair<SurvRes, int>>(_cityArena.SessionGains);
            pairs.Sort((a, b) =>
            {
                int pa = a.Key == SurvRes.MutantChip ? 3000 : (a.Key == SurvRes.HeroMedal ? 2000 : (a.Key == SurvRes.Blueprint ? 1500 : a.Value));
                int pb = b.Key == SurvRes.MutantChip ? 3000 : (b.Key == SurvRes.HeroMedal ? 2000 : (b.Key == SurvRes.Blueprint ? 1500 : b.Value));
                return pb.CompareTo(pa);
            });
            for (int i = 0; i < _lsCards.Length; i++)
            {
                bool show = i < pairs.Count;
                _lsCards[i].SetActive(show);
                if (!show) continue;
                Image cardBg = _lsCards[i].GetComponent<Image>();
                if (cardBg != null)
                    cardBg.sprite = ForestComicUiSkin.GetClippedCard(GetEconResRarity(pairs[i].Key));
                _lsCardIcons[i].sprite = GetEconResIcon(pairs[i].Key);
                _lsCardTxts[i].text = $"{ForestSurvivalSim.ResName(pairs[i].Key)} +{pairs[i].Value}";
            }
            _lootSettleModal.SetActive(true);
        }
    }
}
