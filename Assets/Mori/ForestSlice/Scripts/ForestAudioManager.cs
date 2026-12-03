using System;
using UnityEngine;

namespace Mori.ForestSlice
{
    public enum GameBgm
    {
        None = 0,
        CampDay = 1,
        CampFishing = 2,
        TacticalBattle = 3,
        BossCrisis = 4,
        CityScavenge = 5,
    }

    public enum GameAmbience
    {
        None = 0,
        ForestCamp = 1,
        RiverBrook = 2,
        TruckEngine = 3,
    }

    public enum GameSfx
    {
        // --- 已有 10 条基础短音效（保留索引完全兼容预制体序列化的 enum 值） ---
        UiClick = 0,
        UiBack = 1,
        UiDrawer = 2,
        ChopHit = 3,
        TreeFall = 4,
        PickupPop = 5,
        CoinChime = 6,
        UpgradeBurst = 7,
        CombatHit = 8,
        CombatCrit = 9,

        // --- UI 与系统扩展 ---
        UiTab = 10,
        UiError = 11,
        DialogBlip = 12,
        QuestClaim = 13,
        LevelUp = 14,

        // --- 营地建造、工坊、农牧与订单 ---
        BuildHammer = 15,
        BuildComplete = 16,
        WorkshopEnqueue = 17,
        WorkshopSpeedup = 18,
        FarmPlant = 19,
        FarmHarvest = 20,
        RanchFeed = 21,
        OrderDeliver = 22,

        // --- 河畔垂钓 ---
        FishCast = 23,
        FishBite = 24,
        FishReel = 25,
        FishCatch = 26,

        // --- 电台招募与英雄养成换装 ---
        RadioTune = 27,
        HeroReveal = 28,
        EquipWear = 29,
        HeroStarUp = 30,

        // --- 哨卡战术战斗与 9 英雄技能 ---
        BattleStart = 31,
        BossWarning = 32,
        AtkArrow = 33,
        AtkShotgun = 34,
        SkillShieldSlam = 35,
        SkillFire = 36,
        SkillFrost = 37,
        SkillElectric = 38,
        SkillHeal = 39,
        SkillGrapple = 40,
        ZombieDeath = 41,
        BattleVictory = 42,
        BattleDefeat = 43,

        // --- 丧尸城武装皮卡飙车搜刮 ---
        TruckNitro = 44,
        TruckRam = 45,
        BarrelExplode = 46,
        CityLootFly = 47,
        OverclockPop = 48,
        ExtractSuccess = 49,
    }

    /// <summary>
    /// 全场景多轨音频管理器（深度适配微信小游戏 WebGL & 团结编辑器）：
    /// - 双轨 BGM 平滑淡入淡出 + 重要捷报/大招自动闪避（Auto-Ducking）
    /// - 双轨环境底噪循环（松林/溪流/武装皮卡实时变速引擎）
    /// - 三通道短音效池（UI / 世界 / 战斗）+ 节流防爆音 + 连击音阶升调（Combo Pitch Ladder）
    /// - 微信首次触摸解锁 WebAudio + 来电中断/切后台自动暂停恢复 + 独立音乐/音效/震动开关持久化
    /// </summary>
    public sealed class ForestAudioManager : MonoBehaviour
    {
        const string PrefBgmMutedKey = "mori_bgm_muted_v2";
        const string PrefSfxMutedKey = "mori_sfx_muted_v2";
        const string PrefHapticMutedKey = "mori_haptic_muted_v2";
        const string PrefBgmVolKey = "mori_bgm_vol_v2";
        const string PrefSfxVolKey = "mori_sfx_vol_v2";
        const string LegacyMuteKey = "mori_sfx_muted_v1";

        static ForestAudioManager _inst;
        public static event Action OnSettingsChanged;

