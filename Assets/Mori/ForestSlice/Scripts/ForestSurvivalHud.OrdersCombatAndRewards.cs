using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Mori.ForestSlice.ForestSurvivalSim;
using static Mori.ForestSlice.ForestTacticalArena;

namespace Mori.ForestSlice
{
    public sealed partial class ForestSurvivalHud : MonoBehaviour
    {
        // =====================================================================
        // 轻量自治 UI 动效组件（放射光旋转 / 礼袋与挂机箱呼吸晃动 / 弹窗果冻弹出）
        // =====================================================================
        sealed class WwOrdersUiAnimator : MonoBehaviour
        {
            public float spinDegPerSec;
            public bool bobActive;
            public float bobAmpY = 5f;
            public float bobTiltDeg = 5.5f;
            public Vector2 basePos;
            public bool popOnEnable;

            RectTransform _rt;
            float _popElapsed = 99f;

            void Awake()
            {
                _rt = GetComponent<RectTransform>();
            }

            void OnEnable()
            {
                if (_rt == null) _rt = GetComponent<RectTransform>();
                if (Application.isPlaying && popOnEnable && _rt != null)
                {
                    _popElapsed = 0f;
                    _rt.localScale = Vector3.one * 0.84f;
                }
            }

            void Update()
            {
                if (_rt == null) return;
                float dt = Mathf.Min(0.08f, Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime));
                float t = Time.unscaledTime;

                if (Mathf.Abs(spinDegPerSec) > 0.01f)
                    _rt.Rotate(0f, 0f, spinDegPerSec * dt);

                if (popOnEnable && _popElapsed < 0.26f)
                {
                    _popElapsed += dt;
                    float u = Mathf.Clamp01(_popElapsed / 0.26f);
                    float s = u < 0.68f
                        ? Mathf.Lerp(0.84f, 1.05f, u / 0.68f)
                        : Mathf.Lerp(1.05f, 1.0f, (u - 0.68f) / 0.32f);
                    _rt.localScale = new Vector3(s, s, 1f);
                }

                if (bobActive)
                {
                    float wave = Mathf.Sin(t * 5.8f);
                    float hop = Mathf.Abs(Mathf.Sin(t * 2.9f)) * bobAmpY;
                    _rt.anchoredPosition = basePos + new Vector2(0f, hop);
                    _rt.localRotation = Quaternion.Euler(0f, 0f, wave * bobTiltDeg);
                    float pulse = 1f + Mathf.Sin(t * 5.8f) * 0.04f;
                    _rt.localScale = new Vector3(pulse, pulse, 1f);
                }
                else if (Mathf.Abs(spinDegPerSec) < 0.01f && !popOnEnable)
                {
                    _rt.anchoredPosition = basePos;
                    _rt.localRotation = Quaternion.identity;
                    _rt.localScale = Vector3.one;
                }
            }
        }

        struct PendingChestRewardBundle
        {
            public int coins;
            public int blueprints;
            public int recruitTickets;
            public int choiceBoxes;
        }

        struct CongratsDisplayItem
        {
            public SurvRes res;
            public int count;
            public Sprite icon;
            public string label;
            public int rarity0to5;
            public string ownSummary;
            public string desc;
        }

        struct PosterRewardEntry
        {
            public Sprite icon;
            public int rarity0to5;
            public string countText;
            public string title;
            public string ownText;
            public string desc;
            public Action onGo;
        }

        // ---------------- 水世界居民需求半屏抽屉与 5 单礼袋私有状态 ----------------
        int _wwSelectedOrderTab;
        int _wwPendingOrderChests;
        PendingChestRewardBundle _wwLastChestBundle;
        WwOrdersUiAnimator _wwGiftBagAnim;
        GameObject _wwGiftBagDotGo;

        readonly GameObject[] _wwOrdTabRoots = new GameObject[4];
        readonly Button[] _wwOrdTabBtns = new Button[4];
        readonly GameObject[] _wwOrdTabSelFrames = new GameObject[4];
        readonly Image[] _wwOrdTabBusts = new Image[4];
        readonly TextMeshProUGUI[] _wwOrdTabNames = new TextMeshProUGUI[4];
        readonly GameObject[] _wwOrdTabReadyDots = new GameObject[4];

        TextMeshProUGUI _wwOrdFlavorTxt;
        TextMeshProUGUI _wwOrdRwXpTxt, _wwOrdRwCoinTxt, _wwOrdRwBpTxt;
        GameObject _wwOrdRwBpGroup;
        readonly GameObject[] _wwOrdReqItems = new GameObject[3];
        readonly RectTransform[] _wwOrdReqRts = new RectTransform[3];
        readonly Button[] _wwOrdReqBtns = new Button[3];
        readonly Image[] _wwOrdReqIcons = new Image[3];
        readonly TextMeshProUGUI[] _wwOrdReqCntTxts = new TextMeshProUGUI[3];
        Button _wwOrdMainActionBtn;
        Image _wwOrdMainActionImg;
        TextMeshProUGUI _wwOrdMainActionLbl;

        // ---------------- 全屏【恭喜获得】高光爆奖遮罩私有状态（支持 1~10 连抽网格） ----------------
        const int MaxCongratsTiles = 10;
        GameObject _wwCongratsModal;
        TextMeshProUGUI _wwCgBannerFallbackTxt;
        TextMeshProUGUI _wwCgSubtitleTxt;
        readonly GameObject[] _wwCgTileRoots = new GameObject[MaxCongratsTiles];
        readonly RectTransform[] _wwCgTileRts = new RectTransform[MaxCongratsTiles];
        readonly Image[] _wwCgTileFrames = new Image[MaxCongratsTiles];
        readonly Image[] _wwCgTileIcons = new Image[MaxCongratsTiles];
        readonly TextMeshProUGUI[] _wwCgTileCounts = new TextMeshProUGUI[MaxCongratsTiles];
        readonly TextMeshProUGUI[] _wwCgTileLabels = new TextMeshProUGUI[MaxCongratsTiles];
        readonly GameObject[] _wwCgTileBrackets = new GameObject[MaxCongratsTiles];
        GameObject _wwCgDetailSheet;
        Image _wwCgDetailFrame;
        Image _wwCgDetailIcon;
        TextMeshProUGUI _wwCgDetailNameTxt;
        TextMeshProUGUI _wwCgDetailOwnTxt;
        TextMeshProUGUI _wwCgDetailDescTxt;
        CongratsDisplayItem[] _wwCgCurrentItems;
        int _wwCgSelectedIdx;

        // ---------------- 短波电台双页签：[广播招募] + [山口行商] ----------------
        int _wwRadioStationTab; // 0 = 广播招募, 1 = 山口行商
        TextMeshProUGUI _wwRadioModalHeaderTxt;
        GameObject _wwRadioGachaPage, _wwCaravanTradePage;
        readonly Image[] _wwRadioTabImgs = new Image[2];
        readonly TextMeshProUGUI[] _wwRadioTabLbls = new TextMeshProUGUI[2];
        GameObject _wwRadioTab0Dot;

        // Tab 0: [广播招募]
        TextMeshProUGUI _wwGachaTicketOwnTxt, _wwGachaTotalPullsTxt, _wwGachaPityTxt;
        Image _wwGachaPityFill;
        readonly Image[] _wwGachaFeatCards = new Image[5];
        readonly Image[] _wwGachaFeatBusts = new Image[5];
        readonly Image[] _wwGachaFeatFactions = new Image[5];
        readonly TextMeshProUGUI[] _wwGachaFeatStates = new TextMeshProUGUI[5];
        Image _wwGachaPull1BtnImg, _wwGachaPull10BtnImg;
        TextMeshProUGUI _wwGachaPull1Lbl, _wwGachaPull10Lbl;
        Image _wwGachaAdPullBtnImg;
        TextMeshProUGUI _wwGachaAdPullLbl;

        // Tab 1: [山口行商] + 2 项特供补给兑换
        readonly Image[] _wwCvRarityFrames = new Image[3];
        readonly TextMeshProUGUI[] _wwCvPackCntTxts = new TextMeshProUGUI[3];
        Image _wwCvExTicketBtnImg, _wwCvExBookBtnImg;
        TextMeshProUGUI _wwCvExTicketNeedTxt, _wwCvExTicketBtnLbl;
        TextMeshProUGUI _wwCvExBookNeedTxt, _wwCvExBookBtnLbl;

        // 战败破壁诊断卡（Top-2 瓶颈一键跳转 + 视频+20%破壁再战）
        readonly GameObject[] _arDefeatTipRows = new GameObject[2];
        readonly TextMeshProUGUI[] _arDefeatTipTitles = new TextMeshProUGUI[2];
        readonly TextMeshProUGUI[] _arDefeatTipSubs = new TextMeshProUGUI[2];
        readonly TextMeshProUGUI[] _arDefeatTipBtnLbls = new TextMeshProUGUI[2];
        readonly ForestSurvivalSim.QuestActionKind[] _arDefeatTipActions = new ForestSurvivalSim.QuestActionKind[2];
        Image _arDefeatAdBuffBtnImg;
        TextMeshProUGUI _arDefeatAdBuffLbl;
        GameObject _wwPatrolDoubleAdBtnGo;

        // ---------------- 战前海报巡逻挂机箱 & 奖励详情卡 & 战术粉笔黑板布阵引用 ----------------
        TextMeshProUGUI _wwLvBannerFallbackTxt;
        TextMeshProUGUI _wwLvSubTitleTxt;

        readonly Image[] _wwSpLootFrames = new Image[4];
        readonly Button[] _wwSpLootBtns = new Button[4];
        readonly PosterRewardEntry[] _wwSpLootEntries = new PosterRewardEntry[4];
        readonly GameObject[] _wwSpEmptyBrackets = new GameObject[5];

        // 哨卡巡逻挂机箱
        WwOrdersUiAnimator _wwPatrolChestAnim;
        GameObject _wwPatrolChestDotGo;
        TextMeshProUGUI _wwPatrolStatusTxt, _wwPatrolYieldTxt, _wwPatrolClaimLbl;
        Image _wwPatrolClaimBtnImg;

        // 海报战利品点击详情浮窗 (_wwPosterItemPopup — 1:1 Ref media_1795609734848)
        GameObject _wwPosterItemPopup;
        Image _wwPosterPopCard, _wwPosterPopIcon;
        TextMeshProUGUI _wwPosterPopNameTxt, _wwPosterPopOwnTxt, _wwPosterPopDescTxt;
        Action _wwPosterPopGoCb;

        // 战术粉笔黑板九宫格布阵 (_tacticalFormationModal — 1:1 Ref media_1795609719722 & e8e8c63a)
        int _wwTfFactionFilterIdx; // 0=所有, 1=铁卫团, 2=山林盟, 3=废土科工
        readonly Image[] _wwTfFilterTabImgs = new Image[4];
        readonly TextMeshProUGUI[] _wwTfFilterTabLbls = new TextMeshProUGUI[4];
        readonly GameObject[] _wwTfTileYellowBorders = new GameObject[9];
        readonly GameObject[] _wwTfTileBrackets = new GameObject[9];
        readonly Image[] _wwTfTileFactionIcons = new Image[9];
        readonly Image[] _wwTfTileShadows = new Image[9];
        readonly WwHeroIdleBreather[] _wwTfTileBreathers = new WwHeroIdleBreather[9];
        RectTransform _wwTfRosterScrollContentRt;
        RectTransform _wwResSheetRt, _wwStagePosterCardRt;
        readonly Image[] _wwTfRosterPortraitFrames = new Image[MaxHeroUiSlots];
        readonly Image[] _wwTfRosterFactionIcons = new Image[MaxHeroUiSlots];
        readonly Image[] _wwTfRosterRoleIcons = new Image[MaxHeroUiSlots];
        readonly GameObject[] _wwTfRosterGreenChecks = new GameObject[MaxHeroUiSlots];
        readonly GameObject[] _wwTfRosterBrackets = new GameObject[MaxHeroUiSlots];

        // 左下圆形 [阵营光环] 徽章 & 说明浮窗 + 右下 [当前阵型] 芯片 & 6阵型选择浮窗
        Image _wwTfAuraCircleBg, _wwTfAuraCrestImg;
        TextMeshProUGUI _wwTfAuraStateTxt, _wwTfAuraSubLbl;
        GameObject _wwFactionAuraPopup;
        TextMeshProUGUI _wwAuraPopupHdrTxt, _wwAuraPopupCountTxt;
        readonly TextMeshProUGUI[] _wwAuraPopupTierTxts = new TextMeshProUGUI[3];

        Image _wwTfCurFmtChipIcon;
        TextMeshProUGUI _wwTfCurFmtChipNameTxt;
        GameObject _wwFormationPickerPopup;
        TextMeshProUGUI _wwFmtPopupGlobalPctTxt;
        readonly Image[] _wwFmtRowBgs = new Image[6];
        readonly Image[] _wwFmtRowIcons = new Image[6];
        readonly TextMeshProUGUI[] _wwFmtRowNames = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _wwFmtRowCollectTxts = new TextMeshProUGUI[6];
        readonly TextMeshProUGUI[] _wwFmtRowSlotDescs = new TextMeshProUGUI[6];
        readonly Image[] _wwFmtRowBtnImgs = new Image[6];
        readonly TextMeshProUGUI[] _wwFmtRowBtnLbls = new TextMeshProUGUI[6];

        // 战场 HUD & 结算引用
        readonly Image[] _wwWcPortraitFrames = new Image[5];
        readonly GameObject[] _wwWcUltBrackets = new GameObject[5];
        TextMeshProUGUI _wwArBannerFallbackTxt;
        Image _wwArMvpRarityFrame;
        readonly GameObject[] _wwArLootTiles = new GameObject[4];
        readonly Image[] _wwArLootFrames = new Image[4];
        readonly Image[] _wwArLootIcons = new Image[4];
        readonly TextMeshProUGUI[] _wwArLootCounts = new TextMeshProUGUI[4];

        internal void CloseOrdersAndCombatSubPopups()
        {
            if (_wwPosterItemPopup != null) _wwPosterItemPopup.SetActive(false);
            if (_wwFactionAuraPopup != null) _wwFactionAuraPopup.SetActive(false);
            if (_wwFormationPickerPopup != null) _wwFormationPickerPopup.SetActive(false);
        }

        // ---------------- 水世界通用按钮与描边工具 ----------------
        static Button MakeWwBackRedButton(Transform parent, UnityAction onClick, Vector2 pos, Vector2 size)
        {
            Sprite sp = ForestComicUiSkin.GetUiArt("ww_btn_back_red", ForestComicUiSkin.BtnRed);
            RectTransform rt = ForestUiWidgets.MakeRect("WwBtnBackRed", parent, Vector2.zero, Vector2.zero, Vector2.zero, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.type = Image.Type.Simple;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cols = btn.colors;
            cols.highlightedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            cols.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            btn.colors = cols;
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        static bool HasRawForestArtAsset(string key)
        {
            return ForestArt.Has(key);
        }

        static void SetOutlineEnabled(TextMeshProUGUI txt, bool enabled)
        {
            ForestUiWidgets.SetComicOutline(txt, enabled);
        }

        static string FormatVillagerTabShortName(string rawName, int fallbackIdx)
        {
            string[] defaults = { "拾荒老周", "采药桂婶", "巡山阿木", "织布小苗" };
            if (string.IsNullOrEmpty(rawName))
                return defaults[Mathf.Clamp(fallbackIdx, 0, defaults.Length - 1)];
            string clean = rawName.Replace("·", "").Replace(" ", "");
            if (clean.Contains("木工学徒阿顺")) return "巡山阿顺";
            if (clean.Contains("拾荒少女小苗")) return "织布小苗";
            if (clean.Length > 5) clean = clean.Substring(clean.Length - 4);
            return clean;
        }

        // =====================================================================
        // 1. 居民需求半屏抽屉 + 【今日满足需求】红礼袋进度栏
        // =====================================================================
        void BuildResidentDemandDrawer()
        {
            _residentDrawer = ForestUiWidgets.Stretch("ResidentDemandRoot", _canvasRt).gameObject;

            Image topDismiss = ForestUiWidgets.MakeSlicedImage("TopDismiss", _residentDrawer.transform, null,
                new Color(0f, 0f, 0f, 0f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            var dismissBtn = topDismiss.gameObject.AddComponent<Button>();
            dismissBtn.transition = Selectable.Transition.None;
            dismissBtn.onClick.AddListener(CloseAllModals);

            RectTransform milestoneRoot = ForestUiWidgets.MakeRect("MilestoneBarRoot", _residentDrawer.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 748f + _bottomSafePad), new Vector2(714f, 80f));

            ForestUiWidgets.MakeIcon("SmileyBadge", milestoneRoot,
                ForestComicUiSkin.GetUiArt("ww_smiley_morale"),
                new Vector2(-312f, 0f), new Vector2(68f, 68f));

            ForestUiWidgets.MakeText("MilestoneLbl", milestoneRoot, "今日满足需求:", 24, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(-270f, 20f), new Vector2(260f, 34f), outline: true);

            Image moodBg = ForestUiWidgets.MakeRoundedProgressBar("MoodBar", milestoneRoot,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(-272f, -16f), new Vector2(292f, 34f), new Color32(255, 214, 62, 255), out _resMoodFill, innerPad: 3f);

            _resMoodTxt = ForestUiWidgets.MakeText("MoodTxt", moodBg.transform, "0/5", 21, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_resMoodTxt);

            RectTransform giftRt = ForestUiWidgets.MakeRect("OrderGiftBoxBtn", milestoneRoot,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(54f, 4f), new Vector2(84f, 84f));
            var giftImg = giftRt.gameObject.AddComponent<Image>();
            giftImg.sprite = ForestComicUiSkin.GetUiArt("ww_order_gift_box");
            giftImg.preserveAspect = true;
            var giftBtn = giftRt.gameObject.AddComponent<Button>();
            giftBtn.targetGraphic = giftImg;
            giftBtn.onClick.AddListener(OnOrderGiftBoxClicked);

            _wwGiftBagAnim = giftRt.gameObject.AddComponent<WwOrdersUiAnimator>();
            _wwGiftBagAnim.basePos = new Vector2(54f, 4f);
            _wwGiftBagAnim.bobAmpY = 5.5f;
            _wwGiftBagAnim.bobTiltDeg = 6.5f;

            Image giftDot = ForestUiWidgets.MakeIcon("ClaimRedDot", giftRt, ForestComicUiSkin.RedDotBadge,
                new Vector2(26f, 26f), new Vector2(30f, 30f));
            ForestUiWidgets.MakeText("Bang", giftDot.transform, "!", 20, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _wwGiftBagDotGo = giftDot.gameObject;
            _wwGiftBagDotGo.SetActive(false);

            ForestUiWidgets.MakeJellyButton("BtnRefreshOrders", milestoneRoot, ForestComicUiSkin.BtnBlue, "换一批", 21,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, -2f), new Vector2(148f, 52f), () =>
                {
                    if (!_sim.RefreshAllOrders())
                        SpawnScreenCenterBanner($"换一批冷却中（还剩 {Mathf.CeilToInt(_sim.OrderRefreshCooldown)} 秒）");
                    else
                        _wwSelectedOrderTab = 0;
                    RefreshResidentDrawer();
                }, out _resRefreshBtnLbl);

            Image sheet = ForestUiWidgets.MakeSlicedImage("BottomSheet", _residentDrawer.transform,
                ForestComicUiSkin.AquaAirySheet, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 660f + _bottomSafePad), true);
            _wwResSheetRt = sheet.rectTransform;
            BwMountAiryFooterTint(sheet.transform, 108f + _bottomSafePad);
            ForestUiWidgets.MountShapedTopCap(sheet.transform, widthExtra: 12f, capHeight: 118f, riseAboveTop: 44f, ribbonTag: "居民需求");

            Image orderSheet = ForestUiWidgets.MakeSlicedImage("SelectedOrderSheet", sheet.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -148f), new Vector2(714f, 396f), false);

            RectTransform tabsStrip = ForestUiWidgets.MakeRect("VillagerTabsStrip", sheet.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(688f, 144f));

            for (int i = 0; i < 4; i++)
            {
                int tabIdx = i;
                float tx = -246f + i * 136f;
                RectTransform tabRt = ForestUiWidgets.MakeRect("VillagerTab_" + i, tabsStrip,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(tx, 0f), new Vector2(118f, 128f));
                _wwOrdTabRoots[i] = tabRt.gameObject;

                var tabHit = tabRt.gameObject.AddComponent<Image>();
                tabHit.color = new Color(0f, 0f, 0f, 0.01f);
                var tabBtn = tabRt.gameObject.AddComponent<Button>();
                tabBtn.targetGraphic = tabHit;
                tabBtn.onClick.AddListener(() =>
                {
                    _wwSelectedOrderTab = tabIdx;
                    RefreshResidentDrawer();
                });
                _wwOrdTabBtns[i] = tabBtn;

                Image selBridge = ForestUiWidgets.MakeSlicedImage("SelLightBridge", tabRt,
                    ForestComicUiSkin.WwLightSheet, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, 6f), new Vector2(130f, 146f), false);
                _wwOrdTabSelFrames[i] = selBridge.gameObject;

                // 圆角内嵌头像底框：使用 RoundedMask 严格裁切在 DialogOuter 黑框内侧，告别紫蓝直角块戳出边框！
                Image portraitOuter = ForestUiWidgets.MakeSlicedImage("PortraitOuter", tabRt,
                    ForestComicUiSkin.DialogOuter, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -6f), new Vector2(92f, 92f), false);
                Image portraitBg = ForestUiWidgets.MakeSlicedImage("PortraitBg", portraitOuter.transform,
                    ForestComicUiSkin.RoundedMask, new Color32(194, 208, 238, 255),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -12f), false);
                portraitBg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                _wwOrdTabBusts[i] = ForestUiWidgets.MakeIcon("Bust", portraitBg.transform,
                    ForestComicUiSkin.GetArt("bust_vil_" + i, ForestComicUiSkin.GetArt("bust_cook")),
                    new Vector2(0f, -2f), new Vector2(82f, 82f));

