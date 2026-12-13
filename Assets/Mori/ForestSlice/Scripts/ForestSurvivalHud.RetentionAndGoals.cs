using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Mori.ForestSlice
{
    public sealed partial class ForestSurvivalHud
    {
        // =====================================================================
        // 商业化留存与节奏闭环弹窗：
        // 1. 生存日志（每日活跃 9 任务 + 5 宝箱 / 7日目标 / 每日观影阶梯 1-3-6-9）
        // 2. 离线收益结算窗（含视频 2× 翻倍领取）
        // 3. 溪畔鱼市窗（鲜鱼换经验/技能书/沙漏 + 鲜鱼沤肥 + 蔬制鱼饵/视频补饵）
        // 4. 建筑施工加速小窗（<=15s免费秒完 / 沙漏-5分 / 视频-15分 / 第2施工队）
        // =====================================================================

        // 右侧悬浮入口【目标/7日】
        RectTransform _retentionEntryRt;
        TextMeshProUGUI _retentionSubTxt;
        GameObject _retentionRedDot;

        // 1. 生存日志弹窗
        GameObject _retentionModal;
        RectTransform _retentionCardRt;
        int _retentionTab; // 0=每日活跃, 1=7日目标, 2=观影福利
        readonly Image[] _retTabImgs = new Image[3];
        readonly TextMeshProUGUI[] _retTabLbls = new TextMeshProUGUI[3];
        readonly GameObject[] _retTabDots = new GameObject[3];
        readonly GameObject[] _retPages = new GameObject[3];

        // Page 0: 每日活跃
        TextMeshProUGUI _retDailyPtsTxt;
        Image _retDailyPtsFill;
        readonly Image[] _retChestBgs = new Image[5];
        readonly TextMeshProUGUI[] _retChestLbls = new TextMeshProUGUI[5];
        readonly GameObject[] _retChestDots = new GameObject[5];
        readonly GameObject[] _retTaskRows = new GameObject[9];
        readonly TextMeshProUGUI[] _retTaskTitleTxts = new TextMeshProUGUI[9];
        readonly TextMeshProUGUI[] _retTaskSubTxts = new TextMeshProUGUI[9];
        readonly Image[] _retTaskBtnImgs = new Image[9];
        readonly TextMeshProUGUI[] _retTaskBtnLbls = new TextMeshProUGUI[9];

        // Page 1: 7日目标（每日2项 × 7天 = 14项）
        const int SevenDayGoalUiCount = 14;
        TextMeshProUGUI _ret7DaySummaryTxt;
        readonly TextMeshProUGUI[] _ret7DayBadges = new TextMeshProUGUI[SevenDayGoalUiCount];
        readonly TextMeshProUGUI[] _ret7DayTitles = new TextMeshProUGUI[SevenDayGoalUiCount];
        readonly TextMeshProUGUI[] _ret7DayRewards = new TextMeshProUGUI[SevenDayGoalUiCount];
        readonly Image[] _ret7DayBtnImgs = new Image[SevenDayGoalUiCount];
        readonly TextMeshProUGUI[] _ret7DayBtnLbls = new TextMeshProUGUI[SevenDayGoalUiCount];

        // Page 2: 观影福利
        TextMeshProUGUI _retAdSummaryTxt, _retAdBuffsTxt;
        readonly TextMeshProUGUI[] _retAdMsTitles = new TextMeshProUGUI[4];
        readonly TextMeshProUGUI[] _retAdMsRewards = new TextMeshProUGUI[4];
        readonly Image[] _retAdMsBtnImgs = new Image[4];
        readonly TextMeshProUGUI[] _retAdMsBtnLbls = new TextMeshProUGUI[4];

        // 2. 离线收益结算弹窗
        GameObject _offlineModal;
        RectTransform _offlineCardRt;
        TextMeshProUGUI _offDurTxt, _offPatrolTxt, _offCampTxt, _offStaminaTxt, _offDoubleBtnLbl;
        Image _offDoubleBtnImg;

        // 3. 溪畔鱼市弹窗
        GameObject _fishMarketModal;
        RectTransform _fishMarketCardRt;
        TextMeshProUGUI _fmResHeaderTxt;
        readonly TextMeshProUGUI[] _fmOfferTitles = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _fmOfferSubs = new TextMeshProUGUI[3];
        readonly Image[] _fmOfferBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _fmOfferBtnLbls = new TextMeshProUGUI[3];
        TextMeshProUGUI _fmCompostSubTxt, _fmBaitSubTxt, _fmAdBaitLbl;
        Image _fmCompostBtnImg, _fmBaitBtnImg, _fmAdBaitBtnImg;

        // 4. 施工加速小窗
        GameObject _buildSpeedModal;
        RectTransform _buildSpeedCardRt;
        CampNode _speedModalNode;
        TextMeshProUGUI _bsTitleTxt, _bsRemainTxt, _bsHourglassLbl, _bsAdLbl, _bsQueue2Lbl;
        Image _bsProgFill, _bsHourglassBtnImg, _bsAdBtnImg, _bsQueue2BtnImg;
        GameObject _bsQueue2RowGo;

        public static string FormatShortDuration(float sec)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(sec));
            if (s < 60) return $"{s}秒";
            if (s < 3600)
            {
                int m = s / 60;
                int r = s % 60;
                return r > 0 ? $"{m}分{r:00}秒" : $"{m}分钟";
            }
            int h = s / 3600;
            int rm = (s % 3600) / 60;
            return rm > 0 ? $"{h}时{rm}分" : $"{h}小时";
        }

        bool IsAnyRetentionModalOpen()
        {
            return (_retentionModal != null && _retentionModal.activeSelf)
                || (_offlineModal != null && _offlineModal.activeSelf)
                || (_fishMarketModal != null && _fishMarketModal.activeSelf)
                || (_buildSpeedModal != null && _buildSpeedModal.activeSelf);
        }

        void CloseRetentionAndGoalsModals()
        {
            if (_retentionModal != null) _retentionModal.SetActive(false);
            if (_offlineModal != null) _offlineModal.SetActive(false);
            if (_fishMarketModal != null) _fishMarketModal.SetActive(false);
            if (_buildSpeedModal != null) _buildSpeedModal.SetActive(false);
        }

        void BuildRetentionAndGoalsModals()
        {
            BuildRetentionJournalModal();
            BuildOfflineSummaryModal();
            BuildFishMarketModal();
            BuildNodeSpeedupModal();
        }

        void JumpByQuestAction(ForestSurvivalSim.QuestActionKind kind)
        {
            CloseAllModals();
            switch (kind)
            {
                case ForestSurvivalSim.QuestActionKind.BuildOrUpgradeNode:
                    OpenQuickBuildList(showWarehouse: false);
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenWorkshop:
                {
                    CampNode ws = _sim.Find("sawmill");
                    if (ws != null && ws.state == NodeState.Active) OpenWorkshopDrawer(ws, 0);
                    else OpenQuickBuildList(showWarehouse: false);
                    break;
                }
                case ForestSurvivalSim.QuestActionKind.OpenFarmDrawer:
                    OpenFarmDrawer();
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenRanchDrawer:
                    OpenRanchDrawer();
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenResidentOrders:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.Orders)) OpenResidentDemandDrawer();
                    else OpenQuickBuildList(showWarehouse: false);
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenHeroGrowth:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.HeroGrowth)) OpenHeroModal(1);
                    else SpawnScreenCenterBanner("完成首单居民需求后解锁英雄系统！");
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenHeroDelegation:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.Delegation)) OpenHeroModal(0);
                    else OpenQuickBuildList(showWarehouse: false);
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenFishing:
                {
                    CampNode dock = _sim.Find("river_dock");
                    if (dock != null && dock.state == NodeState.Active) EnterFishingMode();
                    else JumpToNodeById("river_dock");
                    break;
                }
                case ForestSurvivalSim.QuestActionKind.OpenCaravan:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.RadioGacha)) OpenRadioRecruitModal();
                    else JumpToNodeById("radio_post");
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenCityRun:
                    if (_sim.CanLaunchCityRun) OpenCityDistrictSelector();
                    else JumpToNodeById("relic_truck");
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenBattle:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.Battle)) OpenStagePosterModal();
                    else SpawnScreenCenterBanner("完成首单居民需求后解锁荒野防线迎击！");
                    break;
                case ForestSurvivalSim.QuestActionKind.OpenWarGarage:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.WarGarage)) OpenWarGarageModal(0);
                    else JumpToNodeById("relic_truck");
                    break;
                default:
                    OpenQuickBuildList(showWarehouse: false);
                    break;
            }
        }

        // =====================================================================
        // 1. 生存日志弹窗（每日活跃 / 7日目标 / 观影福利）
        // =====================================================================
        void BuildRetentionJournalModal()
        {
            _retentionModal = MakeModalMask("RetentionJournalModal", 0.72f, CloseAllModals);

            Image shell = ForestUiWidgets.MakeSlicedImage("JournalShell", _retentionModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -8f), new Vector2(676f, 976f), true);
            _retentionCardRt = shell.rectTransform;

            ForestUiWidgets.MakeText("Title", shell.transform, "末日生存日志", 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-120f, 44f), outline: true);

            ForestUiWidgets.MakeJellyButton("BtnClose", shell.transform, ForestComicUiSkin.BtnRed, "×", 26,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(48f, 48f),
                CloseAllModals, out _);

            string[] tabTitles = { "每日活跃", "7日目标", "观影好礼" };
            for (int t = 0; t < 3; t++)
            {
                int tabIdx = t;
                float tx = -208f + t * 208f;
                Image tb = ForestUiWidgets.MakeSlicedImage("RetTab_" + t, shell.transform,
                    t == 0 ? ForestComicUiSkin.WwTabActive : ForestComicUiSkin.WwTabIdle, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(tx, -68f), new Vector2(198f, 52f), true);
                _retTabImgs[t] = tb;
                var btn = tb.gameObject.AddComponent<Button>();
                btn.targetGraphic = tb;
                ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, true);
                btn.onClick.AddListener(() =>
                {
                    _retentionTab = tabIdx;
                    RefreshRetentionJournalModal();
                });

                _retTabLbls[t] = ForestUiWidgets.MakeText("Lbl", tb.transform, tabTitles[t], 21, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

                _retTabDots[t] = ForestUiWidgets.MakeIcon("Dot", tb.transform, ForestComicUiSkin.HudBangDiamond,
                    new Vector2(82f, 18f), new Vector2(22f, 22f)).gameObject;
                _retTabDots[t].SetActive(false);
            }

            Image body = ForestUiWidgets.MakeSlicedImage("BodySheet", shell.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(644f, 834f), false);

            // --- Page 0: 每日活跃 ---
            RectTransform p0 = ForestUiWidgets.Stretch("Page0_Daily", body.transform);
            _retPages[0] = p0.gameObject;

            Image chestStrip = ForestUiWidgets.MakeSlicedImage("ChestStrip", p0,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(616f, 152f), false);

            _retDailyPtsTxt = ForestUiWidgets.MakeText("PtsTxt", chestStrip.transform, "今日活跃度：0 / 100", 20,
                ForestComicUiSkin.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -10f), new Vector2(-36f, 28f), outline: false);

            ForestUiWidgets.MakeRoundedProgressBar("DailyProgBar", chestStrip.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -44f), new Vector2(580f, 18f),
                new Color32(246, 172, 34, 255), out _retDailyPtsFill, innerPad: 2f);

            for (int c = 0; c < 5; c++)
            {
                int cIdx = c;
                float cx = -232f + c * 116f;
                Image cBg = ForestUiWidgets.MakeSlicedImage("Chest_" + c, chestStrip.transform,
                    ForestComicUiSkin.ClippedCardBlue, Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(cx, 10f), new Vector2(104f, 74f), true);
                _retChestBgs[c] = cBg;
                var cBtn = cBg.gameObject.AddComponent<Button>();
                cBtn.targetGraphic = cBg;
                ForestUiWidgets.AttachButtonFeedback(cBtn, GameSfx.UiClick, true);
                cBtn.onClick.AddListener(() => OnClaimDailyChestClicked(cIdx));

                ForestUiWidgets.MakeIcon("Ico", cBg.transform,
                    ForestComicUiSkin.GetUiArt("ww_order_gift_box", ForestComicUiSkin.ResIcon(SurvRes.ChoiceResBox)),
                    new Vector2(0f, 12f), new Vector2(40f, 40f));
                _retChestLbls[c] = ForestUiWidgets.MakeText("Lbl", cBg.transform, $"{ForestSurvivalSim.DailyChestThresholds[c]}点", 15,
                    Color.white, TextAnchor.LowerCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(-4f, -4f), outline: true);
                _retChestDots[c] = ForestUiWidgets.MakeIcon("Dot", cBg.transform, ForestComicUiSkin.RedDotBadge,
                    new Vector2(40f, 26f), new Vector2(20f, 20f)).gameObject;
                _retChestDots[c].SetActive(false);
            }

            RectTransform dailyScroll = MakeVerticalScrollArea("DailyTaskScroll", p0,
                new Vector2(0f, -84f), new Vector2(616f, 646f), 9 * 88f + 16f);

            for (int i = 0; i < 9; i++)
            {
                int tIdx = i;
                Image row = ForestUiWidgets.MakeSlicedImage("TaskRow_" + i, dailyScroll,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -8f - i * 88f), new Vector2(596f, 80f), false);
                _retTaskRows[i] = row.gameObject;

                _retTaskTitleTxts[i] = ForestUiWidgets.MakeText("Title", row.transform, "每日任务", 19,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(18f, -12f), new Vector2(-170f, 28f), outline: false);
                _retTaskSubTxts[i] = ForestUiWidgets.MakeText("Sub", row.transform, "进度 0/1 · +15 活跃", 15,
                    ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(18f, 12f), new Vector2(-170f, 24f), outline: false);

                Button actBtn = ForestUiWidgets.MakeJellyButton("BtnAct_" + i, row.transform,
                    ForestComicUiSkin.BtnBlue, "前往", 18,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(126f, 50f),
                    () => OnDailyTaskBtnClicked(tIdx), out _retTaskBtnLbls[i]);
                _retTaskBtnImgs[i] = actBtn.GetComponent<Image>();
            }

            // --- Page 1: 7日目标 ---
            RectTransform p1 = ForestUiWidgets.Stretch("Page1_SevenDay", body.transform);
            _retPages[1] = p1.gameObject;

            Image s7Top = ForestUiWidgets.MakeSlicedImage("S7TopBar", p1,
                ForestComicUiSkin.BattleGlassPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(616f, 64f), false);
            _ret7DaySummaryTxt = ForestUiWidgets.MakeText("S7Sum", s7Top.transform, "生存第 1 天 · 完成 7 日里程碑领史诗大礼", 19,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, 0f), outline: true);

            RectTransform s7Scroll = MakeVerticalScrollArea("SevenDayScroll", p1,
                new Vector2(0f, -40f), new Vector2(616f, 732f), SevenDayGoalUiCount * 102f + 16f);

            for (int i = 0; i < SevenDayGoalUiCount; i++)
            {
                int gIdx = i;
                Image row = ForestUiWidgets.MakeSlicedImage("Goal7Row_" + i, s7Scroll,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -8f - i * 102f), new Vector2(596f, 94f), false);

                Image dayChip = ForestUiWidgets.MakeSlicedImage("DayChip", row.transform,
                    ForestComicUiSkin.ClippedCardOrange, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(12f, 0f), new Vector2(78f, 68f), false);
                _ret7DayBadges[i] = ForestUiWidgets.MakeText("Day", dayChip.transform, $"第{i + 1}天", 18,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

                _ret7DayTitles[i] = ForestUiWidgets.MakeText("Title", row.transform, "目标名称", 18,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(104f, -12f), new Vector2(-254f, 30f), outline: false);
                _ret7DayRewards[i] = ForestUiWidgets.MakeText("Rw", row.transform, "奖励说明", 15,
                    ForestComicUiSkin.AccentPurple, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(104f, 12f), new Vector2(-254f, 34f), outline: false);

                Button actBtn = ForestUiWidgets.MakeJellyButton("BtnGoal7_" + i, row.transform,
                    ForestComicUiSkin.BtnBlue, "前往", 17,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(130f, 52f),
                    () => OnSevenDayGoalBtnClicked(gIdx), out _ret7DayBtnLbls[i]);
                _ret7DayBtnImgs[i] = actBtn.GetComponent<Image>();
            }

            // --- Page 2: 观影福利 ---
            RectTransform p2 = ForestUiWidgets.Stretch("Page2_AdMilestones", body.transform);
            _retPages[2] = p2.gameObject;

            Image adTop = ForestUiWidgets.MakeSlicedImage("AdTopBar", p2,
                ForestComicUiSkin.BattleGlassPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(616f, 82f), false);
            _retAdSummaryTxt = ForestUiWidgets.MakeText("AdSum", adTop.transform, "今日已看激励视频：0 次 · 纯自选零打扰，累计再送好礼！", 18,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f), outline: true);

            string[] msLabels = { "铜币+180 · 加速沙漏×1", "招募卡×1 · 英雄经验+500", "英雄勋章×2 · 战车燃油+2", "万能碎片×5 · 招募卡×2" };
            for (int i = 0; i < 4; i++)
            {
                int mIdx = i;
                Image row = ForestUiWidgets.MakeSlicedImage("AdMsRow_" + i, p2,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -110f - i * 116f), new Vector2(616f, 104f), false);

                Image badge = ForestUiWidgets.MakeSlicedImage("Badge", row.transform,
                    i >= 2 ? ForestComicUiSkin.ClippedCardOrange : ForestComicUiSkin.ClippedCardPurple, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(14f, 0f), new Vector2(82f, 76f), false);
                ForestUiWidgets.MakeText("Num", badge.transform, $"{ForestSurvivalSim.DailyAdMilestoneThresholds[i]}次", 22,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

                _retAdMsTitles[i] = ForestUiWidgets.MakeText("Title", row.transform, $"今日累计观看 {ForestSurvivalSim.DailyAdMilestoneThresholds[i]} 次视频", 19,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(110f, -16f), new Vector2(-270f, 30f), outline: false);
                _retAdMsRewards[i] = ForestUiWidgets.MakeText("Rw", row.transform, msLabels[i], 16,
                    ForestComicUiSkin.AccentGreen, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(110f, 16f), new Vector2(-270f, 30f), outline: false);

                Button btn = ForestUiWidgets.MakeJellyButton("BtnAdMs_" + i, row.transform,
                    ForestComicUiSkin.BtnGrey, "未达成", 18,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(132f, 54f),
                    () => OnClaimAdMilestoneClicked(mIdx), out _retAdMsBtnLbls[i]);
                _retAdMsBtnImgs[i] = btn.GetComponent<Image>();
            }

            Image buffCard = ForestUiWidgets.MakeSlicedImage("ActiveBuffsCard", p2,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(616f, 200f), false);

            ForestUiWidgets.MakeText("BuffHdr", buffCard.transform, "当前营地限时增益与常用快捷激励", 18,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -12f), new Vector2(-36f, 26f), outline: false);
            _retAdBuffsTxt = ForestUiWidgets.MakeText("BuffVal", buffCard.transform, "", 16,
                ForestComicUiSkin.InkMuted, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -44f), new Vector2(-36f, 76f), outline: false);

            ForestUiWidgets.MakeJellyButton("BtnQuickQueue2", buffCard.transform, ForestComicUiSkin.BtnBlue, "视频开第2施工队", 16,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 16f), new Vector2(276f, 52f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.SecondBuilderQueue, "生存日志-第2施工队",
                        () => { SpawnScreenCenterBanner(_sim.ApplyAdSecondBuilderQueue()); RefreshRetentionJournalModal(); },
                        err => SpawnScreenCenterBanner(err));
                }, out _);

            ForestUiWidgets.MakeJellyButton("BtnQuickOverclock", buffCard.transform, ForestComicUiSkin.BtnOrange, "视频工坊2×超频", 16,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150f, 16f), new Vector2(276f, 52f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.WorkshopOverclock, "生存日志-工坊超频",
                        () => { SpawnScreenCenterBanner(_sim.ApplyAdWorkshopOverclock()); RefreshRetentionJournalModal(); },
                        err => SpawnScreenCenterBanner(err));
                }, out _);

            _retentionModal.SetActive(false);
        }

        public void OpenRetentionGoalsModal(int tab = 0)
        {
            CloseAllModals();
            _sim.EnsureDailyReset();
            _retentionTab = Mathf.Clamp(tab, 0, 2);
            RefreshRetentionJournalModal();
            _retentionModal.SetActive(true);
            ComicModalAnimator.PlayPopIn(_retentionModal, _retentionCardRt);
        }

        void RefreshRetentionJournalModal()
        {
            if (_retentionModal == null) return;
            _sim.EnsureDailyReset();

            for (int t = 0; t < 3; t++)
            {
                bool active = t == _retentionTab;
                _retPages[t].SetActive(active);
                _retTabImgs[t].sprite = active ? ForestComicUiSkin.WwTabActive : ForestComicUiSkin.WwTabIdle;
                _retTabLbls[t].color = active ? Color.white : (Color)ForestComicUiSkin.InkDark;
                ForestUiWidgets.SetComicOutline(_retTabLbls[t], active);
            }

            // Tab 0: 每日活跃
            int pts = _sim.GetDailyActivityPoints();
            _retDailyPtsTxt.text = $"今日活跃度：{pts} / 100   (每日 0 点刷新)";
            _retDailyPtsFill.fillAmount = Mathf.Clamp01(pts / 100f);

            bool anyDailyDot = false;
            for (int c = 0; c < 5; c++)
            {
                bool claimed = (_sim.DailyChestClaimedMask & (1 << c)) != 0;
                bool ready = !claimed && pts >= ForestSurvivalSim.DailyChestThresholds[c];
                if (ready) anyDailyDot = true;
                _retChestBgs[c].sprite = claimed ? ForestComicUiSkin.ClippedCardGrey
                    : (ready ? ForestComicUiSkin.ClippedCardOrange : ForestComicUiSkin.ClippedCardBlue);
                _retChestLbls[c].text = claimed ? "已领" : (ready ? "可领!" : $"{ForestSurvivalSim.DailyChestThresholds[c]}点");
                _retChestDots[c].SetActive(ready);
            }

            DailyTaskInfo[] tasks = _sim.GetDailyTasks();
            for (int i = 0; i < 9 && i < tasks.Length; i++)
            {
                DailyTaskInfo tk = tasks[i];
                if (tk.canClaim) anyDailyDot = true;
                _retTaskTitleTxts[i].text = tk.title;
                _retTaskSubTxts[i].text = $"进度 {tk.cur}/{tk.target}  ·  奖励 +{tk.activityPts} 活跃度";
                if (tk.claimed)
                {
                    _retTaskBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _retTaskBtnLbls[i].text = "已领取";
                }
                else if (tk.canClaim)
                {
                    _retTaskBtnImgs[i].sprite = ForestComicUiSkin.BtnGreen;
                    _retTaskBtnLbls[i].text = "领 取";
                }
                else
                {
                    _retTaskBtnImgs[i].sprite = ForestComicUiSkin.BtnBlue;
                    _retTaskBtnLbls[i].text = "前 往";
                }
            }
            _retTabDots[0].SetActive(anyDailyDot);

            // Tab 1: 7日目标
            SevenDayGoalInfo[] goals = _sim.GetSevenDayGoals();
            int claimed7 = _sim.GetSevenDayClaimedCount();
            _ret7DaySummaryTxt.text = $"当前第 {_sim.LoginDayCount} 天  ·  已完成 {claimed7}/{goals.Length} 项七日生存目标";
            bool any7Dot = false;
            for (int i = 0; i < SevenDayGoalUiCount && i < goals.Length; i++)
            {
                SevenDayGoalInfo g = goals[i];
                if (g.canClaim) any7Dot = true;
                _ret7DayBadges[i].text = $"第{g.day}天";
                _ret7DayTitles[i].text = $"{g.title} ({g.cur}/{g.target})";
                _ret7DayRewards[i].text = $"奖励：{g.rewardLabel}";
                if (g.claimed)
                {
                    _ret7DayBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _ret7DayBtnLbls[i].text = "已领取";
                }
                else if (!g.dayUnlocked)
                {
                    _ret7DayBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _ret7DayBtnLbls[i].text = $"第{g.day}天开";
                }
                else if (g.canClaim)
                {
                    _ret7DayBtnImgs[i].sprite = ForestComicUiSkin.BtnGreen;
                    _ret7DayBtnLbls[i].text = "领大奖";
                }
                else
                {
                    _ret7DayBtnImgs[i].sprite = ForestComicUiSkin.BtnBlue;
                    _ret7DayBtnLbls[i].text = "前 往";
                }
            }
            _retTabDots[1].SetActive(any7Dot);

            // Tab 2: 观影福利
            _retAdSummaryTxt.text = $"今日已观看激励视频：{_sim.DailyAdsWatched} 次  ·  零强制广告，看视频领累计补给！";
            bool anyAdDot = false;
            for (int i = 0; i < 4; i++)
            {
                int th = ForestSurvivalSim.DailyAdMilestoneThresholds[i];
                bool claimed = (_sim.DailyAdMilestoneMask & (1 << i)) != 0;
                bool ready = !claimed && _sim.DailyAdsWatched >= th;
                if (ready) anyAdDot = true;
                _retAdMsTitles[i].text = $"累计观看 {th} 次视频 ({Mathf.Min(_sim.DailyAdsWatched, th)}/{th})";
                if (claimed)
                {
                    _retAdMsBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _retAdMsBtnLbls[i].text = "已领取";
                }
                else if (ready)
                {
                    _retAdMsBtnImgs[i].sprite = ForestComicUiSkin.BtnGreen;
                    _retAdMsBtnLbls[i].text = "领 取";
                }
                else
                {
                    _retAdMsBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _retAdMsBtnLbls[i].text = "未达成";
                }
            }
            _retTabDots[2].SetActive(anyAdDot);

            string q2Str = _sim.SecondBuilderSec > 0f ? $"已激活 ({FormatShortDuration(_sim.SecondBuilderSec)})" : "未开启";
            string ocStr = _sim.WorkshopOverclockSec > 0f ? $"2×中 ({FormatShortDuration(_sim.WorkshopOverclockSec)})" : "未开启";
            string bfStr = _sim.DefeatBreakthroughBuffSec > 0f ? $"+20% ({FormatShortDuration(_sim.DefeatBreakthroughBuffSec)})" : "未开启";
            _retAdBuffsTxt.text = $"第2施工队：{q2Str}   ·   工坊2×超频：{ocStr}\n迎击破壁+20%：{bfStr}   ·   当前战车燃油：{_sim.DieselFuel}/{ForestSurvivalSim.MaxDieselFuel}";
        }

        void OnClaimDailyChestClicked(int idx)
        {
            if (_sim.TryClaimDailyChest(idx, out string msg))
            {
                ForestAudioManager.Play(GameSfx.QuestClaim, 0.92f, 0.03f, 0.12f);
                SpawnScreenCenterBanner(msg);
                RefreshRetentionJournalModal();
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                SpawnScreenCenterBanner(msg);
            }
        }

        void OnDailyTaskBtnClicked(int idx)
        {
            DailyTaskInfo[] tasks = _sim.GetDailyTasks();
            if (idx < 0 || idx >= tasks.Length) return;
            if (tasks[idx].claimed) return;
            if (tasks[idx].canClaim)
            {
                if (_sim.TryClaimDailyTask(idx, out string msg))
                {
                    ForestAudioManager.Play(GameSfx.QuestClaim, 0.90f, 0.04f, 0.10f);
                    SpawnScreenCenterBanner(msg);
                    RefreshRetentionJournalModal();
                }
                return;
            }
            JumpByQuestAction(tasks[idx].jumpAction);
        }

        void OnSevenDayGoalBtnClicked(int idx)
        {
            SevenDayGoalInfo[] goals = _sim.GetSevenDayGoals();
            if (idx < 0 || idx >= goals.Length) return;
            if (goals[idx].claimed) return;
            if (!goals[idx].dayUnlocked)
            {
                SpawnScreenCenterBanner($"累计登录第 {goals[idx].day} 天解锁该七日里程碑奖励！");
                return;
            }
            if (goals[idx].canClaim)
            {
                if (_sim.TryClaimSevenDayGoal(idx, out string msg))
                {
                    ForestAudioManager.Play(GameSfx.HeroReveal, 0.90f, 0.03f, 0.14f);
                    SpawnScreenCenterBanner(msg);
                    RefreshRetentionJournalModal();
                }
                return;
            }
            JumpByQuestAction(goals[idx].jumpAction);
        }

        void OnClaimAdMilestoneClicked(int idx)
        {
            if (_sim.TryClaimDailyAdMilestone(idx, out string msg))
            {
                ForestAudioManager.Play(GameSfx.QuestClaim, 0.92f, 0.03f, 0.12f);
                SpawnScreenCenterBanner(msg);
                RefreshRetentionJournalModal();
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                SpawnScreenCenterBanner(msg);
            }
        }

        // =====================================================================
        // 2. 离线收益结算弹窗（含视频 2× 翻倍领取）
        // =====================================================================
        void BuildOfflineSummaryModal()
        {
            _offlineModal = MakeModalMask("OfflineSummaryModal", 0.76f, null);

            Image shell = ForestUiWidgets.MakeSlicedImage("OfflineShell", _offlineModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(636f, 680f), true);
            _offlineCardRt = shell.rectTransform;

            ForestUiWidgets.MakeText("Title", shell.transform, "欢迎回到山谷营地", 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f), new Vector2(-40f, 44f), outline: true);

            _offDurTxt = ForestUiWidgets.MakeText("Dur", shell.transform, "离线时长：1小时30分", 19,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(-40f, 30f), outline: true);

            Image body = ForestUiWidgets.MakeSlicedImage("OfflineBody", shell.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(604f, 556f), false);

            // 巡逻挂机收益区
            Image pBox = ForestUiWidgets.MakeSlicedImage("PatrolBox", body.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f), new Vector2(568f, 134f), false);
            ForestUiWidgets.MakeText("PHdr", pBox.transform, "哨卡巡逻累计产出（可视频翻倍 2×）", 19,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -12f), new Vector2(-36f, 28f), outline: false);
            _offPatrolTxt = ForestUiWidgets.MakeText("PVal", pBox.transform, "", 18,
                ForestComicUiSkin.AccentGreen, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(18f, 14f), new Vector2(-36f, 70f), outline: false);

            // 营地离线完工进度
            Image cBox = ForestUiWidgets.MakeSlicedImage("CampBox", body.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -164f), new Vector2(568f, 134f), false);
            ForestUiWidgets.MakeText("CHdr", cBox.transform, "营地生产与农牧进度", 19,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -12f), new Vector2(-36f, 28f), outline: false);
            _offCampTxt = ForestUiWidgets.MakeText("CVal", cBox.transform, "", 17,
                ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(18f, 14f), new Vector2(-36f, 70f), outline: false);

            // 轻体力自动恢复区
            Image sBox = ForestUiWidgets.MakeSlicedImage("StaminaBox", body.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -312f), new Vector2(568f, 92f), false);
            _offStaminaTxt = ForestUiWidgets.MakeText("SVal", sBox.transform, "", 17,
                ForestComicUiSkin.AccentPurple, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-36f, 0f), outline: false);

            // 底部双按钮：普通领取 vs 视频 2× 翻倍
            ForestUiWidgets.MakeJellyButton("BtnOffNormal", body.transform, ForestComicUiSkin.BtnBlue, "普通领取", 21,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-144f, 26f), new Vector2(256f, 74f),
                () => OnOfflineClaimClicked(doubleWithAd: false), out _);

            Button dblBtn = ForestUiWidgets.MakeJellyButton("BtnOffDouble", body.transform, ForestComicUiSkin.BtnOrange, "视频 2× 翻倍领", 21,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(144f, 26f), new Vector2(276f, 74f),
                () => OnOfflineClaimClicked(doubleWithAd: true), out _offDoubleBtnLbl);
            _offDoubleBtnImg = dblBtn.GetComponent<Image>();

            _offlineModal.SetActive(false);
        }

        public void OpenOfflineSummaryModal()
        {
            if (_offlineModal == null) return;
            CloseAllModals();
            OfflineProgressSummary s = _sim.PendingOfflineSummary;
            _sim.GetPatrolPendingRewards(out int patExp, out int patCoins, out int patBooks, out int patMins);

            int mins = Mathf.Max(1, Mathf.FloorToInt(s.elapsedSec / 60f));
            string durStr = mins >= 60 ? $"{mins / 60}小时{mins % 60}分" : $"{mins}分钟";
            _offDurTxt.text = $"离线时长：{durStr}（挂机收益上限 12 小时）";

            int showExp = Mathf.Max(patExp, s.patrolExpPreview);
            int showCoins = Mathf.Max(patCoins, s.patrolCoinsPreview);
            int showBooks = Mathf.Max(patBooks, s.patrolBooksPreview);
            _offPatrolTxt.text = $"英雄经验 +{showExp}   ·   营地铜币 +{showCoins}" + (showBooks > 0 ? $"   ·   技能书 +{showBooks}" : "") +
                $"\n（当前累计巡逻 {patMins} 分钟）";

            var campLines = new List<string>(4);
            if (s.buildingsReadyCount > 0) campLines.Add($"建筑完工待敲锤 ×{s.buildingsReadyCount}");
            if (s.workshopItemsFinished > 0) campLines.Add($"工坊生产完工 ×{s.workshopItemsFinished}");
            if (s.farmPlotsRipened > 0) campLines.Add($"农田作物成熟 ×{s.farmPlotsRipened}");
            if (s.ranchPensReady > 0) campLines.Add($"畜牧棚可收获 ×{s.ranchPensReady}");
            _offCampTxt.text = campLines.Count > 0 ? string.Join("   ·   ", campLines) : "营地居民已稳定轮值，工坊与农牧一切就绪！";

            _offStaminaTxt.text = $"燃油恢复 +{s.fuelRegened}（现 {_sim.DieselFuel}/{ForestSurvivalSim.MaxDieselFuel}）  ·  鱼饵恢复 +{s.baitRegened}（现 {_sim.FishBait}/{ForestSurvivalSim.MaxFishBait}）";

            bool canAd = _sim.CanWatchAd(MoriAdPlacement.OfflineOrPatrolDouble, out _);
            _offDoubleBtnImg.sprite = canAd ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
            _offDoubleBtnLbl.text = canAd ? "视频 2× 翻倍领" : "今日翻倍已用完";

            _offlineModal.SetActive(true);
            ComicModalAnimator.PlayPopIn(_offlineModal, _offlineCardRt);
        }

        void OnOfflineClaimClicked(bool doubleWithAd)
        {
            if (doubleWithAd)
            {
                MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.OfflineOrPatrolDouble, "离线收益2倍",
                    () =>
                    {
                        if (_sim.TryClaimPatrolChest(out int exp, out int coins, out int books, out string msg, doubleReward: true))
                        {
                            ForestAudioManager.Play(GameSfx.QuestClaim, 0.94f, 0.03f, 0.12f);
                            SpawnScreenCenterBanner(msg);
                        }
                        else
                        {
                            int bonusCoins = Mathf.RoundToInt(120 * _sim.GetStageEconomyScale());
                            _sim.Coins += bonusCoins;
                            SpawnScreenCenterBanner($"视频翻倍补给已入库：营地铜币 +{bonusCoins}！");
                        }
                        _sim.HasPendingOfflineModal = false;
                        _sim.PendingOfflineSummary = default;
                        _offlineModal.SetActive(false);
                    },
                    err => SpawnScreenCenterBanner(err));
                return;
            }

            if (_sim.TryClaimPatrolChest(out _, out _, out _, out string nMsg, doubleReward: false))
            {
                ForestAudioManager.Play(GameSfx.QuestClaim, 0.90f, 0.04f, 0.10f);
                SpawnScreenCenterBanner(nMsg);
            }
            _sim.HasPendingOfflineModal = false;
            _sim.PendingOfflineSummary = default;
            _offlineModal.SetActive(false);
        }

        // =====================================================================
        // 3. 溪畔鱼市弹窗（鲜鱼换高价值养成物资 + 鲜鱼沤肥 + 蔬制鱼饵/视频补饵）
        // =====================================================================
        void BuildFishMarketModal()
        {
            _fishMarketModal = MakeModalMask("FishMarketModal", 0.72f, CloseAllModals);

            Image shell = ForestUiWidgets.MakeSlicedImage("FishMarketShell", _fishMarketModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(656f, 824f), true);
            _fishMarketCardRt = shell.rectTransform;

            ForestUiWidgets.MakeText("Title", shell.transform, "溪畔鱼市 · 鲜鱼收购与补饵", 27, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-120f, 40f), outline: true);

            ForestUiWidgets.MakeJellyButton("BtnClose", shell.transform, ForestComicUiSkin.BtnRed, "×", 25,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(46f, 46f),
                () => _fishMarketModal.SetActive(false), out _);

            _fmResHeaderTxt = ForestUiWidgets.MakeText("ResHdr", shell.transform, "鲜鱼: 0 · 鱼饵: 15/20 · 蔬菜: 0", 17,
                ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -58f), new Vector2(-40f, 28f), outline: true);

            Image body = ForestUiWidgets.MakeSlicedImage("Body", shell.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(624f, 706f), false);

            for (int i = 0; i < 3; i++)
            {
                int oIdx = i;
                Image row = ForestUiWidgets.MakeSlicedImage("FmOffer_" + i, body.transform,
                    ForestComicUiSkin.WwSubPanel, Color.white,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -16f - i * 124f), new Vector2(592f, 112f), false);

                ForestUiWidgets.MakeIcon("Ico", row.transform, ForestComicUiSkin.ResIcon(SurvRes.Fish),
                    new Vector2(-246f, 0f), new Vector2(58f, 58f));

                _fmOfferTitles[i] = ForestUiWidgets.MakeText("Title", row.transform, "鱼市收购", 20,
                    ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(92f, -18f), new Vector2(-250f, 30f), outline: false);
                _fmOfferSubs[i] = ForestUiWidgets.MakeText("Sub", row.transform, "消耗鲜鱼", 16,
                    ForestComicUiSkin.InkMuted, TextAnchor.LowerLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(92f, 18f), new Vector2(-250f, 34f), outline: false);

                Button btn = ForestUiWidgets.MakeJellyButton("BtnBuy_" + i, row.transform,
                    ForestComicUiSkin.BtnGreen, "兑 换", 19,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(138f, 56f),
                    () => OnFishMarketBuyClicked(oIdx), out _fmOfferBtnLbls[i]);
                _fmOfferBtnImgs[i] = btn.GetComponent<Image>();
            }

            // 实用闭环行 1：鲜鱼×2 → 有机堆肥×2（回流农田/牧场）
            Image compRow = ForestUiWidgets.MakeSlicedImage("FmCompostRow", body.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -402f), new Vector2(592f, 118f), false);
            ForestUiWidgets.MakeIcon("Ico", compRow.transform, ForestComicUiSkin.ResIcon(SurvRes.Compost),
                new Vector2(-246f, 0f), new Vector2(58f, 58f));
            ForestUiWidgets.MakeText("Title", compRow.transform, "鲜鱼制取有机堆肥 (农牧联动)", 19,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(92f, -18f), new Vector2(-250f, 28f), outline: false);
            _fmCompostSubTxt = ForestUiWidgets.MakeText("Sub", compRow.transform, "鲜鱼×2 → 有机堆肥×2", 16,
                ForestComicUiSkin.AccentGreen, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(92f, 18f), new Vector2(-250f, 36f), outline: false);
            Button compBtn = ForestUiWidgets.MakeJellyButton("BtnCompost", compRow.transform,
                ForestComicUiSkin.BtnBlue, "制肥 +2", 18,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(138f, 56f),
                () =>
                {
                    if (_sim.TryCraftFishCompost(out string msg))
                    {
                        ForestAudioManager.Play(GameSfx.PickupPop, 0.88f, 0.04f, 0.08f);
                        RefreshFishMarketModal();
                    }
                    SpawnScreenCenterBanner(msg);
                }, out _);
            _fmCompostBtnImg = compBtn.GetComponent<Image>();

            // 实用闭环行 2：农田蔬菜制饵 + 视频补饵
            Image baitRow = ForestUiWidgets.MakeSlicedImage("FmBaitRow", body.transform,
                ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(592f, 148f), false);
            ForestUiWidgets.MakeText("Title", baitRow.transform, "补充万能鱼饵（每15分钟自动恢复1枚）", 19,
                ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -14f), new Vector2(-36f, 28f), outline: false);
            _fmBaitSubTxt = ForestUiWidgets.MakeText("Sub", baitRow.transform, "蔬菜×2 → 万能鱼饵×3", 16,
                ForestComicUiSkin.InkMuted, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -46f), new Vector2(-36f, 24f), outline: false);

            Button baitBtn = ForestUiWidgets.MakeJellyButton("BtnCraftBait", baitRow.transform,
                ForestComicUiSkin.BtnGreen, "蔬×2 制3饵", 18,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-142f, 14f), new Vector2(262f, 54f),
                () =>
                {
                    if (_sim.TryCraftFishBait(out string msg))
                    {
                        ForestAudioManager.Play(GameSfx.PickupPop, 0.88f, 0.04f, 0.08f);
                        RefreshFishMarketModal();
                        if (_inFishingMode) SyncFishingUiState();
                    }
                    SpawnScreenCenterBanner(msg);
                }, out _);
            _fmBaitBtnImg = baitBtn.GetComponent<Image>();

            Button adBaitBtn = ForestUiWidgets.MakeJellyButton("BtnAdBait", baitRow.transform,
                ForestComicUiSkin.BtnOrange, "视频补饵 +10", 18,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(142f, 14f), new Vector2(262f, 54f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.FishBaitRefill, "溪畔鱼市-补鱼饵",
                        () =>
                        {
                            SpawnScreenCenterBanner(_sim.ApplyAdFishBaitRefill());
                            RefreshFishMarketModal();
                            if (_inFishingMode) SyncFishingUiState();
                        },
                        err => SpawnScreenCenterBanner(err));
                }, out _fmAdBaitLbl);
            _fmAdBaitBtnImg = adBaitBtn.GetComponent<Image>();

            _fishMarketModal.SetActive(false);
        }

        public void OpenFishMarketModal()
        {
            if (_fishMarketModal == null) return;
            _sim.EnsureDailyReset();
            RefreshFishMarketModal();
            _fishMarketModal.transform.SetAsLastSibling();
            _fishMarketModal.SetActive(true);
            ComicModalAnimator.PlayPopIn(_fishMarketModal, _fishMarketCardRt);
        }

        void RefreshFishMarketModal()
        {
            if (_fishMarketModal == null) return;
            int fish = _sim.Get(SurvRes.Fish);
            int veg = _sim.Get(SurvRes.Veggie);
            _fmResHeaderTxt.text = $"当前鲜鱼：{fish}   ·   万能鱼饵：{_sim.FishBait}/{ForestSurvivalSim.MaxFishBait}   ·   蔬菜：{veg}";

            FishMarketOfferInfo[] offers = _sim.GetFishMarketOffers();
            for (int i = 0; i < 3 && i < offers.Length; i++)
            {
                FishMarketOfferInfo o = offers[i];
                _fmOfferTitles[i].text = $"{o.title}  →  {o.rewardLabel}";
                int rem = Mathf.Max(0, o.dailyLimit - o.boughtToday);
                _fmOfferSubs[i].text = $"消耗鲜鱼 ×{o.fishCost}   ·   今日剩余 {rem}/{o.dailyLimit} 次";
                if (rem <= 0)
                {
                    _fmOfferBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _fmOfferBtnLbls[i].text = "明日再来";
                }
                else if (o.canBuy)
                {
                    _fmOfferBtnImgs[i].sprite = ForestComicUiSkin.BtnGreen;
                    _fmOfferBtnLbls[i].text = $"鲜鱼×{o.fishCost}";
                }
                else
                {
                    _fmOfferBtnImgs[i].sprite = ForestComicUiSkin.BtnGrey;
                    _fmOfferBtnLbls[i].text = $"鲜鱼×{o.fishCost}";
                }
            }

            _fmCompostSubTxt.text = $"消耗鲜鱼×2 → 有机堆肥×2（现有堆肥：{_sim.Get(SurvRes.Compost)}）";
            _fmCompostBtnImg.sprite = fish >= 2 ? ForestComicUiSkin.BtnBlue : ForestComicUiSkin.BtnGrey;

            _fmBaitSubTxt.text = $"消耗蔬菜×2 → 万能鱼饵×3（上限 {ForestSurvivalSim.MaxFishBait}，现有蔬菜：{veg}）";
            _fmBaitBtnImg.sprite = (veg >= 2 && _sim.FishBait < ForestSurvivalSim.MaxFishBait) ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey;

            bool canAdBait = _sim.CanWatchAd(MoriAdPlacement.FishBaitRefill, out _);
            _fmAdBaitBtnImg.sprite = canAdBait ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
            _fmAdBaitLbl.text = canAdBait ? "视频补饵 +10" : "今日补饵已用完";
        }

        void OnFishMarketBuyClicked(int idx)
        {
            if (_sim.TryBuyFishMarketOffer(idx, out string msg))
            {
                ForestAudioManager.Play(GameSfx.CoinChime, 0.90f, 0.04f, 0.10f);
                RefreshFishMarketModal();
                if (_inFishingMode) SyncFishingUiState();
            }
            SpawnScreenCenterBanner(msg);
        }

        // =====================================================================
        // 4. 建筑施工加速小窗（杜绝无门槛免费秒完，清晰引导沙漏 -5m / 视频 -15m / 第2施工队）
        // =====================================================================
        void BuildNodeSpeedupModal()
        {
            _buildSpeedModal = MakeModalMask("BuildSpeedupModal", 0.68f, () => _buildSpeedModal.SetActive(false));

            Image shell = ForestUiWidgets.MakeSlicedImage("SpeedShell", _buildSpeedModal.transform,
                ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(604f, 520f), true);
            _buildSpeedCardRt = shell.rectTransform;

            _bsTitleTxt = ForestUiWidgets.MakeText("Title", shell.transform, "设施施工中", 26, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-110f, 40f), outline: true);

            ForestUiWidgets.MakeJellyButton("BtnClose", shell.transform, ForestComicUiSkin.BtnRed, "×", 24,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(44f, 44f),
                () => _buildSpeedModal.SetActive(false), out _);

            Image body = ForestUiWidgets.MakeSlicedImage("Body", shell.transform,
                ForestComicUiSkin.WwLightSheet, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(572f, 434f), false);

            _bsRemainTxt = ForestUiWidgets.MakeText("RemTxt", body.transform, "剩余工期：2分30秒（≤15秒免费收尾）", 20,
                ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(-36f, 34f), outline: false);

            ForestUiWidgets.MakeRoundedProgressBar("BsProg", body.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(512f, 24f),
                new Color32(46, 204, 113, 255), out _bsProgFill, innerPad: 2.5f);

            // 方案 1：沙漏 -5 分钟
            Button hgBtn = ForestUiWidgets.MakeJellyButton("BtnHourglass", body.transform, ForestComicUiSkin.BtnBlue, "消耗沙漏 -5 分钟 (持有 0)", 20,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(492f, 72f),
                OnUseHourglassForBuildClicked, out _bsHourglassLbl);
            _bsHourglassBtnImg = hgBtn.GetComponent<Image>();

            // 方案 2：激励视频 -15 分钟
            Button adBtn = ForestUiWidgets.MakeJellyButton("BtnAdSpeed", body.transform, ForestComicUiSkin.BtnOrange, "看视频加速 -15 分钟", 20,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(492f, 72f),
                OnWatchAdForBuildSpeedClicked, out _bsAdLbl);
            _bsAdBtnImg = adBtn.GetComponent<Image>();

            // 方案 3：第 2 施工队
            Button q2Btn = ForestUiWidgets.MakeJellyButton("BtnQueue2", body.transform, ForestComicUiSkin.BtnGreen, "视频解锁第 2 施工队 (2小时并行建2座)", 18,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(492f, 68f),
                () =>
                {
                    MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.SecondBuilderQueue, "施工窗口-第2施工队",
                        () =>
                        {
                            SpawnScreenCenterBanner(_sim.ApplyAdSecondBuilderQueue());
                            RefreshNodeSpeedupModal();
                        },
                        err => SpawnScreenCenterBanner(err));
                }, out _bsQueue2Lbl);
            _bsQueue2BtnImg = q2Btn.GetComponent<Image>();
            _bsQueue2RowGo = q2Btn.gameObject;

            _buildSpeedModal.SetActive(false);
        }

        void HandleNodeBuildSpeedupClicked(CampNode n)
        {
            if (n == null || n.state != NodeState.Constructing) return;
            if (_sim.CanFreeFinishBuild(n))
            {
                ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.88f, 0.04f, 0.08f);
                _sim.SpeedUpNodeBuild(n);
                return;
            }
            OpenNodeSpeedupModal(n);
        }

        void OpenNodeSpeedupModal(CampNode n)
        {
            if (n == null || _buildSpeedModal == null) return;
            _speedModalNode = n;
            RefreshNodeSpeedupModal();
            _buildSpeedModal.transform.SetAsLastSibling();
            _buildSpeedModal.SetActive(true);
            ComicModalAnimator.PlayPopIn(_buildSpeedModal, _buildSpeedCardRt);
        }

        void RefreshNodeSpeedupModal()
        {
            if (_buildSpeedModal == null || _speedModalNode == null) return;
            if (_speedModalNode.state != NodeState.Constructing)
            {
                _buildSpeedModal.SetActive(false);
                return;
            }

            float rem = Mathf.Max(0f, _speedModalNode.buildDuration - _speedModalNode.buildTimer);
            string title = !string.IsNullOrEmpty(_speedModalNode.activeTitle) ? _speedModalNode.activeTitle : _speedModalNode.ruinTitle;
            _bsTitleTxt.text = $"{title} · 正在施工";
            int freeThresh = _sim.CampLevel >= 10 ? 30 : 15;
            _bsRemainTxt.text = $"剩余工期：{FormatShortDuration(rem)}（≤{freeThresh}秒可免费收尾）";
            _bsProgFill.fillAmount = Mathf.Clamp01(_speedModalNode.buildTimer / Mathf.Max(1f, _speedModalNode.buildDuration));

            int hg = _sim.Get(SurvRes.SpeedHourglass);
            if (_sim.CanFreeFinishBuild(_speedModalNode))
            {
                _bsHourglassBtnImg.sprite = ForestComicUiSkin.BtnGreen;
                _bsHourglassLbl.text = "免费收尾完工！";
            }
            else
            {
                _bsHourglassBtnImg.sprite = hg > 0 ? ForestComicUiSkin.BtnBlue : ForestComicUiSkin.BtnGrey;
                _bsHourglassLbl.text = $"使用加速沙漏 -5 分钟（持有 {hg}）";
            }

            bool canAd = _sim.CanWatchAd(MoriAdPlacement.BuildSpeedup, out _);
            _bsAdBtnImg.sprite = canAd ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.BtnGrey;
            int adLeft = Mathf.Max(0, ForestSurvivalSim.GetAdDailyLimit(MoriAdPlacement.BuildSpeedup) - _sim.DailyAdUsedByPlacement[(int)MoriAdPlacement.BuildSpeedup]);
            _bsAdLbl.text = canAd ? $"看视频加速 -15 分钟（今日剩 {adLeft} 次）" : "今日视频加速次数已用完";

            bool showQ2 = _sim.SecondBuilderSec <= 0f && _sim.CanWatchAd(MoriAdPlacement.SecondBuilderQueue, out _);
            _bsQueue2RowGo.SetActive(showQ2);
            if (showQ2)
            {
                _bsQueue2BtnImg.sprite = ForestComicUiSkin.BtnGreen;
                _bsQueue2Lbl.text = "视频开启第 2 施工队（2小时并行建2座）";
            }
        }

        void OnUseHourglassForBuildClicked()
        {
            if (_speedModalNode == null || _speedModalNode.state != NodeState.Constructing)
            {
                _buildSpeedModal.SetActive(false);
                return;
            }
            if (_sim.CanFreeFinishBuild(_speedModalNode))
            {
                ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.90f, 0.04f, 0.08f);
                _sim.SpeedUpNodeBuild(_speedModalNode);
                _buildSpeedModal.SetActive(false);
                return;
            }
            if (_sim.Get(SurvRes.SpeedHourglass) <= 0)
            {
                SpawnScreenCenterBanner("加速沙漏不足！可在每日活跃宝箱、溪畔鱼市或看视频加速获取！");
                return;
            }
            _sim.Add(SurvRes.SpeedHourglass, -1);
            _speedModalNode.buildTimer = Mathf.Min(_speedModalNode.buildDuration, _speedModalNode.buildTimer + 300f);
            ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.90f, 0.04f, 0.08f);
            if (_speedModalNode.buildTimer >= _speedModalNode.buildDuration)
            {
                _sim.SpeedUpNodeBuild(_speedModalNode);
                _buildSpeedModal.SetActive(false);
            }
            else
            {
                SpawnScreenCenterBanner("已消耗 1 个加速沙漏，工期缩短 5 分钟！");
                RefreshNodeSpeedupModal();
            }
        }

        void OnWatchAdForBuildSpeedClicked()
        {
            if (_speedModalNode == null || _speedModalNode.state != NodeState.Constructing)
            {
                _buildSpeedModal.SetActive(false);
                return;
            }
            CampNode target = _speedModalNode;
            MoriAdManager.ShowRewarded(_sim, MoriAdPlacement.BuildSpeedup, "建筑施工加速",
                () =>
                {
                    _sim.ApplyAdBuildSpeedup(target, out string msg);
                    ForestAudioManager.Play(GameSfx.WorkshopSpeedup, 0.92f, 0.04f, 0.08f);
                    SpawnScreenCenterBanner(msg);
                    if (target.state != NodeState.Constructing) _buildSpeedModal.SetActive(false);
                    else RefreshNodeSpeedupModal();
                },
                err => SpawnScreenCenterBanner(err));
        }

        void RefreshRetentionEntryHud()
        {
            if (_retentionEntryRt == null || _sim == null) return;
            bool unlocked = _sim.IsFeatureUnlocked(FeatureGateId.DailyAndSevenDay);
            if (_retentionEntryRt.gameObject.activeSelf != unlocked)
                _retentionEntryRt.gameObject.SetActive(unlocked);
            if (!unlocked) return;

            bool hasDot = _sim.HasAnyRetentionRedDot();
            if (_retentionRedDot != null && _retentionRedDot.activeSelf != hasDot)
                _retentionRedDot.SetActive(hasDot);
            if (_retentionSubTxt != null)
            {
                int pts = _sim.GetDailyActivityPoints();
                _retentionSubTxt.text = hasDot ? "领奖励!" : $"目标 {pts}";
            }

            if (_buildSpeedModal != null && _buildSpeedModal.activeSelf)
                RefreshNodeSpeedupModal();
        }
    }
}