        static readonly string[] SfxKeys =
        {
            // 0..9 原有路径，保持零迁移破坏
            "Audio/sfx_ui_click",
            "Audio/sfx_ui_back",
            "Audio/sfx_ui_drawer",
            "Audio/sfx_chop_hit",
            "Audio/sfx_tree_fall",
            "Audio/sfx_pickup_pop",
            "Audio/sfx_coin_chime",
            "Audio/sfx_upgrade_burst",
            "Audio/sfx_combat_hit",
            "Audio/sfx_combat_crit",

            // 10..14 UI 与系统
            "Audio/Sfx/sfx_ui_tab",
            "Audio/Sfx/sfx_ui_error",
            "Audio/Sfx/sfx_dialog_blip",
            "Audio/Sfx/sfx_quest_claim",
            "Audio/Sfx/sfx_level_up",

            // 15..22 营地基建、工坊、农牧与订单
            "Audio/Sfx/sfx_build_hammer",
            "Audio/Sfx/sfx_build_complete",
            "Audio/Sfx/sfx_workshop_enqueue",
            "Audio/Sfx/sfx_workshop_speedup",
            "Audio/Sfx/sfx_farm_plant",
            "Audio/Sfx/sfx_farm_harvest",
            "Audio/Sfx/sfx_ranch_feed",
            "Audio/Sfx/sfx_order_deliver",

            // 23..26 河畔垂钓
            "Audio/Sfx/sfx_fish_cast",
            "Audio/Sfx/sfx_fish_bite",
            "Audio/Sfx/sfx_fish_reel",
            "Audio/Sfx/sfx_fish_catch",

            // 27..30 电台招募与英雄养成换装
            "Audio/Sfx/sfx_radio_tune",
            "Audio/Sfx/sfx_hero_reveal",
            "Audio/Sfx/sfx_equip_wear",
            "Audio/Sfx/sfx_hero_starup",

            // 31..43 哨卡战术战斗与 9 英雄技能
            "Audio/Sfx/sfx_battle_start",
            "Audio/Sfx/sfx_boss_warning",
            "Audio/Sfx/sfx_atk_arrow",
            "Audio/Sfx/sfx_atk_shotgun",
            "Audio/Sfx/sfx_skill_shield_slam",
            "Audio/Sfx/sfx_skill_fire",
            "Audio/Sfx/sfx_skill_frost",
            "Audio/Sfx/sfx_skill_electric",
            "Audio/Sfx/sfx_skill_heal",
            "Audio/Sfx/sfx_skill_grapple",
            "Audio/Sfx/sfx_zombie_death",
            "Audio/Sfx/sfx_battle_victory",
            "Audio/Sfx/sfx_battle_defeat",

            // 44..49 丧尸城武装皮卡飙车搜刮
            "Audio/Sfx/sfx_truck_nitro",
            "Audio/Sfx/sfx_truck_ram",
            "Audio/Sfx/sfx_barrel_explode",
            "Audio/Sfx/sfx_city_loot_fly",
            "Audio/Sfx/sfx_overclock_pop",
            "Audio/Sfx/sfx_extract_success",
        };

        static readonly string[] BgmKeys =
        {
            null,
            "Audio/Bgm/bgm_camp_day",
            "Audio/Bgm/bgm_camp_fishing",
            "Audio/Bgm/bgm_tactical_battle",
            "Audio/Bgm/bgm_boss_crisis",
            "Audio/Bgm/bgm_city_scavenge",
        };

        static readonly string[] AmbKeys =
        {
            null,
            "Audio/Ambience/amb_forest_camp",
            "Audio/Ambience/amb_river_brook",
            "Audio/Ambience/amb_truck_engine",
        };

        readonly AudioClip[] _sfxClips = new AudioClip[SfxKeys.Length];
        readonly float[] _lastPlayAt = new float[SfxKeys.Length];
        readonly int[] _comboSteps = new int[SfxKeys.Length];
        readonly float[] _comboLastAt = new float[SfxKeys.Length];
        readonly AudioClip[] _bgmClips = new AudioClip[BgmKeys.Length];
        readonly AudioClip[] _ambClips = new AudioClip[AmbKeys.Length];

        AudioSource _uiSource;
        AudioSource _worldSource;
        AudioSource _combatSource;

        AudioSource _bgmDeckA;
        AudioSource _bgmDeckB;
        bool _bgmUsingA = true;
        GameBgm _currentBgm = GameBgm.None;
        float _bgmCrossfade = 1f;
        float _bgmCrossfadeDur = 0.75f;

        // BGM Auto-Ducking
        float _duckCurrent = 1f;
        float _duckTarget = 1f;
        float _duckHoldTimer = 0f;
        float _duckRecoverRate = 1.6f;

