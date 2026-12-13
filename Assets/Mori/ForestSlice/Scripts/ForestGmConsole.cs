using System;
using Gp.PublishSdk;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》工作室标准 GM 调试台（严格遵守四层真机封锁 + 双轨门控 + 标配双端清档确认闭环）：
    /// 1. 双轨门控（fail-closed）：IsGmAllowed = MoriPublishBridge.IsGmAllowed（仅认 Editor/微信开发者工具 || 经分远程白名单），不认构建调试宏；
    /// 2. 四层真机封锁：① 非授权按钮不渲染；② OpenPanel / TogglePanel 与每条 GM 指令首行强制 if (!IsGmAllowed) return；
    ///    ③ 不向正常章节/商店混入测试项；④ 广告兜底仅看 IsDevEnv，与远程 GM 严格隔离；
    /// 3. 4 大清晰分区页签：进度·关卡 / 英雄·战车 / 精准发料 / 存档·清档；
    /// 4. 标配「一键彻底清档（本地双槽 + 云端 wipeEpoch 墓碑）」：带二次防误触确认弹窗，走 PublishSdk.Manage.ExecuteStandardWipeAsync 闭环。
    /// </summary>
    public sealed class ForestGmConsole : MonoBehaviour
    {
        public static bool IsGmPanelOpen { get; private set; }
        public static bool IsGmAllowed => MoriPublishBridge.IsGmAllowed;

        static readonly SurvRes[][] CategoryItems =
        {
            // Tab 0: 原材采集 (9)
            new[]
            {
                SurvRes.Wood, SurvRes.Scrap, SurvRes.Water,
                SurvRes.Veggie, SurvRes.Cloth, SurvRes.Herb,
                SurvRes.Fish, SurvRes.Meat, SurvRes.Pelt,
            },
            // Tab 1: 建材五金 (10)
            new[]
            {
                SurvRes.Plank, SurvRes.WoodBed, SurvRes.IronBeam,
                SurvRes.Nails, SurvRes.IronIngot, SurvRes.MetalPipe,
                SurvRes.Parts, SurvRes.Blueprint, SurvRes.SpeedHourglass, SurvRes.MutantChip,
            },
            // Tab 2: 餐衣医药 (12)
            new[]
            {
                SurvRes.RoastVeggie, SurvRes.VeggieSoup, SurvRes.GrillFish,
                SurvRes.SmokedMeat, SurvRes.LinenShirt, SurvRes.LeatherBoots,
                SurvRes.FurCoat, SurvRes.PlateArmor, SurvRes.HerbPoultice,
                SurvRes.WarmTea, SurvRes.MedKit, SurvRes.Ration,
            },
            // Tab 3: 英雄农牧 (12)
            new[]
            {
                SurvRes.HeroExp, SurvRes.RecruitTicket, SurvRes.SkillBook,
                SurvRes.ShardUnivEpic, SurvRes.ShardUnivLeg, SurvRes.ChoiceResBox,
                SurvRes.HeroMedal, SurvRes.SeedVeggie, SurvRes.SeedFlax,
                SurvRes.SeedHerb, SurvRes.SeedGolden, SurvRes.Compost,
            },
        };

        static readonly string[] CategoryTitles =
        {
            "原材(9)",
            "建材(10)",
            "餐医(12)",
            "英农(12)",
        };

        static readonly string[] MainTabTitles =
        {
            "进度·关卡",
            "英雄·战车",
            "精准发料",
            "存档·清档",
        };

        static readonly int[] AmountOptions = { 5, 20, 100 };

        sealed class MaterialCellUi
        {
            public GameObject root;
            public Image bg;
            public Image icon;
            public TextMeshProUGUI nameTxt;
            public TextMeshProUGUI countTxt;
            public TextMeshProUGUI addBadgeTxt;
            public Button btn;
            public SurvRes boundRes;
        }

        ForestSurvivalSim _sim;
        ForestSurvivalWorld _world;
        ForestSurvivalHud _hud;
        ForestSaveManager _saveMgr;
        Action _onGmResetFullSave;
        Camera _hudCam;

        Canvas _canvas;
        RectTransform _canvasRt;
        GameObject _entryBtnGo;
        GameObject _modalRootGo;
        GameObject _wipeConfirmRootGo;
        Button _wipeConfirmOkBtn;
        TextMeshProUGUI _wipeConfirmOkLbl;

        TextMeshProUGUI _statusLine1Txt;
        TextMeshProUGUI _statusLine2Txt;
        TextMeshProUGUI _whQuickBtnLbl;
        TextMeshProUGUI _wipeMetaTxt;
        TextMeshProUGUI _feedbackTxt;

        int _selectedAmount = 20;
        int _activeTab = 0;
        int _activeMainTab = 0;
        bool _wipeInFlight;

        readonly Image[] _mainTabImgs = new Image[4];
        readonly TextMeshProUGUI[] _mainTabLbls = new TextMeshProUGUI[4];
        readonly GameObject[] _mainPages = new GameObject[4];

        readonly Image[] _amtBtnImgs = new Image[3];
        readonly TextMeshProUGUI[] _amtBtnLbls = new TextMeshProUGUI[3];
        readonly Image[] _tabBtnImgs = new Image[4];
        readonly TextMeshProUGUI[] _tabBtnLbls = new TextMeshProUGUI[4];
        readonly MaterialCellUi[] _cells = new MaterialCellUi[12];

        bool _subscribedSimEvents;

        public int SelectedAmount => _selectedAmount;
        public int ActiveTab => _activeTab;
        public int ActiveMainTab => _activeMainTab;
        public bool IsWipeConfirmOpen => _wipeConfirmRootGo != null && _wipeConfirmRootGo.activeSelf;

        public void Init(ForestSurvivalSim sim, ForestSurvivalWorld world, ForestSurvivalHud hud,
            ForestSaveManager saveMgr = null, Action onResetFullSave = null)
        {
            MoriPublishBridge.EnsureInitialized();
            IsGmPanelOpen = false;
            _sim = sim;
            _world = world;
            _hud = hud;
            _saveMgr = saveMgr;
            _onGmResetFullSave = onResetFullSave;
            _hudCam = ResolveTargetCamera();

            ForestComicUiSkin.Ensure();
            BuildCanvasRoot();
            BuildFloatingEntryButton();
            BuildModalPanel();
            BuildWipeConfirmModal();

            BindSimEvents();
            MoriPublishBridge.GmChanged -= OnGmAuthChanged;
            MoriPublishBridge.GmChanged += OnGmAuthChanged;
            MoriCloudSync.OnStatusChanged -= OnCloudStatusChanged;
            MoriCloudSync.OnStatusChanged += OnCloudStatusChanged;
            Canvas.willRenderCanvases -= OnWillRenderCanvases;
            Canvas.willRenderCanvases += OnWillRenderCanvases;

            SyncCanvasRenderMode();
            SelectMainTab(0);
            RefreshAll();
            SyncEntryVisibility();
        }

        void OnDisable()
        {
            if (IsGmPanelOpen)
                IsGmPanelOpen = false;
        }

        void OnDestroy()
        {
            IsGmPanelOpen = false;
            MoriPublishBridge.GmChanged -= OnGmAuthChanged;
            MoriCloudSync.OnStatusChanged -= OnCloudStatusChanged;
            Canvas.willRenderCanvases -= OnWillRenderCanvases;
            UnbindSimEvents();
        }

        void OnGmAuthChanged()
        {
            if (!IsGmAllowed && IsGmPanelOpen)
                ClosePanel();
            SyncEntryVisibility();
            if (IsGmPanelOpen) RefreshStatusBar();
        }

        void OnCloudStatusChanged()
        {
            if (IsGmPanelOpen) RefreshStatusBar();
        }

        void BindSimEvents()
        {
            if (_sim == null || _subscribedSimEvents) return;
            _subscribedSimEvents = true;
            _sim.OnResourceGained += OnSimResChanged;
            _sim.OnXpBurst += OnSimXpChanged;
            _sim.OnCampLevelUp += OnSimLevelUp;
            _sim.OnHeroUnlocked += OnSimHeroChanged;
        }

        void UnbindSimEvents()
        {
            if (_sim == null || !_subscribedSimEvents) return;
            _subscribedSimEvents = false;
            _sim.OnResourceGained -= OnSimResChanged;
            _sim.OnXpBurst -= OnSimXpChanged;
            _sim.OnCampLevelUp -= OnSimLevelUp;
            _sim.OnHeroUnlocked -= OnSimHeroChanged;
        }

        void OnSimResChanged(SurvRes r, int delta) { if (IsGmPanelOpen) RefreshAll(); }
        void OnSimXpChanged(int xp, Vector2 pos) { if (IsGmPanelOpen) RefreshStatusBar(); }
        void OnSimLevelUp(int lv, string[] unlocks) { if (IsGmPanelOpen) RefreshStatusBar(); }
        void OnSimHeroChanged(HeroSpec h) { if (IsGmPanelOpen) RefreshStatusBar(); }

        void OnWillRenderCanvases()
        {
            if (this == null || _canvas == null)
            {
                Canvas.willRenderCanvases -= OnWillRenderCanvases;
                return;
            }
            SyncCanvasRenderMode();
            SyncEntryVisibility();
            if (IsGmPanelOpen)
                RefreshStatusBar();
        }

        void Update()
        {
            if (_canvas == null || _sim == null) return;

#if UNITY_EDITOR || UNITY_STANDALONE
            if (IsGmAllowed && (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote)))
            {
                TogglePanel();
            }
            else if (IsGmPanelOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                if (IsWipeConfirmOpen) CloseWipeConfirmModal();
                else ClosePanel();
            }
#endif

            SyncCanvasRenderMode();
            SyncEntryVisibility();
            if (IsGmPanelOpen)
                RefreshStatusBar();
        }

        public void TogglePanel()
        {
            if (!IsGmAllowed) return;
            if (IsGmPanelOpen) ClosePanel();
            else OpenPanel();
        }

        public void OpenPanel()
        {
            if (!IsGmAllowed) return;
            if (_modalRootGo == null) return;
            IsGmPanelOpen = true;
            SyncCanvasRenderMode();
            _modalRootGo.SetActive(true);
            SyncEntryVisibility();
            RefreshAll();
        }

        public void ClosePanel()
        {
            CloseWipeConfirmModal();
            IsGmPanelOpen = false;
            if (_modalRootGo != null)
                _modalRootGo.SetActive(false);
            SyncEntryVisibility();
        }

        public void SelectMainTab(int tabIdx)
        {
            if (!IsGmAllowed && IsGmPanelOpen) return;
            _activeMainTab = Mathf.Clamp(tabIdx, 0, MainTabTitles.Length - 1);
            for (int i = 0; i < _mainPages.Length; i++)
            {
                if (_mainPages[i] != null)
                    _mainPages[i].SetActive(i == _activeMainTab);
                bool sel = i == _activeMainTab;
                if (_mainTabImgs[i] != null)
                    _mainTabImgs[i].sprite = sel ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.SubSlot;
                if (_mainTabLbls[i] != null)
                {
                    _mainTabLbls[i].color = sel ? Color.white : ForestUiWidgets.InkDark;
                    ForestUiWidgets.SetComicOutline(_mainTabLbls[i], sel);
                }
            }
            RefreshAll();
        }

        Camera ResolveTargetCamera()
        {
            if (_hud != null)
            {
                Canvas hc = _hud.GetComponentInChildren<Canvas>(true);
                if (hc != null && hc.worldCamera != null)
                    return hc.worldCamera;
            }
            return Camera.main;
        }

        void SyncCanvasRenderMode()
        {
            if (_canvas == null) return;
            if (_hudCam == null) _hudCam = ResolveTargetCamera();

            bool offscreenCapture = _hudCam != null && _hudCam.targetTexture != null;
            if (offscreenCapture)
            {
                if (_canvas.renderMode != RenderMode.ScreenSpaceCamera || _canvas.worldCamera != _hudCam)
                {
                    _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera = _hudCam;
                    _canvas.planeDistance = 4.5f;
                }
                _canvas.sortingOrder = 25650;
            }
            else
            {
                if (_canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    _canvas.worldCamera = null;
                }
                _canvas.sortingOrder = 650;
            }
        }

        void SyncEntryVisibility()
        {
            if (_entryBtnGo == null) return;
            // 四层真机封锁第 1 层：非授权态绝不渲染悬浮入口按钮
            bool showEntry = IsGmAllowed && !IsGmPanelOpen && (_hud == null || !_hud.IsModalOpen);
            if (_entryBtnGo.activeSelf != showEntry)
                _entryBtnGo.SetActive(showEntry);
        }

        void BuildCanvasRoot()
        {
            var cgo = new GameObject("ForestGmCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 650;

            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ForestUiDesignTokens.RefWidth, ForestUiDesignTokens.RefHeight);
            scaler.matchWidthOrHeight = 0f;

            _canvasRt = cgo.GetComponent<RectTransform>();
        }

        void BuildFloatingEntryButton()
        {
            float capsulePad = ForestUiSafeArea.GetCapsuleClearTopPad(_canvasRt);
            Vector2 entryPos = new Vector2(-18f, -(capsulePad + 472f));
            Image pill = ForestUiWidgets.MakeSlicedImage(
                "BtnGmEntry", _canvasRt, ForestComicUiSkin.SlimDarkPill, new Color(1f, 0.97f, 0.90f, 0.94f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                entryPos, new Vector2(114f, 42f), true);

            _entryBtnGo = pill.gameObject;

            var btn = pill.gameObject.AddComponent<Button>();
            btn.targetGraphic = pill;
            btn.onClick.AddListener(OpenPanel);
            ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, true);

            Sprite badgeSp = ForestComicUiSkin.GetArt("ico_hammer", ForestComicUiSkin.GetArt("ico_xp_star", ForestComicUiSkin.RedDotBadge));
            ForestUiWidgets.MakeIcon("Ico", pill.transform, badgeSp, new Vector2(-34f, 0f), new Vector2(24f, 24f));
            ForestUiWidgets.MakeText("Lbl", pill.transform, "GM", 20, ForestUiWidgets.WarmGold,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(14f, 0f), Vector2.zero, outline: true);
            if (!IsGmAllowed)
                _entryBtnGo.SetActive(false);
        }

        void BuildModalPanel()
        {
            RectTransform backdropRt = ForestUiWidgets.Stretch("GmModalRoot", _canvasRt);
            var backdropImg = backdropRt.gameObject.AddComponent<Image>();
            backdropImg.color = new Color(0.05f, 0.04f, 0.03f, 0.72f);
            backdropImg.raycastTarget = true;
            var backdropBtn = backdropRt.gameObject.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(ClosePanel);
            _modalRootGo = backdropRt.gameObject;

            // 主卡片外框 (668 x 1044 — 兼容 720×1280 与 1170×2532 安全区)
            Image cardOuter = ForestUiWidgets.MakeSlicedImage(
                "GmCardOuter", backdropRt, ForestComicUiSkin.DialogOuter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(668f, 1044f), true);

            ForestUiWidgets.MakeText(
                "HeaderTitle", cardOuter.transform, "★ GM 工作室调试台", 24, ForestUiWidgets.WarmGold,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-16f, -14f), new Vector2(520f, 38f), outline: true);

            ForestUiWidgets.MakeJellyButton(
                "BtnClose", cardOuter.transform, ForestComicUiSkin.BtnRed, "×", 26,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -11f), new Vector2(50f, 44f),
                ClosePanel, out _);

            // 暖羊皮纸内衬 (640 x 964)
            Image inner = ForestUiWidgets.MakeSlicedImage(
                "ParchmentBody", cardOuter.transform, ForestComicUiSkin.ParchmentPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -66f), new Vector2(640f, 964f), false);
            Transform body = inner.transform;

            // 顶部双行状态与权限栏 (616 x 64)
            Image statusPill = ForestUiWidgets.MakeSlicedImage(
                "TopStatusPill", body, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(616f, 64f), false);
            _statusLine1Txt = ForestUiWidgets.MakeText(
                "StatusLine1", statusPill.transform, "", 15, ForestUiWidgets.CreamLight,
                TextAnchor.MiddleCenter, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -2f), new Vector2(-16f, 0f), outline: true);
            _statusLine1Txt.enableWordWrapping = false;
            _statusLine2Txt = ForestUiWidgets.MakeText(
                "StatusLine2", statusPill.transform, "", 13, ForestUiWidgets.WarmGold,
                TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 2f), new Vector2(-16f, 0f), outline: true);
            _statusLine2Txt.enableWordWrapping = false;

            // 4 大主功能分页签 (y = -82, h = 44)
            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                float leftX = 12f + t * 156f;
                Button tb = ForestUiWidgets.MakeJellyButton(
                    "BtnMainTab_" + t, body, ForestComicUiSkin.SubSlot, MainTabTitles[t], 16,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(leftX, -82f), new Vector2(148f, 44f),
                    () => SelectMainTab(tabIdx), out TextMeshProUGUI tLbl);
                _mainTabImgs[t] = tb.GetComponent<Image>();
                _mainTabLbls[t] = tLbl;
            }

            // 中央内容容器 (y = -134, 616 x 776)
            RectTransform pagesRoot = ForestUiWidgets.MakeRect(
                "PagesRoot", body,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -134f), new Vector2(616f, 776f));

            _mainPages[0] = BuildPageProgressAndStages(pagesRoot);
            _mainPages[1] = BuildPageHeroesAndTruck(pagesRoot);
            _mainPages[2] = BuildPageMaterials(pagesRoot);
            _mainPages[3] = BuildPageSaveAndWipe(pagesRoot);

            // 底部实时操作反馈胶囊
            Image footPill = ForestUiWidgets.MakeSlicedImage(
                "FeedbackPill", body, ForestComicUiSkin.DarkPill, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(616f, 38f), false);
            _feedbackTxt = ForestUiWidgets.MakeText(
                "FeedbackTxt", footPill.transform,
                "提示：仅开发工具与经分远程白名单可见，编辑器支持 F1 / ~ 快捷开关",
                14, ForestUiWidgets.WarmGold, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f), outline: true);
            _feedbackTxt.enableWordWrapping = false;

            _modalRootGo.SetActive(false);
        }

        // ---------------------------------------------------------------------
        // Tab 0: 进度 · 营地 · 主线 · 关卡直达
        // ---------------------------------------------------------------------
        GameObject BuildPageProgressAndStages(Transform parent)
        {
            RectTransform page = ForestUiWidgets.Stretch("PageProgress", parent);
            float y = -6f;

            MakeSectionHeader(page, "★ 领主星级与经验（Lv.1 ~ Lv.30）", y);
            y -= 32f;
            Image boxLv = MakeSectionBox(page, "BoxLv", y, 162f);
            MakeRow3Button(boxLv.transform, 0, -10f, ForestComicUiSkin.BtnOrange, "主角经验 +50", 15, () => AddPlayerXp(50));
            MakeRow3Button(boxLv.transform, 1, -10f, ForestComicUiSkin.BtnOrange, "主角经验 +250", 15, () => AddPlayerXp(250));
            MakeRow3Button(boxLv.transform, 2, -10f, ForestComicUiSkin.BtnGreen, "主角直升 +1级", 15, () => JumpToPlayerLevel(_sim != null ? _sim.CampLevel + 1 : 2));

            MakeRow4Button(boxLv.transform, 0, -60f, ForestComicUiSkin.BtnBlue, "跳至 Lv.3", 15, () => JumpToPlayerLevel(3));
            MakeRow4Button(boxLv.transform, 1, -60f, ForestComicUiSkin.BtnBlue, "跳至 Lv.6", 15, () => JumpToPlayerLevel(6));
            MakeRow4Button(boxLv.transform, 2, -60f, ForestComicUiSkin.BtnBlue, "跳至 Lv.10", 15, () => JumpToPlayerLevel(10));
            MakeRow4Button(boxLv.transform, 3, -60f, ForestComicUiSkin.BtnBlue, "跳至 Lv.15", 15, () => JumpToPlayerLevel(15));

            MakeRow3Button(boxLv.transform, 0, -110f, ForestComicUiSkin.BtnBlue, "满级 Lv.30", 15, () => JumpToPlayerLevel(ForestSurvivalSim.MaxCampLevel));
            MakeRow3Button(boxLv.transform, 1, -110f, ForestComicUiSkin.BtnOrange, "铜币 +5000", 15, () => AddCoins(5000));
            MakeRow3Button(boxLv.transform, 2, -110f, ForestComicUiSkin.BtnOrange, "铜币 +5万", 15, () => AddCoins(50000));
            y -= 174f;

            MakeSectionHeader(page, "★ 营地建设 · 生产秒完 · 主线任务", y);
            y -= 32f;
            Image boxCamp = MakeSectionBox(page, "BoxCamp", y, 162f);
            MakeRow3Button(boxCamp.transform, 0, -10f, ForestComicUiSkin.BtnGreen, "一键拓荒全图", 14, ClearFullMapTerritory);
            MakeRow3Button(boxCamp.transform, 1, -10f, ForestComicUiSkin.BtnGreen, "解锁全营地建筑", 14, UnlockAllCampBuildings);
            ForestUiWidgets.MakeJellyButton(
                "BtnUpgradeWarehouse", boxCamp.transform, ForestComicUiSkin.BtnBlue, "仓库扩容+1级", 14,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f + 2 * 201.5f, -10f), new Vector2(193f, 44f),
                OnQuickUpgradeWarehouse, out _whQuickBtnLbl);

            MakeRow2Button(boxCamp.transform, 0, -60f, ForestComicUiSkin.BtnGreen, "秒完建造 / 生产 / 农牧", 15, InstantCompleteAll);
            MakeRow2Button(boxCamp.transform, 1, -60f, ForestComicUiSkin.BtnOrange, "完成当前主线任务 (+1步)", 15, CompleteCurrentQuest);

            MakeRow2Button(boxCamp.transform, 0, -110f, ForestComicUiSkin.BtnBlue, "全资源补满 +20", 15, FillAllResources20);
            MakeRow2Button(boxCamp.transform, 1, -110f, ForestComicUiSkin.BtnOrange, "全徽章 + 自选箱 + 沙漏", 14, GrantAllBadgesAndChoiceBoxes);
            y -= 174f;

            MakeSectionHeader(page, "★ 关卡验收直达器（第 1 ~ 40 关）", y);
            y -= 32f;
            Image boxStage = MakeSectionBox(page, "BoxStage", y, 162f);
            MakeRow4Button(boxStage.transform, 0, -10f, ForestComicUiSkin.BtnGrey, "关卡 -1", 15, () => StepBattleStage(-1));
            MakeRow4Button(boxStage.transform, 1, -10f, ForestComicUiSkin.BtnGreen, "关卡 +1", 15, () => StepBattleStage(1));
            MakeRow4Button(boxStage.transform, 2, -10f, ForestComicUiSkin.BtnBlue, "第 1 关", 15, () => SetBattleStage(1));
            MakeRow4Button(boxStage.transform, 3, -10f, ForestComicUiSkin.BtnBlue, "第 5 关", 15, () => SetBattleStage(5));

            MakeRow4Button(boxStage.transform, 0, -60f, ForestComicUiSkin.BtnBlue, "第 8 关", 15, () => SetBattleStage(8));
            MakeRow4Button(boxStage.transform, 1, -60f, ForestComicUiSkin.BtnBlue, "第 10 关", 15, () => SetBattleStage(10));
            MakeRow4Button(boxStage.transform, 2, -60f, ForestComicUiSkin.BtnBlue, "第 15 关", 15, () => SetBattleStage(15));
            MakeRow4Button(boxStage.transform, 3, -60f, ForestComicUiSkin.BtnBlue, "第 20 关", 15, () => SetBattleStage(20));

            MakeRow2Button(boxStage.transform, 0, -110f, ForestComicUiSkin.BtnBlue, "直达第 30 关", 15, () => SetBattleStage(30));
            MakeRow2Button(boxStage.transform, 1, -110f, ForestComicUiSkin.BtnOrange, "直达最终第 40 关", 15, () => SetBattleStage(ForestSurvivalSim.MaxBattleStages));

            return page.gameObject;
        }

        // ---------------------------------------------------------------------
        // Tab 1: 英雄养成 · 战车改装 · 车长装备 · 丧尸城 · 垂钓
        // ---------------------------------------------------------------------
        GameObject BuildPageHeroesAndTruck(Transform parent)
        {
            RectTransform page = ForestUiWidgets.Stretch("PageHeroesTruck", parent);
            float y = -6f;

            MakeSectionHeader(page, "★ 骨干英雄 · 招募 · 碎片 · 勋章", y);
            y -= 32f;
            Image boxHero = MakeSectionBox(page, "BoxHero", y, 212f);
            MakeRow4Button(boxHero.transform, 0, -10f, ForestComicUiSkin.BtnGreen, "解锁全9英雄", 14, UnlockAllHeroes);
            MakeRow4Button(boxHero.transform, 1, -10f, ForestComicUiSkin.BtnGreen, "全英雄+阵型", 14, UnlockAllHeroesAndFormations);
            MakeRow4Button(boxHero.transform, 2, -10f, ForestComicUiSkin.BtnBlue, "全队 +1级", 14, () => AddAllHeroLevels(1));
            MakeRow4Button(boxHero.transform, 3, -10f, ForestComicUiSkin.BtnBlue, "全队 +5级", 14, () => AddAllHeroLevels(5));

            MakeRow3Button(boxHero.transform, 0, -60f, ForestComicUiSkin.BtnOrange, "英雄经验 +2万", 14, GrantHeroExp20k);
            MakeRow3Button(boxHero.transform, 1, -60f, ForestComicUiSkin.BtnOrange, "招募卡 +20", 14, () => GrantMaterial(SurvRes.RecruitTicket, 20));
            MakeRow3Button(boxHero.transform, 2, -60f, ForestComicUiSkin.BtnGreen, "全英雄碎片 +30", 14, GrantAllHeroShards30);

            MakeRow3Button(boxHero.transform, 0, -110f, ForestComicUiSkin.BtnOrange, "万能碎片 +20", 14, GrantUniversalShards20);
            MakeRow3Button(boxHero.transform, 1, -110f, ForestComicUiSkin.BtnBlue, "技能书 +50", 14, () => GrantMaterial(SurvRes.SkillBook, 50));
            MakeRow3Button(boxHero.transform, 2, -110f, ForestComicUiSkin.BtnOrange, "英雄勋章 +30", 14, () => GrantMaterial(SurvRes.HeroMedal, 30));

            MakeRow2Button(boxHero.transform, 0, -160f, ForestComicUiSkin.BtnOrange, "全 6 类徽章各+2 · 自选箱+5", 14, GrantAllBadgesAndChoiceBoxes);
            MakeRow2Button(boxHero.transform, 1, -160f, ForestComicUiSkin.BtnBlue, "加速沙漏 +20", 14, () => GrantMaterial(SurvRes.SpeedHourglass, 20));
            y -= 228f;

            MakeSectionHeader(page, "★ 武装战车 · 车长装备 · 丧尸城 · 垂钓", y);
            y -= 32f;
            Image boxTruck = MakeSectionBox(page, "BoxTruck", y, 212f);
            MakeRow2Button(boxTruck.transform, 0, -10f, ForestComicUiSkin.BtnGreen, "解锁战车 & 全 5 丧尸城区", 15, UnlockTruckAndAllCity);
            MakeRow2Button(boxTruck.transform, 1, -10f, ForestComicUiSkin.BtnOrange, "战车全部改装位 +1 级", 15, () => UpgradeAllTruckSlots(1));

            MakeRow2Button(boxTruck.transform, 0, -60f, ForestComicUiSkin.BtnOrange, "车长全套装备 & 天赋 +1 阶", 15, () => UpgradeAllLeaderGear(1));
            MakeRow2Button(boxTruck.transform, 1, -60f, ForestComicUiSkin.BtnBlue, "变异芯片 +50 · 零件 +30", 14, GrantTruckModPack);

            MakeRow3Button(boxTruck.transform, 0, -110f, ForestComicUiSkin.BtnGreen, "战车燃油 +5", 15, () => GrantCityFuel(5));
            MakeRow3Button(boxTruck.transform, 1, -110f, ForestComicUiSkin.BtnBlue, "万能鱼饵 +20", 15, () => GrantFishBait(20));
            MakeRow3Button(boxTruck.transform, 2, -110f, ForestComicUiSkin.BtnOrange, "行军口粮 +50", 15, () => GrantMaterial(SurvRes.Ration, 50));

            MakeRow2Button(boxTruck.transform, 0, -160f, ForestComicUiSkin.BtnBlue, "打开战车改装车库", 15, OpenGarageFromGm);
            MakeRow2Button(boxTruck.transform, 1, -160f, ForestComicUiSkin.BtnGreen, "打开丧尸城出征", 15, OpenCityFromGm);

            return page.gameObject;
        }

        // ---------------------------------------------------------------------
        // Tab 2: 精准材料发放（4 大分类 × 12 格全图标可视化网格）
        // ---------------------------------------------------------------------
        GameObject BuildPageMaterials(Transform parent)
        {
            RectTransform page = ForestUiWidgets.Stretch("PageMaterials", parent);

            ForestUiWidgets.MakeText(
                "SecBTitle", page, "★ 点击任意材料格立即发放", 17, ForestUiWidgets.InkDark,
                TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(4f, -6f), new Vector2(260f, 36f), outline: false);

            ForestUiWidgets.MakeText(
                "AmtHint", page, "档位:", 15, ForestUiWidgets.InkMuted,
                TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-264f, -6f), new Vector2(60f, 36f), outline: false);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                int amt = AmountOptions[i];
                float rightX = -174f + i * 84f;
                Button b = ForestUiWidgets.MakeJellyButton(
                    "BtnAmt_" + amt, page, ForestComicUiSkin.BtnGrey, "+" + amt, 16,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(rightX, -5f), new Vector2(78f, 38f),
                    () => SetAmountMultiplier(amt), out TextMeshProUGUI lbl);
                _amtBtnImgs[idx] = b.GetComponent<Image>();
                _amtBtnLbls[idx] = lbl;
            }

            // 4 大材料子分类页签
            for (int t = 0; t < 4; t++)
            {
                int tabIdx = t;
                float leftX = t * 156f;
                Button tb = ForestUiWidgets.MakeJellyButton(
                    "BtnTab_" + t, page, ForestComicUiSkin.SubSlot, CategoryTitles[t], 15,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(leftX, -52f), new Vector2(148f, 40f),
                    () => SelectCategoryTab(tabIdx), out TextMeshProUGUI tLbl);
                _tabBtnImgs[t] = tb.GetComponent<Image>();
                _tabBtnLbls[t] = tLbl;
            }

            // 3 列 x 4 行 = 12 格材料网格 (200 x 108)
            for (int i = 0; i < 12; i++)
            {
                int cellIdx = i;
                int col = i % 3;
                int row = i / 3;
                float x = col * 208f;
                float y = -104f - row * 116f;

                Image cellBg = ForestUiWidgets.MakeSlicedImage(
                    "MatCell_" + i, page, ForestComicUiSkin.SubSlot, Color.white,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(200f, 108f), true);

                var cellBtn = cellBg.gameObject.AddComponent<Button>();
                cellBtn.targetGraphic = cellBg;

                Image ico = ForestUiWidgets.MakeIcon(
                    "Ico", cellBg.transform, ForestComicUiSkin.ResIcon(SurvRes.Wood),
                    new Vector2(34f, 0f), new Vector2(54f, 54f), new Vector2(0f, 0.5f), false);

                TextMeshProUGUI nameTxt = ForestUiWidgets.MakeText(
                    "Name", cellBg.transform, "原木", 16, ForestUiWidgets.InkDark,
                    TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(66f, -12f), new Vector2(128f, 26f), outline: false);

                TextMeshProUGUI cntTxt = ForestUiWidgets.MakeText(
                    "Cnt", cellBg.transform, "拥有: 0", 14, ForestUiWidgets.InkMuted,
                    TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(66f, -42f), new Vector2(128f, 24f), outline: false);

                Image badgeBg = ForestUiWidgets.MakeSlicedImage(
                    "AddBadge", cellBg.transform, ForestComicUiSkin.BtnGreen, Color.white,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-8f, 8f), new Vector2(76f, 28f), false);
                TextMeshProUGUI badgeTxt = ForestUiWidgets.MakeText(
                    "BadgeTxt", badgeBg.transform, "+20", 15, Color.white,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 1f), Vector2.zero, outline: true);

                var ui = new MaterialCellUi
                {
                    root = cellBg.gameObject,
                    bg = cellBg,
                    icon = ico,
                    nameTxt = nameTxt,
                    countTxt = cntTxt,
                    addBadgeTxt = badgeTxt,
                    btn = cellBtn,
                };
                cellBtn.onClick.AddListener(() => GrantMaterial(_cells[cellIdx].boundRes));
                _cells[i] = ui;
            }

            // 底部一键补满与仓库扩容
            MakeRow2Button(page, 0, -582f, ForestComicUiSkin.BtnBlue, "全 43 种材料各补满 +20", 15, FillAllResources20);
            MakeRow2Button(page, 1, -582f, ForestComicUiSkin.BtnGreen, "立即扩容仓库 +1 级", 15, OnQuickUpgradeWarehouse);

            return page.gameObject;
        }

        // ---------------------------------------------------------------------
        // Tab 3: 挂机模拟 · 日常重置 · 云存档 · 权限刷新 · 标配一键彻底清档
        // ---------------------------------------------------------------------
        GameObject BuildPageSaveAndWipe(Transform parent)
        {
            RectTransform page = ForestUiWidgets.Stretch("PageSaveWipe", parent);
            float y = -6f;

            MakeSectionHeader(page, "★ 离线挂机 · 每日重置 · 跨天验收", y);
            y -= 32f;
            Image boxTime = MakeSectionBox(page, "BoxTime", y, 114f);
            MakeRow3Button(boxTime.transform, 0, -10f, ForestComicUiSkin.BtnOrange, "模拟离线 +2h", 14, () => SimulateOfflineHours(2f));
            MakeRow3Button(boxTime.transform, 1, -10f, ForestComicUiSkin.BtnOrange, "模拟离线 +8h", 14, () => SimulateOfflineHours(8f));
            MakeRow3Button(boxTime.transform, 2, -10f, ForestComicUiSkin.BtnBlue, "巡逻挂机 +2h", 14, AddPatrol2Hours);

            MakeRow2Button(boxTime.transform, 0, -60f, ForestComicUiSkin.BtnGreen, "重置今日广告·限购 (+1天)", 14, ResetDailyLimits);
            MakeRow2Button(boxTime.transform, 1, -60f, ForestComicUiSkin.BtnBlue, "弹出离线收益结算窗", 14, OpenOfflineModalFromGm);
            y -= 130f;

            MakeSectionHeader(page, "★ 云存档同步 · 远程 GM 授权联调", y);
            y -= 32f;
            Image boxCloud = MakeSectionBox(page, "BoxCloud", y, 114f);
            MakeRow2Button(boxCloud.transform, 0, -10f, ForestComicUiSkin.BtnGreen, "立即存盘并推云", 15, GmSaveNowAndPush);
            MakeRow2Button(boxCloud.transform, 1, -10f, ForestComicUiSkin.BtnOrange, "清本地缓存（测重启拉云）", 14, GmClearLocalForPullTest);

            MakeRow2Button(boxCloud.transform, 0, -60f, ForestComicUiSkin.BtnBlue, "刷新经分远程 GM 权限", 15, RefreshRemoteGmAuth);
            MakeRow2Button(boxCloud.transform, 1, -60f, ForestComicUiSkin.BtnGrey, "打开账号诊断 / 6位认领码", 14, OpenDiagnosticFromGm);
            y -= 136f;

            MakeSectionHeader(page, "★ 高危操作：全工作室标配双端彻底清档", y);
            y -= 32f;
            Image boxWipe = MakeSectionBox(page, "BoxWipe", y, 224f);
            _wipeMetaTxt = ForestUiWidgets.MakeText(
                "WipeMetaTxt", boxWipe.transform, "", 15, ForestUiWidgets.InkDark,
                TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-32f, 120f), outline: false);
            _wipeMetaTxt.enableWordWrapping = true;

            ForestUiWidgets.MakeJellyButton(
                "BtnStandardWipe", boxWipe.transform, ForestComicUiSkin.BtnRed, "一键彻底清档（本地双槽 + 云端墓碑）", 17,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 58f),
                RequestConfirmStandardWipe, out _);

            return page.gameObject;
        }

        // ---------------------------------------------------------------------
        // 二次防误触确认弹窗（对齐 GameManageClient.StandardWipeConfirmTitle / Body）
        // ---------------------------------------------------------------------
        void BuildWipeConfirmModal()
        {
            RectTransform mask = ForestUiWidgets.Stretch("GmWipeConfirmRoot", _canvasRt);
            var maskImg = mask.gameObject.AddComponent<Image>();
            maskImg.color = new Color(0.03f, 0.02f, 0.02f, 0.78f);
            maskImg.raycastTarget = true;
            var maskBtn = mask.gameObject.AddComponent<Button>();
            maskBtn.transition = Selectable.Transition.None;
            maskBtn.onClick.AddListener(CloseWipeConfirmModal);
            _wipeConfirmRootGo = mask.gameObject;

            Image card = ForestUiWidgets.MakeSlicedImage(
                "ConfirmCard", mask, ForestComicUiSkin.DialogOuter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(584f, 420f), true);

            ForestUiWidgets.MakeText(
                "Title", card.transform, GameManageClient.StandardWipeConfirmTitle, 24, ForestUiWidgets.WarmGold,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f), new Vector2(520f, 38f), outline: true);

            Image body = ForestUiWidgets.MakeSlicedImage(
                "Body", card.transform, ForestComicUiSkin.ParchmentPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -66f), new Vector2(552f, 336f), false);

            TextMeshProUGUI bodyTxt = ForestUiWidgets.MakeText(
                "ConfirmBodyTxt", body.transform, GameManageClient.StandardWipeConfirmBody, 19, ForestUiWidgets.InkDark,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(500f, 184f), outline: false);
            bodyTxt.enableWordWrapping = true;

            ForestUiWidgets.MakeJellyButton(
                "BtnWipeCancel", body.transform, ForestComicUiSkin.BtnGrey, "取 消", 20,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 24f), new Vector2(226f, 60f),
                CloseWipeConfirmModal, out _);

            _wipeConfirmOkBtn = ForestUiWidgets.MakeJellyButton(
                "BtnWipeConfirmOk", body.transform, ForestComicUiSkin.BtnRed, "确认彻底清档", 20,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 24f), new Vector2(246f, 60f),
                OnConfirmStandardWipeClicked, out _wipeConfirmOkLbl);

            _wipeConfirmRootGo.SetActive(false);
        }

        static void MakeSectionHeader(Transform parent, string title, float y)
        {
            ForestUiWidgets.MakeText(
                "Hdr_" + Mathf.Abs(Mathf.RoundToInt(y)), parent, title, 16, ForestUiWidgets.InkDark,
                TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(4f, y), new Vector2(600f, 28f), outline: false);
        }

        static Image MakeSectionBox(Transform parent, string name, float y, float h)
        {
            return ForestUiWidgets.MakeSlicedImage(
                name, parent, ForestComicUiSkin.SubSlot, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(616f, h), false);
        }

        static void MakeRow2Button(Transform parent, int col, float y, Sprite skin, string label, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            float x = 10f + col * 302f;
            MakeCustomButton(parent, "Btn2_" + col + "_" + Mathf.Abs(Mathf.RoundToInt(y)), skin, label, fontSize, x, y, 294f, 44f, onClick);
        }

        static void MakeRow3Button(Transform parent, int col, float y, Sprite skin, string label, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            float x = 10f + col * 201.5f;
            MakeCustomButton(parent, "Btn3_" + col + "_" + Mathf.Abs(Mathf.RoundToInt(y)), skin, label, fontSize, x, y, 193f, 44f, onClick);
        }

        static void MakeRow4Button(Transform parent, int col, float y, Sprite skin, string label, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            float x = 10f + col * 151f;
            MakeCustomButton(parent, "Btn4_" + col + "_" + Mathf.Abs(Mathf.RoundToInt(y)), skin, label, fontSize, x, y, 143f, 44f, onClick);
        }

        static void MakeCustomButton(Transform parent, string name, Sprite skin, string label, int fontSize,
            float leftX, float topY, float w, float h, UnityEngine.Events.UnityAction onClick)
        {
            ForestUiWidgets.MakeJellyButton(
                name, parent, skin, label, fontSize,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(leftX, topY), new Vector2(w, h),
                onClick, out _);
        }

        // =====================================================================
        // GM 操作逻辑（每条指令首行强制 if (!IsGmAllowed) return 四层封锁第 2 层）
        // =====================================================================
        public void SetAmountMultiplier(int amount)
        {
            if (!IsGmAllowed || amount <= 0) return;
            _selectedAmount = amount;
            RefreshAmountButtons();
            RefreshMaterialGrid();
            SetFeedback("已切换单次发放数量档位: +" + _selectedAmount);
        }

        public void SelectCategoryTab(int tabIndex)
        {
            if (!IsGmAllowed) return;
            _activeTab = Mathf.Clamp(tabIndex, 0, CategoryItems.Length - 1);
            RefreshCategoryTabs();
            RefreshMaterialGrid();
        }

        public void GrantMaterial(SurvRes res)
        {
            if (!IsGmAllowed) return;
            GrantMaterial(res, _selectedAmount);
        }

        public void GrantMaterial(SurvRes res, int amount)
        {
            if (!IsGmAllowed || _sim == null || amount <= 0) return;
            int before = _sim.Get(res);
            _sim.Add(res, amount, notifyToast: true);
            int after = _sim.Get(res);
            int gained = after - before;

            string rName = ForestSurvivalSim.ResName(res);
            if (gained < amount && ForestSurvivalSim.IsWarehouseCapped(res))
                SetFeedback($"[{rName}] 已达仓库上限({_sim.StorageCap})，可先扩容仓库！");
            else
                SetFeedback($"已发放: {rName} +{gained} (当前拥有: {after})");
            RefreshAll();
        }

        public void AddPlayerXp(int xp)
        {
            if (!IsGmAllowed || _sim == null || xp <= 0) return;
            _sim.GmAddPlayerXp(xp);
            SyncWorldRevealedNodes();
            SetFeedback($"已增加主角星级经验 +{xp} (当前 ★Lv.{_sim.CampLevel})");
            RefreshAll();
        }

        public void JumpToPlayerLevel(int targetLv)
        {
            if (!IsGmAllowed || _sim == null) return;
            int clamped = Mathf.Clamp(targetLv, 1, ForestSurvivalSim.MaxCampLevel);
            ForestMap map = (_world != null && _world.View != null) ? _world.View.Map : null;
            _sim.GmSetPlayerLevel(clamped, map);
            RefreshAllWorldNodes();
            SetFeedback($"已将主角星级设为 ★Lv.{_sim.CampLevel}，对应建筑地基已同步刷新");
            RefreshAll();
        }

        public void CompleteCurrentQuest()
        {
            if (!IsGmAllowed || _sim == null) return;
            string msg = _sim.GmCompleteCurrentQuest();
            SetFeedback(msg);
            RefreshAll();
        }

        public void UnlockAllCampBuildings()
        {
            if (!IsGmAllowed || _sim == null) return;
            ForestMap map = (_world != null && _world.View != null) ? _world.View.Map : null;
            int cnt = _sim.GmUnlockAllCampBuildings(map);
            if (_world != null && _world.View != null)
            {
                _world.View.RefreshEdges(instant: true);
                _world.View.DecorateCleared();
            }
            RefreshAllWorldNodes();
            SetFeedback($"已解锁并激活全部营地建筑（本次新增激活 {cnt} 座）");
            RefreshAll();
        }

        public void StepBattleStage(int delta)
        {
            if (!IsGmAllowed || _sim == null) return;
            SetBattleStage(_sim.CurrentBattleStage + delta);
        }

        public void SetBattleStage(int stage1Based)
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.GmSetBattleStage(stage1Based);
            BattleStageSpec sp = _sim.GetBattleStageSpec(_sim.CurrentBattleStage);
            SetFeedback($"已切换挑战关卡至: {sp.title} (推荐战力 {sp.recommendedPower})");
            RefreshAll();
        }

        void AddAllHeroLevels(int addLv)
        {
            if (!IsGmAllowed || _sim == null || addLv <= 0) return;
            _sim.GmAddHeroLevels(null, addLv);
            SetFeedback($"全部已解锁骨干英雄等级 +{addLv}");
            RefreshAll();
        }

        void UnlockAllHeroes()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.GmUnlockAllHeroes();
            SetFeedback($"已解锁全部 {_sim.Heroes.Count} 名骨干英雄并同步驻营小队");
            RefreshAll();
        }

        public void UnlockAllHeroesAndFormations()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.GmUnlockAllHeroesAndFormations();
            SetFeedback($"已解锁全{_sim.Heroes.Count}名英雄(3★觉醒)、6大阵型图谱与全徽章！");
            RefreshAll();
        }

        public void GrantHeroExp20k()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.Add(SurvRes.HeroExp, 20000, notifyToast: true);
            SetFeedback($"已发放【英雄经验】+20000 (当前: {_sim.Get(SurvRes.HeroExp)})");
            RefreshAll();
        }

        public void GrantAllHeroShards30()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.GmAddAllHeroShards(30);
            SetFeedback($"全部 {_sim.Heroes.Count} 名英雄专属碎片已各 +30");
            RefreshAll();
        }

        public void GrantUniversalShards20()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.Add(SurvRes.ShardUnivEpic, 20, notifyToast: true);
            _sim.Add(SurvRes.ShardUnivLeg, 20, notifyToast: true);
            SetFeedback($"史诗万能碎片+20 ({_sim.Get(SurvRes.ShardUnivEpic)}) · 传说万能碎片+20 ({_sim.Get(SurvRes.ShardUnivLeg)})");
            RefreshAll();
        }

        public void GrantAllBadgesAndChoiceBoxes()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.GmGrantAllBadgesAndBoxes();
            SetFeedback("已发放全 6 类战术徽章各+2 · 自选箱+5 · 加速沙漏+5");
            RefreshAll();
        }

        public void UnlockTruckAndAllCity()
        {
            if (!IsGmAllowed || _sim == null) return;
            ForestMap map = (_world != null && _world.View != null) ? _world.View.Map : null;
            string msg = _sim.GmUnlockTruckAndAllCityZones(map);
            RefreshAllWorldNodes();
            SetFeedback(msg);
            RefreshAll();
        }

        public void UpgradeAllTruckSlots(int addLv)
        {
            if (!IsGmAllowed || _sim == null) return;
            string msg = _sim.GmUpgradeAllTruckSlots(addLv);
            RefreshAllWorldNodes();
            SetFeedback(msg);
            RefreshAll();
        }

        public void UpgradeAllLeaderGear(int addTier)
        {
            if (!IsGmAllowed || _sim == null) return;
            string msg = _sim.GmUpgradeAllLeaderGear(addTier);
            SetFeedback(msg);
            RefreshAll();
        }

        void GrantTruckModPack()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.Add(SurvRes.MutantChip, 50, notifyToast: true);
            _sim.Add(SurvRes.Parts, 30, notifyToast: true);
            _sim.Add(SurvRes.Scrap, 60, notifyToast: true);
            SetFeedback($"已发放变异芯片+50 · 精密零件+30 · 废铁+60");
            RefreshAll();
        }

        public void GrantCityFuel(int delta)
        {
            if (!IsGmAllowed || _sim == null) return;
            SetFeedback("已补给：" + _sim.GmGrantFuelAndBait(delta, 0));
            RefreshAll();
        }

        public void GrantFishBait(int delta)
        {
            if (!IsGmAllowed || _sim == null) return;
            SetFeedback("已补给：" + _sim.GmGrantFuelAndBait(0, delta));
            RefreshAll();
        }

        void OpenGarageFromGm()
        {
            if (!IsGmAllowed || _hud == null) return;
            ClosePanel();
            _hud.OpenWarGarageModal(0);
        }

        void OpenCityFromGm()
        {
            if (!IsGmAllowed || _hud == null) return;
            ClosePanel();
            _hud.OpenCityDistrictSelector();
        }

        public void AddPatrol2Hours()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.PatrolAccumSec = Mathf.Min(43200f, _sim.PatrolAccumSec + 7200f);
            _sim.GetPatrolPendingRewards(out int hExp, out int cns, out int bks, out int mins);
            SetFeedback($"哨卡巡逻已 +2h (累积 {mins} 分钟 · 英雄经验+{hExp} · 铜币+{cns} · 书+{bks})");
            RefreshAll();
        }

        public void SimulateOfflineHours(float hours)
        {
            if (!IsGmAllowed || _sim == null) return;
            OfflineProgressSummary sum = _sim.GmSimulateOfflineHours(hours);
            RefreshAllWorldNodes();
            SetFeedback($"已推进离线 {hours:0.#}h：巡逻币+{sum.patrolCoinsPreview} · 经验+{sum.patrolExpPreview} · 待敲锤+{sum.buildingsReadyCount} · 油+{sum.fuelRegened}");
            RefreshAll();
        }

        void OpenOfflineModalFromGm()
        {
            if (!IsGmAllowed || _hud == null || _sim == null) return;
            if (!_sim.HasPendingOfflineModal)
                _sim.GmSimulateOfflineHours(2f);
            ClosePanel();
            _hud.OpenOfflineSummaryModal();
        }

        public void ResetDailyLimits()
        {
            if (!IsGmAllowed || _sim == null) return;
            SetFeedback(_sim.GmResetDailyLimitsAndAds());
            RefreshAll();
        }

        public void GmSaveNowAndPush()
        {
            if (!IsGmAllowed) return;
            if (_saveMgr == null || !_saveMgr.IsEnabled)
            {
                SetFeedback("当前为预设测试场景，存档读写已隔离禁用");
                return;
            }
            _saveMgr.SaveNow(immediateCloudFlush: true, reason: "gm-manual");
            SetFeedback($"已立即落盘并触发云同步 ({MoriCloudSync.GetStatusSummary()})");
            RefreshAll();
        }

        public void GmClearLocalForPullTest()
        {
            if (!IsGmAllowed) return;
            if (_saveMgr == null)
            {
                SetFeedback("未绑定存档管理器");
                return;
            }
            _saveMgr.ClearLocalCacheOnlyForPullTest();
            SetFeedback("已清空本地双槽（保留云端）！重启游戏即可验证自动拉云恢复");
            RefreshAll();
        }

        async void RefreshRemoteGmAuth()
        {
            if (!IsGmAllowed) return;
            SetFeedback("正在刷新经分远程 GM 白名单状态...");
            bool ok = await MoriPublishBridge.RefreshRemoteGmAsync(force: true);
            if (this == null) return;
            SetFeedback(ok
                ? $"远程 GM 权限已刷新：{MoriPublishBridge.GmSourceSummary}"
                : $"刷新未成功（网络波动或离线），当前：{MoriPublishBridge.GmSourceSummary}");
            RefreshStatusBar();
        }

        void OpenDiagnosticFromGm()
        {
            if (!IsGmAllowed || _hud == null) return;
            ClosePanel();
            _hud.OpenAccountDiagnosticDialog();
        }

        /// <summary>打开标配二次防误触清档确认弹窗（绝不一键裸删）。</summary>
        public void RequestConfirmStandardWipe()
        {
            if (!IsGmAllowed) return;
            if (!MoriPublishBridge.HasGmPermission("wipe"))
            {
                SetFeedback("当前 GM 角色缺少 wipe 清档权限");
                return;
            }
            if (_wipeConfirmRootGo == null) return;
            _wipeConfirmRootGo.transform.SetAsLastSibling();
            _wipeConfirmRootGo.SetActive(true);
        }

        public void CloseWipeConfirmModal()
        {
            if (_wipeConfirmRootGo != null)
                _wipeConfirmRootGo.SetActive(false);
        }

        async void OnConfirmStandardWipeClicked()
        {
            if (!IsGmAllowed || _wipeInFlight) return;
            _wipeInFlight = true;
            if (_wipeConfirmOkBtn != null) _wipeConfirmOkBtn.interactable = false;
            if (_wipeConfirmOkLbl != null) _wipeConfirmOkLbl.text = "清档同步中...";

            try
            {
                GmWipeResult res = await ExecuteStandardWipeAsync();
                if (this == null) return;
                CloseWipeConfirmModal();
                ClosePanel();
                string toast = res != null && !string.IsNullOrEmpty(res.Message)
                    ? res.Message
                    : "已完成彻底清档，已重置为全新新手号！";
                if (MoriCloudSync.CurrentWipeEpoch > 0)
                    toast += $"（代际#{MoriCloudSync.CurrentWipeEpoch}）";
                _hud?.ShowCenterToast(toast);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ForestGmConsole] standard wipe failed: " + ex);
                if (this != null)
                    SetFeedback("清档异常：" + ex.Message);
            }
            finally
            {
                _wipeInFlight = false;
                if (this != null)
                {
                    if (_wipeConfirmOkBtn != null) _wipeConfirmOkBtn.interactable = true;
                    if (_wipeConfirmOkLbl != null) _wipeConfirmOkLbl.text = "确认彻底清档";
                }
            }
        }

        public async System.Threading.Tasks.Task<GmWipeResult> ExecuteStandardWipeAsync()
        {
            if (!IsGmAllowed)
            {
                return new GmWipeResult
                {
                    Ok = false,
                    PermissionDenied = true,
                    Error = "GM_NOT_ALLOWED",
                    Message = "当前账号无 GM 权限",
                };
            }

            if (_saveMgr != null)
            {
                return await _saveMgr.ExecuteStandardGmWipeAsync(() =>
                {
                    if (_onGmResetFullSave != null) _onGmResetFullSave();
                    else RefreshAllWorldNodes();
                });
            }

            // 兜底：无 SaveManager 时直接经统一包清双槽并重载
            return await PublishSdk.Manage.ExecuteStandardWipeAsync(new GmWipeRequest
            {
                SavePrimaryKey = CloudConfig.SaveKey,
                SaveBackupKey = CloudConfig.SaveBackupKey,
                ExtraLocalKeys = new[] { CloudConfig.SyncMetaKey },
                Storage = PlayerPrefsPublishStorage.Default,
                ResetMemoryAndInitFresh = () => _sim?.ResetToFreshDefaults(),
                ReloadToFreshEntry = () =>
                {
                    if (_onGmResetFullSave != null) _onGmResetFullSave();
                    else RefreshAllWorldNodes();
                },
            });
        }

        /// <summary>兼容旧调用名：改走二次防误触确认弹窗而非直接静默删档。</summary>
        public void GmResetFullSave()
        {
            RequestConfirmStandardWipe();
        }

        void AddCoins(int delta)
        {
            if (!IsGmAllowed || _sim == null || delta <= 0) return;
            _sim.Coins += delta;
            SetFeedback($"已发放营地铜币 +{delta} (当前铜币: {_sim.Coins})");
            RefreshAll();
        }

        void InstantCompleteAll()
        {
            if (!IsGmAllowed || _sim == null) return;
            _sim.GmInstantCompleteAll();
            RefreshAllWorldNodes();
            SetFeedback("已秒完所有建造/升级工程、作坊生产队列与农牧成熟状态！");
            RefreshAll();
        }

        void FillAllResources20()
        {
            if (!IsGmAllowed || _sim == null) return;
            int resCnt = 0;
            foreach (SurvRes r in Enum.GetValues(typeof(SurvRes)))
            {
                _sim.Add(r, 20, notifyToast: false);
                resCnt++;
            }
            SetFeedback($"全 {resCnt} 种材料均已补充 +20 (基础仓上限: {_sim.StorageCap})");
            RefreshAll();
        }

        void OnQuickUpgradeWarehouse()
        {
            if (!IsGmAllowed || _sim == null) return;
            CampNode wh = _sim.Find("warehouse");
            if (wh == null) return;

            if (wh.state != NodeState.Active)
            {
                wh.state = NodeState.Active;
                wh.isUpgradingExisting = false;
                wh.level = Mathf.Max(2, wh.level);
            }
            else if (wh.level < Mathf.Max(wh.maxLevel, 5))
            {
                wh.level++;
            }
            else
            {
                SetFeedback($"物资仓库已达最高级 (储量上限: {_sim.StorageCap})");
                RefreshAll();
                return;
            }

            if (_world != null) _world.RefreshNodeVisual(wh);
            SetFeedback($"物资仓库已升至 Lv.{wh.level}，单品储量上限扩至 {_sim.StorageCap}");
            RefreshAll();
        }

        public void ClearFullMapTerritory()
        {
            if (!IsGmAllowed || _sim == null || _world == null || _world.View == null || _world.View.Map == null) return;
            ForestSliceView view = _world.View;
            view.Map.ClearRectInstant(3, 3, 28, 28);
            view.Map.RebuildMask();
            view.RefreshEdges(instant: true);
            view.DecorateCleared();
            _sim.SyncRevealedNodes(view.Map, silent: true);
            RefreshAllWorldNodes();
            SetFeedback("已一键拓荒全地图(3..28)，全部林间建筑地基已显露！");
            RefreshAll();
        }

        void SyncWorldRevealedNodes()
        {
            if (_sim == null || _world == null || _world.View == null || _world.View.Map == null) return;
            _sim.SyncRevealedNodes(_world.View.Map, silent: true);
            RefreshAllWorldNodes();
        }

        void RefreshAllWorldNodes()
        {
            if (_sim == null || _world == null) return;
            for (int i = 0; i < _sim.Nodes.Count; i++)
                _world.RefreshNodeVisual(_sim.Nodes[i]);
            _world.SyncCivilianVillagers();
        }

        void SetFeedback(string msg)
        {
            if (_feedbackTxt != null && !string.IsNullOrEmpty(msg))
                _feedbackTxt.text = msg;
        }

        public void RefreshAll()
        {
            if (_sim == null) return;
            RefreshStatusBar();
            RefreshAmountButtons();
            RefreshCategoryTabs();
            RefreshMaterialGrid();
        }

        void RefreshStatusBar()
        {
            if (_sim == null) return;
            if (_statusLine1Txt != null)
            {
                bool isMax = _sim.CampLevel >= ForestSurvivalSim.MaxCampLevel;
                string xpPart = isMax ? "MAX" : $"{_sim.CampXp}/{ForestSurvivalSim.GetXpNeed(_sim.CampLevel)}";
                _statusLine1Txt.text =
                    $"★Lv.{_sim.CampLevel}({xpPart}) · 币:{_sim.Coins} · 关:{_sim.CurrentBattleStage}/{ForestSurvivalSim.MaxBattleStages} · 主线:#{_sim.QuestIndex + 1} · 油:{_sim.DieselFuel} · 饵:{_sim.FishBait}";
            }
            if (_statusLine2Txt != null)
            {
                _statusLine2Txt.text =
                    $"{MoriPublishBridge.GmSourceSummary} · {AppVersionInfo.Display} · {MoriCloudSync.GetStatusSummary()}";
            }
            if (_whQuickBtnLbl != null)
            {
                CampNode wh = _sim.Find("warehouse");
                bool maxed = wh != null && wh.state == NodeState.Active && wh.level >= Mathf.Max(wh.maxLevel, 5);
                _whQuickBtnLbl.text = maxed ? $"仓满:{_sim.StorageCap}" : $"仓库扩容({_sim.StorageCap})";
            }
            if (_wipeMetaTxt != null)
            {
                string permTxt = MoriPublishBridge.HasGmPermission("wipe") ? "已授权 (wipe)" : "无权限";
                _wipeMetaTxt.text =
                    $"当前账号：{MoriPublishBridge.NeutralPlayerId}  |  清档权限：{permTxt}\n" +
                    $"云端状态：{MoriCloudSync.GetStatusSummary()}  |  当前清档代际：#{MoriCloudSync.CurrentWipeEpoch}\n" +
                    "执行说明：将先锁定防抖推云、清除本地双槽(主+备)、重建全新 Lv.1 初始档，并调用远端 POST /mori-api/save/wipe 递增代际墓碑，彻底防止多端旧档幽灵复活。";
            }
        }

        void RefreshAmountButtons()
        {
            for (int i = 0; i < AmountOptions.Length; i++)
            {
                bool sel = _selectedAmount == AmountOptions[i];
                if (_amtBtnImgs[i] != null)
                    _amtBtnImgs[i].sprite = sel ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey;
                if (_amtBtnLbls[i] != null)
                {
                    _amtBtnLbls[i].text = (sel ? "★+" : "+") + AmountOptions[i];
                    _amtBtnLbls[i].color = sel ? Color.white : new Color32(232, 226, 216, 255);
                }
            }
        }

        void RefreshCategoryTabs()
        {
            for (int i = 0; i < 4; i++)
            {
                bool sel = i == _activeTab;
                if (_tabBtnImgs[i] != null)
                    _tabBtnImgs[i].sprite = sel ? ForestComicUiSkin.BtnOrange : ForestComicUiSkin.SubSlot;
                if (_tabBtnLbls[i] != null)
                {
                    _tabBtnLbls[i].color = sel ? Color.white : ForestUiWidgets.InkDark;
                    ForestUiWidgets.SetComicOutline(_tabBtnLbls[i], sel);
                }
            }
        }

        void RefreshMaterialGrid()
        {
            if (_sim == null) return;
            SurvRes[] items = CategoryItems[Mathf.Clamp(_activeTab, 0, CategoryItems.Length - 1)];
            int cap = _sim.StorageCap;

            for (int i = 0; i < _cells.Length; i++)
            {
                MaterialCellUi c = _cells[i];
                if (c == null || c.root == null) continue;

                if (i >= items.Length)
                {
                    c.root.SetActive(false);
                    continue;
                }

                SurvRes r = items[i];
                c.boundRes = r;
                c.root.SetActive(true);
                c.icon.sprite = ForestComicUiSkin.ResIcon(r);
                c.nameTxt.text = ForestSurvivalSim.ResName(r);

                int own = _sim.Get(r);
                bool cappedType = ForestSurvivalSim.IsWarehouseCapped(r);
                bool atCap = cappedType && own >= cap;

                c.countTxt.text = cappedType ? $"拥有: {own}/{cap}" : $"拥有: {own}";
                c.countTxt.color = atCap
                    ? ForestUiWidgets.AlertRed
                    : (own > 0 ? new Color32(36, 128, 46, 255) : ForestUiWidgets.InkMuted);
                c.bg.sprite = own > 0 ? ForestComicUiSkin.ParchmentPanel : ForestComicUiSkin.SubSlot;
                c.addBadgeTxt.text = "+" + _selectedAmount;
            }
        }
    }
}
