using System.Collections.Generic;
using Gp.PublishSdk;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    public sealed partial class ForestSurvivalHud
    {
        GameObject _audioSettingsModal;
        Button _asBgmToggleBtn, _asSfxToggleBtn, _asHapticToggleBtn, _asCopyIdBtn, _asVersionBtn;
        TextMeshProUGUI _asBgmToggleLbl, _asSfxToggleLbl, _asHapticToggleLbl;
        TextMeshProUGUI _asPlayerIdTxt, _asVersionFooterTxt;
        Image _asBgmFill, _asSfxFill;
        TextMeshProUGUI _asBgmPctTxt, _asSfxPctTxt;

        readonly FiveTapTrigger _versionFiveTap = new FiveTapTrigger(5, 3f);
        PublishDiagnosticDialog _activeDiagnosticDialog;

        readonly List<Image> _audioSpeakerBadges = new List<Image>(6);
        readonly List<TextMeshProUGUI> _audioSpeakerSubTxts = new List<TextMeshProUGUI>(6);
        static Sprite _spSpeakerOn;
        static Sprite _spSpeakerOff;

        static Sprite GetSpeakerSprite(bool muted)
        {
            if (_spSpeakerOn == null) _spSpeakerOn = BuildSpeakerIconSprite(muted: false);
            if (_spSpeakerOff == null) _spSpeakerOff = BuildSpeakerIconSprite(muted: true);
            return muted ? _spSpeakerOff : _spSpeakerOn;
        }

        static Sprite BuildSpeakerIconSprite(bool muted)
        {
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            Color32 ink = new Color32(28, 36, 56, 255);
            Color32 fill = new Color32(246, 249, 255, 255);
            Color32 waveCol = new Color32(84, 214, 255, 255);
            Color32 redX = new Color32(242, 74, 82, 255);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float fx = x + 0.5f;
                    float fy = y + 0.5f;
                    float dy = Mathf.Abs(fy - 32f);

                    bool inBox = fx >= 10f && fx <= 20f && dy <= 8.5f;
                    bool inCone = fx >= 19f && fx <= 33f && dy <= (8.5f + (fx - 19f) * 0.78f);
                    bool inBoxOut = fx >= 7.5f && fx <= 21.5f && dy <= 11f;
                    bool inConeOut = fx >= 18f && fx <= 35.5f && dy <= (11f + (fx - 18f) * 0.78f);

                    Color32 c = new Color32(0, 0, 0, 0);
                    if (inBoxOut || inConeOut) c = ink;
                    if (inBox || inCone) c = fill;

                    if (!muted)
                    {
                        float dx = fx - 33f;
                        float r = Mathf.Sqrt(dx * dx + (fy - 32f) * (fy - 32f));
                        if (dx > 2f && dy < dx * 1.12f)
                        {
                            if (Mathf.Abs(r - 10.5f) <= 3.6f || Mathf.Abs(r - 19.0f) <= 3.6f)
                                c = ink;
                            if (Mathf.Abs(r - 10.5f) <= 1.9f || Mathf.Abs(r - 19.0f) <= 1.9f)
                                c = waveCol;
                        }
                    }
                    else
                    {
                        float cx = fx - 46f;
                        float cy = fy - 32f;
                        if (Mathf.Abs(cx) <= 10.5f && Mathf.Abs(cy) <= 10.5f)
                        {
                            float d1 = Mathf.Abs(cx - cy) * 0.7071f;
                            float d2 = Mathf.Abs(cx + cy) * 0.7071f;
                            if (d1 <= 3.6f || d2 <= 3.6f) c = ink;
                            if (d1 <= 2.2f || d2 <= 2.2f) c = redX;
                        }
                    }

                    px[y * S + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        RectTransform AttachCompactAudioButton(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool showSubLabel)
        {
            if (showSubLabel)
            {
                RectTransform rt = ForestUiWidgets.MakeRect("AudioEntryBtn", parent, anchor, anchor, pivot, pos, size);
                Image hitImg = rt.gameObject.AddComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0.002f);
                hitImg.raycastTarget = true;
                var btnF = rt.gameObject.AddComponent<Button>();
                btnF.targetGraphic = hitImg;
                btnF.onClick.AddListener(OpenAudioSettingsModal);
                ForestUiWidgets.AttachButtonFeedback(btnF, GameSfx.UiClick, true);

                Sprite gearSp = ForestComicUiSkin.GetUiArt("ww_hud_settings", GetSpeakerSprite(ForestAudioManager.IsMuted));
                Image spkF = ForestUiWidgets.MakeIcon("SpkIco", rt, gearSp, new Vector2(0f, 11f), new Vector2(58f, 58f));
                spkF.color = ForestAudioManager.IsMuted ? new Color32(182, 194, 214, 255) : Color.white;
                _audioSpeakerBadges.Add(spkF);

                Image lblPill = ForestUiWidgets.MakeSlicedImage("SpkLblPill", rt, ForestComicUiSkin.HudRightLabelPill, Color.white,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 0f), new Vector2(76f, 22f), false);
                TextMeshProUGUI subF = ForestUiWidgets.MakeText("SpkSub", lblPill.transform, ForestAudioManager.IsMuted ? "已静音" : "设置",
                    14, Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-8f, 0f), outline: false);
                subF.enableWordWrapping = false;
                _audioSpeakerSubTxts.Add(subF);
                return rt;
            }

            bool useDarkSocket = ForestComicUiSkin.BuffSocket != null && ForestComicUiSkin.BuffSocket != ForestComicUiSkin.DarkPill;
            Sprite bgSp = useDarkSocket ? ForestComicUiSkin.BuffSocket : ForestComicUiSkin.WwDockSlate;
            Image tile = ForestUiWidgets.MakeSlicedImage("AudioEntryBtn", parent, bgSp, new Color(1f, 1f, 1f, 0.96f),
                anchor, anchor, pivot, pos, size, true);
            if (useDarkSocket)
            {
                tile.type = Image.Type.Simple;
                tile.preserveAspect = true;
            }
            var btn = tile.gameObject.AddComponent<Button>();
            btn.targetGraphic = tile;
            btn.onClick.AddListener(OpenAudioSettingsModal);
            ForestUiWidgets.AttachButtonFeedback(btn, GameSfx.UiClick, true);

            float icoSize = Mathf.Min(size.x, size.y) * 0.62f;
            Image spk = ForestUiWidgets.MakeIcon("SpkIco", tile.transform, GetSpeakerSprite(ForestAudioManager.IsMuted),
                Vector2.zero, new Vector2(icoSize, icoSize));
            _audioSpeakerBadges.Add(spk);
            _audioSpeakerSubTxts.Add(null);
            return tile.rectTransform;
        }

        /// <summary>
        /// 工作室纯净合规设置弹窗：
        /// - 音乐/音效音量与开关、按键触感震动；
        /// - 中性「玩家 ID」展示 + 统一包 WxClipboard.Copy 一键复制（云存档后台默认自动静默同步，绝不暴露手动云同步按钮）；
        /// - 底部整行纯净动态版本号（AppVersionInfo.FormatFooter，绝不放任何 GM/Debug 按钮），静默绑定 FiveTapTrigger 3 秒 5 连点唤起统一包 PublishDiagnosticDialog（6 位一次性认领码）。
        /// </summary>
        void BuildAudioSettingsModal()
        {
            _audioSettingsModal = MakeModalMask("AudioSettingsModal", 0.34f, CloseAudioSettingsModal);

            Image shell = ForestUiWidgets.MakeSlicedImage("AsShell", _audioSettingsModal.transform, ForestComicUiSkin.AquaAirySheet, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(586f, 640f), true);
            ForestUiWidgets.MountShapedTopCap(shell.transform, widthExtra: 18f, capHeight: 128f, riseAboveTop: 49f, ribbonTag: "系统设置");

            // 居中顶栏
            RectTransform hdr = ForestUiWidgets.MakeRect("AsHeader", shell.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-28f, 56f));
            TextMeshProUGUI asTitle = ForestUiWidgets.MakeText("Title", hdr, "系统设置", 28, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-110f, 0f), outline: false);
            ForestUiWidgets.SetCrispButtonStyle(asTitle);

            Button closeBtn = ForestUiWidgets.MakeJellyButton("BtnClose", hdr, ForestComicUiSkin.BtnRed, "×", 28,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 20f), new Vector2(52f, 52f),
                CloseAudioSettingsModal, out _);
            var closeFb = closeBtn.GetComponent<ComicButtonFeedback>();
            if (closeFb != null) closeFb.clickSfx = GameSfx.UiBack;

            Image body = ForestUiWidgets.MakeSlicedImage("AsBody", shell.transform, ForestComicUiSkin.WwLightSheet, Color.white,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(-26f, -94f), false);

            // Row 1: 背景音乐
            BuildAudioVolumeRow(body.transform, "BgmRow", -20f, "背景音乐",
                out _asBgmToggleBtn, out _asBgmToggleLbl, out _asBgmFill, out _asBgmPctTxt,
                onToggle: () => { ForestAudioManager.BgmMuted = !ForestAudioManager.BgmMuted; },
                onStep: delta => { ForestAudioManager.BgmVolume = Mathf.Clamp01(Mathf.Round((ForestAudioManager.BgmVolume + delta) * 4f) / 4f); });

            // Row 2: 游戏音效
            BuildAudioVolumeRow(body.transform, "SfxRow", -108f, "游戏音效",
                out _asSfxToggleBtn, out _asSfxToggleLbl, out _asSfxFill, out _asSfxPctTxt,
                onToggle: () =>
                {
                    ForestAudioManager.SfxMuted = !ForestAudioManager.SfxMuted;
                    if (!ForestAudioManager.SfxMuted) ForestAudioManager.Play(GameSfx.CoinChime, 0.85f);
                },
                onStep: delta =>
                {
                    ForestAudioManager.SfxVolume = Mathf.Clamp01(Mathf.Round((ForestAudioManager.SfxVolume + delta) * 4f) / 4f);
                    ForestAudioManager.Play(GameSfx.CoinChime, 0.85f);
                });

            // Row 3: 按键震动
            Image hapRow = ForestUiWidgets.MakeSlicedImage("HapticRow", body.transform, ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(516f, 76f), false);
            ForestUiWidgets.MakeText("Lbl", hapRow.transform, "按键震动", 22, ForestComicUiSkin.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(114f, 40f), outline: false);
            ForestUiWidgets.MakeText("Sub", hapRow.transform, "轻触觉震动反馈", 16, ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(134f, 0f), new Vector2(246f, 36f), outline: false);
            _asHapticToggleBtn = ForestUiWidgets.MakeJellyButton("BtnHapToggle", hapRow.transform, ForestComicUiSkin.BtnGreen, "已开启", 18,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(104f, 46f),
                () =>
                {
                    ForestAudioManager.HapticMuted = !ForestAudioManager.HapticMuted;
                    if (!ForestAudioManager.HapticMuted) ComicButtonFeedback.TryWxLightHaptic();
                }, out _asHapticToggleLbl);

            // Row 4: 纯净玩家 ID 与一键复制（零云同步噪音，零研发术语）
            Image idRow = ForestUiWidgets.MakeSlicedImage("PlayerIdRow", body.transform, ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -284f), new Vector2(516f, 82f), false);
            ForestUiWidgets.MakeText("Lbl", idRow.transform, "玩家 ID", 22, ForestComicUiSkin.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(110f, 40f), outline: false);
            _asPlayerIdTxt = ForestUiWidgets.MakeText("IdVal", idRow.transform, "本地营地号", 18, ForestComicUiSkin.InkMuted, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, 0f), new Vector2(246f, 38f), outline: false);
            _asPlayerIdTxt.enableWordWrapping = false;
            _asCopyIdBtn = ForestUiWidgets.MakeJellyButton("BtnCopyId", idRow.transform, ForestComicUiSkin.BtnBlue, "复制 ID", 18,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(112f, 48f),
                OnTapCopyPlayerId, out _);

            // 底部确认按钮
            ForestUiWidgets.MakeJellyButton("BtnDone", body.transform, ForestComicUiSkin.BtnBlue, "完 成", 24,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(240f, 58f),
                CloseAudioSettingsModal, out _);

            // 底部整行纯净动态版本号（静默绑定 3 秒 5 连点唤起中性「账号诊断信息 + 6 位一次性认领码」弹窗）
            RectTransform verRt = ForestUiWidgets.MakeRect("BtnVersionFooter", body.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(516f, 44f));
            Image verHit = verRt.gameObject.AddComponent<Image>();
            verHit.color = new Color(1f, 1f, 1f, 0.002f);
            verHit.raycastTarget = true;
            _asVersionBtn = verRt.gameObject.AddComponent<Button>();
            _asVersionBtn.targetGraphic = verHit;
            _asVersionBtn.transition = Selectable.Transition.None;
            _asVersionBtn.onClick.AddListener(OnTapVersionFooter);

            _asVersionFooterTxt = ForestUiWidgets.MakeText("VerTxt", verRt,
                AppVersionInfo.FormatFooter("末日囤货狂", MoriPublishBridge.PlayerCode), 16, ForestComicUiSkin.InkMuted,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: false);
            _asVersionFooterTxt.enableWordWrapping = false;

            ForestAudioManager.OnSettingsChanged -= RefreshAudioSettingsUi;
            ForestAudioManager.OnSettingsChanged += RefreshAudioSettingsUi;
            MoriCloudSync.OnStatusChanged -= RefreshAudioSettingsUi;
            MoriCloudSync.OnStatusChanged += RefreshAudioSettingsUi;
            MoriPublishBridge.IdentityChanged -= RefreshAudioSettingsUi;
            MoriPublishBridge.IdentityChanged += RefreshAudioSettingsUi;

            _audioSettingsModal.SetActive(false);
            RefreshAudioSettingsUi();
        }

        void OnTapCopyPlayerId()
        {
            string id = MoriPublishBridge.NeutralPlayerId;
            if (string.IsNullOrEmpty(id))
            {
                SpawnScreenCenterBanner("账号初始化中，请稍后再试");
                return;
            }
            WxClipboard.Copy(
                id,
                onDone: () => SpawnScreenCenterBanner("已复制玩家 ID：" + id),
                onFail: () => SpawnScreenCenterBanner("复制失败，请稍后重试"));
        }

        public void OnTapVersionFooter()
        {
            if (_versionFiveTap.RecordTap())
            {
                OpenAccountDiagnosticDialog();
            }
        }

        public void OpenAccountDiagnosticDialog()
        {
            MoriPublishBridge.EnsureInitialized();
            if (_activeDiagnosticDialog != null)
            {
                _activeDiagnosticDialog.Close();
                _activeDiagnosticDialog = null;
            }

            string oid = MoriBackend.OpenId;
            string oidMask = string.IsNullOrEmpty(oid)
                ? "未就绪"
                : (oid.Length <= 10 ? oid : oid.Substring(0, 4) + "…" + oid.Substring(oid.Length - 4));
            string unid = !string.IsNullOrEmpty(MoriBackend.UnionId) ? MoriBackend.UnionId : (PublishSdk.Manage?.UnionId ?? "");
            string unionState = !string.IsNullOrEmpty(unid)
                ? (unid.Length <= 10 ? unid : unid.Substring(0, 4) + "…" + unid.Substring(unid.Length - 4))
                : (WxBridge.IsMiniGame && MoriBackend.LiveLoginAttempted ? "未返回（核对开放平台）" : "待刷新");
            string extra = $"OpenID：{oidMask}   |   UnionID：{unionState}\n通道状态：{MoriPublishBridge.GmSourceSummary}";

            _activeDiagnosticDialog = PublishDiagnosticDialog.Show(new PublishDiagnosticOptions
            {
                GameName = "末日囤货狂",
                PlayerId = MoriPublishBridge.NeutralPlayerId,
                CloudSyncStatus = MoriCloudSync.GetStatusSummary(),
                ExtraInfo = extra,
                Font = WxBridge.GetUiFont(),
                ParentRoot = null,
                FallbackCanvasSortingOrder = 9995,
                OnToast = msg => SpawnScreenCenterBanner(msg),
                RequestClaimCodeAsync = () => PublishSdk.Manage.RequestClaimCodeAsync(),
                OnClosed = () =>
                {
                    _activeDiagnosticDialog = null;
                    _ = MoriPublishBridge.RefreshRemoteGmAsync(force: true);
                    RefreshAudioSettingsUi();
                },
            });
        }

        void BuildAudioVolumeRow(
            Transform parent, string name, float topY, string label,
            out Button toggleBtn, out TextMeshProUGUI toggleLbl, out Image barFill, out TextMeshProUGUI pctTxt,
            System.Action onToggle, System.Action<float> onStep)
        {
            Image row = ForestUiWidgets.MakeSlicedImage(name, parent, ForestComicUiSkin.WwSubPanel, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, topY), new Vector2(516f, 78f), false);

            ForestUiWidgets.MakeText("Lbl", row.transform, label, 22, ForestComicUiSkin.InkDark, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(110f, 40f), outline: false);

            ForestUiWidgets.MakeJellyButton("BtnMinus", row.transform, ForestComicUiSkin.BtnBlue, "-", 26,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, 0f), new Vector2(46f, 44f),
                () => onStep(-0.25f), out _);

            Image volTrack = ForestUiWidgets.MakeRoundedProgressBar("VolBar", row.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(186f, 0f), new Vector2(148f, 30f),
                ForestComicUiSkin.AccentGreen, out barFill);

            pctTxt = ForestUiWidgets.MakeText("Pct", volTrack.transform, "75%", 16, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, outline: true);

            ForestUiWidgets.MakeJellyButton("BtnPlus", row.transform, ForestComicUiSkin.BtnBlue, "+", 26,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(342f, 0f), new Vector2(46f, 44f),
                () => onStep(0.25f), out _);

            toggleBtn = ForestUiWidgets.MakeJellyButton("BtnToggle", row.transform, ForestComicUiSkin.BtnGreen, "开启", 18,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(104f, 46f),
                () => onToggle?.Invoke(), out toggleLbl);
        }

        public void OpenAudioSettingsModal()
        {
            if (_audioSettingsModal == null) return;
            _versionFiveTap.Reset();
            RefreshAudioSettingsUi();
            _audioSettingsModal.transform.SetAsLastSibling();
            _audioSettingsModal.SetActive(true);
            ComicModalAnimator.PlayPopIn(_audioSettingsModal);
        }

        void CloseAudioSettingsModal()
        {
            _versionFiveTap.Reset();
            if (_activeDiagnosticDialog != null)
            {
                _activeDiagnosticDialog.Close();
                _activeDiagnosticDialog = null;
            }
            if (_audioSettingsModal != null)
                _audioSettingsModal.SetActive(false);
        }

        void RefreshAudioSettingsUi()
        {
            bool bgmOn = !ForestAudioManager.BgmMuted && ForestAudioManager.BgmVolume > 0.01f;
            bool sfxOn = !ForestAudioManager.SfxMuted && ForestAudioManager.SfxVolume > 0.01f;
            bool hapOn = !ForestAudioManager.HapticMuted;
            bool allMuted = !bgmOn && !sfxOn;

            if (_asBgmToggleBtn != null) _asBgmToggleBtn.image.sprite = bgmOn ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey;
            if (_asBgmToggleLbl != null) _asBgmToggleLbl.text = bgmOn ? "开启" : "静音";
            if (_asBgmFill != null)
            {
                _asBgmFill.fillAmount = bgmOn ? ForestAudioManager.BgmVolume : 0f;
                _asBgmFill.color = bgmOn ? (Color)ForestComicUiSkin.AccentGreen : new Color32(130, 142, 165, 255);
            }
            if (_asBgmPctTxt != null) _asBgmPctTxt.text = bgmOn ? $"{Mathf.RoundToInt(ForestAudioManager.BgmVolume * 100f)}%" : "静音";

            if (_asSfxToggleBtn != null) _asSfxToggleBtn.image.sprite = sfxOn ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey;
            if (_asSfxToggleLbl != null) _asSfxToggleLbl.text = sfxOn ? "开启" : "静音";
            if (_asSfxFill != null)
            {
                _asSfxFill.fillAmount = sfxOn ? ForestAudioManager.SfxVolume : 0f;
                _asSfxFill.color = sfxOn ? (Color)new Color32(72, 184, 255, 255) : new Color32(130, 142, 165, 255);
            }
            if (_asSfxPctTxt != null) _asSfxPctTxt.text = sfxOn ? $"{Mathf.RoundToInt(ForestAudioManager.SfxVolume * 100f)}%" : "静音";

            if (_asHapticToggleBtn != null) _asHapticToggleBtn.image.sprite = hapOn ? ForestComicUiSkin.BtnGreen : ForestComicUiSkin.BtnGrey;
            if (_asHapticToggleLbl != null) _asHapticToggleLbl.text = hapOn ? "已开启" : "已关闭";

            if (_asPlayerIdTxt != null)
                _asPlayerIdTxt.text = MoriPublishBridge.NeutralPlayerId;
            if (_asVersionFooterTxt != null)
                _asVersionFooterTxt.text = AppVersionInfo.FormatFooter("末日囤货狂", MoriPublishBridge.PlayerCode);

            Sprite speakerSp = GetSpeakerSprite(allMuted);
            Sprite gearSp = ForestComicUiSkin.GetUiArt("ww_hud_settings", null);
            for (int i = 0; i < _audioSpeakerBadges.Count; i++)
            {
                bool isMainSettingsIcon = i < _audioSpeakerSubTxts.Count && _audioSpeakerSubTxts[i] != null && gearSp != null;
                if (_audioSpeakerBadges[i] != null)
                {
                    _audioSpeakerBadges[i].sprite = isMainSettingsIcon ? gearSp : speakerSp;
                    _audioSpeakerBadges[i].color = isMainSettingsIcon && allMuted ? new Color32(182, 194, 214, 255) : Color.white;
                }
                if (i < _audioSpeakerSubTxts.Count && _audioSpeakerSubTxts[i] != null)
                    _audioSpeakerSubTxts[i].text = allMuted ? "已静音" : "设置";
            }
        }

        void OnDestroy()
        {
            ForestAudioManager.OnSettingsChanged -= RefreshAudioSettingsUi;
            MoriCloudSync.OnStatusChanged -= RefreshAudioSettingsUi;
            MoriPublishBridge.IdentityChanged -= RefreshAudioSettingsUi;
            DisposeGarage3DTruckRig();
        }
    }
}