        AudioSource _ambDeckA;
        AudioSource _ambDeckB;
        bool _ambUsingA = true;
        GameAmbience _currentAmb = GameAmbience.None;
        float _ambCrossfade = 1f;
        float _ambCrossfadeDur = 0.6f;
        float _ambModalScale = 1f;
        float _ambModalTarget = 1f;

        // 丧尸城皮卡动态引擎音高与响度
        float _truckSpeedTarget = 0f;
        float _truckSpeedCur = 0f;
        bool _truckNitro = false;

        bool _bgmMuted;
        bool _sfxMuted;
        bool _hapticMuted;
        float _bgmVolume = 0.58f;
        float _sfxVolume = 0.90f;

        bool _appInterrupted;
        bool _webAudioUnlocked;
#if UNITY_WEBGL && !UNITY_EDITOR
        bool _wxHooksRegistered;
#endif

        public static ForestAudioManager Instance
        {
            get
            {
                if (_inst != null) return _inst;
                var go = new GameObject("ForestAudioManager");
                if (Application.isPlaying) DontDestroyOnLoad(go);
                _inst = go.AddComponent<ForestAudioManager>();
                _inst.Initialize();
                return _inst;
            }
        }

        public static bool BgmMuted
        {
            get => Instance._bgmMuted;
            set
            {
                var mgr = Instance;
                if (mgr._bgmMuted == value) return;
                mgr._bgmMuted = value;
                PlayerPrefs.SetInt(PrefBgmMutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                mgr.ApplyMusicAndAmbienceVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool SfxMuted
        {
            get => Instance._sfxMuted;
            set
            {
                var mgr = Instance;
                if (mgr._sfxMuted == value) return;
                mgr._sfxMuted = value;
                PlayerPrefs.SetInt(PrefSfxMutedKey, value ? 1 : 0);
                PlayerPrefs.SetInt(LegacyMuteKey, value ? 1 : 0);
                PlayerPrefs.Save();
                mgr.ApplyMusicAndAmbienceVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool HapticMuted
        {
            get => Instance._hapticMuted;
            set
            {
                var mgr = Instance;
                if (mgr._hapticMuted == value) return;
                mgr._hapticMuted = value;
                PlayerPrefs.SetInt(PrefHapticMutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnSettingsChanged?.Invoke();
            }
        }

        public static float BgmVolume
        {
            get => Instance._bgmVolume;
            set
            {
                var mgr = Instance;
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(mgr._bgmVolume, clamped)) return;
                mgr._bgmVolume = clamped;
                if (clamped > 0.01f && mgr._bgmMuted)
                {
                    mgr._bgmMuted = false;
                    PlayerPrefs.SetInt(PrefBgmMutedKey, 0);
                }
                PlayerPrefs.SetFloat(PrefBgmVolKey, clamped);
                PlayerPrefs.Save();
                mgr.ApplyMusicAndAmbienceVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get => Instance._sfxVolume;
            set
            {
                var mgr = Instance;
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(mgr._sfxVolume, clamped)) return;
                mgr._sfxVolume = clamped;
                if (clamped > 0.01f && mgr._sfxMuted)
                {
                    mgr._sfxMuted = false;
                    PlayerPrefs.SetInt(PrefSfxMutedKey, 0);
                }
                PlayerPrefs.SetFloat(PrefSfxVolKey, clamped);
                PlayerPrefs.Save();
                mgr.ApplyMusicAndAmbienceVolumes();
                OnSettingsChanged?.Invoke();
            }
        }

        // 向后兼容旧 IsMuted 属性（总静音）
        public static bool IsMuted
        {
            get => Instance._bgmMuted && Instance._sfxMuted;
            set
            {
                BgmMuted = value;
                SfxMuted = value;
            }
        }

        public static GameBgm CurrentBgm => Instance._currentBgm;
        public static GameAmbience CurrentAmbience => Instance._currentAmb;

        void Initialize()
        {
            if (FindObjectOfType<AudioListener>() == null)
            {
                var cam = Camera.main;
                if (cam != null) cam.gameObject.AddComponent<AudioListener>();
                else gameObject.AddComponent<AudioListener>();
            }

            bool legacyMute = PlayerPrefs.GetInt(LegacyMuteKey, 0) == 1;
            _bgmMuted = PlayerPrefs.GetInt(PrefBgmMutedKey, legacyMute ? 1 : 0) == 1;
            _sfxMuted = PlayerPrefs.GetInt(PrefSfxMutedKey, legacyMute ? 1 : 0) == 1;
            _hapticMuted = PlayerPrefs.GetInt(PrefHapticMutedKey, 0) == 1;
            _bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefBgmVolKey, 0.58f));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolKey, 0.90f));

            _uiSource = CreateChannel("UiSfx", loop: false);
            _worldSource = CreateChannel("WorldSfx", loop: false);
            _combatSource = CreateChannel("CombatSfx", loop: false);

            _bgmDeckA = CreateChannel("BgmA", loop: true);
            _bgmDeckB = CreateChannel("BgmB", loop: true);
            _ambDeckA = CreateChannel("AmbA", loop: true);
            _ambDeckB = CreateChannel("AmbB", loop: true);

            for (int i = 0; i < SfxKeys.Length; i++)
                _sfxClips[i] = Resources.Load<AudioClip>(SfxKeys[i]);

            for (int i = 1; i < BgmKeys.Length; i++)
                _bgmClips[i] = Resources.Load<AudioClip>(BgmKeys[i]);

            for (int i = 1; i < AmbKeys.Length; i++)
                _ambClips[i] = Resources.Load<AudioClip>(AmbKeys[i]);

            _webAudioUnlocked = Application.isEditor;
            RegisterWeChatLifecycleHooks();
            ApplyMusicAndAmbienceVolumes();
        }

        AudioSource CreateChannel(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        void RegisterWeChatLifecycleHooks()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_wxHooksRegistered) return;
            _wxHooksRegistered = true;
            try
            {
                WeChatWASM.WX.OnAudioInterruptionBegin(_ => HandleAudioInterruption(true));
                WeChatWASM.WX.OnAudioInterruptionEnd(_ => HandleAudioInterruption(false));
                WeChatWASM.WX.OnHide(_ => HandleAudioInterruption(true));
                WeChatWASM.WX.OnShow(_ => HandleAudioInterruption(false));
            }
            catch { }
#endif
        }

