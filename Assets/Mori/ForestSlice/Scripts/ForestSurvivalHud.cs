using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Mori.ForestSlice.ForestSurvivalSim;
using static Mori.ForestSlice.ForestTacticalArena;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《深山末日开荒》V2 商业级漫画风 UI 与全链路闭环控制器：
    /// 1. 左上星级/双轨人口(当前/供暖上限)/铜币/工程手稿/仓库上限 HUD + 右侧常驻【居民订单】入口 + 底部 6 宫格 Dock
    /// 2. 破框立体建造/升级卡：完整支持人口/供暖上限/铜币/手稿/加工件校验，缺料显示红叉 ✖ 与【去生产】【获取】【前往】一键溯源跳转！
    /// 3. 物品详情小弹窗 & 【获取途径】路由弹窗（精准还原铜币/工程手稿多途径跳转）
    /// 4. 五大生产作坊通用队列抽屉（锯木木艺坊/废铁锻造坊/裁缝防具坊/野味炊事房/山林草药坊，支持 3 原料与跨厂跳转）
    /// 5. 三槽并行【四维居民生计订单板】（餐饮/服装/医药/安居 + 5单宝箱 + 冷却刷新）+ 【山口行商驿站】大宗贸易面板
    /// </summary>
    public sealed partial class ForestSurvivalHud : MonoBehaviour
    {
        sealed class PickupToastItem
        {
            public RectTransform rt;
            public Image icon;
            public TextMeshProUGUI text;
            public CanvasGroup cg;
            public SurvRes res;
            public int amount;
            public float age;
        }

        sealed class FlyIconItem
        {
            public RectTransform rt;
            public Image img;
            public Vector2 from, to;
            public float t, dur;
            public SurvRes targetRes;
        }

        sealed class WorldTextToast
        {
            public RectTransform rt;
            public CanvasGroup cg;
            public TextMeshProUGUI txt;
            public Vector2 startPos;
            public float age;
            public string rawMsg;
        }

        sealed class TrackBubble
        {
            public RectTransform rt;
            public Image bg;
            public Image icon;
            public Image icon2;
            public TextMeshProUGUI label;
            public TextMeshProUGUI subTxt1;
            public TextMeshProUGUI subTxt2;
            public GameObject pinBadgeGo;
            public Image pinBadgeBg;
            public TextMeshProUGUI pinBadgeTxt;
            public Button btn;
            public Action onClick;
        }

        Camera _cam;
        ForestSurvivalSim _sim;
        ForestSurvivalWorld _world;
        ForestCityScavengeArena _cityArena;

        Canvas _canvas;
        RectTransform _canvasRt;

        GameObject _worldTrackLayer;
        GameObject _mainHudLayer;
        Transform _fxOverlayLayer;
        Transform _bannerOverlayLayer;

        // 顶栏与左侧精简资源栈（750 Width-First + 安全区 + 可折叠侧滑资源条）
        public static float EditorTopSafePadOverride;
        float _topSafePad;
        float _capsuleClearPad;
        float _bottomSafePad;
        bool _resDrawerExpanded;
        GameObject _resDrawerContainerGo;
        TextMeshProUGUI _resDrawerToggleTxt;
        RectTransform _resDrawerToggleRt;
        // 顶部领主头像与星级栏引用

        // RefreshMainHud 脏标记缓存（避免每帧重复字符串分配 GC）
        int _cacheLv = -1, _cacheXp = -1, _cacheXpNeed = -1, _cachePop = -1, _cachePopCap = -1;
        int _cacheCoins = -1, _cacheBp = -1, _cacheStock = -1, _cacheCap = -1, _cacheMorale = -1;
        int _cacheReadyOrders = -1, _cacheSatToday = -1, _cacheQuestIdx = -1, _cacheQuestCur = -1, _cacheQuestMax = -1;
        bool _cacheQuestDone;
        readonly Dictionary<SurvRes, int> _cacheResVals = new Dictionary<SurvRes, int>();
        int _lastHordeSec = -1;
        TextMeshProUGUI _lvStarTxt, _xpBarTxt, _popTxt, _coinTxt, _blueprintTxt, _storageCapTxt, _orderBadgeCntTxt;
        Image _xpFillImg;
        GameObject _leaderAlertDot;
        Image _topLeftLeaderBustImg;
        float _hudRedDotScanTimer;
        bool _cachedAnyAffordableBuild;
        bool _cachedAnyHeroGrowth;
        bool _cachedAnyHeroUnassigned;
        RectTransform _rightOrderEntryRt;
        GameObject _orderRightDot;
        RectTransform _caravanEntryRt;
        TextMeshProUGUI _caravanSubTxt;
        GameObject _caravanRedDot;
        readonly Dictionary<SurvRes, RectTransform> _resPillRts = new Dictionary<SurvRes, RectTransform>();
        readonly Dictionary<SurvRes, TextMeshProUGUI> _resPillTxts = new Dictionary<SurvRes, TextMeshProUGUI>();
        readonly Dictionary<SurvRes, float> _resPulseTimers = new Dictionary<SurvRes, float>();

        // 左侧尸潮挂件、左下任务浮窗、底部 6 宫格 Dock
        GameObject _hordeBadgeGo;
        TextMeshProUGUI _hordeBadgeTitleTxt;
        TextMeshProUGUI _hordeBadgeTimerTxt;
        Image _moraleAccentBar, _storageAccentBar;
        Image _questCardBg, _questCheckImg, _questFillImg, _questBangBadge;
        TextMeshProUGUI _questTitleTxt;
        GameObject _questRewardTagGo;
        TextMeshProUGUI _questRewardTxt;
        float _questPulseTimer;
        readonly Button[] _dockBtns = new Button[6];
        readonly Image[] _dockLocks = new Image[6];
        readonly GameObject[] _dockRedDots = new GameObject[6];

        // 建筑脚下轻气泡圆钮菜单
        CampNode _footMenuNode;
        RectTransform _footMenuRt;
        TextMeshProUGUI _footTitleTxt, _footRateTxt;
        Button _footBtnPrimary, _footBtnSecondary;
        Image _footIconPrimary, _footIconSecondary;
        TextMeshProUGUI _footLblPrimary, _footLblSecondary;

        // 破框立体建造/升级确认卡（支持 5 行条件 + 缺料一键跳转 + 底部星级上限红字）
        GameObject _buildCardModal;
        CampNode _pendingBuildNode;
        Image _bcIllustImg, _bcBenefitIcon;
        TextMeshProUGUI _bcTitleTxt, _bcDescTxt, _bcBenefitNameTxt, _bcBenefitFromTxt, _bcBenefitToTxt, _bcTimeTxt, _bcLvGateRedTxt, _bcBtnLbl;
        Button _bcConfirmBtn;
        readonly GameObject[] _bcCostRows = new GameObject[5];
        readonly Image[] _bcCostIcons = new Image[5];
        readonly Button[] _bcCostIconBtns = new Button[5];
        readonly TextMeshProUGUI[] _bcCostTxts = new TextMeshProUGUI[5];
        readonly Image[] _bcCostChecks = new Image[5];
        readonly Button[] _bcJumpBtns = new Button[5];
        readonly TextMeshProUGUI[] _bcJumpLbls = new TextMeshProUGUI[5];

        // 物品来源小浮窗 & 【获取途径】路由弹窗（叠在建造卡上方或独立打开！）
        GameObject _itemTipPopup;
        Image _itIcon;
        TextMeshProUGUI _itNameTxt, _itOwnTxt, _itSourceTxt;
        Action _itGoAction;

        GameObject _sourceRouteModal;
        Image _srIcon;
        TextMeshProUGUI _srNameTxt, _srOwnTxt;
        readonly GameObject[] _srRows = new GameObject[3];
        readonly Image[] _srRowIcons = new Image[3];
        readonly TextMeshProUGUI[] _srRowTitles = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _srRowLockTxts = new TextMeshProUGUI[3];
        readonly Button[] _srRowBtns = new Button[3];
        readonly Action[] _srRowActions = new Action[3];

        // 半屏五大作坊通用 5 格队列抽屉
        GameObject _workshopDrawer;
        CampNode _activeWorkshop;
        int _selectedRecipeIdx;
        TextMeshProUGUI _wsTitleTxt, _wsSelNameTxt, _wsSelStockTxt, _wsTimeTxt, _wsBtnLbl;
        Image _wsSelBigIcon, _wsReqIcon1, _wsReqIcon2, _wsReqIcon3;
        TextMeshProUGUI _wsReqTxt1, _wsReqTxt2, _wsReqTxt3;
        Button _wsReqBtn1, _wsReqBtn2, _wsReqBtn3;
        Button _wsProduceBtn, _wsUpgradeMiniBtn, _wsCollectBtn;
        TextMeshProUGUI _wsCollectLbl;
        float _lastStorageFullHintTime = -99f;
        string _lastToastMsg;
        float _lastToastTime = -99f;
        readonly Image[] _wsQueueSlotBgs = new Image[5];
        readonly Image[] _wsQueueIcons = new Image[5];
        readonly TextMeshProUGUI[] _wsQueueTimers = new TextMeshProUGUI[5];
        GameObject _wsSpeedUpPill;
        readonly GameObject[] _wsRecipeSlots = new GameObject[4];
        readonly Image[] _wsRecipeFrames = new Image[4];
        readonly Image[] _wsRecipeIcons = new Image[4];
        readonly Image[] _wsRecipeLocks = new Image[4];
        readonly TextMeshProUGUI[] _wsRecipeSubTxts = new TextMeshProUGUI[4];

        // 三槽并行【四维居民生计订单板】抽屉
        GameObject _residentDrawer;
        TextMeshProUGUI _resMoodTxt, _resRefreshBtnLbl;
        Image _resMoodFill;
        readonly Image[] _ordBusts = new Image[3];
        readonly TextMeshProUGUI[] _ordTitles = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _ordComplaints = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _ordRewards = new TextMeshProUGUI[3];
        readonly Image[] _ordReqIco1 = new Image[3];
        readonly TextMeshProUGUI[] _ordReqTxt1 = new TextMeshProUGUI[3];
        readonly Button[] _ordReqBtn1 = new Button[3];
        readonly GameObject[] _ordReqBox2 = new GameObject[3];
        readonly Image[] _ordReqIco2 = new Image[3];
        readonly TextMeshProUGUI[] _ordReqTxt2 = new TextMeshProUGUI[3];
        readonly Button[] _ordReqBtn2 = new Button[3];
        readonly Button[] _ordDeliverBtns = new Button[3];
        readonly TextMeshProUGUI[] _ordDeliverLbls = new TextMeshProUGUI[3];

        // 【短波电台 · 山口行商驿站】大宗贸易弹窗
        GameObject _caravanModal;
        TextMeshProUGUI _cvSubTxt;
        readonly Image[] _cvIcons = new Image[3];
        readonly TextMeshProUGUI[] _cvTitles = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _cvNeedTxts = new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] _cvRewardTxts = new TextMeshProUGUI[3];
        readonly Button[] _cvTradeBtns = new Button[3];
        readonly TextMeshProUGUI[] _cvTradeLbls = new TextMeshProUGUI[3];

        // 全屏《尸潮来袭》漫画海报
        GameObject _crisisModal;
        TextMeshProUGUI _crisisTimerBigTxt, _crisisTask1Txt, _crisisTask2Txt;

        // 等级提升解锁弹窗
        GameObject _levelUpModal;
        TextMeshProUGUI _lvUpNumTxt;
        readonly GameObject[] _lvUpUnlockCards = new GameObject[3];
        readonly Image[] _lvUpUnlockIcons = new Image[3];
        readonly TextMeshProUGUI[] _lvUpUnlockNames = new TextMeshProUGUI[3];

        // 新英雄高光与双页签【英雄委任(6大岗位多槽) / 英雄养成(升级·升星·防具换装)】面板
        GameObject _heroSpotlightModal;
        Image _heroSpotSunburst, _heroSpotBust;
        TextMeshProUGUI _heroSpotNameTxt, _heroSpotRoleTxt, _heroSpotBuffTxt;

        GameObject _heroAssignModal;
        int _heroActiveTab; // 0 = 英雄委任(水世界6岗位卡), 1 = 英雄养成(等级·星级·换装)
        TextMeshProUGUI _haHeaderTitleTxt;
        TextMeshProUGUI _haLeaderBannerTxt;
        Button _haTabBtn0, _haTabBtn1;
        TextMeshProUGUI _haTabLbl0, _haTabLbl1;
        GameObject _haDelegationPage, _haGrowthPage;
        TextMeshProUGUI _haGrowthResTxt;

        // Tab 0: 6 大岗位多槽委任卡
        readonly TextMeshProUGUI[] _delPostEffectTxts = new TextMeshProUGUI[6];
        readonly GameObject[] _delPostLockedHintGos = new GameObject[6];
        readonly TextMeshProUGUI[] _delPostLockedHintTxts = new TextMeshProUGUI[6];
        readonly GameObject[,] _delSlotBoxes = new GameObject[6, 4];
        readonly Image[,] _delSlotFrames = new Image[6, 4];
        readonly Image[,] _delSlotBusts = new Image[6, 4];
        readonly Image[,] _delSlotLocks = new Image[6, 4];
        readonly TextMeshProUGUI[,] _delSlotStarTags = new TextMeshProUGUI[6, 4];
        readonly TextMeshProUGUI[,] _delSlotSubTxts = new TextMeshProUGUI[6, 4];

        // Tab 1: 9 名幸存者英雄（3×3 三阵营矩阵）养成与防具换装行
        readonly GameObject[] _haRows = new GameObject[MaxHeroUiSlots];
        readonly Image[] _haRarityFrames = new Image[MaxHeroUiSlots];
        readonly Image[] _haBusts = new Image[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _haStarBadges = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _haNames = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _haDescs = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly Button[] _haLvUpBtns = new Button[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _haLvUpLbls = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly Button[] _haStarUpBtns = new Button[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _haStarUpLbls = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly Button[,] _haSkinBtns = new Button[MaxHeroUiSlots, 3];
        TextMeshProUGUI[,] _haSkinTexts;

        // 1. 山口闯关全屏美漫战前海报 (_stagePosterModal / _wavePrepModal)
        GameObject _wavePrepModal;
        Image _spPosterFullBgImg, _spLeadHeroFullImg, _spActProgFillImg;
        TextMeshProUGUI _spActProgTxt, _spFormationCntTxt;
        TextMeshProUGUI _spStageBadgeTxt, _spStageTitleTxt, _spStageSubTxt;
        Image _spBossIconImg, _spThreatTag1Bg, _spThreatTag2Bg, _spPowerStatePillBg, _spMilestoneBg;
        TextMeshProUGUI _spThreatTag1Txt, _spThreatTag2Txt, _spPowerCompareTxt, _spPowerStateTxt;
        TextMeshProUGUI _spSquadSummaryTxt, _spSynergyStripTxt, _spMilestoneTxt;
        readonly Image[] _spPreviewFrames = new Image[5];
        readonly Image[] _spPreviewBusts = new Image[5];
        readonly Image[] _spPreviewLocks = new Image[5];
        readonly TextMeshProUGUI[] _spPreviewNames = new TextMeshProUGUI[5];
        readonly TextMeshProUGUI[] _spPreviewRoles = new TextMeshProUGUI[5];
        readonly Image[] _spRewardIcons = new Image[4];
        readonly TextMeshProUGUI[] _spRewardTxts = new TextMeshProUGUI[4];

        // 2. 3x3 九宫格战术布阵弹窗 (_tacticalFormationModal)
        GameObject _tacticalFormationModal;
        int _selectedFormationHeroIdx = -1;
        TextMeshProUGUI _tfDeployCountTxt, _tfTotalPowerTxt, _tfFormationSummaryTxt, _tfRosterHintTxt;
        readonly Image[] _tfTileFrames = new Image[9];
        readonly GameObject[] _tfTileBuffGos = new GameObject[9];
        readonly Image[] _tfTileBuffBgs = new Image[9];
        readonly TextMeshProUGUI[] _tfTileBuffTxts = new TextMeshProUGUI[9];
        readonly GameObject[] _tfTilePortraitBoxes = new GameObject[9];
        readonly Image[] _tfTileBusts = new Image[9];
        readonly TextMeshProUGUI[] _tfTileNames = new TextMeshProUGUI[9];
        readonly TextMeshProUGUI[] _tfTileRoles = new TextMeshProUGUI[9];
        readonly TextMeshProUGUI[] _tfTileEmptyTxts = new TextMeshProUGUI[9];
        readonly TextMeshProUGUI[] _tfTileLaneHints = new TextMeshProUGUI[9];
        readonly GameObject[] _tfTileRemoveGos = new GameObject[9];
        readonly Button[] _tfFormationBtns = new Button[4];
        readonly Image[] _tfFormationBtnImgs = new Image[4];
        readonly TextMeshProUGUI[] _tfFormationBtnLbls = new TextMeshProUGUI[4];
        readonly Image[] _tfSynergyBgs = new Image[4];
        readonly TextMeshProUGUI[] _tfSynergyTitles = new TextMeshProUGUI[4];
        readonly TextMeshProUGUI[] _tfSynergyDescs = new TextMeshProUGUI[4];
        readonly GameObject[] _tfRosterCards = new GameObject[MaxHeroUiSlots];
        readonly Image[] _tfRosterFrames = new Image[MaxHeroUiSlots];
        readonly Image[] _tfRosterTagBgs = new Image[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _tfRosterTagTxts = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly Image[] _tfRosterBusts = new Image[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _tfRosterNames = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _tfRosterRoles = new TextMeshProUGUI[MaxHeroUiSlots];
        readonly TextMeshProUGUI[] _tfRosterPowers = new TextMeshProUGUI[MaxHeroUiSlots];

        // 3. 独立战场 HUD (_waveCombatHud — 100% 无框融入战场背景 + 微信右上角胶囊避让)
        GameObject _waveCombatHud;
        TextMeshProUGUI _wcStageNumTxt, _wcStageTimerTxt, _wcTeamPowerTxt, _wcTeamHpTxt, _wcEnemyTitleTxt, _wcEnemyHpTxt;
        Image _wcTeamHpFill, _wcEnemyHpFill;
        readonly GameObject[] _wcHeroUltReadyTagGos = new GameObject[5];
        readonly GameObject[] _wcVsHeroChipGos = new GameObject[5];
        readonly Image[] _wcVsHeroChipFrames = new Image[5];
        readonly Image[] _wcVsHeroChipIcons = new Image[5];
        readonly GameObject[] _wcVsEnemyChipGos = new GameObject[6];
        readonly Image[] _wcVsEnemyChipFrames = new Image[6];
        readonly Image[] _wcVsEnemyChipIcons = new Image[6];
        readonly Dictionary<string, Sprite> _wcEnemyChipSpriteCache = new Dictionary<string, Sprite>(24);
        Button _wcSkipBtn, _wcAutoBtn, _wcSpeedBtn;
        Image _wcSkipBtnImg, _wcAutoBtnImg, _wcSpeedBtnImg;
        TextMeshProUGUI _wcSkipLbl, _wcAutoLbl, _wcSpeedLbl;
        readonly GameObject[] _wcHeroCards = new GameObject[5];
        readonly RectTransform[] _wcHeroCardRts = new RectTransform[5];
        readonly Image[] _wcHeroFrames = new Image[5];
        readonly Image[] _wcHeroBusts = new Image[5];
        readonly TextMeshProUGUI[] _wcHeroNames = new TextMeshProUGUI[5];
        readonly Image[] _wcHeroHpFills = new Image[5];
        readonly Image[] _wcHeroShieldFills = new Image[5];
        readonly TextMeshProUGUI[] _wcHeroHpTxts = new TextMeshProUGUI[5];
        readonly Image[] _wcHeroRageFills = new Image[5];
        readonly TextMeshProUGUI[] _wcHeroRageTxts = new TextMeshProUGUI[5];
        readonly Image[] _wcHeroActionBgs = new Image[5];
        readonly TextMeshProUGUI[] _wcHeroActionTxts = new TextMeshProUGUI[5];
        readonly int[] _wcBoundHeroIdxs = new int[5];

        // 4. 挑战胜利 MVP / 战败复盘结算弹窗 (_arenaResultModal — 无框斜切漫画横幅 + 暗透托盘)
        GameObject _arenaResultModal;
        Image _arSunburst, _arRibbonImg, _arMvpBust, _arMvpFullBodyImg, _arAutoChainBtnImg, _arAutoChainCheckImg;
        TextMeshProUGUI _arRibbonTxt, _arStageSubTxt, _arMvpNameTxt, _arMvpDmgTxt;
        TextMeshProUGUI _arAutoChainLbl, _arNextStageBtnLbl, _arDefeatAdviceTxt;
        GameObject _arVictoryRoot, _arDefeatRoot;
        bool _wasInArenaBattle;
        bool _wasArenaResultShown;
        float _autoChainCountdown = 5f;

        // 快捷建造/分类仓库总览弹窗
        GameObject _quickListModal;
        GameObject _bagInventoryModal;
        GameObject _heroDetailModal;
        TextMeshProUGUI _qlTitleTxt, _qlSubCapTxt;
        Button _qlUpgradeWhBtn;
        RectTransform _qlContentRt;
        readonly List<GameObject> _qlSpawnedRows = new List<GameObject>();

        // 农牧自循环双半屏抽屉：生态选种农田 (_farmDrawer) + 山林畜牧栏 (_ranchDrawer) + 主界面温饱士气胶囊
        TextMeshProUGUI _moralePillTxt;
        GameObject _farmDrawer;
        CropSeedKind _selectedSeedKind = CropSeedKind.Veggie;
        TextMeshProUGUI _fmTitleTxt, _fmSynergyTxt, _fmYieldPreviewTxt, _fmAutoLbl, _fmMainBtnLbl;
        Button _fmMainBtn, _fmUpgradeBtn;
        readonly Image[] _fmPlotBgs = new Image[4];
        readonly Image[] _fmPlotIcons = new Image[4];
        readonly Image[] _fmPlotProgressFills = new Image[4];
        readonly TextMeshProUGUI[] _fmPlotStateTxts = new TextMeshProUGUI[4];
        readonly Button[] _fmPlotMainBtns = new Button[4];
        readonly TextMeshProUGUI[] _fmPlotMainLbls = new TextMeshProUGUI[4];
        readonly Button[] _fmPlotSubBtns = new Button[4];
        readonly TextMeshProUGUI[] _fmPlotSubLbls = new TextMeshProUGUI[4];
        readonly Image[] _fmSeedFrames = new Image[4];
        readonly TextMeshProUGUI[] _fmSeedCntTxts = new TextMeshProUGUI[4];

        GameObject _ranchDrawer;
        RanchAnimalKind _selectedRanchAnimal = RanchAnimalKind.SnowRabbit;
        TextMeshProUGUI _rnTitleTxt, _rnSynergyTxt, _rnBreedPreviewTxt, _rnAutoLbl, _rnMainBtnLbl;
        Button _rnMainBtn, _rnUpgradeBtn;
        readonly Image[] _rnPenBgs = new Image[4];
        readonly Image[] _rnPenIcons = new Image[4];
        readonly Image[] _rnPenProgressFills = new Image[4];
        readonly TextMeshProUGUI[] _rnPenStateTxts = new TextMeshProUGUI[4];
        readonly Button[] _rnPenBtns = new Button[4];
        readonly TextMeshProUGUI[] _rnPenBtnLbls = new TextMeshProUGUI[4];
        readonly Image[] _rnBreedFrames = new Image[3];
        readonly TextMeshProUGUI[] _rnBreedSubTxts = new TextMeshProUGUI[3];

        // 丧尸城街区选择卡 + 战车车间/车长整备 + 双触控搜打撤开车 HUD (详见 ForestSurvivalHud.CityAndGarage.cs)
        GameObject _citySelectModal;
        GameObject _warGarageModal;
        GameObject _cityDriveHud;
        GameObject _lootSettleModal;
        Image _lsSunburst;

        // 南岸溪流推镜钓鱼 HUD（已拆分至 ForestSurvivalHud.Fishing.cs）

        // 启动《末日囤货狂》Loading 页（含进度条与底部完整《健康游戏忠告》全文）
        GameObject _loadingOverlay;
        CanvasGroup _loadingCg;
        Image _loadingFillImg;
        TextMeshProUGUI _loadingTipTxt;
        bool _bootLoadingActive;
        bool _bootWaitSyncGate;
        float _bootLoadingElapsed;
        float _bootLoadingDuration = 2.0f;
        Action _onBootLoadingDone;

        // 双人半身漫画对话遮罩
        GameObject _comicDialogOverlay;
        Image _cdLeftBust, _cdRightBust;
        TextMeshProUGUI _cdSpeakerNameTxt, _cdLineBodyTxt;
        readonly Queue<ComicLine> _dialogQueue = new Queue<ComicLine>();

        sealed class DamagePopupItem
        {
            public RectTransform rt;
            public TextMeshProUGUI txt;
            public Vector2 startPos;
            public float age;
            public float peakScale = 1.15f;
            public float lifetime = 0.55f;
            public float riseSpeed = 52f;
            public float driftX = 0f;
        }

        // 追踪池与动效池
        readonly List<TrackBubble> _checkMarks = new List<TrackBubble>();
        readonly List<TrackBubble> _worldBubbles = new List<TrackBubble>();
        readonly List<PickupToastItem> _pickupToasts = new List<PickupToastItem>();
        readonly List<FlyIconItem> _flyIcons = new List<FlyIconItem>();
        readonly List<WorldTextToast> _worldToasts = new List<WorldTextToast>();
        readonly List<DamagePopupItem> _dmgPopups = new List<DamagePopupItem>();

        ComicGlovePointer _worldGlove;
        ComicGlovePointer _uiGlove;

        bool _panning;
        Vector3 _panTarget;
        float _panTargetOrtho;
        bool _panChangeOrtho;

        static readonly SurvRes[] HudPinnedRes =
        {
            SurvRes.Wood, SurvRes.Ration, SurvRes.Plank, SurvRes.Scrap, SurvRes.Nails, SurvRes.Cloth
        };

        public ForestCityScavengeArena CityArena => _cityArena;

        public bool IsModalOpen =>
            ForestGmConsole.IsGmPanelOpen ||
            (_loadingOverlay != null && _loadingOverlay.activeSelf) ||
            (_buildCardModal != null && _buildCardModal.activeSelf) ||
            (_itemTipPopup != null && _itemTipPopup.activeSelf) ||
            (_sourceRouteModal != null && _sourceRouteModal.activeSelf) ||
            (_workshopDrawer != null && _workshopDrawer.activeSelf) ||
            (_farmDrawer != null && _farmDrawer.activeSelf) ||
            (_ranchDrawer != null && _ranchDrawer.activeSelf) ||
            (_residentDrawer != null && _residentDrawer.activeSelf) ||
            (_caravanModal != null && _caravanModal.activeSelf) ||
            (_crisisModal != null && _crisisModal.activeSelf) ||
            (_levelUpModal != null && _levelUpModal.activeSelf) ||
            (_wwCongratsModal != null && _wwCongratsModal.activeSelf) ||
            (_heroSpotlightModal != null && _heroSpotlightModal.activeSelf) ||
            (_heroAssignModal != null && _heroAssignModal.activeSelf) ||
            (_wavePrepModal != null && _wavePrepModal.activeSelf) ||
            (_tacticalFormationModal != null && _tacticalFormationModal.activeSelf) ||
            (_arenaResultModal != null && _arenaResultModal.activeSelf) ||
            (_quickListModal != null && _quickListModal.activeSelf) ||
            (_bagInventoryModal != null && _bagInventoryModal.activeSelf) ||
            (_heroDetailModal != null && _heroDetailModal.activeSelf) ||
            (_citySelectModal != null && _citySelectModal.activeSelf) ||
            (_warGarageModal != null && _warGarageModal.activeSelf) ||
            (_lootSettleModal != null && _lootSettleModal.activeSelf) ||
            (_audioSettingsModal != null && _audioSettingsModal.activeSelf) ||
            (_comicDialogOverlay != null && _comicDialogOverlay.activeSelf) ||
            IsAnyRetentionModalOpen() ||
            _inFishingMode ||
            _inFarmGardenMode ||
            (_world != null && _world.InWaveDefense) ||
            (_cityArena != null && _cityArena.IsRunning);

        public void Init(Camera cam, ForestSurvivalSim sim, ForestSurvivalWorld world)
        {
            _cam = cam;
            _sim = sim;
            _world = world;
            _haSkinTexts = new TextMeshProUGUI[MaxHeroUiSlots, 3];
            ForestComicUiSkin.Ensure();

            EnsureEventSystem();
            BuildCanvasRoot();

            _cityArena = new ForestCityScavengeArena(_cam, _sim, _world);
            _cityArena.OnStreetPickup += EnqueueCityLootFeed;
            _cityArena.OnCargoFullSettlement += ShowCityLootSettlement;
            _cityArena.OnCityDamageNumber += SpawnFloatingDamageNumber;
            _cityArena.OnCityHealNumber += SpawnFloatingHealNumber;
            _cityArena.OnCityToast += ShowCityTopRibbon;
            _cityArena.OnOverclockChoicesReady += ShowCityOverclockModal;
            _cityArena.OnTruckUpgradeCallout += SpawnTruckUpgradeCallout;
            _cityArena.OnKillCountChanged += OnHighwayKillCountChanged;

            BuildWorldTrackingLayer();
            BuildMainCampHud();
            BuildFootRingMenu();
            BuildBreakOutConfirmModal();
            BuildWorkshopQueueDrawer();
            BuildFarmAndRanchDrawers();
            BuildResidentDemandDrawer();
            BuildCaravanModal();
            BuildCrisisHordeModal();
            BuildLevelUpModal();
            BuildHeroModals();
            BuildWaveDefenseModalsAndHud();
            BuildQuickListModal();
            BuildBagInventoryModal();
            BuildWarGarageAndLeaderModal();
            BuildCitySelectAndDriveHud();
            BuildFishingPushInHud();
            BuildFarmGardenStage();
            BuildComicDialogOverlay();
            BuildItemAndSourcePopups(); // 置于顶层，可直接叠在建造确认卡之上！
            BuildAudioSettingsModal(); // 声音与触感独立设置小窗
            BuildRetentionAndGoalsModals(); // 每日活跃、7日目标、观影福利、离线结算、鱼市与施工加速小窗

            _worldGlove = new ComicGlovePointer(_worldTrackLayer.transform, "WorldGlove");
            _uiGlove = new ComicGlovePointer(_canvasRt, "UiGlove");
            BuildBootLoadingOverlay(); // 最顶层启动 Loading 页（含《末日囤货狂》主视觉 + 进度条 + 健康游戏忠告全文）

            _sim.OnResourceGained += EnqueueCenterPickupToast;
            _sim.OnXpBurst += SpawnXpFlyStar;
            _sim.OnWorldToast += SpawnWorldRisingText;
            _sim.OnManualHarvestCollected += HandleManualHarvestBurst;
            _sim.OnStorageFullHint += HandleStorageFullHint;
            _sim.OnCampLevelUp += ShowLevelUpModal;
            _sim.OnHeroUnlocked += ShowHeroSpotlight;
            _sim.OnHordeCrisisTriggered += () => { if (!_sim.HordePosterShown && (_world == null || !_world.InWaveDefense)) OpenCrisisPoster(); };
            _sim.OnPlayComicDialog += EnqueueComicDialog;

            if (_world != null)
            {
                _world.OnNodeClicked += HandleNodeClicked;
                _world.OnResidentDemandClicked += OpenResidentDemandDrawer;
                _world.OnEmptyGroundClicked += () =>
                {
                    _footMenuNode = null;
                    if (_footMenuRt != null) _footMenuRt.gameObject.SetActive(false);
                };
                _world.OnCustomToast += SpawnWorldRisingText;
                _world.OnCombatDamageNumber += SpawnFloatingDamageNumber;
            }
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            if (Application.isPlaying) DontDestroyOnLoad(es);
        }

        static void SafeDestroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        readonly List<RaycastResult> _uiRaycastHits = new List<RaycastResult>(16);

        public bool IsPointerOverUi()
        {
            if (EventSystem.current == null) return false;
            Vector2 pos = Input.touchCount > 0 ? Input.GetTouch(0).position : (Vector2)Input.mousePosition;
            var ped = new PointerEventData(EventSystem.current) { position = pos };
            _uiRaycastHits.Clear();
            EventSystem.current.RaycastAll(ped, _uiRaycastHits);
            return _uiRaycastHits.Count > 0;
        }

        public bool IsCameraAutoPanning => _panning;

        public void CancelPan() => _panning = false;

        public void SmoothFocusGrid(Vector2 gridPos, float targetOrtho = -1f)
        {
            Vector3 iso = ForestSliceView.Iso(gridPos.x, gridPos.y);
            _panTarget = new Vector3(iso.x, iso.y, -20f);
            _panChangeOrtho = targetOrtho > 0f;
            _panTargetOrtho = targetOrtho;
            _panning = true;
        }

        void BuildCanvasRoot()
        {
            var cgo = new GameObject("SurvivalComicCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _cam;
            _canvas.planeDistance = 5f;
            _canvas.sortingOrder = 25000;

            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ForestUiDesignTokens.RefWidth, ForestUiDesignTokens.RefHeight);
            scaler.matchWidthOrHeight = 0f;

            _canvasRt = cgo.GetComponent<RectTransform>();
        }

        Vector2 WorldToCanvas(Vector3 worldPos)
        {
            Vector3 vp = _cam.WorldToViewportPoint(worldPos);
            Rect r = _canvasRt.rect;
            float w = r.width > 1f ? r.width : ForestUiDesignTokens.RefWidth;
            float h = r.height > 1f ? r.height : ForestUiDesignTokens.RefHeight;
            return new Vector2((vp.x - 0.5f) * w, (vp.y - 0.5f) * h);
        }

        // =====================================================================
        // 1. 世界追踪层（独立嵌套 Sub-Canvas，隔离每帧追踪飘字的网格重建！）
        // =====================================================================
        void BuildWorldTrackingLayer()
        {
            RectTransform wtRt = ForestUiWidgets.Stretch("WorldTrackLayer", _canvasRt);
            wtRt.gameObject.AddComponent<Canvas>();
            wtRt.gameObject.AddComponent<GraphicRaycaster>();
            _worldTrackLayer = wtRt.gameObject;
            for (int i = 0; i < 10; i++)
                _checkMarks.Add(CreateTrackItem("CheckMark_" + i, new Vector2(52f, 52f), false));
            for (int i = 0; i < 32; i++)
                _worldBubbles.Add(CreateTrackItem("WorldBubble_" + i, new Vector2(162f, 58f), true));

            RectTransform fxRt = ForestUiWidgets.Stretch("FxOverlaySubCanvas", _canvasRt);
            var fxCanvas = fxRt.gameObject.AddComponent<Canvas>();
            fxCanvas.overrideSorting = true;
            fxCanvas.sortingOrder = 25480;
            var fxCg = fxRt.gameObject.AddComponent<CanvasGroup>();
            fxCg.blocksRaycasts = false;
            fxCg.interactable = false;
            _fxOverlayLayer = fxRt;

            RectTransform bannerRt = ForestUiWidgets.Stretch("BannerOverlaySubCanvas", _canvasRt);
            var bannerCanvas = bannerRt.gameObject.AddComponent<Canvas>();
            bannerCanvas.overrideSorting = true;
            bannerCanvas.sortingOrder = 25490;
            var bannerCg = bannerRt.gameObject.AddComponent<CanvasGroup>();
            bannerCg.blocksRaycasts = false;
            bannerCg.interactable = false;
            _bannerOverlayLayer = bannerRt;
        }

        bool HasAnyBlockingModalOpen()
        {
            return (_buildCardModal != null && _buildCardModal.activeSelf)
                || (_sourceRouteModal != null && _sourceRouteModal.activeSelf)
                || (_workshopDrawer != null && _workshopDrawer.activeSelf)
                || (_farmDrawer != null && _farmDrawer.activeSelf)
                || (_ranchDrawer != null && _ranchDrawer.activeSelf)
                || (_residentDrawer != null && _residentDrawer.activeSelf)
                || (_caravanModal != null && _caravanModal.activeSelf)
                || (_crisisModal != null && _crisisModal.activeSelf)
                || (_levelUpModal != null && _levelUpModal.activeSelf)
                || (_wwCongratsModal != null && _wwCongratsModal.activeSelf)
                || (_heroSpotlightModal != null && _heroSpotlightModal.activeSelf)
                || (_heroAssignModal != null && _heroAssignModal.activeSelf)
                || (_wavePrepModal != null && _wavePrepModal.activeSelf)
                || (_tacticalFormationModal != null && _tacticalFormationModal.activeSelf)
                || (_arenaResultModal != null && _arenaResultModal.activeSelf)
                || (_quickListModal != null && _quickListModal.activeSelf)
                || (_bagInventoryModal != null && _bagInventoryModal.activeSelf)
                || (_heroDetailModal != null && _heroDetailModal.activeSelf)
                || (_citySelectModal != null && _citySelectModal.activeSelf)
                || (_warGarageModal != null && _warGarageModal.activeSelf)
                || (_cityOverclockModal != null && _cityOverclockModal.activeSelf)
                || (_lootSettleModal != null && _lootSettleModal.activeSelf)
                || (_audioSettingsModal != null && _audioSettingsModal.activeSelf)
                || (_comicDialogOverlay != null && _comicDialogOverlay.activeSelf)
                || IsAnyRetentionModalOpen();
        }

        void ClearAllDamagePopups()
        {
            for (int i = _dmgPopups.Count - 1; i >= 0; i--)
            {
                if (_dmgPopups[i].rt != null)
                    UnityEngine.Object.Destroy(_dmgPopups[i].rt.gameObject);
            }
            _dmgPopups.Clear();
        }

        TrackBubble CreateTrackItem(string name, Vector2 size, bool clickable)
        {
            RectTransform rt = ForestUiWidgets.MakeRect(name, _worldTrackLayer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, size);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = ForestComicUiSkin.SpeechBubble;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = clickable;

            Image ico = ForestUiWidgets.MakeIcon("Ico", rt, ForestComicUiSkin.GetArt("ico_check"), new Vector2(0f, 6f), new Vector2(36f, 36f));
            Image ico2 = ForestUiWidgets.MakeIcon("Ico2", rt, ForestComicUiSkin.GetArt("ico_check"), new Vector2(26f, 10f), new Vector2(32f, 32f));
            ico2.gameObject.SetActive(false);

            // 白色漫画气泡上统一使用无黑描边清爽深靛字 (ForestComicUiSkin.InkDark, outline: false)，单行自适应防折行顶框
            TextMeshProUGUI lbl = ForestUiWidgets.MakeText("Txt", rt, "", 17, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(-16f, -14f), outline: false);
            lbl.enableWordWrapping = false;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 13;
            lbl.fontSizeMax = 18;
            lbl.overflowMode = TextOverflowModes.Ellipsis;
            TextMeshProUGUI sub1 = ForestUiWidgets.MakeText("Sub1", rt, "", 14, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -11f), new Vector2(64f, 20f), outline: false);
            TextMeshProUGUI sub2 = ForestUiWidgets.MakeText("Sub2", rt, "", 14, ForestComicUiSkin.InkDark, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, -11f), new Vector2(60f, 20f), outline: false);
            sub1.gameObject.SetActive(false);
            sub2.gameObject.SetActive(false);

            // 水滴收获针专用右下角数字胶囊（默认隐藏，避免与普通气泡互串）
            Image pinBadgeBg = ForestUiWidgets.MakeSlicedImage("PinBadge", rt, ForestComicUiSkin.SlimDarkPill, new Color32(24, 34, 62, 245),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(22f, 22f), new Vector2(48f, 24f), false);
            TextMeshProUGUI pinBadgeTxt = ForestUiWidgets.MakeText("Val", pinBadgeBg.transform, "+1", 13, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -2f), outline: true);
            pinBadgeTxt.enableWordWrapping = false;
            pinBadgeBg.gameObject.SetActive(false);

            var tb = new TrackBubble { rt = rt, bg = bg, icon = ico, icon2 = ico2, label = lbl, subTxt1 = sub1, subTxt2 = sub2, pinBadgeGo = pinBadgeBg.gameObject, pinBadgeBg = pinBadgeBg, pinBadgeTxt = pinBadgeTxt };
            if (clickable)
            {
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => tb.onClick?.Invoke());
                tb.btn = btn;
            }
            rt.gameObject.SetActive(false);
            return tb;
        }

        // =====================================================================
        // 2. 主营地 HUD（1:1《疯狂水世界》紧凑领主顶栏 + 左下浮动任务卡 + 底部 6 格石板漫画 Dock）
        // =====================================================================
        void HandleTopLeftAvatarTap()
        {
            if (_sim != null && !_sim.IsFeatureUnlocked(FeatureGateId.WarGarage))
            {
                SpawnScreenCenterBanner("营地达到 Lv.3 修复【末日武装皮卡】后解锁车长装备与战车车库！");
                return;
            }
            OpenWarGarageModal(1);
        }

        void BuildMainCampHud()
        {
            _mainHudLayer = ForestUiWidgets.Stretch("MainCampHud", _canvasRt).gameObject;
            Transform root = _mainHudLayer.transform;

            if (EditorTopSafePadOverride > 0f)
                ForestUiSafeArea.EditorTopSafeOverride = EditorTopSafePadOverride;
            float topPad = ForestUiSafeArea.GetTopSafePad(_canvasRt);
            _topSafePad = topPad;
            _capsuleClearPad = ForestUiSafeArea.GetCapsuleClearTopPad(_canvasRt);
            _bottomSafePad = ForestUiSafeArea.GetBottomSafePad(_canvasRt);

            // --- 左上角水世界级手绘墨线漫画方框头像 (84x84，人像顶边满铺 + 手绘有机墨线叠层，零厚蓝边) ---
            RectTransform avatarRt = ForestUiWidgets.MakeRect("AvatarFrame", root,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f - topPad), new Vector2(84f, 84f));
            Image avatarHit = avatarRt.gameObject.AddComponent<Image>();
            avatarHit.color = new Color32(158, 210, 246, 255);
            avatarHit.raycastTarget = true;
            var avBtn = avatarRt.gameObject.AddComponent<Button>();
            avBtn.targetGraphic = avatarHit;
            avBtn.onClick.AddListener(HandleTopLeftAvatarTap);
            ForestUiWidgets.AttachButtonFeedback(avBtn, GameSfx.UiClick, true);

            Image avatarInner = ForestUiWidgets.MakeSlicedImage("AvatarBg", avatarRt, ForestComicUiSkin.RoundedMask, new Color32(174, 222, 252, 255),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f), false);
            avatarInner.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _topLeftLeaderBustImg = ForestUiWidgets.MakeIcon("LeaderBust", avatarInner.transform,
                ForestComicUiSkin.GetArt(_sim != null ? _sim.ActiveLeaderBustKey : "bust_leader", ForestComicUiSkin.RedDotBadge),
                new Vector2(0f, -4f), new Vector2(90f, 90f));
            _topLeftLeaderBustImg.preserveAspect = true;
            if (_sim != null)
            {
                _sim.OnLeaderOutfitChanged += () =>
                {
                    RefreshLeaderBustIcon();
                    ForestAudioManager.Play(GameSfx.EquipWear, 0.88f, 0.04f, 0.12f);
                };
            }
            // 手绘不规则有机漫画墨线外框叠在人像正上方
            Image avatarInkBorder = ForestUiWidgets.MakeIcon("AvatarInkBorder", avatarRt, ForestComicUiSkin.HudAvatarFlat,
                Vector2.zero, new Vector2(92f, 92f));
            avatarInkBorder.preserveAspect = false;
            Image leaderAlert = ForestUiWidgets.MakeIcon("AlertBadge", avatarRt, ForestComicUiSkin.HudBangDiamond,
                new Vector2(39f, 37f), new Vector2(32f, 32f));
            _leaderAlertDot = leaderAlert.gameObject;

            // --- Row 1 (x = 126..434): 统一粗墨描边深靛 HUD 分层轨：经验条 + 人口胶囊（严对齐、零重叠） ---
            RectTransform xpRt = ForestUiWidgets.MakeRect("XpPill", root,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -14f - topPad), new Vector2(182f, 34f));
            Image xpBg = xpRt.gameObject.AddComponent<Image>();
            xpBg.sprite = ForestComicUiSkin.HudXpTrackFlat;
            xpBg.type = Image.Type.Sliced;
            xpBg.raycastTarget = false;
            RectTransform xpFillMask = ForestUiWidgets.MakeRect("XpFillArea", xpBg.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f));
            _xpFillImg = xpFillMask.gameObject.AddComponent<Image>();
            _xpFillImg.sprite = ForestComicUiSkin.HudXpFillFlat;
            _xpFillImg.type = Image.Type.Filled;
            _xpFillImg.fillMethod = Image.FillMethod.Horizontal;
            _xpFillImg.raycastTarget = false;
            _xpBarTxt = ForestUiWidgets.MakeText("XpTxt", xpBg.transform, "0/70", 15, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            _xpBarTxt.rectTransform.offsetMin = new Vector2(30f, 0f);
            _xpBarTxt.rectTransform.offsetMax = new Vector2(-8f, 0f);
            _xpBarTxt.enableWordWrapping = false;

            Image starIcon = ForestUiWidgets.MakeIcon("LvStar", xpBg.transform, ForestComicUiSkin.HudXpStar,
                new Vector2(-88f, 1f), new Vector2(48f, 48f));
            _lvStarTxt = ForestUiWidgets.MakeText("LvNum", starIcon.transform, "1", 19, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-1f, -1f), Vector2.zero, outline: true);

            Image popBg = ForestUiWidgets.MakeSlicedImage("PopPill", root, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(318f, -14f - topPad), new Vector2(116f, 34f), true);
            var popBtn = popBg.gameObject.AddComponent<Button>();
            popBtn.targetGraphic = popBg;
            popBtn.onClick.AddListener(() => OpenSourceRouteForCondition(CondKind.PopCur, SurvRes.Wood));
            ForestUiWidgets.AttachButtonFeedback(popBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("PopIco", popBg.transform, ForestComicUiSkin.GetUiArt("ico_pop_survivors", ForestComicUiSkin.GetArt("bust_vil_0", ForestComicUiSkin.RedDotBadge)),
                new Vector2(-42f, 1f), new Vector2(32f, 32f));
            _popTxt = ForestUiWidgets.MakeText("PopTxt", popBg.transform, "4/8", 17, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _popTxt.rectTransform.offsetMin = new Vector2(34f, 0f);
            _popTxt.rectTransform.offsetMax = new Vector2(-8f, 0f);

            // --- Row 2 (x = 114..406): 统一粗墨深靛主货币胶囊 [耀金铜币] + [天青手稿]（清晰高对比、零草木透底） ---
            Image coinBg = ForestUiWidgets.MakeSlicedImage("CoinPill", root, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -56f - topPad), new Vector2(154f, 34f), true);
            var coinBtn = coinBg.gameObject.AddComponent<Button>();
            coinBtn.targetGraphic = coinBg;
            coinBtn.onClick.AddListener(() => OpenSourceRouteForCondition(CondKind.Coins, SurvRes.Wood));
            ForestUiWidgets.AttachButtonFeedback(coinBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("CoinIco", coinBg.transform, ForestComicUiSkin.GetArt("ico_coin", ForestComicUiSkin.RedDotBadge),
                new Vector2(-60f, 0f), new Vector2(34f, 34f));
            _coinTxt = ForestUiWidgets.MakeText("CoinTxt", coinBg.transform, "120", 18, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _coinTxt.rectTransform.offsetMin = new Vector2(38f, 0f);
            _coinTxt.rectTransform.offsetMax = new Vector2(-10f, 0f);

            Image bpBg = ForestUiWidgets.MakeSlicedImage("BlueprintPill", root, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(278f, -56f - topPad), new Vector2(128f, 34f), true);
            var bpBtn = bpBg.gameObject.AddComponent<Button>();
            bpBtn.targetGraphic = bpBg;
            bpBtn.onClick.AddListener(() => OpenSourceRouteForCondition(CondKind.Resource, SurvRes.Blueprint));
            ForestUiWidgets.AttachButtonFeedback(bpBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("BpIco", bpBg.transform, ForestComicUiSkin.ResIcon(SurvRes.Blueprint),
                new Vector2(-46f, 0f), new Vector2(34f, 34f));
            _blueprintTxt = ForestUiWidgets.MakeText("BpTxt", bpBg.transform, "0", 18, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _blueprintTxt.rectTransform.offsetMin = new Vector2(38f, 0f);
            _blueprintTxt.rectTransform.offsetMax = new Vector2(-10f, 0f);

            // --- 右侧 4 枚统一粗墨简洁赛璐璐悬浮图标 + 底部深靛清晰标签胶囊（对齐红色需求袋标杆！） ---
            float rightEntryTop = -(_capsuleClearPad + 10f);
            RectTransform orderRt = ForestUiWidgets.MakeRect("RightOrderEntry", root,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, rightEntryTop), new Vector2(88f, 86f));
            Image orderHit = orderRt.gameObject.AddComponent<Image>();
            orderHit.color = new Color(1f, 1f, 1f, 0.002f);
            orderHit.raycastTarget = true;
            _rightOrderEntryRt = orderRt;
            var ordBtn = orderRt.gameObject.AddComponent<Button>();
            ordBtn.targetGraphic = orderHit;
            ordBtn.onClick.AddListener(OpenResidentDemandDrawer);
            ForestUiWidgets.AttachButtonFeedback(ordBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("OrdGift", orderRt, ForestComicUiSkin.GetUiArt("ww_order_gift_box", ForestComicUiSkin.GetArt("bust_vil_0")),
                new Vector2(0f, 11f), new Vector2(62f, 62f));
            Image ordLblPill = ForestUiWidgets.MakeSlicedImage("OrdLblPill", orderRt, ForestComicUiSkin.HudRightLabelPill, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(86f, 22f), false);
            _orderBadgeCntTxt = ForestUiWidgets.MakeText("OrdSub", ordLblPill.transform, "需求 0/5", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-8f, 0f), outline: false);
            _orderBadgeCntTxt.enableWordWrapping = false;
            _orderBadgeCntTxt.enableAutoSizing = true;
            _orderBadgeCntTxt.fontSizeMin = 11;
            _orderBadgeCntTxt.fontSizeMax = 14;
            _orderRightDot = ForestUiWidgets.MakeIcon("Dot", orderRt, ForestComicUiSkin.HudBangDiamond, new Vector2(28f, 32f), new Vector2(24f, 24f)).gameObject;

            float caravanTop = rightEntryTop - 92f;
            RectTransform caravanRt = ForestUiWidgets.MakeRect("CaravanRightEntry", root,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, caravanTop), new Vector2(88f, 86f));
            Image caravanHit = caravanRt.gameObject.AddComponent<Image>();
            caravanHit.color = new Color(1f, 1f, 1f, 0.002f);
            caravanHit.raycastTarget = true;
            _caravanEntryRt = caravanRt;
            var cvBtn = caravanRt.gameObject.AddComponent<Button>();
            cvBtn.targetGraphic = caravanHit;
            cvBtn.onClick.AddListener(OpenCaravanModal);
            ForestUiWidgets.AttachButtonFeedback(cvBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("RadioIco", caravanRt, ForestComicUiSkin.GetUiArt("ww_hud_recruit", ForestComicUiSkin.GetUiArt("ww_dept_trade", ForestComicUiSkin.GetArt("radio_post"))),
                new Vector2(0f, 11f), new Vector2(62f, 62f));
            Image cvLblPill = ForestUiWidgets.MakeSlicedImage("CvLblPill", caravanRt, ForestComicUiSkin.HudRightLabelPill, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(86f, 22f), false);
            _caravanSubTxt = ForestUiWidgets.MakeText("CvSub", cvLblPill.transform, "电台行商", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-8f, 0f), outline: false);
            _caravanSubTxt.enableWordWrapping = false;
            _caravanSubTxt.enableAutoSizing = true;
            _caravanSubTxt.fontSizeMin = 11;
            _caravanSubTxt.fontSizeMax = 14;
            _caravanRedDot = ForestUiWidgets.MakeIcon("Dot", caravanRt, ForestComicUiSkin.HudBangDiamond, new Vector2(28f, 32f), new Vector2(24f, 24f)).gameObject;
            _caravanEntryRt.gameObject.SetActive(false);

            // 右侧【目标 / 7日生存日志】悬浮入口（完成新手或 Lv.4 解锁）
            float retentionTop = caravanTop - 92f;
            RectTransform retRt = ForestUiWidgets.MakeRect("RetentionRightEntry", root,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, retentionTop), new Vector2(88f, 86f));
            Image retHit = retRt.gameObject.AddComponent<Image>();
            retHit.color = new Color(1f, 1f, 1f, 0.002f);
            retHit.raycastTarget = true;
            _retentionEntryRt = retRt;
            var retBtn = retRt.gameObject.AddComponent<Button>();
            retBtn.targetGraphic = retHit;
            retBtn.onClick.AddListener(() => OpenRetentionGoalsModal(0));
            ForestUiWidgets.AttachButtonFeedback(retBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("GoalIco", retRt, ForestComicUiSkin.GetUiArt("ww_hud_rewards", ForestComicUiSkin.GetUiArt("ww_quest_board", ForestComicUiSkin.GetArt("ico_blueprint"))),
                new Vector2(0f, 11f), new Vector2(62f, 62f));
            Image retLblPill = ForestUiWidgets.MakeSlicedImage("RetLblPill", retRt, ForestComicUiSkin.HudRightLabelPill, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(86f, 22f), false);
            _retentionSubTxt = ForestUiWidgets.MakeText("RetSub", retLblPill.transform, "目标/7日", 14, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-8f, 0f), outline: false);
            _retentionSubTxt.enableWordWrapping = false;
            _retentionSubTxt.enableAutoSizing = true;
            _retentionSubTxt.fontSizeMin = 11;
            _retentionSubTxt.fontSizeMax = 14;
            _retentionRedDot = ForestUiWidgets.MakeIcon("Dot", retRt, ForestComicUiSkin.HudBangDiamond, new Vector2(28f, 32f), new Vector2(24f, 24f)).gameObject;
            _retentionEntryRt.gameObject.SetActive(false);

            // 右侧统一漫画齿轮设置入口
            AttachCompactAudioButton(root, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, retentionTop - 92f), new Vector2(88f, 84f), showSubLabel: true);

            // --- 左上紧凑单行营地状态条：[士气] + [仓库] 并排收纳在头像下方，彻底释放中景营地视野！ ---
            Image moraleBg = ForestUiWidgets.MakeSlicedImage("MoralePill", root, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -104f - topPad), new Vector2(118f, 30f), true);
            var morBtn = moraleBg.gameObject.AddComponent<Button>();
            morBtn.targetGraphic = moraleBg;
            morBtn.onClick.AddListener(() =>
            {
                SpawnScreenCenterBanner($"营地状态：{_sim.MoraleStatusSummary}（炊事房存足口粮+草药坊备药可维持最高+32%全营提速！）");
            });
            ForestUiWidgets.AttachButtonFeedback(morBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("MoraleIco", moraleBg.transform, ForestComicUiSkin.GetUiArt("ww_smiley_morale", ForestComicUiSkin.ResIcon(SurvRes.Ration)),
                new Vector2(-42f, 0f), new Vector2(24f, 24f));
            _moralePillTxt = ForestUiWidgets.MakeText("MoraleTxt", moraleBg.transform, "温饱+20%", 15, new Color32(156, 252, 184, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _moralePillTxt.rectTransform.offsetMin = new Vector2(30f, 1f);
            _moralePillTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);
            _moralePillTxt.enableWordWrapping = false;
            _moralePillTxt.enableAutoSizing = true;
            _moralePillTxt.fontSizeMin = 12;
            _moralePillTxt.fontSizeMax = 15;
            RectTransform morBarRt = ForestUiWidgets.MakeRect("AccentBar", moraleBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-12f, 2.5f));
            _moraleAccentBar = morBarRt.gameObject.AddComponent<Image>();
            _moraleAccentBar.color = new Color32(72, 224, 138, 235);
            _moraleAccentBar.raycastTarget = false;

            Image resToggleBg = ForestUiWidgets.MakeSlicedImage("ResDrawerToggle", root, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -104f - topPad), new Vector2(142f, 30f), true);
            _resDrawerToggleRt = resToggleBg.rectTransform;
            var resTogBtn = resToggleBg.gameObject.AddComponent<Button>();
            resTogBtn.targetGraphic = resToggleBg;
            resTogBtn.onClick.AddListener(() =>
            {
                _resDrawerExpanded = !_resDrawerExpanded;
                SyncResourceDrawerVisibility(animate: true);
            });
            ForestUiWidgets.AttachButtonFeedback(resTogBtn, GameSfx.UiDrawer, true);
            ForestUiWidgets.MakeIcon("CapIco", resToggleBg.transform, ForestComicUiSkin.GetUiArt("ww_dock_bag", ForestComicUiSkin.GetArt("dock_bag")),
                new Vector2(-51f, 0f), new Vector2(25f, 25f));
            _storageCapTxt = ForestUiWidgets.MakeText("CapTxt", resToggleBg.transform, "仓10/80 ▶", 15, new Color32(236, 244, 255, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _storageCapTxt.rectTransform.offsetMin = new Vector2(30f, 1f);
            _storageCapTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);
            _storageCapTxt.enableWordWrapping = false;
            _storageCapTxt.enableAutoSizing = true;
            _storageCapTxt.fontSizeMin = 12;
            _storageCapTxt.fontSizeMax = 15;
            _resDrawerToggleTxt = _storageCapTxt;
            RectTransform capBarRt = ForestUiWidgets.MakeRect("AccentBar", resToggleBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-12f, 2.5f));
            _storageAccentBar = capBarRt.gameObject.AddComponent<Image>();
            _storageAccentBar.color = new Color32(94, 198, 255, 235);
            _storageAccentBar.raycastTarget = false;

            RectTransform drawerContainerRt = ForestUiWidgets.MakeRect("LeftResDrawerContainer", root,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -140f - topPad), new Vector2(142f, 220f));
            _resDrawerContainerGo = drawerContainerRt.gameObject;

            for (int i = 0; i < HudPinnedRes.Length; i++)
            {
                SurvRes r = HudPinnedRes[i];
                Image pill = ForestUiWidgets.MakeSlicedImage("ResPill_" + r, drawerContainerRt, ForestComicUiSkin.HudGlassStrip, Color.white,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -i * 34f), new Vector2(132f, 29f), false);
                ForestUiWidgets.MakeIcon("Ico", pill.transform, ForestComicUiSkin.ResIcon(r), new Vector2(-48f, 0f), new Vector2(24f, 24f));
                TextMeshProUGUI valTxt = ForestUiWidgets.MakeText("Val", pill.transform, "0", 17, Color.white, TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-34f, 0f), outline: false);
                _resPillRts[r] = pill.rectTransform;
                _resPillTxts[r] = valTxt;
                _resPulseTimers[r] = 0f;
            }
            _resDrawerExpanded = false;
            _resDrawerContainerGo.SetActive(false);

            // --- 左侧荒野防线来袭倒计时挂件（紧贴单行状态条下方，不再压营地门岗） ---
            Image hordeBg = ForestUiWidgets.MakeSlicedImage("HordeLeftBadge", root, ForestComicUiSkin.HudGlassStrip, new Color(1f, 0.90f, 0.90f, 1f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -142f - topPad), new Vector2(154f, 50f), true);
            var hBtn = hordeBg.gameObject.AddComponent<Button>();
            hBtn.targetGraphic = hordeBg;
            hBtn.onClick.AddListener(OpenWavePrepModal);
            ForestUiWidgets.AttachButtonFeedback(hBtn, GameSfx.UiClick, true);
            ForestUiWidgets.MakeIcon("ZomIco", hordeBg.transform, ForestComicUiSkin.GetUiArt("ww_dock_battle", ForestComicUiSkin.RedDotBadge),
                new Vector2(-48f, 1f), new Vector2(34f, 34f));
            _hordeBadgeTitleTxt = ForestUiWidgets.MakeText("Title", hordeBg.transform, "兽潮将至", 15, new Color32(255, 206, 128, 255), TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(24f, -4f), new Vector2(-46f, -6f), outline: false);
            _hordeBadgeTimerTxt = ForestUiWidgets.MakeText("Timer", hordeBg.transform, "29:59", 17, new Color32(255, 98, 86, 255), TextAnchor.LowerLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(24f, 4f), new Vector2(-46f, -6f), outline: false);
            _hordeBadgeGo = hordeBg.gameObject;
            _hordeBadgeGo.SetActive(false);

            // --- 左下角清爽深靛漫画任务条（与顶栏同源 2.5px 深墨边，稳避底部手绘白纸底栏探出草叶） ---
            _questCardBg = ForestUiWidgets.MakeSlicedImage("FloatingQuestCard", root, ForestComicUiSkin.HudQuestFlat, Color.white,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(44f, 144f + _bottomSafePad), new Vector2(378f, 60f), true);
            var qBtn = _questCardBg.gameObject.AddComponent<Button>();
            qBtn.targetGraphic = _questCardBg;
            qBtn.onClick.AddListener(OnQuestCardClicked);
            ForestUiWidgets.AttachButtonFeedback(qBtn, GameSfx.UiClick, true);
            _questFillImg = null;
            _questRewardTagGo = null;
            _questRewardTxt = null;

            Image clipImg = ForestUiWidgets.MakeIcon("ClipIco", _questCardBg.transform, ForestComicUiSkin.GetArt("ico_clipboard", ForestComicUiSkin.RedDotBadge),
                new Vector2(-184f, 3f), new Vector2(80f, 88f));
            clipImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, 8f);
            _questBangBadge = ForestUiWidgets.MakeIcon("QuestBang", clipImg.transform, ForestComicUiSkin.HudBangDiamond,
                new Vector2(25f, 30f), new Vector2(28f, 28f));
            _questCheckImg = ForestUiWidgets.MakeIcon("DoneCheck", clipImg.transform, ForestComicUiSkin.GetUiArt("ww_check_green"),
                new Vector2(24f, -22f), new Vector2(28f, 28f));

            _questTitleTxt = ForestUiWidgets.MakeText("QuestTxt", _questCardBg.transform, "加载主线任务...", 21, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _questTitleTxt.rectTransform.offsetMin = new Vector2(46f, 0f);
            _questTitleTxt.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _questTitleTxt.enableWordWrapping = false;
            _questTitleTxt.enableAutoSizing = true;
            _questTitleTxt.fontSizeMin = 16;
            _questTitleTxt.fontSizeMax = 21;

            // --- 底部手绘白纸漫画通栏 Dock（保留手绘波浪墨线与左右丛林芽叶温度 + 新版 6 枚简洁粗墨图标破框呼吸 + 底部深墨字零重叠！） ---
            if (_bottomSafePad > 0.5f)
            {
                RectTransform safeBaseRt = ForestUiWidgets.MakeRect("BottomSafeBase", root,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, _bottomSafePad + 4f));
                Image safeBaseImg = safeBaseRt.gameObject.AddComponent<Image>();
                safeBaseImg.color = new Color32(214, 223, 244, 255);
                safeBaseImg.raycastTarget = true;
            }
            // 1500x280 手绘白纸底栏在 750 宽画布下 1:1 等比高 140px（纸面 0..96px，波浪手绘墨线在 y=96px，两侧芽叶探出 96..136px）
            RectTransform dockRt = ForestUiWidgets.MakeRect("BottomComicDock", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, _bottomSafePad), new Vector2(0f, 140f));
            Image dockShelf = dockRt.gameObject.AddComponent<Image>();
            dockShelf.sprite = ForestComicUiSkin.HudBottomDockBar;
            dockShelf.type = Image.Type.Simple;
            dockShelf.preserveAspect = false;
            dockShelf.raycastTarget = false;

            // 底层点击吸收条（仅覆盖 0..96px 纸面高度，防止透明芽叶区吞掉场景下方点击）
            RectTransform dockBlockRt = ForestUiWidgets.MakeRect("DockHitGuard", dockRt,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 96f));
            Image dockBlockImg = dockBlockRt.gameObject.AddComponent<Image>();
            dockBlockImg.color = new Color(1f, 1f, 1f, 0.002f);
            dockBlockImg.raycastTarget = true;

            string[] dockNames = { "迎击", "建造", "英雄", "道具", "委任", "丧尸城" };
            string[] dockIcons = { "ww_dock_battle", "ww_dock_build", "ww_dock_heroes", "ww_dock_bag", "ww_dock_delegate", "ww_dock_citymap" };
            string[] dockFallbacks = { "dock_defense", "dock_build", "dock_heroes", "dock_bag", "dock_radio", "dock_map" };
            for (int i = 0; i < 6; i++)
            {
                int tabIdx = i;
                bool isEndCap = (i == 0 || i == 5);
                float slotW = 125f; // 6 x 125 = 750
                float x = -312.5f + i * slotW;
                float slotH = 132f;

                RectTransform slotRt = ForestUiWidgets.MakeRect("DockTab_" + i, dockRt,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 0f), new Vector2(slotW, slotH));
                Image slotHit = slotRt.gameObject.AddComponent<Image>();
                slotHit.color = new Color(1f, 1f, 1f, 0.002f);
                slotHit.raycastTarget = true;
                var btn = slotRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = slotHit;
                btn.onClick.AddListener(() => OnBottomDockClicked(tabIdx));
                ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, true);
                _dockBtns[i] = btn;

                // 图标自然破出 y=96 手绘波浪墨线，底边稳居 y=35..36，与下方 y=6..30 深墨文字严格零碰撞！
                float icoSize = isEndCap ? 82f : 76f;
                float icoCenterY = isEndCap ? 77f : 74f;
                Sprite dockSp = ForestComicUiSkin.GetUiArt(dockIcons[i], ForestComicUiSkin.GetArt(dockFallbacks[i], ForestComicUiSkin.RedDotBadge));
                ForestUiWidgets.MakeIcon("Art", slotRt, dockSp, new Vector2(0f, icoCenterY - slotH * 0.5f), new Vector2(icoSize, icoSize));

                // 浅白漫画纸面上采用利落深靛黑字（#1C243C，>12:1 对比度，零脏描边糊字）
                TextMeshProUGUI tabLbl = ForestUiWidgets.MakeText("Name", slotRt, dockNames[i], 20, new Color32(28, 36, 60, 255), TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-4f, 26f), outline: false);
                tabLbl.enableWordWrapping = false;

                Image lk = ForestUiWidgets.MakeIcon("Lock", slotRt, ForestComicUiSkin.GetArt("ico_lock"), new Vector2(0f, -18f), new Vector2(28f, 28f));
                _dockLocks[i] = lk;

                Image dot = ForestUiWidgets.MakeIcon("RedDot", slotRt, ForestComicUiSkin.HudBangDiamond,
                    new Vector2(isEndCap ? 34f : 30f, isEndCap ? 40f : 36f), new Vector2(22f, 22f));
                _dockRedDots[i] = dot.gameObject;
            }
        }

        void SyncResourceDrawerVisibility(bool animate = false)
        {
            if (_resDrawerContainerGo == null) return;
            _resDrawerContainerGo.SetActive(_resDrawerExpanded);
            if (_resDrawerExpanded && animate)
            {
                var rt = _resDrawerContainerGo.GetComponent<RectTransform>();
                ComicUiTween.AnchoredPosTo(rt, new Vector2(142f, -126f - _topSafePad), new Vector2(142f, -140f - _topSafePad), 0.16f, ComicEase.OutCubic);
            }
            if (_storageCapTxt != null)
            {
                string arrow = _resDrawerExpanded ? "▼" : "▶";
                _storageCapTxt.text = $"仓{_sim.CurrentMaxSingleStock}/{_sim.StorageCap} {arrow}";
            }
        }


        static RectTransform MakeVerticalScrollArea(string name, Transform parent, Vector2 anchoredPos, Vector2 size, float contentHeight)
        {
            RectTransform viewRt = ForestUiWidgets.MakeRect(name, parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
            var maskImg = viewRt.gameObject.AddComponent<Image>();
            maskImg.color = new Color(1f, 1f, 1f, 0.01f);
            viewRt.gameObject.AddComponent<RectMask2D>();

            RectTransform contentRt = ForestUiWidgets.MakeRect("Content", viewRt,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, contentHeight));

            var sr = viewRt.gameObject.AddComponent<ScrollRect>();
            sr.viewport = viewRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.elasticity = 0.12f;
            sr.decelerationRate = 0.12f;
            sr.scrollSensitivity = 32f;
            return contentRt;
        }

        static RectTransform MakeHorizontalScrollArea(string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, float contentWidth)
        {
            RectTransform viewRt = ForestUiWidgets.MakeRect(name, parent, anchorMin, anchorMax, pivot, anchoredPos, size);
            var maskImg = viewRt.gameObject.AddComponent<Image>();
            maskImg.color = new Color(1f, 1f, 1f, 0.01f);
            viewRt.gameObject.AddComponent<RectMask2D>();

            RectTransform contentRt = ForestUiWidgets.MakeRect("Content", viewRt,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(contentWidth, 0f));

            var sr = viewRt.gameObject.AddComponent<ScrollRect>();
            sr.viewport = viewRt;
            sr.content = contentRt;
            sr.horizontal = true;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.elasticity = 0.12f;
            sr.decelerationRate = 0.12f;
            sr.scrollSensitivity = 28f;
            return contentRt;
        }

        // 共享快捷 UI 构建包装器（供各 partial 模块直接调用）
        static Image MakeImg(string name, Transform parent, Sprite sprite, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast = false)
            => ForestUiWidgets.MakeSlicedImage(name, parent, sprite, color, anchorMin, anchorMax, pivot, pos, size, raycast);

        static TextMeshProUGUI MakeText(string name, Transform parent, string content, int fontSize, Color color,
            TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool outline = false, FontStyle style = FontStyle.Bold)
            => ForestUiWidgets.MakeText(name, parent, content, fontSize, color, align, anchorMin, anchorMax, pivot, pos, size, outline, style);

        static Button MakeBtn(string name, Transform parent, Sprite skin, string label, int fontSize,
            Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out TextMeshProUGUI labelOut)
            => ForestUiWidgets.MakeJellyButton(name, parent, skin, label, fontSize, anchor, pivot, pos, size, onClick, out labelOut);

        // =====================================================================
        // 9. 丧尸城街区选择 + 战车改装车间 + 搜打撤双触控 HUD 已拆分至 ForestSurvivalHud.CityAndGarage.cs

        // =====================================================================
        // 10. 南岸溪流推镜钓鱼 HUD（已拆分至 ForestSurvivalHud.Fishing.cs） & 11. 双人半身漫画对话层
        // =====================================================================

        void BuildComicDialogOverlay()
        {
            _comicDialogOverlay = MakeModalMask("ComicBustDialogOverlay", 0.68f, AdvanceComicDialog);

            _cdLeftBust = ForestUiWidgets.MakeIcon("LeftBust", _comicDialogOverlay.transform, ForestComicUiSkin.GetArt("bust_leader"),
                new Vector2(-176f, -52f), new Vector2(304f, 304f));
            _cdRightBust = ForestUiWidgets.MakeIcon("RightBust", _comicDialogOverlay.transform, ForestComicUiSkin.GetArt("bust_xiaotang", ForestComicUiSkin.GetArt("bust_dachui")),
                new Vector2(176f, -52f), new Vector2(304f, 304f));

            // 皇家靛蓝漫画外框 + 清爽冷白内衬卡 (WwHeaderShell + WwLightSheet)
            Image shell = ForestUiWidgets.MakeSlicedImage("DialogShell", _comicDialogOverlay.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 212f), new Vector2(672f, 214f), false);
            Image box = ForestUiWidgets.MakeSlicedImage("SpeechPanel", shell.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-18f, -18f), false);

            // 左上破框皇家靛蓝角色名牌
            Image nameBadge = ForestUiWidgets.MakeSlicedImage("SpeakerTag", shell.transform, ForestComicUiSkin.WwHeaderShell, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(22f, 4f), new Vector2(162f, 44f), false);
            _cdSpeakerNameTxt = ForestUiWidgets.MakeText("Speaker", nameBadge.transform, "小棠", 21, ForestComicUiSkin.AccentGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // 无黑描边清爽深靛台词正文 (ForestComicUiSkin.InkDark, outline: false)
            _cdLineBodyTxt = ForestUiWidgets.MakeText("LineBody", box.transform, "...", 21, ForestComicUiSkin.InkDark, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(-48f, -52f), outline: false);
            _cdLineBodyTxt.lineSpacing = 1.24f;

            ForestUiWidgets.MakeText("NextHint", box.transform, "点击任意处继续 ▶", 15, ForestComicUiSkin.InkMuted, TextAnchor.LowerRight,
                Vector2.zero, Vector2.one, new Vector2(1f, 0f), new Vector2(-18f, 10f), new Vector2(-40f, -20f), outline: false);

            _comicDialogOverlay.SetActive(false);
        }

        GameObject MakeModalMask(string name, float alpha, UnityEngine.Events.UnityAction onMaskClick)
        {
            RectTransform rt = ForestUiWidgets.Stretch(name, _canvasRt);
            var img = rt.gameObject.AddComponent<Image>();
            float effAlpha = alpha <= 0.01f ? 0f : (alpha >= 0.85f ? 0.50f : Mathf.Min(alpha * 0.52f, 0.34f));
            img.color = new Color(0.10f, 0.18f, 0.30f, effAlpha);
            img.raycastTarget = true;
            if (onMaskClick != null)
            {
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(onMaskClick);
            }
            return rt.gameObject;
        }

        // =====================================================================
        // 交互动作与全链路溯源跳转调度
        // =====================================================================
        public void CloseAllModals()
        {
            _footMenuNode = null;
            if (_footMenuRt != null) _footMenuRt.gameObject.SetActive(false);
            if (_buildCardModal != null) _buildCardModal.SetActive(false);
            if (_itemTipPopup != null) _itemTipPopup.SetActive(false);
            if (_sourceRouteModal != null) _sourceRouteModal.SetActive(false);
            if (_workshopDrawer != null) _workshopDrawer.SetActive(false);
            if (_farmDrawer != null) _farmDrawer.SetActive(false);
            if (_ranchDrawer != null) _ranchDrawer.SetActive(false);
            if (_residentDrawer != null) _residentDrawer.SetActive(false);
            if (_caravanModal != null) _caravanModal.SetActive(false);
            if (_crisisModal != null) _crisisModal.SetActive(false);
            if (_levelUpModal != null) _levelUpModal.SetActive(false);
            if (_wwCongratsModal != null) _wwCongratsModal.SetActive(false);
            if (_heroSpotlightModal != null) _heroSpotlightModal.SetActive(false);
            if (_heroAssignModal != null) _heroAssignModal.SetActive(false);
            if (_wavePrepModal != null) _wavePrepModal.SetActive(false);
            if (_tacticalFormationModal != null) _tacticalFormationModal.SetActive(false);
            if (_arenaResultModal != null && (_world == null || !_world.InWaveDefense)) _arenaResultModal.SetActive(false);
            if (_quickListModal != null) _quickListModal.SetActive(false);
            if (_bagInventoryModal != null) _bagInventoryModal.SetActive(false);
            if (_heroDetailModal != null) _heroDetailModal.SetActive(false);
            if (_citySelectModal != null) _citySelectModal.SetActive(false);
            if (_warGarageModal != null) _warGarageModal.SetActive(false);
            OnWarGarageClosed();
            if (_cityOverclockModal != null) _cityOverclockModal.SetActive(false);
            if (_audioSettingsModal != null) _audioSettingsModal.SetActive(false);
            if (_audioSettingsModal != null) _audioSettingsModal.SetActive(false);
            CloseHeroAndBagSubPopups();
            CloseOrdersAndCombatSubPopups();
            CloseFishingSubModals();
            CloseFarmGardenSubModals();
            CloseRetentionAndGoalsModals();
        }

        void HandleNodeClicked(CampNode n)
        {
            if (n == null || n.state == NodeState.HiddenInForest || (_world != null && _world.IsGridCoveredByForest(n.gx, n.gy)))
                return;

            if (n.state == NodeState.ReadyToHammer)
            {
                ForestAudioManager.Play(GameSfx.BuildHammer, 0.90f, 0.04f, 0.08f);
                _sim.CompleteHammerNode(n);
                return;
            }
            if (n.state == NodeState.Constructing)
            {
                HandleNodeBuildSpeedupClicked(n);
                return;
            }
            if (n.kind == NodeKind.RelicLoot && n.state == NodeState.Discovered)
            {
                ForestAudioManager.Play(GameSfx.BuildHammer, 0.85f, 0.05f, 0.08f);
                _sim.StartBuildOrUpgrade(n, out _);
                return;
            }
            if (n.state == NodeState.Discovered)
            {
                OpenBuildConfirmCard(n);
                return;
            }

            if (n.kind == NodeKind.Farm)
            {
                OpenFarmDrawer();
                return;
            }

            if (n.kind == NodeKind.Ranch)
            {
                OpenRanchDrawer();
                return;
            }

            if (n.TotalPendingHarvestCount > 0)
            {
                if (_sim.TryCollectOrInteractNode(n, out string msg) && !string.IsNullOrEmpty(msg))
                    return;
            }

            // 五大生产作坊 -> 打开半屏生产队列抽屉！
            if (ForestSurvivalSim.IsWorkshopKind(n.kind))
            {
                OpenWorkshopDrawer(n, 0);
                return;
            }

            if (n.kind == NodeKind.RadioPost)
            {
                OpenCaravanModal();
                return;
            }

            OpenFootRingMenu(n);
        }


        // 丧尸城选点、战车车间与结算逻辑详见 ForestSurvivalHud.CityAndGarage.cs
        // 南岸溪流推镜甩杆钓鱼（图鉴 + 鱼竿强化 + 稀有鱼揭晓）详见 ForestSurvivalHud.Fishing.cs

        // ---------------- 底部 6 宫格 Dock 与主线任务点击 ----------------
        void OnQuestCardClicked()
        {
            var q = _sim.GetCurrentQuest();
            if (q.done)
            {
                if (_sim.ClaimCurrentQuestReward(out string rw))
                {
                    ForestAudioManager.Play(GameSfx.QuestClaim, 0.92f, 0.03f, 0.12f);
                    _questPulseTimer = 0.28f;
                    Vector2 rwPos = (_world != null && _world.IsGridCoveredByForest(q.focusGrid.x, q.focusGrid.y))
                        ? (_world.Walkers.Count > 0 ? new Vector2(_world.Walkers[0].gx, _world.Walkers[0].gy) : new Vector2(16.0f, 18.5f))
                        : q.focusGrid;
                    SpawnWorldRisingText(rw, rwPos);
                }
                return;
            }

            CampNode tn = !string.IsNullOrEmpty(q.targetNodeId) ? _sim.Find(q.targetNodeId) : null;
            if (tn != null)
            {
                // Case A: 目标建筑仍被未砍伐的树林遮盖 -> 绝不拉镜到密林，改为指引最近的可砍伐林缘块！
                if ((tn.state == NodeState.HiddenInForest && !tn.siteUncovered) || _world.IsGridCoveredByForest(tn.gx, tn.gy))
                {
                    GuideChopTowardNode(tn);
                    return;
                }

                // Case B: 树林已砍开，地面待收集整合发现物 -> 拉镜到发现物并自动派阿澈前往收集！
                if ((tn.requiresSiteSalvage && !tn.siteSalvageCleared) || tn.state == NodeState.HiddenInForest)
                {
                    ForestSurvivalWorld.GroundPile sp = _world.FindSalvagePileForNode(tn.id);
                    if (sp != null)
                    {
                        GuideCollectSalvageForNode(tn);
                        return;
                    }
                    if (!tn.requiresSiteSalvage || tn.siteSalvageCleared)
                    {
                        if (_sim.CampLevel >= tn.unlockPlayerLv)
                        {
                            tn.state = NodeState.Discovered;
                            _world.RefreshNodeVisual(tn);
                        }
                        else
                        {
                            SmoothFocusGrid(new Vector2(tn.gx, tn.gy));
                            SpawnWorldRisingText($"空地已清理！需领主星级达到 Lv.{tn.unlockPlayerLv} 解锁【{tn.ruinTitle}】", new Vector2(tn.gx, tn.gy));
                            return;
                        }
                    }
                    else
                    {
                        GuideCollectSalvageForNode(tn);
                        return;
                    }
                }

                // Case C: 空地已清理且显露地基/已建成 -> 正常建造、敲锤或打开作坊面板
                if (tn.state == NodeState.Discovered)
                {
                    SmoothFocusGrid(new Vector2(tn.gx, tn.gy));
                    if (tn.kind == NodeKind.RelicLoot)
                    {
                        if (_sim.StartBuildOrUpgrade(tn, out string lootMsg))
                            SpawnWorldRisingText(lootMsg, new Vector2(tn.gx, tn.gy));
                    }
                    else
                    {
                        OpenBuildConfirmCard(tn);
                    }
                    return;
                }

                if (tn.state == NodeState.Constructing)
                {
                    SmoothFocusGrid(new Vector2(tn.gx, tn.gy));
                    HandleNodeBuildSpeedupClicked(tn);
                    return;
                }

                if (tn.state == NodeState.ReadyToHammer)
                {
                    SmoothFocusGrid(new Vector2(tn.gx, tn.gy));
                    _sim.CompleteHammerNode(tn);
                    return;
                }
            }

            switch (q.actionKind)
            {
                case ForestSurvivalSim.QuestActionKind.BuildOrUpgradeNode:
                    if (tn != null)
                    {
                        SmoothFocusGrid(new Vector2(tn.gx, tn.gy));
                        OpenBuildConfirmCard(tn);
                    }
                    else
                    {
                        OpenQuickBuildList(showWarehouse: false);
                    }
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenWorkshop:
                {
                    CampNode ws = (tn != null && ForestSurvivalSim.IsWorkshopKind(tn.kind)) ? tn : _sim.Find("sawmill");
                    if (ws != null)
                    {
                        int recipeIdx = 0;
                        WorkshopRecipe[] recipes = _sim.GetWorkshopRecipes(ws);
                        if (!string.IsNullOrEmpty(q.text))
                        {
                            for (int i = 0; i < recipes.Length; i++)
                            {
                                if (q.text.Contains(recipes[i].name))
                                {
                                    recipeIdx = i;
                                    break;
                                }
                            }
                        }
                        OpenWorkshopDrawer(ws, recipeIdx);
                    }
                    break;
                }

                case ForestSurvivalSim.QuestActionKind.OpenFarmDrawer:
                {
                    CropSeedKind? seedHint = null;
                    if (!string.IsNullOrEmpty(q.text))
                    {
                        if (q.text.Contains("亚麻") || q.text.Contains("粗麻")) seedHint = CropSeedKind.Flax;
                        else if (q.text.Contains("草药")) seedHint = CropSeedKind.Herb;
                        else if (q.text.Contains("黄金") || q.text.Contains("金种")) seedHint = CropSeedKind.Golden;
                    }
                    OpenFarmDrawer(seedHint);
                    break;
                }

                case ForestSurvivalSim.QuestActionKind.OpenRanchDrawer:
                    OpenRanchDrawer();
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenResidentOrders:
                    OpenResidentDemandDrawer();
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenHeroGrowth:
                    OpenHeroModal(1);
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenHeroDelegation:
                    OpenHeroModal(0);
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenFishing:
                {
                    CampNode dock = tn ?? _sim.Find("river_dock");
                    if (dock != null && dock.state != NodeState.Active)
                        JumpToNodeById(dock.id);
                    else
                        EnterFishingMode();
                    break;
                }

                case ForestSurvivalSim.QuestActionKind.OpenCaravan:
                    OpenCaravanModal();
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenCityRun:
                    OpenCityDistrictSelector();
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenBattle:
                    if (_sim.IsFeatureUnlocked(FeatureGateId.Battle))
                        OpenStagePosterModal();
                    else
                        SpawnScreenCenterBanner("完成首单居民需求后即可解锁荒野防线迎击！");
                    break;

                case ForestSurvivalSim.QuestActionKind.OpenWarGarage:
                {
                    if (!_sim.IsFeatureUnlocked(FeatureGateId.WarGarage))
                    {
                        JumpToNodeById("relic_truck");
                        break;
                    }
                    bool isLeaderTask = !string.IsNullOrEmpty(q.text) &&
                        (q.text.Contains("车长") || q.text.Contains("装备") || q.text.Contains("天赋") || q.text.Contains("战甲") || q.text.Contains("护目镜"));
                    OpenWarGarageModal(isLeaderTask ? 1 : 0);
                    break;
                }

                case ForestSurvivalSim.QuestActionKind.FocusWorld:
                default:
                {
                    if (q.step == 0)
                    {
                        if (_world.HasPendingChop)
                        {
                            Vector2 pend = new Vector2((_world.PendingChopCx + 0.5f) * ForestMap.ChunkSize, (_world.PendingChopCy + 0.5f) * ForestMap.ChunkSize);
                            SmoothFocusGrid(pend);
                            SpawnWorldRisingText("请点击树冠上的【砍伐扩地】气泡确认砍树！", pend);
                            break;
                        }
                        if (TryResolveStep0WorldTarget(out Vector2 step0Target, out _))
                        {
                            SmoothFocusGrid(step0Target);
                            SpawnWorldRisingText("请点击白手套指向的【原木堆】或林缘树木收集原木！", step0Target);
                            break;
                        }
                    }

                    Vector2 focus = tn != null ? new Vector2(tn.gx, tn.gy) : q.focusGrid;
                    if (_world.IsGridCoveredByForest(focus.x, focus.y))
                    {
                        if (_world.TryFindBestChopChunkToward(focus.x, focus.y, out int fcx, out int fcy, out Vector2 safeChop))
                        {
                            _world.HasPendingChop = true;
                            _world.PendingChopCx = fcx;
                            _world.PendingChopCy = fcy;
                            _world.PendingChopTimer = 5.0f;
                            SmoothFocusGrid(safeChop);
                            SpawnWorldRisingText("点击这片林缘树木砍伐扩地，即可发现新区域！", safeChop);
                            break;
                        }
                        focus = _world.Walkers.Count > 0 ? new Vector2(_world.Walkers[0].gx, _world.Walkers[0].gy) : new Vector2(16.0f, 18.5f);
                    }
                    SmoothFocusGrid(focus);
                    if (tn != null && tn.TotalPendingHarvestCount > 0 && _sim.TryCollectOrInteractNode(tn, out _))
                        break;
                    else
                        SpawnWorldRisingText("请点选视野内的树木、物资堆或目标设施推进主线！", focus);
                    break;
                }
            }
        }

        bool TryResolveStep0WorldTarget(out Vector2 outGrid, out float outLiftY)
        {
            Vector2 heroPos = _world.Walkers.Count > 0
                ? new Vector2(_world.Walkers[0].gx, _world.Walkers[0].gy)
                : new Vector2(15.8f, 18.4f);

            ForestSurvivalWorld.GroundPile bestPile = null;
            float bestPileDist = float.MaxValue;
            for (int i = 0; i < _world.GroundPiles.Count; i++)
            {
                var p = _world.GroundPiles[i];
                if (p.queued || !string.IsNullOrEmpty(p.salvageNodeId)) continue;
                if (_world.IsGridCoveredByForest(p.gx, p.gy)) continue;
                if (p.kind != ForestSurvivalWorld.FieldKind.LogPile &&
                    p.kind != ForestSurvivalWorld.FieldKind.RegrownTimber) continue;
                float d = Vector2.Distance(heroPos, new Vector2(p.gx, p.gy));
                if (d < bestPileDist)
                {
                    bestPileDist = d;
                    bestPile = p;
                }
            }
            if (bestPile != null)
            {
                outGrid = new Vector2(bestPile.gx, bestPile.gy);
                outLiftY = 0.22f;
                return true;
            }

            Vector2Int[] prefChunks =
            {
                new Vector2Int(4, 3),
                new Vector2Int(6, 7),
                new Vector2Int(7, 5),
                new Vector2Int(5, 7),
                new Vector2Int(3, 5),
            };
            for (int i = 0; i < prefChunks.Length; i++)
            {
                if (TryPickChunkForestPoint(prefChunks[i].x, prefChunks[i].y, heroPos, out outGrid))
                {
                    outLiftY = 0.35f;
                    return true;
                }
            }
            for (int cx = ForestSurvivalSim.MinPlayableChunk; cx <= ForestSurvivalSim.MaxPlayableChunk; cx++)
            {
                for (int cy = ForestSurvivalSim.MinPlayableChunk; cy <= ForestSurvivalSim.MaxPlayableChunk; cy++)
                {
                    if (TryPickChunkForestPoint(cx, cy, heroPos, out outGrid))
                    {
                        outLiftY = 0.35f;
                        return true;
                    }
                }
            }

            outGrid = new Vector2(15.8f, 17.4f);
            outLiftY = 0.30f;
            return false;
        }

        bool TryPickChunkForestPoint(int cx, int cy, Vector2 heroPos, out Vector2 outGrid)
        {
            outGrid = default;
            if (cx < ForestSurvivalSim.MinPlayableChunk || cx > ForestSurvivalSim.MaxPlayableChunk ||
                cy < ForestSurvivalSim.MinPlayableChunk || cy > ForestSurvivalSim.MaxPlayableChunk)
                return false;
            if (!_world.View.CanChopChunk(cx, cy)) return false;
            for (int q = 0; q < _world.ChopQueue.Count; q++)
                if (!_world.ChopQueue[q].isPile && _world.ChopQueue[q].chunkX == cx && _world.ChopQueue[q].chunkY == cy)
                    return false;

            int x0 = cx * ForestMap.ChunkSize;
            int y0 = cy * ForestMap.ChunkSize;
            float bestScore = float.MaxValue;
            bool found = false;
            for (int x = x0; x < x0 + ForestMap.ChunkSize; x++)
            {
                for (int y = y0; y < y0 + ForestMap.ChunkSize; y++)
                {
                    if (!_world.View.Map.InBounds(x, y) || _world.View.Map.IsCleared(x, y) || ForestMap.IsRiverCell(x, y))
                        continue;
                    bool adjCleared = _world.View.Map.IsCleared(x - 1, y) || _world.View.Map.IsCleared(x + 1, y) ||
                                      _world.View.Map.IsCleared(x, y - 1) || _world.View.Map.IsCleared(x, y + 1);
                    Vector2 cellCenter = new Vector2(x + 0.5f, y + 0.5f);
                    float score = Vector2.Distance(heroPos, cellCenter) + (adjCleared ? 0f : 8f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        outGrid = cellCenter;
                        found = true;
                    }
                }
            }
            return found;
        }

        void OnBottomDockClicked(int tabIdx)
        {
            switch (tabIdx)
            {
                case 0:
                    if (!_sim.IsFeatureUnlocked(FeatureGateId.Battle))
                    {
                        SpawnScreenCenterBanner("建好【野味炊事房】并完成 1 单居民需求后解锁【荒野防线迎击】！");
                        return;
                    }
                    OpenStagePosterModal();
                    break;
                case 1:
                    OpenQuickBuildList(showWarehouse: false);
                    break;
                case 2:
                    if (!_sim.IsFeatureUnlocked(FeatureGateId.HeroGrowth))
                    {
                        SpawnScreenCenterBanner("完成 1 单居民需求后解锁【幸存者英雄】养成系统！");
                        return;
                    }
                    OpenHeroModal(1); // 英雄：角色养成与图鉴总览
                    break;
                case 3:
                    if (!_sim.IsFeatureUnlocked(FeatureGateId.Bag))
                    {
                        SpawnScreenCenterBanner("修复【短波电台】或营地达到 Lv.3 后解锁【战略背包】！");
                        return;
                    }
                    OpenBagInventoryModal(); // 道具：全屏 4 列切角品质背包
                    break;
                case 4:
                    if (!_sim.IsFeatureUnlocked(FeatureGateId.Delegation))
                    {
                        SpawnScreenCenterBanner("建好【1号民居】后解锁【岗位委任】系统！");
                        return;
                    }
                    OpenHeroModal(0); // 委任：水世界 6 大岗位多槽委任抽屉
                    break;
                case 5:
                    if (!_sim.IsFeatureUnlocked(FeatureGateId.CityScavenge))
                    {
                        SpawnScreenCenterBanner("营地达到 Lv.3 修复【末日武装皮卡】后解锁【丧尸城飞车搜打撤】！");
                        JumpToNodeById("relic_truck");
                        return;
                    }
                    OpenCityDistrictSelector();
                    break;
            }
        }


        // ---------------- 漫画对话播放 ----------------
        public void EnqueueComicDialog(ComicLine[] lines)
        {
            if (lines == null || lines.Length == 0) return;
            for (int i = 0; i < lines.Length; i++)
                _dialogQueue.Enqueue(lines[i]);
            if (!_comicDialogOverlay.activeSelf)
                AdvanceComicDialog();
        }

        void RefreshLeaderBustIcon()
        {
            if (_topLeftLeaderBustImg != null && _sim != null)
            {
                _topLeftLeaderBustImg.sprite = ForestComicUiSkin.GetArt(_sim.ActiveLeaderBustKey, ForestComicUiSkin.GetArt("bust_leader", ForestComicUiSkin.RedDotBadge));
            }
        }

        void AdvanceComicDialog()
        {
            if (_dialogQueue.Count == 0)
            {
                _comicDialogOverlay.SetActive(false);
                return;
            }
            ComicLine line = _dialogQueue.Dequeue();
            string leftKey = (line.leftBust == "bust_leader" && _sim != null) ? _sim.ActiveLeaderBustKey : line.leftBust;
            _cdLeftBust.sprite = ForestComicUiSkin.GetArt(leftKey, ForestComicUiSkin.GetArt("bust_leader"));
            bool hasRight = !string.IsNullOrEmpty(line.rightBust);
            _cdRightBust.gameObject.SetActive(hasRight);
            if (hasRight)
            {
                string rightKey = (line.rightBust == "bust_leader" && _sim != null) ? _sim.ActiveLeaderBustKey : line.rightBust;
                _cdRightBust.sprite = ForestComicUiSkin.GetArt(rightKey, ForestComicUiSkin.GetArt("bust_leader"));
            }

            _cdLeftBust.color = (hasRight && line.rightSpeaking) ? new Color(0.45f, 0.45f, 0.45f, 0.92f) : Color.white;
            _cdRightBust.color = line.rightSpeaking ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.92f);
            _cdLeftBust.rectTransform.localScale = (hasRight && line.rightSpeaking) ? new Vector3(0.92f, 0.92f, 1f) : new Vector3(1.08f, 1.08f, 1f);
            _cdRightBust.rectTransform.localScale = line.rightSpeaking ? new Vector3(1.08f, 1.08f, 1f) : new Vector3(0.92f, 0.92f, 1f);

            _cdSpeakerNameTxt.text = line.speaker;
            _cdLineBodyTxt.text = line.text;
            _comicDialogOverlay.SetActive(true);
            ForestAudioManager.Play(GameSfx.DialogBlip, 0.72f, 0.05f, 0.06f);
        }

        // =====================================================================
        // 屏幕中央获得物资胶囊流 + 飞入资源栏 + 经验飞星 + 世界飘字
        // =====================================================================
        void ClearFloatingWorldToasts()
        {
            for (int i = _worldToasts.Count - 1; i >= 0; i--)
            {
                if (_worldToasts[i].rt != null)
                    SafeDestroy(_worldToasts[i].rt.gameObject);
            }
            _worldToasts.Clear();

            for (int i = _pickupToasts.Count - 1; i >= 0; i--)
            {
                if (_pickupToasts[i].rt != null)
                    SafeDestroy(_pickupToasts[i].rt.gameObject);
            }
            _pickupToasts.Clear();
        }

        void EnqueueCenterPickupToast(SurvRes res, int amount)
        {
            if (amount <= 0) return;
            if (_world != null && _world.InWaveDefense) return;
            if (_cityArena != null && _cityArena.IsRunning) return;
            if (HasAnyBlockingModalOpen()) return;

            // 同类物资短时间内合并计数，彻底杜绝满屏乱飞乱堆
            for (int i = 0; i < _pickupToasts.Count; i++)
            {
                if (_pickupToasts[i].res == res)
                {
                    _pickupToasts[i].amount += amount;
                    _pickupToasts[i].age = Mathf.Min(_pickupToasts[i].age, 0.12f);
                    if (_pickupToasts[i].text != null)
                        _pickupToasts[i].text.text = $"{ForestSurvivalSim.ResName(res)} +{ _pickupToasts[i].amount }";
                    return;
                }
            }

            // 最多同时保留 2 条纤薄胶囊，超限直接替换最旧一条
            while (_pickupToasts.Count >= 2)
            {
                if (_pickupToasts[0].rt != null) SafeDestroy(_pickupToasts[0].rt.gameObject);
                _pickupToasts.RemoveAt(0);
            }

            float baseY = -222f - _topSafePad - _pickupToasts.Count * 38f;
            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            Image bg = ForestUiWidgets.MakeSlicedImage("PickupToast", fxParent, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, baseY), new Vector2(206f, 34f), false);
            var cg = bg.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            Image ico = ForestUiWidgets.MakeIcon("Ico", bg.transform, ForestComicUiSkin.ResIcon(res), new Vector2(-78f, 0f), new Vector2(24f, 24f));
            ico.raycastTarget = false;
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Txt", bg.transform, $"{ForestSurvivalSim.ResName(res)} +{amount}", 15, new Color32(246, 250, 255, 255), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-46f, 0f), outline: false);
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;

            _pickupToasts.Add(new PickupToastItem { rt = bg.rectTransform, icon = ico, text = txt, cg = cg, res = res, amount = amount, age = 0f });
            ForestAudioManager.PlayCombo(res == SurvRes.Blueprint ? GameSfx.CoinChime : GameSfx.PickupPop, 0.65f, 0.045f, 5, 0.88f, 0.06f);
        }

        void HandleManualHarvestBurst(Vector2 worldGrid, List<ForestSurvivalSim.HarvestBurstEntry> entries)
        {
            if (entries == null || entries.Count == 0) return;
            if (_inFarmGardenMode || _inFishingMode) return;
            if (_world != null && _world.InWaveDefense) return;
            if (_cityArena != null && _cityArena.IsRunning) return;

            Vector2 halfSize = ForestUiSafeArea.GetLogicalCanvasSize(_canvasRt) * 0.5f;
            Vector2 fromCp = WorldToCanvas(ForestSliceView.Iso(worldGrid.x, worldGrid.y) + new Vector3(0f, 0.60f, 0f));
            fromCp.x = Mathf.Clamp(fromCp.x, -halfSize.x + 64f, halfSize.x - 64f);
            fromCp.y = Mathf.Clamp(fromCp.y, -halfSize.y + 180f, halfSize.y - 200f);

            int showCnt = Mathf.Min(entries.Count, 4);
            var sb = new System.Text.StringBuilder(48);
            for (int i = 0; i < showCnt; i++)
            {
                var e = entries[i];
                float spreadX = (i - (showCnt - 1) * 0.5f) * 28f;
                SpawnFlyIconToHud(e.res, fromCp + new Vector2(spreadX, 0f));
                if (i > 0) sb.Append("  ");
                sb.Append(ForestSurvivalSim.ResName(e.res)).Append(" +").Append(e.amount);
            }

            // 在被点击建筑正上方飘出清爽轻量收获数字（纯描边字无厚框，0.95秒淡出，严格避开右侧功能按钮列）
            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            Vector2 lblPos = fromCp + new Vector2(0f, 34f);
            lblPos.x = Mathf.Clamp(lblPos.x, -halfSize.x + 170f, halfSize.x - 215f);
            RectTransform rt = ForestUiWidgets.MakeRect("HarvestGainPop", fxParent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), lblPos, new Vector2(320f, 36f));
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Val", rt, sb.ToString(), 20, new Color32(255, 240, 146, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            txt.enableWordWrapping = false;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.raycastTarget = false;
            _dmgPopups.Add(new DamagePopupItem
            {
                rt = rt,
                txt = txt,
                startPos = lblPos,
                age = 0f,
                peakScale = 1.12f,
                lifetime = 0.95f,
                riseSpeed = 44f,
                driftX = 0f,
            });
            ForestAudioManager.Play(GameSfx.PickupPop, 0.80f, 0.05f, 0.05f);
        }

        void HandleStorageFullHint(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (Time.unscaledTime - _lastStorageFullHintTime < 4.0f) return;
            _lastStorageFullHintTime = Time.unscaledTime;
            ForestAudioManager.Play(GameSfx.UiError, 0.65f, 0.03f, 0.12f);
            ShowCompactTopToast(msg, isWarning: true);
        }

        static float EstimateToastPixelWidth(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return 200f;
            float w = 44f;
            for (int i = 0; i < msg.Length; i++)
            {
                char c = msg[i];
                w += c > 127 ? 16.5f : 9.5f;
            }
            return w;
        }

        static bool IsWarningToastTone(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;
            return msg.Contains("满仓") || msg.Contains("上限") || msg.Contains("不足") ||
                   msg.Contains("缺少") || msg.Contains("冷却") || msg.Contains("失败") ||
                   msg.Contains("无法") || msg.Contains("未解锁") || msg.Contains("偷走") ||
                   msg.Contains("请先");
        }

        void ShowCompactTopToast(string msg, bool isWarning)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (_cityArena != null && _cityArena.IsRunning) return;

            float now = Time.unscaledTime;
            if (msg == _lastToastMsg && now - _lastToastTime < 2.0f && _worldToasts.Count > 0)
                return;
            _lastToastMsg = msg;
            _lastToastTime = now;

            // 单槽丝滑替换：屏幕上永远最多只存在 1 条轻量提示胶囊，绝不堆叠扰民！
            for (int i = _worldToasts.Count - 1; i >= 0; i--)
            {
                if (_worldToasts[i].rt != null) SafeDestroy(_worldToasts[i].rt.gameObject);
            }
            _worldToasts.Clear();

            float estW = EstimateToastPixelWidth(msg);
            float pillW = Mathf.Clamp(estW, 200f, 466f);
            float pillH = estW > 448f ? 56f : 42f;
            Vector2 cp = new Vector2(0f, -172f - _topSafePad);

            Transform fxParent = _bannerOverlayLayer != null ? _bannerOverlayLayer : (_fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt);
            Image pill = ForestUiWidgets.MakeSlicedImage("CompactToast", fxParent, ForestComicUiSkin.HudGlassStrip, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), cp, new Vector2(pillW, pillH), false);
            pill.raycastTarget = false;
            var cg = pill.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            cg.alpha = 0f;

            // 左侧 4px 轻色条：普通信息暖金、满仓/缺料柔和珊瑚红，与顶栏语言 100% 统一
            RectTransform barRt = ForestUiWidgets.MakeRect("AccentBar", pill.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(4f, pillH - 16f));
            var barImg = barRt.gameObject.AddComponent<Image>();
            barImg.color = isWarning ? new Color32(255, 114, 128, 245) : new Color32(255, 208, 86, 245);
            barImg.raycastTarget = false;

            Color txtCol = isWarning ? new Color32(255, 232, 234, 255) : new Color32(246, 250, 255, 255);
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Txt", pill.transform, msg, 16, txtCol, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(3f, 0f), new Vector2(-30f, -8f), outline: false);
            txt.lineSpacing = 1.08f;
            txt.raycastTarget = false;

            _worldToasts.Add(new WorldTextToast { rt = pill.rectTransform, cg = cg, txt = txt, startPos = cp, age = 0f, rawMsg = msg });
        }

        void SpawnFlyIconToHud(SurvRes res, Vector2 fromCanvas)
        {
            if (_inFarmGardenMode || _inFishingMode) return;
            Vector2 halfSize = ForestUiSafeArea.GetLogicalCanvasSize(_canvasRt) * 0.5f;
            Vector2 toCanvas = new Vector2(-halfSize.x + 212f, halfSize.y - 119f - _topSafePad); // 精准飞入左上【仓XXX/XXX】胶囊
            if (_cityArena != null && _cityArena.IsRunning)
                toCanvas = new Vector2(0f, halfSize.y - 100f);
            else if (res == SurvRes.Blueprint)
                toCanvas = new Vector2(-halfSize.x + 362f, halfSize.y - 86f - _topSafePad);
            else if (_resDrawerExpanded && _resPillRts.TryGetValue(res, out RectTransform pillRt) && pillRt.gameObject.activeSelf)
                toCanvas = new Vector2(-halfSize.x + 206f, halfSize.y - 156f - _topSafePad + pillRt.anchoredPosition.y);

            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            Image fi = ForestUiWidgets.MakeIcon("FlyRes", fxParent, ForestComicUiSkin.ResIcon(res), fromCanvas, new Vector2(36f, 36f));
            fi.raycastTarget = false;
            _flyIcons.Add(new FlyIconItem { rt = fi.rectTransform, img = fi, from = fromCanvas, to = toCanvas, t = 0f, dur = 0.42f, targetRes = res });
        }

        void SpawnXpFlyStar(int xp, Vector2 worldGrid)
        {
            if (_inFarmGardenMode || _inFishingMode) return;
            if (_world != null && _world.InWaveDefense) return;
            if (HasAnyBlockingModalOpen()) return;
            Vector2 halfSize = ForestUiSafeArea.GetLogicalCanvasSize(_canvasRt) * 0.5f;
            Vector2 from = WorldToCanvas(ForestSliceView.Iso(worldGrid.x, worldGrid.y) + new Vector3(0f, 0.45f, 0f));
            Vector2 to = new Vector2(-halfSize.x + 132f, halfSize.y - 36f - _topSafePad);
            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            Image star = ForestUiWidgets.MakeIcon("FlyXpStar", fxParent, ForestComicUiSkin.GetUiArt("ww_xp_star", ForestComicUiSkin.RedDotBadge), from, new Vector2(44f, 44f));
            star.raycastTarget = false;
            ForestUiWidgets.MakeText("XpLbl", star.transform, $"+{xp}XP", 16, ForestComicUiSkin.AccentGold, TextAnchor.LowerCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(90f, 24f));
            _flyIcons.Add(new FlyIconItem { rt = star.rectTransform, img = star, from = from, to = to, t = 0f, dur = 0.60f, targetRes = SurvRes.Wood });
        }

        void SpawnWorldRisingText(string msg, Vector2 worldGrid)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (_inFarmGardenMode || _inFishingMode) return;
            if (_cityArena != null && _cityArena.IsRunning) return;
            if (_world != null && _world.InWaveDefense) return;
            if (HasAnyBlockingModalOpen()) return;
            ShowCompactTopToast(msg, IsWarningToastTone(msg));
        }

        void SpawnScreenCenterBanner(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            if (_cityArena != null && _cityArena.IsRunning) return;
            ShowCompactTopToast(msg, IsWarningToastTone(msg));
        }

        readonly int[] _dmgBucketSlots = new int[28];

        void SpawnFloatingDamageNumber(Vector3 worldPos, int dmg, bool isCrit)
        {
            bool isCityHighway = _cityArena != null && _cityArena.IsRunning;
            bool isArena = _world != null && _world.InWaveDefense;
            int maxPopups = isArena ? 8 : (isCityHighway ? 26 : 18);
            if (_dmgPopups.Count >= maxPopups) return;

            Vector2 baseCp = WorldToCanvas(worldPos);
            int nearbyCount = 0;
            for (int i = 0; i < _dmgPopups.Count; i++)
            {
                if (_dmgPopups[i].age < 0.30f && Vector2.Distance(_dmgPopups[i].startPos, baseCp) < (isArena ? 76f : 72f))
                    nearbyCount++;
            }
            float xOff = ((nearbyCount % 3) - 1) * (isArena ? 36f : 42f) + (isCrit ? 8f : 0f);
            float yOff = (nearbyCount % 4) * (isArena ? 20f : 22f) + (isCrit ? 14f : 2f);
            Vector2 cp = baseCp + new Vector2(xOff, yOff);

            if (_canvasRt != null && _canvasRt.rect.width > 100f)
            {
                float hw = _canvasRt.rect.width * 0.5f - 54f;
                float hh = _canvasRt.rect.height * 0.5f - 80f;
                cp.x = Mathf.Clamp(cp.x, -hw, hw);
                cp.y = Mathf.Clamp(cp.y, -hh, hh);
            }

            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            RectTransform rt = ForestUiWidgets.MakeRect("DmgNum", fxParent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), cp,
                new Vector2(isCityHighway ? 164f : (isArena ? 92f : 136f), isCityHighway ? 48f : (isArena ? 30f : 36f)));
            Color col = isCityHighway
                ? (isCrit ? (Color)new Color32(255, 206, 38, 255) : (Color)new Color32(255, 252, 244, 255))
                : (isCrit ? (Color)new Color32(255, 194, 42, 255) : (Color)new Color32(255, 252, 246, 255));
            int fSize = isArena ? (isCrit ? 23 : 18) : (isCityHighway ? (isCrit ? 38 : 27) : (isCrit ? 24 : 19));
            string label = isArena ? dmg.ToString() : (isCrit ? $"{dmg}!" : $"{dmg}");
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Val", rt, label, fSize, col, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            txt.fontStyle = isCrit && isCityHighway ? (FontStyles.Bold | FontStyles.Italic) : FontStyles.Bold;
            txt.enableWordWrapping = false;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.raycastTarget = false;
            _dmgPopups.Add(new DamagePopupItem
            {
                rt = rt,
                txt = txt,
                startPos = cp,
                age = 0f,
                peakScale = isCityHighway ? (isCrit ? 1.54f : 1.24f) : 1.15f,
                lifetime = isCityHighway ? (isCrit ? 0.80f : 0.66f) : 0.55f,
                riseSpeed = isCityHighway ? (isCrit ? 96f : 74f) : 52f,
                driftX = isCityHighway ? UnityEngine.Random.Range(-28f, 28f) : 0f,
            });
        }

        void SpawnTruckUpgradeCallout(Vector3 worldPos, string text, Color col)
        {
            if (string.IsNullOrEmpty(text)) return;
            Vector2 cp = WorldToCanvas(worldPos);
            // 连续播报（如连杀 + 破箱）自动错层纵向叠放，杜绝两行重影！
            int recentCallouts = 0;
            for (int i = 0; i < _dmgPopups.Count; i++)
            {
                if (_dmgPopups[i].rt != null && _dmgPopups[i].rt.name == "TruckUpgradePop" && _dmgPopups[i].age < 0.55f)
                    recentCallouts++;
            }
            cp.y += recentCallouts * 34f;
            if (_canvasRt != null && _canvasRt.rect.width > 100f)
            {
                float hw = _canvasRt.rect.width * 0.5f - 130f;
                cp.x = Mathf.Clamp(cp.x, -hw, hw);
            }
            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            RectTransform rt = ForestUiWidgets.MakeRect("TruckUpgradePop", fxParent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), cp, new Vector2(300f, 44f));
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Val", rt, text, 25, col, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);
            txt.fontStyle = FontStyles.Bold;
            txt.enableWordWrapping = false;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.raycastTarget = false;
            _dmgPopups.Add(new DamagePopupItem
            {
                rt = rt,
                txt = txt,
                startPos = cp,
                age = 0f,
                peakScale = 1.32f,
                lifetime = 1.15f,
                riseSpeed = 62f,
                driftX = 0f,
            });
        }

        void SpawnFloatingHealNumber(Vector3 worldPos, int heal)
        {
            if (heal <= 0 || _dmgPopups.Count > 28) return;
            Vector2 cp = WorldToCanvas(worldPos);
            Transform fxParent = _fxOverlayLayer != null ? _fxOverlayLayer : _canvasRt;
            RectTransform rt = ForestUiWidgets.MakeRect("HealNum", fxParent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), cp, new Vector2(210f, 44f));
            TextMeshProUGUI txt = ForestUiWidgets.MakeText("Val", rt, $"+{heal} 装甲", 25, new Color32(78, 255, 146, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            txt.enableWordWrapping = false;
            txt.overflowMode = TextOverflowModes.Overflow;
            txt.raycastTarget = false;
            _dmgPopups.Add(new DamagePopupItem { rt = rt, txt = txt, startPos = cp, age = 0f });
        }

        // =====================================================================
        // 每帧刷新同步
        // =====================================================================
        public void Tick(float dt)
        {
            if (_bootLoadingActive)
            {
                TickBootLoading(dt);
                return;
            }

            bool inArena = _world != null && _world.InWaveDefense;
            bool hideWorldFx = HasAnyBlockingModalOpen();
            if (_fxOverlayLayer != null && _fxOverlayLayer.gameObject.activeSelf == hideWorldFx)
                _fxOverlayLayer.gameObject.SetActive(!hideWorldFx);
            if (_panning && !_inFishingMode && !_inFarmGardenMode && !inArena && (_cityArena == null || !_cityArena.IsRunning))
            {
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, _panTarget, dt * 7.5f);
                if (_panChangeOrtho)
                    _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _panTargetOrtho, dt * 6.5f);
                if (Vector2.Distance(_cam.transform.position, _panTarget) < 0.04f)
                    _panning = false;
            }

            if (_cityArena != null && _cityArena.IsRunning)
            {
                _uiGlove?.Hide();
                _worldGlove?.Hide();
                TickCityJoystickInput();
                _cityArena.Tick(dt);
                RefreshCityDriveHud();
                TickCityHudOverlays(dt);
                if (_lootSettleModal.activeSelf && _lsSunburst != null)
                    _lsSunburst.rectTransform.Rotate(0f, 0f, 28f * dt);
                TickToastsAndFlyers(dt);
                return;
            }

            TickWarGarageShowcase(dt);

            if (inArena)
            {
                if (_mainHudLayer != null && _mainHudLayer.activeSelf) _mainHudLayer.SetActive(false);
                if (_worldTrackLayer != null && _worldTrackLayer.activeSelf) _worldTrackLayer.SetActive(false);
                _uiGlove?.Hide();
                _worldGlove?.Hide();
                SyncArenaHudAndResult(dt);
                TickToastsAndFlyers(dt);
                return;
            }
            else if (_wasInArenaBattle)
            {
                _wasInArenaBattle = false;
                _wasArenaResultShown = false;
                if (_waveCombatHud != null && _waveCombatHud.activeSelf) _waveCombatHud.SetActive(false);
                if (_arenaResultModal != null && _arenaResultModal.activeSelf) _arenaResultModal.SetActive(false);
                if (!_inFishingMode && !_inFarmGardenMode)
                {
                    if (_mainHudLayer != null && !_mainHudLayer.activeSelf) _mainHudLayer.SetActive(true);
                    if (_worldTrackLayer != null && !_worldTrackLayer.activeSelf) _worldTrackLayer.SetActive(true);
                }
            }

            if (_inFishingMode)
            {
                TickFishingMode(dt);
                TickToastsAndFlyers(dt);
                return;
            }
            if (_inFarmGardenMode)
            {
                TickFarmGardenMode(dt);
                TickToastsAndFlyers(dt);
                return;
            }

            RefreshMainHud(dt);
            RefreshWorldTrackBubbles();
            if (_footMenuNode != null && _footMenuRt.gameObject.activeSelf)
            {
                Vector2 fp = WorldToCanvas(ForestSliceView.Iso(_footMenuNode.gx, _footMenuNode.gy) + new Vector3(0f, 0.35f, 0f));
                _footMenuRt.anchoredPosition = fp;
            }
            if (_workshopDrawer.activeSelf) RefreshWorkshopDrawer();
            if (_farmDrawer != null && _farmDrawer.activeSelf) RefreshFarmDrawer();
            if (_ranchDrawer != null && _ranchDrawer.activeSelf) RefreshRanchDrawer();
            if (_residentDrawer.activeSelf) RefreshResidentDrawer();
            if (_caravanModal.activeSelf) RefreshCaravanModal();
            if (_crisisModal.activeSelf) RefreshCrisisPoster();
            if (_wavePrepModal != null && _wavePrepModal.activeSelf) RefreshStagePosterModal();
            if (_tacticalFormationModal != null && _tacticalFormationModal.activeSelf) RefreshTacticalFormationModal();
            if (_heroSpotlightModal.activeSelf && _heroSpotSunburst != null)
                _heroSpotSunburst.rectTransform.Rotate(0f, 0f, 30f * dt);

            UpdateTutorialGloves(dt);
            TickToastsAndFlyers(dt);
        }

        static string FormatDoneQuestText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "任务完成 · 领奖";
            int paren = raw.LastIndexOf(" (");
            string core = paren > 0 ? raw.Substring(0, paren).TrimEnd() : raw;
            return core + " · 领奖";
        }

        static int GetQuestXpPreview(int questIndex)
        {
            switch (questIndex)
            {
                case 0: return 35;
                case 1: return 40;
                case 2: return 45;
                case 3: return 45;
                case 4: return 45;
                case 5: return 55;
                case 6: return 55;
                case 7: return 60;
                case 8: return 70;
                case 9: return 75;
                case 10: return 80;
                case 11: return 85;
                case 12: return 95;
                case 13: return 105;
                case 14: return 115;
                case 15: return 125;
                case 16: return 135;
                case 17: return 150;
                case 18: return 165;
                case 19: return 180;
                case 20: return 200;
                default: return 250;
            }
        }

        void RefreshMainHud(float dt)
        {
            ForestAudioManager.SetModalAmbienceDuck(IsModalOpen);
            bool isMaxLv = _sim.CampLevel >= ForestSurvivalSim.MaxCampLevel;
            int xpNeed = Mathf.Max(1, ForestSurvivalSim.GetXpNeed(_sim.CampLevel));
            if (_cacheLv != _sim.CampLevel)
            {
                _cacheLv = _sim.CampLevel;
                _lvStarTxt.text = _cacheLv.ToString();
            }
            if (_cacheXp != _sim.CampXp || _cacheXpNeed != xpNeed)
            {
                _cacheXp = _sim.CampXp;
                _cacheXpNeed = xpNeed;
                _xpFillImg.fillAmount = isMaxLv ? 1f : Mathf.Clamp01(_sim.CampXp / (float)xpNeed);
                _xpBarTxt.text = isMaxLv ? "MAX" : $"{_sim.CampXp}/{xpNeed}";
            }
            if (_cachePop != _sim.CurrentPop || _cachePopCap != _sim.PopCap)
            {
                _cachePop = _sim.CurrentPop;
                _cachePopCap = _sim.PopCap;
                _popTxt.text = $"{_cachePop}/{_cachePopCap}";
            }
            if (_cacheCoins != _sim.Coins)
            {
                _cacheCoins = _sim.Coins;
                _coinTxt.text = _cacheCoins.ToString();
            }
            int curBp = _sim.Get(SurvRes.Blueprint);
            if (_cacheBp != curBp)
            {
                _cacheBp = curBp;
                _blueprintTxt.text = _cacheBp.ToString();
            }
            int curStock = _sim.CurrentMaxSingleStock;
            if (_cacheStock != curStock || _cacheCap != _sim.StorageCap)
            {
                _cacheStock = curStock;
                _cacheCap = _sim.StorageCap;
                string arrow = _resDrawerExpanded ? "▼" : "▶";
                bool full = _cacheCap > 0 && _cacheStock >= _cacheCap;
                _storageCapTxt.text = $"仓{_cacheStock}/{_cacheCap} {arrow}";
                _storageCapTxt.color = full
                    ? new Color32(255, 168, 176, 255)
                    : new Color32(236, 244, 255, 255);
                if (_storageAccentBar != null)
                {
                    _storageAccentBar.color = full
                        ? new Color32(244, 72, 92, 240)
                        : new Color32(94, 198, 255, 235);
                }
            }
            if (_moralePillTxt != null && _cacheMorale != _sim.MoraleTier)
            {
                _cacheMorale = _sim.MoraleTier;
                _moralePillTxt.text = _cacheMorale == 2 ? "沸腾+32%" : (_cacheMorale == 1 ? "温饱+20%" : "士气+0%");
                _moralePillTxt.color = _cacheMorale == 2 ? (Color)ForestComicUiSkin.AccentGold : (_cacheMorale == 1 ? (Color)new Color32(156, 252, 184, 255) : (Color)ForestComicUiSkin.InkHeaderLight);
                if (_moraleAccentBar != null)
                {
                    _moraleAccentBar.color = _cacheMorale == 2
                        ? new Color32(255, 206, 74, 240)
                        : (_cacheMorale == 1 ? new Color32(72, 224, 138, 235) : new Color32(156, 178, 214, 195));
                }
            }

            bool ordersOpen = _sim.IsFeatureUnlocked(FeatureGateId.Orders);
            if (_rightOrderEntryRt != null && _rightOrderEntryRt.gameObject.activeSelf != ordersOpen)
                _rightOrderEntryRt.gameObject.SetActive(ordersOpen);
            int readyOrders = 0;
            for (int i = 0; i < _sim.ActiveOrders.Count; i++)
                if (_sim.CanSatisfyOrder(i)) readyOrders++;
            bool chestReady = _sim.SatisfiedToday >= ForestSurvivalSim.SatisfiedGoal;
            if (_cacheReadyOrders != readyOrders || _cacheSatToday != _sim.SatisfiedToday)
            {
                _cacheReadyOrders = readyOrders;
                _cacheSatToday = _sim.SatisfiedToday;
                _orderBadgeCntTxt.text = chestReady
                    ? $"宝箱 {_sim.SatisfiedToday}/{ForestSurvivalSim.SatisfiedGoal}"
                    : (readyOrders > 0 ? $"可交({readyOrders}) {_sim.SatisfiedToday}/{ForestSurvivalSim.SatisfiedGoal}" : $"需求 {_sim.SatisfiedToday}/{ForestSurvivalSim.SatisfiedGoal}");
                _orderBadgeCntTxt.color = (chestReady || readyOrders > 0) ? (Color)new Color32(255, 236, 98, 255) : Color.white;
            }
            if (_orderRightDot != null)
                _orderRightDot.SetActive(ordersOpen && (readyOrders > 0 || chestReady));

            int slot = 0;
            for (int i = 0; i < HudPinnedRes.Length; i++)
            {
                SurvRes r = HudPinnedRes[i];
                RectTransform rt = _resPillRts[r];
                bool vis = _sim.IsResRevealed(r);
                if (rt.gameObject.activeSelf != vis) rt.gameObject.SetActive(vis);
                if (!vis) continue;

                rt.anchoredPosition = new Vector2(0f, -slot * 42f);
                int val = _sim.Get(r);
                if (!_cacheResVals.TryGetValue(r, out int prevVal) || prevVal != val)
                {
                    _cacheResVals[r] = val;
                    _resPillTxts[r].text = val.ToString();
                    _resPillTxts[r].color = (ForestSurvivalSim.IsWarehouseCapped(r) && val >= _sim.StorageCap)
                        ? (Color)ForestComicUiSkin.AccentRed
                        : Color.white;
                }

                float pt = _resPulseTimers[r];
                if (pt > 0f)
                {
                    pt = Mathf.Max(0f, pt - dt);
                    _resPulseTimers[r] = pt;
                    float s = 1f + Mathf.Sin((1f - pt / 0.28f) * Mathf.PI) * 0.24f;
                    rt.localScale = new Vector3(s, s, 1f);
                }
                else if (rt.localScale != Vector3.one) rt.localScale = Vector3.one;
                slot++;
            }

            bool battleUnlocked = _sim.IsFeatureUnlocked(FeatureGateId.Battle);
            bool showHorde = battleUnlocked && _sim.HordeWarningTriggered && !_sim.HordeRepelled;
            if (_hordeBadgeGo.activeSelf != showHorde) _hordeBadgeGo.SetActive(showHorde);
            if (showHorde)
            {
                _hordeBadgeGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(16f, -142f - _topSafePad);
                int sec = Mathf.CeilToInt(_sim.HordeTimerSec);
                if (_lastHordeSec != sec)
                {
                    _lastHordeSec = sec;
                    _hordeBadgeTimerTxt.text = $"{sec / 60:00}:{sec % 60:00}";
                }
            }

            var q = _sim.GetCurrentQuest();
            if (_cacheQuestIdx != _sim.QuestIndex || _cacheQuestCur != q.cur || _cacheQuestMax != q.max || _cacheQuestDone != q.done)
            {
                _cacheQuestIdx = _sim.QuestIndex;
                _cacheQuestCur = q.cur;
                _cacheQuestMax = q.max;
                _cacheQuestDone = q.done;
                _questCardBg.sprite = q.done ? ForestComicUiSkin.HudQuestFlatDone : ForestComicUiSkin.HudQuestFlat;
                if (_questFillImg != null)
                {
                    _questFillImg.color = q.done ? new Color32(62, 224, 110, 255) : new Color32(255, 168, 46, 255);
                    _questFillImg.fillAmount = q.max > 0 ? Mathf.Clamp01(q.cur / (float)q.max) : 1f;
                }
                _questCheckImg.gameObject.SetActive(q.done);
                if (_questBangBadge != null) _questBangBadge.gameObject.SetActive(_sim.QuestIndex < ForestSurvivalSim.StoryQuestTotalSteps);
                string qDisplay = q.done ? FormatDoneQuestText(q.text) : q.text;
                _questTitleTxt.color = q.done ? (Color)new Color32(255, 232, 118, 255) : Color.white;
                _questTitleTxt.text = qDisplay;
                if (_questRewardTagGo != null)
                {
                    bool showRwTag = _sim.QuestIndex < ForestSurvivalSim.StoryQuestTotalSteps;
                    _questRewardTagGo.SetActive(showRwTag);
                    if (showRwTag && _questRewardTxt != null)
                        _questRewardTxt.text = $"+{GetQuestXpPreview(_sim.QuestIndex)}XP";
                }
            }
            if (_questBangBadge != null && _questBangBadge.gameObject.activeSelf)
            {
                if (q.done)
                {
                    float bs = 1f + Mathf.Sin(Time.unscaledTime * 6.5f) * 0.11f;
                    _questBangBadge.rectTransform.localScale = new Vector3(bs, bs, 1f);
                }
                else if (_questBangBadge.rectTransform.localScale != Vector3.one)
                {
                    _questBangBadge.rectTransform.localScale = Vector3.one;
                }
            }
            if (_questPulseTimer > 0f)
            {
                _questPulseTimer = Mathf.Max(0f, _questPulseTimer - dt);
                float qs = 1f + Mathf.Sin((1f - _questPulseTimer / 0.28f) * Mathf.PI) * 0.10f;
                _questCardBg.rectTransform.localScale = new Vector3(qs, qs, 1f);
            }
            else
            {
                _questCardBg.rectTransform.localScale = Vector3.one;
            }

            // 右侧【行商电台】快捷入口（严格按渐进解锁门控，t=0s 零未解锁红点！）
            if (_caravanEntryRt != null)
            {
                bool hasRecruitCard = _sim.Get(SurvRes.RecruitTicket) > 0;
                bool showCaravan = _sim.IsFeatureUnlocked(FeatureGateId.RadioGacha);
                _caravanEntryRt.gameObject.SetActive(showCaravan);
                if (showCaravan)
                {
                    bool anyTradeReady = false;
                    if (_sim.RadioRepaired)
                    {
                        for (int i = 0; i < _sim.CaravanOffers.Count; i++)
                        {
                            CaravanOffer co = _sim.CaravanOffers[i];
                            if (!co.traded && _sim.Get(co.giveRes) >= co.giveAmt)
                            {
                                anyTradeReady = true;
                                break;
                            }
                        }
                    }
                    if (_caravanSubTxt != null)
                        _caravanSubTxt.text = hasRecruitCard ? $"招募({_sim.Get(SurvRes.RecruitTicket)})" : (!_sim.RadioRepaired ? "广播招募" : (anyTradeReady ? "可交割!" : "广播/行商"));
                    if (_caravanRedDot != null)
                        _caravanRedDot.SetActive(anyTradeReady || hasRecruitCard);
                }
            }

            RefreshRetentionEntryHud();

            bool heroUnlocked = _sim.IsFeatureUnlocked(FeatureGateId.HeroGrowth);
            bool bagUnlocked = _sim.IsFeatureUnlocked(FeatureGateId.Bag);
            bool delUnlocked = _sim.IsFeatureUnlocked(FeatureGateId.Delegation);
            bool cityUnlocked = _sim.IsFeatureUnlocked(FeatureGateId.CityScavenge);
            bool garageUnlocked = _sim.IsFeatureUnlocked(FeatureGateId.WarGarage);

            _dockLocks[0].gameObject.SetActive(!battleUnlocked); // 迎击
            _dockLocks[1].gameObject.SetActive(false);           // 建造（t=0s唯一开放）
            _dockLocks[2].gameObject.SetActive(!heroUnlocked);   // 英雄养成图鉴
            _dockLocks[3].gameObject.SetActive(!bagUnlocked);    // 道具背包
            _dockLocks[4].gameObject.SetActive(!delUnlocked);    // 委任抽屉
            _dockLocks[5].gameObject.SetActive(!cityUnlocked);   // 丧尸城

            _hudRedDotScanTimer -= dt;
            if (_hudRedDotScanTimer <= 0f)
            {
                _hudRedDotScanTimer = 0.22f;
                bool anyAffordableBuild = false;
                for (int i = 0; i < _sim.Nodes.Count; i++)
                {
                    CampNode n = _sim.Nodes[i];
                    if (n.state == NodeState.HiddenInForest && n.siteUncovered && !n.siteSalvageCleared && !_world.IsGridCoveredByForest(n.gx, n.gy))
                    { anyAffordableBuild = true; break; }
                    if (n.state == NodeState.HiddenInForest || _world.IsGridCoveredByForest(n.gx, n.gy)) continue;
                    if ((n.state == NodeState.Discovered || (n.state == NodeState.Active && n.level < n.maxLevel)) && _sim.CanAffordUpgradeAll(n))
                    { anyAffordableBuild = true; break; }
                }

                bool anyHeroGrowth = _sim.Get(SurvRes.RecruitTicket) > 0;
                bool anyHeroUnassigned = false;
                for (int i = 0; i < _sim.Heroes.Count; i++)
                {
                    HeroSpec h = _sim.Heroes[i];
                    if (IsHeroUpgradeableNow(i)) anyHeroGrowth = true;
                    if (!h.unlocked) continue;
                    if (!h.assigned) anyHeroUnassigned = true;
                }
                _cachedAnyAffordableBuild = anyAffordableBuild;
                _cachedAnyHeroGrowth = anyHeroGrowth;
                _cachedAnyHeroUnassigned = anyHeroUnassigned;
            }
            if (_leaderAlertDot != null)
                _leaderAlertDot.SetActive(garageUnlocked && (_cachedAnyHeroUnassigned || _cachedAnyHeroGrowth));
            RefreshLeaderBustIcon();

            BattleStageSpec curStageSpec = _sim.GetBattleStageSpec(_sim.CurrentBattleStage);
            if (_hordeBadgeTitleTxt != null)
                _hordeBadgeTitleTxt.text = ForestSurvivalSim.GetBattleActDef(_sim.CurrentBattleStage).alertLabel;
            _sim.GetPatrolPendingRewards(out int patExp, out _, out _, out int patMins);
            bool waveReady = _sim.CalcDeployedSquadPower() >= curStageSpec.recommendedPower || showHorde || (patMins >= 5 && patExp > 0);
            _dockRedDots[0].SetActive(battleUnlocked && waveReady);
            _dockRedDots[1].SetActive(_cachedAnyAffordableBuild);
            _dockRedDots[2].SetActive(heroUnlocked && _cachedAnyHeroGrowth);
            _dockRedDots[3].SetActive(bagUnlocked && (_sim.CurrentMaxSingleStock >= _sim.StorageCap || _sim.Get(SurvRes.ChoiceResBox) > 0));
            _dockRedDots[4].SetActive(delUnlocked && _cachedAnyHeroUnassigned);
            _dockRedDots[5].SetActive(cityUnlocked && _sim.DieselFuel > 0);
        }

        void RefreshWorldTrackBubbles()
        {
            if (IsModalOpen)
            {
                for (int i = 0; i < _checkMarks.Count; i++)
                    _checkMarks[i].rt.gameObject.SetActive(false);
                for (int i = 0; i < _worldBubbles.Count; i++)
                    _worldBubbles[i].rt.gameObject.SetActive(false);
                return;
            }

            float zoomScale = Mathf.Clamp(5.3f / Mathf.Max(2.5f, _cam.orthographicSize), 0.56f, 1.0f);

            for (int i = 0; i < _checkMarks.Count; i++)
            {
                if (i < _world.ChopQueue.Count)
                {
                    var task = _world.ChopQueue[i];
                    Vector2 cp = WorldToCanvas(ForestSliceView.Iso(task.gx, task.gy) + new Vector3(0f, task.isPile ? 0.42f : 0.72f, 0f));
                    TrackBubble cm = _checkMarks[i];
                    cm.rt.gameObject.SetActive(true);
                    cm.rt.localScale = Vector3.one * zoomScale;
                    cm.bg.enabled = false;
                    cm.label.text = "";
                    if (cm.icon2 != null) cm.icon2.gameObject.SetActive(false);
                    if (cm.subTxt1 != null) cm.subTxt1.gameObject.SetActive(false);
                    if (cm.subTxt2 != null) cm.subTxt2.gameObject.SetActive(false);
                    cm.icon.gameObject.SetActive(true);
                    cm.icon.sprite = ForestComicUiSkin.GetUiArt("ww_check_green", ForestComicUiSkin.GetArt("ico_check"));
                    cm.icon.rectTransform.sizeDelta = new Vector2(44f, 44f);
                    cm.rt.anchoredPosition = cp;
                }
                else _checkMarks[i].rt.gameObject.SetActive(false);
            }

            int used = 0;

            if (_world.HasPendingChop && used < _worldBubbles.Count)
            {
                float cgx = (_world.PendingChopCx + 0.5f) * ForestMap.ChunkSize;
                float cgy = (_world.PendingChopCy + 0.5f) * ForestMap.ChunkSize;
                float bob = Mathf.Sin(Time.time * 6f) * 4f;
                TryBindBubble(ref used, ForestSliceView.Iso(cgx, cgy) + new Vector3(0f, 0.55f, 0f), new Vector2(0f, bob),
                    new Vector2(136f, 50f), true, ForestComicUiSkin.ResIcon(SurvRes.Wood), "砍伐扩地", ForestComicUiSkin.AccentGreen,
                    () => _world.ConfirmPendingChop(), zoomScale, clampInsideHud: true);
            }

            for (int i = 0; i < _sim.Nodes.Count && used < _worldBubbles.Count; i++)
            {
                CampNode n = _sim.Nodes[i];
                // 铁律：未揭开或仍被树林覆盖的建筑点位严禁渲染任何悬浮气泡！
                if (n.state == NodeState.HiddenInForest || _world.IsGridCoveredByForest(n.gx, n.gy))
                    continue;

                if (n.state == NodeState.ReadyToHammer)
                {
                    CampNode cap = n;
                    float bob = Mathf.Sin(Time.time * 6.5f) * 7f;
                    TryBindBubble(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.75f, 0f), new Vector2(0f, bob),
                        new Vector2(78f, 78f), false, ForestComicUiSkin.GetArt("ico_hammer"), "", Color.white, () =>
                        {
                            ForestAudioManager.Play(GameSfx.BuildHammer, 0.90f, 0.04f, 0.08f);
                            _sim.CompleteHammerNode(cap);
                        }, zoomScale);
                }
                else if (n.state == NodeState.Constructing)
                {
                    CampNode cap = n;
                    float remF = Mathf.Max(0.1f, n.buildDuration - n.buildTimer);
                    bool freeFin = _sim.CanFreeFinishBuild(n);
                    string bText = freeFin ? $"免费收尾 {Mathf.CeilToInt(remF)}秒" : $"施工 {FormatShortDuration(remF)} · 加速";
                    Color bCol = freeFin ? (Color)ForestComicUiSkin.AccentGreen : (Color)ForestComicUiSkin.InkDark;
                    TryBindBubble(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.65f, 0f), Vector2.zero,
                        new Vector2(204f, 50f), true, null, bText, bCol, () =>
                        {
                            HandleNodeBuildSpeedupClicked(cap);
                        }, zoomScale);
                }
                else if (n.state == NodeState.Discovered && n.kind == NodeKind.RelicLoot)
                {
                    CampNode cap = n;
                    TryBindBubble(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.55f, 0f), Vector2.zero,
                        new Vector2(124f, 46f), true, ForestComicUiSkin.ResIcon(SurvRes.Blueprint), "拆解寻宝", ForestComicUiSkin.InkDark, () => _sim.StartBuildOrUpgrade(cap, out _), zoomScale);
                }
                else if (n.state == NodeState.Discovered && _sim.CampLevel >= n.unlockPlayerLv)
                {
                    CampNode cap = n;
                    float bob = Mathf.Sin(Time.time * 5.2f) * 3.5f;
                    TryBindBubble(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.62f, 0f), new Vector2(0f, bob),
                        new Vector2(122f, 46f), true, ForestComicUiSkin.GetArt("ico_hammer"), "可建造", ForestComicUiSkin.AccentGreen, () => OpenBuildConfirmCard(cap), zoomScale);
                }
                else if (n.state == NodeState.Active)
                {
                    CampNode cap = n;
                    if (n.kind == NodeKind.Farm)
                    {
                        int ripe = _sim.CountRipeFarmPlots();
                        int empty = _sim.CountEmptyFarmPlots();
                        if (ripe > 0)
                        {
                            TryBindHarvestPin(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.42f, 0f), i * 1.1f,
                                ForestComicUiSkin.ResIcon(SurvRes.Veggie), $"×{ripe}",
                                () =>
                                {
                                    if (_sim.HarvestAllRipeFarmPlots(out _))
                                        ForestAudioManager.Play(GameSfx.FarmHarvest, 0.85f, 0.05f, 0.06f);
                                }, zoomScale, isFull: false);
                        }
                        else if (empty > 0)
                        {
                            TryBindBubble(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.42f, 0f), Vector2.zero,
                                new Vector2(118f, 46f), true, ForestComicUiSkin.ResIcon(SurvRes.SeedVeggie), $"选种({empty})", ForestComicUiSkin.InkDark,
                                () => OpenFarmDrawer(), zoomScale);
                        }
                    }
                    else if (n.kind == NodeKind.Ranch)
                    {
                        int rdy = _sim.CountReadyRanchPens();
                        int idl = _sim.CountIdleRanchPens();
                        if (rdy > 0)
                        {
                            bool ranchFull = _sim.IsRanchCollectFullyCapped();
                            TryBindHarvestPin(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.72f, 0f), i * 1.1f,
                                ForestComicUiSkin.ResIcon(SurvRes.Pelt), ranchFull ? "满" : $"×{rdy}",
                                () =>
                                {
                                    if (_sim.CollectAllReadyRanchPens(out _))
                                        ForestAudioManager.Play(GameSfx.FarmHarvest, 0.85f, 0.05f, 0.06f);
                                }, zoomScale, isFull: ranchFull);
                        }
                        else if (idl > 0)
                        {
                            TryBindBubble(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.78f, 0f), Vector2.zero,
                                new Vector2(118f, 46f), true, ForestComicUiSkin.ResIcon(SurvRes.Veggie), $"投喂({idl})", ForestComicUiSkin.InkDark,
                                OpenRanchDrawer, zoomScale);
                        }
                    }
                    else if (n.TotalPendingHarvestCount > 0)
                    {
                        SurvRes pinRes = n.readyOutputs.Count > 0 ? n.readyOutputs[0].res : n.storedRes;
                        int pinCnt = n.TotalPendingHarvestCount;
                        bool nodeFull = _sim.IsNodeHarvestFullyCapped(n);
                        TryBindHarvestPin(ref used, ForestSliceView.Iso(n.gx, n.gy) + new Vector3(0f, 0.76f, 0f), i * 1.1f,
                            ForestComicUiSkin.ResIcon(pinRes), nodeFull ? "满" : $"+{pinCnt}",
                            () => _sim.TryCollectOrInteractNode(cap, out _), zoomScale, isFull: nodeFull);
                    }
                }
            }

            // 新砍开空地的【发现物/散落物资】高优醒目气泡：一触即派阿澈收集整合，完成后显露建筑地基！
            float salvageBob = Mathf.Sin(Time.time * 5.8f) * 4.5f;
            for (int i = 0; i < _world.GroundPiles.Count && used < _worldBubbles.Count; i++)
            {
                var p = _world.GroundPiles[i];
                if (p.queued || string.IsNullOrEmpty(p.salvageNodeId)) continue;
                var capPile = p;
                CampNode sn = _sim.Find(p.salvageNodeId);
                Sprite sIco = sn != null
                    ? ForestComicUiSkin.ResIcon(sn.salvageBonusRes)
                    : ForestComicUiSkin.GetArt("ico_blueprint", ForestComicUiSkin.ResIcon(SurvRes.Blueprint));
                string sLbl = !string.IsNullOrEmpty(p.customBubbleLabel)
                    ? p.customBubbleLabel
                    : (sn != null && !string.IsNullOrEmpty(sn.salvageLabel) ? $"收集:{sn.salvageLabel}" : $"收集:{p.salvageNodeId}");
                float bWidth = Mathf.Clamp(64f + sLbl.Length * 18f, 152f, 240f);
                TryBindBubble(ref used, ForestSliceView.Iso(p.gx, p.gy) + new Vector3(0f, 0.44f, 0f), new Vector2(0f, salvageBob),
                    new Vector2(bWidth, 50f), true, sIco, sLbl, ForestComicUiSkin.AccentGreen,
                    () => _world.QueueGroundPile(capPile), zoomScale);
            }

            // 1:1《疯狂水世界》居民需求纯白气泡：挂载在避难居民头顶，清爽展示 1~2 个图标 + 真实 have/need（充足 InkDark，不足 AccentRed，零黑描边！）
            Vector2 ordVilPos0 = new Vector2(-999f, -999f);
            Vector2 ordVilPos1 = new Vector2(-999f, -999f);
            if (_sim.IsFeatureUnlocked(FeatureGateId.Orders) && _sim.ActiveOrders.Count > 0 && used < _worldBubbles.Count)
            {
                if (_world.CivilianVillagers.Count > 0)
                {
                    int maxVilBubbles = Mathf.Min(_sim.ActiveOrders.Count, 2);
                    int boundCount = 0;
                    for (int oi = 0; oi < _sim.ActiveOrders.Count && boundCount < maxVilBubbles && used < _worldBubbles.Count; oi++)
                    {
                        ResidentDemand od = _sim.ActiveOrders[oi];
                        int vi = (od.walkerIndex + oi) % _world.CivilianVillagers.Count;
                        var v = _world.CivilianVillagers[vi];
                        if (_world.IsGridCoveredByForest(v.gx, v.gy)) continue;
                        Vector2 vp = new Vector2(v.gx, v.gy);
                        if (boundCount == 1 && Vector2.Distance(vp, ordVilPos0) < 2.2f) continue;

                        if (TryBindOrderDemandBubble(ref used, ForestSliceView.Iso(v.gx, v.gy) + new Vector3(0f, 0.68f, 0f), od, zoomScale))
                        {
                            if (boundCount == 0) ordVilPos0 = vp;
                            else ordVilPos1 = vp;
                            boundCount++;
                        }
                    }
                }
                else if (_world.Walkers.Count > 0 && _sim.ActiveDemand != null)
                {
                    int wi = Mathf.Clamp(_sim.ActiveDemand.walkerIndex, 0, _world.Walkers.Count - 1);
                    var w = _world.Walkers[wi];
                    if (!_world.IsGridCoveredByForest(w.gx, w.gy))
                        TryBindOrderDemandBubble(ref used, ForestSliceView.Iso(w.gx, w.gy) + new Vector3(0f, 0.70f, 0f), _sim.ActiveDemand, zoomScale);
                }
            }

            // 前期新手引导：未加入队列且不在密林内的原木堆/再生木头顶显示清晰可点的【捡原木】气泡
            bool showWoodPileGuideBubble = (_sim.QuestIndex == 0 || _sim.CampLevel <= 2) && _cam.orthographicSize < 6.8f;
            if (showWoodPileGuideBubble)
            {
                float woodBob = Mathf.Sin(Time.time * 5.5f) * 3.5f;
                for (int i = 0; i < _world.GroundPiles.Count && used < _worldBubbles.Count; i++)
                {
                    var p = _world.GroundPiles[i];
                    if (p.queued || !string.IsNullOrEmpty(p.salvageNodeId)) continue;
                    if (_world.IsGridCoveredByForest(p.gx, p.gy)) continue;
                    if (p.kind != ForestSurvivalWorld.FieldKind.LogPile &&
                        p.kind != ForestSurvivalWorld.FieldKind.RegrownTimber) continue;
                    var capPile = p;
                    TryBindBubble(ref used, ForestSliceView.Iso(p.gx, p.gy) + new Vector3(0f, 0.34f, 0f), new Vector2(0f, woodBob),
                        new Vector2(122f, 46f), true, ForestComicUiSkin.ResIcon(SurvRes.Wood), "捡原木", ForestComicUiSkin.InkDark,
                        () => _world.QueueGroundPile(capPile), zoomScale);
                }
            }

            // 普通居民日常烤火感谢闲聊气泡（全局同时最多显示 1 条且自动避让需求气泡，避免大段台词条遮挡供暖塔与仓库屋顶）
            bool chatterShown = false;
            for (int i = 0; i < _world.CivilianVillagers.Count && used < _worldBubbles.Count && !chatterShown; i++)
            {
                var v = _world.CivilianVillagers[i];
                if (_world.IsGridCoveredByForest(v.gx, v.gy)) continue;
                Vector2 vp = new Vector2(v.gx, v.gy);
                if (Vector2.Distance(vp, ordVilPos0) < 1.8f || Vector2.Distance(vp, ordVilPos1) < 1.8f) continue;
                if (_cam.orthographicSize < 6.4f && v.chatterTimer > 0f && !string.IsNullOrEmpty(v.chatterText))
                {
                    if (TryBindBubble(ref used, ForestSliceView.Iso(v.gx, v.gy) + new Vector3(0f, 0.66f, 0f), Vector2.zero,
                        new Vector2(216f, 48f), true, null, v.chatterText, ForestComicUiSkin.InkDark, null, zoomScale))
                        chatterShown = true;
                }
            }

            for (int i = 0; i < _world.Walkers.Count && used < _worldBubbles.Count && !chatterShown; i++)
            {
                var w = _world.Walkers[i];
                if (_world.IsGridCoveredByForest(w.gx, w.gy)) continue;
                if (_cam.orthographicSize < 6.0f && w.chatterTimer > 0f && !string.IsNullOrEmpty(w.chatterText))
                {
                    if (TryBindBubble(ref used, ForestSliceView.Iso(w.gx, w.gy) + new Vector3(0f, 0.68f, 0f), Vector2.zero,
                        new Vector2(198f, 48f), true, null, w.chatterText, ForestComicUiSkin.InkDark, null, zoomScale))
                        chatterShown = true;
                }
            }

            if (_cam.orthographicSize < 6.6f)
            {
                for (int i = 0; i < _world.GroundPiles.Count && used < _worldBubbles.Count; i++)
                {
                    var p = _world.GroundPiles[i];
                    if (p.queued || !string.IsNullOrEmpty(p.salvageNodeId) || p.kind == ForestSurvivalWorld.FieldKind.LogPile) continue;
                    if (_world.IsGridCoveredByForest(p.gx, p.gy)) continue;
                    if (showWoodPileGuideBubble && p.kind == ForestSurvivalWorld.FieldKind.RegrownTimber) continue;
                    var capPile = p;
                    Sprite ico = p.kind == ForestSurvivalWorld.FieldKind.BerryBush ? ForestComicUiSkin.ResIcon(SurvRes.Veggie) :
                                 p.kind == ForestSurvivalWorld.FieldKind.ScrapWreck ? ForestComicUiSkin.ResIcon(SurvRes.Scrap) :
                                 ForestComicUiSkin.ResIcon(SurvRes.Wood);
                    TryBindBubble(ref used, ForestSliceView.Iso(p.gx, p.gy) + new Vector3(0f, 0.42f, 0f), Vector2.zero,
                        new Vector2(36f, 36f), false, ico, "", Color.white, () => _world.QueueGroundPile(capPile), zoomScale);
                }
            }

            for (int i = used; i < _worldBubbles.Count; i++)
                _worldBubbles[i].rt.gameObject.SetActive(false);
        }

        bool TryBindOrderDemandBubble(ref int used, Vector3 worldPos, ResidentDemand d, float scale)
        {
            if (d == null || used >= _worldBubbles.Count) return false;
            Vector2 cp = WorldToCanvas(worldPos);
            float halfH = ForestUiSafeArea.GetLogicalCanvasSize(_canvasRt).y * 0.5f;
            float topCut = halfH - (cp.x < -40f ? 258f : 210f) - _topSafePad;
            float botCut = -halfH + 260f + _bottomSafePad;
            if (cp.x < -345f || cp.x > 345f || cp.y < botCut || cp.y > topCut) return false;

            bool hasTwo = d.amt2 > 0;
            Vector2 size = hasTwo ? new Vector2(140f, 80f) : new Vector2(88f, 80f);
            int have1 = _sim.Get(d.res1);
            string s1 = $"{have1}/{d.amt1}";
            Color c1 = have1 >= d.amt1 ? (Color)ForestComicUiSkin.InkDark : (Color)ForestComicUiSkin.AccentRed;

            TrackBubble tb = _worldBubbles[used++];
            tb.rt.gameObject.SetActive(true);
            tb.rt.localScale = Vector3.one * scale;
            tb.rt.sizeDelta = size;
            tb.rt.anchoredPosition = cp;
            tb.bg.sprite = ForestComicUiSkin.SpeechBubble;
            tb.bg.type = Image.Type.Sliced;
            tb.bg.color = Color.white;
            tb.bg.enabled = true;
            tb.bg.raycastTarget = true;
            tb.icon.raycastTarget = false;
            if (tb.pinBadgeGo != null) tb.pinBadgeGo.SetActive(false);
            tb.onClick = OpenResidentDemandDrawer;
            if (tb.btn != null)
            {
                tb.btn.interactable = true;
                tb.btn.targetGraphic = tb.bg;
            }

            tb.label.enabled = false;
            tb.icon.gameObject.SetActive(true);
            tb.icon.sprite = ForestComicUiSkin.ResIcon(d.res1);
            tb.subTxt1.gameObject.SetActive(true);
            tb.subTxt1.text = s1;
            tb.subTxt1.color = c1;

            if (hasTwo)
            {
                int have2 = _sim.Get(d.res2);
                string s2 = $"{have2}/{d.amt2}";
                Color c2 = have2 >= d.amt2 ? (Color)ForestComicUiSkin.InkDark : (Color)ForestComicUiSkin.AccentRed;

                tb.icon.rectTransform.anchoredPosition = new Vector2(-30f, 15f);
                tb.icon.rectTransform.sizeDelta = new Vector2(36f, 36f);
                tb.subTxt1.rectTransform.anchoredPosition = new Vector2(-30f, -12f);

                tb.icon2.gameObject.SetActive(true);
                tb.icon2.sprite = ForestComicUiSkin.ResIcon(d.res2);
                tb.icon2.rectTransform.anchoredPosition = new Vector2(30f, 15f);
                tb.icon2.rectTransform.sizeDelta = new Vector2(36f, 36f);

                tb.subTxt2.gameObject.SetActive(true);
                tb.subTxt2.text = s2;
                tb.subTxt2.color = c2;
                tb.subTxt2.rectTransform.anchoredPosition = new Vector2(30f, -12f);
                tb.label.text = $"{s1} {s2}";
            }
            else
            {
                tb.icon.rectTransform.anchoredPosition = new Vector2(0f, 15f);
                tb.icon.rectTransform.sizeDelta = new Vector2(36f, 36f);
                tb.subTxt1.rectTransform.anchoredPosition = new Vector2(0f, -12f);
                tb.icon2.gameObject.SetActive(false);
                tb.subTxt2.gameObject.SetActive(false);
                tb.label.text = s1;
            }
            return true;
        }

        /// <summary>水世界级明黄高光泽水滴收获定位针：带柔和浮沉呼吸与清晰图标+右下数量胶囊，0.5 秒锁死全场可收获焦点！</summary>
        bool TryBindHarvestPin(ref int used, Vector3 worldPos, float phase, Sprite ico, string badgeText, Action onClick, float scale = 1f, bool isFull = false)
        {
            if (used >= _worldBubbles.Count) return false;
            float bob = Mathf.Sin(Time.time * 4.2f + phase) * 5.2f;
            float breath = 1f + Mathf.Sin(Time.time * 4.2f + phase) * 0.035f;
            Vector2 cp = WorldToCanvas(worldPos) + new Vector2(0f, bob);
            float halfH = ForestUiSafeArea.GetLogicalCanvasSize(_canvasRt).y * 0.5f;
            float topCut = halfH - (cp.x < -40f ? 250f : 204f) - _topSafePad;
            float botCut = -halfH + 252f + _bottomSafePad;
            if (cp.x < -345f || cp.x > 345f || cp.y < botCut - 40f || cp.y > topCut) return false;

            TrackBubble tb = _worldBubbles[used++];
            tb.rt.gameObject.SetActive(true);
            float pinScale = Mathf.Clamp(scale, 0.84f, 1.12f) * breath;
            tb.rt.localScale = Vector3.one * pinScale;
            tb.rt.sizeDelta = new Vector2(82f, 100f);
            tb.rt.anchoredPosition = cp;
            tb.bg.sprite = ForestComicUiSkin.HarvestPinGold;
            tb.bg.type = Image.Type.Simple;
            tb.bg.color = Color.white;
            tb.bg.enabled = true;
            tb.bg.raycastTarget = (onClick != null);
            tb.icon.raycastTarget = false;
            tb.onClick = onClick;
            if (tb.btn != null)
            {
                tb.btn.interactable = (onClick != null);
                tb.btn.targetGraphic = tb.bg;
            }

            if (tb.icon2 != null) tb.icon2.gameObject.SetActive(false);
            if (tb.subTxt1 != null) tb.subTxt1.gameObject.SetActive(false);
            if (tb.subTxt2 != null) tb.subTxt2.gameObject.SetActive(false);
            tb.label.enabled = false;

            tb.icon.gameObject.SetActive(ico != null);
            if (ico != null)
            {
                tb.icon.sprite = ico;
                // 精准落在水滴上方圆球中心 (h=100, centerY=61.5 -> 相对 rt 中心 +11.5)
                tb.icon.rectTransform.anchoredPosition = new Vector2(0f, 11.5f);
                tb.icon.rectTransform.sizeDelta = new Vector2(46f, 46f);
            }

            if (tb.pinBadgeGo != null && tb.pinBadgeTxt != null)
            {
                bool hasBadge = !string.IsNullOrEmpty(badgeText);
                tb.pinBadgeGo.SetActive(hasBadge);
                if (hasBadge)
                {
                    tb.pinBadgeTxt.text = badgeText;
                    if (tb.pinBadgeBg != null)
                        tb.pinBadgeBg.color = isFull ? new Color32(198, 52, 68, 245) : new Color32(24, 34, 62, 245);
                    var brt = (RectTransform)tb.pinBadgeGo.transform;
                    brt.sizeDelta = new Vector2(Mathf.Clamp(16f + badgeText.Length * 11f, 38f, 64f), 24f);
                }
            }
            return true;
        }

        bool TryBindBubble(ref int used, Vector3 worldPos, Vector2 extraOffset, Vector2 size, bool showPaperBubble, Sprite ico, string text, Color txtCol, Action onClick, float scale = 1f, bool clampInsideHud = false)
        {
            if (used >= _worldBubbles.Count) return false;
            Vector2 cp = WorldToCanvas(worldPos) + extraOffset;
            float halfH = ForestUiSafeArea.GetLogicalCanvasSize(_canvasRt).y * 0.5f;
            float topCut = halfH - (cp.x < -40f ? 258f : 210f) - _topSafePad;
            float botCut = -halfH + 266f + _bottomSafePad;
            if (clampInsideHud)
            {
                cp.x = Mathf.Clamp(cp.x, -260f, 260f);
                cp.y = Mathf.Clamp(cp.y, botCut, topCut);
            }
            else if (cp.x < -345f || cp.x > 345f || cp.y < botCut - 40f || cp.y > topCut) return false;

            if (showPaperBubble && !string.IsNullOrEmpty(text))
            {
                float minW = 28f + text.Length * 18f + (ico != null ? 38f : 0f);
                size.x = Mathf.Max(size.x, Mathf.Min(264f, minW));
                size.y = Mathf.Max(size.y, 48f);
            }

            TrackBubble tb = _worldBubbles[used++];
            tb.rt.gameObject.SetActive(true);
            tb.rt.localScale = Vector3.one * scale;
            tb.rt.sizeDelta = size;
            tb.rt.anchoredPosition = cp;
            tb.bg.sprite = ForestComicUiSkin.SpeechBubble;
            tb.bg.type = Image.Type.Sliced;
            tb.bg.color = Color.white;
            tb.bg.enabled = showPaperBubble;
            tb.bg.raycastTarget = (onClick != null);
            tb.icon.raycastTarget = (onClick != null && !showPaperBubble);
            if (tb.pinBadgeGo != null) tb.pinBadgeGo.SetActive(false);
            tb.onClick = onClick;
            if (tb.btn != null)
            {
                tb.btn.interactable = (onClick != null);
                tb.btn.targetGraphic = showPaperBubble ? tb.bg : tb.icon;
            }

            if (tb.icon2 != null) tb.icon2.gameObject.SetActive(false);
            if (tb.subTxt1 != null) tb.subTxt1.gameObject.SetActive(false);
            if (tb.subTxt2 != null) tb.subTxt2.gameObject.SetActive(false);
            tb.label.enabled = true;

            if (ico != null && string.IsNullOrEmpty(text))
            {
                tb.icon.gameObject.SetActive(true);
                tb.icon.sprite = ico;
                tb.icon.rectTransform.anchoredPosition = Vector2.zero;
                tb.icon.rectTransform.sizeDelta = size;
                tb.label.text = "";
            }
            else if (ico != null)
            {
                tb.icon.gameObject.SetActive(true);
                tb.icon.sprite = ico;
                tb.icon.rectTransform.anchoredPosition = new Vector2(-size.x * 0.5f + 24f, 5f);
                tb.icon.rectTransform.sizeDelta = new Vector2(30f, 30f);
                tb.label.text = text;
                tb.label.color = txtCol;
                tb.label.rectTransform.offsetMin = new Vector2(42f, 12f);
                tb.label.rectTransform.offsetMax = new Vector2(-10f, -4f);
            }
            else
            {
                tb.icon.gameObject.SetActive(false);
                tb.label.text = text;
                tb.label.color = txtCol;
                tb.label.rectTransform.offsetMin = new Vector2(10f, 10f);
                tb.label.rectTransform.offsetMax = new Vector2(-10f, -4f);
            }
            return true;
        }


        // 摇杆输入与搜打撤 HUD 实时刷新详见 ForestSurvivalHud.CityAndGarage.cs
        // 推镜垂钓循环 TickFishingMode 详见 ForestSurvivalHud.Fishing.cs

        Vector2 GetUiGloveTarget(RectTransform targetRt, Vector2 fallback9x16, Vector2 extraOffset = default)
        {
            if (targetRt != null && _canvasRt != null && _canvasRt.rect.height > 200f)
            {
                Vector3 wc = targetRt.TransformPoint(targetRt.rect.center);
                Vector2 lp = (Vector2)_canvasRt.InverseTransformPoint(wc) + extraOffset;
                float minY = -_canvasRt.rect.height * 0.5f + 56f;
                if (lp.y < minY) lp.y = minY;
                return lp;
            }
            return fallback9x16 + extraOffset;
        }

        void UpdateTutorialGloves(float dt)
        {
            if (ForestGmConsole.IsGmPanelOpen ||
                (_loadingOverlay != null && _loadingOverlay.activeSelf) ||
                _comicDialogOverlay.activeSelf || _levelUpModal.activeSelf || _heroSpotlightModal.activeSelf ||
                _crisisModal.activeSelf || _itemTipPopup.activeSelf || _sourceRouteModal.activeSelf ||
                (_wavePrepModal != null && _wavePrepModal.activeSelf) ||
                (_tacticalFormationModal != null && _tacticalFormationModal.activeSelf) ||
                (_arenaResultModal != null && _arenaResultModal.activeSelf) ||
                (_quickListModal != null && _quickListModal.activeSelf) ||
                (_bagInventoryModal != null && _bagInventoryModal.activeSelf) ||
                (_heroDetailModal != null && _heroDetailModal.activeSelf) ||
                (_caravanModal != null && _caravanModal.activeSelf) ||
                (_citySelectModal != null && _citySelectModal.activeSelf) ||
                (_warGarageModal != null && _warGarageModal.activeSelf) ||
                (_cityOverclockModal != null && _cityOverclockModal.activeSelf) ||
                (_lootSettleModal != null && _lootSettleModal.activeSelf) ||
                IsAnyRetentionModalOpen())
            {
                _uiGlove.Hide();
                _worldGlove.Hide();
                return;
            }

            if (_buildCardModal.activeSelf)
            {
                _worldGlove.Hide();
                if (_bcConfirmBtn != null && _bcConfirmBtn.gameObject.activeSelf && _sim.CampLevel <= 5)
                    _uiGlove.ShowAt(GetUiGloveTarget(_bcConfirmBtn.GetComponent<RectTransform>(), new Vector2(20f, -310f)), dt);
                else
                    _uiGlove.Hide();
                return;
            }

            if (_farmDrawer != null && _farmDrawer.activeSelf)
            {
                _worldGlove.Hide();
                int plotCap = _sim.GetFarmPlotCap();
                bool allDryTilled = plotCap > 0 && _sim.CountEmptyFarmPlots() >= plotCap;
                if (_sim.CampLevel <= 2 && _fmMainBtn != null && (allDryTilled || _sim.CountRipeFarmPlots() > 0))
                    _uiGlove.ShowAt(GetUiGloveTarget(_fmMainBtn.GetComponent<RectTransform>(), new Vector2(108f, -584f)), dt);
                else
                    _uiGlove.Hide();
                return;
            }

            if (_ranchDrawer != null && _ranchDrawer.activeSelf)
            {
                _worldGlove.Hide();
                int penCap = _sim.GetRanchPenCap();
                bool allIdle = penCap > 0 && _sim.CountIdleRanchPens() >= penCap && _sim.Get(SurvRes.Veggie) >= 2 && _sim.Get(SurvRes.Water) >= 1;
                if (_sim.CampLevel <= 3 && _rnMainBtn != null && (allIdle || _sim.CountReadyRanchPens() > 0))
                    _uiGlove.ShowAt(GetUiGloveTarget(_rnMainBtn.GetComponent<RectTransform>(), new Vector2(108f, -584f)), dt);
                else
                    _uiGlove.Hide();
                return;
            }

            if (_workshopDrawer.activeSelf && _activeWorkshop != null)
            {
                _worldGlove.Hide();
                if (_sim.CampLevel <= 4 && _activeWorkshop.queue.Count == 0 && _wsProduceBtn != null)
                    _uiGlove.ShowAt(GetUiGloveTarget(_wsProduceBtn.GetComponent<RectTransform>(), new Vector2(20f, -565f)), dt);
                else
                    _uiGlove.Hide();
                return;
            }

            if (_residentDrawer.activeSelf)
            {
                _worldGlove.Hide();
                if (_sim.CampLevel <= 5)
                {
                    int bestSlot = 0;
                    for (int i = 0; i < _sim.ActiveOrders.Count && i < 3; i++)
                    {
                        if (_sim.CanSatisfyOrder(i)) { bestSlot = i; break; }
                    }
                    if (_ordDeliverBtns[bestSlot] != null)
                        _uiGlove.ShowAt(GetUiGloveTarget(_ordDeliverBtns[bestSlot].GetComponent<RectTransform>(), new Vector2(250f, 30f)), dt);
                    else
                        _uiGlove.ShowAt(new Vector2(250f, 30f), dt);
                }
                else
                {
                    _uiGlove.Hide();
                }
                return;
            }

            if (_heroAssignModal != null && _heroAssignModal.activeSelf)
            {
                _worldGlove.Hide();
                var qHero = _sim.GetCurrentQuest();
                if (_sim.CampLevel <= 5 && !qHero.done && qHero.actionKind == ForestSurvivalSim.QuestActionKind.OpenHeroGrowth)
                {
                    if (_heroActiveTab != 1 && _haTabBtn1 != null)
                    {
                        _uiGlove.ShowAt(GetUiGloveTarget(_haTabBtn1.GetComponent<RectTransform>(), new Vector2(118f, 398f)), dt);
                        return;
                    }
                    int bestHeroIdx = 0;
                    for (int i = 0; i < _sim.Heroes.Count && i < _haLvUpBtns.Length; i++)
                    {
                        HeroSpec h = _sim.Heroes[i];
                        if (!h.unlocked) continue;
                        bestHeroIdx = i;
                        if (_sim.Get(SurvRes.HeroExp) >= _sim.GetHeroLevelUpExpCost(h.level))
                            break;
                    }
                    if (_haLvUpBtns[bestHeroIdx] != null)
                    {
                        _uiGlove.ShowAt(GetUiGloveTarget(_haLvUpBtns[bestHeroIdx].GetComponent<RectTransform>(), new Vector2(160f, 240f)), dt);
                        return;
                    }
                }
                _uiGlove.Hide();
                return;
            }

            var q = _sim.GetCurrentQuest();
            if (!IsModalOpen && q.done && _sim.QuestIndex <= 2)
            {
                _worldGlove.Hide();
                Vector2 qClaimPos = GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f), new Vector2(34f, 0f));
                _uiGlove.ShowAt(qClaimPos, dt);
                return;
            }

            if (!IsModalOpen)
            {
                if (_world.HasPendingChop)
                {
                    _uiGlove.Hide();
                    float cgx = (_world.PendingChopCx + 0.5f) * ForestMap.ChunkSize;
                    float cgy = (_world.PendingChopCy + 0.5f) * ForestMap.ChunkSize;
                    Vector2 cp = WorldToCanvas(ForestSliceView.Iso(cgx, cgy) + new Vector3(0f, 0.55f, 0f));
                    cp.x = Mathf.Clamp(cp.x, -260f, 260f);
                    cp.y = Mathf.Clamp(cp.y, -420f, 430f) - 8f;
                    _worldGlove.ShowAt(cp, dt);
                    return;
                }

                for (int i = 0; i < _sim.Nodes.Count; i++)
                {
                    CampNode hn = _sim.Nodes[i];
                    if (hn.state == NodeState.ReadyToHammer && !_world.IsGridCoveredByForest(hn.gx, hn.gy))
                    {
                        Vector2 hp = WorldToCanvas(ForestSliceView.Iso(hn.gx, hn.gy) + new Vector3(0f, 0.9f, 0f));
                        if (Mathf.Abs(hp.x) < 340f && hp.y > -470f && hp.y < 540f)
                        {
                            _uiGlove.Hide();
                            _worldGlove.ShowAt(hp, dt);
                            return;
                        }
                    }
                }

                CampNode tn = !string.IsNullOrEmpty(q.targetNodeId) ? _sim.Find(q.targetNodeId) : null;
                if (tn != null)
                {
                    // Case A: 尚被密林遮挡 -> 白手套指向最近可砍伐的林缘树木块（阿澈砍树奔跑中自动隐藏）
                    if ((tn.state == NodeState.HiddenInForest && !tn.siteUncovered) || _world.IsGridCoveredByForest(tn.gx, tn.gy))
                    {
                        if (_world.ChopQueue.Count > 0)
                        {
                            _uiGlove.Hide();
                            _worldGlove.Hide();
                            return;
                        }
                        if (_world.TryFindBestChopChunkToward(tn.gx, tn.gy, out _, out _, out Vector2 chopFocus))
                        {
                            Vector2 cp = WorldToCanvas(ForestSliceView.Iso(chopFocus.x, chopFocus.y) + new Vector3(0f, 0.42f, 0f));
                            if (Mathf.Abs(cp.x) < 340f && cp.y > -470f && cp.y < 525f)
                            {
                                _uiGlove.Hide();
                                _worldGlove.ShowAt(cp, dt);
                                return;
                            }
                        }
                        _worldGlove.Hide();
                        _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                        return;
                    }

                    // Case B: 树林已砍开、地面待收集整合发现物 -> 白手套指向地面发现物（已在采集队列中则隐藏）
                    if ((tn.requiresSiteSalvage && !tn.siteSalvageCleared) || tn.state == NodeState.HiddenInForest)
                    {
                        ForestSurvivalWorld.GroundPile sp = _world.FindSalvagePileForNode(tn.id);
                        if (sp != null)
                        {
                            bool pileQueued = sp.queued;
                            if (!pileQueued)
                            {
                                for (int k = 0; k < _world.ChopQueue.Count; k++)
                                {
                                    if (_world.ChopQueue[k].isPile && _world.ChopQueue[k].pile == sp)
                                    {
                                        pileQueued = true;
                                        break;
                                    }
                                }
                            }
                            if (pileQueued)
                            {
                                _uiGlove.Hide();
                                _worldGlove.Hide();
                                return;
                            }
                            Vector2 spCanvas = WorldToCanvas(ForestSliceView.Iso(sp.gx, sp.gy) + new Vector3(0f, 0.42f, 0f));
                            if (Mathf.Abs(spCanvas.x) < 340f && spCanvas.y > -470f && spCanvas.y < 525f)
                            {
                                _uiGlove.Hide();
                                _worldGlove.ShowAt(spCanvas, dt);
                                return;
                            }
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                            return;
                        }
                        _uiGlove.Hide();
                        _worldGlove.Hide();
                        return;
                    }
                }

                if (_sim.CampLevel <= 5)
                {
                    if (q.step == 0 && q.actionKind == ForestSurvivalSim.QuestActionKind.FocusWorld)
                    {
                        // 阿澈正在奔跑或挥斧采集时隐藏白手套，绝不半途干扰！
                        if (_world.ChopQueue.Count > 0)
                        {
                            _uiGlove.Hide();
                            _worldGlove.Hide();
                            return;
                        }

                        if (TryResolveStep0WorldTarget(out Vector2 step0Grid, out float step0Lift))
                        {
                            Vector2 tp = WorldToCanvas(ForestSliceView.Iso(step0Grid.x, step0Grid.y) + new Vector3(0f, step0Lift, 0f));
                            if (Mathf.Abs(tp.x) < 330f && tp.y > -460f && tp.y < 515f)
                            {
                                _uiGlove.Hide();
                                _worldGlove.ShowAt(tp, dt);
                                return;
                            }
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                            return;
                        }
                    }

                    if (tn != null && !_world.IsGridCoveredByForest(tn.gx, tn.gy) &&
                        (tn.state == NodeState.Discovered || tn.state == NodeState.ReadyToHammer || tn.state == NodeState.Constructing || tn.state == NodeState.Active))
                    {
                        float yLift = tn.state == NodeState.ReadyToHammer ? 0.9f : 0.55f;
                        Vector2 np = WorldToCanvas(ForestSliceView.Iso(tn.gx, tn.gy) + new Vector3(0f, yLift, 0f));
                        if (Mathf.Abs(np.x) < 330f && np.y > -460f && np.y < 540f)
                        {
                            _uiGlove.Hide();
                            _worldGlove.ShowAt(np, dt);
                            return;
                        }
                        // 目标建筑尚在视野外时，轻点左下主线卡一键平移聚焦
                        _worldGlove.Hide();
                        _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                        return;
                    }

                    switch (q.actionKind)
                    {
                        case ForestSurvivalSim.QuestActionKind.OpenResidentOrders:
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_rightOrderEntryRt, new Vector2(277f, 480f), new Vector2(-10f, -6f)), dt);
                            return;

                        case ForestSurvivalSim.QuestActionKind.OpenHeroGrowth:
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_dockBtns[2] != null ? _dockBtns[2].GetComponent<RectTransform>() : null, new Vector2(-59f, -582f)), dt);
                            return;

                        case ForestSurvivalSim.QuestActionKind.OpenHeroDelegation:
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_dockBtns[4] != null ? _dockBtns[4].GetComponent<RectTransform>() : null, new Vector2(178f, -582f)), dt);
                            return;

                        case ForestSurvivalSim.QuestActionKind.OpenCaravan:
                        {
                            if (_caravanEntryRt != null && _caravanEntryRt.gameObject.activeSelf && _sim.RadioRepaired)
                            {
                                _worldGlove.Hide();
                                _uiGlove.ShowAt(GetUiGloveTarget(_caravanEntryRt, new Vector2(282f, 362f), new Vector2(-8f, -4f)), dt);
                                return;
                            }
                            CampNode rn = _sim.Find("radio_post");
                            if (rn != null && rn.state != NodeState.HiddenInForest && !_world.IsGridCoveredByForest(rn.gx, rn.gy))
                            {
                                Vector2 rp = WorldToCanvas(ForestSliceView.Iso(rn.gx, rn.gy) + new Vector3(0f, 0.55f, 0f));
                                if (Mathf.Abs(rp.x) < 330f && rp.y > -460f && rp.y < 540f)
                                {
                                    _uiGlove.Hide();
                                    _worldGlove.ShowAt(rp, dt);
                                    return;
                                }
                            }
                            if (_caravanEntryRt != null && _caravanEntryRt.gameObject.activeSelf)
                            {
                                _worldGlove.Hide();
                                _uiGlove.ShowAt(GetUiGloveTarget(_caravanEntryRt, new Vector2(282f, 362f), new Vector2(-8f, -4f)), dt);
                                return;
                            }
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                            return;
                        }

                        case ForestSurvivalSim.QuestActionKind.OpenCityRun:
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_dockBtns[5] != null ? _dockBtns[5].GetComponent<RectTransform>() : null, new Vector2(297f, -582f)), dt);
                            return;

                        case ForestSurvivalSim.QuestActionKind.FocusWorld:
                        {
                            if (!_world.IsGridCoveredByForest(q.focusGrid.x, q.focusGrid.y))
                            {
                                Vector2 tp = WorldToCanvas(ForestSliceView.Iso(q.focusGrid.x, q.focusGrid.y) + new Vector3(0f, 0.45f, 0f));
                                if (Mathf.Abs(tp.x) < 330f && tp.y > -460f && tp.y < 540f)
                                {
                                    _uiGlove.Hide();
                                    _worldGlove.ShowAt(tp, dt);
                                    return;
                                }
                            }
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                            return;
                        }

                        default:
                            _worldGlove.Hide();
                            _uiGlove.ShowAt(GetUiGloveTarget(_questCardBg != null ? _questCardBg.rectTransform : null, new Vector2(-130f, -482f)), dt);
                            return;
                    }
                }
            }

            _uiGlove.Hide();
            _worldGlove.Hide();
        }

        void TickToastsAndFlyers(float dt)
        {
            for (int i = _pickupToasts.Count - 1; i >= 0; i--)
            {
                PickupToastItem pt = _pickupToasts[i];
                pt.age += dt;
                float targetY = -222f - _topSafePad - i * 38f + Mathf.Min(10f, pt.age * 8f);
                pt.rt.anchoredPosition = new Vector2(0f, targetY);
                float fadeIn = Mathf.Clamp01(pt.age / 0.12f);
                float fadeOut = 1f - Mathf.Clamp01((pt.age - 1.15f) / 0.30f);
                pt.cg.alpha = Mathf.Min(fadeIn, fadeOut);
                if (pt.age >= 1.45f)
                {
                    SafeDestroy(pt.rt.gameObject);
                    _pickupToasts.RemoveAt(i);
                }
            }

            for (int i = _flyIcons.Count - 1; i >= 0; i--)
            {
                FlyIconItem f = _flyIcons[i];
                f.t += dt;
                float u = Mathf.Clamp01(f.t / f.dur);
                float ease = u * u * (3f - 2f * u);
                Vector2 pos = Vector2.Lerp(f.from, f.to, ease) + new Vector2(0f, Mathf.Sin(u * Mathf.PI) * 58f);
                f.rt.anchoredPosition = pos;
                f.rt.localScale = Vector3.one * Mathf.Lerp(1.06f, 0.70f, u);
                if (u >= 1f)
                {
                    if (_resPulseTimers.ContainsKey(f.targetRes))
                        _resPulseTimers[f.targetRes] = 0.28f;
                    SafeDestroy(f.rt.gameObject);
                    _flyIcons.RemoveAt(i);
                }
            }

            for (int i = _worldToasts.Count - 1; i >= 0; i--)
            {
                WorldTextToast wt = _worldToasts[i];
                wt.age += dt;
                float fadeIn = Mathf.Clamp01(wt.age / 0.12f);
                float fadeOut = 1f - Mathf.Clamp01((wt.age - 2.00f) / 0.35f);
                float a = Mathf.Min(fadeIn, fadeOut);
                float popScale = wt.age < 0.12f ? Mathf.Lerp(0.94f, 1f, fadeIn) : 1f;
                wt.rt.localScale = Vector3.one * popScale;
                wt.rt.anchoredPosition = wt.startPos + new Vector2(0f, Mathf.Clamp01(wt.age / 2.35f) * 8f);
                if (wt.cg != null) wt.cg.alpha = a;
                if (wt.age >= 2.35f)
                {
                    SafeDestroy(wt.rt.gameObject);
                    _worldToasts.RemoveAt(i);
                }
            }

            for (int i = _dmgPopups.Count - 1; i >= 0; i--)
            {
                DamagePopupItem dp = _dmgPopups[i];
                dp.age += dt;
                float u = Mathf.Clamp01(dp.age / Mathf.Max(0.15f, dp.lifetime));
                // 弹性上升 + 抛物线舒缓，击打感清脆不粘滞
                float easeY = 1f - (1f - u) * (1f - u);
                dp.rt.anchoredPosition = dp.startPos + new Vector2(dp.driftX * u, easeY * dp.riseSpeed * dp.lifetime);
                float scale = dp.age < 0.09f
                    ? Mathf.Lerp(0.68f, dp.peakScale, dp.age / 0.09f)
                    : Mathf.Lerp(dp.peakScale, 0.94f, Mathf.Clamp01((dp.age - 0.09f) / (dp.lifetime * 0.65f)));
                dp.rt.localScale = Vector3.one * scale;
                Color c = dp.txt.color;
                float fadeStart = dp.lifetime * 0.62f;
                c.a = 1f - Mathf.Clamp01((dp.age - fadeStart) / Mathf.Max(0.10f, dp.lifetime - fadeStart));
                dp.txt.color = c;
                if (dp.age >= dp.lifetime)
                {
                    SafeDestroy(dp.rt.gameObject);
                    _dmgPopups.RemoveAt(i);
                }
            }
        }

        // =====================================================================
        // 顶层启动 Loading 页（《末日囤货狂》带标题插画 + 装车进度条 + 底部《健康游戏忠告》全文）
        // =====================================================================
        void BuildBootLoadingOverlay()
        {
            RectTransform rt = ForestUiWidgets.MakeRect("BootLoadingOverlay", _canvasRt,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var backing = rt.gameObject.AddComponent<Image>();
            backing.color = new Color32(18, 13, 9, 255);
            backing.raycastTarget = true;
            _loadingCg = rt.gameObject.AddComponent<CanvasGroup>();
            _loadingOverlay = rt.gameObject;

            // 全屏等比铺满 9:16 主视觉插画（顶部含《末日囤货狂》立体木铁牌标题）
            RectTransform artRt = ForestUiWidgets.MakeRect("KeyArt", rt,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var artImg = artRt.gameObject.AddComponent<Image>();
            artImg.sprite = ForestComicUiSkin.GetArt("loading_hoarder", ForestComicUiSkin.GetArt("crisis_horde_bg"));
            artImg.preserveAspect = false;
            artImg.raycastTarget = false;
            var fitter = artRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 9f / 16f;

            // 底部深色渐变衬底，确保进度条与 48 字《健康游戏忠告》全文在任何手机分辨率下清晰易读
            Image footerBg = ForestUiWidgets.MakeSlicedImage("NoticeFooterBg", rt, null, new Color(0.06f, 0.04f, 0.03f, 0.82f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 188f), false);

            // 同心圆角手绘加载进度条（统一走 MakeRoundedProgressBar 杜绝按钮拉伸变形）
            Image barBg = ForestUiWidgets.MakeRoundedProgressBar("LoadingBarBg", footerBg.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(580f, 36f),
                new Color32(222, 138, 56, 255), out _loadingFillImg, innerPad: 2.5f);
            _loadingFillImg.fillAmount = 0f;

            _loadingTipTxt = ForestUiWidgets.MakeText("TipTxt", barBg.transform, "正在发动破皮卡下山进货... 0%", 16, Color.white,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);

            // 国家新闻出版署标准《健康游戏忠告》完整全文（微信小游戏提审必检项）
            ForestUiWidgets.MakeText("HealthyHeader", footerBg.transform, "《健康游戏忠告》", 16, new Color32(236, 206, 152, 255),
                TextAnchor.UpperCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 92f), new Vector2(-24f, 26f));

            const string healthyFullText =
                "抵制不良游戏，拒绝盗版游戏。注意自我保护，谨防受骗上当。\n" +
                "适度游戏益脑，沉迷游戏伤身。合理安排时间，享受健康生活。";
            TextMeshProUGUI body = ForestUiWidgets.MakeText("HealthyBody", footerBg.transform, healthyFullText, 15, new Color32(226, 218, 206, 255),
                TextAnchor.UpperCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(-20f, 64f));
            body.lineSpacing = 1.22f;

            _loadingOverlay.SetActive(false);
        }

        public void ShowCenterToast(string msg)
        {
            if (!string.IsNullOrEmpty(msg))
                SpawnScreenCenterBanner(msg);
        }

        public void StartBootLoading(float duration = 2.0f, Action onComplete = null, bool waitForExternalSync = false)
        {
            _bootLoadingDuration = Mathf.Max(0.5f, duration);
            _bootLoadingElapsed = 0f;
            _onBootLoadingDone = onComplete;
            _bootWaitSyncGate = waitForExternalSync;
            _bootLoadingActive = true;
            _loadingCg.alpha = 1f;
            _loadingOverlay.SetActive(true);
            ApplyLoadingProgressVisual(0.05f);
        }

        public void NotifyBootSyncComplete()
        {
            _bootWaitSyncGate = false;
        }

        public void ShowBootLoadingPreview(float progress = 0.72f)
        {
            _bootLoadingActive = false;
            _bootWaitSyncGate = false;
            _loadingCg.alpha = 1f;
            _loadingOverlay.SetActive(true);
            ApplyLoadingProgressVisual(Mathf.Clamp01(progress));
        }

        void ApplyLoadingProgressVisual(float p)
        {
            _loadingFillImg.fillAmount = p;
            int pct = Mathf.RoundToInt(p * 100f);
            string phase = _bootWaitSyncGate && p >= 0.72f ? "正在同步微信云端营地存档..."
                         : p < 0.42f ? "正在发动破皮卡下山进货..."
                         : p < 0.85f ? "正在把整条街物资搬回山寨..."
                         : "满载归营，准备升火开张...";
            _loadingTipTxt.text = $"{phase} {pct}%";
        }

        void TickBootLoading(float dt)
        {
            float step = Mathf.Min(0.1f, Mathf.Max(dt, Time.unscaledDeltaTime));
            float loadPortion = _bootLoadingDuration;
            float fadePortion = 0.32f;

            if (_bootWaitSyncGate)
            {
                // 等待云端拉档期间，进度条平滑推进至 82% 并保持等待（最长受 CloudConfig.StartupTimeout 6s 兜底）
                float holdLimit = loadPortion * 0.78f;
                _bootLoadingElapsed = Mathf.Min(holdLimit, _bootLoadingElapsed + step);
                float u = Mathf.Clamp01(_bootLoadingElapsed / loadPortion);
                float smooth = Mathf.Min(0.84f, 1f - Mathf.Pow(1f - u, 1.8f));
                ApplyLoadingProgressVisual(smooth);
                return;
            }

            _bootLoadingElapsed += step;
            if (_bootLoadingElapsed <= loadPortion)
            {
                float u = Mathf.Clamp01(_bootLoadingElapsed / loadPortion);
                float smooth = 1f - Mathf.Pow(1f - u, 1.8f);
                ApplyLoadingProgressVisual(smooth);
            }
            else
            {
                ApplyLoadingProgressVisual(1f);
                float fu = Mathf.Clamp01((_bootLoadingElapsed - loadPortion) / fadePortion);
                _loadingCg.alpha = 1f - fu;
                if (fu >= 1f)
                {
                    _bootLoadingActive = false;
                    _loadingOverlay.SetActive(false);
                    var cb = _onBootLoadingDone;
                    _onBootLoadingDone = null;
                    cb?.Invoke();
                }
            }
        }
    }
}