                TextMeshProUGUI nameTxt = ForestUiWidgets.MakeText("VilName", tabRt, "拾荒老周", 19, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 6f), new Vector2(16f, 26f), outline: false);
                ForestUiWidgets.SetCrispButtonStyle(nameTxt);
                _wwOrdTabNames[i] = nameTxt;

                Image readyBadge = ForestUiWidgets.MakeIcon("ReadyDot", tabRt,
                    ForestComicUiSkin.GetUiArt("ww_check_green"),
                    new Vector2(42f, 48f), new Vector2(28f, 28f));
                _wwOrdTabReadyDots[i] = readyBadge.gameObject;
                if (i < 3) _ordBusts[i] = _wwOrdTabBusts[i];
            }

            _wwOrdFlavorTxt = ForestUiWidgets.MakeText("FlavorQuote", orderSheet.transform,
                "哎，饥寒交迫的山谷逃难生活什么时候才是尽头。", 22, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(-56f, 62f), outline: false);
            SetOutlineEnabled(_wwOrdFlavorTxt, false);
            _wwOrdFlavorTxt.lineSpacing = 1.2f;

            RectTransform rwStrip = ForestUiWidgets.MakeRect("RewardRow", orderSheet.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-30f, -72f), new Vector2(340f, 72f));

            TextMeshProUGUI rwLbl = ForestUiWidgets.MakeText("RwLabel", rwStrip, "奖励:", 22, ForestComicUiSkin.InkDark, TextAnchor.MiddleRight,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(124f, -2f), new Vector2(96f, 34f), outline: false);
            SetOutlineEnabled(rwLbl, false);

            RectTransform xpGrp = ForestUiWidgets.MakeRect("XpBadge", rwStrip,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(170f, 0f), new Vector2(68f, 70f));
            ForestUiWidgets.MakeIcon("StarIco", xpGrp, ForestComicUiSkin.GetUiArt("ww_xp_star"),
                new Vector2(0f, 14f), new Vector2(44f, 44f));
            _wwOrdRwXpTxt = ForestUiWidgets.MakeText("XpVal", xpGrp, "34", 23, ForestComicUiSkin.InkDark, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), Vector2.zero, outline: false);
            SetOutlineEnabled(_wwOrdRwXpTxt, false);

            RectTransform coinGrp = ForestUiWidgets.MakeRect("CoinBadge", rwStrip,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(246f, 0f), new Vector2(78f, 70f));
            ForestUiWidgets.MakeIcon("CoinIco", coinGrp, ForestComicUiSkin.GetArt("ico_coin"),
                new Vector2(0f, 14f), new Vector2(42f, 42f));
            _wwOrdRwCoinTxt = ForestUiWidgets.MakeText("CoinVal", coinGrp, "150", 23, ForestComicUiSkin.InkDark, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), Vector2.zero, outline: false);
            SetOutlineEnabled(_wwOrdRwCoinTxt, false);

            RectTransform bpGrp = ForestUiWidgets.MakeRect("BpBadge", rwStrip,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(312f, 0f), new Vector2(62f, 70f));
            ForestUiWidgets.MakeIcon("BpIco", bpGrp, ForestComicUiSkin.ResIcon(SurvRes.Blueprint),
                new Vector2(0f, 14f), new Vector2(40f, 40f));
            _wwOrdRwBpTxt = ForestUiWidgets.MakeText("BpVal", bpGrp, "+1", 22, ForestComicUiSkin.InkDark, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), Vector2.zero, outline: false);
            SetOutlineEnabled(_wwOrdRwBpTxt, false);
            _wwOrdRwBpGroup = bpGrp.gameObject;

            Image reqBox = ForestUiWidgets.MakeSlicedImage("DemandSubPanel", orderSheet.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -150f), new Vector2(648f, 226f), false);

            TextMeshProUGUI subHdr = ForestUiWidgets.MakeText("SubHdr", reqBox.transform, "居民需求", 22, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(0f, 34f), outline: false);
            SetOutlineEnabled(subHdr, false);

            ForestUiWidgets.MakeSlicedImage("HdrDivider", reqBox.transform, null, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -42f), new Vector2(-16f, 2f), false);

            for (int r = 0; r < 3; r++)
            {
                RectTransform itemRt = ForestUiWidgets.MakeRect("ReqItem_" + r, reqBox.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2((r - 1) * 190f, -18f), new Vector2(148f, 152f));
                _wwOrdReqItems[r] = itemRt.gameObject;
                _wwOrdReqRts[r] = itemRt;

                var hitImg = itemRt.gameObject.AddComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0.01f);
                var btn = itemRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = hitImg;
                _wwOrdReqBtns[r] = btn;

                _wwOrdReqIcons[r] = ForestUiWidgets.MakeIcon("Ico", itemRt,
                    ForestComicUiSkin.ResIcon(SurvRes.RoastVeggie),
                    new Vector2(0f, 18f), new Vector2(88f, 88f));

                TextMeshProUGUI cntTxt = ForestUiWidgets.MakeText("HaveNeed", itemRt, "1/1", 25, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 6f), new Vector2(0f, 34f), outline: false);
                SetOutlineEnabled(cntTxt, false);
                cntTxt.richText = true;
                _wwOrdReqCntTxts[r] = cntTxt;
            }

            MakeWwBackRedButton(sheet.transform, CloseAllModals, new Vector2(20f, 17f + _bottomSafePad), new Vector2(106f, 78f));

            _wwOrdMainActionBtn = ForestUiWidgets.MakeJellyButton("BtnOrderMainAction", sheet.transform,
                ForestComicUiSkin.BtnBlue, "获取物品", 27,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 17f + _bottomSafePad), new Vector2(276f, 76f),
                () => OnOrderSlotActionClicked(_wwSelectedOrderTab), out _wwOrdMainActionLbl);
            _wwOrdMainActionImg = _wwOrdMainActionBtn.GetComponent<Image>();

            for (int i = 0; i < 3; i++)
            {
                _ordDeliverBtns[i] = _wwOrdMainActionBtn;
                _ordDeliverLbls[i] = _wwOrdMainActionLbl;
            }

            _residentDrawer.SetActive(false);
        }

        public void OpenResidentDemandDrawer()
        {
            _sim.EnsureActiveOrders();
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);

            int pick = Mathf.Clamp(_wwSelectedOrderTab, 0, Mathf.Max(0, _sim.ActiveOrders.Count - 1));
            if (!_sim.CanSatisfyOrder(pick))
            {
                for (int i = 0; i < _sim.ActiveOrders.Count; i++)
                {
                    if (_sim.CanSatisfyOrder(i))
                    {
                        pick = i;
                        break;
                    }
                }
            }
            _wwSelectedOrderTab = pick;
            _residentDrawer.SetActive(true);
            RefreshResidentDrawer();
            ComicModalAnimator.PlayDrawerSlideIn(_residentDrawer, _wwResSheetRt, 0f, 440f);
        }

        void RefreshResidentDrawer()
        {
            _sim.EnsureActiveOrders();
            int orderCnt = Mathf.Clamp(_sim.ActiveOrders.Count, 1, 4);
            _wwSelectedOrderTab = Mathf.Clamp(_wwSelectedOrderTab, 0, orderCnt - 1);

            bool simDirectReady = _sim.SatisfiedToday >= ForestSurvivalSim.SatisfiedGoal;
            bool chestClaimable = _wwPendingOrderChests > 0 || simDirectReady;
            int shownDone = _wwPendingOrderChests > 0
                ? (ForestSurvivalSim.SatisfiedGoal * _wwPendingOrderChests + _sim.SatisfiedToday)
                : _sim.SatisfiedToday;
            _resMoodFill.fillAmount = chestClaimable
                ? 1f
                : Mathf.Clamp01(_sim.SatisfiedToday / (float)ForestSurvivalSim.SatisfiedGoal);
            _resMoodTxt.text = chestClaimable
                ? $"{shownDone}/{ForestSurvivalSim.SatisfiedGoal}"
                : $"{_sim.SatisfiedToday}/{ForestSurvivalSim.SatisfiedGoal}";

            if (_wwGiftBagDotGo != null) _wwGiftBagDotGo.SetActive(chestClaimable);
            if (_wwGiftBagAnim != null) _wwGiftBagAnim.bobActive = chestClaimable;

            if (_resRefreshBtnLbl != null)
            {
                _resRefreshBtnLbl.text = _sim.OrderRefreshCooldown > 0.1f
                    ? $"冷却 {Mathf.CeilToInt(_sim.OrderRefreshCooldown)}s"
                    : "换一批";
            }

            string[] fallbackKeys = { "bust_vil_0", "bust_vil_1", "bust_vil_2", "bust_vil_3" };
            string[] fallbackNames = { "拾荒老周", "采药桂婶", "织布小苗", "巡山阿顺" };
            var usedNames = new HashSet<string>();
            var usedPortraits = new HashSet<string>();
            for (int i = 0; i < 4; i++)
            {
                bool activeTab = i < orderCnt;
                _wwOrdTabRoots[i].SetActive(activeTab);
                if (!activeTab) continue;

                ResidentDemand td = _sim.ActiveOrders[i];
                bool isSel = (i == _wwSelectedOrderTab);
                bool tabReady = _sim.CanSatisfyOrder(i);

                string shortNm = FormatVillagerTabShortName(td.speakerName, i);
                string pKey = string.IsNullOrEmpty(td.portraitKey) ? fallbackKeys[i % 4] : td.portraitKey;
                if (!usedNames.Add(shortNm) || !usedPortraits.Add(pKey))
                {
                    for (int f = 0; f < 4; f++)
                    {
                        if (!usedNames.Contains(fallbackNames[f]) && !usedPortraits.Contains(fallbackKeys[f]))
                        {
                            shortNm = fallbackNames[f];
                            pKey = fallbackKeys[f];
                            usedNames.Add(shortNm);
                            usedPortraits.Add(pKey);
                            break;
                        }
                    }
                }

                _wwOrdTabSelFrames[i].SetActive(isSel);
                _wwOrdTabBusts[i].sprite = ForestComicUiSkin.GetArt(pKey, ForestComicUiSkin.GetArt(fallbackKeys[i % 4], ForestComicUiSkin.GetArt("bust_cook")));
                _wwOrdTabNames[i].text = shortNm;
                _wwOrdTabNames[i].color = isSel ? (Color)ForestComicUiSkin.InkDark : (Color)ForestComicUiSkin.InkMuted;
                ForestUiWidgets.SetComicOutline(_wwOrdTabNames[i], false);
                _wwOrdTabReadyDots[i].SetActive(tabReady);

                if (i < 3)
                    _ordDeliverBtns[i] = isSel ? _wwOrdMainActionBtn : _wwOrdTabBtns[i];
            }

            ResidentDemand d = _sim.ActiveOrders[_wwSelectedOrderTab];
            float chefBonus = _sim.FindHero("laochentou")?.assigned == true ? 1.15f : 1.0f;
            float popMul = _sim.OrderProsperityMultiplier;
            int dispCoins = Mathf.RoundToInt(d.coinReward * chefBonus * popMul);
            int dispXp = Mathf.RoundToInt(d.xpReward * Mathf.Lerp(1f, popMul, 0.5f));

            _wwOrdFlavorTxt.text = string.IsNullOrEmpty(d.complaint)
                ? "哎，山里寒气重，大伙都盼着热乎吃食和结实衣物度日呢。"
                : d.complaint;
            _wwOrdRwXpTxt.text = dispXp.ToString();
            _wwOrdRwCoinTxt.text = dispCoins.ToString();
            bool hasBpBonus = d.blueprintBonus > 0;
            _wwOrdRwBpGroup.SetActive(hasBpBonus);
            if (hasBpBonus)
                _wwOrdRwBpTxt.text = $"+{d.blueprintBonus}";

            var reqList = new List<KeyValuePair<SurvRes, int>>(3);
            if (d.amt1 > 0) reqList.Add(new KeyValuePair<SurvRes, int>(d.res1, d.amt1));
            if (d.amt2 > 0) reqList.Add(new KeyValuePair<SurvRes, int>(d.res2, d.amt2));

            int reqCnt = reqList.Count;
            float spacing = reqCnt >= 3 ? 192f : 216f;
            float startX = -(reqCnt - 1) * spacing * 0.5f;

            for (int r = 0; r < 3; r++)
            {
                bool show = r < reqCnt;
                _wwOrdReqItems[r].SetActive(show);
                if (!show) continue;

                SurvRes res = reqList[r].Key;
                int need = reqList[r].Value;
                int have = _sim.Get(res);

                _wwOrdReqRts[r].anchoredPosition = new Vector2(startX + r * spacing, -18f);
                _wwOrdReqIcons[r].sprite = ForestComicUiSkin.ResIcon(res);
                _wwOrdReqCntTxts[r].color = ForestComicUiSkin.InkDark;
                _wwOrdReqCntTxts[r].text = have >= need
                    ? $"{have}/{need}"
                    : $"<color=#E43A40>{have}</color>/{need}";

                _wwOrdReqBtns[r].onClick.RemoveAllListeners();
                _wwOrdReqBtns[r].onClick.AddListener(() => OpenItemSourceTip(res));
            }

            bool canFulfill = _sim.CanSatisfyOrder(_wwSelectedOrderTab);
            _wwOrdMainActionImg.sprite = canFulfill ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnBlue;
            _wwOrdMainActionLbl.text = canFulfill ? "满足需求" : "获取物品";
        }

        void OnOrderSlotActionClicked(int slot)
        {
            if (slot < 0 || slot >= _sim.ActiveOrders.Count) return;
            ResidentDemand d = _sim.ActiveOrders[slot];

            if (_sim.CanSatisfyOrder(slot))
            {
                int preSatisfied = _sim.SatisfiedToday;
                float popMul = _sim.OrderProsperityMultiplier;
                Vector2 g = new Vector2(15.6f, 16.0f);
                if (_world != null && _world.CivilianVillagers.Count > 0)
                {
                    int vIdx = Mathf.Clamp(d.walkerIndex, 0, _world.CivilianVillagers.Count - 1);
                    g = new Vector2(_world.CivilianVillagers[vIdx].gx, _world.CivilianVillagers[vIdx].gy);
                }

                if (_sim.TrySatisfyOrder(slot, g, out string thanks))
                {
                    ForestAudioManager.Play(GameSfx.OrderDeliver, 0.90f, 0.04f, 0.08f);
                    Vector2 btnPos = new Vector2(0f, -560f);
                    Vector2 coinHudTarget = new Vector2(-188f, 569f - _topSafePad);
                    Image flyCoin = ForestUiWidgets.MakeIcon("FlyOrderCoin", _canvasRt,
                        ForestComicUiSkin.GetArt("ico_coin"), btnPos, new Vector2(40f, 40f));
                    _flyIcons.Add(new FlyIconItem
                    {
                        rt = flyCoin.rectTransform,
                        img = flyCoin,
                        from = btnPos,
                        to = coinHudTarget,
                        t = 0f,
                        dur = 0.48f,
                        targetRes = SurvRes.Wood
                    });

                    if (_world != null && _world.CivilianVillagers.Count > 0)
                    {
                        int vIdx = Mathf.Clamp(d.walkerIndex, 0, _world.CivilianVillagers.Count - 1);
                        _world.CivilianVillagers[vIdx].chatterText = thanks;
                        _world.CivilianVillagers[vIdx].chatterTimer = 3.8f;
                        _world.CivilianVillagers[vIdx].cheerTimer = 1.6f;
                    }

                    if (preSatisfied + 1 >= ForestSurvivalSim.SatisfiedGoal)
                    {
                        _wwPendingOrderChests++;
                        _wwLastChestBundle = new PendingChestRewardBundle
                        {
                            coins = Mathf.RoundToInt(260 * popMul),
                            blueprints = 2,
                            recruitTickets = 1,
                            choiceBoxes = 1,
                        };
                        SpawnScreenCenterBanner("★ 今日满足满 5 单！点击上方抖动【红补给礼袋】开启大奖！");
                    }

                    if (!_sim.CanSatisfyOrder(_wwSelectedOrderTab))
                    {
                        for (int i = 0; i < _sim.ActiveOrders.Count; i++)
                        {
                            if (_sim.CanSatisfyOrder(i))
                            {
                                _wwSelectedOrderTab = i;
                                break;
                            }
                        }
                    }

                    RefreshResidentDrawer();
                }
            }
            else
            {
                SurvRes missing = _sim.Get(d.res1) < d.amt1 ? d.res1 : d.res2;
                JumpToProduceOrGather(missing);
            }
        }

        void OnOrderGiftBoxClicked()
        {
            bool simDirectReady = _sim.SatisfiedToday >= ForestSurvivalSim.SatisfiedGoal;
            if (_wwPendingOrderChests <= 0 && !simDirectReady)
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.12f);
                int needMore = Mathf.Max(1, ForestSurvivalSim.SatisfiedGoal - _sim.SatisfiedToday);
                int estCoins = Mathf.RoundToInt(260 * _sim.OrderProsperityMultiplier);
                SpawnScreenCenterBanner($"再满足 {needMore} 单居民需求即可拆开补给礼袋（铜币+{estCoins} · 工程手稿×2 · 招募卡×1 · 自选箱×1）！");
                return;
            }
            ForestAudioManager.Play(GameSfx.QuestClaim, 0.92f, 0.03f, 0.12f);

            PendingChestRewardBundle b;
            if (_wwPendingOrderChests > 0)
            {
                _wwPendingOrderChests = Mathf.Max(0, _wwPendingOrderChests - 1);
                b = _wwLastChestBundle.coins > 0
                    ? _wwLastChestBundle
                    : new PendingChestRewardBundle
                    {
                        coins = Mathf.RoundToInt(260 * _sim.OrderProsperityMultiplier),
                        blueprints = 2,
                        recruitTickets = 1,
                        choiceBoxes = 1,
                    };
            }
            else
            {
                _sim.SatisfiedToday = Mathf.Max(0, _sim.SatisfiedToday - ForestSurvivalSim.SatisfiedGoal);
                int chestCoins = Mathf.RoundToInt(260 * _sim.OrderProsperityMultiplier);
                _sim.Coins += chestCoins;
                _sim.Add(SurvRes.Blueprint, 2, notifyToast: false);
                _sim.Add(SurvRes.RecruitTicket, 1, notifyToast: false);
                _sim.Add(SurvRes.ChoiceResBox, 1, notifyToast: false);
                b = new PendingChestRewardBundle
                {
                    coins = chestCoins,
                    blueprints = 2,
                    recruitTickets = 1,
                    choiceBoxes = 1,
                };
            }

            var rwList = new (SurvRes res, int count, Sprite customIcon, string customLabel)[]
            {
                (SurvRes.Wood, b.coins, ForestComicUiSkin.GetArt("ico_coin"), "营地铜币"),
                (SurvRes.Blueprint, b.blueprints, GetEconResIcon(SurvRes.Blueprint), "工程手稿"),
                (SurvRes.RecruitTicket, b.recruitTickets, GetEconResIcon(SurvRes.RecruitTicket), "电台招募卡"),
                (SurvRes.ChoiceResBox, b.choiceBoxes, GetEconResIcon(SurvRes.ChoiceResBox), "原料自选箱"),
            };

            RefreshResidentDrawer();
            if (_residentDrawer != null) _residentDrawer.SetActive(false);
            ShowCongratsRewardModal("今日满足 5 单居民需求 · 补给礼袋奖励", rwList);
        }

        // =====================================================================
        // 2. 全屏【恭喜获得】放射爆奖遮罩（支持 1~4 单排 & 5~10 十连抽双排网格）
        // =====================================================================
        void BuildCongratsRewardModal()
        {
            if (_wwCongratsModal != null) return;

            RectTransform maskRt = ForestUiWidgets.Stretch("WwCongratsRewardModal", _canvasRt);
            var maskImg = maskRt.gameObject.AddComponent<Image>();
            maskImg.color = new Color32(20, 26, 52, 236);
            maskImg.raycastTarget = true;
            var closeBtn = maskRt.gameObject.AddComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.onClick.AddListener(() => _wwCongratsModal.SetActive(false));
            _wwCongratsModal = maskRt.gameObject;

            Image sunburst = ForestUiWidgets.MakeIcon("CongratsSunburst", maskRt,
                ForestComicUiSkin.Sunburst, new Vector2(0f, 340f), new Vector2(600f, 600f));
            sunburst.color = new Color(0.90f, 0.86f, 1.0f, 0.62f);
            var spin = sunburst.gameObject.AddComponent<WwOrdersUiAnimator>();
            spin.spinDegPerSec = 28f;

            RectTransform bodyRt = ForestUiWidgets.MakeRect("CongratsBody", maskRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 1280f));
            var bodyPop = bodyRt.gameObject.AddComponent<WwOrdersUiAnimator>();
            bodyPop.popOnEnable = true;

            Image banner = ForestUiWidgets.MakeIcon("CongratsBanner", bodyRt,
                ForestComicUiSkin.GetUiArt("ww_banner_congrats"),
                new Vector2(0f, 412f), new Vector2(420f, 136f));
            _wwCgBannerFallbackTxt = ForestUiWidgets.MakeText("BannerFallbackTxt", banner.transform,
                "恭喜获得", 50, new Color32(255, 162, 244, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero, outline: true);

            _wwCgSubtitleTxt = ForestUiWidgets.MakeText("CongratsSub", bodyRt, "", 20, ForestComicUiSkin.AccentGold,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 326f), new Vector2(640f, 34f), outline: true);

            for (int i = 0; i < MaxCongratsTiles; i++)
            {
                int idx = i;
                RectTransform tileRt = ForestUiWidgets.MakeRect("RewardTile_" + i, bodyRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1.5f) * 156f, 188f), new Vector2(132f, 132f));
                _wwCgTileRoots[i] = tileRt.gameObject;
                _wwCgTileRts[i] = tileRt;

                var frameImg = tileRt.gameObject.AddComponent<Image>();
                frameImg.sprite = ForestComicUiSkin.ClippedCardPurple;
                frameImg.type = Image.Type.Sliced;
                frameImg.raycastTarget = true;
                _wwCgTileFrames[i] = frameImg;

                var tileBtn = tileRt.gameObject.AddComponent<Button>();
                tileBtn.targetGraphic = frameImg;
                tileBtn.onClick.AddListener(() => SelectCongratsRewardTile(idx));

                _wwCgTileIcons[i] = ForestUiWidgets.MakeIcon("Ico", tileRt,
                    GetEconResIcon(SurvRes.Blueprint),
                    new Vector2(0f, 6f), new Vector2(78f, 78f));

                _wwCgTileCounts[i] = ForestUiWidgets.MakeText("Cnt", tileRt, "2", 22, Color.white, TextAnchor.LowerRight,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(-8f, 6f), new Vector2(-12f, -10f), outline: true);

                _wwCgTileLabels[i] = ForestUiWidgets.MakeText("Lbl", tileRt, "工程手稿", 15, ForestComicUiSkin.InkHeaderLight,
                    TextAnchor.UpperCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -4f), new Vector2(138f, 24f), outline: true);

                Image brk = ForestUiWidgets.MakeSlicedImage("SelBrackets", tileRt,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f), false);
                _wwCgTileBrackets[i] = brk.gameObject;
            }

            Image detailCard = ForestUiWidgets.MakeSlicedImage("RewardDetailSheet", bodyRt,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -196f), new Vector2(584f, 236f), true);
            _wwCgDetailSheet = detailCard.gameObject;

            _wwCgDetailFrame = ForestUiWidgets.MakeSlicedImage("DetailItemCard", detailCard.transform,
                ForestComicUiSkin.ClippedCardGreen, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(26f, -20f), new Vector2(98f, 98f), false);
            _wwCgDetailIcon = ForestUiWidgets.MakeIcon("Ico", _wwCgDetailFrame.transform,
                GetEconResIcon(SurvRes.Blueprint), Vector2.zero, new Vector2(68f, 68f));

            _wwCgDetailNameTxt = ForestUiWidgets.MakeText("ItemName", detailCard.transform,
                "工程手稿", 24, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(142f, -24f), new Vector2(-168f, 34f), outline: false);
            SetOutlineEnabled(_wwCgDetailNameTxt, false);

            _wwCgDetailOwnTxt = ForestUiWidgets.MakeText("ItemOwn", detailCard.transform,
                "拥有: 2", 19, ForestComicUiSkin.InkMuted, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f) - new Vector2(0.5f, 0f),
                new Vector2(142f, -72f), new Vector2(-168f, 28f), outline: false);
            SetOutlineEnabled(_wwCgDetailOwnTxt, false);

            ForestUiWidgets.MakeSlicedImage("Divider", detailCard.transform, null, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -132f), new Vector2(-44f, 2f), false);

            _wwCgDetailDescTxt = ForestUiWidgets.MakeText("ItemDesc", detailCard.transform,
                "营地核心升阶蓝图，可用于升级高阶作坊、仓库与供暖中枢。", 18, ForestComicUiSkin.InkMuted, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -148f), new Vector2(-52f, 74f), outline: false);
            SetOutlineEnabled(_wwCgDetailDescTxt, false);
            _wwCgDetailDescTxt.lineSpacing = 1.22f;

            ForestUiWidgets.MakeText("TapBlankClose", maskRt, "点击空白区域关闭", 21,
                new Color32(236, 240, 255, 240), TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 76f), new Vector2(0f, 34f), outline: true);

            _wwCongratsModal.SetActive(false);
        }

        public void ShowCongratsRewardModal(string subtitle, (SurvRes res, int count, Sprite customIcon, string customLabel)[] rewards)
        {
            if (rewards == null || rewards.Length == 0) return;
            var items = new CongratsDisplayItem[Mathf.Min(MaxCongratsTiles, rewards.Length)];
            for (int i = 0; i < items.Length; i++)
            {
                var r = rewards[i];
                bool isCoin = r.customLabel != null && r.customLabel.Contains("铜币");
                int rar = isCoin ? 1 : Mathf.Max(1, GetEconResRarity(r.res));
                int own = isCoin ? (_sim != null ? _sim.Coins : r.count) : (_sim != null ? _sim.Get(r.res) : r.count);
                items[i] = new CongratsDisplayItem
                {
                    res = r.res,
                    count = r.count,
                    icon = r.customIcon != null ? r.customIcon : GetEconResIcon(r.res),
                    label = !string.IsNullOrEmpty(r.customLabel) ? r.customLabel : ForestSurvivalSim.ResName(r.res),
                    rarity0to5 = rar,
                    ownSummary = $"拥有:  {FormatEconCount(own)}",
                    desc = GetRewardFlavorDescription(r.res, isCoin),
                };
            }
            ShowCongratsDisplayItems(subtitle, items);
        }

        void ShowCongratsDisplayItems(string subtitle, CongratsDisplayItem[] items)
        {
            if (items == null || items.Length == 0) return;
            BuildCongratsRewardModal();

            _wwCgCurrentItems = items;
            _wwCgSelectedIdx = 0;

            if (_wwCgBannerFallbackTxt != null)
                _wwCgBannerFallbackTxt.gameObject.SetActive(!HasRawForestArtAsset("ww_banner_congrats"));

            _wwCgSubtitleTxt.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
            _wwCgSubtitleTxt.text = subtitle ?? "";

            int cnt = Mathf.Clamp(items.Length, 1, MaxCongratsTiles);
            bool multiRow = cnt > 4;
            float tileSize = multiRow ? 112f : 132f;
            float icoSize = multiRow ? 68f : 80f;

            for (int i = 0; i < MaxCongratsTiles; i++)
            {
                bool show = i < cnt;
                _wwCgTileRoots[i].SetActive(show);
                if (!show) continue;

                var entry = items[i];
                Vector2 pos;
                if (!multiRow)
                {
                    float step = cnt >= 4 ? 154f : 164f;
                    float startX = -(cnt - 1) * step * 0.5f;
                    pos = new Vector2(startX + i * step, 148f);
                }
                else
                {
                    int cols = Mathf.Min(5, cnt);
                    int col = i % 5;
                    int row = i / 5;
                    int rowCnt = row == 0 ? cols : (cnt - 5);
                    float stepX = 132f;
                    float startX = -(rowCnt - 1) * stepX * 0.5f;
                    pos = new Vector2(startX + col * stepX, row == 0 ? 214f : 56f);
                }

                _wwCgTileRts[i].anchoredPosition = pos;
                _wwCgTileRts[i].sizeDelta = new Vector2(tileSize, tileSize);
                _wwCgTileIcons[i].rectTransform.sizeDelta = new Vector2(icoSize, icoSize);
                _wwCgTileFrames[i].sprite = ForestComicUiSkin.GetClippedCard(entry.rarity0to5);
                _wwCgTileIcons[i].sprite = entry.icon;
                _wwCgTileCounts[i].text = entry.count > 0 ? FormatEconCount(entry.count) : "★";
                _wwCgTileLabels[i].text = entry.label;
            }

            SelectCongratsRewardTile(0);
            _wwCongratsModal.transform.SetAsLastSibling();
            if (_loadingOverlay != null && _loadingOverlay.activeSelf)
                _loadingOverlay.transform.SetAsLastSibling();
            _wwCongratsModal.SetActive(true);
        }

        void SelectCongratsRewardTile(int idx)
        {
            if (_wwCgCurrentItems == null || _wwCgCurrentItems.Length == 0) return;
            int cnt = Mathf.Min(MaxCongratsTiles, _wwCgCurrentItems.Length);
            _wwCgSelectedIdx = Mathf.Clamp(idx, 0, cnt - 1);

            for (int i = 0; i < MaxCongratsTiles; i++)
            {
                if (_wwCgTileBrackets[i] != null)
                    _wwCgTileBrackets[i].SetActive(i == _wwCgSelectedIdx && i < cnt);
            }

            var sel = _wwCgCurrentItems[_wwCgSelectedIdx];
            _wwCgDetailSheet.SetActive(true);
            _wwCgDetailFrame.sprite = ForestComicUiSkin.GetClippedCard(sel.rarity0to5);
            _wwCgDetailIcon.sprite = sel.icon;
            _wwCgDetailNameTxt.text = sel.label;
            _wwCgDetailOwnTxt.text = sel.ownSummary;
            _wwCgDetailDescTxt.text = sel.desc;
        }

        static string GetRewardFlavorDescription(SurvRes r, bool isCoin)
        {
            if (isCoin)
                return "营地通用流通铜币，专供新建与升级营房工坊，或在行商处兑换招募补给。";
            switch (r)
            {
                case SurvRes.HeroExp:
                    return "高纯度英雄经验晶簇，专供【英雄】舱室提升伙伴等级（支持100%无损重置）。";
                case SurvRes.RecruitTicket:
                    return "短波广播站幸存者呼叫卡，可在【广播招募】单抽或十连抽取传说/史诗英雄与拼图碎片。";
                case SurvRes.SkillBook:
                    return "旧世特种战术技能书，用于在【英雄】属性页升级 4 大主被动技能等级。";
                case SurvRes.ChoiceResBox:
                    return "紧俏原料自选补给箱，在【道具->消耗品】中打开可任选木/铁/水/布/草药×5。";
                case SurvRes.SpeedHourglass:
                    return "精密工坊加速沙漏，使用后立即缩短建造、五大工坊与农牧倒计时 5 分钟。";
                case SurvRes.ShardUnivEpic:
                case SurvRes.ShardUnivLeg:
                    return "珍稀万能拼图碎片，可在英雄【升星】页 1:1 补齐同品质专属碎片点亮星瓣。";
                case SurvRes.Blueprint:
                    return "珍贵的旧城工程手稿，用于解锁中后期核心工坊、仓库扩容与专武升阶。";
                default:
                    return $"营地紧俏储备物资【{ForestSurvivalSim.ResName(r)}】，可投入工坊制造或满足居民日常需求。";
            }
        }

        // =====================================================================
        // 3. 全屏【等级提升】红金绶带新功能解锁弹窗
        // =====================================================================
        void BuildLevelUpModal()
        {
            _levelUpModal = MakeModalMask("LevelUpModal", 0.92f, CloseAllModals);
            var maskImg = _levelUpModal.GetComponent<Image>();
            if (maskImg != null) maskImg.color = new Color32(20, 26, 52, 236);

            Image sunburst = ForestUiWidgets.MakeIcon("LvUpSunburst", _levelUpModal.transform,
                ForestComicUiSkin.Sunburst, new Vector2(0f, 320f), new Vector2(580f, 580f));
            sunburst.color = new Color(1.0f, 0.90f, 0.55f, 0.55f);
            var spin = sunburst.gameObject.AddComponent<WwOrdersUiAnimator>();
            spin.spinDegPerSec = 26f;

            RectTransform bodyRt = ForestUiWidgets.MakeRect("LvUpBody", _levelUpModal.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 1280f));
            var pop = bodyRt.gameObject.AddComponent<WwOrdersUiAnimator>();
            pop.popOnEnable = true;

            Image ribbon = ForestUiWidgets.MakeIcon("LevelUpBanner", bodyRt,
                ForestComicUiSkin.GetUiArt("ww_banner_levelup"),
                new Vector2(0f, 392f), new Vector2(436f, 126f));
            _wwLvBannerFallbackTxt = ForestUiWidgets.MakeText("RibTxt", ribbon.transform,
                "等级提升", 46, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), Vector2.zero, outline: true);

            _lvUpNumTxt = ForestUiWidgets.MakeText("LvNum", bodyRt, "2级", 56, ForestComicUiSkin.AccentGold,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 278f), new Vector2(420f, 74f), outline: true);

            _wwLvSubTitleTxt = ForestUiWidgets.MakeText("Sub", bodyRt, "新功能解锁！", 24, Color.white,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 206f), new Vector2(560f, 40f), outline: true);

            Image sheet = ForestUiWidgets.MakeSlicedImage("UnlockLightSheet", bodyRt,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -14f), new Vector2(612f, 360f), true);

            TextMeshProUGUI sHdr = ForestUiWidgets.MakeText("SheetHdr", sheet.transform, "本次升级解锁内容", 19, ForestComicUiSkin.InkMuted,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(0f, 32f), outline: false);
            SetOutlineEnabled(sHdr, false);

            ForestUiWidgets.MakeSlicedImage("SheetDivider", sheet.transform, null, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -50f), new Vector2(-44f, 2f), false);

            for (int i = 0; i < 3; i++)
            {
                float x = -188f + i * 188f;
                Image uCard = ForestUiWidgets.MakeSlicedImage("Unlock_" + i, sheet.transform,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, -22f), new Vector2(174f, 262f), false);
                _lvUpUnlockCards[i] = uCard.gameObject;

                _lvUpUnlockIcons[i] = ForestUiWidgets.MakeIcon("Ico", uCard.transform,
                    ForestComicUiSkin.GetArt("well"),
                    new Vector2(0f, 26f), new Vector2(132f, 132f));

                _lvUpUnlockNames[i] = ForestUiWidgets.MakeText("Name", uCard.transform,
                    "净水石井", 20, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 12f), new Vector2(-12f, 56f), outline: false);
                SetOutlineEnabled(_lvUpUnlockNames[i], false);
            }

            ForestUiWidgets.MakeText("TapHint", _levelUpModal.transform, "点击空白区域关闭", 21,
                new Color32(236, 240, 255, 240), TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 108f), new Vector2(0f, 34f), outline: true);

            _levelUpModal.SetActive(false);
            BuildCongratsRewardModal();
        }

        public void ShowLevelUpModal(int newLv, string[] unlockedNames)
        {
            ForestAudioManager.Play(GameSfx.LevelUp, 0.94f, 0.02f, 0.25f);
            if (_world != null && _world.InWaveDefense)
            {
                SpawnScreenCenterBanner($"★ 营地升至 {newLv} 级！英雄上限提升至 {newLv * 5} 级！");
                return;
            }
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);

            if (_wwLvBannerFallbackTxt != null)
                _wwLvBannerFallbackTxt.gameObject.SetActive(!HasRawForestArtAsset("ww_banner_levelup"));

            _lvUpNumTxt.text = $"{newLv}级";

            string[] displayList = unlockedNames;
            if (displayList == null || displayList.Length == 0)
            {
                displayList = new[]
                {
                    $"铜币 +{80 * newLv}",
                    $"英雄上限 Lv.{newLv * 5}",
                    newLv >= 3 ? "电台招募卡补给" : "营地繁荣度提升"
                };
                if (_wwLvSubTitleTxt != null) _wwLvSubTitleTxt.text = "领主统率上限突破！";
            }
            else
            {
                if (_wwLvSubTitleTxt != null) _wwLvSubTitleTxt.text = "新功能解锁！";
            }

            int count = Mathf.Min(3, displayList.Length);
            float spacing = count >= 3 ? 188f : 210f;
            float startX = -(count - 1) * spacing * 0.5f;

            for (int i = 0; i < 3; i++)
            {
                bool show = i < count;
                _lvUpUnlockCards[i].SetActive(show);
                if (!show) continue;
                var cardRt = _lvUpUnlockCards[i].GetComponent<RectTransform>();
                if (cardRt != null) cardRt.anchoredPosition = new Vector2(startX + i * spacing, -22f);
                _lvUpUnlockIcons[i].sprite = ResolveUnlockCardSprite(displayList[i]);
                _lvUpUnlockNames[i].text = displayList[i];
            }
            _levelUpModal.transform.SetAsLastSibling();
            if (_loadingOverlay != null && _loadingOverlay.activeSelf)
                _loadingOverlay.transform.SetAsLastSibling();
            _levelUpModal.SetActive(true);
        }

        static Sprite ResolveUnlockCardSprite(string title)
        {
            if (string.IsNullOrEmpty(title))
                return ForestComicUiSkin.GetUiArt("ww_xp_star", ForestComicUiSkin.ResIcon(SurvRes.Blueprint));
            if (title.Contains("招募"))
                return GetEconResIcon(SurvRes.RecruitTicket);
            if (title.Contains("铜币"))
                return ForestComicUiSkin.GetArt("ico_coin", ForestComicUiSkin.ResIcon(SurvRes.Blueprint));
            if (title.Contains("伙伴") || title.Contains("英雄"))
                return ForestComicUiSkin.GetUiArt("ww_dock_heroes", ForestComicUiSkin.GetArt("bust_dachui"));
            if (title.Contains("农田") || title.Contains("种") || title.Contains("垄"))
                return ForestComicUiSkin.GetArt("farm_2", ForestComicUiSkin.ResIcon(SurvRes.Veggie));
            if (title.Contains("石井") || title.Contains("滴灌") || title.Contains("净水"))
                return ForestComicUiSkin.GetArt("well", ForestComicUiSkin.ResIcon(SurvRes.Water));
            if (title.Contains("畜牧") || title.Contains("兽栏"))
                return ForestComicUiSkin.GetArt("beast_ranch", ForestComicUiSkin.GetArt("boar", ForestComicUiSkin.ResIcon(SurvRes.Pelt)));
            if (title.Contains("锯木") || title.Contains("木板"))
                return ForestComicUiSkin.GetArt("sawmill_shed", ForestComicUiSkin.ResIcon(SurvRes.Plank));
            if (title.Contains("锻造") || title.Contains("铁钉"))
                return ForestComicUiSkin.GetArt("scrap_smithy", ForestComicUiSkin.ResIcon(SurvRes.Nails));
            if (title.Contains("裁缝") || title.Contains("麻布衣"))
                return ForestComicUiSkin.GetArt("tailor_shop", ForestComicUiSkin.ResIcon(SurvRes.LinenShirt));
            if (title.Contains("汤") || title.Contains("炊事") || title.Contains("厨房") || title.Contains("灶"))
                return ForestComicUiSkin.GetArt("smokehouse_kitchen", ForestComicUiSkin.ResIcon(SurvRes.VeggieSoup));
            if (title.Contains("草药") || title.Contains("敷包"))
                return ForestComicUiSkin.GetArt("herb_hut", ForestComicUiSkin.ResIcon(SurvRes.HerbPoultice));
            if (title.Contains("电台") || title.Contains("行商") || title.Contains("广播"))
                return ForestComicUiSkin.GetArt("radio_post", GetEconResIcon(SurvRes.RecruitTicket));
            if (title.Contains("皮卡") || title.Contains("丧尸城") || title.Contains("公路"))
                return ForestComicUiSkin.GetArt("truck_active", ForestComicUiSkin.GetArt("dock_map"));
            return ForestComicUiSkin.GetUiArt("ww_xp_star", ForestComicUiSkin.ResIcon(SurvRes.Blueprint));
        }

        // =====================================================================
        // 4A. 短波电台双页签中枢：【广播招募】(Tab 0) + 【山口行商】(Tab 1)
        // =====================================================================
        void BuildCaravanModal()
        {
            _caravanModal = MakeModalMask("RadioAndCaravanModal", 0.34f, CloseAllModals);
            var maskImg = _caravanModal.GetComponent<Image>();
            if (maskImg != null) maskImg.color = new Color32(20, 34, 38, 92);

            Image card = ForestUiWidgets.MakeSlicedImage("Card", _caravanModal.transform,
                ForestComicUiSkin.AquaAirySheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(672f, 944f), true);
            ForestUiWidgets.MountShapedTopCap(card.transform, widthExtra: 20f, capHeight: 136f, riseAboveTop: 52f, ribbonTag: "电台集市");

            _wwRadioModalHeaderTxt = ForestUiWidgets.MakeText("Title", card.transform, "短波广播站 · 幸存者招募", 27,
                ForestComicUiSkin.InkHeaderLight, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-104f, 38f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(_wwRadioModalHeaderTxt);

            ForestUiWidgets.MakeJellyButton("Close", card.transform, ForestComicUiSkin.BtnRed, "×", 25,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(12f, 16f), new Vector2(52f, 52f), CloseAllModals, out _);

            // 顶部双页签切换条：[广播招募] vs [山口行商]
            string[] tabTitles = { "广播招募", "山口行商" };
            Sprite[] tabSprites =
            {
                GetEconResIcon(SurvRes.RecruitTicket),
                ForestComicUiSkin.GetUiArt("ww_dept_trade", ForestComicUiSkin.GetArt("radio_post")),
            };
            for (int t = 0; t < 2; t++)
            {
                int tabIdx = t;
                float tx = t == 0 ? -142f : 142f;
                Image tBg = ForestUiWidgets.MakeSlicedImage("RadioTab_" + t, card.transform,
                    ForestComicUiSkin.WwTabIdle, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(tx, -60f), new Vector2(264f, 54f), true);
                _wwRadioTabImgs[t] = tBg;
                var tBtn = tBg.gameObject.AddComponent<Button>();
                tBtn.targetGraphic = tBg;
                tBtn.onClick.AddListener(() =>
                {
                    _wwRadioStationTab = tabIdx;
                    RefreshCaravanModal();
                });

                ForestUiWidgets.MakeIcon("Ico", tBg.transform, tabSprites[t], new Vector2(-78f, 0f), new Vector2(36f, 36f));
                _wwRadioTabLbls[t] = ForestUiWidgets.MakeText("Lbl", tBg.transform, tabTitles[t], 21,
                    ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), Vector2.zero, outline: false);

                if (t == 0)
                {
                    Image d = ForestUiWidgets.MakeIcon("Dot", tBg.transform, ForestComicUiSkin.RedDotBadge,
                        new Vector2(118f, 18f), new Vector2(24f, 24f));
                    ForestUiWidgets.MakeText("Bang", d.transform, "!", 15, Color.white, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                    _wwRadioTab0Dot = d.gameObject;
                }
            }

            // -----------------------------------------------------------------
            // Page 0: 【广播招募】幸存者电台抽卡演出页 (Ref Image 5)
            // -----------------------------------------------------------------
            _wwRadioGachaPage = ForestUiWidgets.MakeRect("RadioGachaPage", card.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -124f), new Vector2(636f, 804f)).gameObject;

            Image gSheet = ForestUiWidgets.MakeSlicedImage("GachaLightSheet", _wwRadioGachaPage.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(636f, 706f), false);

            // A) 短波频段氛围舞台 + 招募卡存量 + 10抽保底圆角进度条（四周严格内缩避开外框描边）
            Image radioStage = ForestUiWidgets.MakeSlicedImage("RadioBanner", gSheet.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(604f, 204f), false);

            ForestUiWidgets.MakeIcon("RadioArt", radioStage.transform,
                ForestComicUiSkin.GetArt("radio_post", GetEconResIcon(SurvRes.RecruitTicket)),
                new Vector2(-218f, 6f), new Vector2(128f, 128f));

            // 右上拥有招募卡胶囊（严格内收 -22,-22，不压顶部与右侧黑描边！）
            Image tkPill = ForestUiWidgets.MakeSlicedImage("TicketPill", radioStage.transform,
                ForestComicUiSkin.SlimDarkPill, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-22f, -22f), new Vector2(188f, 38f), false);
            ForestUiWidgets.MakeIcon("TkIco", tkPill.transform, GetEconResIcon(SurvRes.RecruitTicket),
                new Vector2(-62f, 0f), new Vector2(28f, 28f));
            _wwGachaTicketOwnTxt = ForestUiWidgets.MakeText("TkVal", tkPill.transform, "招募卡: 5", 18,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), Vector2.zero, outline: true);

            ForestUiWidgets.MakeText("RadioSlogan", radioStage.transform, "高功率短波电台", 24,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(154f, -22f), new Vector2(-374f, 38f), outline: true);

            _wwGachaTotalPullsTxt = ForestUiWidgets.MakeText("TotalPulls", radioStage.transform,
                "全频段搜寻深山强力幸存者与拼图碎片（已累计呼叫 0 次）", 15,
                new Color32(196, 222, 255, 255), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(154f, -68f), new Vector2(-180f, 44f), outline: true);

            // 保底圆角进度槽（内收至框内安全区，绝不压撞外框黑线）
            Image pityBar = ForestUiWidgets.MakeRoundedProgressBar("PityBar", radioStage.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(56f, 24f), new Vector2(436f, 34f), new Color32(255, 168, 46, 255), out _wwGachaPityFill, innerPad: 3f);
            _wwGachaPityTxt = ForestUiWidgets.MakeText("PityTxt", pityBar.transform,
                "再招募 10 次必出整卡英雄或大额高阶碎片！", 15, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f), outline: true);
            _wwGachaPityTxt.enableWordWrapping = false;
            _wwGachaPityTxt.enableAutoSizing = true;
            _wwGachaPityTxt.fontSizeMin = 12;
            _wwGachaPityTxt.fontSizeMax = 15;

            // B) 热门传说/史诗英雄 UP 全身立绘展示橱窗（5 名王牌：阿飒、周博士、青禾、大锤、林砚）
            Image featBox = ForestUiWidgets.MakeSlicedImage("FeaturedShowcase", gSheet.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -224f), new Vector2(604f, 272f), false);

            TextMeshProUGUI featHdr = ForestUiWidgets.MakeText("FeatHdr", featBox.transform,
                "★ 频段核心响应王牌英雄（点击全身立绘卡可预览技能与定位）", 17,
                ForestComicUiSkin.InkDark, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(-20f, 28f), outline: false);
            SetOutlineEnabled(featHdr, false);

            for (int i = 0; i < 5; i++)
            {
                int slotCopy = i;
                float fx = -232f + i * 116f;
                Image fCard = ForestUiWidgets.MakeSlicedImage("FeatHero_" + i, featBox.transform,
                    ForestComicUiSkin.ClippedCardOrange, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(fx, -40f), new Vector2(110f, 186f), true);
                _wwGachaFeatCards[i] = fCard;
                fCard.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    OpenHeroDetailModal(GetRadioFeaturedHeroIndex(slotCopy), 0));

                Image fMask = ForestUiWidgets.MakeSlicedImage("Mask", fCard.transform, null, new Color(1f, 1f, 1f, 0.22f),
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -6f), new Vector2(98f, 128f), false);
                fMask.gameObject.AddComponent<Mask>().showMaskGraphic = true;

                Image fShadow = ForestUiWidgets.MakeIcon("FloorShadow", fMask.transform, ForestComicUiSkin.WhiteSoftCircle,
                    new Vector2(0f, -52f), new Vector2(64f, 14f));
                fShadow.preserveAspect = false;
                fShadow.color = new Color(0.05f, 0.07f, 0.16f, 0.36f);

                _wwGachaFeatBusts[i] = ForestUiWidgets.MakeIcon("FullBody", fMask.transform,
                    GetEconArt("fullbody_dachui", ForestComicUiSkin.GetArt("bust_dachui")),
                    new Vector2(0f, 1f), new Vector2(94f, 122f));
                _wwGachaFeatBusts[i].preserveAspect = true;

                _wwGachaFeatFactions[i] = ForestUiWidgets.MakeIcon("Fac", fCard.transform,
                    GetFactionCrestSprite(HeroFaction.IronGuard), new Vector2(6f, -6f), new Vector2(24f, 24f),
                    anchor: new Vector2(0f, 1f));

                Image botPill = ForestUiWidgets.MakeSlicedImage("BotTag", fCard.transform,
                    ForestComicUiSkin.WwHeaderShell, Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 5f), new Vector2(100f, 42f), false);
                _wwGachaFeatStates[i] = ForestUiWidgets.MakeText("Txt", botPill.transform, "阿飒\n待招募", 12,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            }

            TextMeshProUGUI rateNote = ForestUiWidgets.MakeText("RateNote", featBox.transform,
                "呼叫概率公示：整卡英雄 16%  ·  专属拼图碎片 56%  ·  英雄经验与技能书 28%",
                14, ForestComicUiSkin.InkMuted, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(-16f, 24f), outline: false);
            SetOutlineEnabled(rateNote, false);

            // C) 单抽与十连呼叫大按钮区
            Button pull1Btn = ForestUiWidgets.MakeJellyButton("BtnRecruitPull1", gSheet.transform,
                ForestComicUiSkin.BtnBlue, "呼叫 1 次\n消耗 1 卡", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 34f), new Vector2(268f, 92f),
                () => OnPerformRadioRecruitClicked(1), out _wwGachaPull1Lbl);
            _wwGachaPull1BtnImg = pull1Btn.GetComponent<Image>();
            ForestUiWidgets.MakeIcon("Tk1", pull1Btn.transform, GetEconResIcon(SurvRes.RecruitTicket),
                new Vector2(-94f, 0f), new Vector2(44f, 44f));
            _wwGachaPull1Lbl.rectTransform.anchoredPosition = new Vector2(18f, 0f);

            Button pull10Btn = ForestUiWidgets.MakeJellyButton("BtnRecruitPull10", gSheet.transform,
                ForestComicUiSkin.BtnOrange, "十连呼叫\n消耗 10 卡", 21,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150f, 34f), new Vector2(276f, 92f),
                () => OnPerformRadioRecruitClicked(10), out _wwGachaPull10Lbl);
            _wwGachaPull10BtnImg = pull10Btn.GetComponent<Image>();
            ForestUiWidgets.MakeIcon("Tk10", pull10Btn.transform, GetEconResIcon(SurvRes.RecruitTicket),
                new Vector2(-98f, 0f), new Vector2(44f, 44f));
            _wwGachaPull10Lbl.rectTransform.anchoredPosition = new Vector2(18f, 0f);

            Image tenTag = ForestUiWidgets.MakeSlicedImage("GuaranteeTag", pull10Btn.transform,
                ForestComicUiSkin.BtnRed, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 4f), new Vector2(118f, 28f), false);
            ForestUiWidgets.MakeText("Txt", tenTag.transform, "必出整卡/高阶!", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            MakeWwBackRedButton(_wwRadioGachaPage.transform, CloseAllModals, new Vector2(4f, 8f), new Vector2(96f, 70f));
            Button adPullBtn = ForestUiWidgets.MakeJellyButton("BtnGachaAdFreePull", _wwRadioGachaPage.transform,
                ForestComicUiSkin.BtnGreen, "视频免费+1抽", 18,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-40f, 12f), new Vector2(210f, 62f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.RadioFreePull, "短波电台-免费加抽",
                        () =>
                        {
                            _sim.Add(SurvRes.RecruitTicket, 1, notifyToast: false);
                            OnPerformRadioRecruitClicked(1);
                        },
                        err => SpawnScreenCenterBanner(err));
                }, out _wwGachaAdPullLbl);
            _wwGachaAdPullBtnImg = adPullBtn.GetComponent<Image>();

            ForestUiWidgets.MakeJellyButton("BtnGachaGoHeroes", _wwRadioGachaPage.transform,
                ForestComicUiSkin.BtnBlue, "英雄名册 ▶", 18,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 12f), new Vector2(198f, 62f),
                () => OpenHeroModal(1), out _);

            // -----------------------------------------------------------------
            // Page 1: 【山口行商】大宗收购 + 2 项行商特供补给兑换
            // -----------------------------------------------------------------
            _wwCaravanTradePage = ForestUiWidgets.MakeRect("CaravanTradePage", card.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -124f), new Vector2(636f, 804f)).gameObject;

            _cvSubTxt = ForestUiWidgets.MakeText("Sub", _wwCaravanTradePage.transform,
                "邻山商队高价收购成衣草药与熏肉，并限量供应打折招募卡与战术技能书！", 15,
                ForestComicUiSkin.AccentGold, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -2f), new Vector2(-16f, 28f), outline: true);

            Image cSheet = ForestUiWidgets.MakeSlicedImage("CaravanLightSheet", _wwCaravanTradePage.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(636f, 676f), false);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Image row = ForestUiWidgets.MakeSlicedImage("Offer_" + i, cSheet.transform,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -12f - i * 144f), new Vector2(604f, 134f), false);

                Image itemFrame = ForestUiWidgets.MakeSlicedImage("RarityCard", row.transform,
                    ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(14f, 0f), new Vector2(96f, 96f), true);
                _wwCvRarityFrames[i] = itemFrame;
                int capIdx = i;
                itemFrame.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (capIdx < _sim.CaravanOffers.Count)
                        OpenItemSourceTip(_sim.CaravanOffers[capIdx].giveRes);
                });

                _cvIcons[i] = ForestUiWidgets.MakeIcon("Ico", itemFrame.transform,
                    ForestComicUiSkin.ResIcon(SurvRes.LinenShirt), new Vector2(0f, 4f), new Vector2(64f, 64f));
                _wwCvPackCntTxts[i] = ForestUiWidgets.MakeText("PackCnt", itemFrame.transform, "x2", 18, Color.white,
                    TextAnchor.LowerRight, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(-6f, 4f), new Vector2(-10f, -8f), outline: true);

                _cvTitles[i] = ForestUiWidgets.MakeText("Title", row.transform, "邻山伐木营采购御寒装", 19,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(124f, -14f), new Vector2(-276f, 28f), outline: false);
                SetOutlineEnabled(_cvTitles[i], false);

                _cvNeedTxts[i] = ForestUiWidgets.MakeText("Need", row.transform, "装箱物资: 耐磨麻布衣 0/2", 16,
                    ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(124f, 0f), new Vector2(-276f, 26f), outline: false);
                SetOutlineEnabled(_cvNeedTxts[i], false);
                _cvNeedTxts[i].richText = true;

                _cvRewardTxts[i] = ForestUiWidgets.MakeText("Rw", row.transform, "报酬: 铜币 +340  ·  手稿 +1", 16,
                    ForestComicUiSkin.AccentGreen, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(124f, 12f), new Vector2(-276f, 26f), outline: false);
                SetOutlineEnabled(_cvRewardTxts[i], false);

                _cvTradeBtns[i] = ForestUiWidgets.MakeJellyButton("BtnTrade_" + i, row.transform,
                    ForestComicUiSkin.BtnGreen, "装车交货", 19,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(132f, 56f),
                    () => OnCaravanTradeClicked(idx), out _cvTradeLbls[i]);
            }

            // 下半部 2 张【行商特供养成补给兑换】卡片（铜币换招募卡 / 口粮换技能书）
            TextMeshProUGUI spHdr = ForestUiWidgets.MakeText("SpecExHdr", cSheet.transform, "【行商特供补给】使用盈余营地铜币与熟食兑换英雄养成物资", 15,
                ForestComicUiSkin.AccentPurple, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -448f), new Vector2(-20f, 24f), outline: false);
            SetOutlineEnabled(spHdr, false);

            // 特供 1: 180铜币 -> 电台招募卡×1
            Image exCard1 = ForestUiWidgets.MakeSlicedImage("ExTicketCard", cSheet.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-152f, 14f), new Vector2(294f, 182f), false);
            Image exClip1 = ForestUiWidgets.MakeSlicedImage("Clip", exCard1.transform,
                ForestComicUiSkin.ClippedCardOrange, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -14f), new Vector2(78f, 78f), false);
            ForestUiWidgets.MakeIcon("Ico", exClip1.transform, GetEconResIcon(SurvRes.RecruitTicket), Vector2.zero, new Vector2(56f, 56f));
            TextMeshProUGUI exT1 = ForestUiWidgets.MakeText("Nm", exCard1.transform, "电台招募卡 ×1", 18, ForestComicUiSkin.InkDark,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(102f, -20f), new Vector2(-112f, 28f), outline: false);
            SetOutlineEnabled(exT1, false);
            _wwCvExTicketNeedTxt = ForestUiWidgets.MakeText("Cost", exCard1.transform, "铜币 120/180", 15, ForestComicUiSkin.InkMuted,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(102f, -54f), new Vector2(-112f, 28f), outline: false);
            SetOutlineEnabled(_wwCvExTicketNeedTxt, false);
            _wwCvExTicketNeedTxt.richText = true;
            Button exBtn1 = ForestUiWidgets.MakeJellyButton("BtnBuyTicket", exCard1.transform,
                ForestComicUiSkin.BtnOrange, "180铜币兑换", 18,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(256f, 50f),
                OnBuyCaravanRecruitTicketClicked, out _wwCvExTicketBtnLbl);
            _wwCvExTicketBtnImg = exBtn1.GetComponent<Image>();

            // 特供 2: 6口粮 -> 战术技能书×5
            Image exCard2 = ForestUiWidgets.MakeSlicedImage("ExBookCard", cSheet.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(152f, 14f), new Vector2(294f, 182f), false);
            Image exClip2 = ForestUiWidgets.MakeSlicedImage("Clip", exCard2.transform,
                ForestComicUiSkin.ClippedCardBlue, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -14f), new Vector2(78f, 78f), false);
            ForestUiWidgets.MakeIcon("Ico", exClip2.transform, GetEconResIcon(SurvRes.SkillBook), Vector2.zero, new Vector2(56f, 56f));
            TextMeshProUGUI exT2 = ForestUiWidgets.MakeText("Nm", exCard2.transform, "战术技能书 ×5", 18, ForestComicUiSkin.InkDark,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(102f, -20f), new Vector2(-112f, 28f), outline: false);
            SetOutlineEnabled(exT2, false);
            _wwCvExBookNeedTxt = ForestUiWidgets.MakeText("Cost", exCard2.transform, "熟食口粮 6/6", 15, ForestComicUiSkin.InkMuted,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(102f, -54f), new Vector2(-112f, 28f), outline: false);
            SetOutlineEnabled(_wwCvExBookNeedTxt, false);
            _wwCvExBookNeedTxt.richText = true;
            Button exBtn2 = ForestUiWidgets.MakeJellyButton("BtnBuyBooks", exCard2.transform,
                ForestComicUiSkin.BtnBlue, "6份口粮兑换", 18,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(256f, 50f),
                OnBuyCaravanSkillBooksClicked, out _wwCvExBookBtnLbl);
            _wwCvExBookBtnImg = exBtn2.GetComponent<Image>();

            MakeWwBackRedButton(_wwCaravanTradePage.transform, CloseAllModals, new Vector2(4f, 8f), new Vector2(96f, 70f));
            ForestUiWidgets.MakeText("FooterTip", _wwCaravanTradePage.transform,
                "委任骨干进驻【行商贸易】部门可额外提高铜币收购溢价", 15,
                ForestComicUiSkin.InkHeaderLight, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(114f, 16f), new Vector2(-132f, 54f), outline: true);

            _caravanModal.SetActive(false);
        }

        public void OpenRadioRecruitModal()
        {
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            _wwRadioStationTab = 0;
            RefreshCaravanModal();
            _caravanModal.SetActive(true);
        }

        public void OpenCaravanModal()
        {
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            if (!_sim.RadioRepaired)
            {
                if (_sim.Get(SurvRes.RecruitTicket) > 0)
                {
                    _wwRadioStationTab = 0;
                    RefreshCaravanModal();
                    _caravanModal.SetActive(true);
                    return;
                }
                JumpToNodeById("radio_post");
                return;
            }
            _wwRadioStationTab = 1;
            RefreshCaravanModal();
            _caravanModal.SetActive(true);
        }

        int GetRadioFeaturedHeroIndex(int slot)
        {
            // 优先展示王牌新英雄与三阵营核心：阿飒(传)、周博士(传)、青禾(史)、大锤(传)、林砚(传)
            int[] preferred9 = { 7, 8, 6, 0, 3 };
            int[] fallback6 = { 0, 3, 1, 2, 5 };
            int s = Mathf.Clamp(slot, 0, 4);
            int idx = (_sim != null && _sim.Heroes.Count >= 9) ? preferred9[s] : fallback6[s];
            return _sim != null && _sim.Heroes.Count > 0 ? Mathf.Clamp(idx, 0, _sim.Heroes.Count - 1) : 0;
        }

        void RefreshCaravanModal()
        {
            bool isGacha = _wwRadioStationTab == 0;
            if (_wwRadioGachaPage != null) _wwRadioGachaPage.SetActive(isGacha);
            if (_wwCaravanTradePage != null) _wwCaravanTradePage.SetActive(!isGacha);

            if (_wwRadioModalHeaderTxt != null)
                _wwRadioModalHeaderTxt.text = isGacha ? "短波广播站 · 幸存者招募" : "山口行商驿站 · 大宗收购";

            for (int t = 0; t < 2; t++)
            {
                bool active = t == _wwRadioStationTab;
                if (_wwRadioTabImgs[t] != null)
                    _wwRadioTabImgs[t].sprite = active ? ForestComicUiSkin.WwTabActive : ForestComicUiSkin.WwTabIdle;
                if (_wwRadioTabLbls[t] != null)
                {
                    _wwRadioTabLbls[t].color = active ? Color.white : (Color)ForestComicUiSkin.InkDark;
                    ForestUiWidgets.SetComicOutline(_wwRadioTabLbls[t], active);
                }
            }

            int tickets = _sim.Get(SurvRes.RecruitTicket);
            if (_wwRadioTab0Dot != null) _wwRadioTab0Dot.SetActive(tickets > 0);

            // --- 刷新 Tab 0: [广播招募] ---
            _wwGachaTicketOwnTxt.text = $"招募卡: {tickets}";
            _wwGachaTotalPullsTxt.text = $"全频段搜寻深山强力幸存者与拼图碎片（已累计呼叫 {_sim.TotalRecruitPulls} 次）";

            int remPity = _sim.GetRecruitPullsUntilGuaranteed();
            int curPityProg = 10 - remPity;
            _wwGachaPityFill.fillAmount = Mathf.Clamp01(curPityProg / 10f);
            _wwGachaPityTxt.text = $"再招募 {remPity} 次必出整卡英雄或大额高阶碎片！({curPityProg}/10)";

            for (int i = 0; i < 5; i++)
            {
                int hIdx = GetRadioFeaturedHeroIndex(i);
                if (hIdx >= _sim.Heroes.Count) continue;
                HeroSpec h = _sim.Heroes[hIdx];
                _wwGachaFeatCards[i].sprite = ForestComicUiSkin.GetClippedCard(h.rarity);
                ApplyHeroFullBodySprite(_wwGachaFeatBusts[i], h);
                _wwGachaFeatBusts[i].color = Color.white;
                _wwGachaFeatFactions[i].sprite = GetFactionCrestSprite(h.faction);
                _wwGachaFeatStates[i].text = h.unlocked
                    ? $"{h.name} ★{h.star}\n<color=#86EFAC>已入队</color>"
                    : $"{h.name}\n<color=#FDE047>碎片 {h.shards}/10</color>";
            }

            _wwGachaPull1BtnImg.sprite = tickets >= 1 ? ForestComicUiSkin.BtnBlue : ForestComicUiSkin.BtnGrey;
            _wwGachaPull1Lbl.text = $"呼叫 1 次\n消耗 1 卡 ({tickets}/1)";
            _wwGachaPull10BtnImg.sprite = tickets >= 10 ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnBlue;
            _wwGachaPull10Lbl.text = $"十连呼叫\n消耗 10 卡 ({tickets}/10)";
            if (_wwGachaAdPullBtnImg != null && _wwGachaAdPullLbl != null)
            {
                bool canAdPull = _sim.CanWatchAd(MoriAdPlacement.RadioFreePull, out _);
                int leftAd = Mathf.Max(0, ForestSurvivalSim.GetAdDailyLimit(MoriAdPlacement.RadioFreePull) - _sim.DailyAdUsedByPlacement[(int)MoriAdPlacement.RadioFreePull]);
                _wwGachaAdPullBtnImg.sprite = canAdPull ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey;
                _wwGachaAdPullLbl.text = canAdPull ? $"视频免费+1抽({leftAd})" : "今日免费抽已用完";
            }

            // --- 刷新 Tab 1: [山口行商] ---
            _cvSubTxt.text = $"下一班商队刷新: {Mathf.CeilToInt(_sim.CaravanRefreshTimer)}秒  ·  铜币 {_sim.Coins}  ·  口粮 {_sim.Get(SurvRes.Ration)}  ·  手稿 {_sim.Get(SurvRes.Blueprint)}";
            for (int i = 0; i < 3 && i < _sim.CaravanOffers.Count; i++)
            {
                CaravanOffer o = _sim.CaravanOffers[i];
                int rarity = Mathf.Max(1, ForestComicUiSkin.GetResRarity0To5(o.giveRes));
                _wwCvRarityFrames[i].sprite = ForestComicUiSkin.GetClippedCard(rarity);
                _cvIcons[i].sprite = ForestComicUiSkin.ResIcon(o.giveRes);
                _wwCvPackCntTxts[i].text = $"x{o.giveAmt}";
                _cvTitles[i].text = o.title;

                int own = _sim.Get(o.giveRes);
                _cvNeedTxts[i].color = ForestComicUiSkin.InkMuted;
                _cvNeedTxts[i].text = own >= o.giveAmt
                    ? $"装箱物资: {ForestSurvivalSim.ResName(o.giveRes)}  {own}/{o.giveAmt}"
                    : $"装箱物资: {ForestSurvivalSim.ResName(o.giveRes)}  <color=#E43A40>{own}</color>/{o.giveAmt}";
                _cvRewardTxts[i].text = $"报酬: 铜币 +{o.coinGain}  ·  工程手稿 +{o.blueprintGain}";

                if (o.traded)
                {
                    _cvTradeBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGrey;
                    _cvTradeLbls[i].text = "已交割";
                }
                else if (own >= o.giveAmt)
                {
                    _cvTradeBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnGreen;
                    _cvTradeLbls[i].text = "装车交货";
                }
                else
                {
                    _cvTradeBtns[i].GetComponent<Image>().sprite = ForestComicUiSkin.BtnBlue;
                    _cvTradeLbls[i].text = "获取物品";
                }
            }

            int ticketRem = Mathf.Max(0, ForestSurvivalSim.DailyCaravanTicketLimit - _sim.DailyCaravanTicketsBought);
            int ticketPrice = _sim.GetDailyCaravanTicketPrice();
            bool okCoins = ticketRem > 0 && _sim.Coins >= ticketPrice;
            _wwCvExTicketNeedTxt.text = ticketRem <= 0
                ? "今日限购已满 (0/2)"
                : (okCoins ? $"铜币 {_sim.Coins}/{ticketPrice} (余{ticketRem})" : $"铜币 <color=#E43A40>{_sim.Coins}</color>/{ticketPrice} (余{ticketRem})");
            _wwCvExTicketBtnImg.sprite = okCoins ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
            _wwCvExTicketBtnLbl.text = ticketRem <= 0 ? "明日再来" : $"{ticketPrice}币限购";

            int bookRem = Mathf.Max(0, ForestSurvivalSim.DailyCaravanBookLimit - _sim.DailyCaravanBooksBought);
            int ratOwn = _sim.Get(SurvRes.Ration);
            bool okRat = bookRem > 0 && ratOwn >= 8;
            _wwCvExBookNeedTxt.text = bookRem <= 0
                ? "今日限购已满 (0/2)"
                : (okRat ? $"口粮 {ratOwn}/8 (余{bookRem})" : $"口粮 <color=#E43A40>{ratOwn}</color>/8 (余{bookRem})");
            _wwCvExBookBtnImg.sprite = okRat ? ForestComicUiSkin.BtnBlue : ForestComicUiSkin.BtnGrey;
            _wwCvExBookBtnLbl.text = bookRem <= 0 ? "明日再来" : "8口粮限购";
        }

        void OnPerformRadioRecruitClicked(int pullCount)
        {
            List<GachaPullResult> pulls = _sim.PerformRadioRecruit(pullCount, out string errMsg);
            if (pulls == null || pulls.Count == 0)
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.10f);
                SpawnScreenCenterBanner(!string.IsNullOrEmpty(errMsg) ? errMsg : "电台招募卡不足！可切至【山口行商】兑换或前往闯关获取！");
                return;
            }
            ForestAudioManager.Play(GameSfx.RadioTune, 0.90f, 0.03f, 0.12f);

            RefreshCaravanModal();

            var displayItems = new CongratsDisplayItem[Mathf.Min(MaxCongratsTiles, pulls.Count)];
            for (int i = 0; i < displayItems.Length; i++)
            {
                GachaPullResult p = pulls[i];
                HeroSpec h = (p.heroIdx >= 0 && p.heroIdx < _sim.Heroes.Count) ? _sim.Heroes[p.heroIdx] : null;
                Sprite sp;
                int dispCnt;
                string ownStr;
                string descStr;

                if (p.isFullHero && p.isNewUnlock && h != null)
                {
                    sp = GetHeroFullBodySprite(h);
                    dispCnt = 1;
                    ownStr = $"已招募入队 · {ForestSurvivalSim.GetFactionName(h.faction)}";
                    descStr = $"★ 新幸存者英雄【{h.name}】响应短波号召正式入队！绝技：{h.skillName}";
                }
                else if (p.shardCount > 0 && h != null)
                {
                    sp = GetHeroJigsawShardSprite(h);
                    dispCnt = p.shardCount;
                    ownStr = $"当前碎片:  {h.shards}";
                    descStr = p.isFullHero
                        ? $"抽中已入队【{h.name}】整卡，自动折算为 {p.shardCount} 片专属拼图碎片助力升星！"
                        : $"用于【{h.name}】点亮星瓣或集满 10 片合成招募。";
                }
                else
                {
                    sp = GetEconArt(p.iconKey, GetEconResIcon(p.bonusItem));
                    dispCnt = Mathf.Max(1, p.bonusCount);
                    ownStr = $"拥有:  {FormatEconCount(_sim.Get(p.bonusItem))}";
                    descStr = GetRewardFlavorDescription(p.bonusItem, false);
                }

                displayItems[i] = new CongratsDisplayItem
                {
                    res = p.bonusItem,
                    count = dispCnt,
                    icon = sp,
                    label = p.label,
                    rarity0to5 = Mathf.Clamp(p.rarity0to5, 1, 5),
                    ownSummary = ownStr,
                    desc = descStr,
                };
            }

            ShowCongratsDisplayItems($"短波广播站 {pulls.Count} 连呼叫结果", displayItems);
        }

        void OnBuyCaravanRecruitTicketClicked()
        {
            if (!_sim.TryBuyDailyCaravanTicket(out string msg))
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.10f);
                SpawnScreenCenterBanner(msg);
                return;
            }
            ForestAudioManager.Play(GameSfx.CoinChime, 0.90f, 0.04f, 0.10f);
            RefreshCaravanModal();
            ShowCongratsRewardModal("山口行商每日限购兑换", new[]
            {
                (SurvRes.RecruitTicket, 1, GetEconResIcon(SurvRes.RecruitTicket), "电台招募卡"),
            });
        }

        void OnBuyCaravanSkillBooksClicked()
        {
            if (!_sim.TryBuyDailyCaravanSkillBooks(out string msg))
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.10f);
                SpawnScreenCenterBanner(msg);
                return;
            }
            ForestAudioManager.Play(GameSfx.CoinChime, 0.90f, 0.04f, 0.10f);
            RefreshCaravanModal();
            ShowCongratsRewardModal("山口行商每日限购兑换", new[]
            {
                (SurvRes.SkillBook, 5, GetEconResIcon(SurvRes.SkillBook), "战术技能书"),
            });
        }

        void OnCaravanTradeClicked(int idx)
        {
            if (idx < 0 || idx >= _sim.CaravanOffers.Count) return;
            CaravanOffer o = _sim.CaravanOffers[idx];
            if (!o.traded && _sim.Get(o.giveRes) < o.giveAmt)
            {
                JumpToProduceOrGather(o.giveRes);
                return;
            }
            int gainCoins = o.coinGain;
            int gainBp = o.blueprintGain;
            string offerTitle = o.title;
            if (_sim.TryTradeCaravanOffer(idx, out string msg))
            {
                ForestAudioManager.Play(GameSfx.CoinChime, 0.90f, 0.04f, 0.10f);
                RefreshCaravanModal();
                ShowCongratsRewardModal($"{offerTitle} · 大宗贸易交割完成", new[]
                {
                    (SurvRes.Wood, gainCoins, ForestComicUiSkin.GetArt("ico_coin"), "营地铜币"),
                    (SurvRes.Blueprint, gainBp, ForestComicUiSkin.ResIcon(SurvRes.Blueprint), "工程手稿"),
                });
            }
            else
            {
                SpawnWorldRisingText(msg, new Vector2(22.6f, 21.2f));
            }
        }

        // =====================================================================
        // 4B. 全屏危机预警海报《尸潮来袭》
        // =====================================================================
        void BuildCrisisHordeModal()
        {
            _crisisModal = ForestUiWidgets.Stretch("CrisisHordeModal", _canvasRt).gameObject;
            Image bg = _crisisModal.AddComponent<Image>();
            bg.sprite = ForestComicUiSkin.GetArt("crisis_horde_bg", ForestComicUiSkin.WwHeaderShell);
            bg.color = Color.white;

            ForestUiWidgets.MakeText("BigTitle", _crisisModal.transform, "尸潮来袭", 58,
                ForestComicUiSkin.InkHeaderLight, TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -78f), new Vector2(0f, 76f), outline: true);
            _crisisTimerBigTxt = ForestUiWidgets.MakeText("BigTimer", _crisisModal.transform, "00:29:59", 40,
                new Color32(255, 82, 76, 255), TextAnchor.UpperCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(0f, 52f), outline: true);

            Image callout = ForestUiWidgets.MakeSlicedImage("Callout", _crisisModal.transform,
                ForestComicUiSkin.SpeechBubble, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                new Vector2(78f, 36f), new Vector2(376f, 92f), false);
            TextMeshProUGUI qTxt = ForestUiWidgets.MakeText("Quip", callout.transform,
                "山下的尸群闻着炊烟爬上来了！守住山口防线可缴获【英雄经验】、【招募卡】与【工程手稿】！", 18,
                ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(-26f, -18f), outline: false);
            SetOutlineEnabled(qTxt, false);

            Image t1 = ForestUiWidgets.MakeSlicedImage("PrepRow1", _crisisModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 372f), new Vector2(644f, 70f), false);
            ForestUiWidgets.MakeIcon("Ico", t1.transform, ForestComicUiSkin.ResIcon(SurvRes.Ration),
                new Vector2(-276f, 0f), new Vector2(46f, 46f));
            _crisisTask1Txt = ForestUiWidgets.MakeText("Txt", t1.transform, "储备 16 份熟食口粮 (10/16)", 20,
                Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(16f, 0f), new Vector2(-180f, 0f), outline: true);
            ForestUiWidgets.MakeJellyButton("Go1", t1.transform, ForestComicUiSkin.BtnBlue, "前往", 19,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(104f, 48f), () =>
                {
                    CloseAllModals();
                    CampNode k = _sim.Find("kitchen");
                    if (k != null && k.state == NodeState.Active) OpenWorkshopDrawer(k);
                    else JumpToNodeById("kitchen");
                }, out _);

            Image t2 = ForestUiWidgets.MakeSlicedImage("PrepRow2", _crisisModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 290f), new Vector2(644f, 70f), false);
            ForestUiWidgets.MakeIcon("Ico", t2.transform, ForestComicUiSkin.GetArt("hunter_tower", ForestComicUiSkin.RedDotBadge),
                new Vector2(-276f, 0f), new Vector2(48f, 48f));
            _crisisTask2Txt = ForestUiWidgets.MakeText("Txt", t2.transform, "建造捕猎哨塔或尖木拒马 (0/1)", 20,
                Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(16f, 0f), new Vector2(-180f, 0f), outline: true);
            ForestUiWidgets.MakeJellyButton("Go2", t2.transform, ForestComicUiSkin.BtnBlue, "前往", 19,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(104f, 48f),
                () => JumpToNodeById("barricade"), out _);

            Image rwBox = ForestUiWidgets.MakeSlicedImage("CrisisRewards", _crisisModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 118f), new Vector2(488f, 154f), false);
            ForestUiWidgets.MakeText("Hdr", rwBox.transform, "击退尸潮战利品", 19, ForestComicUiSkin.AccentGold,
                TextAnchor.UpperCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(0f, 28f), outline: true);
            MakeWwClippedLootBadge(rwBox.transform, 2, GetEconResIcon(SurvRes.HeroExp), "600", new Vector2(-132f, -14f), 96f);
            MakeWwClippedLootBadge(rwBox.transform, 4, GetEconResIcon(SurvRes.RecruitTicket), "2", new Vector2(0f, -14f), 96f);
            MakeWwClippedLootBadge(rwBox.transform, 3, ForestComicUiSkin.ResIcon(SurvRes.Blueprint), "3", new Vector2(132f, -14f), 96f);

            MakeWwBackRedButton(_crisisModal.transform, CloseAllModals, new Vector2(20f, 20f), new Vector2(100f, 74f));
            ForestUiWidgets.MakeJellyButton("BtnFightNow", _crisisModal.transform, ForestComicUiSkin.BtnOrange, "立即迎击尸潮", 24,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(28f, 22f), new Vector2(268f, 70f),
                StartWaveDefenseBattle, out _);

            _crisisModal.SetActive(false);
        }

        static void MakeWwClippedLootBadge(Transform parent, int rarity, Sprite ico, string count, Vector2 pos, float size)
        {
            Image slot = ForestUiWidgets.MakeSlicedImage("ClippedLoot", parent,
                ForestComicUiSkin.GetClippedCard(rarity), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                pos, new Vector2(size, size), false);
            ForestUiWidgets.MakeIcon("Ico", slot.transform, ico, new Vector2(0f, 6f), new Vector2(size * 0.62f, size * 0.62f));
            ForestUiWidgets.MakeText("Cnt", slot.transform, count, 19, Color.white, TextAnchor.LowerRight,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-7f, 5f), new Vector2(-12f, -8f), outline: true);
        }

        public void OpenCrisisPoster()
        {
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            _sim.HordePosterShown = true;
            _crisisModal.SetActive(true);
            ForestAudioManager.Play(GameSfx.BossWarning, 0.88f, 0.02f, 0.25f);
            RefreshCrisisPoster();
        }

        void RefreshCrisisPoster()
        {
            int sec = Mathf.CeilToInt(_sim.HordeTimerSec);
            _crisisTimerBigTxt.text = $"00:{sec / 60:00}:{sec % 60:00}";
            int rat = _sim.Get(SurvRes.Ration);
            _crisisTask1Txt.text = $"储备 16 份熟食口粮 ({Mathf.Min(rat, 16)}/16)";
            bool fort = _sim.HasWatchtower || _sim.HasBarricade;
            _crisisTask2Txt.text = $"建造捕猎木哨塔或尖木拒马 ({(fort ? 1 : 0)}/1)";
        }

        // =====================================================================
        // 4C. 水世界品质策略战场四大界面：
        //     1) 战前关卡海报 + 巡逻挂机箱 + 战利品详情浮窗
        //     2) 深青战术粉笔黑板九宫格布阵 + 阵营光环浮窗 + 6阵型图谱选择浮窗
        //     3) 胶囊净空战斗 HUD
        //     4) MVP 连战结算
        // =====================================================================
        void BuildWaveDefenseModalsAndHud()
        {
            BuildStagePosterModalWithPatrolChest();
            BuildChalkboardTacticalFormationModal();
            BuildArenaCombatHudLayer();
            BuildArenaResultSettlementModal();
        }

        // ---------------------------------------------------------------------
        // 1. 【山口闯关 · 全屏美漫叙事备战海报】（1:1 对标水世界去弹窗化沉浸构图！）
        // ---------------------------------------------------------------------
        void BuildStagePosterModalWithPatrolChest()
        {
            RectTransform rootRt = ForestUiWidgets.Stretch("StagePosterModal", _canvasRt);
            var rootImg = rootRt.gameObject.AddComponent<Image>();
            rootImg.color = new Color32(16, 20, 32, 255);
            rootImg.raycastTarget = true;
            _wavePrepModal = rootRt.gameObject;

            // A. 全屏手绘美漫背景底图（AspectRatioFitter EnvelopeParent 锁定 9:16 零变形，彻底告别丑青蓝弹窗框！）
            rootRt.gameObject.AddComponent<RectMask2D>();
            RectTransform bgRt = ForestUiWidgets.Stretch("StagePosterFullBg", rootRt);
            _spPosterFullBgImg = bgRt.gameObject.AddComponent<Image>();
            _spPosterFullBgImg.sprite = ForestComicUiSkin.GetUiArt("crisis_horde_bg", ForestComicUiSkin.GetUiArt("battle_arena_bg_act1"));
            _spPosterFullBgImg.color = Color.white;
            _spPosterFullBgImg.preserveAspect = false;
            _spPosterFullBgImg.raycastTarget = false;
            var bgFitter = bgRt.gameObject.AddComponent<AspectRatioFitter>();
            bgFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bgFitter.aspectRatio = 720f / 1280f;

            // 底部保护渐暗遮罩（保留上方 64% 画面明亮清晰，稳稳托起下方暗透浮卡与开战大红钮）
            RectTransform vigRt = ForestUiWidgets.Stretch("PosterVignette", rootRt);
            Image vigImg = vigRt.gameObject.AddComponent<Image>();
            vigImg.sprite = ForestComicUiSkin.BattlePosterVignette;
            vigImg.color = Color.white;
            vigImg.raycastTarget = false;

            // B. 中央动态美漫英雄 vs 本关首领对峙舞台（每关实时展示当关头目与我方领衔队长！）
            RectTransform stageVisualRt = ForestUiWidgets.MakeRect("PosterFaceOffStage", rootRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 96f), new Vector2(700f, 440f));

            // 敌方头目背后克制赤金威胁星芒
            Image enemyAura = ForestUiWidgets.MakeIcon("EnemyThreatAura", stageVisualRt, ForestComicUiSkin.Sunburst,
                new Vector2(146f, 22f), new Vector2(310f, 310f));
            enemyAura.color = new Color(1f, 0.44f, 0.24f, 0.28f);

            // 我方领衔队长大号全身手绘立绘（稳踩落地影，面向右侧迎敌！）
            Image heroShadow = ForestUiWidgets.MakeIcon("HeroGroundShadow", stageVisualRt, ForestComicUiSkin.WhiteSoftCircle,
                new Vector2(-136f, -152f), new Vector2(190f, 38f));
            heroShadow.color = new Color(0.04f, 0.06f, 0.12f, 0.58f);
            heroShadow.preserveAspect = false;
            _spLeadHeroFullImg = ForestUiWidgets.MakeIcon("LeadHeroFull", stageVisualRt,
                GetEconArt("fullbody_dachui", ForestComicUiSkin.GetArt("bust_dachui")),
                new Vector2(-136f, 20f), new Vector2(336f, 368f));
            _spLeadHeroFullImg.preserveAspect = true;

            // 本关头目 / 首领大号实机剪影（面向左侧扑击！）
            Image bossShadow = ForestUiWidgets.MakeIcon("BossGroundShadow", stageVisualRt, ForestComicUiSkin.WhiteSoftCircle,
                new Vector2(148f, -118f), new Vector2(210f, 42f));
            bossShadow.color = new Color(0.06f, 0.04f, 0.10f, 0.56f);
            bossShadow.preserveAspect = false;
            _spBossIconImg = ForestUiWidgets.MakeIcon("StageHeadlineEnemy", stageVisualRt,
                ForestComicUiSkin.GetUiArt("ww_dock_battle"),
                new Vector2(148f, 22f), new Vector2(288f, 288f));
            _spBossIconImg.preserveAspect = true;
            _spBossIconImg.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

            // C. 左上角无框粗黑描边漫画超大标题（1:1 对标水世界图7「击败海盗」，安全避让状态栏与右上胶囊！）
            _spStageTitleTxt = ForestUiWidgets.MakeText("PosterBigTitle", rootRt, "第 5 关 · 毒囊林蛛", 42,
                new Color32(226, 248, 255, 255), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f - _topSafePad), new Vector2(-220f, 58f), outline: true);
            _spStageTitleTxt.enableWordWrapping = false;
            _spStageTitleTxt.enableAutoSizing = true;
            _spStageTitleTxt.fontSizeMin = 28;
            _spStageTitleTxt.fontSizeMax = 44;

            _spStageBadgeTxt = ForestUiWidgets.MakeText("PosterSubPowerLine", rootRt, "第一幕 5/30 · 我方 4253  VS  敌方 3350", 19,
                ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(26f, -80f - _topSafePad), new Vector2(-180f, 32f), outline: true);
            _spStageBadgeTxt.richText = true;
            _spStageBadgeTxt.enableWordWrapping = false;

            _spStageSubTxt = ForestUiWidgets.MakeText("PosterThreatNote", rootRt, "", 16,
                new Color32(216, 234, 248, 236), TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(26f, -112f - _topSafePad), new Vector2(-180f, 26f), outline: true);
            _spStageSubTxt.enableWordWrapping = false;

            // D. 右上角轻巧悬浮【巡逻挂机箱】快捷角标钮（收起原 130px 巨型蓝条，点一下即领收益！）
            float patrolTopY = -Mathf.Max(_capsuleClearPad + 14f, _topSafePad + 72f);
            Image patrolChip = ForestUiWidgets.MakeSlicedImage("PatrolQuickBadge", rootRt,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, patrolTopY), new Vector2(96f, 102f), true);
            var patBtn = patrolChip.gameObject.AddComponent<Button>();
            patBtn.targetGraphic = patrolChip;
            ForestUiWidgets.AttachButtonFeedback(patBtn, GameSfx.UiClick, haptic: true);
            patBtn.onClick.AddListener(OnClaimPatrolChestClicked);
            _wwPatrolClaimBtnImg = patrolChip;

            RectTransform chestIcoRt = ForestUiWidgets.MakeRect("PatrolChestIco", patrolChip.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f), new Vector2(64f, 64f));
            var chestImg = chestIcoRt.gameObject.AddComponent<Image>();
            chestImg.sprite = GetEconArt("ico_patrol_chest", ForestComicUiSkin.GetUiArt("ww_order_gift_box"));
            chestImg.preserveAspect = true;
            chestImg.raycastTarget = false;
            _wwPatrolChestAnim = chestIcoRt.gameObject.AddComponent<WwOrdersUiAnimator>();
            _wwPatrolChestAnim.basePos = new Vector2(0f, 10f);
            _wwPatrolChestAnim.bobAmpY = 3.5f;
            _wwPatrolChestAnim.bobTiltDeg = 4.5f;

            Image pDot = ForestUiWidgets.MakeIcon("PatrolDot", patrolChip.transform, ForestComicUiSkin.RedDotBadge,
                new Vector2(36f, 38f), new Vector2(24f, 24f));
            ForestUiWidgets.MakeText("Bang", pDot.transform, "!", 15, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _wwPatrolChestDotGo = pDot.gameObject;

            _wwPatrolClaimLbl = ForestUiWidgets.MakeText("PatrolLbl", patrolChip.transform, "巡逻收益", 14,
                ForestComicUiSkin.AccentGold, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(-4f, 22f), outline: true);
            _wwPatrolClaimLbl.enableWordWrapping = false;

            Button patDblBtn = ForestUiWidgets.MakeJellyButton("BtnPatrolDoubleAd", rootRt, ForestComicUiSkin.BtnOrange, "视频2×领", 14,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, patrolTopY - 108f), new Vector2(96f, 34f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.OfflineOrPatrolDouble, "哨卡巡逻2倍",
                        () => ClaimPatrolChestWithOptionalDouble(doubleReward: true),
                        err => SpawnScreenCenterBanner(err));
                }, out _);
            _wwPatrolDoubleAdBtnGo = patDblBtn.gameObject;
            _wwPatrolDoubleAdBtnGo.SetActive(false);

            // E. 中下方唯一一张深炭蓝半透浮卡（目标进度条 + 4 枚切角战利品卡，1:1 对标水世界图7！）
            Image floatCard = ForestUiWidgets.MakeSlicedImage("PosterFloatingRewardCard", rootRt,
                ForestComicUiSkin.BattleGlassPanel, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 134f + _bottomSafePad), new Vector2(648f, 252f), true);
            _wwStagePosterCardRt = floatCard.rectTransform;

            _spMilestoneTxt = ForestUiWidgets.MakeText("TargetGoalHdr", floatCard.transform, "目标：突破第一幕荒野防线", 21,
                new Color32(142, 246, 178, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-28f, 30f), outline: true);
            _spMilestoneTxt.enableWordWrapping = false;

            Image progTrack = ForestUiWidgets.MakeRoundedProgressBar("StageActProgBar", floatCard.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -48f), new Vector2(586f, 24f),
                new Color32(252, 168, 38, 255), out _spActProgFillImg, innerPad: 2f);
            _spActProgTxt = ForestUiWidgets.MakeText("ProgVal", progTrack.transform, "5/30", 16,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            // 4 张纯净切角品质战利品卡（点击任意图标弹出详情说明，零冗余废话！）
            int[] defaultLootRarities = { 2, 4, 2, 3 };
            for (int r = 0; r < 4; r++)
            {
                int rIdx = r;
                float rx = -216f + r * 144f;
                Image rSlot = ForestUiWidgets.MakeSlicedImage("PRw_" + r, floatCard.transform,
                    ForestComicUiSkin.GetClippedCard(defaultLootRarities[r]), Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(rx, 22f), new Vector2(124f, 124f), true);
                _wwSpLootFrames[r] = rSlot;
                var rBtn = rSlot.gameObject.AddComponent<Button>();
                rBtn.targetGraphic = rSlot;
                rBtn.onClick.AddListener(() => OpenPosterRewardItemPopup(rIdx));
                _wwSpLootBtns[r] = rBtn;

                _spRewardIcons[r] = ForestUiWidgets.MakeIcon("Ico", rSlot.transform,
                    GetEconResIcon(SurvRes.HeroExp), new Vector2(0f, 8f), new Vector2(74f, 74f));
                _spRewardTxts[r] = ForestUiWidgets.MakeText("Cnt", rSlot.transform, "+300", 21,
                    Color.white, TextAnchor.LowerRight,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(-8f, 6f), new Vector2(-12f, -8f), outline: true);
            }

            // F. 最底端水世界同款极简三段行动栏：左红返回 + 中央超大漫画红【开战】 + 右下精致方形【阵容】
            float botBarY = 26f + _bottomSafePad;
            MakeWwBackRedButton(rootRt, CloseAllModals, new Vector2(22f, botBarY + 2f), new Vector2(102f, 78f));

            ForestUiWidgets.MakeJellyButton("BtnPosterFight", rootRt, ForestComicUiSkin.BtnRed, "开  战", 32,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, botBarY), new Vector2(316f, 84f),
                StartWaveDefenseBattle, out _);

            Image formSq = ForestUiWidgets.MakeSlicedImage("BtnPosterFormation", rootRt,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-22f, botBarY), new Vector2(96f, 84f), true);
            var formBtn = formSq.gameObject.AddComponent<Button>();
            formBtn.targetGraphic = formSq;
            ForestUiWidgets.AttachButtonFeedback(formBtn, GameSfx.UiClick, haptic: true);
            formBtn.onClick.AddListener(OpenTacticalFormationModal);

            ForestUiWidgets.MakeIcon("FormIco", formSq.transform,
                GetEconArt("ico_fmt_default", ForestComicUiSkin.GetUiArt("ww_dock_heroes")),
                new Vector2(0f, 10f), new Vector2(52f, 52f));
            ForestUiWidgets.MakeText("FormLbl", formSq.transform, "阵容", 16,
                Color.white, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 24f), outline: true);

            Image formCntPill = ForestUiWidgets.MakeSlicedImage("FormCntPill", formSq.transform,
                ForestComicUiSkin.SlimDarkPill, new Color32(34, 168, 86, 240),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(6f, 6f), new Vector2(46f, 22f), false);
            formCntPill.raycastTarget = false;
            _spFormationCntTxt = ForestUiWidgets.MakeText("Cnt", formCntPill.transform, "5/5", 13,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            // 海报战利品点击详情白卡浮窗
            BuildPosterRewardItemPopupOverlay(_wavePrepModal.transform);

            _wavePrepModal.SetActive(false);
        }

        void BuildPosterRewardItemPopupOverlay(Transform posterRoot)
        {
            RectTransform maskRt = ForestUiWidgets.Stretch("PosterRewardItemPopup", posterRoot);
            var mImg = maskRt.gameObject.AddComponent<Image>();
            mImg.color = new Color32(12, 16, 34, 156);
            mImg.raycastTarget = true;
            maskRt.gameObject.AddComponent<Button>().onClick.AddListener(() => _wwPosterItemPopup.SetActive(false));
            _wwPosterItemPopup = maskRt.gameObject;

            Image outer = ForestUiWidgets.MakeSlicedImage("Outer", maskRt, ForestComicUiSkin.DialogOuter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -64f), new Vector2(564f, 384f), true);
            Image sheet = ForestUiWidgets.MakeSlicedImage("Sheet", outer.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f), false);

            _wwPosterPopCard = ForestUiWidgets.MakeSlicedImage("ItemCard", sheet.transform, ForestComicUiSkin.ClippedCardBlue, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(26f, -24f), new Vector2(108f, 108f), false);
            _wwPosterPopIcon = ForestUiWidgets.MakeIcon("Ico", _wwPosterPopCard.transform,
                GetEconResIcon(SurvRes.HeroExp), Vector2.zero, new Vector2(76f, 76f));

            _wwPosterPopNameTxt = ForestUiWidgets.MakeText("Name", sheet.transform, "英雄经验", 26, ForestComicUiSkin.InkDark,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(154f, -32f), new Vector2(-178f, 36f), outline: false);
            SetOutlineEnabled(_wwPosterPopNameTxt, false);

            _wwPosterPopOwnTxt = ForestUiWidgets.MakeText("Own", sheet.transform, "拥有: 600", 20, ForestComicUiSkin.InkMuted,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(154f, -80f), new Vector2(-178f, 30f), outline: false);
            SetOutlineEnabled(_wwPosterPopOwnTxt, false);

            ForestUiWidgets.MakeSlicedImage("Div", sheet.transform, null, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -148f), new Vector2(-48f, 2f), false);

            _wwPosterPopDescTxt = ForestUiWidgets.MakeText("Desc", sheet.transform, "用于提升英雄等级", 20, ForestComicUiSkin.InkMuted,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -166f), new Vector2(-56f, 96f), outline: false);
            SetOutlineEnabled(_wwPosterPopDescTxt, false);
            _wwPosterPopDescTxt.lineSpacing = 1.25f;

            ForestUiWidgets.MakeJellyButton("BtnGoAcquire", sheet.transform, ForestComicUiSkin.BtnGreen, "前往获取", 21,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(196f, 58f), () =>
                {
                    _wwPosterItemPopup.SetActive(false);
                    _wwPosterPopGoCb?.Invoke();
                }, out _);

            _wwPosterItemPopup.SetActive(false);
        }

        // ---------------------------------------------------------------------
        // 2. 【深青战术粉笔黑板布阵】（1:1 对标水世界图3：通透粉笔砖格 + 明黄脚框 + 浅雾蓝紫选人底板）
        // ---------------------------------------------------------------------
        void BuildChalkboardTacticalFormationModal()
        {
            RectTransform rootRt = ForestUiWidgets.Stretch("TacticalFormationModal", _canvasRt);
            var backdrop = rootRt.gameObject.AddComponent<Image>();
            backdrop.color = new Color32(204, 213, 248, 255);
            backdrop.raycastTarget = true;
            _tacticalFormationModal = rootRt.gameObject;

            const float lowerPanelH = 356f;

            // --- A. 上半屏通透深青战术粉笔黑板舞台（RawImage 精准裁切 uikit_chalkboard_bg 0.306..1.0，使手绘铆钉金属粉笔槽在任意屏比下严丝合缝贴合下方选人板！） ---
            RectTransform boardStageRt = ForestUiWidgets.MakeRect("ChalkboardStage", rootRt,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            boardStageRt.offsetMin = new Vector2(0f, lowerPanelH + _bottomSafePad);
            boardStageRt.offsetMax = Vector2.zero;

            Sprite chalkSp = ForestComicUiSkin.GetUiArt("uikit_chalkboard_bg");
            if (chalkSp != null && chalkSp.texture != null)
            {
                RectTransform chalkBgRt = ForestUiWidgets.Stretch("ChalkboardArtwork", boardStageRt);
                var rawChalk = chalkBgRt.gameObject.AddComponent<RawImage>();
                rawChalk.texture = chalkSp.texture;
                rawChalk.uvRect = new Rect(0f, 0.306f, 1f, 0.694f);
                rawChalk.color = Color.white;
                rawChalk.raycastTarget = false;
            }
            else
            {
                var fallbackBg = boardStageRt.gameObject.AddComponent<Image>();
                fallbackBg.color = new Color32(22, 55, 72, 255);
                fallbackBg.raycastTarget = false;
            }

            // 顶部水世界同款极简深靛紫半透顶栏（零青蓝药丸边框！左人数 + 右亮金战力，严格拉宽间距零重叠）
            Image topStrip = ForestUiWidgets.MakeSlicedImage("MainSquadHeaderBar", boardStageRt,
                ForestComicUiSkin.SolidWhite, new Color32(52, 56, 152, 212),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -14f - _topSafePad), new Vector2(464f, 48f), false);
            _tfDeployCountTxt = ForestUiWidgets.MakeText("DeployCnt", topStrip.transform,
                "主阵容英雄: 5/5", 22, Color.white,
                TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), new Vector2(214f, 0f), outline: true);

            ForestUiWidgets.MakeIcon("PwrFist", topStrip.transform,
                ForestComicUiSkin.GetUiArt("ww_badge_power_fist"),
                new Vector2(252f, 0f), new Vector2(34f, 34f), anchor: new Vector2(0f, 0.5f));
            _tfTotalPowerTxt = ForestUiWidgets.MakeText("TotPwr", topStrip.transform, "4253", 25,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(278f, 0f), new Vector2(-286f, 0f), outline: true);

            // 顶栏下方利落靛蓝粉笔横线
            ForestUiWidgets.MakeSlicedImage("ChalkTopRule", boardStageRt, ForestComicUiSkin.SolidWhite, new Color32(94, 108, 224, 210),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(0f, -66f - _topSafePad), new Vector2(484f, 4f), false);

            // 透明手绘粉笔 3×3 战术棋盘容器（去掉不透明实心底框，让黑板粉笔涂鸦自由透出！）
            RectTransform chalkGridOuter = ForestUiWidgets.MakeRect("ChalkGridFrame", boardStageRt,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -(_topSafePad * 0.35f) + 22f), new Vector2(648f, 452f));

            string[] colTitles = { "后排", "中排", "前排" };
            for (int c = 0; c < 3; c++)
            {
                float cx = -208f + c * 208f;
                ForestUiWidgets.MakeText("ColHdr_" + c, chalkGridOuter, colTitles[c], 17, new Color32(198, 228, 238, 192),
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(cx, 18f), new Vector2(192f, 26f), outline: true);
            }

            string[] rowNames = { "上路", "中路", "下路" };
            string[] colShortNames = { "后排", "中排", "前排" };
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    int slotIdx = r * 3 + c;
                    float tx = -208f + c * 208f;
                    float ty = -36f - r * 136f;

                    // 1:1 水世界超通透粉笔细线砖格（无沉重青色实心块！）
                    Image chalkCell = ForestUiWidgets.MakeSlicedImage($"ChalkCell_{r}_{c}", chalkGridOuter,
                        ForestComicUiSkin.FormationTileChalk, Color.white,
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(tx, ty), new Vector2(196f, 128f), true);
                    _tfTileFrames[slotIdx] = chalkCell;
                    chalkCell.gameObject.AddComponent<Button>().onClick.AddListener(() => OnTacticalGridTileClicked(slotIdx));

                    // 1:1 水世界图3 已部署英雄脚下极简明黄空心圆角线框（彻底取代模糊绿黄光圈！）
                    Image yellowBox = ForestUiWidgets.MakeSlicedImage("OccupiedYellowRim", chalkCell.transform,
                        ForestComicUiSkin.FormationTileOutlineYellow, Color.white,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 14f), new Vector2(142f, 84f), false);
                    yellowBox.raycastTarget = false;
                    _wwTfTileYellowBorders[slotIdx] = yellowBox.gameObject;

                    _tfTileLaneHints[slotIdx] = ForestUiWidgets.MakeText("LaneHint", chalkCell.transform,
                        $"{rowNames[r]}·{colShortNames[c]}", 12, new Color32(138, 188, 212, 180),
                        TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(8f, -6f), new Vector2(94f, 20f), outline: false);
                    _tfTileLaneHints[slotIdx].gameObject.SetActive(false);

                    Image buffBg = ForestUiWidgets.MakeSlicedImage("BuffTag", chalkCell.transform,
                        ForestComicUiSkin.BtnOrange, Color.white,
                        new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-4f, -4f), new Vector2(76f, 20f), false);
                    _tfTileBuffGos[slotIdx] = buffBg.gameObject;
                    _tfTileBuffBgs[slotIdx] = buffBg;
                    _tfTileBuffTxts[slotIdx] = ForestUiWidgets.MakeText("Txt", buffBg.transform, "", 11,
                        Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
                    _tfTileBuffGos[slotIdx].SetActive(false);

                    // 接地软影 + 1.25× 大号居中手绘全身英雄（头部自然破出黄框顶部，立体感十足！）
                    RectTransform shRt = ForestUiWidgets.MakeRect("BootShadow", chalkCell.transform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 24f), new Vector2(96f, 18f));
                    Image shImg = shRt.gameObject.AddComponent<Image>();
                    shImg.sprite = ForestComicUiSkin.WhiteSoftCircle;
                    shImg.preserveAspect = false;
                    shImg.color = new Color(0.03f, 0.06f, 0.12f, 0.52f);
                    shImg.raycastTarget = false;
                    _wwTfTileShadows[slotIdx] = shImg;

                    RectTransform pBox = ForestUiWidgets.MakeRect("HeroFigureBox", chalkCell.transform,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.05f),
                        new Vector2(0f, 20f), new Vector2(142f, 134f));
                    _tfTilePortraitBoxes[slotIdx] = pBox.gameObject;

                    var breather = pBox.gameObject.AddComponent<WwHeroIdleBreather>();
                    breather.baseAnchoredPos = new Vector2(0f, 20f);
                    breather.phaseOffset = slotIdx * 0.85f;
                    breather.hopHeight = 9f;
                    _wwTfTileBreathers[slotIdx] = breather;

                    RectTransform figImgRt = ForestUiWidgets.Stretch("FullBody", pBox);
                    Image figImg = figImgRt.gameObject.AddComponent<Image>();
                    figImg.sprite = GetEconArt("fullbody_dachui", ForestComicUiSkin.GetArt("bust_dachui"));
                    figImg.preserveAspect = true;
                    figImg.raycastTarget = false;
                    _tfTileBusts[slotIdx] = figImg;

                    _wwTfTileFactionIcons[slotIdx] = ForestUiWidgets.MakeIcon("Fac", chalkCell.transform,
                        GetFactionCrestSprite(HeroFaction.IronGuard), new Vector2(10f, -8f), new Vector2(22f, 22f),
                        anchor: new Vector2(0f, 1f));

                    _tfTileRoles[slotIdx] = ForestUiWidgets.MakeText("HeroMiniName", chalkCell.transform, "", 12,
                        ForestComicUiSkin.AccentGold, TextAnchor.UpperLeft,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(31f, -6f), new Vector2(68f, 20f), outline: true);
                    _tfTileRoles[slotIdx].gameObject.SetActive(false);

                    // 1:1 水世界图3：明黄框底边居中粗描边白字 `5级`
                    _tfTileNames[slotIdx] = ForestUiWidgets.MakeText("HeroLvTag", chalkCell.transform, "1级", 23,
                        Color.white, TextAnchor.LowerCenter,
                        new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 0f), new Vector2(0f, 28f), outline: true);

                    _tfTileEmptyTxts[slotIdx] = ForestUiWidgets.MakeText("EmptyHint", chalkCell.transform, "", 16,
                        new Color32(138, 252, 182, 235), TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(-12f, -12f), outline: true);
                    _tfTileEmptyTxts[slotIdx].gameObject.SetActive(false);

                    Image selBrk = ForestUiWidgets.MakeSlicedImage("SelBrackets", chalkCell.transform,
                        ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                        Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), false);
                    _wwTfTileBrackets[slotIdx] = selBrk.gameObject;
                    selBrk.gameObject.SetActive(false);

                    Button rmBtn = ForestUiWidgets.MakeJellyButton("BtnRemove", chalkCell.transform, ForestComicUiSkin.BtnRed, "×", 15,
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-4f, 4f), new Vector2(28f, 26f),
                        () => OnTacticalTileRemoveClicked(slotIdx), out _);
                    _tfTileRemoveGos[slotIdx] = rmBtn.gameObject;
                    _tfTileRemoveGos[slotIdx].SetActive(false);
                }
            }

            // 黑板左下极简圆形【阵营光环】徽章（稳坐铆钉粉笔槽上方深色黑板区域，1:1 对标水世界图3！）
            RectTransform auraBtnRt = ForestUiWidgets.MakeRect("BtnFactionAuraBadge", boardStageRt,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(26f, 54f), new Vector2(96f, 114f));
            _wwTfAuraCircleBg = ForestUiWidgets.MakeIcon("CircleBg", auraBtnRt,
                ForestComicUiSkin.CircleActionRing, new Vector2(0f, 14f), new Vector2(84f, 84f), raycast: true);
            var auraBtn = _wwTfAuraCircleBg.gameObject.AddComponent<Button>();
            auraBtn.targetGraphic = _wwTfAuraCircleBg;
            ForestUiWidgets.AttachButtonFeedback(auraBtn, GameSfx.UiClick, haptic: true);
            auraBtn.onClick.AddListener(() =>
            {
                if (_wwFormationPickerPopup != null) _wwFormationPickerPopup.SetActive(false);
                bool show = !_wwFactionAuraPopup.activeSelf;
                if (show) RefreshFactionAuraPopup();
                _wwFactionAuraPopup.transform.SetAsLastSibling();
                _wwFactionAuraPopup.SetActive(show);
            });
            _wwTfAuraCrestImg = ForestUiWidgets.MakeIcon("AuraCrest", _wwTfAuraCircleBg.transform,
                GetFactionCrestSprite(HeroFaction.IronGuard), new Vector2(0f, 8f), new Vector2(36f, 36f));
            _wwTfAuraStateTxt = ForestUiWidgets.MakeText("State", _wwTfAuraCircleBg.transform, "未激活", 14,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), Vector2.zero, outline: true);
            _wwTfAuraSubLbl = ForestUiWidgets.MakeText("Sub", auraBtnRt, "阵营光环", 15,
                new Color32(236, 244, 255, 255), TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(8f, 24f), outline: true);

            _tfFormationSummaryTxt = ForestUiWidgets.MakeText("BoardMidSummary", boardStageRt,
                "", 14, new Color32(174, 232, 255, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 56f), new Vector2(448f, 66f), outline: true);
            _tfFormationSummaryTxt.gameObject.SetActive(false);

            // 黑板右下极简深靛方标【默认阵型】按钮（稳坐铆钉粉笔槽上方深色黑板区域！）
            Image fmtChipBg = ForestUiWidgets.MakeSlicedImage("BtnCurrentFormationChip", boardStageRt,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 54f), new Vector2(96f, 102f), true);
            var fmtBtn = fmtChipBg.gameObject.AddComponent<Button>();
            fmtBtn.targetGraphic = fmtChipBg;
            ForestUiWidgets.AttachButtonFeedback(fmtBtn, GameSfx.UiClick, haptic: true);
            fmtBtn.onClick.AddListener(() =>
            {
                if (_wwFactionAuraPopup != null) _wwFactionAuraPopup.SetActive(false);
                bool show = !_wwFormationPickerPopup.activeSelf;
                if (show) RefreshFormationPickerPopup();
                _wwFormationPickerPopup.transform.SetAsLastSibling();
                _wwFormationPickerPopup.SetActive(show);
            });
            _wwTfCurFmtChipIcon = ForestUiWidgets.MakeIcon("FmtChipIco", fmtChipBg.transform,
                GetEconArt("ico_fmt_default", ForestComicUiSkin.GetUiArt("ww_xp_star")),
                new Vector2(0f, 11f), new Vector2(62f, 62f));
            _wwTfCurFmtChipNameTxt = ForestUiWidgets.MakeText("FmtName", fmtChipBg.transform, "默认阵型", 14,
                Color.white, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 5f), new Vector2(-6f, 22f), outline: true);
            _wwTfCurFmtChipNameTxt.enableWordWrapping = false;
            _wwTfCurFmtChipNameTxt.enableAutoSizing = true;
            _wwTfCurFmtChipNameTxt.fontSizeMin = 11;
            _wwTfCurFmtChipNameTxt.fontSizeMax = 14;

            // --- B. 下半屏纯正水世界浅雾薰衣草选人区 (#CCD5F8，零刺眼白框、零冗余说明行！) ---
            Image lowerRosterPanel = ForestUiWidgets.MakeSlicedImage("LowerLavenderSheet", rootRt,
                ForestComicUiSkin.SolidWhite, new Color32(204, 213, 248, 255),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, lowerPanelH + _bottomSafePad), true);

            // 上缘极简深墨分割线
            ForestUiWidgets.MakeSlicedImage("RosterTopInkLine", lowerRosterPanel.transform,
                ForestComicUiSkin.SolidWhite, new Color32(24, 30, 52, 240),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 4f), false);

            // 左上紧凑方正阵营筛选托盘 ([所有] [铁卫团] [山林盟] [废土科工])
            Image filterTray = ForestUiWidgets.MakeSlicedImage("FactionFilterTray", lowerRosterPanel.transform,
                ForestComicUiSkin.WwStoneTray, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 2f), new Vector2(326f, 56f), true);

            string[] tfFilterLabels = { "所有", "", "", "" };
            for (int f = 0; f < 4; f++)
            {
                int fIdx = f;
                float fx = 14f + f * 76f;
                Image fTab = ForestUiWidgets.MakeSlicedImage("TfFacTab_" + f, filterTray.transform,
                    ForestComicUiSkin.WwTabIdle, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(fx, 0f), new Vector2(68f, 44f), true);
                _wwTfFilterTabImgs[f] = fTab;
                fTab.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _wwTfFactionFilterIdx = fIdx;
                    RefreshTacticalFormationModal();
                });

                if (f == 0)
                {
                    _wwTfFilterTabLbls[f] = ForestUiWidgets.MakeText("Lbl", fTab.transform, tfFilterLabels[f], 17,
                        ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
                }
                else
                {
                    ForestUiWidgets.MakeIcon("Crest", fTab.transform,
                        GetFactionCrestSprite((HeroFaction)(f - 1)), Vector2.zero, new Vector2(32f, 32f));
                }
            }

            // 选中状态轻量动态提示（仅选中换位时浮在右侧，平时隐藏绝不堆废话！）
            _tfRosterHintTxt = ForestUiWidgets.MakeText("RosterSwapHint", lowerRosterPanel.transform,
                "", 15, new Color32(46, 56, 108, 255),
                TextAnchor.MiddleRight, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -14f), new Vector2(-346f, 28f), outline: false);
            SetOutlineEnabled(_tfRosterHintTxt, false);

            // 横向英雄头像池（紧致大头卡 + 上阵压暗居中粗绿勾，1:1 对标水世界图3！）
            _wwTfRosterScrollContentRt = MakeHorizontalScrollArea("TfHeroRosterScroll", lowerRosterPanel.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -66f), new Vector2(716f, 170f), 716f);

            for (int i = 0; i < MaxHeroUiSlots; i++)
            {
                int hIdx = i;
                float hx = 10f + i * 130f;

                RectTransform cardWrap = ForestUiWidgets.MakeRect("RosHeroWrap_" + i, _wwTfRosterScrollContentRt,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(hx, -4f), new Vector2(120f, 160f));
                _tfRosterCards[i] = cardWrap.gameObject;

                Image sqFrame = ForestUiWidgets.MakeSlicedImage("PortraitSquare", cardWrap,
                    ForestComicUiSkin.ClippedCardPurple, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(118f, 118f), true);
                _tfRosterFrames[i] = sqFrame;
                _wwTfRosterPortraitFrames[i] = sqFrame;
                sqFrame.gameObject.AddComponent<Button>().onClick.AddListener(() => OnRosterHeroCardClicked(hIdx));

                Image pMask = ForestUiWidgets.MakeSlicedImage("Mask", sqFrame.transform, null, new Color(1f, 1f, 1f, 0.04f),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f), false);
                pMask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                _tfRosterBusts[i] = ForestUiWidgets.MakeIcon("Bust", pMask.transform,
                    ForestComicUiSkin.GetArt("bust_dachui"), new Vector2(0f, -4f), new Vector2(108f, 108f));

                // 右上阵营微章 + 职业微章
                _wwTfRosterFactionIcons[i] = ForestUiWidgets.MakeIcon("FacIco", sqFrame.transform,
                    GetFactionCrestSprite(HeroFaction.IronGuard), new Vector2(-30f, -6f), new Vector2(22f, 22f),
                    anchor: new Vector2(1f, 1f));
                _wwTfRosterRoleIcons[i] = ForestUiWidgets.MakeIcon("RoleIco", sqFrame.transform,
                    GetRoleMiniSprite(HeroCombatRole.Guardian), new Vector2(-6f, -6f), new Vector2(22f, 22f),
                    anchor: new Vector2(1f, 1f));

                // 1:1 水世界图3：已上阵醒目居中明绿粗勾（搭配压暗头像一眼分清是否上阵！）
                Image bigChk = ForestUiWidgets.MakeIcon("DeployedGreenCheck", sqFrame.transform,
                    ForestComicUiSkin.GetUiArt("ww_check_green"), Vector2.zero, new Vector2(54f, 54f));
                _wwTfRosterGreenChecks[i] = bigChk.gameObject;

                Image rBrk = ForestUiWidgets.MakeSlicedImage("SelBrackets", sqFrame.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f), false);
                _wwTfRosterBrackets[i] = rBrk.gameObject;

                _tfRosterNames[i] = ForestUiWidgets.MakeText("Name", cardWrap, "大锤 1级", 18,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -124f), new Vector2(10f, 28f), outline: false);
                SetOutlineEnabled(_tfRosterNames[i], false);

                _tfRosterRoles[i] = ForestUiWidgets.MakeText("Role", cardWrap, "", 13,
                    ForestComicUiSkin.InkMuted, TextAnchor.UpperCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -148f), new Vector2(8f, 20f), outline: false);
                _tfRosterRoles[i].gameObject.SetActive(false);

                _tfRosterPowers[i] = ForestUiWidgets.MakeText("Pwr", cardWrap, "", 13,
                    ForestComicUiSkin.AccentGreen, TextAnchor.UpperCenter,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -166f), new Vector2(8f, 20f), outline: false);
                _tfRosterPowers[i].gameObject.SetActive(false);
            }

            // 底部沉稳深炭蓝操作条（104px + _bottomSafePad，完全复刻水世界图3底部清爽排版！）
            Image botSlate = ForestUiWidgets.MakeSlicedImage("BottomFormationBar", lowerRosterPanel.transform,
                ForestComicUiSkin.SolidWhite, new Color32(48, 54, 72, 255),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 104f + _bottomSafePad), true);
            ForestUiWidgets.MakeSlicedImage("BotTopEdge", botSlate.transform,
                ForestComicUiSkin.SolidWhite, new Color32(28, 34, 48, 255),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), false);

            MakeWwBackRedButton(botSlate.transform, OpenStagePosterModal, new Vector2(18f, 14f + _bottomSafePad), new Vector2(96f, 74f));

            ForestUiWidgets.MakeText("AutoSaveHint", botSlate.transform, "自动保存布阵结果", 17,
                new Color32(194, 206, 232, 232), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(130f, _bottomSafePad * 0.5f), new Vector2(210f, 0f), outline: true);

            // 右下精致小方钮【推荐阵容】+ 亮绿【开战】
            Image recSq = ForestUiWidgets.MakeSlicedImage("BtnAutoDeploy", botSlate.transform,
                ForestComicUiSkin.WwTabIdle, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-180f, 14f + _bottomSafePad), new Vector2(102f, 76f), true);
            var recBtn = recSq.gameObject.AddComponent<Button>();
            recBtn.targetGraphic = recSq;
            ForestUiWidgets.AttachButtonFeedback(recBtn, GameSfx.UiClick, haptic: true);
            recBtn.onClick.AddListener(() =>
            {
                _sim.AutoDeployRecommendedFormation();
                _selectedFormationHeroIdx = -1;
                RefreshTacticalFormationModal();
                SpawnScreenCenterBanner("已按阵营共鸣与职业职责自动排布最优阵容！");
            });
            ForestUiWidgets.MakeIcon("RecIco", recSq.transform, ForestComicUiSkin.GetUiArt("ww_xp_star"),
                new Vector2(0f, 12f), new Vector2(36f, 36f));
            TextMeshProUGUI recBtnLbl = ForestUiWidgets.MakeText("Lbl", recSq.transform, "推荐阵容", 15,
                ForestComicUiSkin.InkDark, TextAnchor.LowerCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(-4f, 22f), outline: false);
            SetOutlineEnabled(recBtnLbl, false);

            ForestUiWidgets.MakeJellyButton("BtnSaveAndFight", botSlate.transform, ForestComicUiSkin.BtnGreen, "一键开战", 22,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 14f + _bottomSafePad), new Vector2(150f, 76f),
                StartWaveDefenseBattle, out _);

            // 叠加浮窗 1：【阵营光环】三档规则说明卡
            BuildFactionAuraPopupOverlay(rootRt);
            // 叠加浮窗 2：【战术阵型图谱】6 套收集+上阵选择器
            BuildFormationPickerPopupOverlay(rootRt);

            _tacticalFormationModal.SetActive(false);
        }

        void BuildFactionAuraPopupOverlay(Transform tfRoot)
        {
            RectTransform maskRt = ForestUiWidgets.Stretch("FactionAuraPopup", tfRoot);
            var mImg = maskRt.gameObject.AddComponent<Image>();
            mImg.color = new Color32(10, 16, 28, 128);
            mImg.raycastTarget = true;
            maskRt.gameObject.AddComponent<Button>().onClick.AddListener(() => _wwFactionAuraPopup.SetActive(false));
            _wwFactionAuraPopup = maskRt.gameObject;

            Image outer = ForestUiWidgets.MakeSlicedImage("Outer", maskRt, ForestComicUiSkin.DialogOuter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(560f, 382f), true);
            Image sheet = ForestUiWidgets.MakeSlicedImage("Sheet", outer.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f), false);

            _wwAuraPopupHdrTxt = ForestUiWidgets.MakeText("Hdr", sheet.transform, "同阵营协同光环", 23, ForestComicUiSkin.InkDark,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-24f, 34f), outline: false);
            SetOutlineEnabled(_wwAuraPopupHdrTxt, false);

            _wwAuraPopupCountTxt = ForestUiWidgets.MakeText("Cnts", sheet.transform, "", 16, ForestComicUiSkin.AccentPurple,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -48f), new Vector2(-24f, 26f), outline: false);
            SetOutlineEnabled(_wwAuraPopupCountTxt, false);

            ForestUiWidgets.MakeSlicedImage("Div", sheet.transform, null, ForestComicUiSkin.DividerLine,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(-36f, 2f), false);

            Color32[] starTints =
            {
                new Color32(86, 168, 255, 255),
                new Color32(204, 98, 255, 255),
                new Color32(255, 196, 56, 255),
            };
            string[] tierRules =
            {
                "上阵 2 名同阵营英雄：全队生命、攻击、技能强度 +10%（2+2双阵营共鸣 +18%）",
                "上阵 3 名同阵营史诗及以上英雄：全队生命、攻击、技能强度 +15%",
                "上阵 3 名同阵营传说（或 3★ 觉醒）英雄：全队生命、攻击、技能强度 +25%",
            };
            for (int t = 0; t < 3; t++)
            {
                float ry = -96f - t * 84f;
                Image starIco = ForestUiWidgets.MakeIcon("Star_" + t, sheet.transform,
                    ForestComicUiSkin.GetUiArt("ww_xp_star"), new Vector2(36f, ry - 24f), new Vector2(32f, 32f),
                    anchor: new Vector2(0f, 1f));
                starIco.color = starTints[t];

                _wwAuraPopupTierTxts[t] = ForestUiWidgets.MakeText("Rule_" + t, sheet.transform, tierRules[t], 18,
                    ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(64f, ry), new Vector2(-84f, 68f), outline: false);
                SetOutlineEnabled(_wwAuraPopupTierTxts[t], false);
                _wwAuraPopupTierTxts[t].lineSpacing = 1.2f;
            }

            _wwFactionAuraPopup.SetActive(false);
        }

        void BuildFormationPickerPopupOverlay(Transform tfRoot)
        {
            RectTransform maskRt = ForestUiWidgets.Stretch("FormationPickerPopup", tfRoot);
            var mImg = maskRt.gameObject.AddComponent<Image>();
            mImg.color = new Color32(10, 16, 28, 148);
            mImg.raycastTarget = true;
            maskRt.gameObject.AddComponent<Button>().onClick.AddListener(() => _wwFormationPickerPopup.SetActive(false));
            _wwFormationPickerPopup = maskRt.gameObject;

            Image outer = ForestUiWidgets.MakeSlicedImage("Card", maskRt, ForestComicUiSkin.BattleGlassPanel, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(636f, 772f), true);

            ForestUiWidgets.MakeText("Hdr", outer.transform, "战术阵型图谱", 26, ForestComicUiSkin.InkHeaderLight,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(-80f, 38f), outline: true);
            ForestUiWidgets.MakeJellyButton("CloseFmtPop", outer.transform, ForestComicUiSkin.BtnRed, "×", 24,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(42f, 42f),
                () => _wwFormationPickerPopup.SetActive(false), out _);

            _wwFmtPopupGlobalPctTxt = ForestUiWidgets.MakeText("GlobalPct", outer.transform,
                "已收集图谱全局永久加成：全英雄三维 +0%", 15, ForestComicUiSkin.AccentGold,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -52f), new Vector2(-32f, 26f), outline: true);

            Image body = ForestUiWidgets.MakeSlicedImage("Sheet", outer.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -84f), new Vector2(604f, 668f), false);

            for (int i = 0; i < 6; i++)
            {
                TacticalFormationId fmt = (TacticalFormationId)i;
                float ry = -10f - i * 108f;
                Image row = ForestUiWidgets.MakeSlicedImage("FmtRow_" + i, body.transform,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, ry), new Vector2(580f, 100f), false);
                _wwFmtRowBgs[i] = row;

                Image chipCard = ForestUiWidgets.MakeSlicedImage("ChipCard", row.transform,
                    ForestComicUiSkin.ClippedCardPurple, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(12f, 0f), new Vector2(76f, 76f), false);
                _wwFmtRowIcons[i] = ForestUiWidgets.MakeIcon("Ico", chipCard.transform,
                    GetEconArt("ico_fmt_default"), Vector2.zero, new Vector2(58f, 58f));

                _wwFmtRowNames[i] = ForestUiWidgets.MakeText("Name", row.transform, "默认防线阵", 18,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(0.55f, 1f), new Vector2(0f, 1f),
                    new Vector2(100f, -10f), new Vector2(0f, 26f), outline: false);
                SetOutlineEnabled(_wwFmtRowNames[i], false);

                _wwFmtRowCollectTxts[i] = ForestUiWidgets.MakeText("ColBonus", row.transform, "收集三维+2%", 14,
                    ForestComicUiSkin.AccentPurple, TextAnchor.UpperRight,
                    new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-138f, -12f), new Vector2(0f, 24f), outline: false);
                SetOutlineEnabled(_wwFmtRowCollectTxts[i], false);

                _wwFmtRowSlotDescs[i] = ForestUiWidgets.MakeText("SlotDesc", row.transform, "", 14,
                    ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(100f, 10f), new Vector2(-234f, 44f), outline: false);
                SetOutlineEnabled(_wwFmtRowSlotDescs[i], false);

                Button selBtn = ForestUiWidgets.MakeJellyButton("BtnUseFmt_" + i, row.transform,
                    ForestComicUiSkin.BtnBlue, "启 用", 17,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(114f, 50f),
                    () => OnFormationButtonClicked(fmt), out _wwFmtRowBtnLbls[i]);
                _wwFmtRowBtnImgs[i] = selBtn.GetComponent<Image>();
            }

            _wwFormationPickerPopup.SetActive(false);
        }

        // ---------------------------------------------------------------------
        // 3. 【独立策略战场 HUD】（1:1 对标水世界图5：零青蓝外框、自然融入场景、单行低矮底部绝技槽）
        // ---------------------------------------------------------------------
        void BuildArenaCombatHudLayer()
        {
            _waveCombatHud = ForestUiWidgets.Stretch("TacticalArenaCombatHud", _canvasRt).gameObject;
            float topRowY = -14f - _topSafePad;

            // 左上精致低调深炭方钮：撤退 + 静音（零刺眼大红大蓝块！）
            Image exitSq = ForestUiWidgets.MakeSlicedImage("BtnRetreatArena", _waveCombatHud.transform,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, topRowY), new Vector2(54f, 42f), true);
            var exitBtn = exitSq.gameObject.AddComponent<Button>();
            exitBtn.targetGraphic = exitSq;
            ForestUiWidgets.AttachButtonFeedback(exitBtn, GameSfx.UiClick, haptic: true);
            exitBtn.onClick.AddListener(RetreatArenaToCamp);
            ForestUiWidgets.MakeText("Lbl", exitSq.transform, "撤退", 15,
                new Color32(255, 198, 192, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            RectTransform combatAudioRt = AttachCompactAudioButton(_waveCombatHud.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(74f, topRowY), new Vector2(44f, 42f), showSubLabel: false);
            var combatAudioBg = combatAudioRt != null ? combatAudioRt.GetComponent<Image>() : null;
            if (combatAudioBg != null)
            {
                combatAudioBg.sprite = ForestComicUiSkin.BattleDarkSquareBtn;
                combatAudioBg.color = Color.white;
            }

            // 顶中极简无框粗描边关卡号（对标水世界「第17关」，彻底告别青蓝药丸条！）
            _wcStageNumTxt = ForestUiWidgets.MakeText("StageNumTop", _waveCombatHud.transform, "第 1 关", 28,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, topRowY - 2f), new Vector2(220f, 40f), outline: true);

            // 无框透明对称 VS 战况容器（严格避让微信右上角胶囊，让场景树林/建筑完整透出！）
            float vsBarTop = Mathf.Min(-(_capsuleClearPad + 4f), -64f - _topSafePad);
            RectTransform vsBar = ForestUiWidgets.MakeRect("SymmetricVsBar", _waveCombatHud.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, vsBarTop), new Vector2(716f, 128f));

            // Row 1: 左右对称半透暗渐变战力条 + 拳头战力标（右实左淡 / 左实右淡）
            Image pwrStripL = ForestUiWidgets.MakeSlicedImage("PwrStripL", vsBar,
                ForestComicUiSkin.BattleGradientStripL, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, 0f), new Vector2(252f, 32f), false);
            pwrStripL.type = Image.Type.Simple;
            ForestUiWidgets.MakeIcon("PwrFistL", pwrStripL.transform,
                ForestComicUiSkin.GetUiArt("ww_badge_power_fist"),
                new Vector2(-22f, 0f), new Vector2(28f, 28f), anchor: new Vector2(1f, 0.5f));
            _wcTeamPowerTxt = ForestUiWidgets.MakeText("TeamPwr", pwrStripL.transform, "4253", 22,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleRight,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(-46f, 0f), outline: true);

            Image pwrStripR = ForestUiWidgets.MakeSlicedImage("PwrStripR", vsBar,
                ForestComicUiSkin.BattleGradientStripR, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, 0f), new Vector2(252f, 32f), false);
            pwrStripR.type = Image.Type.Simple;
            ForestUiWidgets.MakeIcon("PwrFistR", pwrStripR.transform,
                ForestComicUiSkin.GetUiArt("ww_badge_power_fist"),
                new Vector2(22f, 0f), new Vector2(28f, 28f), anchor: new Vector2(0f, 0.5f));
            _wcEnemyTitleTxt = ForestUiWidgets.MakeText("EnemyPwr", pwrStripR.transform, "3350", 22,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(24f, 0f), new Vector2(-46f, 0f), outline: true);

            // Row 2: 紧致对称 5v6 小头像阵 + 中央无框漫画斜体大字 VS
            for (int i = 0; i < 5; i++)
            {
                float cx = -56f - i * 44f;
                Image chipFr = ForestUiWidgets.MakeSlicedImage("VsHeroChip_" + i, vsBar,
                    ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(cx, -34f), new Vector2(40f, 40f), false);
                _wcVsHeroChipGos[i] = chipFr.gameObject;
                _wcVsHeroChipFrames[i] = chipFr;
                Image msk = ForestUiWidgets.MakeSlicedImage("Msk", chipFr.transform, ForestComicUiSkin.RoundedMask, new Color(1f, 1f, 1f, 0.08f),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f), false);
                msk.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                _wcVsHeroChipIcons[i] = ForestUiWidgets.MakeIcon("Ico", msk.transform,
                    ForestComicUiSkin.GetArt("bust_dachui"), Vector2.zero, new Vector2(34f, 34f));
                _wcVsHeroChipIcons[i].preserveAspect = true;
                chipFr.gameObject.SetActive(false);
            }

            for (int i = 0; i < 6; i++)
            {
                float cx = 56f + i * 44f;
                Image chipFr = ForestUiWidgets.MakeSlicedImage("VsEnemyChip_" + i, vsBar,
                    ForestComicUiSkin.ClippedCardRed, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(cx, -34f), new Vector2(40f, 40f), false);
                _wcVsEnemyChipGos[i] = chipFr.gameObject;
                _wcVsEnemyChipFrames[i] = chipFr;
                Image msk = ForestUiWidgets.MakeSlicedImage("Msk", chipFr.transform, ForestComicUiSkin.RoundedMask, new Color(1f, 1f, 1f, 0.08f),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f), false);
                msk.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                _wcVsEnemyChipIcons[i] = ForestUiWidgets.MakeIcon("Ico", msk.transform,
                    ForestComicUiSkin.GetUiArt("ww_dock_battle"), Vector2.zero, new Vector2(36f, 36f));
                _wcVsEnemyChipIcons[i].preserveAspect = true;
                chipFr.gameObject.SetActive(false);
            }

            TextMeshProUGUI vsTxt = ForestUiWidgets.MakeText("VsTxt", vsBar, "VS", 34, Color.white,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -31f), new Vector2(72f, 44f), outline: true);
            vsTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;

            // Row 3: 纤细精致绿/红对称总血条（内嵌靠中极简总血量数字，彻底告别厚重方条！）
            Image teamHpBg = ForestUiWidgets.MakeRoundedProgressBar("TeamHpBg", vsBar,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -78f), new Vector2(286f, 18f),
                new Color32(82, 212, 86, 255), out _wcTeamHpFill, innerPad: 2f);
            _wcTeamHpTxt = ForestUiWidgets.MakeText("Val", teamHpBg.transform, "1812", 14, Color.white,
                TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(-6f, 0f), new Vector2(-12f, 4f), outline: true);

            Image enemyHpBg = ForestUiWidgets.MakeRoundedProgressBar("EnemyHpBg", vsBar,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -78f), new Vector2(286f, 18f),
                new Color32(236, 72, 78, 255), out _wcEnemyHpFill, innerPad: 2f, fillOrigin: Image.OriginHorizontal.Right);
            _wcEnemyHpTxt = ForestUiWidgets.MakeText("Val", enemyHpBg.transform, "522", 14, Color.white,
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(6f, 0f), new Vector2(-12f, 4f), outline: true);

            // Row 4: 血条下方居中极简深黑圆角倒计时胶囊 (`01:24`)
            Image timerPill = ForestUiWidgets.MakeSlicedImage("StageTimerPill", vsBar,
                ForestComicUiSkin.SlimDarkPill, new Color32(18, 22, 32, 228),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -100f), new Vector2(114f, 26f), false);
            _wcStageTimerTxt = ForestUiWidgets.MakeText("Txt", timerPill.transform, "01:30", 17,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            // === 底部单行低矮木墙融合控制带（彻底砍掉 188px 丑蓝大卡与第二排悬空花哨按钮！） ===
            float botRowY = 14f + _bottomSafePad;

            // 左下：5秒内无框白字「5秒后可跳过战斗」，5秒后切换为精致暖琥珀小胶囊「跳过 ▶」
            Image skipBg = ForestUiWidgets.MakeSlicedImage("BtnSkipBattle", _waveCombatHud.transform,
                ForestComicUiSkin.BattleDarkSquareBtn, new Color(1f, 1f, 1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(16f, botRowY + 18f), new Vector2(140f, 48f), true);
            _wcSkipBtnImg = skipBg;
            _wcSkipBtn = skipBg.gameObject.AddComponent<Button>();
            _wcSkipBtn.targetGraphic = skipBg;
            ForestUiWidgets.AttachButtonFeedback(_wcSkipBtn, GameSfx.UiClick, haptic: true);
            _wcSkipBtn.onClick.AddListener(OnSkipBattleClicked);
            _wcSkipLbl = ForestUiWidgets.MakeText("Lbl", skipBg.transform, "5秒后可跳过战斗", 16,
                Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 0f), outline: true);
            _wcSkipLbl.enableWordWrapping = false;
            _wcSkipLbl.enableAutoSizing = true;
            _wcSkipLbl.fontSizeMin = 12;
            _wcSkipLbl.fontSizeMax = 16;

            // 右下两枚紧凑精致深炭小方钮（[自动] + [2倍速]，1:1 对标水世界右下视觉克制！）
            Image autoSq = ForestUiWidgets.MakeSlicedImage("BtnAutoUlt", _waveCombatHud.transform,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-84f, botRowY + 10f), new Vector2(64f, 68f), true);
            _wcAutoBtnImg = autoSq;
            _wcAutoBtn = autoSq.gameObject.AddComponent<Button>();
            _wcAutoBtn.targetGraphic = autoSq;
            ForestUiWidgets.AttachButtonFeedback(_wcAutoBtn, GameSfx.UiClick, haptic: true);
            _wcAutoBtn.onClick.AddListener(() =>
            {
                if (_world != null && _world.Arena != null)
                    _world.Arena.AutoCastUlt = !_world.Arena.AutoCastUlt;
            });
            _wcAutoLbl = ForestUiWidgets.MakeText("Lbl", autoSq.transform, "自动\n开", 15,
                new Color32(138, 252, 168, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f), outline: true);
            _wcAutoLbl.richText = true;

            Image spdSq = ForestUiWidgets.MakeSlicedImage("BtnArenaSpeed", _waveCombatHud.transform,
                ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-14f, botRowY + 10f), new Vector2(64f, 68f), true);
            _wcSpeedBtnImg = spdSq;
            _wcSpeedBtn = spdSq.gameObject.AddComponent<Button>();
            _wcSpeedBtn.targetGraphic = spdSq;
            ForestUiWidgets.AttachButtonFeedback(_wcSpeedBtn, GameSfx.UiClick, haptic: true);
            _wcSpeedBtn.onClick.AddListener(() =>
            {
                if (_world != null && _world.Arena != null)
                    _world.Arena.ToggleSpeed();
            });
            _wcSpeedLbl = ForestUiWidgets.MakeText("Lbl", spdSq.transform, "1×\n倍速", 16,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f), outline: true);
            _wcSpeedLbl.richText = true;

            // 中央 5 枚紧凑暖炭木褐手操绝技头像槽（80×94，仅保留清晰头像 + 8px 怒气条 + 满怒「绝技!」上弹，自然融进木栅栏！）
            for (int i = 0; i < 5; i++)
            {
                int slotIdx = i;
                _wcBoundHeroIdxs[i] = -1;
                Image skCard = ForestUiWidgets.MakeSlicedImage("ArenaHeroCard_" + i, _waveCombatHud.transform,
                    ForestComicUiSkin.BattleCompactHeroCard, Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(-172f + i * 86f, botRowY), new Vector2(80f, 94f), true);
                _wcHeroCards[i] = skCard.gameObject;
                _wcHeroCardRts[i] = skCard.rectTransform;
                _wcHeroFrames[i] = skCard;
                skCard.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    int hIdx = _wcBoundHeroIdxs[slotIdx];
                    if (hIdx >= 0 && _world != null && _world.Arena != null)
                        _world.Arena.TryCastHeroUlt(hIdx);
                });

                Image pFrame = ForestUiWidgets.MakeSlicedImage("ClippedPortrait", skCard.transform,
                    ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -6f), new Vector2(68f, 66f), false);
                _wwWcPortraitFrames[i] = pFrame;

                Image msk = ForestUiWidgets.MakeSlicedImage("Mask", pFrame.transform, null, new Color(1f, 1f, 1f, 0.02f),
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f), false);
                msk.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                _wcHeroBusts[i] = ForestUiWidgets.MakeIcon("Bust", msk.transform,
                    ForestComicUiSkin.GetArt("bust_dachui"), new Vector2(0f, -2f), new Vector2(60f, 60f));

                ForestUiWidgets.MakeRoundedProgressBar("RageBg", skCard.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 7f), new Vector2(-12f, 11f),
                    new Color32(252, 184, 48, 255), out _wcHeroRageFills[i], innerPad: 1.5f);

                // 满怒上浮金色「绝技!」角标 + 亮金选中角框
                Image ultTag = ForestUiWidgets.MakeSlicedImage("UltReadyTag", skCard.transform,
                    ForestComicUiSkin.BtnOrange, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 4f), new Vector2(64f, 22f), false);
                ultTag.raycastTarget = false;
                ForestUiWidgets.MakeText("T", ultTag.transform, "绝技!", 13, Color.white,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
                _wcHeroUltReadyTagGos[i] = ultTag.gameObject;
                ultTag.gameObject.SetActive(false);

                Image ultBrk = ForestUiWidgets.MakeSlicedImage("UltBrackets", skCard.transform,
                    ForestComicUiSkin.SelectionCornerBrackets, Color.white,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), false);
                ultBrk.raycastTarget = false;
                _wwWcUltBrackets[i] = ultBrk.gameObject;
                ultBrk.gameObject.SetActive(false);

                // 清理旧冗余引用（置空保持刷新逻辑干净零堆砌）
                _wcHeroNames[i] = null;
                _wcHeroHpFills[i] = null;
                _wcHeroShieldFills[i] = null;
                _wcHeroHpTxts[i] = null;
                _wcHeroRageTxts[i] = null;
                _wcHeroActionBgs[i] = null;
                _wcHeroActionTxts[i] = null;
            }
            _waveCombatHud.SetActive(false);
        }

        // ---------------------------------------------------------------------
        // 4. 【挑战胜利 / 防线失守 结算页】（1:1 对标水世界图4：透视战场暗幕 + 全宽斜切横幅 + 破框全身MVP + 半透靛蓝奖励托盘）
        // ---------------------------------------------------------------------
        void BuildArenaResultSettlementModal()
        {
            _arenaResultModal = MakeModalMask("ArenaResultModal", 0.76f, null);
            var arMask = _arenaResultModal.GetComponent<Image>();
            if (arMask != null) arMask.color = new Color32(10, 14, 24, 198);

            // 克制暖金光晕（仅衬在左侧 MVP 英雄身后，绝不洗白整屏！）
            _arSunburst = ForestUiWidgets.MakeIcon("Sunburst", _arenaResultModal.transform,
                ForestComicUiSkin.Sunburst, new Vector2(-196f, 224f), new Vector2(360f, 360f));
            _arSunburst.color = new Color(1f, 0.88f, 0.56f, 0.40f);

            // 全宽漫画斜切胜利/战败横幅条（彻底告别丑青蓝圆角大框！）
            _arRibbonImg = ForestUiWidgets.MakeSlicedImage("DiagonalRibbon", _arenaResultModal.transform,
                ForestComicUiSkin.BattleDiagonalRibbon, new Color32(252, 42, 92, 255),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 224f), new Vector2(840f, 100f), false);
            _arRibbonImg.type = Image.Type.Simple;
            _arRibbonImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2.2f);

            _arRibbonTxt = ForestUiWidgets.MakeText("RibTxt", _arRibbonImg.transform, "挑战胜利", 48, Color.white,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(58f, 2f), new Vector2(420f, 76f), outline: true);
            _wwArBannerFallbackTxt = _arRibbonTxt;

            _arStageSubTxt = ForestUiWidgets.MakeText("StageSub", _arenaResultModal.transform, "第 1 关 · 山口游尸", 18,
                new Color32(246, 224, 152, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(58f, 152f), new Vector2(440f, 30f), outline: true);

            // --- 胜利主体（直接悬浮在暗透战场上，零外层厚重方壳！） ---
            _arVictoryRoot = ForestUiWidgets.Stretch("VictoryBody", _arenaResultModal.transform).gameObject;

            // 左侧破框大号全身手绘 MVP 英雄（站在斜切红带前方，1:1 对标水世界图4！）
            Image mvpShadow = ForestUiWidgets.MakeIcon("MvpGroundShadow", _arVictoryRoot.transform,
                ForestComicUiSkin.WhiteSoftCircle, new Vector2(-196f, 152f), new Vector2(138f, 26f));
            mvpShadow.color = new Color(0.02f, 0.04f, 0.08f, 0.62f);
            mvpShadow.preserveAspect = false;

            _arMvpFullBodyImg = ForestUiWidgets.MakeIcon("MvpFullBody", _arVictoryRoot.transform,
                GetEconArt("fullbody_dachui", ForestComicUiSkin.GetArt("bust_dachui")),
                new Vector2(-196f, 240f), new Vector2(216f, 224f));
            _arMvpFullBodyImg.preserveAspect = true;
            _arMvpBust = _arMvpFullBodyImg;

            ForestUiWidgets.MakeText("MvpBestLbl", _arVictoryRoot.transform, "本场最佳", 21,
                new Color32(116, 255, 114, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-196f, 126f), new Vector2(180f, 30f), outline: true);

            _arMvpNameTxt = ForestUiWidgets.MakeText("MvpName", _arVictoryRoot.transform, "大锤", 16,
                new Color32(236, 244, 255, 242), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-196f, 100f), new Vector2(240f, 24f), outline: true);
            _arMvpDmgTxt = _arMvpNameTxt;

            // 中央无框白字「奖励」+ 唯一深靛紫半透圆角托盘（零白底盒、零重复废话文案！）
            ForestUiWidgets.MakeText("RewardHdr", _arVictoryRoot.transform, "奖励", 28,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 46f), new Vector2(200f, 38f), outline: true);

            Image rwTray = ForestUiWidgets.MakeSlicedImage("RewardGlassTray", _arVictoryRoot.transform,
                ForestComicUiSkin.BattleGlassPanel, new Color32(142, 152, 226, 228),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -66f), new Vector2(624f, 178f), false);

            int[] defaultVicRarities = { 2, 4, 2, 3 };
            for (int r = 0; r < 4; r++)
            {
                float lx = -216f + r * 144f;
                Image lTile = ForestUiWidgets.MakeSlicedImage("VicLoot_" + r, rwTray.transform,
                    ForestComicUiSkin.GetClippedCard(defaultVicRarities[r]), Color.white,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(lx, 0f), new Vector2(126f, 126f), false);
                _wwArLootTiles[r] = lTile.gameObject;
                _wwArLootFrames[r] = lTile;
                _wwArLootIcons[r] = ForestUiWidgets.MakeIcon("Ico", lTile.transform,
                    GetEconResIcon(SurvRes.HeroExp), new Vector2(0f, 8f), new Vector2(76f, 76f));
                _wwArLootCounts[r] = ForestUiWidgets.MakeText("Cnt", lTile.transform, "+300", 22, Color.white,
                    TextAnchor.LowerRight, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(-8f, 6f), new Vector2(-12f, -8f), outline: true);
            }

            // 下方清爽双蓝钮：【返回】 + 【下一关】
            ForestUiWidgets.MakeJellyButton("BtnVictoryBackCamp", _arVictoryRoot.transform,
                ForestComicUiSkin.BtnBlue, "返 回", 24,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-128f, -214f), new Vector2(218f, 70f),
                ExitArenaAndCloseResult, out _);
            ForestUiWidgets.MakeJellyButton("BtnVictoryNextStage", _arVictoryRoot.transform,
                ForestComicUiSkin.BtnBlue, "下一关", 24,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(128f, -214f), new Vector2(218f, 70f),
                OnResultNextStageClicked, out _arNextStageBtnLbl);

            // 极简水世界同款勾选框：[☑ 自动闯关]（彻底取代 360px 巨大灰按钮！）
            RectTransform chkRow = ForestUiWidgets.MakeRect("BtnAutoChainToggle", _arVictoryRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -296f), new Vector2(210f, 48f));
            var chkHitImg = chkRow.gameObject.AddComponent<Image>();
            chkHitImg.color = new Color(0f, 0f, 0f, 0.004f);
            chkHitImg.raycastTarget = true;
            _arAutoChainBtnImg = chkHitImg;
            var chkBtn = chkRow.gameObject.AddComponent<Button>();
            chkBtn.targetGraphic = chkHitImg;
            ForestUiWidgets.AttachButtonFeedback(chkBtn, GameSfx.UiClick, haptic: true);
            chkBtn.onClick.AddListener(() =>
            {
                _sim.AutoChainNextStage = !_sim.AutoChainNextStage;
                if (_sim.AutoChainNextStage) _autoChainCountdown = 5.0f;
                RefreshArenaResultModalVisual();
            });

            _arAutoChainCheckImg = ForestUiWidgets.MakeIcon("CheckIcon", chkRow,
                ForestComicUiSkin.BattleCheckBoxOff, new Vector2(-56f, 0f), new Vector2(36f, 36f));
            _arAutoChainLbl = ForestUiWidgets.MakeText("CheckLbl", chkRow, "自动闯关", 22,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(138f, 38f), outline: true);

            // --- 战败破壁诊断卡（Top-2 瓶颈一键直达 + 视频 +20% 破壁再战，零青蓝大框！） ---
            _arDefeatRoot = ForestUiWidgets.Stretch("DefeatBody", _arenaResultModal.transform).gameObject;

            Image advPanel = ForestUiWidgets.MakeSlicedImage("DefeatGlassCard", _arDefeatRoot.transform,
                ForestComicUiSkin.BattleGlassPanel, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f), new Vector2(624f, 386f), false);

            ForestUiWidgets.MakeText("AdvHdr", advPanel.transform, "战力破壁诊断 · 推荐优先补强", 23,
                new Color32(255, 198, 128, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f), new Vector2(-24f, 32f), outline: true);

            _arDefeatAdviceTxt = ForestUiWidgets.MakeText("AdvBody", advPanel.transform, "", 14,
                new Color32(210, 224, 245, 220), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -50f), new Vector2(-36f, 24f), outline: false);

            for (int t = 0; t < 2; t++)
            {
                int tIdx = t;
                Image tipRow = ForestUiWidgets.MakeSlicedImage("DefeatTip_" + t, advPanel.transform,
                    ForestComicUiSkin.BattleDarkSquareBtn, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -82f - t * 104f), new Vector2(580f, 92f), false);
                _arDefeatTipRows[t] = tipRow.gameObject;

                _arDefeatTipTitles[t] = ForestUiWidgets.MakeText("T", tipRow.transform, "强化建议", 19,
                    Color.white, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f, -12f), new Vector2(-170f, 28f), outline: true);
                _arDefeatTipSubs[t] = ForestUiWidgets.MakeText("S", tipRow.transform, "具体增益说明", 15,
                    new Color32(204, 220, 248, 235), TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f, 12f), new Vector2(-170f, 34f), outline: false);

                ForestUiWidgets.MakeJellyButton("BtnTipGo_" + t, tipRow.transform,
                    ForestComicUiSkin.BtnBlue, "前往 ▶", 17,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(138f, 52f),
                    () =>
                    {
                        ForestSurvivalSim.QuestActionKind act = _arDefeatTipActions[tIdx];
                        ExitArenaAndCloseResult();
                        JumpByQuestAction(act);
                    }, out _arDefeatTipBtnLbls[t]);
            }

            Button adBuffBtn = ForestUiWidgets.MakeJellyButton("BtnDefeatAdBreak", advPanel.transform,
                ForestComicUiSkin.BtnOrange, "看视频 +20% 破壁增益并再战", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 64f),
                () =>
                {
                    if (_sim.DefeatBreakthroughBuffSec > 0f)
                    {
                        ExitArenaAndCloseResult();
                        StartWaveDefenseBattle();
                        return;
                    }
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.DefeatBreakthrough, "迎击战败-破壁增益",
                        () =>
                        {
                            SpawnScreenCenterBanner(_sim.ApplyAdDefeatBreakthrough());
                            ExitArenaAndCloseResult();
                            StartWaveDefenseBattle();
                        },
                        err => SpawnScreenCenterBanner(err));
                }, out _arDefeatAdBuffLbl);
            _arDefeatAdBuffBtnImg = adBuffBtn.GetComponent<Image>();

            ForestUiWidgets.MakeJellyButton("BtnDefeatBackCamp", _arDefeatRoot.transform,
                ForestComicUiSkin.BtnGrey, "返 回", 23,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-128f, -264f), new Vector2(218f, 70f),
                ExitArenaAndCloseResult, out _);
            ForestUiWidgets.MakeJellyButton("BtnDefeatAdjustFmt", _arDefeatRoot.transform,
                ForestComicUiSkin.BtnBlue, "重新布阵", 23,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(128f, -264f), new Vector2(218f, 70f),
                () => { ExitArenaAndCloseResult(); OpenTacticalFormationModal(); }, out _);

            _arenaResultModal.SetActive(false);
        }

        // =====================================================================
        // 策略战场交互与动态刷新逻辑
        // =====================================================================
        public void OpenWavePrepModal() => OpenStagePosterModal();

        public void OpenStagePosterModal()
        {
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            if (_wwPosterItemPopup != null) _wwPosterItemPopup.SetActive(false);
            ClearFloatingWorldToasts();
            if (_sim.GetDeployedHeroCount() <= 0)
                _sim.AutoDeployRecommendedFormation();
            RefreshStagePosterModal();
            _wavePrepModal.SetActive(true);
            ComicModalAnimator.PlayPopIn(_wavePrepModal, _wwStagePosterCardRt);
        }

        void OpenPosterRewardItemPopup(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= _wwSpLootEntries.Length) return;
            PosterRewardEntry e = _wwSpLootEntries[slotIdx];
            if (string.IsNullOrEmpty(e.title)) return;

            _wwPosterPopCard.sprite = ForestComicUiSkin.GetClippedCard(e.rarity0to5);
            _wwPosterPopIcon.sprite = e.icon;
            _wwPosterPopNameTxt.text = e.title;
            _wwPosterPopOwnTxt.text = e.ownText;
            _wwPosterPopDescTxt.text = e.desc;
            _wwPosterPopGoCb = e.onGo;

            _wwPosterItemPopup.transform.SetAsLastSibling();
            _wwPosterItemPopup.SetActive(true);
        }

        void OnClaimPatrolChestClicked() => ClaimPatrolChestWithOptionalDouble(doubleReward: false);

        void ClaimPatrolChestWithOptionalDouble(bool doubleReward)
        {
            if (_sim.TryClaimPatrolChest(out int heroExp, out int coins, out int books, out string sumMsg, doubleReward: doubleReward))
            {
                RefreshStagePosterModal();
                var rw = new List<(SurvRes res, int count, Sprite customIcon, string customLabel)>(3)
                {
                    (SurvRes.HeroExp, heroExp, GetEconResIcon(SurvRes.HeroExp), "英雄经验"),
                    (SurvRes.Wood, coins, ForestComicUiSkin.GetArt("ico_coin"), "营地铜币"),
                };
                if (books > 0)
                    rw.Add((SurvRes.SkillBook, books, GetEconResIcon(SurvRes.SkillBook), "战术技能书"));
                ShowCongratsRewardModal(doubleReward ? "哨卡巡逻 2× 翻倍收益领取" : "哨卡巡逻挂机收益领取", rw.ToArray());
            }
            else if (!string.IsNullOrEmpty(sumMsg))
            {
                SpawnScreenCenterBanner(sumMsg);
            }
        }

        void RefreshStagePosterModal()
        {
            int curStage = _sim.CurrentBattleStage;
            BattleStageSpec spec = _sim.GetBattleStageSpec(curStage);
            BattleActDef actDef = ForestSurvivalSim.GetBattleActDef(curStage);

            // 动态切换三幕全屏海报背景（第一幕 1~30 关完整叙事海报 crisis_horde_bg；二/三幕在荒野/工业战场上动态呈现英雄vs头目对峙！）
            int actIdx = Mathf.Clamp((curStage - 1) / ForestSurvivalSim.StagesPerAct, 0, 2);
            int actLocalStage = ((curStage - 1) % ForestSurvivalSim.StagesPerAct) + 1;
            bool isAct1NarrativePoster = actIdx == 0;
            string bgKey = actIdx == 0 ? "crisis_horde_bg" : (actIdx == 1 ? "battle_arena_bg_act2" : "battle_arena_bg_act3");
            if (_spPosterFullBgImg != null)
                _spPosterFullBgImg.sprite = ForestComicUiSkin.GetUiArt(bgKey, ForestComicUiSkin.GetUiArt("battle_arena_bg_act1"));

            if (_spLeadHeroFullImg != null && _spLeadHeroFullImg.transform.parent != null)
                _spLeadHeroFullImg.transform.parent.gameObject.SetActive(!isAct1NarrativePoster);

            if (!isAct1NarrativePoster)
            {
                // 选取我方战力最高上阵英雄立绘 + 当关头目
                HeroSpec leadHero = null;
                int bestPwr = -1;
                for (int sl = 0; sl < 9; sl++)
                {
                    int hIdx = _sim.FormationSlots[sl];
                    if (hIdx >= 0 && hIdx < _sim.Heroes.Count)
                    {
                        int p = _sim.CalcHeroCombatPower(hIdx, sl);
                        if (p > bestPwr) { bestPwr = p; leadHero = _sim.Heroes[hIdx]; }
                    }
                }
                if (leadHero == null && _sim.Heroes.Count > 0) leadHero = _sim.Heroes[0];
                if (_spLeadHeroFullImg != null && leadHero != null)
                    ApplyHeroFullBodySprite(_spLeadHeroFullImg, leadHero);

                Sprite enemyPreviewSp = null;
                string previewStrip = ForestSurvivalSim.GetHeadlineEnemyStripKeyForStage(curStage, out bool isBossStrip);
                Sprite[] previewFrames = ForestSpriteFlipbook.LoadStripFrames(previewStrip, 4, isBossStrip ? 384f : 256f, 0.08f);
                if (previewFrames != null && previewFrames.Length > 0 && previewFrames[0] != null)
                    enemyPreviewSp = previewFrames[0];
                if (_spBossIconImg != null)
                    _spBossIconImg.sprite = enemyPreviewSp ?? ForestComicUiSkin.GetUiArt("ww_dock_battle", ForestComicUiSkin.GetArt("dock_defense"));
            }

            // 顶部极简大标题 + 紧凑单行战力对比（彻底砍掉旧版 4 层蓝卡信息堆砌！）
            _spStageTitleTxt.text = spec.title;
            int myPwr = _sim.CalcDeployedSquadPower();
            int recPwr = Mathf.Max(1, spec.recommendedPower);
            string pwrHex = myPwr >= recPwr ? "#86EFAC" : (myPwr >= Mathf.RoundToInt(recPwr * 0.8f) ? "#FDE047" : "#FCA5A5");
            _spStageBadgeTxt.text = $"{actDef.actRoman} · 我方 <color={pwrHex}>{myPwr}</color>  VS  敌方 {recPwr}";

            if (_spStageSubTxt != null)
                _spStageSubTxt.text = spec.isBossStage
                    ? $"首领战 · Lv.{spec.enemyLevel} · {spec.enemyTotalCount}名敌军"
                    : $"{actDef.factionLabel} · Lv.{spec.enemyLevel} · {spec.enemyTotalCount}名敌军";

            // 中下方深炭蓝浮卡：目标进度条 + 4 张纯净切角奖励卡
            if (_spMilestoneTxt != null)
            {
                _spMilestoneTxt.text = !string.IsNullOrEmpty(spec.milestoneTag)
                    ? $"目标：{spec.milestoneTag}"
                    : $"目标：突破{actDef.actRoman} · {actDef.factionLabel}";
            }
            if (_spActProgFillImg != null)
                _spActProgFillImg.fillAmount = Mathf.Clamp01((float)actLocalStage / ForestSurvivalSim.StagesPerAct);
            if (_spActProgTxt != null)
                _spActProgTxt.text = $"{actLocalStage}/{ForestSurvivalSim.StagesPerAct}";

            // 右下【阵容】方钮绿色角标同步当前上阵人数
            int depCnt = _sim.GetDeployedHeroCount();
            int maxDep = _sim.GetMaxDeployHeroCount();
            if (_spFormationCntTxt != null)
                _spFormationCntTxt.text = $"{depCnt}/{maxDep}";

            // 绑定 4 张独立养成奖励卡 + 点击说明数据
            _wwSpLootEntries[0] = new PosterRewardEntry
            {
                icon = GetEconResIcon(SurvRes.HeroExp),
                rarity0to5 = 2,
                countText = $"+{FormatEconCount(spec.rewardHeroExp)}",
                title = "英雄经验",
                ownText = $"拥有:  {FormatEconCount(_sim.Get(SurvRes.HeroExp))}",
                desc = "用于提升英雄等级，支持 100% 免费无损重置。",
                onGo = () => OpenHeroModal(1),
            };

            _wwSpLootEntries[1] = new PosterRewardEntry
            {
                icon = GetEconResIcon(SurvRes.RecruitTicket),
                rarity0to5 = 4,
                countText = $"+{Mathf.Max(1, spec.rewardRecruitTickets)}",
                title = "招募卡",
                ownText = $"拥有:  {_sim.Get(SurvRes.RecruitTicket)}",
                desc = "用于在广播站中招募新英雄与专属拼图碎片。",
                onGo = OpenRadioRecruitModal,
            };

            bool firstClearPending = _sim.HordeWaveCleared < spec.stage;
            if (firstClearPending && spec.unlockFormationIdx >= 0)
            {
                TacticalFormationId fmt = (TacticalFormationId)spec.unlockFormationIdx;
                string fName = _sim.GetFormationName(fmt);
                int cPct = Mathf.RoundToInt(_sim.GetFormationCollectBonusFor(fmt) * 100f);
                _wwSpLootEntries[2] = new PosterRewardEntry
                {
                    icon = GetFormationChipSprite(_sim, fmt),
                    rarity0to5 = 3,
                    countText = "1",
                    title = $"阵型·{fName}",
                    ownText = $"拥有:  {(_sim.IsFormationUnlocked(fmt) ? 1 : 0)}",
                    desc = $"用于激活阵型【{fName}】。获取该阵型后，所有英雄生命、攻击、技能强度+{cPct}%。\n使用该阵型站位：{_sim.GetFormationSummary(fmt)}",
                    onGo = OpenTacticalFormationModal,
                };
            }
            else
            {
                _wwSpLootEntries[2] = new PosterRewardEntry
                {
                    icon = GetEconResIcon(SurvRes.SkillBook),
                    rarity0to5 = 2,
                    countText = $"+{Mathf.Max(1, spec.rewardSkillBooks)}",
                    title = "战术技能书",
                    ownText = $"拥有:  {_sim.Get(SurvRes.SkillBook)}",
                    desc = "用于在【英雄】属性页升级主被动技能等级。",
                    onGo = () => OpenHeroModal(1),
                };
            }

            if (firstClearPending && spec.unlockHeroIdx >= 0 && spec.unlockHeroIdx < _sim.Heroes.Count)
            {
                HeroSpec uh = _sim.Heroes[spec.unlockHeroIdx];
                int hIdx = spec.unlockHeroIdx;
                _wwSpLootEntries[3] = new PosterRewardEntry
                {
                    icon = ForestComicUiSkin.GetArt(uh.portraitKey, ForestComicUiSkin.GetArt("bust_dachui")),
                    rarity0to5 = uh.rarity == HeroRarity.Legendary ? 4 : 3,
                    countText = "整卡",
                    title = $"英雄·{uh.name}",
                    ownText = uh.unlocked ? "状态: 已入队" : "首通直接入队",
                    desc = $"首通本关立即免费招募【{ForestSurvivalSim.GetFactionName(uh.faction)}·{uh.name}】（{uh.roleTitle}）！",
                    onGo = () => OpenHeroDetailModal(hIdx, 0),
                };
            }
            else if (spec.rewardShardCount > 0 && spec.rewardShardHeroIdx >= 0 && spec.rewardShardHeroIdx < _sim.Heroes.Count)
            {
                HeroSpec sh = _sim.Heroes[spec.rewardShardHeroIdx];
                int sIdx = spec.rewardShardHeroIdx;
                _wwSpLootEntries[3] = new PosterRewardEntry
                {
                    icon = GetHeroJigsawShardSprite(sh),
                    rarity0to5 = sh.rarity == HeroRarity.Legendary ? 4 : (sh.rarity == HeroRarity.Epic ? 3 : 2),
                    countText = $"+{spec.rewardShardCount}",
                    title = $"{sh.name}碎片",
                    ownText = $"当前拥有:  {sh.shards}",
                    desc = $"用于英雄【{sh.name}】点亮星瓣与升星突破（集满10片可直接合成英雄）。",
                    onGo = () => OpenHeroDetailModal(sIdx, 1),
                };
            }
            else
            {
                _wwSpLootEntries[3] = new PosterRewardEntry
                {
                    icon = ForestComicUiSkin.GetArt("ico_coin"),
                    rarity0to5 = 1,
                    countText = $"+{spec.rewardCoins}",
                    title = "营地铜币",
                    ownText = $"拥有:  {_sim.Coins}",
                    desc = "用于新建与升级营地设施，或在山口行商处兑换招募卡。",
                    onGo = () => OpenQuickBuildList(showWarehouse: false),
                };
            }

            for (int r = 0; r < 4; r++)
            {
                _wwSpLootFrames[r].sprite = ForestComicUiSkin.GetClippedCard(_wwSpLootEntries[r].rarity0to5);
                _spRewardIcons[r].sprite = _wwSpLootEntries[r].icon;
                _spRewardTxts[r].text = _wwSpLootEntries[r].countText;
            }

            // 刷新右上角轻巧悬浮【巡逻挂机箱】徽标
            _sim.GetPatrolPendingRewards(out int patExp, out int patCoins, out int patBooks, out int patMins);
            bool patReady = patMins >= 1 && patExp > 0;
            if (_wwPatrolClaimLbl != null)
            {
                _wwPatrolClaimLbl.text = patReady ? "可领收益!" : "巡逻收益";
                _wwPatrolClaimLbl.color = patReady ? new Color32(138, 255, 168, 255) : ForestComicUiSkin.AccentGold;
            }
            if (_wwPatrolChestDotGo != null) _wwPatrolChestDotGo.SetActive(patReady);
            if (_wwPatrolChestAnim != null) _wwPatrolChestAnim.bobActive = patReady;
            if (_wwPatrolDoubleAdBtnGo != null)
                _wwPatrolDoubleAdBtnGo.SetActive(patReady && _sim.CanWatchAd(MoriAdPlacement.OfflineOrPatrolDouble, out _));
        }

        public void OpenTacticalFormationModal()
        {
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            if (_wwFactionAuraPopup != null) _wwFactionAuraPopup.SetActive(false);
            if (_wwFormationPickerPopup != null) _wwFormationPickerPopup.SetActive(false);
            ClearFloatingWorldToasts();
            if (_sim.GetDeployedHeroCount() <= 0)
                _sim.AutoDeployRecommendedFormation();
            _selectedFormationHeroIdx = -1;
            RefreshTacticalFormationModal();
            _tacticalFormationModal.SetActive(true);
        }

        static string GetHeroStageUnlockHint(int heroIdx)
        {
            switch (heroIdx)
            {
                case 2: return "第2关/招募";
                case 3: return "第5关/招募";
                case 4: return "第3关/招募";
                case 5: return "第12关/招募";
                case 6: return "第8关/招募";
                case 7: return "第15关/招募";
                case 8: return "第20关/招募";
                default: return "初始入队";
            }
        }

        void RefreshFactionAuraPopup()
        {
            if (_wwFactionAuraPopup == null) return;
            _sim.GetFactionAuraState(out string auraTitle, out _, out float bonusPct,
                out int ironCnt, out int forestCnt, out int techCnt);
            _wwAuraPopupHdrTxt.text = bonusPct > 0.001f ? $"阵营光环：{auraTitle}" : "上阵同阵营英雄激活全队光环";
            _wwAuraPopupCountTxt.text = $"当前上阵：铁卫团 {ironCnt} 人  ·  山林盟 {forestCnt} 人  ·  废土科工 {techCnt} 人";

            int activeTier = bonusPct >= 0.24f ? 2 : (bonusPct >= 0.145f && bonusPct < 0.175f ? 1 : (bonusPct >= 0.09f ? 0 : -1));
            for (int t = 0; t < 3; t++)
            {
                bool lit = t == activeTier;
                _wwAuraPopupTierTxts[t].color = lit ? (Color)ForestComicUiSkin.AccentGreen : (Color)ForestComicUiSkin.InkDark;
                _wwAuraPopupTierTxts[t].fontStyle = lit ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        void RefreshFormationPickerPopup()
        {
            if (_wwFormationPickerPopup == null) return;
            int globPct = Mathf.RoundToInt(_sim.GetFormationGlobalBonusPct() * 100f);
            _wwFmtPopupGlobalPctTxt.text = $"已收集阵型图谱全局永久加成：全英雄生命/攻击/技能强度 +{globPct}%";

            int[] unlockStageHints = { 1, 4, 10, 16, 20, 24 };
            for (int i = 0; i < 6; i++)
            {
                TacticalFormationId fmt = (TacticalFormationId)i;
                bool unlocked = _sim.IsFormationUnlocked(fmt);
                bool selected = _sim.SelectedFormation == fmt;
                int colPct = Mathf.RoundToInt(_sim.GetFormationCollectBonusFor(fmt) * 100f);

                _wwFmtRowBgs[i].sprite = selected ? ForestComicUiSkin.SubSlotSelected : ForestComicUiSkin.WwSubPanel;
                _wwFmtRowIcons[i].sprite = GetFormationChipSprite(_sim, fmt);
                _wwFmtRowIcons[i].color = unlocked ? Color.white : new Color(0.55f, 0.58f, 0.68f, 0.80f);
                _wwFmtRowNames[i].text = _sim.GetFormationName(fmt);
                _wwFmtRowCollectTxts[i].text = colPct > 0
                    ? (unlocked ? $"✓ 收集三维+{colPct}%" : $"收集三维+{colPct}%")
                    : "初始基础阵型";
                _wwFmtRowCollectTxts[i].color = unlocked ? (Color)ForestComicUiSkin.AccentGreen : (Color)ForestComicUiSkin.AccentPurple;
                _wwFmtRowSlotDescs[i].text = _sim.GetFormationSummary(fmt);

                if (selected)
                {
                    _wwFmtRowBtnImgs[i].sprite = ForestComicUiSkin.BtnGreen;
                    _wwFmtRowBtnLbls[i].text = "使用中";
                }
                else if (unlocked)
                {
                    _wwFmtRowBtnImgs[i].sprite = ForestComicUiSkin.BtnBlue;
                    _wwFmtRowBtnLbls[i].text = "启 用";
                }
                else
                {
                    _wwFmtRowBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _wwFmtRowBtnLbls[i].text = $"第{unlockStageHints[i]}关";
                }
            }
        }

        void RefreshTacticalFormationModal()
        {
            int depCnt = _sim.GetDeployedHeroCount();
            int maxDep = _sim.GetMaxDeployHeroCount();
            _tfDeployCountTxt.text = $"主阵容英雄: {depCnt}/{maxDep}";
            _tfTotalPowerTxt.text = _sim.CalcDeployedSquadPower().ToString();

            bool hasSelHero = _selectedFormationHeroIdx >= 0 && _selectedFormationHeroIdx < _sim.Heroes.Count;
            string selHeroName = hasSelHero ? _sim.Heroes[_selectedFormationHeroIdx].name : "";
            bool selAlreadyDeployed = hasSelHero && _sim.FindHeroSlot(_selectedFormationHeroIdx) >= 0;

            for (int slot = 0; slot < 9; slot++)
            {
                SlotStatBuff buff = _sim.GetFormationSlotBuff(_sim.SelectedFormation, slot);
                int hIdx = _sim.FormationSlots[slot];
                bool occupied = hIdx >= 0 && hIdx < _sim.Heroes.Count;
                bool isSelTile = occupied && hIdx == _selectedFormationHeroIdx;

                // 清理黑板杂讯：仅保留干净黄底框 + 英雄 + 脚下 `XX级` 铭牌
                _tfTileBuffGos[slot].SetActive(false);

                if (_wwTfTileYellowBorders[slot] != null)
                    _wwTfTileYellowBorders[slot].SetActive(occupied);
                if (_wwTfTileBrackets[slot] != null)
                    _wwTfTileBrackets[slot].SetActive(isSelTile);

                // 1:1 水世界超通透粉笔砖格（平时纯透明透黑板，仅阵型强化格或选中换位时微弱透蓝提示！）
                _tfTileFrames[slot].color = buff.highlighted
                    ? new Color32(142, 224, 255, 255)
                    : Color.white;

                if (occupied)
                {
                    HeroSpec h = _sim.Heroes[hIdx];
                    _tfTileLaneHints[slot].gameObject.SetActive(false);
                    _tfTileEmptyTxts[slot].gameObject.SetActive(false);
                    if (_wwTfTileShadows[slot] != null) _wwTfTileShadows[slot].gameObject.SetActive(true);
                    _tfTilePortraitBoxes[slot].SetActive(true);
                    ApplyHeroFullBodySprite(_tfTileBusts[slot], h);
                    _wwTfTileFactionIcons[slot].gameObject.SetActive(true);
                    _wwTfTileFactionIcons[slot].sprite = GetFactionCrestSprite(h.faction);

                    _tfTileNames[slot].gameObject.SetActive(true);
                    _tfTileNames[slot].text = $"{h.level}级";
                    _tfTileRoles[slot].gameObject.SetActive(false);
                    _tfTileRemoveGos[slot].SetActive(false);
                }
                else
                {
                    _tfTileLaneHints[slot].gameObject.SetActive(false);
                    if (_wwTfTileShadows[slot] != null) _wwTfTileShadows[slot].gameObject.SetActive(false);
                    _tfTilePortraitBoxes[slot].SetActive(false);
                    _wwTfTileFactionIcons[slot].gameObject.SetActive(false);
                    _tfTileNames[slot].gameObject.SetActive(false);
                    _tfTileRoles[slot].gameObject.SetActive(false);
                    _tfTileRemoveGos[slot].SetActive(false);
                    // 平时空格零文字零干扰（1:1 水世界图3 呼吸感），仅当选中英雄准备换位/上阵时浮现高亮指引！
                    _tfTileEmptyTxts[slot].gameObject.SetActive(hasSelHero);
                    if (hasSelHero)
                    {
                        _tfTileEmptyTxts[slot].text = selAlreadyDeployed ? $"换位\n{selHeroName}" : $"上阵\n{selHeroName}";
                        _tfTileEmptyTxts[slot].color = new Color32(134, 255, 178, 255);
                    }
                }
            }

            // 刷新左下圆形【阵营光环】徽章 & 右下【当前阵型】芯片
            _sim.GetFactionAuraState(out string auraTitle, out string auraDesc, out float auraPct,
                out int ironCnt, out int forestCnt, out int techCnt);
            if (auraPct > 0.001f)
            {
                HeroFaction domFac = forestCnt >= ironCnt && forestCnt >= techCnt ? HeroFaction.ForestPact
                    : (techCnt >= ironCnt ? HeroFaction.WasteTech : HeroFaction.IronGuard);
                _wwTfAuraCircleBg.color = new Color32(255, 224, 128, 255);
                _wwTfAuraCrestImg.gameObject.SetActive(true);
                _wwTfAuraCrestImg.sprite = GetFactionCrestSprite(domFac);
                _wwTfAuraStateTxt.text = $"+{Mathf.RoundToInt(auraPct * 100f)}%";
                _wwTfAuraStateTxt.color = ForestComicUiSkin.AccentGold;
                _wwTfAuraStateTxt.rectTransform.anchoredPosition = new Vector2(0f, -20f);
                _wwTfAuraSubLbl.text = "阵营光环";
            }
            else
            {
                _wwTfAuraCircleBg.color = new Color32(182, 194, 216, 255);
                _wwTfAuraCrestImg.gameObject.SetActive(false);
                _wwTfAuraStateTxt.text = "未激活";
                _wwTfAuraStateTxt.color = Color.white;
                _wwTfAuraStateTxt.rectTransform.anchoredPosition = Vector2.zero;
                _wwTfAuraSubLbl.text = "阵营光环";
            }

            _wwTfCurFmtChipIcon.sprite = GetFormationChipSprite(_sim, _sim.SelectedFormation);
            _wwTfCurFmtChipNameTxt.text = _sim.GetFormationName(_sim.SelectedFormation);

            int globPct = Mathf.RoundToInt(_sim.GetFormationGlobalBonusPct() * 100f);
            _tfFormationSummaryTxt.text =
                $"{_sim.GetFormationSummary(_sim.SelectedFormation)}\n" +
                $"<color=#FDE047>{(auraPct > 0.001f ? auraTitle : "同阵营≥2人激活光环")}</color>" +
                (globPct > 0 ? $"  ·  图谱全局+{globPct}%" : "");
            _tfFormationSummaryTxt.richText = true;

            // 刷新阵营筛选条（彻底去除青色标签，采用统一靛紫激活态配柔和雾灰未选态）
            for (int f = 0; f < 4; f++)
            {
                bool active = f == _wwTfFactionFilterIdx;
                _wwTfFilterTabImgs[f].sprite = active ? ForestComicUiSkin.BattleDarkSquareBtn : ForestComicUiSkin.WwTabIdle;
                _wwTfFilterTabImgs[f].color = active ? new Color32(108, 122, 232, 255) : Color.white;
                if (f == 0 && _wwTfFilterTabLbls[0] != null)
                {
                    _wwTfFilterTabLbls[0].color = active ? Color.white : (Color)ForestComicUiSkin.InkDark;
                    ForestUiWidgets.SetComicOutline(_wwTfFilterTabLbls[0], active);
                }
            }

            if (_tfRosterHintTxt != null)
            {
                _tfRosterHintTxt.gameObject.SetActive(hasSelHero);
                if (hasSelHero)
                {
                    _tfRosterHintTxt.text = $"点击黑板格部署【{selHeroName}】，再点头像可卸阵";
                    _tfRosterHintTxt.color = new Color32(46, 56, 128, 255);
                }
            }

            // 刷新下方 9 张方形英雄近景肖像卡（支持横向滚动浏览全 9 人 + 阵营筛选 3 人左对齐）
            var visIndices = new List<int>(MaxHeroUiSlots);
            for (int i = 0; i < _sim.Heroes.Count && i < MaxHeroUiSlots; i++)
            {
                if (_wwTfFactionFilterIdx <= 0 || _sim.Heroes[i].faction == (HeroFaction)(_wwTfFactionFilterIdx - 1))
                    visIndices.Add(i);
            }

            float stepX = 132f;
            float viewW = 708f;
            float contentW = Mathf.Max(viewW, 16f + visIndices.Count * stepX - 10f);
            if (_wwTfRosterScrollContentRt != null)
            {
                _wwTfRosterScrollContentRt.sizeDelta = new Vector2(contentW, 0f);
                if (contentW <= viewW + 0.5f)
                {
                    _wwTfRosterScrollContentRt.anchoredPosition = Vector2.zero;
                }
                else
                {
                    float clampedX = Mathf.Clamp(_wwTfRosterScrollContentRt.anchoredPosition.x, -(contentW - viewW), 0f);
                    _wwTfRosterScrollContentRt.anchoredPosition = new Vector2(clampedX, 0f);
                }
            }

            for (int i = 0; i < MaxHeroUiSlots; i++)
            {
                bool show = visIndices.Contains(i);
                _tfRosterCards[i].SetActive(show);
                if (!show) continue;

                int visOrder = visIndices.IndexOf(i);
                RectTransform wrapRt = _tfRosterCards[i].GetComponent<RectTransform>();
                wrapRt.anchoredPosition = new Vector2(8f + visOrder * stepX, -4f);

                HeroSpec h = _sim.Heroes[i];
                int curSlot = _sim.FindHeroSlot(i);
                bool deployed = curSlot >= 0;
                bool selected = _selectedFormationHeroIdx == i;

                _wwTfRosterFactionIcons[i].sprite = GetFactionCrestSprite(h.faction);
                _wwTfRosterRoleIcons[i].sprite = GetRoleMiniSprite(_sim.GetHeroCombatRole(i));
                _wwTfRosterGreenChecks[i].SetActive(h.unlocked && deployed);
                _wwTfRosterBrackets[i].SetActive(selected);

                if (!h.unlocked)
                {
                    _wwTfRosterPortraitFrames[i].sprite = ForestComicUiSkin.ClippedCardGrey;
                    _tfRosterBusts[i].sprite = ForestComicUiSkin.GetArt(h.portraitKey, ForestComicUiSkin.GetArt("bust_dachui"));
                    _tfRosterBusts[i].preserveAspect = true;
                    _tfRosterBusts[i].color = new Color(0.32f, 0.34f, 0.42f, 0.80f);
                    _tfRosterNames[i].text = h.name;
                    _tfRosterNames[i].color = ForestComicUiSkin.InkMuted;
                    _tfRosterRoles[i].text = $"碎片 {h.shards}/10";
                    _tfRosterRoles[i].color = ForestComicUiSkin.InkMuted;
                    _tfRosterPowers[i].text = GetHeroStageUnlockHint(i);
                    _tfRosterPowers[i].color = ForestComicUiSkin.AccentRed;
                }
                else
                {
                    _wwTfRosterPortraitFrames[i].sprite = ForestComicUiSkin.GetClippedCard(h.rarity);
                    _tfRosterBusts[i].sprite = ForestComicUiSkin.GetArt(h.portraitKey, ForestComicUiSkin.GetArt("bust_dachui"));
                    _tfRosterBusts[i].preserveAspect = true;
                    // 1:1 水世界图3：已上阵压暗衬出居中明绿大勾，未上阵全亮，一眼立辨！
                    _tfRosterBusts[i].color = deployed ? new Color(0.56f, 0.58f, 0.68f, 0.94f) : Color.white;
                    _tfRosterNames[i].text = $"{h.name} {h.level}级";
                    _tfRosterNames[i].color = ForestComicUiSkin.InkDark;
                }
            }

            if (_wwFactionAuraPopup != null && _wwFactionAuraPopup.activeSelf)
                RefreshFactionAuraPopup();
            if (_wwFormationPickerPopup != null && _wwFormationPickerPopup.activeSelf)
                RefreshFormationPickerPopup();
        }

        void OnTacticalGridTileClicked(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= 9) return;

            if (_selectedFormationHeroIdx >= 0 && _selectedFormationHeroIdx < _sim.Heroes.Count)
            {
                if (_sim.FormationSlots[slotIdx] == _selectedFormationHeroIdx)
                {
                    _selectedFormationHeroIdx = -1;
                    RefreshTacticalFormationModal();
                    return;
                }
                if (_sim.TryPlaceHeroInFormation(_selectedFormationHeroIdx, slotIdx, out string msg))
                {
                    _selectedFormationHeroIdx = -1;
                    RefreshTacticalFormationModal();
                    _wwTfTileBreathers[slotIdx]?.TriggerHop();
                    if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
                }
                else
                {
                    SpawnScreenCenterBanner(msg);
                }
                return;
            }

            int curHero = _sim.FormationSlots[slotIdx];
            if (curHero >= 0)
            {
                _selectedFormationHeroIdx = curHero;
                RefreshTacticalFormationModal();
                _wwTfTileBreathers[slotIdx]?.TriggerHop();
                return;
            }

            if (_sim.GetDeployedHeroCount() < _sim.GetMaxDeployHeroCount())
            {
                int bestIdle = -1;
                int bestPwr = -1;
                for (int i = 0; i < _sim.Heroes.Count; i++)
                {
                    if (!_sim.Heroes[i].unlocked || _sim.FindHeroSlot(i) >= 0) continue;
                    int p = _sim.CalcHeroCombatPower(i, slotIdx);
                    if (p > bestPwr) { bestPwr = p; bestIdle = i; }
                }
                if (bestIdle >= 0 && _sim.TryPlaceHeroInFormation(bestIdle, slotIdx, out string placeMsg))
                {
                    RefreshTacticalFormationModal();
                    _wwTfTileBreathers[slotIdx]?.TriggerHop();
                    if (!string.IsNullOrEmpty(placeMsg)) SpawnScreenCenterBanner(placeMsg);
                    return;
                }
            }

            SpawnScreenCenterBanner("请先点击下方英雄头像或黑板上的角色，再点击此格换位部署！");
        }

        void OnTacticalTileRemoveClicked(int slotIdx)
        {
            if (_sim.RemoveHeroFromFormation(slotIdx, out string msg))
            {
                _selectedFormationHeroIdx = -1;
                RefreshTacticalFormationModal();
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                SpawnScreenCenterBanner(msg);
            }
        }

        void OnFormationButtonClicked(TacticalFormationId fmt)
        {
            if (_sim.TrySelectFormation(fmt, out string msg))
            {
                if (_wwFormationPickerPopup != null) _wwFormationPickerPopup.SetActive(false);
                RefreshTacticalFormationModal();
                if (!string.IsNullOrEmpty(msg)) SpawnScreenCenterBanner(msg);
            }
            else
            {
                string hint = _sim.GetFormationUnlockHint(fmt);
                SpawnScreenCenterBanner(!string.IsNullOrEmpty(hint) ? hint : msg);
                RefreshTacticalFormationModal();
            }
        }

        void OnRosterHeroCardClicked(int heroIdx)
        {
            if (heroIdx < 0 || heroIdx >= _sim.Heroes.Count) return;
            HeroSpec h = _sim.Heroes[heroIdx];
            if (!h.unlocked)
            {
                if (h.shards >= 10 && _sim.TryRecruitHeroWithShards(heroIdx, out string sMsg))
                {
                    RefreshTacticalFormationModal();
                    SpawnScreenCenterBanner(sMsg);
                    return;
                }
                SpawnScreenCenterBanner($"【{h.name}】尚未入队：{GetHeroStageUnlockHint(heroIdx)}或广播电台招募！");
                return;
            }

            int existingSlot = _sim.FindHeroSlot(heroIdx);
            // 若该英雄尚未上阵且当前还有空编，一键按射程自动摆入最优空位！
            if (existingSlot < 0 && _sim.GetDeployedHeroCount() < _sim.GetMaxDeployHeroCount())
            {
                int prefCol = h.rangeCells <= 1 ? 2 : (h.rangeCells <= 3 ? 1 : 0);
                int[] colOrder = prefCol == 2 ? new[] { 2, 1, 0 } : (prefCol == 1 ? new[] { 1, 0, 2 } : new[] { 0, 1, 2 });
                int[] rowOrder = { 1, 0, 2 };
                for (int c = 0; c < 3; c++)
                {
                    for (int r = 0; r < 3; r++)
                    {
                        int sl = rowOrder[r] * 3 + colOrder[c];
                        if (_sim.FormationSlots[sl] < 0 && _sim.TryPlaceHeroInFormation(heroIdx, sl, out string pMsg))
                        {
                            _selectedFormationHeroIdx = -1;
                            RefreshTacticalFormationModal();
                            _wwTfTileBreathers[sl]?.TriggerHop();
                            if (!string.IsNullOrEmpty(pMsg)) SpawnScreenCenterBanner(pMsg);
                            return;
                        }
                    }
                }
            }

            // 若再次点击当前已选中的已上阵角色，尝试卸下（保底留1人）
            if (_selectedFormationHeroIdx == heroIdx && existingSlot >= 0)
            {
                if (_sim.RemoveHeroFromFormation(existingSlot, out string rmMsg))
                {
                    _selectedFormationHeroIdx = -1;
                    RefreshTacticalFormationModal();
                    return;
                }
            }

            _selectedFormationHeroIdx = (_selectedFormationHeroIdx == heroIdx) ? -1 : heroIdx;
            RefreshTacticalFormationModal();
        }

        public void StartWaveDefenseBattle()
        {
            LaunchArenaStageBattle(_sim != null ? _sim.CurrentBattleStage : 1);
        }

        public void LaunchArenaStageBattle(int stage1Based)
        {
            if (_world == null || _world.Arena == null) return;
            CloseAllModals();
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            ClearFloatingWorldToasts();
            _panning = false;

            if (_sim.GetDeployedHeroCount() <= 0)
                _sim.AutoDeployRecommendedFormation();

            if (!_world.Arena.StartStageBattle(stage1Based, out string failReason))
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.80f, 0.03f, 0.12f);
                SpawnScreenCenterBanner(string.IsNullOrEmpty(failReason) ? "当前无法开启战斗" : failReason);
                return;
            }

            _wasInArenaBattle = true;
            _wasArenaResultShown = false;
            if (_arenaResultModal != null) _arenaResultModal.SetActive(false);
            if (_mainHudLayer != null) _mainHudLayer.SetActive(false);
            if (_worldTrackLayer != null) _worldTrackLayer.SetActive(false);
            if (_waveCombatHud != null) _waveCombatHud.SetActive(true);
            bool isBossStage = _sim != null && _sim.GetBattleStageSpec(stage1Based).isBossStage;
            ForestAudioManager.SetBgm(isBossStage ? GameBgm.BossCrisis : GameBgm.TacticalBattle, 0.65f);
            ForestAudioManager.SetAmbience(GameAmbience.None, 0.50f);
            ForestAudioManager.Play(GameSfx.BattleStart, 0.90f, 0.02f, 0.25f);
            RefreshWaveCombatHud();
        }

        void OnSkipBattleClicked()
        {
            if (_world == null || _world.Arena == null) return;
            if (!_world.Arena.CanSkipBattle)
            {
                ForestAudioManager.Play(GameSfx.UiError, 0.78f, 0.03f, 0.12f);
                int rem = Mathf.Max(1, Mathf.CeilToInt(5f - _world.Arena.ElapsedBattleSec));
                SpawnScreenCenterBanner($"开战满 5 秒后即可一键跳过战斗结算（还剩 {rem} 秒）");
                return;
            }
            _world.Arena.SkipToBattleResolution();
            SyncArenaHudAndResult(0f);
        }

        void RetreatArenaToCamp()
        {
            ExitArenaAndCloseResult();
        }

        void ExitArenaAndCloseResult()
        {
            _wasInArenaBattle = false;
            _wasArenaResultShown = false;
            ClearAllDamagePopups();
            if (_arenaResultModal != null) _arenaResultModal.SetActive(false);
            if (_waveCombatHud != null) _waveCombatHud.SetActive(false);
            if (_world != null && _world.Arena != null && _world.Arena.IsBattleActive)
                _world.Arena.ExitArenaToCamp();
            if (!_inFishingMode && (_cityArena == null || !_cityArena.IsRunning))
            {
                if (_mainHudLayer != null) _mainHudLayer.SetActive(true);
                if (_worldTrackLayer != null) _worldTrackLayer.SetActive(true);
                ForestAudioManager.SetBgm(GameBgm.CampDay, 0.75f);
                ForestAudioManager.SetAmbience(GameAmbience.ForestCamp, 0.75f);
            }
        }

        void OnResultNextStageClicked()
        {
            if (_world == null || _world.Arena == null) return;
            _wasArenaResultShown = false;
            if (_arenaResultModal != null) _arenaResultModal.SetActive(false);
            LaunchArenaStageBattle(_sim.CurrentBattleStage);
        }

        void SyncArenaHudAndResult(float dt)
        {
            _wasInArenaBattle = true;
            var arena = _world != null ? _world.Arena : null;
            if (arena == null || !arena.IsBattleActive) return;

            if (arena.IsResultPending)
            {
                if (_waveCombatHud != null && _waveCombatHud.activeSelf)
                    _waveCombatHud.SetActive(false);

                if (!_wasArenaResultShown)
                {
                    _wasArenaResultShown = true;
                    _autoChainCountdown = 5.0f;
                    ForestAudioManager.Play(arena.LastResult.victory ? GameSfx.BattleVictory : GameSfx.BattleDefeat, 0.94f, 0.02f, 0.30f);
                    RefreshArenaResultModalVisual();
                    _arenaResultModal.SetActive(true);
                }

                if (_arSunburst != null && _arSunburst.gameObject.activeSelf)
                    _arSunburst.rectTransform.Rotate(0f, 0f, 30f * dt);

                ArenaResultSummary res = arena.LastResult;
                if (res.victory && _sim.AutoChainNextStage && res.stage < MaxBattleStages)
                {
                    float step = Mathf.Min(0.1f, Mathf.Max(dt, Time.unscaledDeltaTime));
                    _autoChainCountdown -= step;
                    if (_autoChainCountdown <= 0f)
                    {
                        OnResultNextStageClicked();
                        return;
                    }
                    UpdateArenaNextStageBtnLabel(res);
                }
            }
            else
            {
                _wasArenaResultShown = false;
                if (_arenaResultModal != null && _arenaResultModal.activeSelf)
                    _arenaResultModal.SetActive(false);
                if (_waveCombatHud != null && !_waveCombatHud.activeSelf)
                    _waveCombatHud.SetActive(true);
                RefreshWaveCombatHud();
            }
        }

        void RefreshArenaResultModalVisual()
        {
            ClearFloatingWorldToasts();
            var arena = _world != null ? _world.Arena : null;
            if (arena == null) return;
            ArenaResultSummary res = arena.LastResult;

            _arSunburst.gameObject.SetActive(res.victory);
            _arVictoryRoot.SetActive(res.victory);
            _arDefeatRoot.SetActive(!res.victory);

            string stTitle = string.IsNullOrEmpty(res.stageTitle) ? $"第 {res.stage} 关" : res.stageTitle;
            if (res.victory)
            {
                _arRibbonImg.sprite = ForestComicUiSkin.BattleDiagonalRibbon;
                _arRibbonImg.color = new Color32(252, 42, 92, 255);
                if (_arRibbonTxt != null)
                {
                    _arRibbonTxt.gameObject.SetActive(true);
                    _arRibbonTxt.text = "挑战胜利";
                }
                _arStageSubTxt.text = $"{stTitle}  ·  {Mathf.Max(1, Mathf.RoundToInt(res.durationSec))}秒";
                _arStageSubTxt.color = new Color32(246, 224, 152, 255);

                HeroSpec mvpHero = (res.mvpHeroIdx >= 0 && res.mvpHeroIdx < _sim.Heroes.Count)
                    ? _sim.Heroes[res.mvpHeroIdx]
                    : (_sim.Heroes.Count > 0 ? _sim.Heroes[0] : null);
                if (_arMvpFullBodyImg != null && mvpHero != null)
                    ApplyHeroFullBodySprite(_arMvpFullBodyImg, mvpHero);

                string mvpDisp = !string.IsNullOrEmpty(res.mvpName)
                    ? res.mvpName
                    : (mvpHero != null ? mvpHero.name : "幸存者小队");
                if (_arMvpNameTxt != null)
                    _arMvpNameTxt.text = $"{mvpDisp} · 伤害 {Mathf.Max(1, res.mvpDamage)}";

                // 同步渲染 4 枚切角品质战利品卡
                BattleStageSpec spec = _sim.GetBattleStageSpec(Mathf.Clamp(res.stage, 1, MaxBattleStages));
                _wwArLootFrames[0].sprite = ForestComicUiSkin.ClippedCardBlue;
                _wwArLootIcons[0].sprite = GetEconResIcon(SurvRes.HeroExp);
                _wwArLootCounts[0].text = $"+{FormatEconCount(spec.rewardHeroExp)}";

                _wwArLootFrames[1].sprite = ForestComicUiSkin.ClippedCardOrange;
                _wwArLootIcons[1].sprite = GetEconResIcon(SurvRes.RecruitTicket);
                _wwArLootCounts[1].text = $"+{Mathf.Max(1, spec.rewardRecruitTickets)}";

                _wwArLootFrames[2].sprite = ForestComicUiSkin.ClippedCardBlue;
                _wwArLootIcons[2].sprite = GetEconResIcon(SurvRes.SkillBook);
                _wwArLootCounts[2].text = $"+{Mathf.Max(1, spec.rewardSkillBooks)}";

                if (spec.rewardShardCount > 0 && spec.rewardShardHeroIdx >= 0 && spec.rewardShardHeroIdx < _sim.Heroes.Count)
                {
                    HeroSpec sh = _sim.Heroes[spec.rewardShardHeroIdx];
                    _wwArLootFrames[3].sprite = ForestComicUiSkin.GetClippedCard(sh.rarity);
                    _wwArLootIcons[3].sprite = GetHeroJigsawShardSprite(sh);
                    _wwArLootCounts[3].text = $"+{spec.rewardShardCount}";
                }
                else
                {
                    _wwArLootFrames[3].sprite = ForestComicUiSkin.ClippedCardGreen;
                    _wwArLootIcons[3].sprite = ForestComicUiSkin.GetArt("ico_coin");
                    _wwArLootCounts[3].text = $"+{spec.rewardCoins}";
                }

                if (_arAutoChainCheckImg != null)
                    _arAutoChainCheckImg.sprite = _sim.AutoChainNextStage ? ForestComicUiSkin.BattleCheckBoxOn : ForestComicUiSkin.BattleCheckBoxOff;
                if (_arAutoChainLbl != null)
                    _arAutoChainLbl.text = "自动闯关";
                UpdateArenaNextStageBtnLabel(res);
            }
            else
            {
                _arRibbonImg.sprite = ForestComicUiSkin.BattleDiagonalRibbon;
                _arRibbonImg.color = new Color32(66, 86, 118, 255);
                if (_arRibbonTxt != null)
                {
                    _arRibbonTxt.gameObject.SetActive(true);
                    _arRibbonTxt.text = "防线失守";
                }
                _arStageSubTxt.text = $"{stTitle}  ·  营地零损失撤回";
                _arStageSubTxt.color = new Color32(255, 186, 174, 255);

                BattleStageSpec failSpec = _sim.GetBattleStageSpec(Mathf.Clamp(res.stage, 1, MaxBattleStages));
                int myPow = _sim.CalcDeployedSquadPower();
                if (_arDefeatAdviceTxt != null)
                    _arDefeatAdviceTxt.text = $"我方战力 {myPow}  vs  推荐战力 {failSpec.recommendedPower}（战车光环 +{Mathf.RoundToInt(_sim.GetTruckCampHaloPct() * 100f)}%）";

                DefeatTipInfo[] tips = _sim.BuildDefeatBreakthroughTips();
                for (int t = 0; t < 2; t++)
                {
                    bool hasTip = tips != null && t < tips.Length;
                    if (_arDefeatTipRows[t] != null) _arDefeatTipRows[t].SetActive(hasTip);
                    if (!hasTip) continue;
                    _arDefeatTipTitles[t].text = tips[t].title;
                    _arDefeatTipSubs[t].text = tips[t].sub;
                    _arDefeatTipBtnLbls[t].text = tips[t].ctaLabel;
                    _arDefeatTipActions[t] = tips[t].jumpAction;
                }

                if (_arDefeatAdBuffBtnImg != null && _arDefeatAdBuffLbl != null)
                {
                    if (_sim.DefeatBreakthroughBuffSec > 0f)
                    {
                        _arDefeatAdBuffBtnImg.sprite = ForestComicUiSkin.BtnGreen;
                        _arDefeatAdBuffLbl.text = $"破壁+20%生效中({FormatShortDuration(_sim.DefeatBreakthroughBuffSec)}) · 立即再战";
                    }
                    else
                    {
                        bool canAd = _sim.CanWatchAd(MoriAdPlacement.DefeatBreakthrough, out _);
                        _arDefeatAdBuffBtnImg.sprite = canAd ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
                        _arDefeatAdBuffLbl.text = canAd ? "看视频 +20% 破壁增益并再战" : "今日破壁视频次数已用完";
                    }
                }
            }
        }

        void UpdateArenaNextStageBtnLabel(ArenaResultSummary res)
        {
            if (_arNextStageBtnLbl == null) return;
            if (res.stage >= MaxBattleStages && _sim.HordeWaveCleared >= MaxBattleStages)
            {
                _arNextStageBtnLbl.text = "再次挑战";
            }
            else if (_sim.AutoChainNextStage && res.stage < MaxBattleStages)
            {
                int sec = Mathf.Clamp(Mathf.CeilToInt(_autoChainCountdown), 1, 5);
                _arNextStageBtnLbl.text = $"下一关({sec})";
            }
            else
            {
                _arNextStageBtnLbl.text = "下一关";
            }
        }

        Sprite GetCachedEnemyChipSprite(string stripKey, bool isBoss)
        {
            if (string.IsNullOrEmpty(stripKey))
                return ForestComicUiSkin.GetUiArt("ww_dock_battle");
            if (_wcEnemyChipSpriteCache.TryGetValue(stripKey, out Sprite cached) && cached != null)
                return cached;
            Sprite[] frames = ForestSpriteFlipbook.LoadStripFrames(stripKey, 4, isBoss ? 384f : 256f, 0.08f);
            Sprite first = (frames != null && frames.Length > 0 && frames[0] != null)
                ? frames[0]
                : ForestComicUiSkin.GetUiArt("ww_dock_battle");
            _wcEnemyChipSpriteCache[stripKey] = first;
            return first;
        }

        void RefreshWaveCombatHud()
        {
            var arena = _world != null ? _world.Arena : null;
            if (arena == null || !arena.IsBattleActive) return;

            if (_wcStageNumTxt != null)
                _wcStageNumTxt.text = $"第{arena.ActiveStage}关";

            int remSec = Mathf.Max(0, Mathf.CeilToInt(arena.StageTimerRemaining));
            _wcStageTimerTxt.text = $"{remSec / 60:00}:{remSec % 60:00}";

            _wcTeamPowerTxt.text = arena.SquadPower.ToString();
            float tMax = Mathf.Max(1f, arena.TeamTotalMaxHp);
            _wcTeamHpFill.fillAmount = Mathf.Clamp01(arena.TeamTotalHp / tMax);
            _wcTeamHpTxt.text = Mathf.CeilToInt(arena.TeamTotalHp).ToString();

            _wcEnemyTitleTxt.text = arena.EnemyPower.ToString();
            float eMax = Mathf.Max(1f, arena.EnemyTotalMaxHp);
            _wcEnemyHpFill.fillAmount = Mathf.Clamp01(arena.EnemyTotalHp / eMax);
            _wcEnemyHpTxt.text = Mathf.CeilToInt(arena.EnemyTotalHp).ToString();

            // 同步 VS 顶栏右侧 3~6 枚敌方精英头像（击杀立即灰显）
            IReadOnlyList<ArenaEnemyHudChip> eChips = arena.EnemyHudChips;
            int eCnt = eChips != null ? Mathf.Clamp(eChips.Count, 0, 6) : 0;
            for (int i = 0; i < 6; i++)
            {
                bool showE = i < eCnt;
                if (_wcVsEnemyChipGos[i] != null) _wcVsEnemyChipGos[i].SetActive(showE);
                if (!showE) continue;
                ArenaEnemyHudChip ec = eChips[i];
                _wcVsEnemyChipFrames[i].sprite = !ec.alive
                    ? ForestComicUiSkin.ClippedCardGrey
                    : (ec.isBoss ? ForestComicUiSkin.ClippedCardOrange : ForestComicUiSkin.ClippedCardRed);
                _wcVsEnemyChipIcons[i].sprite = GetCachedEnemyChipSprite(ec.stripKey, ec.isBoss);
                _wcVsEnemyChipIcons[i].color = ec.alive ? Color.white : new Color(0.28f, 0.30f, 0.36f, 0.72f);
            }

            // 同步 VS 顶栏左侧我方上阵英雄小头像
            IReadOnlyList<ArenaHeroHudState> vsHeroes = arena.HeroStates;
            int vhCnt = vsHeroes != null ? Mathf.Clamp(vsHeroes.Count, 0, 5) : 0;
            for (int i = 0; i < 5; i++)
            {
                bool showH = i < vhCnt;
                if (_wcVsHeroChipGos[i] != null) _wcVsHeroChipGos[i].SetActive(showH);
                if (!showH) continue;
                ArenaHeroHudState st = vsHeroes[i];
                HeroSpec hs = (st.heroIdx >= 0 && st.heroIdx < _sim.Heroes.Count) ? _sim.Heroes[st.heroIdx] : null;
                _wcVsHeroChipFrames[i].sprite = !st.alive
                    ? ForestComicUiSkin.ClippedCardGrey
                    : (hs != null ? ForestComicUiSkin.GetClippedCard(hs.rarity) : ForestComicUiSkin.ClippedCardBlue);
                _wcVsHeroChipIcons[i].sprite = hs != null
                    ? ForestComicUiSkin.GetArt(hs.portraitKey, ForestComicUiSkin.GetArt("bust_dachui"))
                    : ForestComicUiSkin.GetArt("bust_dachui");
                _wcVsHeroChipIcons[i].color = st.alive ? Color.white : new Color(0.28f, 0.30f, 0.36f, 0.72f);
            }

            // 左下跳过按钮：5秒内透明无框白字（水世界同款），可跳过时渐显精致琥珀深框
            if (arena.CanSkipBattle)
            {
                _wcSkipBtnImg.sprite = ForestComicUiSkin.BtnOrange;
                _wcSkipBtnImg.color = Color.white;
                _wcSkipLbl.alignment = TextAlignmentOptions.Center;
                _wcSkipLbl.text = "跳过战斗 ▶";
                _wcSkipLbl.color = Color.white;
            }
            else
            {
                int waitSec = Mathf.Clamp(Mathf.CeilToInt(5f - arena.ElapsedBattleSec), 1, 5);
                _wcSkipBtnImg.sprite = ForestComicUiSkin.BattleDarkSquareBtn;
                _wcSkipBtnImg.color = new Color(1f, 1f, 1f, 0f);
                _wcSkipLbl.alignment = TextAlignmentOptions.Left;
                _wcSkipLbl.text = $"{waitSec}秒后可跳过战斗";
                _wcSkipLbl.color = new Color32(238, 244, 255, 232);
            }

            // 右下两枚深炭方钮：自动 + 倍速
            _wcAutoBtnImg.color = arena.AutoCastUlt ? Color.white : new Color(0.75f, 0.78f, 0.84f, 0.85f);
            _wcAutoLbl.text = arena.AutoCastUlt
                ? "<size=19><color=#86EFAC>自动</color></size>\n<size=13><color=#DCFCE7>已开</color></size>"
                : "<size=19><color=#CBD5E1>手动</color></size>\n<size=13><color=#94A3B8>绝技</color></size>";

            bool isFast = arena.SpeedMultiplier >= 2;
            _wcSpeedBtnImg.color = isFast ? new Color32(255, 224, 168, 255) : Color.white;
            _wcSpeedLbl.text = isFast
                ? "<size=21><color=#FDE047>2×</color></size>\n<size=13><color=#FEF08A>倍速</color></size>"
                : "<size=21><color=#FFFFFF>1×</color></size>\n<size=13><color=#CBD5E1>倍速</color></size>";

            // 中央单行紧凑 5 英雄手操绝技槽（满怒自动上弹 +10px + 亮金角标，阵亡压暗）
            IReadOnlyList<ArenaHeroHudState> states = arena.HeroStates;
            int cnt = states != null ? Mathf.Clamp(states.Count, 0, 5) : 0;
            float cardW = 80f;
            float gap = 6f;
            float totalW = cnt > 0 ? (cnt * cardW + (cnt - 1) * gap) : 0f;
            float baseBotY = 14f + _bottomSafePad;

            for (int i = 0; i < 5; i++)
            {
                bool show = i < cnt;
                _wcHeroCards[i].SetActive(show);
                if (!show)
                {
                    _wcBoundHeroIdxs[i] = -1;
                    continue;
                }

                ArenaHeroHudState st = states[i];
                _wcBoundHeroIdxs[i] = st.heroIdx;
                bool ultGlow = st.alive && st.ultReady;

                float cx = -totalW * 0.5f + cardW * 0.5f + i * (cardW + gap);
                _wcHeroCardRts[i].anchoredPosition = new Vector2(cx, baseBotY + (ultGlow ? 10f : 0f));
                _wcHeroCardRts[i].sizeDelta = new Vector2(cardW, 94f);

                HeroSpec h = (st.heroIdx >= 0 && st.heroIdx < _sim.Heroes.Count) ? _sim.Heroes[st.heroIdx] : null;
                if (_wwWcPortraitFrames[i] != null)
                {
                    _wwWcPortraitFrames[i].sprite = !st.alive
                        ? ForestComicUiSkin.ClippedCardGrey
                        : (h != null ? ForestComicUiSkin.GetClippedCard(h.rarity) : ForestComicUiSkin.ClippedCardBlue);
                }
                _wcHeroBusts[i].sprite = h != null
                    ? ForestComicUiSkin.GetArt(h.portraitKey, ForestComicUiSkin.GetArt("bust_dachui"))
                    : ForestComicUiSkin.GetArt("bust_dachui");
                _wcHeroBusts[i].color = st.alive ? Color.white : new Color(0.32f, 0.34f, 0.42f, 0.78f);

                _wcHeroRageFills[i].fillAmount = st.alive ? st.rage01 : 0f;
                _wcHeroRageFills[i].color = ultGlow ? new Color32(255, 224, 72, 255) : new Color32(242, 168, 46, 255);

                if (_wcHeroUltReadyTagGos[i] != null)
                    _wcHeroUltReadyTagGos[i].SetActive(ultGlow);
                if (_wwWcUltBrackets[i] != null)
                    _wwWcUltBrackets[i].SetActive(ultGlow);
            }
        }
    }
}