        void OnApplicationPause(bool paused)
        {
            HandleAudioInterruption(paused);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!Application.isEditor)
                HandleAudioInterruption(!hasFocus);
        }

        void HandleAudioInterruption(bool interrupted)
        {
            _appInterrupted = interrupted;
            if (interrupted)
            {
                PauseDeck(_bgmDeckA);
                PauseDeck(_bgmDeckB);
                PauseDeck(_ambDeckA);
                PauseDeck(_ambDeckB);
            }
            else
            {
                ResumeActiveDecks();
            }
        }

        static void PauseDeck(AudioSource src)
        {
            if (src != null && src.isPlaying) src.Pause();
        }

        void ResumeActiveDecks()
        {
            if (_appInterrupted) return;
            AudioSource activeBgm = _bgmUsingA ? _bgmDeckA : _bgmDeckB;
            if (!_bgmMuted && _currentBgm != GameBgm.None && activeBgm != null && activeBgm.clip != null)
            {
                if (!activeBgm.isPlaying) activeBgm.Play();
            }
            AudioSource activeAmb = _ambUsingA ? _ambDeckA : _ambDeckB;
            if (!_sfxMuted && _currentAmb != GameAmbience.None && activeAmb != null && activeAmb.clip != null)
            {
                if (!activeAmb.isPlaying) activeAmb.Play();
            }
            ApplyMusicAndAmbienceVolumes();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            // WebGL / 微信浏览器首次触摸自动解锁 WebAudio，防止开场 BGM 静默
            if (!_webAudioUnlocked && (Input.GetMouseButtonDown(0) || Input.touchCount > 0))
            {
                _webAudioUnlocked = true;
                ResumeActiveDecks();
            }

            if (_bgmCrossfade < 1f)
            {
                _bgmCrossfade = Mathf.Clamp01(_bgmCrossfade + dt / Mathf.Max(0.05f, _bgmCrossfadeDur));
                if (_bgmCrossfade >= 1f)
                {
                    AudioSource oldBgm = _bgmUsingA ? _bgmDeckB : _bgmDeckA;
                    if (oldBgm != null && oldBgm.isPlaying) oldBgm.Stop();
                }
            }

            if (_ambCrossfade < 1f)
            {
                _ambCrossfade = Mathf.Clamp01(_ambCrossfade + dt / Mathf.Max(0.05f, _ambCrossfadeDur));
                if (_ambCrossfade >= 1f)
                {
                    AudioSource oldAmb = _ambUsingA ? _ambDeckB : _ambDeckA;
                    if (oldAmb != null && oldAmb.isPlaying) oldAmb.Stop();
                }
            }

            // BGM 自动闪避平滑回升
            if (_duckHoldTimer > 0f)
            {
                _duckHoldTimer -= dt;
                _duckCurrent = Mathf.MoveTowards(_duckCurrent, _duckTarget, dt * 8f);
            }
            else
            {
                _duckCurrent = Mathf.MoveTowards(_duckCurrent, 1f, dt * _duckRecoverRate);
            }

            _ambModalScale = Mathf.MoveTowards(_ambModalScale, _ambModalTarget, dt * 3.5f);

            // 皮卡引擎动态调变音高与轰鸣感
            if (_currentAmb == GameAmbience.TruckEngine)
            {
                float target = _truckNitro ? 1.25f : _truckSpeedTarget;
                _truckSpeedCur = Mathf.MoveTowards(_truckSpeedCur, target, dt * 3.2f);
                AudioSource activeAmb = _ambUsingA ? _ambDeckA : _ambDeckB;
                if (activeAmb != null)
                    activeAmb.pitch = Mathf.Lerp(0.86f, 1.46f, Mathf.Clamp01(_truckSpeedCur));
            }

            ApplyMusicAndAmbienceVolumes();
        }

        void ApplyMusicAndAmbienceVolumes()
        {
            float bgmMaster = (_bgmMuted || _appInterrupted) ? 0f : _bgmVolume * _duckCurrent;
            AudioSource curBgm = _bgmUsingA ? _bgmDeckA : _bgmDeckB;
            AudioSource prevBgm = _bgmUsingA ? _bgmDeckB : _bgmDeckA;
            if (curBgm != null) curBgm.volume = bgmMaster * _bgmCrossfade;
            if (prevBgm != null) prevBgm.volume = bgmMaster * (1f - _bgmCrossfade);

            float ambBase = _currentAmb == GameAmbience.TruckEngine
                ? Mathf.Lerp(0.18f, 0.44f, Mathf.Clamp01(_truckSpeedCur))
                : (_currentAmb == GameAmbience.RiverBrook ? 0.24f : 0.16f);
            float ambMaster = (_sfxMuted || _appInterrupted) ? 0f : _sfxVolume * ambBase * _ambModalScale;
            AudioSource curAmb = _ambUsingA ? _ambDeckA : _ambDeckB;
            AudioSource prevAmb = _ambUsingA ? _ambDeckB : _ambDeckA;
            if (curAmb != null) curAmb.volume = ambMaster * _ambCrossfade;
            if (prevAmb != null) prevAmb.volume = ambMaster * (1f - _ambCrossfade);

            if (_uiSource != null) _uiSource.volume = _sfxMuted ? 0f : 0.88f * _sfxVolume;
            if (_worldSource != null) _worldSource.volume = _sfxMuted ? 0f : 0.78f * _sfxVolume;
            if (_combatSource != null) _combatSource.volume = _sfxMuted ? 0f : 0.80f * _sfxVolume;
        }

        public static void Prewarm()
        {
            var _ = Instance;
        }

        public static void SetBgm(GameBgm bgm, float fadeSec = 0.75f)
        {
            var mgr = Instance;
            if (mgr._currentBgm == bgm)
            {
                AudioSource cur = mgr._bgmUsingA ? mgr._bgmDeckA : mgr._bgmDeckB;
                if (bgm != GameBgm.None && !mgr._bgmMuted && !mgr._appInterrupted && cur != null && cur.clip != null && !cur.isPlaying)
                    cur.Play();
                return;
            }

            mgr._currentBgm = bgm;
            mgr._bgmUsingA = !mgr._bgmUsingA;
            mgr._bgmCrossfadeDur = Mathf.Max(0.08f, fadeSec);
            mgr._bgmCrossfade = 0f;

            AudioSource next = mgr._bgmUsingA ? mgr._bgmDeckA : mgr._bgmDeckB;
            if (next != null)
            {
                AudioClip clip = (int)bgm > 0 && (int)bgm < mgr._bgmClips.Length ? mgr._bgmClips[(int)bgm] : null;
                next.clip = clip;
                next.pitch = 1f;
                next.volume = 0f;
                if (clip != null && !mgr._appInterrupted)
                    next.Play();
                else
                    next.Stop();
            }
            mgr.ApplyMusicAndAmbienceVolumes();
        }

        public static void SetAmbience(GameAmbience amb, float fadeSec = 0.6f)
        {
            var mgr = Instance;
            if (mgr._currentAmb == amb)
            {
                AudioSource cur = mgr._ambUsingA ? mgr._ambDeckA : mgr._ambDeckB;
                if (amb != GameAmbience.None && !mgr._sfxMuted && !mgr._appInterrupted && cur != null && cur.clip != null && !cur.isPlaying)
                    cur.Play();
                return;
            }

            mgr._currentAmb = amb;
            mgr._ambUsingA = !mgr._ambUsingA;
            mgr._ambCrossfadeDur = Mathf.Max(0.08f, fadeSec);
            mgr._ambCrossfade = 0f;

            AudioSource next = mgr._ambUsingA ? mgr._ambDeckA : mgr._ambDeckB;
            if (next != null)
            {
                AudioClip clip = (int)amb > 0 && (int)amb < mgr._ambClips.Length ? mgr._ambClips[(int)amb] : null;
                next.clip = clip;
                next.pitch = amb == GameAmbience.TruckEngine ? 0.88f : 1f;
                next.volume = 0f;
                if (clip != null && !mgr._appInterrupted)
                    next.Play();
                else
                    next.Stop();
            }
            mgr.ApplyMusicAndAmbienceVolumes();
        }

        public static void SetModalAmbienceDuck(bool modalOpen)
        {
            Instance._ambModalTarget = modalOpen ? 0.45f : 1f;
        }

        public static void SetTruckEngineState(float speed01, bool nitroOn)
        {
            var mgr = Instance;
            mgr._truckSpeedTarget = Mathf.Clamp01(speed01);
            mgr._truckNitro = nitroOn;
        }

        public static void TriggerBgmDuck(float duckRatio = 0.30f, float holdSec = 1.35f, float recoverSec = 0.70f)
        {
            var mgr = Instance;
            mgr._duckTarget = Mathf.Clamp(duckRatio, 0.1f, 1f);
            mgr._duckHoldTimer = Mathf.Max(mgr._duckHoldTimer, holdSec);
            mgr._duckRecoverRate = (1f - mgr._duckTarget) / Mathf.Max(0.15f, recoverSec);
        }

        public static void Play(GameSfx sfx, float volume = 1f, float pitchJitter = 0.04f, float minInterval = 0.045f)
        {
            float p = pitchJitter > 0.0001f ? 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter) : 1f;
            PlayInternal(sfx, volume, p, minInterval);
        }

        public static void PlayPitched(GameSfx sfx, float pitch, float volume = 1f, float minInterval = 0.045f)
        {
            PlayInternal(sfx, volume, Mathf.Clamp(pitch, 0.55f, 1.85f), minInterval);
        }

        public static void PlayCombo(GameSfx sfx, float volume = 0.85f, float pitchStep = 0.045f, int maxSteps = 7, float resetSec = 0.90f, float minInterval = 0.045f)
        {
            var mgr = Instance;
            int idx = (int)sfx;
            if (idx < 0 || idx >= mgr._sfxClips.Length) return;

            float now = Time.unscaledTime;
            if (now - mgr._lastPlayAt[idx] < minInterval) return;

            if (now - mgr._comboLastAt[idx] <= resetSec)
                mgr._comboSteps[idx] = Mathf.Min(maxSteps, mgr._comboSteps[idx] + 1);
            else
                mgr._comboSteps[idx] = 0;

            mgr._comboLastAt[idx] = now;
            float pitch = 1f + mgr._comboSteps[idx] * pitchStep;
            PlayInternal(sfx, volume, pitch, minInterval);
        }

        static void PlayInternal(GameSfx sfx, float volume, float pitch, float minInterval)
        {
            var mgr = Instance;
            if (mgr._sfxMuted || mgr._appInterrupted) return;
            int idx = (int)sfx;
            if (idx < 0 || idx >= mgr._sfxClips.Length) return;

            AudioClip clip = mgr._sfxClips[idx];
            if (clip == null) return;

            float now = Time.unscaledTime;
            if (now - mgr._lastPlayAt[idx] < minInterval) return;
            mgr._lastPlayAt[idx] = now;

            // 重大情绪音效自动闪避 BGM，让捷报/亮相/胜负清晰通透
            if (sfx == GameSfx.HeroReveal || sfx == GameSfx.BattleVictory || sfx == GameSfx.BattleDefeat
                || sfx == GameSfx.LevelUp || sfx == GameSfx.BossWarning || sfx == GameSfx.ExtractSuccess)
            {
                TriggerBgmDuck(0.28f, Mathf.Clamp(clip.length * 0.82f, 1.0f, 2.2f), 0.75f);
            }

            AudioSource src = ResolveChannel(mgr, sfx);
            if (src == null) return;
            src.pitch = pitch;
            src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        static AudioSource ResolveChannel(ForestAudioManager mgr, GameSfx sfx)
        {
            switch (sfx)
            {
                case GameSfx.UiClick:
                case GameSfx.UiBack:
                case GameSfx.UiDrawer:
                case GameSfx.UiTab:
                case GameSfx.UiError:
                case GameSfx.DialogBlip:
                case GameSfx.QuestClaim:
                case GameSfx.LevelUp:
                case GameSfx.UpgradeBurst:
                case GameSfx.RadioTune:
                case GameSfx.HeroReveal:
                case GameSfx.EquipWear:
                case GameSfx.HeroStarUp:
                case GameSfx.BattleVictory:
                case GameSfx.BattleDefeat:
                case GameSfx.OverclockPop:
                case GameSfx.ExtractSuccess:
                    return mgr._uiSource;

                case GameSfx.CombatHit:
                case GameSfx.CombatCrit:
                case GameSfx.BattleStart:
                case GameSfx.BossWarning:
                case GameSfx.AtkArrow:
                case GameSfx.AtkShotgun:
                case GameSfx.SkillShieldSlam:
                case GameSfx.SkillFire:
                case GameSfx.SkillFrost:
                case GameSfx.SkillElectric:
                case GameSfx.SkillHeal:
                case GameSfx.SkillGrapple:
                case GameSfx.ZombieDeath:
                case GameSfx.TruckNitro:
                case GameSfx.TruckRam:
                case GameSfx.BarrelExplode:
                    return mgr._combatSource;

                default:
                    return mgr._worldSource;
            }
        }

        public static string GetDiagnostics()
        {
            var mgr = Instance;
            int sfxOk = 0, bgmOk = 0, ambOk = 0;
            var missing = new System.Collections.Generic.List<string>();
            for (int i = 0; i < mgr._sfxClips.Length; i++)
            {
                if (mgr._sfxClips[i] != null) sfxOk++;
                else missing.Add(SfxKeys[i]);
            }
            for (int i = 1; i < mgr._bgmClips.Length; i++)
            {
                if (mgr._bgmClips[i] != null) bgmOk++;
                else missing.Add(BgmKeys[i]);
            }
            for (int i = 1; i < mgr._ambClips.Length; i++)
            {
                if (mgr._ambClips[i] != null) ambOk++;
                else missing.Add(AmbKeys[i]);
            }
            string missStr = missing.Count == 0 ? "NONE" : string.Join(",", missing);
            return $"SFX={sfxOk}/{mgr._sfxClips.Length} BGM={bgmOk}/{mgr._bgmClips.Length - 1} AMB={ambOk}/{mgr._ambClips.Length - 1} CurBgm={mgr._currentBgm} CurAmb={mgr._currentAmb} BgmMute={mgr._bgmMuted} SfxMute={mgr._sfxMuted} Missing={missStr}";
        }
    }
}
