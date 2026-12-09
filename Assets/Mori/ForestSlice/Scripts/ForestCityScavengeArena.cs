using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》v2 旗舰级「沦陷都市 · 武装战车搜打撤」主战场引擎：
    /// 1. 严格 2:1 等距投影无缝都市街区（主干十字大道 + 外环道路 + 4座抬高3D路沿混凝土街区广场 + 废墟楼群天际线 + 路灯暖黄光晕）
    /// 2. 全矢量 GPU 网格光圈（0 像素锯齿）：据点地面 0°->360° 扇形实时搜刮弧 + 3段白金锁刻度 + 绿色撤离通天光柱
    /// 3. 真四向 2:1 战车底盘（前/后 3/4 视域切换 + 车灯体积光锥 + 双后轮漂移胎印 + 引擎震颤侧倾 + 炮塔后坐力枪口火光与曳光弹）
    /// 4. 高表现丧尸军团（落地阴影 + 冲刺/自爆毒胖预警圈/重甲盾/尸王红圈重锤砸地预警 + 受击挤压闪白 + 撞飞翻滚焦痕）
    /// 5. 局内战地超频三选一（12项改装芯片）+ 连杀搜刮提速热度 + 撤离信号弹最终突围 + 5大城区差异化环境光与气象粒子
    /// </summary>
    public sealed class ForestCityScavengeArena
    {
        public sealed class ScavengePoi
        {
            public int index;
            public int tier; // 0=路边快搜(1段), 1=主力商业店铺(3段锁), 2=中心高危金库(3段+首领)
            public string title;
            public Vector2 pos;       // 门前装卸搜刮圈世界坐标
            public Vector2 bldgPos;   // 建筑主体世界坐标
            public float radius;
            public float duration;
            public int stages;
            public float progress01;
            public float lockedProgress01;
            public int grantedStages;
            public float outOfZoneGraceTimer;
            public bool completed;
            public bool truckInside;
            public SurvRes mainRes;
            public int mainAmt;
            public SurvRes subRes;
            public int subAmt;
            public int blueprintAmt;
            public int chipAmt;
            public Transform rootTr;
            public ForestCityVectorVfx.IsoParkingBayWidget bayWidget;
            public float waveSpawnAccum;
            public float parcelFlyCd;
            public bool alarmTriggered;
            public bool abortedNotified;
            public float completedAge;
            public int flyResCursor;
        }

        public struct RadarBlip
        {
            public Vector2 normPos; // -1..1 within HalfBound
            public int kind;        // 0=Shop, 1=Vault, 2=ExtractGate, 3=SkillOrb, 4=Boss, 5=OverclockPod
        }

        sealed class IsoSolidRect
        {
            public float u0, u1, v0, v1;
        }

        sealed class DestructibleBarricade
        {
            public Transform tr;
            public Vector2 pos;
            public int reqRamTier;
            public float hp;
        }

        sealed class GroundHazard
        {
            public Transform tr;
            public Vector2 pos;
            public float radius;
            public bool isToxic;
        }

        sealed class StreetLoot
        {
            public Transform tr;
            public SurvRes resA;
            public int amtA;
            public SurvRes resB;
            public int amtB;
            public int cargoWeight;
            public bool magnetizing;
            public float magT;
            public Vector3 startPos;
        }

        sealed class OverclockPodPickup
        {
            public Transform tr;
            public Vector2 pos;
            public float phase;
            public float capture01;
        }

        sealed class SkillOrbPickup
        {
            public CitySkillOrbKind kind;
            public Transform tr;
            public ForestCityVectorVfx.SkillBeaconWidget beacon;
            public Vector2 pos;
            public float life;
            public float phase;
        }

        sealed class ShockwaveRingFx
        {
            public Transform tr;
            public MeshRenderer mr;
            public float age;
            public float dur;
            public float maxScale;
            public Color col;
        }

        sealed class RicochetSawDisc
        {
            public Transform tr;
            public Vector2 pos;
            public Vector2 vel;
            public float life;
            public float dmg;
            public float hitCd;
            public float sparkTick;
        }

        sealed class FirePuddle
        {
            public Transform tr;
            public MeshRenderer mr;
            public Vector2 pos;
            public float life;
            public float maxLife;
            public float tickCd;
            public float dmg;
        }

        sealed class ProximityMineObj
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 pos;
            public float armTimer;
            public float life;
            public float dmg;
        }

        sealed class GravitySingularity
        {
            public Transform tr;
            public Vector2 pos;
            public float life;
            public float pullRadius;
            public float explodeDmg;
            public float zapTick;
        }

        sealed class StreetZombie
        {
            public Transform tr;
            public ForestZombiePuppet puppet;
            public Transform shadowTr;
            public Transform slamTargetTr;
            public SpriteRenderer slamTargetSr;
            public Transform hpBarRoot;
            public Transform hpFillTr;
            public Transform hpLagTr;
            public float hpInnerW;
            public float hpLagRatio;
            public bool isBoss;
            public bool isRunner;
            public bool isArmored;
            public bool isBoomer;
            public bool isSpitter;
            public bool isCharger;
            public bool isPyro;
            public bool isHazmat;
            public float baseScale;
            public float hp;
            public float maxHp;
            public float hitFlash;
            public float squashTimer;
            public float frozenTimer;
            public float contactCd;
            public float slamCd;
            public float slamTelegraphTimer;
            public Vector2 slamTargetPos;
            public float specialCd;
            public float chargeTelegraphTimer;
            public float chargeRunTimer;
            public Vector2 chargeDir;
            public Transform chargeLineTr;
            public SpriteRenderer chargeLineSr;
            public Vector2 vel;
            public float phase;
            public bool launched;
            public float launchT;
            public Vector3 launchVel;
            public Vector2 ragdollGroundPos;
            public Vector2 ragdollHorizVel;
            public float ragdollHeight;
            public float ragdollVelZ;
            public float ragdollSpinDir;
            public bool ragdollBounced;
            public int ragdollBowlCount;
            public int offscreenSkipCtr;
        }

        sealed class CityProjectile
        {
            public Transform tr;
            public SpriteRenderer sr;
            public LineRenderer tracerLr;
            public Vector3 fromPos;
            public Vector3 toPos;
            public StreetZombie targetZombie;
            public Transform targetBarrel;
            public float damage;
            public float splashRadius;
            public bool spin;
            public bool isCrit;
            public bool cryoProc;
            public float t;
            public float dur;
        }

        sealed class EnemyAcidBolt
        {
            public Transform tr;
            public Vector3 fromPos;
            public Vector3 toPos;
            public float damage;
            public float t;
            public float dur;
        }

        sealed class ComicFlipbookFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Sprite[] frames;
            public float age;
            public float dur;
            public float baseScale;
        }

        sealed class FlyingParcelFx
        {
            public Transform tr;
            public Vector3 startPos;
            public float t;
            public float dur;
            public float spinSpd;
        }

        sealed class LobbedGrenadeFx
        {
            public Transform tr;
            public Transform reticleTr;
            public MeshRenderer reticleMr;
            public Vector3 fromPos;
            public Vector2 targetPos;
            public float age;
            public float dur;
            public float blastDmg;
            public float fireDmg;
        }

        sealed class LightningBoltFx
        {
            public LineRenderer lr;
            public float life;
            public float maxLife;
            public Color col;
        }

        sealed class SkidMarkFx
        {
            public Transform tr;
            public MeshRenderer mr;
            public float life;
            public float maxLife;
            public Color col;
        }

        sealed class PuffFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float life;
            public float maxLife;
            public Vector3 vel;
            public float growRate;
            public float gravity;
            public float spinDegPerSec;
            public Color tint = Color.white;
        }

        sealed class WeatherMote
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 offset;
            public Vector2 vel;
            public float phase;
        }

        readonly Camera _cam;
        readonly ForestSurvivalSim _sim;
        readonly ForestSurvivalWorld _world;
        readonly System.Random _rng = new System.Random(2026);

        public readonly CityRunModifierContext RunMods = new CityRunModifierContext();
        public readonly CityCombatStatSheet Stats = new CityCombatStatSheet();
        public readonly CityBuffTracker Buffs = new CityBuffTracker();

        // 街头 3D 能量信标固定 6 种不与 L3 芯片重叠的专属爆爽短时特效（火墙与急冻已归属 L3 芯片！）
        static readonly CitySkillOrbKind[] ActiveBeaconPool =
        {
            CitySkillOrbKind.TeslaStorm,
            CitySkillOrbKind.RicochetSaw,
            CitySkillOrbKind.GoldDozer,
            CitySkillOrbKind.DroneBarrage,
            CitySkillOrbKind.GravityVortex,
            CitySkillOrbKind.MegaMagnet,
        };

        GameObject _arenaRoot;
        GameObject _cityGeometryRoot;
        GameObject _atmosphereOverlayGo;
        MeshRenderer _nitroSpeedLinesMr;
        MeshRenderer _lowHpDangerMr;
        Material _asphaltMat;
        Material _concreteMat;

        ForestCityToonTruckRig _toonTruckRig;
        Vector2? _lastTurretAimWorldPos;
        Transform _truckRoot;
        Transform _truckShadowTr;
        Transform _truckWorldHpRoot;
        Transform _truckWorldHpFillTr;
        SpriteRenderer _truckWorldHpFillSr;
        float _truckWorldHpInnerW;
        Transform _headlightPivotTr;
        MeshRenderer _headlightLeftMr;
        MeshRenderer _headlightRightMr;
        Transform _frontRamTr;
        Transform _turretTr;
        Transform _muzzleFlashTr;
        SpriteRenderer _muzzleFlashSr;
        Transform _leftSideModTr, _rightSideModTr;
        Transform _nitroWindPivotTr, _nitroFlamePivotTr;
        SpriteRenderer _nitroWindSr, _nitroFlameSr;
        ForestHeroPuppet _coDriverPuppet;

        readonly List<Transform> _cargoLayers = new List<Transform>();
        readonly List<ScavengePoi> _pois = new List<ScavengePoi>();
        readonly List<Vector2> _extractGatePositions = new List<Vector2>();
        readonly List<ForestCityVectorVfx.IsoHighwayChevronStrip> _extractChevrons = new List<ForestCityVectorVfx.IsoHighwayChevronStrip>();
        readonly List<IsoSolidRect> _solidRects = new List<IsoSolidRect>();
        readonly List<Vector2> _solidBlockers = new List<Vector2>();
        readonly List<DestructibleBarricade> _barricades = new List<DestructibleBarricade>();
        readonly List<GroundHazard> _hazards = new List<GroundHazard>();
        readonly List<StreetLoot> _loots = new List<StreetLoot>();
        readonly List<OverclockPodPickup> _overclockPods = new List<OverclockPodPickup>();
        readonly List<SkillOrbPickup> _orbs = new List<SkillOrbPickup>();
        readonly List<RicochetSawDisc> _sawDiscs = new List<RicochetSawDisc>();
        readonly List<FirePuddle> _firePuddles = new List<FirePuddle>();
        readonly List<ProximityMineObj> _mines = new List<ProximityMineObj>();
        readonly List<GravitySingularity> _vortices = new List<GravitySingularity>();
        readonly List<CityProjectile> _projectiles = new List<CityProjectile>();
        readonly List<EnemyAcidBolt> _enemyAcidBolts = new List<EnemyAcidBolt>();
        readonly List<StreetZombie> _zombies = new List<StreetZombie>();
        readonly List<Transform> _barrels = new List<Transform>();
        readonly List<PuffFx> _puffs = new List<PuffFx>();
        readonly List<ComicFlipbookFx> _flipbooks = new List<ComicFlipbookFx>();
        readonly List<FlyingParcelFx> _flyingParcels = new List<FlyingParcelFx>();
        readonly List<LobbedGrenadeFx> _lobbedGrenades = new List<LobbedGrenadeFx>();
        readonly List<LightningBoltFx> _lightningBolts = new List<LightningBoltFx>();
        readonly List<SkidMarkFx> _skidMarks = new List<SkidMarkFx>();
        readonly List<ShockwaveRingFx> _shockwaves = new List<ShockwaveRingFx>();
        readonly List<WeatherMote> _weatherMotes = new List<WeatherMote>();
        readonly List<GameObject> _spawnedStatic = new List<GameObject>();
        readonly List<SpriteRenderer> _navChevronPool = new List<SpriteRenderer>(10);

        StreetZombie _bossZombie;

        static Sprite _softGlowSprite;
        static Sprite _muzzleStarSprite;
        static Sprite _tracerBoltSprite;
        static Sprite _shellCasingSprite;
        static Sprite _barCenterSprite;
        static Sprite _barLeftSprite;
        static Sprite _navChevronSprite;

        public const float HalfBound = 24.5f;
        public const float IsoClamp = 21.5f;

        /// <summary>当前战车所处城区纵深环带：0=外环浅区(1.0x) / 1=中环警戒(1.45x) / 2=深区核心(2.15x 极危·高爆率)</summary>
        public int CurrentDepthRing
        {
            get
            {
                float u = ForestCityVectorVfx.WorldToIso(_truckPos).x;
                if (u >= 7.5f) return 2;
                if (u >= -7.5f) return 1;
                return 0;
            }
        }
        public float ActivePodCapture01 { get; private set; }
        float _zoneArcTick;

        public bool IsRunning { get; private set; }
        public bool IsSettling { get; private set; }
        public bool IsPausedForOverclock { get; private set; }
        public bool IsPausedForStats { get; set; }
        public bool WideCameraMode { get; set; } = true;
        public int LiveZombieCount
        {
            get
            {
                int cnt = 0;
                for (int i = 0; i < _zombies.Count; i++)
                    if (_zombies[i] != null && !_zombies[i].launched) cnt++;
                return cnt;
            }
        }
        public Vector2 TruckFacingDir => _truckFacing;
        public Vector2 CameraCenterWorld => _cam != null ? (Vector2)_cam.transform.position : _truckPos;
        public CityOverclockPerkId[] PendingOverclockChoices { get; private set; }
        public bool AutoPilot { get; set; }
        public CitySiteDef CurrentSite { get; private set; }
        public int CurrentCargo { get; private set; }
        public int MaxCargo { get; private set; }
        public float TruckHp { get; private set; }
        public float MaxTruckHp { get; private set; }
        public float NitroCooldown { get; private set; }
        public float NitroMaxCooldown => Stats.NitroCooldownMax > 0.1f ? Stats.NitroCooldownMax : ((_sim != null ? _sim.TruckNitroCooldownMax : 8.0f) * RunMods.nitroCdMul);
        public float NitroActiveTimer { get; private set; }

        public float LeaderSkillCooldown { get; private set; }
        public float LeaderSkillMaxCooldown => Stats.LeaderSkillCooldownMax > 0.1f ? Stats.LeaderSkillCooldownMax : (_sim != null ? _sim.LeaderActiveSkillCooldownMax : 12f);
        public float SalvoOverdriveTimer { get; private set; }
        public float ShieldImmuneTimer { get; private set; }

        public int OrbComboCount { get; private set; }
        public float OrbComboTimer { get; private set; }
        public string ActiveOrbBannerText { get; private set; } = string.Empty;
        float _teslaStormTimer;
        float _teslaZapTick;
        float _hellfireTrailTimer;
        float _hellfireDropTick;
        float _goldDozerTimer;

        // 连杀热度 + 搜打撤核心状态
        public int KillStreak { get; private set; }
        public float KillStreakTimer { get; private set; }
        public int KillStreakScavengeBonusPct => Mathf.Min(25, (KillStreak / 3) * 3);
        public ScavengePoi ActivePoi { get; private set; }
        public int ClearedPoiCount { get; private set; }
        public int TotalPoiCount => _pois.Count;
        public int HeatLevel { get; private set; } = 1;
        public float ExtractGateProgress01 { get; private set; }
        public bool IsInExtractGate { get; private set; }
        public bool LastExtractSuccess { get; private set; } = true;
        public bool IsWreckedFailure { get; private set; }
        public bool IsWreckingCinematic => _wreckCinematicTimer > 0f;
        public string SettlementHeadline { get; private set; } = "完美撤离 · 100% 满载入库";
        public float RunElapsedSec { get; private set; }
        public bool InToxicHazardNow { get; private set; }
        public bool InOilSlickNow { get; private set; }

        public bool IsBossAlive => _bossZombie != null && !_bossZombie.launched && _bossZombie.hp > 0f;
        public float BossHpRatio => IsBossAlive && _bossZombie.maxHp > 0f ? Mathf.Clamp01(_bossZombie.hp / _bossZombie.maxHp) : 0f;
        public readonly Dictionary<SurvRes, int> SessionGains = new Dictionary<SurvRes, int>();
        public IReadOnlyList<ScavengePoi> Pois => _pois;
        public Vector2 TruckWorldPos => _truckPos;

        Vector2 _truckPos;
        Vector2 _truckVel;
        Vector2 _isoVel;
        float _isoHeadingDeg;
        float _driftIntensity01;
        Vector2 _truckFacing = new Vector2(0.894f, 0.447f); // 沿 2:1 NE 大道朝前
        Vector2 _joyInput;
        float _swayVel;
        float _turretRecoil;
        float _muzzleFlashTimer;
        float _truckHitFlash;
        float _dustTick;
        float _skidTick;
        float _straightTrackTick;
        float _damageSmokeTick;
        bool _wasOnRaisedSidewalk;
        float _wreckCinematicTimer;
        int _wreckBlastStep;
        int _lastStreakMilestone;
        float _camTrauma;
        Vector2 _camKickOffset;
        Vector2 _camLeadOffset;
        float _currentCamOrtho = 5.45f;
        float _hitStopTimer;
        float _hitStopCooldown;
        float _wallSparkCd;
        float _turretFireCd;
        int _turretShotSeq;
        float _coDriverFireCd;
        float _coDriverPulseCd;
        float _sideWeaponTickCd;
        float _rearMineDropCd;
        float _orbSpawnTimer;
        float _ambientZombieTimer;
        float _toxicDamageTick;
        float _extractFlareWaveCd;
        float _autoOverclockPickDelay;
        float _nitroAutoThrustTimer;
        ScavengePoi _lastStatsPoi;
        int _lastStatsStreakPct = -1;
        int _lastStatsClearedPois = -1;
        bool _lastStatsOil;
        bool _lastStatsToxic;

        Vector3 _savedCamPos;
        float _savedOrtho;
        Color _savedBg;

        public event System.Action<SurvRes, int> OnStreetPickup;
        public event System.Action OnCargoFullSettlement;
        public event System.Action<Vector3, int, bool> OnCityDamageNumber;
        public event System.Action<Vector3, int> OnCityHealNumber;
        public event System.Action<string> OnCityToast;
        public event System.Action<CityOverclockPerkId[]> OnOverclockChoicesReady;

        public void FillOverclockPodPositions(List<Vector2> outList)
        {
            outList.Clear();
            for (int i = 0; i < _overclockPods.Count; i++)
                outList.Add(_overclockPods[i].pos);
        }

        void RebuildCombatStats()
        {
            if (_sim == null) return;
            int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : -1;
            Stats.Rebuild(_sim, RunMods, Buffs, KillStreakScavengeBonusPct, ActivePoi != null, InOilSlickNow, zIdx, ClearedPoiCount);
            Buffs.ClearDirty();
            _lastStatsPoi = ActivePoi;
            _lastStatsStreakPct = KillStreakScavengeBonusPct;
            _lastStatsClearedPois = ClearedPoiCount;
            _lastStatsOil = InOilSlickNow;
            _lastStatsToxic = InToxicHazardNow;
            float oldMaxHp = MaxTruckHp;
            MaxTruckHp = Stats.MaxHp;
            if (oldMaxHp > 1f && MaxTruckHp > oldMaxHp) TruckHp += (MaxTruckHp - oldMaxHp);
            TruckHp = Mathf.Min(TruckHp, MaxTruckHp);
            MaxCargo = Stats.MaxCargo;
        }

        public ForestCityScavengeArena(Camera cam, ForestSurvivalSim sim, ForestSurvivalWorld world)
        {
            _cam = cam;
            _sim = sim;
            _world = world;
        }

        public void SetJoystickInput(Vector2 dir)
        {
            _joyInput = Vector2.ClampMagnitude(dir, 1f);
            if (_joyInput.sqrMagnitude > 0.03f)
                AutoPilot = false;
        }

        public void StartRun(CitySiteDef site)
        {
            if (IsRunning) return;
            CurrentSite = site ?? _sim.CitySites[0];
            RunMods.Reset();
            Buffs.Reset();

            IsRunning = true;
            IsSettling = false;
            IsPausedForOverclock = false;
            IsPausedForStats = false;
            PendingOverclockChoices = null;
            AutoPilot = false;
            CurrentCargo = 0;
            NitroCooldown = 0f;
            NitroActiveTimer = 0f;
            _nitroAutoThrustTimer = 0f;
            LeaderSkillCooldown = 0f;
            SalvoOverdriveTimer = 0f;
            ShieldImmuneTimer = 0f;
            OrbComboCount = 0;
            OrbComboTimer = 0f;
            ActiveOrbBannerText = string.Empty;
            _teslaStormTimer = 0f;
            _hellfireTrailTimer = 0f;
            _goldDozerTimer = 0f;

            KillStreak = 0;
            KillStreakTimer = 0f;
            ActivePoi = null;
            ClearedPoiCount = 0;
            HeatLevel = 1;
            ExtractGateProgress01 = 0f;
            IsInExtractGate = false;
            ActivePodCapture01 = 0f;
            _zoneArcTick = 0f;
            LastExtractSuccess = true;
            IsWreckedFailure = false;
            SettlementHeadline = "完美撤离 · 100% 满载入库";
            RunElapsedSec = 0f;
            InToxicHazardNow = false;
            InOilSlickNow = false;
            _orbSpawnTimer = 2.4f;
            _ambientZombieTimer = 1.4f;
            _rearMineDropCd = 2.2f;
            _coDriverPulseCd = 3.2f;
            _extractFlareWaveCd = 0f;
            _turretShotSeq = 0;
            _turretRecoil = 0f;
            _muzzleFlashTimer = 0f;
            _truckHitFlash = 0f;
            _straightTrackTick = 0f;
            _damageSmokeTick = 0f;
            _wasOnRaisedSidewalk = false;
            _wreckCinematicTimer = 0f;
            _wreckBlastStep = 0;
            _lastStreakMilestone = 0;
            SessionGains.Clear();

            MaxTruckHp = 0f;
            RebuildCombatStats();
            TruckHp = MaxTruckHp;

            _savedCamPos = _cam.transform.position;
            _savedOrtho = _cam.orthographicSize;
            _savedBg = _cam.backgroundColor;

            _world.SliceRootGo.SetActive(false);
            _cam.backgroundColor = GetZoneAtmosphereBg(CurrentSite.zoneIndex);
            _currentCamOrtho = ComputeTargetOrthoSize(nitroOn: false);
            _cam.orthographicSize = _currentCamOrtho;
            _camTrauma = 0f;
            _camKickOffset = Vector2.zero;
            _camLeadOffset = Vector2.zero;
            _hitStopTimer = 0f;
            _hitStopCooldown = 0f;
            _wallSparkCd = 0f;

            BuildArenaWorld();
            // 出生在西侧外环安全入口（浅区），向东北 (+U) 推进由浅入深：浅区 -> 中环 -> 深区核心！
            _truckPos = ForestCityVectorVfx.Iso(-18.5f, 0.0f);
            _isoVel = Vector2.zero;
            _isoHeadingDeg = 0f; // 沿 +U 主干大道东北向驶入
            _driftIntensity01 = 0f;
            _truckVel = Vector2.zero;
            _truckFacing = ForestCityVectorVfx.Iso(1f, 0f).normalized;
            SyncTruckVisual(0.016f);
            _cam.transform.position = new Vector3(_truckPos.x, _truckPos.y + 0.35f, -20f);
            if (!string.IsNullOrEmpty(CurrentSite.zonePerkTitle))
                OnCityToast?.Invoke($"★ 【{CurrentSite.zonePerkTitle}】{CurrentSite.zonePerkDesc}");
        }

        void AddTrauma(float amount, Vector2 kickDir = default)
        {
            _camTrauma = Mathf.Clamp01(_camTrauma + amount);
            if (kickDir.sqrMagnitude > 0.001f)
                _camKickOffset = Vector2.ClampMagnitude(_camKickOffset + kickDir.normalized * (amount * 0.42f), 0.36f);
        }

        void TriggerHitStop(float durationSec)
        {
            if (_hitStopCooldown > 0f) return;
            _hitStopTimer = Mathf.Max(_hitStopTimer, Mathf.Clamp(durationSec, 0.015f, 0.048f));
            _hitStopCooldown = 0.13f;
        }

        static Color GetZoneAtmosphereBg(int zoneIdx)
        {
            switch (zoneIdx)
            {
                case 0: return new Color32(126, 152, 138, 255); // Z1 生态侵蚀盘山废城（晴日冷绿灰底）
                case 1: return new Color32(118, 134, 148, 255); // Z2 晴日冷灰破败商业街
                case 2: return new Color32(112, 128, 146, 255); // Z3 晴日冷钢重工汽修废区
                case 3: return new Color32(118, 148, 140, 255); // Z4 清透薄荷隔离疫病废区
                default: return new Color32(132, 130, 128, 255); // Z5 晴日沙尘军方废垒
            }
        }

        static Color GetZoneAsphaltTint(int zoneIdx)
        {
            // 晴朗日间五大城区差异化破败柏油基底（基于 L=0.541 清爽裂纹柏油贴图，屏幕落地稳控 L=0.44~0.50，让黑描边战车与尸潮一眼跳出！）
            switch (zoneIdx)
            {
                case 0: return new Color(0.90f, 0.94f, 0.95f, 1f); // Z1 方案B 晴朗冷蓝灰盘山公路
                case 1: return new Color(0.84f, 0.90f, 0.97f, 1f); // Z2 方案A 冷灰蓝石板破败商业大道
                case 2: return new Color(0.80f, 0.87f, 0.96f, 1f); // Z3 工业钢蓝重工大道
                case 3: return new Color(0.82f, 0.95f, 0.91f, 1f); // Z4 清透海沫青灰隔离公路
                default: return new Color(0.86f, 0.86f, 0.90f, 1f); // Z5 军工冷岩灰主干道
            }
        }

        static Color GetZoneSidewalkTint(int zoneIdx)
        {
            // 晴朗日间破损人行道差异化（基于 L=0.771 龟裂混凝土贴图，屏幕落地 L=0.65~0.73，与柏油拉开清晰阶梯层次！）
            switch (zoneIdx)
            {
                case 0: return new Color(0.96f, 0.95f, 0.88f, 1f); // Z1 方案B 晒白暖沙石破损人行道
                case 1: return new Color(0.89f, 0.93f, 0.96f, 1f); // Z2 方案A 清冷浅灰商业石板街区
                case 2: return new Color(0.86f, 0.91f, 0.95f, 1f); // Z3 工业冷浅灰装卸水泥台
                case 3: return new Color(0.87f, 0.97f, 0.92f, 1f); // Z4 清透淡薄荷检疫混凝土广场
                default: return new Color(0.95f, 0.91f, 0.85f, 1f); // Z5 晴日风化沙石军事防线台
            }
        }

        static Color GetZoneWeatherColor(int zoneIdx)
        {
            switch (zoneIdx)
            {
                case 0: return new Color(0.76f, 0.94f, 0.62f, 0.42f); // 晴日林缘浮叶与尘埃
                case 1: return new Color(0.96f, 0.92f, 0.80f, 0.36f); // 废城晴日纸屑浮尘
                case 2: return new Color(0.72f, 0.88f, 1.00f, 0.42f); // 蓝钢工业焊屑
                case 3: return new Color(0.56f, 0.96f, 0.72f, 0.44f); // 清透薄荷孢子微粒
                default: return new Color(1.00f, 0.72f, 0.56f, 0.42f); // 战区晴日沙尘余烬
            }
        }

        public bool TriggerNitroBoost()
        {
            if (!IsRunning || IsSettling || IsPausedForOverclock || IsPausedForStats) return false;
            if (NitroCooldown > 0.05f || NitroActiveTimer > 0.05f) return false;
            NitroActiveTimer = 2.20f;
            _nitroAutoThrustTimer = 0.72f;
            Buffs.SetTimed(CityBuffId.NitroBoost, 2.20f);
            RebuildCombatStats();
            NitroCooldown = NitroMaxCooldown;

            // 即便原地停着点击氮气，立刻注入强力前冲初速度，彻底消除“点了没反应”！
            Vector2 isoFwd = new Vector2(Mathf.Cos(_isoHeadingDeg * Mathf.Deg2Rad), Mathf.Sin(_isoHeadingDeg * Mathf.Deg2Rad));
            float kickSpd = Mathf.Max(_isoVel.magnitude, Stats.MoveSpeed * 0.82f);
            _isoVel = isoFwd * kickSpd;
            _truckVel = ForestCityVectorVfx.Iso(_isoVel.x, _isoVel.y);

            AddTrauma(0.38f, -_truckFacing);
            ForestAudioManager.Play(GameSfx.TruckNitro, 0.94f, 0.04f, 0.15f);
            SpawnShockwaveRing(_truckPos, new Color(1f, 0.64f, 0.18f, 0.92f), 2.55f, 0.30f);
            SpawnHitSparks(_truckPos - _truckFacing * 0.55f, new Color(1f, 0.74f, 0.24f, 1f), 9);
            OnCityToast?.Invoke("★ 氮气冲撞！霸体极速前冲，撞碎沿途路障与尸潮！");
            return true;
        }

        Vector2 ClampWorldPosToCameraView(Vector2 worldPos)
        {
            if (_cam == null) return ClampToIsoArena(worldPos);
            Vector3 vp = _cam.WorldToViewportPoint(new Vector3(worldPos.x, worldPos.y, 0f));
            vp.x = Mathf.Clamp(vp.x, 0.16f, 0.84f);
            vp.y = Mathf.Clamp(vp.y, 0.22f, 0.80f);
            vp.z = Mathf.Abs(_cam.transform.position.z);
            Vector3 wp = _cam.ViewportToWorldPoint(vp);
            return ClampToIsoArena(new Vector2(wp.x, wp.y));
        }

        public bool TriggerLeaderActiveSkill()
        {
            if (!IsRunning || IsSettling || IsPausedForOverclock || IsPausedForStats) return false;
            if (LeaderSkillCooldown > 0.05f) return false;
            RebuildCombatStats();
            LeaderSkillCooldown = LeaderSkillMaxCooldown;
            float scale = Stats.LeaderSkillPowerScale;

            switch (_sim.SelectedLeaderSkill)
            {
                case LeaderActiveSkillId.ThermobaricGrenade:
                {
                    ForestAudioManager.Play(GameSfx.AtkShotgun, 0.88f, 0.05f, 0.15f);
                    AddTrauma(0.28f, -_truckFacing);

                    // 严格在当前屏幕可见视野内优先索敌最密集尸群；无怪则必定落在车头正前方 2.5m（100% 屏内可见！）
                    Vector2 baseCenter = ClampWorldPosToCameraView(_truckPos + _truckFacing.normalized * 2.5f);
                    int bestScore = -1;
                    float bestDist = 999f;
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        StreetZombie z = _zombies[i];
                        if (z.launched || z.tr == null) continue;
                        Vector2 zp = z.tr.localPosition;
                        if (_cam != null)
                        {
                            Vector3 vp = _cam.WorldToViewportPoint(new Vector3(zp.x, zp.y, 0f));
                            if (vp.x < 0.14f || vp.x > 0.86f || vp.y < 0.20f || vp.y > 0.82f) continue;
                        }
                        float d = Vector2.Distance(_truckPos, zp);
                        if (d > 5.8f) continue;
                        int cluster = 1;
                        for (int j = 0; j < _zombies.Count; j++)
                        {
                            if (j == i || _zombies[j].launched || _zombies[j].tr == null) continue;
                            if (Vector2.Distance(zp, _zombies[j].tr.localPosition) <= 2.4f) cluster++;
                        }
                        if (cluster > bestScore || (cluster == bestScore && d < bestDist))
                        {
                            bestScore = cluster;
                            bestDist = d;
                            baseCenter = zp;
                        }
                    }

                    Vector2[] offsets = { Vector2.zero, new Vector2(-1.28f, 0.56f), new Vector2(1.28f, -0.56f) };
                    float blastDmg = 225f * scale;
                    float fireDmg = 40f * scale;
                    Vector3 launchFrom = new Vector3(_truckPos.x, _truckPos.y + 0.72f, 0f);
                    for (int k = 0; k < offsets.Length; k++)
                    {
                        Vector2 targetPt = ClampWorldPosToCameraView(baseCenter + offsets[k]);
                        SpawnLobbedThermobaricGrenade(launchFrom, targetPt, 0.24f + k * 0.06f, blastDmg, fireDmg);
                    }
                    SpawnHitSparks(launchFrom, new Color(1f, 0.62f, 0.18f, 1f), 6);
                    OnCityToast?.Invoke("★ 温压集束雷投射！三连烈焰爆破清场！");
                    break;
                }
                case LeaderActiveSkillId.NanoRepairWrench:
                {
                    ForestAudioManager.Play(GameSfx.SkillHeal, 0.92f, 0.03f, 0.15f);
                    float heal = MaxTruckHp * Mathf.Clamp(0.32f + (_sim.LeaderGearTiers[(int)LeaderGearSlot.TacticalBelt] * 0.05f), 0.32f, 0.58f);
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + heal);
                    ShieldImmuneTimer = 2.2f;
                    Buffs.SetTimed(CityBuffId.NanoShield, 2.2f);
                    RebuildCombatStats();
                    AddTrauma(0.28f);
                    SpawnShockwaveRing(_truckPos, new Color(0.26f, 1f, 0.58f, 0.95f), 3.35f, 0.38f);
                    SpawnShockwaveRing(_truckPos, new Color(0.58f, 1f, 0.78f, 0.85f), 2.15f, 0.26f);
                    SpawnHitSparks(_truckPos + new Vector2(0f, 0.36f), new Color(0.36f, 1f, 0.66f, 1f), 10);
                    OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.92f), Mathf.RoundToInt(heal));
                    PushBackZombiesAround(_truckPos, 3.6f, 3.2f, 90f * scale);
                    OnCityToast?.Invoke($"★ 纳米快修！恢复 +{Mathf.RoundToInt(heal)} 装甲并震飞围尸！");
                    break;
                }
                default:
                {
                    ForestAudioManager.Play(GameSfx.BattleStart, 0.90f, 0.04f, 0.15f);
                    SalvoOverdriveTimer = 6.2f;
                    Buffs.SetTimed(CityBuffId.SalvoOverdrive, 6.2f);
                    RebuildCombatStats();
                    AddTrauma(0.30f);
                    SpawnShockwaveRing(_truckPos, new Color(1f, 0.64f, 0.18f, 0.92f), 3.10f, 0.36f);
                    SpawnHitSparks(_truckPos + new Vector2(0f, 0.52f), new Color(1f, 0.88f, 0.28f, 1f), 10);
                    OnCityToast?.Invoke("★ 全弹超载！全武器射速飙升，溢出攻速自动转增伤！");
                    break;
                }
            }
            return true;
        }

        void SpawnLobbedThermobaricGrenade(Vector3 fromPos, Vector2 targetPos, float dur, float blastDmg, float fireDmg)
        {
            if (_arenaRoot == null) return;
            var go = new GameObject("ThermobaricGrenade");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = fromPos;
            go.transform.localScale = new Vector3(0.58f, 0.58f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("ico_skill_thermobaric", () => ForestArt.Get("city_barrel_boom", () => _muzzleStarSprite));
            sr.color = new Color(1f, 0.92f, 0.72f, 1f);
            sr.sortingOrder = 9620;

            // 清晰落点警示红圈（让玩家第一时间看清 3 颗温压雷落点！）
            var reticleMr = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "ThermobaricTarget", 1.38f, 0.72f, new Color(1f, 0.22f, 0.12f, 0.72f), -9320, additive: true);
            reticleMr.transform.localPosition = targetPos;

            _lobbedGrenades.Add(new LobbedGrenadeFx
            {
                tr = go.transform,
                reticleTr = reticleMr.transform,
                reticleMr = reticleMr,
                fromPos = fromPos,
                targetPos = targetPos,
                age = 0f,
                dur = dur,
                blastDmg = blastDmg,
                fireDmg = fireDmg,
            });
        }

        public void TriggerOverclockModal()
        {
            if (!IsRunning || IsSettling || IsPausedForOverclock) return;
            PendingOverclockChoices = RunMods.RollThreeChoices(_rng, _sim);
            if (PendingOverclockChoices == null || PendingOverclockChoices.Length == 0) return;
            IsPausedForOverclock = true;
            _autoOverclockPickDelay = 0.75f;
            ForestAudioManager.Play(GameSfx.OverclockPop, 0.90f, 0.02f, 0.20f);
            OnOverclockChoicesReady?.Invoke(PendingOverclockChoices);
        }

        public void ApplyOverclockChoice(int choiceIdx)
        {
            if (!IsPausedForOverclock || PendingOverclockChoices == null || PendingOverclockChoices.Length == 0)
            {
                IsPausedForOverclock = false;
                return;
            }
            int idx = Mathf.Clamp(choiceIdx, 0, PendingOverclockChoices.Length - 1);
            CityOverclockPerkId perkId = PendingOverclockChoices[idx];
            float healRatio = RunMods.ApplyPerk(perkId);

            // 通过单一真源重算全战斗面板，同步最大耐久/载重/减伤/攻速溢出转伤！
            RebuildCombatStats();
            if (healRatio > 0f)
            {
                float healAmt = MaxTruckHp * healRatio;
                TruckHp = Mathf.Min(MaxTruckHp, TruckHp + healAmt);
                OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.85f), Mathf.RoundToInt(healAmt));
            }

            IsPausedForOverclock = false;
            PendingOverclockChoices = null;

            CityOverclockPerkDef def = CityRunModifierContext.GetDynamicDef(perkId, _sim);
            SpawnElectricHitBurst(_truckPos + new Vector2(0f, 0.42f), 1.05f);
            OnCityToast?.Invoke($"★ 战地超频激活【{def.title} Lv.{RunMods.GetPerkLevel(perkId)}】！");
        }

        public void FinishAndReturnCamp()
        {
            if (!IsRunning) return;

            foreach (var kv in SessionGains)
                _sim.Add(kv.Key, kv.Value, notifyToast: true);

            _sim.CityRunsCompleted++;
            _sim.AddXp(LastExtractSuccess ? 48 : (IsWreckedFailure ? 8 : 16), new Vector2(13.4f, 19.3f));

            if (LastExtractSuccess && !IsWreckedFailure && CurrentSite != null && ClearedPoiCount >= 1)
            {
                if (CurrentSite.zoneIndex > _sim.MaxClearedCityZone)
                    _sim.MaxClearedCityZone = CurrentSite.zoneIndex;
            }

            ClearArenaObjects();
            if (_arenaRoot != null) _arenaRoot.SetActive(false);

            _world.SliceRootGo.SetActive(true);
            _cam.backgroundColor = _savedBg;
            _cam.orthographicSize = _savedOrtho;
            _cam.transform.position = _savedCamPos;

            IsRunning = false;
            IsSettling = false;
            IsPausedForOverclock = false;
        }

        public bool IsNearExtractionGate()
        {
            for (int i = 0; i < _extractGatePositions.Count; i++)
                if (Vector2.Distance(_truckPos, _extractGatePositions[i]) < 3.8f)
                    return true;
            return false;
        }

        public void TriggerManualSettlement()
        {
            if (!IsRunning || IsSettling || _wreckCinematicTimer > 0f) return;
            IsPausedForOverclock = false;
            if (IsNearExtractionGate())
                CompleteSuccessfulExtraction("成功驶出安全撤离高速口！100% 战利品完好带回！");
            else
                TriggerEmergencyEjectSettlement("中途放弃撤离（未到达绿色撤离口，稀有蓝图/芯片全失，仅保25%基础散料）", isWreckedFailure: false);
        }

        void CompleteSuccessfulExtraction(string bannerMsg)
        {
            if (IsSettling) return;
            IsPausedForOverclock = false;
            LastExtractSuccess = true;
            IsWreckedFailure = false;
            SettlementHeadline = "完美撤离 · 100% 满载入库";
            ForestAudioManager.SetTruckEngineState(0f, false);
            ForestAudioManager.Play(GameSfx.ExtractSuccess, 0.94f, 0.02f, 0.25f);
            if (SessionGains.Count == 0 && CurrentSite != null)
            {
                RecordGain(CurrentSite.mainRes, 6);
                RecordGain(SurvRes.Scrap, 6);
            }
            if (!string.IsNullOrEmpty(bannerMsg))
                OnCityToast?.Invoke(bannerMsg);
            IsSettling = true;
            OnCargoFullSettlement?.Invoke();
        }

        void TriggerEmergencyEjectSettlement(string reasonMsg, bool isWreckedFailure = false)
        {
            if (IsSettling) return;
            IsPausedForOverclock = false;
            LastExtractSuccess = false;
            IsWreckedFailure = isWreckedFailure;
            SettlementHeadline = isWreckedFailure
                ? "战车损毁 · 探索失败（仅极少残骸保底）"
                : "紧急弃车撤离 · 遗失大部物资";
            ForestAudioManager.SetTruckEngineState(0f, false);
            ForestAudioManager.Play(GameSfx.BattleDefeat, 0.90f, 0.02f, 0.25f);
            if (_lowHpDangerMr != null) _lowHpDangerMr.gameObject.SetActive(false);

            float keepRatio = isWreckedFailure ? 0.12f : 0.25f;
            var keys = new List<SurvRes>(SessionGains.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                SurvRes k = keys[i];
                if (k == SurvRes.Blueprint || k == SurvRes.MutantChip || k == SurvRes.HeroMedal || k == SurvRes.RecruitTicket)
                {
                    SessionGains.Remove(k);
                }
                else
                {
                    int kept = Mathf.FloorToInt(SessionGains[k] * keepRatio);
                    if (kept <= 0) SessionGains.Remove(k);
                    else SessionGains[k] = kept;
                }
            }
            if (SessionGains.Count == 0)
                SessionGains[SurvRes.Scrap] = isWreckedFailure ? 3 : 4;

            OnCityToast?.Invoke(reasonMsg);
            IsSettling = true;
            OnCargoFullSettlement?.Invoke();
        }

        // =====================================================================
        // 构建严丝合缝的 2:1 等距沦陷都市街区、4 座抬高街区广场、7大据点、2处高速撤离门与战车
        // =====================================================================
        void BuildArenaWorld()
        {
            EnsureHelperSprites();
            if (_arenaRoot == null)
                _arenaRoot = new GameObject("ZombieCityScavengeArena");
            _arenaRoot.SetActive(true);
            ClearArenaObjects();

            int zIdx = CurrentSite.zoneIndex;
            BuildStructuredIsoCityGeometry(_arenaRoot.transform, zIdx);

            // 1. 四方位【安全撤离高速闸口】（精准归正于主干大道中心：西/南/北/东四门，随时规划撤离路线！）
            SpawnExtractionGate(-20.4f, 0.0f, -1f);
            SpawnExtractionGate(0.0f, -20.4f, -1f);
            SpawnExtractionGate(0.0f, 20.4f, 1f);
            SpawnExtractionGate(20.4f, 0.0f, 1f);

            // 2. 由浅入深三环搜刮据点（浅区基础少料 -> 中环主力商铺 -> 深区高危金库×1.75稀有蓝图/芯片！且5大城区差异化命名/特产！）
            // [Ring 0 浅区 u < -7.5] 初级物资且数量较少，适合开局热身
            SpawnScavengePoi(0, 0, zIdx == 0 ? "外环加油亭" : (zIdx == 3 ? "外环检疫哨所" : "路边便利亭"), "city_poi_kiosk",
                bldgIso: new Vector2(-13.8f, -5.0f), bayIso: new Vector2(-13.8f, -2.2f), halfU: 1.45f, halfV: 0.90f,
                zoneRadius: 2.25f, dur: 2.4f, stages: 1,
                SurvRes.Water, 3 + zIdx, SurvRes.Cloth, 3 + zIdx, 0, 0);

            SpawnScavengePoi(1, 0, zIdx == 2 ? "外环废料回收站" : "外环公路加油岛", "city_poi_gas",
                bldgIso: new Vector2(-12.2f, 5.0f), bayIso: new Vector2(-12.2f, 2.2f), halfU: 1.55f, halfV: 0.90f,
                zoneRadius: 2.25f, dur: 2.6f, stages: 1,
                SurvRes.Scrap, 4 + zIdx * 2, SurvRes.Ration, 2, 0, 0);

            // [Ring 1 中环 -7.5 <= u < 7.5] 主力商业/工坊/药房，中等威胁与中阶物资
            string midPoi2Title = zIdx == 0 ? "高速服务区超市" : (zIdx == 1 ? "霓虹百货大楼" : (zIdx == 2 ? "重工零件库" : (zIdx == 3 ? "发热门诊部" : "前哨补给站")));
            SpawnScavengePoi(2, 1, midPoi2Title, zIdx == 3 ? "city_pharmacy" : "city_market",
                bldgIso: new Vector2(-4.2f, 5.2f), bayIso: new Vector2(-4.2f, 2.2f), halfU: 1.85f, halfV: 0.95f,
                zoneRadius: 2.45f, dur: 4.5f, stages: 1,
                CurrentSite.mainRes, Mathf.Max(5, CurrentSite.mainMin / 2), SurvRes.Water, 5, 0, 0);

            string midPoi3Title = zIdx == 2 ? "液压锻造车间" : (zIdx == 4 ? "战车整备库" : "五金汽修工坊");
            SpawnScavengePoi(3, 1, midPoi3Title, "city_garage",
                bldgIso: new Vector2(1.8f, -5.2f), bayIso: new Vector2(1.8f, -2.2f), halfU: 1.85f, halfV: 0.95f,
                zoneRadius: 2.45f, dur: 4.8f, stages: 1,
                SurvRes.Scrap, 9 + zIdx * 3, SurvRes.Plank, 5 + zIdx, 1, 0);

            SpawnScavengePoi(4, 1, zIdx == 3 ? "生化试剂中心" : "急诊医疗药房", "city_pharmacy",
                bldgIso: new Vector2(-4.8f, 12.2f), bayIso: new Vector2(-2.0f, 12.2f), halfU: 0.95f, halfV: 1.85f,
                zoneRadius: 2.45f, dur: 5.0f, stages: 1,
                SurvRes.Parts, 3 + zIdx * 2, SurvRes.Herb, 6 + zIdx * 2, 0, 1);

            // [Ring 2 深区 u >= 7.5] 高危深处核心，高额稀有产出 + 首领把守！
            string deepPoi5Title = zIdx == 0 ? "油田储运总站" : (zIdx == 1 ? "中央银行地下库" : (zIdx == 2 ? "精密机床核心区" : (zIdx == 3 ? "特效血清实验室" : "前哨军需总库")));
            SpawnScavengePoi(5, 1, deepPoi5Title, "city_depot",
                bldgIso: new Vector2(10.8f, 5.4f), bayIso: new Vector2(10.8f, 2.2f), halfU: 1.85f, halfV: 0.95f,
                zoneRadius: 2.45f, dur: 5.4f, stages: 1,
                CurrentSite.subRes, Mathf.Max(7, CurrentSite.subMax / 2 + 2), SurvRes.Scrap, 12 + zIdx * 4, 1 + zIdx / 2, 1 + zIdx / 2);

            string vaultTitle = zIdx >= 4 ? "军方防卫核心总金库" : (zIdx == 3 ? "高危疫区战略金库" : "深区装甲押运金库车");
            SpawnScavengePoi(6, 2, vaultTitle, "city_poi_bank_van",
                bldgIso: new Vector2(14.5f, 1.0f), bayIso: new Vector2(14.5f, -0.6f), halfU: 2.15f, halfV: 2.15f,
                zoneRadius: 2.65f, dur: 6.8f, stages: 1,
                CurrentSite.mainRes, Mathf.RoundToInt(CurrentSite.mainMax * 0.72f), SurvRes.HeroMedal, 1 + zIdx / 2,
                Mathf.Max(1, CurrentSite.blueprintDrop + 1), Mathf.Max(1, CurrentSite.chipDrop + 1));

            // 中环通往深区必经之路的重型可破拆路障（体现纵深封锁线！）
            if (CurrentSite.reqRamLv >= 2)
            {
                Vector2[] barIso = { new Vector2(6.5f, 0.0f), new Vector2(7.8f, -1.8f), new Vector2(7.8f, 1.8f) };
                for (int i = 0; i < barIso.Length; i++)
                    SpawnDestructibleBarricade(ForestCityVectorVfx.Iso(barIso[i].x, barIso[i].y), CurrentSite.reqRamLv);
            }

            // 3. 精致 2:1 街景叙事布景（全境铺满 ±21.5f 浅/中/深三环，外环不再空旷！）
            // 3a. 街角斑驳路灯杆（晴朗日间改用干净冷投影，撤掉黑夜模式黄光晕斑！）
            Vector2[] lampIso =
            {
                new Vector2(-3.6f, -3.6f), new Vector2(3.6f, -3.6f),
                new Vector2(-3.6f, 3.6f), new Vector2(3.6f, 3.6f),
                new Vector2(-11.6f, -3.6f), new Vector2(-11.6f, 3.6f),
                new Vector2(11.6f, -3.6f), new Vector2(11.6f, 3.6f),
                new Vector2(-17.4f, -3.6f), new Vector2(17.4f, 3.6f),
                new Vector2(-3.6f, -15.6f), new Vector2(3.6f, 15.6f),
            };
            for (int i = 0; i < lampIso.Length; i++)
            {
                Vector2 wp = ForestCityVectorVfx.Iso(lampIso[i].x, lampIso[i].y) + new Vector2(0f, 0.14f);
                SpawnStaticProp("city_prop_streetlight", wp, 0.94f, addBlocker: false);
            }

            // 3b. 非对称街景叙事微场景组（废弃警车/出租车 + 垃圾箱 + 内外环残垣天际线，全面覆盖 ±21.5f！）
            Vector2[] policeIso = { new Vector2(-15.2f, -4.6f), new Vector2(-7.8f, -4.6f), new Vector2(4.6f, 11.4f), new Vector2(15.2f, -4.8f) };
            for (int i = 0; i < policeIso.Length; i++)
                SpawnStaticProp(i % 2 == 1 ? "city_prop_police_wreck_perp" : "city_prop_police_wreck",
                    ForestCityVectorVfx.Iso(policeIso[i].x, policeIso[i].y) + new Vector2(0f, 0.14f), 1.06f, addBlocker: true, flip: false);

            Vector2[] taxiIso = { new Vector2(-15.6f, 4.8f), new Vector2(4.4f, -11.4f), new Vector2(14.8f, 10.6f), new Vector2(-5.4f, -8.8f), new Vector2(-9.6f, 14.2f) };
            for (int i = 0; i < taxiIso.Length; i++)
                SpawnStaticProp(i % 2 == 1 ? "city_prop_taxi_wreck_perp" : "city_prop_taxi_wreck",
                    ForestCityVectorVfx.Iso(taxiIso[i].x, taxiIso[i].y) + new Vector2(0f, 0.14f), 1.04f, addBlocker: true, flip: false);

            Vector2[] dumpsterIso =
            {
                new Vector2(-6.4f, 7.6f), new Vector2(6.2f, -8.4f),
                new Vector2(-14.6f, -10.8f), new Vector2(13.6f, 4.6f),
                new Vector2(11.4f, 12.8f), new Vector2(-11.6f, 12.4f),
                new Vector2(-16.2f, -15.2f), new Vector2(16.0f, -14.2f),
            };
            for (int i = 0; i < dumpsterIso.Length; i++)
                SpawnStaticProp("city_prop_dumpster_barrier",
                    ForestCityVectorVfx.Iso(dumpsterIso[i].x, dumpsterIso[i].y) + new Vector2(0f, 0.15f),
                    0.90f + (i % 3) * 0.06f, addBlocker: true, flip: (i % 2 == 1));

            Vector2[] innerRuinIso =
            {
                new Vector2(-11.6f, -12.8f), new Vector2(-12.4f, 12.8f),
                new Vector2(12.2f, -12.8f), new Vector2(12.6f, 12.6f),
            };
            for (int i = 0; i < innerRuinIso.Length; i++)
                SpawnStaticProp("city_prop_ruin_wall", ForestCityVectorVfx.Iso(innerRuinIso[i].x, innerRuinIso[i].y) + new Vector2(0f, 0.16f), 1.36f, addBlocker: true, flip: (i % 2 == 1));

            Vector2[] skylineIso =
            {
                new Vector2(-22.8f, 7.5f), new Vector2(-22.8f, 15.0f), new Vector2(-22.8f, -9.0f),
                new Vector2(-14.5f, 22.8f), new Vector2(8.5f, 22.8f), new Vector2(16.2f, 22.8f),
                new Vector2(22.8f, 8.2f), new Vector2(22.8f, -8.2f), new Vector2(22.8f, 15.6f),
                new Vector2(13.5f, -22.8f), new Vector2(-13.5f, -22.8f),
            };
            for (int i = 0; i < skylineIso.Length; i++)
                SpawnStaticProp("city_prop_ruin_wall", ForestCityVectorVfx.Iso(skylineIso[i].x, skylineIso[i].y), 1.62f, addBlocker: false, flip: (i % 2 == 1));

            // 3b-2. 五大城区专属地标与风格化布景（一眼区分 5 张大地图！）
            SpawnZoneExclusiveLandmarks(zIdx);

            // 3c. 战略红色爆炸油桶（覆盖浅/中/深三环；Z1 盘山公路加油站额外密集布置油桶链！）
            var barrelList = new List<Vector2>
            {
                new Vector2(-10.2f, -2.0f), new Vector2(-10.2f, 2.0f),
                new Vector2(-4.6f, -1.9f),  new Vector2(-4.6f, 2.0f),
                new Vector2(4.6f, -1.9f),   new Vector2(4.6f, 2.0f),
                new Vector2(11.8f, -2.1f),  new Vector2(11.8f, 2.1f),
                new Vector2(-1.9f, 7.8f),   new Vector2(1.9f, -7.8f),
                new Vector2(-1.8f, 1.8f),   new Vector2(1.8f, -1.8f),
            };
            if (zIdx == 0)
            {
                barrelList.Add(new Vector2(-15.5f, 1.6f));
                barrelList.Add(new Vector2(-7.5f, 0.2f));
                barrelList.Add(new Vector2(8.4f, 0.0f));
                barrelList.Add(new Vector2(16.2f, -1.5f));
            }
            for (int i = 0; i < barrelList.Count; i++)
            {
                Vector2 bp = ForestCityVectorVfx.Iso(barrelList[i].x, barrelList[i].y);
                var bgo = new GameObject("BoomBarrel_" + i);
                bgo.transform.SetParent(_arenaRoot.transform, false);
                bgo.transform.localPosition = bp;
                bgo.transform.localScale = new Vector3(0.86f, 0.86f, 1f);
                var sr = bgo.AddComponent<SpriteRenderer>();
                sr.sprite = ForestArt.Get("city_barrel_boom", () => ForestPlaceholderArt.Stump(0));
                sr.sortingOrder = Mathf.RoundToInt(-bp.y * 100f);
                var sh = ForestCityVectorVfx.BuildSoftGlowEllipse(bgo.transform, "BarrelShadow", 0.42f, 0.21f, new Color(0.12f, 0.18f, 0.28f, 0.36f), -9550, additive: false);
                sh.transform.localPosition = new Vector3(0f, -0.22f, 0f);
                _barrels.Add(bgo.transform);
            }

            // 4. 城区差异化环境机关（Z3+ 大片机油打滑带，Z4+ 生化毒雾封锁池，覆盖三环！）
            if (zIdx >= 2)
            {
                Vector2[] oilIso =
                {
                    new Vector2(-7.2f, 0.5f), new Vector2(4.2f, -0.6f), new Vector2(0.4f, 7.2f),
                    new Vector2(-0.4f, -7.2f), new Vector2(10.8f, -0.8f), new Vector2(5.6f, 9.8f),
                };
                for (int i = 0; i < oilIso.Length; i++)
                    SpawnGroundHazard(ForestCityVectorVfx.Iso(oilIso[i].x, oilIso[i].y), isToxic: false);
            }
            if (zIdx >= 3)
            {
                Vector2[] toxIso =
                {
                    new Vector2(-2.4f, 8.6f), new Vector2(6.4f, 0.8f), new Vector2(0.0f, 2.8f),
                    new Vector2(-6.2f, -0.4f), new Vector2(12.2f, -3.4f), new Vector2(11.6f, 4.2f),
                };
                for (int i = 0; i < toxIso.Length; i++)
                    SpawnGroundHazard(ForestCityVectorVfx.Iso(toxIso[i].x, toxIso[i].y), isToxic: true);
            }

            // 5. 稀缺化分级补给箱（外环基础 2 箱 + 中环区域特产稀有箱 2 箱 + 深区高危军用加密箱 2 箱！）
            SpawnRareThemedCrates(zIdx);

            // 2 处局内战地超频空投舱（放在中环与深区开阔主干道，需驶入 0.55s 接入才弹三选一，绝不莫名弹窗！）
            SpawnOverclockPod(ForestCityVectorVfx.Iso(1.6f, 8.6f));
            SpawnOverclockPod(ForestCityVectorVfx.Iso(9.2f, -1.8f));

            // 2 处 3D 能量信标技能柱沿主干道中/深区战略点布局（稀缺高爽感！）
            Vector2[] initOrbIso = { new Vector2(-3.8f, 0.4f), new Vector2(9.2f, 0.4f) };
            for (int i = 0; i < initOrbIso.Length; i++)
                SpawnSkillOrbOfKind(ActiveBeaconPool[(i + zIdx) % ActiveBeaconPool.Length], ForestCityVectorVfx.Iso(initOrbIso[i].x, initOrbIso[i].y));

            // 由浅入深尸潮群落（浅区少量游荡 -> 中环成群拦截 -> 深区重甲高危尸潮 + 区域尸王！）
            Vector2[] hordeClusterCenters =
            {
                new Vector2(-12.5f, -0.4f), // 浅区前哨少量尸群
                new Vector2(-8.6f, -4.4f),  // 浅区南部路口
                new Vector2(-4.4f, 2.2f),   // 中环超市大道尸群
                new Vector2( 0.4f, -0.6f),  // 中环十字路口重尸潮
                new Vector2( 2.2f, -5.2f),  // 中环汽修大道尸群
                new Vector2(-2.2f, 9.8f),   // 中环药房大道尸群
                new Vector2( 9.8f, -2.2f),  // 深区入口防线尸潮
                new Vector2( 12.2f, 3.6f),  // 深区军需库重尸潮
                new Vector2( 15.2f, -0.4f), // 深区核心金库重甲守卫潮
            };
            int zSeq = 0;
            for (int c = 0; c < hordeClusterCenters.Length; c++)
            {
                int clusterCnt = (c <= 1 ? 6 : (c >= 6 ? 12 : 9)) + zIdx;
                Vector2 centerW = ForestCityVectorVfx.Iso(hordeClusterCenters[c].x, hordeClusterCenters[c].y);
                for (int k = 0; k < clusterCnt; k++)
                {
                    float ang = (k / (float)clusterCnt) * Mathf.PI * 2f + (float)_rng.NextDouble() * 0.5f;
                    float rad = 0.65f + (float)_rng.NextDouble() * 2.15f;
                    Vector2 sp = ClampToIsoArena(centerW + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * 0.54f));
                    SpawnStreetZombie(sp, zSeq++, isBoss: false);
                }
            }

            _bossZombie = SpawnStreetZombie(ForestCityVectorVfx.Iso(13.8f, 0.4f), 999, isBoss: true);

            // 6. 构建 5 城区专属气象环境粒子
            BuildZoneWeatherMotes(zIdx);

            // 7. 构建真四向可视化武装战车 + 车灯体积光锥 + 炮塔/枪口火光 + 货斗 + 副驾 + 地面脉冲导流虚线
            BuildModularPlayerTruck();
            BuildGroundNavStream();
        }

        void BuildStructuredIsoCityGeometry(Transform parent, int zoneIdx)
        {
            if (_cityGeometryRoot != null) KillGo(_cityGeometryRoot);
            _cityGeometryRoot = new GameObject("IsoCityDistrictGeometry");
            _cityGeometryRoot.transform.SetParent(parent, false);
            _solidRects.Clear();

            Texture2D asphaltTex = ForestArt.Tex("city_asphalt_tile");
            Texture2D concreteTex = ForestArt.Tex("city_concrete_tile");
            _asphaltMat = ForestCityVectorVfx.CreateTexturedMaterial(asphaltTex, GetZoneAsphaltTint(zoneIdx));
            _concreteMat = ForestCityVectorVfx.CreateTexturedMaterial(concreteTex, GetZoneSidewalkTint(zoneIdx));

            // 1. 全境无缝 2:1 柏油马路基底（覆盖 [-44..+44] x [-44..+44]，广角视野到边角也绝对零黑边！）
            ForestCityVectorVfx.BuildIsoQuadMesh(_cityGeometryRoot.transform, "CityAsphaltBase",
                -44f, 44f, -44f, 44f, 0f, 0.20f, _asphaltMat, Color.white, -10000);

            // 2. 五大城区差异化 2:1 路网与抬高人行道拓扑（彻底告别“5 张图同一十字路口换色”！）
            Color swTint = Color.white;
            if (zoneIdx == 0)
            {
                // Z1 盘山公路加油站：宽敞东西向双向高速（v ∈ [-4.4, 4.4]）+ 上下服务区停靠台
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Hwy_NW", -16.8f, -3.4f, 4.4f, 16.5f, _concreteMat, new Color(1.00f, 0.96f, 0.90f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Hwy_SW", -16.8f, -3.4f, -16.5f, -4.4f, _concreteMat, new Color(1.00f, 0.96f, 0.90f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Hwy_NE", 3.4f, 16.8f, 4.4f, 16.5f, _concreteMat, new Color(1.00f, 0.96f, 0.90f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Hwy_SE", 3.4f, 16.8f, -16.5f, -4.4f, _concreteMat, new Color(1.00f, 0.96f, 0.90f, 1f));
            }
            else if (zoneIdx == 1)
            {
                // Z2 旧城商业步行街：十字商业街区 + 中央抬高霓虹环岛花坛广场！
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Shop_SW", -16.5f, -3.6f, -16.5f, -3.6f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Shop_NW", -16.5f, -3.6f, 3.6f, 16.5f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Shop_SE", 3.6f, 16.5f, -16.5f, -3.6f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Shop_NE", 3.6f, 16.5f, 3.6f, 16.5f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Shop_CenterPlaza", -1.9f, 1.9f, -1.9f, 1.9f, _concreteMat, new Color(0.95f, 0.90f, 1.00f, 1f), -9938);
            }
            else if (zoneIdx == 2)
            {
                // Z3 五金重工汽修区：三道平行重工装卸大道 + 东西向分体工业厂房货台！
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_N1", -16.5f, -3.2f, 3.4f, 8.8f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_N2", -16.5f, -3.2f, 11.6f, 16.5f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_S1", -16.5f, -3.2f, -8.8f, -3.4f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_S2", -16.5f, -3.2f, -16.5f, -11.6f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_EN1", 3.2f, 16.5f, 3.4f, 8.8f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_EN2", 3.2f, 16.5f, 11.6f, 16.5f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_ES1", 3.2f, 16.5f, -8.8f, -3.4f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Ind_ES2", 3.2f, 16.5f, -16.5f, -11.6f, _concreteMat, swTint);
            }
            else if (zoneIdx == 3)
            {
                // Z4 中心急诊疫病区：宽阔生化检疫环岛广场（±4.4）+ 四象限急诊隔离区
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Bio_SW", -16.5f, -4.4f, -16.5f, -4.4f, _concreteMat, new Color(0.90f, 1.00f, 0.92f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Bio_NW", -16.5f, -4.4f, 4.4f, 16.5f, _concreteMat, new Color(0.90f, 1.00f, 0.92f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Bio_SE", 4.4f, 16.5f, -16.5f, -4.4f, _concreteMat, new Color(0.90f, 1.00f, 0.92f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Bio_NE", 4.4f, 16.5f, 4.4f, 16.5f, _concreteMat, new Color(0.90f, 1.00f, 0.92f, 1f));
            }
            else
            {
                // Z5 军方防卫物资总库：三道纵向水泥防线哨卡区（外哨 -> 拒马防线 -> 核心军火广场！）
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Mil_L1N", -16.5f, -9.2f, 3.4f, 16.5f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Mil_L1S", -16.5f, -9.2f, -16.5f, -3.4f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Mil_L2N", -5.2f, 2.4f, 3.4f, 16.5f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Mil_L2S", -5.2f, 2.4f, -16.5f, -3.4f, _concreteMat, swTint);
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Mil_L3N", 6.4f, 16.5f, 3.4f, 16.5f, _concreteMat, new Color(1.00f, 0.92f, 0.92f, 1f));
                ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Mil_L3S", 6.4f, 16.5f, -16.5f, -3.4f, _concreteMat, new Color(1.00f, 0.92f, 0.92f, 1f));
            }

            // 外圈人行道边界框（外扩至 ±40，晴日明快不压黑）
            Color perimTint = new Color(0.92f, 0.93f, 0.91f, 1f);
            ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Perimeter_NW", -40.0f, -21.8f, 3.2f, 40.0f, _concreteMat, perimTint, -9945);
            ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Perimeter_NE", 21.8f, 40.0f, 3.2f, 40.0f, _concreteMat, perimTint, -9945);
            ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Perimeter_SW", -40.0f, -21.8f, -40.0f, -3.2f, _concreteMat, perimTint, -9945);
            ForestCityVectorVfx.BuildRaisedIsoSidewalkBlock(_cityGeometryRoot.transform, "Perimeter_SE", 21.8f, 40.0f, -40.0f, -3.2f, _concreteMat, perimTint, -9945);

            // 2b. 单 DrawCall 混凝土裂纹/雨渍/荒苔做旧合批（彻底打破大块水泥街区重复平铺贴图感！）
            ForestCityVectorVfx.BuildConcreteWeatheringBatch(_cityGeometryRoot.transform, 3107 + zoneIdx * 97, -9932);

            // 3. 批量合批绘制高精度 2:1 道路双黄虚线、白色路口斑马线与四门绿色撤离标线（晴日清爽高辨识度！）
            var mb = new ForestCityVectorVfx.RoadMarkingBatchBuilder();
            Color roadYellow = zoneIdx == 4 ? new Color32(232, 114, 78, 212) : new Color32(238, 194, 72, 215);
            Color roadWhite = new Color32(244, 246, 242, 224);
            Color extractGreen = new Color32(62, 214, 126, 226);

            // 主干 U-大道双黄虚线（左右两段避开中央斑马线）
            mb.AddDashedCenterlineAlongU(-18.6f, -4.6f, 0f, roadYellow);
            mb.AddDashedCenterlineAlongU(4.6f, 18.6f, 0f, roadYellow);
            // 主干 V-大道双黄虚线
            mb.AddDashedCenterlineAlongV(-18.6f, -4.6f, 0f, roadYellow);
            mb.AddDashedCenterlineAlongV(4.6f, 18.6f, 0f, roadYellow);
            // 外环道路中心线（Z3 额外画两道平行厂房辅道黄线！）
            mb.AddDashedCenterlineAlongU(-18.5f, -4.2f, 19.2f, roadYellow);
            mb.AddDashedCenterlineAlongU(4.2f, 18.5f, 19.2f, roadYellow);
            mb.AddDashedCenterlineAlongU(-18.5f, -4.2f, -19.2f, roadYellow);
            mb.AddDashedCenterlineAlongU(4.2f, 18.5f, -19.2f, roadYellow);
            if (zoneIdx == 2)
            {
                mb.AddDashedCenterlineAlongU(-16.0f, -4.2f, 10.2f, roadYellow);
                mb.AddDashedCenterlineAlongU(4.2f, 16.0f, 10.2f, roadYellow);
                mb.AddDashedCenterlineAlongU(-16.0f, -4.2f, -10.2f, roadYellow);
                mb.AddDashedCenterlineAlongU(4.2f, 16.0f, -10.2f, roadYellow);
            }

            // 中央十字路口 4 条精准斑马线（与建筑零重叠！）
            mb.AddZebraAcrossU(-3.85f, -2.9f, 2.9f, roadWhite);
            mb.AddZebraAcrossU(3.85f, -2.9f, 2.9f, roadWhite);
            mb.AddZebraAcrossV(-3.85f, -2.9f, 2.9f, roadWhite);
            mb.AddZebraAcrossV(3.85f, -2.9f, 2.9f, roadWhite);

            // 东西南北四处安全撤离高速闸口绿色停靠斑马线（精准贴合 ±20.4 撤离口！）
            mb.AddZebraAcrossU(-19.2f, -2.7f, 2.7f, extractGreen);
            mb.AddZebraAcrossU(19.2f, -2.7f, 2.7f, extractGreen);
            mb.AddZebraAcrossV(-19.2f, -2.7f, 2.7f, extractGreen);
            mb.AddZebraAcrossV(19.2f, -2.7f, 2.7f, extractGreen);

            mb.Build(_cityGeometryRoot.transform, "CityVectorRoadMarkings", -9910);

            // 4. 手绘漫画路面细节过渡贴花（全境覆盖外/中/深三环！）
            Vector2[] manholeIso =
            {
                new Vector2(-14.2f, -0.8f), new Vector2(-5.4f, -0.6f), new Vector2(5.8f, 0.7f),
                new Vector2(14.8f, 0.6f), new Vector2(0.6f, -9.4f), new Vector2(-0.7f, 10.4f),
            };
            for (int i = 0; i < manholeIso.Length; i++)
                SpawnGroundSpriteDecal(_cityGeometryRoot.transform, "city_decal_manhole", ForestCityVectorVfx.Iso(manholeIso[i].x, manholeIso[i].y), 0.78f, -9902, flip: (i % 2 == 1), alpha: 0.94f);

            Vector2[] potholeIso =
            {
                new Vector2(-16.2f, 1.4f), new Vector2(-12.4f, -1.6f), new Vector2(-8.8f, 1.1f),
                new Vector2(-4.4f, -1.8f), new Vector2(2.6f, -2.2f), new Vector2(6.2f, 1.8f),
                new Vector2(8.6f, -1.2f), new Vector2(12.8f, 1.6f), new Vector2(16.4f, -1.0f),
                new Vector2(-2.2f, 6.8f), new Vector2(1.4f, 14.6f), new Vector2(-1.6f, -14.4f),
            };
            for (int i = 0; i < potholeIso.Length; i++)
                SpawnGroundSpriteDecal(_cityGeometryRoot.transform, "city_decal_pothole", ForestCityVectorVfx.Iso(potholeIso[i].x, potholeIso[i].y), 0.92f + (i % 3) * 0.08f, -9904, flip: (i % 2 == 0), alpha: 0.94f);

            // 4b. 蛛网碎裂路面贴花（强化日间废城破败感，同时保持高通透度！）
            Vector2[] crackWebIso =
            {
                new Vector2(-14.6f, -2.2f), new Vector2(-10.6f, 2.4f), new Vector2(-6.2f, -0.4f),
                new Vector2(-1.4f, 2.2f), new Vector2(4.4f, -0.6f), new Vector2(10.4f, 2.1f),
                new Vector2(14.6f, -2.0f), new Vector2(0.8f, -6.6f), new Vector2(-0.8f, 9.2f),
            };
            for (int i = 0; i < crackWebIso.Length; i++)
                SpawnGroundSpriteDecal(_cityGeometryRoot.transform, "city_decal_crack_web", ForestCityVectorVfx.Iso(crackWebIso[i].x, crackWebIso[i].y), 0.90f + (i % 2) * 0.16f, -9906, flip: (i % 2 == 1), alpha: 0.88f);

            // 4c. 破损路沿杂草与生态荒苔（Zone 0 方案B 生态侵蚀最茂盛，无缝衔接森林营地；Zone 1~4 保留克制石缝野草彰显废墟荒芜！）
            Vector2[] weedCurbIso =
            {
                new Vector2(-15.2f, 4.4f), new Vector2(-11.4f, 4.5f), new Vector2(-7.2f, 4.4f), new Vector2(-4.2f, 4.6f),
                new Vector2(-14.8f, -4.4f), new Vector2(-9.6f, -4.5f), new Vector2(-5.2f, -4.4f),
                new Vector2(4.4f, 4.5f), new Vector2(8.8f, 4.4f), new Vector2(13.6f, 4.5f),
                new Vector2(5.2f, -4.5f), new Vector2(10.6f, -4.4f), new Vector2(15.0f, -4.5f),
                new Vector2(-4.5f, 8.8f), new Vector2(4.5f, -8.4f), new Vector2(-8.6f, 9.2f), new Vector2(9.4f, 8.6f),
            };
            int weedStep = zoneIdx == 0 ? 1 : (zoneIdx == 1 ? 2 : 3);
            for (int i = 0; i < weedCurbIso.Length; i += weedStep)
            {
                Vector2 wp = ForestCityVectorVfx.Iso(weedCurbIso[i].x, weedCurbIso[i].y) + new Vector2(0f, 0.16f);
                string wKey = (zoneIdx == 0 && i % 3 == 1) ? "tuft_0" : ((zoneIdx == 0 && i % 3 == 2) ? "tuft_1" : "city_decal_weeds");
                float wScale = wKey == "city_decal_weeds" ? (zoneIdx == 0 ? 0.88f : 0.72f) : 0.78f;
                SpawnGroundSpriteDecal(_cityGeometryRoot.transform, wKey, wp, wScale, -9896, flip: (i % 2 == 1), alpha: 0.94f);
            }

            Vector2[] grateIso =
            {
                new Vector2(-3.35f, -7.8f), new Vector2(3.35f, 7.8f), new Vector2(-7.8f, -3.35f),
                new Vector2(7.8f, -3.35f), new Vector2(-15.2f, -3.35f), new Vector2(15.2f, 3.35f),
            };
            for (int i = 0; i < grateIso.Length; i++)
                SpawnGroundSpriteDecal(_cityGeometryRoot.transform, "city_decal_storm_grate", ForestCityVectorVfx.Iso(grateIso[i].x, grateIso[i].y), 0.68f, -9900, flip: (i >= 3), alpha: 0.92f);

            // 5. 镜头同步电影感柔光暗角、氛围光统合层、低血量红边脉冲告警与氮气漫画速度线！
            if (_atmosphereOverlayGo != null) KillGo(_atmosphereOverlayGo);
            if (_nitroSpeedLinesMr != null) { KillGo(_nitroSpeedLinesMr.gameObject); _nitroSpeedLinesMr = null; }
            if (_lowHpDangerMr != null) { KillGo(_lowHpDangerMr.gameObject); _lowHpDangerMr = null; }
            if (_cam != null)
            {
                _atmosphereOverlayGo = ForestCityVectorVfx.BuildCameraAtmosphereOverlay(_cam.transform, zoneIdx).gameObject;
                _nitroSpeedLinesMr = ForestCityVectorVfx.BuildNitroSpeedLines(_cam.transform);
                if (_nitroSpeedLinesMr != null) _nitroSpeedLinesMr.gameObject.SetActive(false);
                _lowHpDangerMr = ForestCityVectorVfx.BuildLowHpDangerOverlay(_cam.transform);
                if (_lowHpDangerMr != null) _lowHpDangerMr.gameObject.SetActive(false);
            }
        }

        static void SpawnGroundSpriteDecal(Transform parent, string key, Vector2 pos, float scale, int sortingOrder, bool flip = false, float alpha = 1f)
        {
            Sprite sp = ForestArt.Get(key, null);
            if (sp == null) return;
            var go = new GameObject("Decal_" + key);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.flipX = flip;
            sr.color = new Color(1f, 1f, 1f, alpha);
            sr.sortingOrder = sortingOrder;
        }

        void BuildZoneWeatherMotes(int zoneIdx)
        {
            Color col = GetZoneWeatherColor(zoneIdx);
            for (int i = 0; i < 24; i++)
            {
                var go = new GameObject("WeatherMote_" + i);
                go.transform.SetParent(_arenaRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _softGlowSprite;
                sr.color = col;
                sr.sortingOrder = 12500;
                float sz = 0.14f + (float)_rng.NextDouble() * 0.18f;
                go.transform.localScale = new Vector3(sz, sz, 1f);
                _weatherMotes.Add(new WeatherMote
                {
                    tr = go.transform,
                    sr = sr,
                    offset = new Vector2(((float)_rng.NextDouble() * 2f - 1f) * 5.2f, ((float)_rng.NextDouble() * 2f - 1f) * 6.5f),
                    vel = new Vector2(-0.55f - (float)_rng.NextDouble() * 0.45f, -0.25f + (float)_rng.NextDouble() * 0.35f),
                    phase = (float)_rng.NextDouble() * 6.28f,
                });
            }
        }

        void BuildModularPlayerTruck()
        {
            var truckGo = new GameObject("PlayerWarTruck");
            truckGo.transform.SetParent(_arenaRoot.transform, false);
            _truckRoot = truckGo.transform;
            _lastTurretAimWorldPos = null;

            // 1. 真 360° 丝滑转向 + 四轮独立滚转转向 + 内置 3D 贴地投影与四轮 Contact AO 的美漫战车！
            if (_toonTruckRig == null) _toonTruckRig = new ForestCityToonTruckRig();
            int truckVisTier = _sim.TotalTruckModLevel >= 24 ? 3 : (_sim.TotalTruckModLevel >= 16 ? 2 : (_sim.TotalTruckModLevel >= 8 ? 1 : 0));
            _toonTruckRig.Build(
                _arenaRoot.transform,
                truckVisTier,
                _sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam],
                _sim.EquippedTurret,
                _sim.EquippedSideWeapon);
            _toonTruckRig.ApplyPaintSkin(_sim.SelectedTruckPaint);

            // 仅在 2D Turntable 兜底模式时生成外部 2D 投影；3D 战车模式由离屏 3D Rig 内置 360° 锁定底盘影+四轮 Contact AO 替代，零浮空零错位！
            _truckShadowTr = null;
            if (_toonTruckRig.ActiveVisualMode == ForestCityToonTruckRig.TruckVisualMode.Turntable32_B2)
            {
                var shMr = ForestCityVectorVfx.BuildSoftGlowEllipse(_truckRoot, "TruckShadow", 1.15f, 0.56f, new Color(0.04f, 0.06f, 0.11f, 0.58f), -9520, additive: false);
                shMr.transform.localPosition = new Vector3(0.16f, -0.24f, 0f);
                shMr.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
                _truckShadowTr = shMr.transform;
            }

            // 1b. 紧凑车底世界耐久条（满血隐藏不扰画面，一掉血立刻贴合车身底部呈现真实耐久压力！）
            BuildTruckWorldHpBar();

            // 3. 晴朗日间轻盈前大灯柔光（仅作车头朝向微提示，绝不制造夜景光斑！）
            var hlPivot = new GameObject("HeadlightPivot");
            hlPivot.transform.SetParent(_arenaRoot.transform, false);
            _headlightPivotTr = hlPivot.transform;
            Color beamCol = new Color(1f, 0.96f, 0.78f, 0.08f);
            _headlightLeftMr = ForestCityVectorVfx.BuildHeadlightCone(_headlightPivotTr, "HeadlightL", 3.6f, 0.76f, beamCol, -9460);
            _headlightLeftMr.transform.localPosition = new Vector3(0.38f, 0.20f, 0f);
            _headlightRightMr = ForestCityVectorVfx.BuildHeadlightCone(_headlightPivotTr, "HeadlightR", 3.6f, 0.76f, beamCol, -9460);
            _headlightRightMr.transform.localPosition = new Vector3(0.38f, -0.20f, 0f);

            // 4. 枪口星芒火光挂点（跟随车顶 3D 炮塔枪口剧烈闪烁，够大够亮才有枪火爽感！）
            var mfGo = new GameObject("MuzzleFlash");
            mfGo.transform.SetParent(_arenaRoot.transform, false);
            mfGo.transform.localScale = new Vector3(0.84f, 0.84f, 1f);
            _muzzleFlashSr = mfGo.AddComponent<SpriteRenderer>();
            _muzzleFlashSr.sprite = _muzzleStarSprite;
            _muzzleFlashSr.color = new Color(1f, 0.94f, 0.56f, 1f);
            _muzzleFlashTr = mfGo.transform;
            mfGo.SetActive(false);

            // 5. 贴合 2:1 等距地面压扁透视的车头破风锥与排气管喷射火舌
            var nwGo = new GameObject("NitroWindCone");
            nwGo.transform.SetParent(_arenaRoot.transform, false);
            _nitroWindPivotTr = nwGo.transform;
            _nitroWindSr = nwGo.AddComponent<SpriteRenderer>();
            _nitroWindSr.sprite = ForestArt.Get("vfx_nitro_wind", null);
            _nitroWindSr.sortingOrder = 9300;
            nwGo.SetActive(false);

            var nfGo = new GameObject("NitroJetFlame");
            nfGo.transform.SetParent(_arenaRoot.transform, false);
            _nitroFlamePivotTr = nfGo.transform;
            _nitroFlameSr = nfGo.AddComponent<SpriteRenderer>();
            _nitroFlameSr.sprite = ForestArt.Get("vfx_nitro_flame", null);
            _nitroFlameSr.sortingOrder = 9280;
            nfGo.SetActive(false);

            _cargoLayers.Clear();
            _frontRamTr = _turretTr = _leftSideModTr = _rightSideModTr = null;

            // 6. 副驾驶随车英雄：彻底移除车顶“8px 蚂蚁小人”挂件，保留车窗自动副炮火力与铁卫震退脉冲！
            _coDriverPuppet = null;
        }

        void BuildTruckWorldHpBar()
        {
            if (_truckWorldHpRoot != null) KillGo(_truckWorldHpRoot.gameObject);
            const float barW = 1.18f;
            const float barH = 0.125f;
            _truckWorldHpInnerW = barW - 0.04f;
            float innerH = barH - 0.036f;

            var root = new GameObject("TruckWorldHpBar");
            root.transform.SetParent(_arenaRoot.transform, false);
            _truckWorldHpRoot = root.transform;

            var frameGo = new GameObject("Frame");
            frameGo.transform.SetParent(root.transform, false);
            frameGo.transform.localScale = new Vector3(barW, barH, 1f);
            var frameSr = frameGo.AddComponent<SpriteRenderer>();
            frameSr.sprite = _barCenterSprite;
            frameSr.color = new Color32(12, 14, 22, 236);
            frameSr.sortingOrder = 9740;

            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(root.transform, false);
            trackGo.transform.localScale = new Vector3(_truckWorldHpInnerW, innerH, 1f);
            var trackSr = trackGo.AddComponent<SpriteRenderer>();
            trackSr.sprite = _barCenterSprite;
            trackSr.color = new Color32(42, 22, 24, 220);
            trackSr.sortingOrder = 9741;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(root.transform, false);
            fillGo.transform.localPosition = new Vector3(-_truckWorldHpInnerW * 0.5f, 0f, 0f);
            fillGo.transform.localScale = new Vector3(_truckWorldHpInnerW, innerH, 1f);
            _truckWorldHpFillTr = fillGo.transform;
            _truckWorldHpFillSr = fillGo.AddComponent<SpriteRenderer>();
            _truckWorldHpFillSr.sprite = _barLeftSprite;
            _truckWorldHpFillSr.color = new Color32(66, 222, 108, 255);
            _truckWorldHpFillSr.sortingOrder = 9742;

            root.SetActive(false);
        }

        static Transform CreateChildMod(Transform parent, string name, Sprite sp, Vector3 localPos, float scale)
        {
            if (sp == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            return go.transform;
        }

        void SpawnExtractionGate(float uCenter, float vCenter, float dirU)
        {
            Vector2 pos = ForestCityVectorVfx.Iso(uCenter, vCenter);
            Vector2 gantryPos = ForestCityVectorVfx.Iso(uCenter + dirU * 1.45f, vCenter) + new Vector2(0f, 0.25f);
            var go = new GameObject("ExtractionGate");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = gantryPos;
            go.transform.localScale = new Vector3(1.30f, 1.30f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("city_extract_gate", () => ForestArt.Get("road_gate", ForestPlaceholderArt.Tent));
            sr.sortingOrder = Mathf.RoundToInt(-gantryPos.y * 100f);
            _spawnedStatic.Add(go);

            // 地面 3 组递进闪烁公路导流箭头 `>>>` + 进闸才亮起的绿色车位走线（彻底砍掉大绿圈与绿光墙！）
            var chevStrip = new ForestCityVectorVfx.IsoHighwayChevronStrip(_arenaRoot.transform, "ExtractChevrons_" + _extractGatePositions.Count,
                uCenter, vCenter, dirU, -9890);
            _spawnedStatic.Add(chevStrip.Root.gameObject);

            _extractGatePositions.Add(pos);
            _extractChevrons.Add(chevStrip);
        }

        void SpawnScavengePoi(int idx, int tier, string title, string bldgKey,
            Vector2 bldgIso, Vector2 bayIso, float halfU, float halfV, float zoneRadius, float dur, int stages,
            SurvRes mainR, int mainA, SurvRes subR, int subA, int bpAmt, int chipAmt)
        {
            Vector2 bldgPos = ForestCityVectorVfx.Iso(bldgIso.x, bldgIso.y) + new Vector2(0f, tier == 2 ? 0f : 0.14f);
            Vector2 ringWorldPos = ForestCityVectorVfx.Iso(bayIso.x, bayIso.y);

            var root = new GameObject("POI_" + idx + "_" + title);
            root.transform.SetParent(_arenaRoot.transform, false);
            root.transform.localPosition = bldgPos;
            _spawnedStatic.Add(root);

            // 1. 统一左上阳光向右下斜投的赛璐璐建筑投影（加深接地浓影，且敞开式加油岛移除对称“双翼碎砖”贴片！）
            float shRx = tier == 2 ? 2.38f : (tier == 1 ? 2.52f : 2.18f);
            var bSh = ForestCityVectorVfx.BuildSoftGlowEllipse(root.transform, "BldgShadow", shRx, shRx * 0.50f, new Color(0.11f, 0.17f, 0.28f, 0.40f), -9560, additive: false);
            bSh.transform.localPosition = new Vector3(0.32f, -0.64f, 0f);
            bSh.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);

            if (tier != 2 && bldgKey != "city_poi_gas")
            {
                Sprite apronSp = ForestArt.Get("city_decal_rubble_apron", null);
                if (apronSp != null)
                {
                    var apGo = new GameObject("WallRubbleApron_Asym");
                    apGo.transform.SetParent(root.transform, false);
                    apGo.transform.localPosition = new Vector3((idx % 2 == 0 ? -0.92f : 0.92f), -0.68f, 0f);
                    apGo.transform.localScale = new Vector3(0.96f, 0.88f, 1f);
                    var apSr = apGo.AddComponent<SpriteRenderer>();
                    apSr.sprite = apronSp;
                    apSr.flipX = (idx % 2 == 0);
                    apSr.color = new Color(0.84f, 0.87f, 0.92f, 0.88f);
                    apSr.sortingOrder = -9550;
                }
            }

            var bGo = new GameObject("Building");
            bGo.transform.SetParent(root.transform, false);
            // 进一步拉开建筑与战车的宏伟体量比（加油岛/便利亭放大至 1.88x，主力商铺 1.94x）！
            float bScale = tier == 2 ? 1.72f : (tier == 1 ? 1.94f : 1.88f);
            bGo.transform.localScale = new Vector3(bScale, bScale, 1f);
            var bSr = bGo.AddComponent<SpriteRenderer>();
            bSr.sprite = ForestArt.Get(bldgKey, () => ForestArt.Get("city_market", ForestPlaceholderArt.Tent));
            bSr.sortingOrder = Mathf.RoundToInt(-bldgPos.y * 100f);

            // 建筑实心等距矩形碰撞盒（平滑滑动不穿墙）
            float halfFoot = tier == 2 ? 1.25f : (tier == 1 ? 1.32f : 1.08f);
            _solidRects.Add(new IsoSolidRect
            {
                u0 = bldgIso.x - halfFoot,
                u1 = bldgIso.x + halfFoot,
                v0 = bldgIso.y - halfFoot,
                v1 = bldgIso.y + halfFoot,
            });
            _solidBlockers.Add(bldgPos);

            // 高精致手绘美漫战术装卸区（青白铆钉钢角 / 金库炽红金钢角 + 4 盏 2.5D 立体便携信标灯桩！）
            Color bracketCol = tier == 2
                ? new Color(0.96f, 0.30f, 0.24f, 1f)
                : new Color(0.24f, 0.92f, 0.76f, 1f);
            var bayWidget = new ForestCityVectorVfx.IsoParkingBayWidget(_arenaRoot.transform, "PoiBayWidget_" + idx,
                bayIso.x, bayIso.y, halfU, halfV, bracketCol, 1, -9880, isExtractGate: false);
            _spawnedStatic.Add(bayWidget.Root.gameObject);

            _pois.Add(new ScavengePoi
            {
                index = idx,
                tier = tier,
                title = title,
                pos = ringWorldPos,
                bldgPos = bldgPos,
                radius = zoneRadius,
                duration = dur,
                stages = Mathf.Max(1, stages),
                mainRes = mainR,
                mainAmt = mainA,
                subRes = subR,
                subAmt = subA,
                blueprintAmt = bpAmt,
                chipAmt = chipAmt,
                rootTr = root.transform,
                bayWidget = bayWidget,
            });
        }

        void SpawnOverclockPod(Vector2 pos)
        {
            var go = new GameObject("OverclockSupplyPod");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("city_overclock_pod", () => ForestArt.Get("city_gold_airdrop", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f) + 6;

            // 仅保留贴地深色投影（彻底砍掉脚底青色大光圈！）
            var sh = ForestCityVectorVfx.BuildSoftGlowEllipse(go.transform, "PodShadow", 0.56f, 0.28f, new Color(0f, 0f, 0f, 0.45f), -9560, additive: false);
            sh.transform.localPosition = new Vector3(0f, -0.28f, 0f);

            _overclockPods.Add(new OverclockPodPickup
            {
                tr = go.transform,
                pos = pos,
                phase = (float)_rng.NextDouble() * 6.28f,
            });
        }

        void SpawnDestructibleBarricade(Vector2 pos, int reqTier)
        {
            var go = new GameObject("CityBarricade_T" + reqTier);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            string key = reqTier >= 3 ? "city_barricade_concrete" : "city_barricade_wire";
            sr.sprite = ForestArt.Get(key, () => ForestArt.Get("barricade", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);
            _barricades.Add(new DestructibleBarricade
            {
                tr = go.transform,
                pos = pos,
                reqRamTier = reqTier,
                hp = reqTier * 95f,
            });
        }

        void SpawnGroundHazard(Vector2 pos, bool isToxic)
        {
            var go = new GameObject(isToxic ? "BiohazardFogPool" : "OilSlickPool");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(isToxic ? 1.55f : 1.32f, isToxic ? 0.95f : 0.80f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(isToxic ? "city_hazard_toxic" : "city_hazard_oil", ForestPlaceholderArt.FogBlob);
            sr.color = isToxic ? new Color(1f, 1f, 1f, 0.84f) : new Color(1f, 1f, 1f, 0.88f);
            sr.sortingOrder = -9620;
            _spawnedStatic.Add(go);
            _hazards.Add(new GroundHazard
            {
                tr = go.transform,
                pos = pos,
                radius = isToxic ? 1.85f : 1.45f,
                isToxic = isToxic,
            });
        }

        void SpawnStaticProp(string key, Vector2 pos, float scale, bool addBlocker, bool flip = false)
        {
            Sprite sp = ForestArt.Get(key, null);
            if (sp == null) return;
            var go = new GameObject("Prop_" + key);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.flipX = flip;
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);
            // 加深街景道具落地投影（alpha 0.68），让废车/垃圾箱彻底咬住水泥路面不漂浮！
            var sh = ForestCityVectorVfx.BuildSoftGlowEllipse(go.transform, "PropShadow", 0.94f, 0.46f, new Color(0.11f, 0.17f, 0.28f, 0.36f), -9580, additive: false);
            sh.transform.localPosition = new Vector3(0.16f, -0.32f, 0f);
            sh.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            _spawnedStatic.Add(go);
            if (addBlocker) _solidBlockers.Add(pos);
        }

        Vector2 PickOpenRoadSpot(bool avoidSpawn)
        {
            Vector2 spawnPos = ForestCityVectorVfx.Iso(-18.5f, 0.0f);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float u, v;
                int lane = _rng.Next(0, 4);
                if (lane == 0) { u = ((float)_rng.NextDouble() * 2f - 1f) * 18.0f; v = ((float)_rng.NextDouble() * 2f - 1f) * 2.5f; }
                else if (lane == 1) { v = ((float)_rng.NextDouble() * 2f - 1f) * 18.0f; u = ((float)_rng.NextDouble() * 2f - 1f) * 2.5f; }
                else if (lane == 2) { u = ((float)_rng.NextDouble() * 2f - 1f) * 18.0f; v = (_rng.Next(0, 2) == 0 ? 19.0f : -19.0f); }
                else { v = ((float)_rng.NextDouble() * 2f - 1f) * 18.0f; u = (_rng.Next(0, 2) == 0 ? 19.0f : -19.0f); }

                Vector2 cand = ForestCityVectorVfx.Iso(u, v);
                if (avoidSpawn && Vector2.Distance(cand, spawnPos) < 4.2f) continue;
                bool ok = true;
                for (int b = 0; b < _solidBlockers.Count; b++)
                    if (Vector2.Distance(cand, _solidBlockers[b]) < 1.9f) { ok = false; break; }
                if (ok) return cand;
            }
            return ForestCityVectorVfx.Iso(3.5f, 1.2f);
        }

        void SpawnZoneExclusiveLandmarks(int zIdx)
        {
            if (zIdx == 0)
            {
                // Z1 盘山公路加油站（方案B 生态侵蚀盘山废城）：侧翻生锈油罐车残骸 + 外环翠绿荒野树林无缝衔接主界面营地！
                Vector2[] tankers = { new Vector2(-8.4f, 5.8f), new Vector2(5.8f, -6.4f), new Vector2(15.6f, 6.2f) };
                for (int i = 0; i < tankers.Length; i++)
                    SpawnStaticProp("city_prop_tanker_wreck", ForestCityVectorVfx.Iso(tankers[i].x, tankers[i].y) + new Vector2(0f, 0.20f), 1.48f, addBlocker: true, flip: (i == 1));

                Vector2[] ecoTrees =
                {
                    new Vector2(-16.2f, 7.8f), new Vector2(-11.8f, 9.2f), new Vector2(-6.2f, 10.6f),
                    new Vector2(-17.8f, 11.4f), new Vector2(6.8f, 10.4f), new Vector2(14.2f, 9.6f),
                    new Vector2(-15.6f, -7.8f), new Vector2(-9.2f, -9.8f), new Vector2(8.6f, -9.8f), new Vector2(15.6f, -8.4f),
                };
                for (int i = 0; i < ecoTrees.Length; i++)
                {
                    string tk = "tree_" + (i % 4);
                    SpawnStaticProp(tk, ForestCityVectorVfx.Iso(ecoTrees[i].x, ecoTrees[i].y) + new Vector2(0f, 0.16f), 1.08f + (i % 2) * 0.14f, addBlocker: false, flip: (i % 2 == 1));
                }
                Vector2[] ecoBushes =
                {
                    new Vector2(-15.4f, 5.2f), new Vector2(-12.2f, 5.0f), new Vector2(-7.8f, 5.4f),
                    new Vector2(-5.4f, 5.8f), new Vector2(6.4f, 5.4f),
                    new Vector2(-14.2f, -5.2f), new Vector2(-10.6f, -5.6f), new Vector2(11.4f, -5.6f),
                };
                for (int i = 0; i < ecoBushes.Length; i++)
                    SpawnStaticProp("prop_berry_bush", ForestCityVectorVfx.Iso(ecoBushes[i].x, ecoBushes[i].y) + new Vector2(0f, 0.16f), 0.72f, addBlocker: false, flip: (i % 2 == 1));
            }
            else if (zIdx == 1)
            {
                // Z2 旧城商业步行街（方案A 晴日冷灰破败商业街）：中央残破喷泉环岛 + 街角地标！
                Vector2[] fountains = { new Vector2(0.0f, 0.0f), new Vector2(-9.2f, 9.2f), new Vector2(9.2f, -9.2f) };
                for (int i = 0; i < fountains.Length; i++)
                {
                    Vector2 wp = ForestCityVectorVfx.Iso(fountains[i].x, fountains[i].y) + new Vector2(0f, 0.22f);
                    SpawnStaticProp("city_prop_neon_fountain", wp, i == 0 ? 1.56f : 1.24f, addBlocker: true, flip: (i == 2));
                }
            }
            else if (zIdx == 2)
            {
                // Z3 五金重工汽修区：重工蓝钢集装箱堆场排布平行工业走廊！
                Vector2[] containers =
                {
                    new Vector2(-9.6f, 6.2f), new Vector2(-9.6f, -6.2f),
                    new Vector2(6.2f, 6.2f), new Vector2(6.2f, -6.2f),
                    new Vector2(13.2f, -9.8f),
                };
                for (int i = 0; i < containers.Length; i++)
                    SpawnStaticProp("city_prop_cargo_container", ForestCityVectorVfx.Iso(containers[i].x, containers[i].y) + new Vector2(0f, 0.22f), 1.42f, addBlocker: true, flip: (i % 2 == 1));
            }
            else if (zIdx == 3)
            {
                // Z4 中心急诊疫病区：应急生化隔离医疗帐篷阵！
                Vector2[] tents =
                {
                    new Vector2(-7.8f, 7.6f), new Vector2(7.6f, 7.6f),
                    new Vector2(-7.8f, -7.6f), new Vector2(7.6f, -7.6f),
                };
                for (int i = 0; i < tents.Length; i++)
                    SpawnStaticProp("city_prop_med_tent", ForestCityVectorVfx.Iso(tents[i].x, tents[i].y) + new Vector2(0f, 0.20f), 1.48f, addBlocker: true, flip: (i % 2 == 1));
            }
            else
            {
                // Z5 军方防卫物资总库：三道防线军用雷达哨塔 + 猩红警戒探照光！
                Vector2[] towers =
                {
                    new Vector2(-6.2f, 5.4f), new Vector2(-6.2f, -5.4f),
                    new Vector2(5.2f, 5.8f), new Vector2(12.4f, -5.8f),
                };
                for (int i = 0; i < towers.Length; i++)
                {
                    Vector2 wp = ForestCityVectorVfx.Iso(towers[i].x, towers[i].y) + new Vector2(0f, 0.24f);
                    SpawnStaticProp("city_prop_mil_radar", wp, 1.54f, addBlocker: true, flip: (i % 2 == 1));
                    var rGlow = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "RadarAlertGlow_" + i, 2.2f, 1.1f, new Color(1f, 0.22f, 0.22f, 0.28f), -9815, additive: true);
                    rGlow.transform.localPosition = wp + new Vector2(0f, -0.35f);
                    _spawnedStatic.Add(rGlow.gameObject);
                }
            }
        }

        void SpawnRareThemedCrates(int zIdx)
        {
            // 1. 外环基础散落箱（仅 2 个，普通木箱，让玩家感到外环偏基础）
            SpawnLooseCrate(ForestCityVectorVfx.Iso(-14.6f, 1.4f), 0);
            SpawnLooseCrate(ForestCityVectorVfx.Iso(-11.2f, -8.4f), 1);

            // 2. 中环区域特色稀有箱（2 个，带醒目底光与高辨识度专属箱体美术！）
            string midKey = zIdx == 0 ? "city_crate_fuel_drum"
                          : (zIdx == 3 ? "city_crate_bio_cooler" : "city_crate_chip_vault");
            Color midGlow = zIdx == 0 ? new Color(1f, 0.48f, 0.20f, 0.50f)
                          : (zIdx == 3 ? new Color(0.32f, 1f, 0.56f, 0.50f) : new Color(0.28f, 0.92f, 1f, 0.52f));
            SpawnRareCrate(ForestCityVectorVfx.Iso(-1.2f, -8.8f), midKey, midGlow,
                zIdx == 3 ? SurvRes.Herb : SurvRes.Parts, 3 + zIdx, SurvRes.Scrap, 8 + zIdx * 2, cargoW: 6);
            SpawnRareCrate(ForestCityVectorVfx.Iso(3.4f, 9.6f), midKey, midGlow,
                SurvRes.Parts, 3 + zIdx, SurvRes.MutantChip, 1, cargoW: 6);

            // 3. 深区高危军用加密手提箱（2 个，位于高危深处，必出蓝图/变异芯片/零件！）
            Color deepGlow = new Color(1f, 0.84f, 0.24f, 0.58f);
            SpawnRareCrate(ForestCityVectorVfx.Iso(11.6f, 8.8f), "city_crate_mil_case", deepGlow,
                SurvRes.Blueprint, 1, SurvRes.Parts, 4 + zIdx, cargoW: 8);
            SpawnRareCrate(ForestCityVectorVfx.Iso(16.4f, -6.4f), "city_crate_mil_case", deepGlow,
                SurvRes.MutantChip, 1 + zIdx / 2, SurvRes.HeroMedal, 1, cargoW: 8);
        }

        void SpawnRareCrate(Vector2 pos, string spriteKey, Color glowCol, SurvRes resA, int amtA, SurvRes resB, int amtB, int cargoW)
        {
            var go = new GameObject("RareCrate_" + spriteKey);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.84f, 0.84f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(spriteKey, () => ForestArt.Get("city_crate_med", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f) + 2;

            var glow = ForestCityVectorVfx.BuildSoftGlowEllipse(go.transform, "RareGlow", 0.72f, 0.36f, glowCol, -9540, additive: true);
            glow.transform.localPosition = new Vector3(0f, -0.18f, 0f);

            _loots.Add(new StreetLoot
            {
                tr = go.transform,
                resA = resA,
                amtA = amtA,
                resB = resB,
                amtB = amtB,
                cargoWeight = cargoW,
            });
        }

        void SpawnLooseCrate(Vector2 pos, int idx)
        {
            int kind = idx % 3;
            string key = kind == 0 ? "city_crate_food" : (kind == 1 ? "city_crate_scrap" : "city_crate_med");
            var go = new GameObject("StreetCrate_" + idx);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.72f, 0.72f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(key, () => ForestArt.Get("loot_pile", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);

            var loot = new StreetLoot { tr = go.transform, cargoWeight = 4 };
            if (kind == 0) { loot.resA = SurvRes.Cloth; loot.amtA = 2; loot.resB = SurvRes.Water; loot.amtB = 2; }
            else if (kind == 1) { loot.resA = SurvRes.Scrap; loot.amtA = 4; }
            else { loot.resA = SurvRes.Parts; loot.amtA = 1; loot.resB = SurvRes.Herb; loot.amtB = 2; }
            _loots.Add(loot);
        }

        public void SpawnRandomSkillOrb(Vector2 pos)
        {
            if (_orbs.Count >= 9) return;
            CitySkillOrbKind kind = ActiveBeaconPool[_rng.Next(0, ActiveBeaconPool.Length)];
            SpawnSkillOrbOfKind(kind, pos);
        }

        public void SpawnSkillOrbOfKind(CitySkillOrbKind kind, Vector2 pos)
        {
            Sprite iconSp = ForestArt.Get(ForestSurvivalSim.GetSkillOrbSpriteKey(kind), () => ForestArt.Get("ico_nitro", ForestPlaceholderArt.LogPile));
            int sortOrder = Mathf.RoundToInt(-pos.y * 100f) + 6;
            // 升级为 3D 等距立体金属底座 + 羽化能量光柱 + 紧凑全息悬浮图标（彻底消灭平面圆贴纸感！）
            var beacon = new ForestCityVectorVfx.SkillBeaconWidget(_arenaRoot.transform, "SkillBeacon_" + kind, GetOrbThemeColor(kind), iconSp, sortOrder);
            beacon.Root.localPosition = pos;

            _orbs.Add(new SkillOrbPickup
            {
                kind = kind,
                tr = beacon.Root,
                beacon = beacon,
                pos = pos,
                life = 30f,
                phase = (float)_rng.NextDouble() * 6.28f,
            });
        }

        static Color GetOrbThemeColor(CitySkillOrbKind k)
        {
            switch (k)
            {
                case CitySkillOrbKind.TeslaStorm: return new Color(0.24f, 0.94f, 1f, 0.95f);
                case CitySkillOrbKind.RicochetSaw: return new Color(1f, 0.45f, 0.22f, 0.95f);
                case CitySkillOrbKind.HellfireTrail: return new Color(1f, 0.36f, 0.14f, 0.95f);
                case CitySkillOrbKind.CryoNova: return new Color(0.42f, 0.88f, 1f, 0.95f);
                case CitySkillOrbKind.GoldDozer: return new Color(1f, 0.86f, 0.20f, 0.95f);
                case CitySkillOrbKind.DroneBarrage: return new Color(1f, 0.62f, 0.22f, 0.95f);
                case CitySkillOrbKind.GravityVortex: return new Color(0.72f, 0.34f, 1f, 0.95f);
                default: return new Color(0.32f, 1f, 0.56f, 0.95f);
            }
        }

        StreetZombie SpawnStreetZombie(Vector2 pos, int idx, bool isBoss)
        {
            int tier = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            float uPos = ForestCityVectorVfx.WorldToIso(pos).x;
            bool inMidOrDeep = uPos >= -7.5f;

            // 中/深区按战区生态引入差异化精英（酸液喷吐、红线冲锋、烈焰消防、防化电磁）与专属区域 Boss！
            bool spitter = !isBoss && inMidOrDeep && ((tier == 3 && idx % 5 == 0) || (idx % 9 == 4));
            bool charger = !isBoss && !spitter && inMidOrDeep && ((tier >= 2 && idx % 8 == 5) || (uPos >= 7.5f && idx % 7 == 6));
            bool pyro = !isBoss && !spitter && !charger && inMidOrDeep && (tier == 0 || tier == 2) && (idx % 6 == 2);
            bool hazmat = !isBoss && !spitter && !charger && !pyro && inMidOrDeep && tier >= 3 && (idx % 6 == 3);
            bool runner = !isBoss && !spitter && !charger && !pyro && !hazmat && (idx % 4 == 1);
            bool armored = !isBoss && !spitter && !charger && !pyro && !hazmat && !runner && (tier >= 1 || uPos >= 7.5f) && (idx % 5 == 2);
            bool boomer = !isBoss && !spitter && !charger && !pyro && !hazmat && !runner && !armored && (tier >= 1 || uPos >= 7.5f) && (idx % 6 == 3);

            ZombieRoleKind role = isBoss
                                ? (tier == 0 ? ZombieRoleKind.BossButcher
                                : (tier == 3 ? ZombieRoleKind.BossBio
                                : ((tier == 2 || tier >= 4) ? ZombieRoleKind.ArmoredMechBoss : ZombieRoleKind.MutantBoss)))
                                : (spitter ? ZombieRoleKind.AcidSpitter
                                : (charger ? ZombieRoleKind.FuryCharger
                                : (pyro ? ZombieRoleKind.PyroFirefighter
                                : (hazmat ? ZombieRoleKind.HazmatElite
                                : (boomer ? ZombieRoleKind.BioBoomer
                                : (armored ? ZombieRoleKind.RiotArmored
                                : (runner ? ZombieRoleKind.Runner : ZombieRoleKind.Shambler)))))));

            var puppet = new ForestZombiePuppet(_arenaRoot.transform, role, idx);
            puppet.Root.localPosition = pos;

            // 精致窄圆润世界血条：普通怪满血默认隐藏、受伤才轻盈浮现；精英（防暴/毒胖/酸液/冲锋/烈焰/防化）与尸王常驻显示！
            bool isElite = armored || boomer || spitter || charger || pyro || hazmat;
            float barW = isBoss ? 1.18f : (isElite ? 0.64f : 0.46f);
            float barH = isBoss ? 0.138f : (isElite ? 0.088f : 0.074f);
            float innerW = barW - 0.036f;
            float innerH = barH - 0.032f;

            var hpRootGo = new GameObject("ZombieHpBar");
            hpRootGo.transform.SetParent(_arenaRoot.transform, false);
            hpRootGo.transform.localPosition = pos + new Vector2(0f, isBoss ? 1.56f : 0.90f);

            var frameGo = new GameObject("Frame");
            frameGo.transform.SetParent(hpRootGo.transform, false);
            frameGo.transform.localScale = new Vector3(barW, barH, 1f);
            var frameSr = frameGo.AddComponent<SpriteRenderer>();
            frameSr.sprite = _barCenterSprite;
            frameSr.color = new Color32(14, 16, 24, 228);
            frameSr.sortingOrder = 9700;

            var trackGo = new GameObject("Track");
            trackGo.transform.SetParent(hpRootGo.transform, false);
            trackGo.transform.localScale = new Vector3(innerW, innerH, 1f);
            var trackSr = trackGo.AddComponent<SpriteRenderer>();
            trackSr.sprite = _barCenterSprite;
            trackSr.color = new Color32(42, 24, 28, 215);
            trackSr.sortingOrder = 9701;

            var lagGo = new GameObject("LagFill");
            lagGo.transform.SetParent(hpRootGo.transform, false);
            lagGo.transform.localPosition = new Vector3(-innerW * 0.5f, 0f, 0f);
            lagGo.transform.localScale = new Vector3(innerW, innerH, 1f);
            var lagSr = lagGo.AddComponent<SpriteRenderer>();
            lagSr.sprite = _barLeftSprite;
            lagSr.color = new Color32(255, 248, 226, 242);
            lagSr.sortingOrder = 9702;

            var fillGo = new GameObject("HpFill");
            fillGo.transform.SetParent(hpRootGo.transform, false);
            fillGo.transform.localPosition = new Vector3(-innerW * 0.5f, 0f, 0f);
            fillGo.transform.localScale = new Vector3(innerW, innerH, 1f);
            var fillSr = fillGo.AddComponent<SpriteRenderer>();
            fillSr.sprite = _barLeftSprite;
            fillSr.color = isBoss ? (Color)new Color32(255, 46, 82, 255)
                         : (pyro ? (Color)new Color32(255, 134, 34, 255)
                         : (hazmat ? (Color)new Color32(54, 224, 255, 255)
                         : (spitter ? (Color)new Color32(82, 255, 118, 255)
                         : (charger ? (Color)new Color32(255, 110, 38, 255)
                         : (boomer ? (Color)new Color32(146, 255, 56, 255)
                         : (armored ? (Color)new Color32(255, 178, 44, 255) : (Color)new Color32(255, 76, 62, 255)))))));
            fillSr.sortingOrder = 9703;
            hpRootGo.SetActive(isBoss || isElite);

            Transform slamTargetTr = null;
            SpriteRenderer slamTargetSr = null;
            if (isBoss)
            {
                var stGo = new GameObject("BossSlamTargetReticle");
                stGo.transform.SetParent(_arenaRoot.transform, false);
                slamTargetTr = stGo.transform;
                slamTargetSr = stGo.AddComponent<SpriteRenderer>();
                slamTargetSr.sprite = ForestArt.Get("vfx_boss_slam_target", null);
                slamTargetSr.sortingOrder = -9240;
                stGo.SetActive(false);
            }

            Transform chargeLineTr = null;
            SpriteRenderer chargeLineSr = null;
            if (charger)
            {
                var clGo = new GameObject("ChargerTelegraphLane");
                clGo.transform.SetParent(_arenaRoot.transform, false);
                chargeLineTr = clGo.transform;
                chargeLineSr = clGo.AddComponent<SpriteRenderer>();
                chargeLineSr.sprite = _barLeftSprite;
                chargeLineSr.color = new Color(1f, 0.22f, 0.16f, 0.72f);
                chargeLineSr.sortingOrder = -9245;
                clGo.SetActive(false);
            }

            float depthHpMul = uPos >= 7.5f ? 2.15f : (uPos >= -7.5f ? 1.45f : 1.0f);
            float baseHp = isBoss ? (780f + tier * 380f)
                         : (charger ? (210f + tier * 85f)
                         : (hazmat ? (195f + tier * 80f)
                         : (pyro ? (168f + tier * 68f)
                         : (armored ? (175f + tier * 75f)
                         : (boomer ? (135f + tier * 55f)
                         : (spitter ? (96f + tier * 38f)
                         : (runner ? (62f + tier * 30f) : (85f + tier * 42f))))))));
            float hp = baseHp * (isBoss ? 1.0f : depthHpMul);
            float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
            float spd = isBoss ? 0.85f : (runner ? 1.72f : (charger ? 1.02f : (pyro ? 0.90f : (hazmat ? 0.78f : (spitter ? 0.92f : (armored ? 0.68f : 0.88f))))));

            var z = new StreetZombie
            {
                tr = puppet.Root,
                puppet = puppet,
                shadowTr = puppet.ShadowTransform,
                slamTargetTr = slamTargetTr,
                slamTargetSr = slamTargetSr,
                chargeLineTr = chargeLineTr,
                chargeLineSr = chargeLineSr,
                hpBarRoot = hpRootGo.transform,
                hpFillTr = fillGo.transform,
                hpLagTr = lagGo.transform,
                hpInnerW = innerW,
                hpLagRatio = 1f,
                isBoss = isBoss,
                isRunner = runner,
                isArmored = armored,
                isBoomer = boomer,
                isSpitter = spitter,
                isCharger = charger,
                isPyro = pyro,
                isHazmat = hazmat,
                baseScale = 1f,
                hp = hp,
                maxHp = hp,
                slamCd = 4.2f,
                specialCd = spitter ? (1.8f + (idx % 3) * 0.6f) : (2.4f + (idx % 3) * 0.7f),
                vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd,
                phase = idx * 0.9f,
            };
            _zombies.Add(z);
            return z;
        }

        // =====================================================================
        // 核心帧推进：驾驶手感、搜打撤读条、局内三选一、技能光球、战车与丧尸动态
        // =====================================================================
        public void Tick(float dt)
        {
            if (!IsRunning || IsSettling) return;

            // 战车血量归零后的 1.1s 慢镜头连续爆炸损毁演出（演出完毕后自动弹出「探索失败 · 极少兜底」结算！）
            if (_wreckCinematicTimer > 0f)
            {
                _wreckCinematicTimer -= dt;
                float slowDt = dt * 0.38f;
                if (_wreckBlastStep == 0 && _wreckCinematicTimer <= 0.72f)
                {
                    _wreckBlastStep = 1;
                    SpawnExplosionBurst(_truckPos + new Vector2(0.32f, 0.28f), new Color(1f, 0.44f, 0.14f, 1f), 1.18f);
                    AddTrauma(0.62f);
                }
                else if (_wreckBlastStep == 1 && _wreckCinematicTimer <= 0.34f)
                {
                    _wreckBlastStep = 2;
                    SpawnExplosionBurst(_truckPos + new Vector2(-0.28f, 0.42f), new Color(1f, 0.30f, 0.10f, 1f), 1.38f);
                    AddTrauma(0.75f);
                }
                _isoVel = Vector2.Lerp(_isoVel, Vector2.zero, Mathf.Min(1f, dt * 6f));
                _truckVel = ForestCityVectorVfx.Iso(_isoVel.x, _isoVel.y);
                SyncTruckVisual(slowDt);
                TickVfxPools(slowDt);
                TickWeatherMotes(slowDt);
                UpdateDynamicCamera(dt, false);
                if (_wreckCinematicTimer <= 0f)
                    TriggerEmergencyEjectSettlement("战车装甲爆炸损毁！探索失败，稀有蓝图/芯片全损，仅抢救回极少量保底残骸", isWreckedFailure: true);
                return;
            }

            if (IsPausedForOverclock)
            {
                if (AutoPilot)
                {
                    _autoOverclockPickDelay -= dt;
                    if (_autoOverclockPickDelay <= 0f)
                        ApplyOverclockChoice(0);
                }
                return;
            }
            if (IsPausedForStats) return;

            RunElapsedSec += dt;
            Buffs.Tick(dt);
            if (_nitroAutoThrustTimer > 0f) _nitroAutoThrustTimer = Mathf.Max(0f, _nitroAutoThrustTimer - dt);

            if (_hitStopCooldown > 0f) _hitStopCooldown = Mathf.Max(0f, _hitStopCooldown - dt);
            if (_wallSparkCd > 0f) _wallSparkCd = Mathf.Max(0f, _wallSparkCd - dt);
            if (_hitStopTimer > 0f)
            {
                _hitStopTimer = Mathf.Max(0f, _hitStopTimer - dt);
                UpdateDynamicCamera(dt, NitroActiveTimer > 0f || _goldDozerTimer > 0f);
                return;
            }

            if (NitroCooldown > 0f) NitroCooldown = Mathf.Max(0f, NitroCooldown - dt);
            if (NitroActiveTimer > 0f) NitroActiveTimer = Mathf.Max(0f, NitroActiveTimer - dt);
            if (LeaderSkillCooldown > 0f) LeaderSkillCooldown = Mathf.Max(0f, LeaderSkillCooldown - dt);
            if (SalvoOverdriveTimer > 0f) SalvoOverdriveTimer = Mathf.Max(0f, SalvoOverdriveTimer - dt);
            if (ShieldImmuneTimer > 0f) ShieldImmuneTimer = Mathf.Max(0f, ShieldImmuneTimer - dt);
            if (_truckHitFlash > 0f) _truckHitFlash = Mathf.Max(0f, _truckHitFlash - dt);
            if (_turretRecoil > 0f) _turretRecoil = Mathf.Max(0f, _turretRecoil - dt * 6.5f);
            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= dt;
                if (_muzzleFlashTr != null && _muzzleFlashTimer <= 0f) _muzzleFlashTr.gameObject.SetActive(false);
            }

            if (KillStreakTimer > 0f)
            {
                KillStreakTimer -= dt;
                if (KillStreakTimer <= 0f) KillStreak = 0;
            }

            if (OrbComboTimer > 0f)
            {
                OrbComboTimer -= dt;
                if (OrbComboTimer <= 0f) OrbComboCount = 0;
            }

            // 1. 计算驾驶方向（原地点击氮气冲撞时自动沿车头朝向强力前冲 0.72s！）
            Vector2 desiredDir = _joyInput;
            if (AutoPilot && desiredDir.sqrMagnitude < 0.02f)
                desiredDir = ComputeAutoPilotDirection();
            if (desiredDir.sqrMagnitude < 0.05f && _nitroAutoThrustTimer > 0f)
                desiredDir = _truckFacing;

            bool nitroOn = NitroActiveTimer > 0f || _goldDozerTimer > 0f;

            // 检查地面机油与毒雾
            InOilSlickNow = false;
            InToxicHazardNow = false;
            for (int i = 0; i < _hazards.Count; i++)
            {
                GroundHazard hz = _hazards[i];
                if (Vector2.Distance(_truckPos, hz.pos) <= hz.radius)
                {
                    if (hz.isToxic) InToxicHazardNow = true;
                    else if (!Stats.OilSlipImmune) InOilSlickNow = true;
                }
            }

            // 同步条件型 Buff / Debuff 并按需重算单一数值真源（60FPS 零分配！）
            HeroSpec coForBuff = _sim.GetActiveCoDriverHero();
            Buffs.SetCondition(CityBuffId.IronGuardBastion, ActivePoi != null && coForBuff != null && coForBuff.faction == HeroFaction.IronGuard);
            Buffs.SetCondition(CityBuffId.ToxicHazard, InToxicHazardNow && Stats.HazardResistPct < 100);
            Buffs.SetCondition(CityBuffId.OilSlick, InOilSlickNow && !nitroOn);
            Buffs.SetCondition(CityBuffId.OrbOverdrive, OrbComboCount >= 2, OrbComboCount);

            if (Buffs.IsDirty || ActivePoi != _lastStatsPoi || KillStreakScavengeBonusPct != _lastStatsStreakPct ||
                ClearedPoiCount != _lastStatsClearedPois || InOilSlickNow != _lastStatsOil || InToxicHazardNow != _lastStatsToxic)
            {
                RebuildCombatStats();
            }

            if (InToxicHazardNow)
            {
                _toxicDamageTick -= dt;
                if (_toxicDamageTick <= 0f)
                {
                    _toxicDamageTick = 0.85f;
                    int resist = Stats.HazardResistPct;
                    int need = CurrentSite != null ? Mathf.Max(45, CurrentSite.reqHazardResistPct) : 45;
                    if (resist < 100)
                    {
                        float rawTox = 16f * (1f - resist / 100f);
                        if (resist < need) rawTox *= 1.35f;
                        DamageTruckArmor(rawTox, ignoreZoneDr: true);
                        if (IsSettling) return;
                    }
                }
            }

            // 1. 2:1 等距真实地面空间的轮式漂移物理（移速完全由单一数值真源 Stats.MoveSpeed 控制！）
            Vector2 rawIsoInput = ForestCityVectorVfx.WorldToIso(desiredDir);
            float inputMag = Mathf.Clamp01(desiredDir.magnitude);
            Vector2 wantIsoDir = rawIsoInput.sqrMagnitude > 1e-4f ? rawIsoInput.normalized : Vector2.zero;

            float maxIsoSpeed = Stats.MoveSpeed;
            Vector2 prevVel = _truckVel;

            Vector2 isoFwd = new Vector2(Mathf.Cos(_isoHeadingDeg * Mathf.Deg2Rad), Mathf.Sin(_isoHeadingDeg * Mathf.Deg2Rad));
            Vector2 isoRight = new Vector2(-isoFwd.y, isoFwd.x);
            float vFwd = Vector2.Dot(_isoVel, isoFwd);
            float vLat = Vector2.Dot(_isoVel, isoRight);
            float absAngDiff = 0f;

            if (inputMag > 0.05f && wantIsoDir.sqrMagnitude > 0.01f)
            {
                float targetAng = Mathf.Atan2(wantIsoDir.y, wantIsoDir.x) * Mathf.Rad2Deg;
                float angDiff = Mathf.DeltaAngle(_isoHeadingDeg, targetAng);
                absAngDiff = Mathf.Abs(angDiff);
                float baseTurnRate = InOilSlickNow ? 210f : (nitroOn ? 390f : 445f);
                float lowSpeedBoost = Mathf.Lerp(1.22f, 1.0f, Mathf.Clamp01(_isoVel.magnitude / 2.6f));
                _isoHeadingDeg = Mathf.MoveTowardsAngle(_isoHeadingDeg, targetAng, baseTurnRate * lowSpeedBoost * dt);

                isoFwd = new Vector2(Mathf.Cos(_isoHeadingDeg * Mathf.Deg2Rad), Mathf.Sin(_isoHeadingDeg * Mathf.Deg2Rad));
                isoRight = new Vector2(-isoFwd.y, isoFwd.x);
                vFwd = Vector2.Dot(_isoVel, isoFwd);
                vLat = Vector2.Dot(_isoVel, isoRight);

                float align01 = Mathf.Clamp01(Mathf.Cos(angDiff * Mathf.Deg2Rad) * 0.5f + 0.5f);
                float targetFwd = maxIsoSpeed * inputMag * Mathf.Lerp(0.76f, 1.0f, align01);
                float accelRate = InOilSlickNow ? 7.5f : (nitroOn ? 24.5f : 17.5f);
                vFwd = Mathf.MoveTowards(vFwd, targetFwd, accelRate * dt);

                bool isDriftingTurn = absAngDiff > 36f && _isoVel.magnitude > 1.75f;
                float latGrip = InOilSlickNow ? 1.35f : (isDriftingTurn ? (nitroOn ? 2.55f : 3.15f) : 6.5f);
                vLat = Mathf.Lerp(vLat, 0f, Mathf.Min(1f, latGrip * dt));
            }
            else
            {
                float brakeRate = InOilSlickNow ? 5.2f : 14.5f;
                vFwd = Mathf.MoveTowards(vFwd, 0f, brakeRate * dt);
                vLat = Mathf.Lerp(vLat, 0f, Mathf.Min(1f, (InOilSlickNow ? 2.0f : 7.8f) * dt));
            }

            _isoVel = isoFwd * vFwd + isoRight * vLat;
            _driftIntensity01 = Mathf.Clamp01((Mathf.Abs(vLat) - 0.50f) / 2.15f);
            _truckVel = ForestCityVectorVfx.Iso(_isoVel.x, _isoVel.y);
            _truckFacing = ForestCityVectorVfx.Iso(isoFwd.x, isoFwd.y).normalized;
            ForestAudioManager.SetTruckEngineState(_isoVel.magnitude / Mathf.Max(0.1f, _sim.TruckMaxMoveSpeed * 0.92f), nitroOn);

            Vector2 prevPos = _truckPos;
            Vector2 isoPos = ForestCityVectorVfx.WorldToIso(_truckPos) + _isoVel * dt;

            // 等距边界与建筑 2:1 OBB 切向顺滑贴墙滑行（消除撞墙卡死，擦墙迸发橘色火花！）
            bool scrapedWall = false;
            if (isoPos.x < -IsoClamp) { isoPos.x = -IsoClamp; if (_isoVel.x < 0f) { _isoVel.x = 0f; scrapedWall = true; } }
            else if (isoPos.x > IsoClamp) { isoPos.x = IsoClamp; if (_isoVel.x > 0f) { _isoVel.x = 0f; scrapedWall = true; } }
            if (isoPos.y < -IsoClamp) { isoPos.y = -IsoClamp; if (_isoVel.y < 0f) { _isoVel.y = 0f; scrapedWall = true; } }
            else if (isoPos.y > IsoClamp) { isoPos.y = IsoClamp; if (_isoVel.y > 0f) { _isoVel.y = 0f; scrapedWall = true; } }

            for (int i = 0; i < _solidRects.Count; i++)
            {
                IsoSolidRect r = _solidRects[i];
                if (isoPos.x > r.u0 && isoPos.x < r.u1 && isoPos.y > r.v0 && isoPos.y < r.v1)
                {
                    float duL = isoPos.x - r.u0;
                    float duR = r.u1 - isoPos.x;
                    float dvD = isoPos.y - r.v0;
                    float dvU = r.v1 - isoPos.y;
                    float m = Mathf.Min(Mathf.Min(duL, duR), Mathf.Min(dvD, dvU));
                    if (m == duL) { isoPos.x = r.u0; if (_isoVel.x > 0f) { _isoVel.x = 0f; scrapedWall = true; } }
                    else if (m == duR) { isoPos.x = r.u1; if (_isoVel.x < 0f) { _isoVel.x = 0f; scrapedWall = true; } }
                    else if (m == dvD) { isoPos.y = r.v0; if (_isoVel.y > 0f) { _isoVel.y = 0f; scrapedWall = true; } }
                    else { isoPos.y = r.v1; if (_isoVel.y < 0f) { _isoVel.y = 0f; scrapedWall = true; } }
                }
            }
            _truckPos = ForestCityVectorVfx.Iso(isoPos.x, isoPos.y);

            // 街边抛锚车/垃圾箱切向顺滑偏转（保留切向速度不闷停！）
            for (int i = 0; i < _solidBlockers.Count; i++)
            {
                Vector2 delta = _truckPos - _solidBlockers[i];
                float d = delta.magnitude;
                if (d < 1.18f && d > 0.001f)
                {
                    Vector2 pushN = delta / d;
                    _truckPos = _solidBlockers[i] + pushN * 1.18f;
                    Vector2 isoN = ForestCityVectorVfx.WorldToIso(pushN).normalized;
                    float vn = Vector2.Dot(_isoVel, isoN);
                    if (vn < 0f)
                    {
                        _isoVel -= isoN * vn * 1.12f;
                        scrapedWall = true;
                    }
                }
            }
            _truckVel = ForestCityVectorVfx.Iso(_isoVel.x, _isoVel.y);

            if (scrapedWall && _isoVel.magnitude > 1.8f && _wallSparkCd <= 0f)
            {
                _wallSparkCd = 0.14f;
                SpawnHitSparks(_truckPos + new Vector2(0f, 0.22f), new Color(1f, 0.72f, 0.26f, 1f), 3);
                AddTrauma(0.10f);
            }

            // 真实路沿台阶上下坡反馈：开上/开下抬高混凝土人行道时同步抬升高度 + 一次悬挂颠簸微震与尘土！
            Vector2 finalIsoPos = ForestCityVectorVfx.WorldToIso(_truckPos);
            bool onSidewalk = IsOnRaisedSidewalk(finalIsoPos);
            _toonTruckRig?.SetCurbTargetLift(onSidewalk ? 0.14f : 0f);
            if (onSidewalk != _wasOnRaisedSidewalk)
            {
                _wasOnRaisedSidewalk = onSidewalk;
                if (_isoVel.magnitude > 0.45f)
                {
                    _toonTruckRig?.TriggerCurbBump(Mathf.Clamp(0.08f + _isoVel.magnitude * 0.014f, 0.08f, 0.15f));
                    AddTrauma(0.08f);
                    SpawnExhaustPuff(_truckPos + new Vector2(0f, -0.05f), 0.24f, new Color(0.78f, 0.76f, 0.72f, 0.42f));
                }
            }

            TickBarricadeCollisions(nitroOn);

            float lateralAccel = (_truckVel.x - prevVel.x) / Mathf.Max(0.001f, dt);
            _swayVel = Mathf.Lerp(_swayVel, Mathf.Clamp(-lateralAccel * 0.025f, -0.20f, 0.20f), dt * 8.5f);

            // 接地轮胎印记系统：直行留下浅淡连续双胎印+微尘，漂移/氮气升级为浓黑焦痕/烈焰尾迹！
            bool driftingOrBoost = _driftIntensity01 > 0.24f || nitroOn || InOilSlickNow;
            if (_isoVel.sqrMagnitude > 1.3f && driftingOrBoost)
            {
                _skidTick -= dt;
                if (_skidTick <= 0f)
                {
                    _skidTick = nitroOn ? 0.036f : 0.042f;
                    Color skidCol = nitroOn
                        ? new Color(1f, 0.52f, 0.14f, 0.62f)
                        : new Color(0.05f, 0.06f, 0.08f, Mathf.Lerp(0.36f, 0.62f, _driftIntensity01));
                    SpawnTwinSkidMarks(prevPos, _truckPos, skidCol);
                    if (_driftIntensity01 > 0.30f && !nitroOn)
                    {
                        Vector2 rearTire = _truckPos - _truckFacing * 0.72f + new Vector2(0f, 0.08f);
                        SpawnExhaustPuff(rearTire, 0.26f + _driftIntensity01 * 0.14f, new Color(0.92f, 0.94f, 0.96f, 0.48f));
                    }
                    if (nitroOn && RunMods.nitroFlameTrail)
                        SpawnFirePuddleAt(_truckPos - _truckFacing * 0.6f, 3.6f, 32f * Stats.TurretDamageMul);
                }
            }
            else if (_isoVel.magnitude > 0.85f)
            {
                _straightTrackTick -= dt;
                if (_straightTrackTick <= 0f)
                {
                    _straightTrackTick = 0.085f;
                    Color softTrack = onSidewalk
                        ? new Color(0.10f, 0.11f, 0.14f, 0.20f)
                        : new Color(0.04f, 0.05f, 0.07f, 0.22f);
                    SpawnTwinSkidMarks(prevPos, _truckPos, softTrack);
                }
            }

            // 2. 推进搜打撤据点、超频空投舱与撤离口
            TickScavengePois(dt);
            if (IsSettling || IsPausedForOverclock) return;
            TickOverclockPods(dt);
            if (IsPausedForOverclock) return;
            TickExtractionGates(dt);
            if (IsSettling) return;

            // 3. 推进四向战车、改装武器、技能光球、丧尸动态与所有粒子/矢量特效
            if (CurrentSite != null && CurrentSite.zoneIndex == 2)
            {
                _zoneArcTick += dt;
                if (_zoneArcTick >= 4.5f)
                {
                    _zoneArcTick = 0f;
                    StreetZombie target = FindBestTargetZombie(8.5f);
                    if (target != null && target.tr != null)
                    {
                        SpawnLightningBolt(_truckPos + new Vector2(0f, 0.45f), target.tr.localPosition + new Vector3(0f, 0.35f, 0f), new Color(0.38f, 0.92f, 1f, 1f), 0.22f);
                        ChainTeslaArc(target.tr.localPosition, 3, 65f + 22f * CurrentSite.zoneIndex, isCrit: false);
                    }
                }
            }
            SyncTruckVisual(dt);
            TickMountedWeaponsAndCoDriver(dt);
            TickSkillOrbsAndActiveEffects(dt);
            TickCityProjectiles(dt);
            TickLooseCratesAndBarrels(dt, nitroOn);
            if (IsSettling) return;
            TickZombies(dt, nitroOn);
            if (IsSettling) return;
            TickAmbientSpawns(dt);
            TickVfxPools(dt);
            TickWeatherMotes(dt);

            // 4. 电影级动态速度缩放 + 强前瞻构图 + Trauma² 定向震屏 + 氮气漫画速度线！
            UpdateDynamicCamera(dt, nitroOn);
        }

        float GetSafeCamAspect()
        {
            float a = (_cam != null && _cam.aspect > 0.1f)
                ? _cam.aspect
                : (Screen.width / Mathf.Max(1f, (float)Screen.height));
            return Mathf.Clamp(a, 0.42f, 1.0f);
        }

        public Vector2 GetCameraHalfExtentsWorld()
        {
            float ortho = _cam != null ? _cam.orthographicSize : _currentCamOrtho;
            float aspect = GetSafeCamAspect();
            return new Vector2(ortho * aspect, ortho);
        }

        float ComputeTargetOrthoSize(bool nitroOn)
        {
            float aspect = GetSafeCamAspect();
            float speed01 = Mathf.Clamp01(_isoVel.magnitude / 5.4f);
            if (WideCameraMode)
            {
                // Width-First 舒适中广角载具割草视距：锁定横向可见世界宽度 8.4~10.4u（车与丧尸增大 ~18%，兼顾大局观与清晰可读性！）
                float targetVisibleW = nitroOn
                    ? 10.4f
                    : ((ActivePoi != null && _isoVel.magnitude < 1.4f) ? 8.2f : Mathf.Lerp(8.6f, 9.6f, speed01));
                return Mathf.Clamp(targetVisibleW / (2f * aspect), 6.6f, 9.8f);
            }
            else
            {
                // 可选近景模式（便于近距离欣赏战车与 3D 丧尸细节，同样按 Width-First 避免全面屏过窄）
                float targetVisibleW = nitroOn
                    ? 7.2f
                    : ((ActivePoi != null && _isoVel.magnitude < 1.4f) ? 5.6f : Mathf.Lerp(6.0f, 6.8f, speed01));
                return Mathf.Clamp(targetVisibleW / (2f * aspect), 5.2f, 7.6f);
            }
        }

        void UpdateDynamicCamera(float dt, bool nitroOn)
        {
            if (_cam == null) return;

            _camTrauma = Mathf.Max(0f, _camTrauma - dt * 1.95f);
            _camKickOffset = Vector2.Lerp(_camKickOffset, Vector2.zero, Mathf.Min(1f, dt * 13.5f));

            float shakePow = _camTrauma * _camTrauma;
            float nx = (Mathf.PerlinNoise(Time.time * 28f, 1.3f) * 2f - 1f) * 0.48f * shakePow;
            float ny = (Mathf.PerlinNoise(4.7f, Time.time * 28f) * 2f - 1f) * 0.48f * shakePow;
            Vector3 shake = new Vector3(nx + _camKickOffset.x, ny + _camKickOffset.y, 0f);

            float targetOrtho = ComputeTargetOrthoSize(nitroOn);
            _currentCamOrtho = Mathf.Lerp(_currentCamOrtho, targetOrtho, Mathf.Min(1f, dt * 4.2f));
            _cam.orthographicSize = _currentCamOrtho;

            float leadScale = WideCameraMode ? 1.42f : 1.0f;
            Vector2 desiredLead = (_truckVel * 0.36f + _truckFacing * (0.58f + (nitroOn ? 0.68f : 0f))) * leadScale;
            desiredLead = Vector2.ClampMagnitude(desiredLead, WideCameraMode ? 3.15f : 2.20f);
            _camLeadOffset = Vector2.Lerp(_camLeadOffset, desiredLead, Mathf.Min(1f, dt * 4.8f));

            Vector3 targetCam = new Vector3(_truckPos.x + _camLeadOffset.x, _truckPos.y + 0.30f + _camLeadOffset.y, -20f) + shake;
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, targetCam, Mathf.Min(1f, dt * 9.5f));

            TickGroundNavStream(dt);

            if (_nitroSpeedLinesMr != null)
            {
                bool showLines = nitroOn || _isoVel.magnitude > 5.8f;
                if (_nitroSpeedLinesMr.gameObject.activeSelf != showLines)
                    _nitroSpeedLinesMr.gameObject.SetActive(showLines);
                if (showLines)
                {
                    float camMul = Mathf.Clamp(_currentCamOrtho / 5.40f, 1f, 2.2f);
                    float pulse = (0.96f + Mathf.Abs(Mathf.Sin(Time.time * 26f)) * 0.08f) * camMul;
                    _nitroSpeedLinesMr.transform.localScale = new Vector3(pulse, pulse, 1f);
                    if (_nitroSpeedLinesMr.sharedMaterial != null)
                        _nitroSpeedLinesMr.sharedMaterial.color = new Color(1f, 0.96f, 0.84f, nitroOn ? 0.56f : 0.28f);
                }
            }
        }

        static Sprite GetNavChevronSprite()
        {
            if (_navChevronSprite != null) return _navChevronSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[S * S];
            // 绘制清晰锐利向右（+X）的双层战术导引箭头（带深黑漫画外描边）
            for (int y = 0; y < S; y++)
            {
                float ny = (y - S * 0.5f) / (S * 0.44f);
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - S * 0.5f) / (S * 0.44f);
                    // 右指尖 chevron 距离场：x 在 [0.55 - |y|*0.85 - thick, 0.55 - |y|*0.85]
                    float front = 0.62f - Mathf.Abs(ny) * 0.88f;
                    float distFromBody = Mathf.Max(Mathf.Abs(ny) - 0.82f, Mathf.Max(nx - front, (front - 0.46f) - nx));
                    if (distFromBody <= 0f)
                        px[y * S + x] = new Color32(255, 255, 255, 245);
                    else if (distFromBody <= 0.14f)
                        px[y * S + x] = new Color32(16, 20, 28, 220);
                    else
                        px[y * S + x] = new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _navChevronSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 110f);
            _navChevronSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _navChevronSprite;
        }

        void BuildGroundNavStream()
        {
            _navChevronPool.Clear();
            Sprite sp = GetNavChevronSprite();
            for (int i = 0; i < 9; i++)
            {
                var go = new GameObject("GroundNavChevron_" + i);
                go.transform.SetParent(_arenaRoot.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingOrder = -9820;
                go.SetActive(false);
                _navChevronPool.Add(sr);
            }
        }

        void TickGroundNavStream(float dt)
        {
            if (_navChevronPool.Count == 0) return;
            GetNearestNavigationTargets(out Vector2? nearPoi, out _, out Vector2? nearGate, out bool gateRec);
            Vector2? target = gateRec ? nearGate : (nearPoi ?? nearGate);
            bool isGate = gateRec || (!nearPoi.HasValue && nearGate.HasValue);

            if (!target.HasValue || ActivePoi != null)
            {
                for (int i = 0; i < _navChevronPool.Count; i++)
                    if (_navChevronPool[i] != null && _navChevronPool[i].gameObject.activeSelf)
                        _navChevronPool[i].gameObject.SetActive(false);
                return;
            }

            Vector2 diff = target.Value - _truckPos;
            float totalDist = diff.magnitude;
            if (totalDist < 2.65f)
            {
                for (int i = 0; i < _navChevronPool.Count; i++)
                    if (_navChevronPool[i] != null && _navChevronPool[i].gameObject.activeSelf)
                        _navChevronPool[i].gameObject.SetActive(false);
                return;
            }

            Vector2 dir = diff / totalDist;
            float angDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float maxSpan = Mathf.Min(totalDist - 1.35f, WideCameraMode ? 7.8f : 4.6f);
            float startOff = 1.65f;
            int activeCnt = Mathf.Clamp(Mathf.FloorToInt(maxSpan / 0.92f), 2, _navChevronPool.Count);
            float flow = (Time.time * 2.15f) % 1f;
            Color baseCol = isGate ? new Color(0.26f, 0.98f, 0.56f, 1f) : new Color(0.32f, 0.96f, 0.86f, 1f);

            for (int i = 0; i < _navChevronPool.Count; i++)
            {
                SpriteRenderer sr = _navChevronPool[i];
                if (sr == null) continue;
                bool show = i < activeCnt;
                if (sr.gameObject.activeSelf != show) sr.gameObject.SetActive(show);
                if (!show) continue;

                float t = (i + flow) / activeCnt;
                float d = startOff + t * Mathf.Max(0.4f, maxSpan - startOff);
                Vector2 pos = _truckPos + dir * d;
                sr.transform.localPosition = new Vector3(pos.x, pos.y - 0.14f, 0f);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, angDeg);
                float edgeFade = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                float pulse = 0.62f + 0.38f * Mathf.Sin(Time.time * 6.5f - i * 0.75f);
                float sc = Mathf.Lerp(0.68f, 0.94f, edgeFade);
                sr.transform.localScale = new Vector3(sc, sc * 0.78f, 1f);
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, edgeFade * pulse * 0.92f);
            }
        }

        Vector2 ComputeAutoPilotDirection()
        {
            bool shouldExtract = (TruckHp < MaxTruckHp * 0.26f && ClearedPoiCount >= 1) ||
                                 (CurrentCargo >= MaxCargo * 0.92f) ||
                                 (ClearedPoiCount >= _pois.Count);
            if (shouldExtract && _extractGatePositions.Count > 0)
            {
                Vector2 bestGate = _extractGatePositions[0];
                float bd = Vector2.Distance(_truckPos, bestGate);
                for (int i = 1; i < _extractGatePositions.Count; i++)
                {
                    float d = Vector2.Distance(_truckPos, _extractGatePositions[i]);
                    if (d < bd) { bd = d; bestGate = _extractGatePositions[i]; }
                }
                return (bestGate - _truckPos).normalized;
            }

            for (int i = 0; i < _overclockPods.Count; i++)
                if (Vector2.Distance(_truckPos, _overclockPods[i].pos) < 5.0f)
                    return (_overclockPods[i].pos - _truckPos).normalized;

            for (int i = 0; i < _orbs.Count; i++)
                if (Vector2.Distance(_truckPos, _orbs[i].pos) < 4.5f)
                    return (_orbs[i].pos - _truckPos).normalized;

            ScavengePoi bestPoi = null;
            float bestScore = 999f;
            for (int i = 0; i < _pois.Count; i++)
            {
                ScavengePoi p = _pois[i];
                if (p.completed) continue;
                float d = Vector2.Distance(_truckPos, p.pos) + p.tier * 2.0f;
                if (d < bestScore) { bestScore = d; bestPoi = p; }
            }
            if (bestPoi != null)
            {
                Vector2 toP = bestPoi.pos - _truckPos;
                if (toP.magnitude > bestPoi.radius * 0.50f)
                    return toP.normalized;
                float t = Time.time * 2.2f;
                return new Vector2(Mathf.Cos(t), Mathf.Sin(t) * 0.55f) * 0.65f;
            }
            return Vector2.zero;
        }

        void TickOverclockPods(float dt)
        {
            float bestCap = 0f;
            for (int i = _overclockPods.Count - 1; i >= 0; i--)
            {
                OverclockPodPickup pod = _overclockPods[i];
                pod.phase += dt * 4.0f;
                if (pod.tr != null)
                    pod.tr.localPosition = new Vector3(pod.pos.x, pod.pos.y + 0.12f + Mathf.Sin(pod.phase) * 0.08f, 0f);
                float d = Vector2.Distance(_truckPos, pod.pos);
                if (d <= 2.15f)
                {
                    pod.capture01 = Mathf.Min(1f, pod.capture01 + dt / 0.55f);
                    if (pod.capture01 > bestCap) bestCap = pod.capture01;
                    if (pod.capture01 >= 1f)
                    {
                        if (pod.tr != null) KillGo(pod.tr.gameObject);
                        _overclockPods.RemoveAt(i);
                        ActivePodCapture01 = 0f;
                        OnCityToast?.Invoke("★ 已接入【战地超频改装舱】→ 选择 1 项战车超频芯片！");
                        TriggerOverclockModal();
                        return;
                    }
                }
                else if (pod.capture01 > 0f)
                {
                    pod.capture01 = Mathf.Max(0f, pod.capture01 - dt * 1.4f);
                }
            }
            ActivePodCapture01 = bestCap;
        }

        void TickBarricadeCollisions(bool nitroOn)
        {
            int ramTier = _goldDozerTimer > 0f ? 99 : _sim.TruckBreakableBarricadeTier;
            for (int i = _barricades.Count - 1; i >= 0; i--)
            {
                DestructibleBarricade b = _barricades[i];
                if (b.tr == null) { _barricades.RemoveAt(i); continue; }
                Vector2 delta = _truckPos - b.pos;
                float d = delta.magnitude;
                if (d < 1.32f)
                {
                    if (ramTier >= b.reqRamTier || nitroOn)
                    {
                        SpawnExplosionBurst(b.pos, new Color(0.98f, 0.78f, 0.34f, 1f), 0.78f);
                        RecordGain(SurvRes.Scrap, 3 + b.reqRamTier);
                        OnCityToast?.Invoke($"前置破障铲撞碎 {b.reqRamTier} 阶路障！废铁+{3 + b.reqRamTier}");
                        _toonTruckRig?.TriggerRamImpact();
                        AddTrauma(0.32f, _truckFacing);
                        TriggerHitStop(0.032f);
                        KillGo(b.tr.gameObject);
                        _barricades.RemoveAt(i);
                    }
                    else
                    {
                        _truckPos = b.pos + (d > 0.001f ? delta / d : Vector2.down) * 1.36f;
                        _isoVel *= -0.35f;
                        _truckVel = ForestCityVectorVfx.Iso(_isoVel.x, _isoVel.y);
                        AddTrauma(0.20f, -_truckFacing);
                        OnCityToast?.Invoke($"需【前置破障铲 Lv.{b.reqRamTier}】或【氮气/温压雷】破开路障！");
                    }
                }
            }
        }

        void DestroyBarricadesInRadius(Vector2 center, float radius, int powerTier)
        {
            for (int i = _barricades.Count - 1; i >= 0; i--)
            {
                if (_barricades[i].tr == null) { _barricades.RemoveAt(i); continue; }
                if (Vector2.Distance(center, _barricades[i].pos) <= radius && powerTier >= _barricades[i].reqRamTier)
                {
                    RecordGain(SurvRes.Scrap, 3);
                    SpawnExplosionBurst(_barricades[i].pos, new Color(0.95f, 0.76f, 0.35f, 1f), 0.62f);
                    KillGo(_barricades[i].tr.gameObject);
                    _barricades.RemoveAt(i);
                }
            }
        }

        void TickScavengePois(float dt)
        {
            ActivePoi = null;
            HeroSpec co = _sim.GetActiveCoDriverHero();
            float graceMax = (co != null && co.faction == HeroFaction.ForestPact) ? 0.55f : 0.35f;
            float scavengeRate = Stats.ScavengeSpeedMul;

            for (int i = 0; i < _pois.Count; i++)
            {
                ScavengePoi p = _pois[i];
                if (p.completed)
                {
                    p.completedAge += dt;
                    continue;
                }

                // 等距椭圆距离判定（停靠在建筑战术装卸区内稳稳读条）
                Vector2 rel = _truckPos - p.pos;
                float isoDist = Mathf.Sqrt(rel.x * rel.x + (rel.y / 0.52f) * (rel.y / 0.52f));
                p.truckInside = isoDist <= p.radius + 0.62f;

                if (p.truckInside)
                {
                    ActivePoi = p;
                    p.outOfZoneGraceTimer = graceMax;
                    p.progress01 = Mathf.Min(1f, p.progress01 + (dt / Mathf.Max(1.5f, p.duration)) * scavengeRate);
                    if (p.progress01 >= 0.12f) p.abortedNotified = false;

                    Color stripCol = p.tier == 2 ? new Color(1f, 0.42f, 0.24f, 1f) : new Color(0.28f, 0.96f, 0.78f, 1f);
                    p.bayWidget?.SyncState(true, p.progress01, false, stripCol);

                    // 读条期间仅在建筑门口迸发作业火花与烟尘提示正在破门装箱（不提前给任何物资，读满 100% 才全量爆发飞入！）
                    p.parcelFlyCd -= dt;
                    if (p.parcelFlyCd <= 0f)
                    {
                        p.parcelFlyCd = 0.48f;
                        SpawnHitSparks(p.bldgPos + new Vector2(0f, -0.26f), new Color(1f, 0.78f, 0.32f, 1f), 3);
                    }

                    // 首次闯入据点触发【尸潮警报波】—— 瞬间涌来 14~20 只尸群制造酣畅割草高潮！
                    if (!p.alarmTriggered)
                    {
                        p.alarmTriggered = true;
                        int alarmCnt = Mathf.Min(p.tier == 2 ? 20 : (p.tier == 1 ? 16 : 12), Mathf.Max(0, 108 - _zombies.Count));
                        if (alarmCnt > 0)
                        {
                            float baseAngA = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            float baseAngB = baseAngA + Mathf.PI * 0.85f;
                            for (int k = 0; k < alarmCnt; k++)
                            {
                                float ang = (k % 2 == 0 ? baseAngA : baseAngB) + ((float)_rng.NextDouble() - 0.5f) * 0.9f;
                                float r = p.radius + 3.8f + (float)_rng.NextDouble() * 2.2f;
                                Vector2 spPos = ClampToIsoArena(p.pos + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.56f));
                                StreetZombie nz = SpawnStreetZombie(spPos, 300 + _rng.Next(0, 999), isBoss: false);
                                nz.vel = (p.pos - spPos).normalized * (nz.isRunner ? 1.85f : 1.18f);
                            }
                            OnCityToast?.Invoke($"[警报] 启动【{p.title}】尸潮警报！守住装卸区读满 100% 带走全部物资！");
                        }
                    }

                    // 读条动静持续吸引成群尸潮扑圈（上限提至 96，真正的大片割草！）
                    p.waveSpawnAccum += dt * (p.tier == 2 ? 1.75f : (p.tier == 1 ? 1.25f : 0.85f));
                    if (p.waveSpawnAccum >= 1.85f && _zombies.Count < 96)
                    {
                        p.waveSpawnAccum = 0f;
                        int cnt = p.tier == 2 ? 5 : (p.tier == 1 ? 4 : 3);
                        for (int k = 0; k < cnt; k++)
                        {
                            float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            Vector2 spPos = p.pos + new Vector2(Mathf.Cos(ang) * (p.radius + 4.4f), Mathf.Sin(ang) * (p.radius + 2.5f));
                            StreetZombie nz = SpawnStreetZombie(ClampToIsoArena(spPos), 200 + _rng.Next(0, 500), isBoss: false);
                            nz.vel = (p.pos - (Vector2)nz.tr.localPosition).normalized * (nz.isRunner ? 1.78f : 1.15f);
                        }
                        if (_orbs.Count < 3 && _rng.NextDouble() < 0.18)
                        {
                            float oAng = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            Vector2 oPos = p.pos + new Vector2(Mathf.Cos(oAng) * (p.radius + 2.1f), Mathf.Sin(oAng) * (p.radius + 1.15f));
                            SpawnRandomSkillOrb(ClampToIsoArena(oPos));
                        }
                    }

                    // 严格读满 100% 才一次性发放本建筑全部物资并爆发实体物品飞入货斗！
                    if (p.progress01 >= 0.999f)
                    {
                        p.completed = true;
                        p.completedAge = 0f;
                        p.grantedStages = p.stages;
                        p.lockedProgress01 = 1f;
                        p.bayWidget?.SyncState(false, 1f, true, Color.clear);
                        ClearedPoiCount++;
                        HeatLevel = Mathf.Clamp(1 + ClearedPoiCount * 4 / Mathf.Max(1, _pois.Count), 1, 5);
                        if (CurrentSite != null && CurrentSite.zoneIndex == 1)
                            RebuildCombatStats();
                        if (CurrentSite != null && CurrentSite.zoneIndex == 3)
                        {
                            float zHeal = MaxTruckHp * 0.08f;
                            TruckHp = Mathf.Min(MaxTruckHp, TruckHp + zHeal);
                            OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.85f), Mathf.RoundToInt(zHeal));
                        }
                        GrantPoiCompleteReward(p);
                        if (IsSettling) return;
                    }
                }
                else
                {
                    // 未读满 100% 提前驶离装卸区：短防抖后迅速回退归零，绝不发放任何中途物资！
                    bool draining = false;
                    if (p.progress01 > 0f)
                    {
                        if (p.outOfZoneGraceTimer > 0f)
                        {
                            p.outOfZoneGraceTimer -= dt;
                        }
                        else
                        {
                            draining = true;
                            if (p.progress01 >= 0.15f && !p.abortedNotified)
                            {
                                p.abortedNotified = true;
                                OnCityToast?.Invoke($"离开【{p.title}】搜刮中断，未获得物资！（需读满 100% 才可获得）");
                            }
                            p.progress01 = Mathf.Max(0f, p.progress01 - dt * 1.45f);
                        }
                    }
                    Color idleCol = draining
                        ? new Color(1f, 0.24f, 0.18f, 0.95f)
                        : (p.tier == 2 ? new Color(0.96f, 0.30f, 0.24f, 1f) : new Color(0.24f, 0.92f, 0.76f, 1f));
                    p.bayWidget?.SyncState(false, p.progress01, false, idleCol);
                }
            }
        }

        void GrantPoiCompleteReward(ScavengePoi p)
        {
            bool doubleCrit = _rng.NextDouble() < Stats.VaultDoubleChance;
            int mult = doubleCrit ? 2 : 1;

            int gotMain = Mathf.Max(1, p.mainAmt) * mult;
            int gotSub = p.subAmt > 0 ? p.subAmt * mult : 0;
            int gotBp = p.blueprintAmt > 0 ? p.blueprintAmt * mult : 0;
            int gotChip = p.chipAmt > 0 ? p.chipAmt * mult : 0;
            int gotBonus = (p.tier == 2 && CurrentSite != null && CurrentSite.bonusCount > 0)
                ? Mathf.Max(1, CurrentSite.bonusCount / 2) * mult : 0;

            RecordGain(p.mainRes, gotMain);
            if (gotSub > 0) RecordGain(p.subRes, gotSub);
            if (gotBp > 0) RecordGain(SurvRes.Blueprint, gotBp);
            if (gotChip > 0) RecordGain(SurvRes.MutantChip, gotChip);
            if (gotBonus > 0) RecordGain(CurrentSite.bonusRes, gotBonus);
            CurrentCargo = Mathf.Min(MaxCargo, CurrentCargo + (p.tier == 2 ? 24 : (p.tier == 1 ? 18 : 12)));

            // 读满 100% 爆发式礼花：6~9 枚真实物资图标扇形齐飞抛物线跃入战车货斗！
            var flyItems = new List<SurvRes>(9) { p.mainRes, p.mainRes };
            if (gotSub > 0) { flyItems.Add(p.subRes); flyItems.Add(p.subRes); }
            else flyItems.Add(p.mainRes);
            if (gotBp > 0) flyItems.Add(SurvRes.Blueprint);
            if (gotChip > 0) flyItems.Add(SurvRes.MutantChip);
            if (gotBonus > 0) flyItems.Add(CurrentSite.bonusRes);
            if (flyItems.Count < 6) flyItems.Add(p.mainRes);

            for (int k = 0; k < flyItems.Count; k++)
            {
                float spreadX = (k - (flyItems.Count - 1) * 0.5f) * 0.24f;
                float spreadY = -0.18f + (k % 2) * 0.14f;
                SpawnFlyingParcel(p.bldgPos + new Vector2(spreadX, spreadY), flyItems[k], 0.46f + k * 0.055f);
            }

            SpawnShockwaveRing(p.pos, new Color(1f, 0.80f, 0.26f, 0.94f), 3.15f, 0.36f);
            SpawnHitSparks(_truckPos + new Vector2(0f, 0.52f), new Color(1f, 0.88f, 0.30f, 1f), 9);
            if (RunMods.stageLockHealPct > 0f)
            {
                float heal = MaxTruckHp * RunMods.stageLockHealPct;
                TruckHp = Mathf.Min(MaxTruckHp, TruckHp + heal);
                OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.82f), Mathf.RoundToInt(heal));
            }

            var parts = new List<string>(5);
            if (gotMain > 0) parts.Add($"{ForestSurvivalSim.ResName(p.mainRes)}+{gotMain}");
            if (gotSub > 0) parts.Add($"{ForestSurvivalSim.ResName(p.subRes)}+{gotSub}");
            if (gotBp > 0) parts.Add($"{ForestSurvivalSim.ResName(SurvRes.Blueprint)}+{gotBp}");
            if (gotChip > 0) parts.Add($"{ForestSurvivalSim.ResName(SurvRes.MutantChip)}+{gotChip}");
            if (gotBonus > 0) parts.Add($"{ForestSurvivalSim.ResName(CurrentSite.bonusRes)}+{gotBonus}");
            string lootStr = string.Join(" · ", parts);
            string critTag = doubleCrit ? " [尾箱双倍]" : "";
            ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.90f, 0.04f, 0.18f);
            OnCityToast?.Invoke($"★ 搜空【{p.title}】{critTag}！获得：{lootStr}");
        }

        void TickExtractionGates(float dt)
        {
            IsInExtractGate = false;
            bool hasLoot = SessionGains.Count > 0 || ClearedPoiCount > 0;
            bool recExtract = hasLoot && (CurrentCargo >= MaxCargo * 0.72f || TruckHp < MaxTruckHp * 0.38f || ClearedPoiCount >= 2);
            int activeGateIdx = -1;

            for (int i = 0; i < _extractGatePositions.Count; i++)
            {
                Vector2 rel = _truckPos - _extractGatePositions[i];
                float isoDist = Mathf.Sqrt(rel.x * rel.x + (rel.y / 0.52f) * (rel.y / 0.52f));
                bool inside = isoDist <= 2.55f;
                if (inside) { IsInExtractGate = true; activeGateIdx = i; }
            }

            if (IsInExtractGate && hasLoot && RunElapsedSec > 2.5f)
            {
                if (ExtractGateProgress01 <= 0.02f && activeGateIdx >= 0)
                    OnCityToast?.Invoke("【进入安全撤离道】顶住最后突围，保持在绿箭区安全冲出高速口！");

                ExtractGateProgress01 = Mathf.Clamp01(ExtractGateProgress01 + dt / 1.65f);

                _extractFlareWaveCd -= dt;
                if (_extractFlareWaveCd <= 0f && _zombies.Count < 44)
                {
                    _extractFlareWaveCd = 0.85f;
                    float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    Vector2 sp = ClampToIsoArena(_truckPos + new Vector2(Mathf.Cos(ang) * 5.2f, Mathf.Sin(ang) * 3.0f));
                    StreetZombie z = SpawnStreetZombie(sp, 700 + _rng.Next(0, 200), isBoss: false);
                    z.vel = (_truckPos - sp).normalized * 1.45f;
                }

                if (ExtractGateProgress01 >= 1f)
                    CompleteSuccessfulExtraction("冲出绿色高速撤离闸口！100% 战利品与蓝图芯片完好入库！");
            }
            else
            {
                ExtractGateProgress01 = Mathf.Max(0f, ExtractGateProgress01 - dt * 1.4f);
            }

            for (int i = 0; i < _extractChevrons.Count; i++)
            {
                bool insideThis = (i == activeGateIdx) && IsInExtractGate;
                _extractChevrons[i]?.TickVisual(Time.time, insideThis, insideThis ? ExtractGateProgress01 : 0f, recExtract);
            }
        }

        // =====================================================================
        // 车载武器 + 枪口火光 + 曳光弹 + 真实折线闪电弧 + 副驾驶 + 8种技能球
        // =====================================================================
        void TickMountedWeaponsAndCoDriver(float dt)
        {
            float dmgMul = Stats.TurretDamageMul;

            // 1. 车顶 360° 主炮塔索敌与后坐力开火（完全消费单一真源 Stats：含 3.0x 射速封顶与溢出转伤！）
            _turretFireCd -= dt;
            if (_turretFireCd <= 0f)
            {
                // 广角全局射程：远距提前锁定扫射，彻底告别“贴到车脸才开火”！
                StreetZombie target = FindBestTargetZombie(10.2f);
                Transform hitBarrel = FindStrategicBarrel(8.8f);
                if (hitBarrel != null || target != null)
                {
                    int tLv = Mathf.Max(1, _sim.TruckTurretLvs[(int)_sim.EquippedTurret]);
                    Vector3 from = _truckPos + new Vector2(0f, 0.56f);
                    Vector3 to = hitBarrel != null ? hitBarrel.localPosition : target.tr.localPosition + new Vector3(0f, 0.30f, 0f);
                    Vector2 aim = (Vector2)(to - from);
                    _lastTurretAimWorldPos = (Vector2)to;

                    // 炮塔物理后坐力 + 枪口星芒闪烁！
                    _turretRecoil = 1f;
                    _muzzleFlashTimer = 0.08f;
                    if (_muzzleFlashTr != null)
                    {
                        _muzzleFlashTr.gameObject.SetActive(true);
                        Vector2 muzzleDir = aim.sqrMagnitude > 0.01f ? aim.normalized : _truckFacing;
                        _muzzleFlashTr.localPosition = new Vector3(_truckPos.x + muzzleDir.x * 0.42f, _truckPos.y + 0.58f + muzzleDir.y * 0.24f, 0f);
                        _muzzleFlashTr.localRotation = Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f);
                    }

                    bool isCrit = _rng.NextDouble() < Stats.CritChance;
                    float critMul = isCrit ? Stats.CritDamageMul : 1f;
                    _turretShotSeq++;
                    bool cryoProc = RunMods.cryoShotLevel > 0 && (_turretShotSeq % 4 == 0);
                    _turretFireCd = Stats.ComputeTurretFireInterval(_sim.EquippedTurret, RunMods.superGatlingEvolved);

                    switch (_sim.EquippedTurret)
                    {
                        case TruckTurretType.TwinMg:
                        {
                            float dmg = (24f + tLv * 9f) * dmgMul * critMul;
                            int shots = 1 + Stats.TurretBonusProjectiles;
                            ForestAudioManager.Play(GameSfx.AtkArrow, 0.46f, 0.10f, 0.12f);
                            for (int s = 0; s < shots; s++)
                                SpawnCityProjectile("vfx_tracer_bolt", from + new Vector3((s - (shots - 1) * 0.5f) * 0.14f, 0f, 0f), to, target, hitBarrel, dmg, 0f, false, isCrit, cryoProc);
                            SpawnShellCasing(from, aim);
                            break;
                        }
                        case TruckTurretType.RotaryGrenade:
                        {
                            float dmg = (60f + tLv * 22f) * dmgMul * critMul;
                            ForestAudioManager.Play(GameSfx.AtkShotgun, 0.62f, 0.08f, 0.16f);
                            SpawnCityProjectile("city_barrel_boom", from, to, target, hitBarrel, dmg, 2.35f, true, isCrit, cryoProc);
                            break;
                        }
                        default: // TeslaCoil
                        {
                            float dmg = (38f + tLv * 15f) * dmgMul * critMul;
                            ForestAudioManager.Play(GameSfx.SkillElectric, 0.56f, 0.08f, 0.18f);
                            ChainTeslaArc(from, 3 + tLv / 2 + RunMods.twinArcChainLevel, dmg, isCrit);
                            break;
                        }
                    }

                    if (RunMods.twinArcChainLevel > 0 && _sim.EquippedTurret != TruckTurretType.TeslaCoil && target != null)
                        ChainTeslaArc(from, 1 + RunMods.twinArcChainLevel, (24f + RunMods.twinArcChainLevel * 12f) * dmgMul, isCrit: false);
                }
                else
                {
                    _turretFireCd = 0.14f;
                }
            }

            // 2. 左右侧舷副武器（严格仅实装后触发，芯片按装备池精准联动强化！）
            if (_sim.EquippedSideWeapon != TruckSideWeaponType.None && _sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon] > 0)
            {
                int sLv = Mathf.Max(1, _sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon]);
                if (_sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw)
                {
                    float rpm = RunMods.superSawStormEvolved ? 1280f : 860f;
                    if (_leftSideModTr != null) _leftSideModTr.Rotate(0f, 0f, rpm * dt);
                    if (_rightSideModTr != null) _rightSideModTr.Rotate(0f, 0f, -rpm * dt);
                }
                _sideWeaponTickCd -= dt * Stats.TurretFireRateMul;
                if (_sideWeaponTickCd <= 0f)
                {
                    _sideWeaponTickCd = _sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw ? 0.25f : 0.28f;
                    float radius = (_sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw ? 1.95f : 2.45f) * Stats.SideWeaponRadiusMul;
                    float sDmg = (20f + sLv * 8f) * Stats.SideWeaponDamageMul;
                    bool hitAny = false;
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        StreetZombie z = _zombies[i];
                        if (z.launched) continue;
                        if (Vector2.Distance(_truckPos, z.tr.localPosition) <= radius)
                        {
                            hitAny = true;
                            Vector2 push = ((Vector2)z.tr.localPosition - _truckPos).normalized;
                            DamageCityZombie(z, sDmg, push, isCrit: RunMods.superSawStormEvolved);
                            SpawnHitSparks(z.tr.localPosition + new Vector3(0f, 0.25f, 0f),
                                _sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw ? new Color(1f, 0.85f, 0.32f, 1f) : new Color(1f, 0.45f, 0.12f, 1f), 3);
                        }
                    }
                    if (_sim.EquippedSideWeapon == TruckSideWeaponType.Flamethrower && (hitAny || _zombies.Count > 0))
                    {
                        SpawnExhaustPuff(_truckPos + new Vector2(-0.92f, 0.06f), 0.44f, new Color(1f, 0.48f, 0.12f, 0.90f));
                        SpawnExhaustPuff(_truckPos + new Vector2(0.92f, 0.06f), 0.44f, new Color(1f, 0.48f, 0.12f, 0.90f));
                    }
                }
            }

            // 3. 车尾感应阔剑地雷（严格与车库装配联动！）
            bool hasMine = _sim.EquippedRearGadget == TruckRearGadgetType.ProximityMine && _sim.TruckRearMineLv > 0;
            if (hasMine)
            {
                _rearMineDropCd -= dt;
                if (_rearMineDropCd <= 0f && _mines.Count < 7)
                {
                    int mLv = Mathf.Max(1, _sim.TruckRearMineLv + RunMods.autoMineLevel);
                    _rearMineDropCd = Mathf.Max(1.35f, 2.7f - mLv * 0.22f);
                    float mDmg = (98f + mLv * 38f) * dmgMul * (1f + RunMods.autoMineLevel * 0.55f);
                    SpawnProximityMine(_truckPos - _truckFacing.normalized * 0.92f, mDmg);
                }
            }

            // 4. 副驾驶英雄随车副炮 + 铁卫团圈内震退脉冲（均受副驾觉醒 CoDriverPassiveMul 实算加成！）
            HeroSpec co = _sim.GetActiveCoDriverHero();
            if (co != null)
            {
                _coDriverFireCd -= dt * Stats.CoDriverFireRateMul;
                if (_coDriverFireCd <= 0f)
                {
                    StreetZombie tz = FindBestTargetZombie(8.8f);
                    if (tz != null)
                    {
                        _coDriverFireCd = 0.50f;
                        Vector2 sideVec = new Vector2(-_truckFacing.y, _truckFacing.x);
                        Vector3 from = new Vector3(_truckPos.x + sideVec.x * 0.36f, _truckPos.y + 0.46f + sideVec.y * 0.20f, 0f);
                        Vector3 to = tz.tr.localPosition + new Vector3(0f, 0.28f, 0f);
                        float coDmg = ForestSurvivalSim.GetHeroCoDriverSubGunDps(co) * 0.62f * Stats.CoDriverPassiveMul;
                        string coProj = string.IsNullOrEmpty(co.projKey) || co.projKey == "proj_arrow" ? "vfx_tracer_bolt" : co.projKey;
                        SpawnCityProjectile(coProj, from, to, tz, null, coDmg, 0f, false, false, false);
                        SpawnHitSparks(from, new Color(1f, 0.88f, 0.45f, 1f), 2);
                    }
                    else
                    {
                        _coDriverFireCd = 0.20f;
                    }
                }

                if (co.faction == HeroFaction.IronGuard && ActivePoi != null)
                {
                    _coDriverPulseCd -= dt * Stats.CoDriverFireRateMul;
                    if (_coDriverPulseCd <= 0f)
                    {
                        _coDriverPulseCd = 3.6f;
                        SpawnHitSparks(_truckPos + new Vector2(0f, 0.28f), new Color(0.55f, 0.88f, 1f, 1f), 7);
                        PushBackZombiesAround(_truckPos, 2.9f, 2.4f, ForestSurvivalSim.GetHeroCoDriverSubGunDps(co) * 0.48f * Stats.CoDriverPassiveMul);
                    }
                }
            }
        }

        void ChainTeslaArc(Vector3 origin, int maxTargets, float dmg, bool isCrit)
        {
            Vector3 prev = origin;
            int hit = 0;
            for (int i = 0; i < _zombies.Count && hit < maxTargets; i++)
            {
                StreetZombie z = _zombies[i];
                if (z.launched) continue;
                Vector3 zp = z.tr.localPosition + new Vector3(0f, 0.30f, 0f);
                if (Vector2.Distance(origin, zp) <= 5.8f)
                {
                    SpawnLightningBolt(prev, zp, new Color(0.38f, 0.95f, 1f, 1f), 0.16f);
                    SpawnElectricHitBurst(zp, 0.65f);
                    z.frozenTimer = Mathf.Max(z.frozenTimer, 0.38f);
                    DamageCityZombie(z, dmg, ((Vector2)(zp - origin)).normalized, isCrit);
                    prev = zp;
                    hit++;
                }
            }
        }

        void TickSkillOrbsAndActiveEffects(float dt)
        {
            float pickRadius = Stats.MagnetRadius * 0.96f;

            // 1. 场上 3D 能量信标底座呼吸脉动 + 近距磁吸光束牵引（彻底告别平贴大圆贴纸！）
            for (int i = _orbs.Count - 1; i >= 0; i--)
            {
                SkillOrbPickup o = _orbs[i];
                o.life -= dt;
                o.phase += dt * 4.6f;
                if (o.life <= 0f || o.tr == null)
                {
                    if (o.tr != null) KillGo(o.tr.gameObject);
                    _orbs.RemoveAt(i);
                    continue;
                }

                float dist = Vector2.Distance(_truckPos, o.pos);
                bool pulling = dist <= pickRadius * 1.65f;
                if (pulling && dist > pickRadius * 0.45f)
                {
                    Vector2 toTruck = (_truckPos - o.pos).normalized;
                    o.pos += toTruck * (6.2f * dt);
                    o.tr.localPosition = o.pos;
                }
                o.beacon?.TickVisual(o.phase, pulling, _truckPos);

                if (dist <= pickRadius)
                {
                    TriggerSkillOrbEffect(o.kind);
                    SpawnShockwaveRing(o.pos, GetOrbThemeColor(o.kind), 2.15f, 0.30f);
                    KillGo(o.tr.gameObject);
                    _orbs.RemoveAt(i);
                }
            }

            // 2. 高压磁暴电网：无圈清爽连锁闪电劈怪 + 丧尸胸口美漫电弧爆星！
            if (_teslaStormTimer > 0f)
            {
                _teslaStormTimer -= dt;
                float radScale = 1f + Mathf.Min(2, OrbComboCount - 1) * 0.18f;
                _teslaZapTick -= dt;
                if (_teslaZapTick <= 0f)
                {
                    _teslaZapTick = 0.24f;
                    float zDmg = 48f * Stats.BeaconPowerMul;
                    int zapped = 0;
                    Vector3 arcFrom = _truckPos + new Vector2(0f, 0.52f);
                    Vector3 chainPrev = arcFrom;
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        StreetZombie z = _zombies[i];
                        if (z.launched || z.tr == null) continue;
                        if (Vector2.Distance(_truckPos, z.tr.localPosition) <= 3.75f * radScale)
                        {
                            Vector3 zp = z.tr.localPosition + new Vector3(0f, 0.30f, 0f);
                            if (zapped < 6)
                            {
                                SpawnLightningBolt(zapped == 0 ? arcFrom : chainPrev, zp, new Color(0.32f, 0.96f, 1f, 1f), 0.15f);
                                SpawnElectricHitBurst(zp, 0.72f);
                                chainPrev = zp;
                            }
                            DamageCityZombie(z, zDmg, ((Vector2)z.tr.localPosition - _truckPos).normalized, isCrit: OrbComboCount >= 2);
                            zapped++;
                        }
                    }
                    // 若附近暂无怪，车顶电塔自身偶尔跳出一丝短电弧表现充能感
                    if (zapped == 0 && _rng.NextDouble() < 0.5)
                        SpawnElectricHitBurst(arcFrom + (Vector3)(Random.insideUnitCircle * 0.25f), 0.48f);
                }
            }

            // 3. 地狱火漂移火墙
            if (_hellfireTrailTimer > 0f)
            {
                _hellfireTrailTimer -= dt;
                _hellfireDropTick -= dt;
                if (_hellfireDropTick <= 0f)
                {
                    _hellfireDropTick = 0.16f;
                    float fDmg = 36f * Stats.BeaconPowerMul;
                    SpawnFirePuddleAt(_truckPos - _truckFacing.normalized * 0.65f, 3.8f, fDmg);
                }
            }

            // 4. 黄金无敌推土铲（放大车头实体碎尸滚筒 + 金色破风流线，彻底砍掉脚底黄圈！）
            if (_goldDozerTimer > 0f)
            {
                _goldDozerTimer -= dt;
                if (_frontRamTr != null)
                {
                    _frontRamTr.gameObject.SetActive(true);
                    _frontRamTr.localScale = _goldDozerTimer > 0f ? new Vector3(0.86f, 0.86f, 1f) : new Vector3(0.54f, 0.54f, 1f);
                }
            }
            else if (_frontRamTr != null)
            {
                _frontRamTr.localScale = new Vector3(0.54f, 0.54f, 1f);
                _frontRamTr.gameObject.SetActive(_sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam] >= 3);
            }

            // 5. 弹射飞锯盘 + 金属火花
            for (int i = _sawDiscs.Count - 1; i >= 0; i--)
            {
                RicochetSawDisc s = _sawDiscs[i];
                s.life -= dt;
                if (s.life <= 0f || s.tr == null)
                {
                    if (s.tr != null) KillGo(s.tr.gameObject);
                    _sawDiscs.RemoveAt(i);
                    continue;
                }
                s.pos += s.vel * dt;
                Vector2 sawHalf = GetCameraHalfExtentsWorld();
                if (Mathf.Abs(s.pos.x - _truckPos.x) > sawHalf.x + 1.2f) s.vel.x = -s.vel.x;
                if (Mathf.Abs(s.pos.y - _truckPos.y) > sawHalf.y + 0.8f) s.vel.y = -s.vel.y;
                s.tr.localPosition = s.pos;
                s.tr.Rotate(0f, 0f, 1180f * dt);
                s.hitCd -= dt;
                if (s.hitCd <= 0f)
                {
                    s.hitCd = 0.14f;
                    if (DamageZombiesInRadius(s.pos, 1.25f, s.dmg, isCrit: true) > 0)
                        SpawnHitSparks(s.pos, new Color(1f, 0.80f, 0.25f, 1f), 4);
                }
            }

            // 6. 火焰地毯灼烧
            for (int i = _firePuddles.Count - 1; i >= 0; i--)
            {
                FirePuddle fp = _firePuddles[i];
                fp.life -= dt;
                if (fp.life <= 0f || fp.tr == null)
                {
                    if (fp.tr != null) KillGo(fp.tr.gameObject);
                    _firePuddles.RemoveAt(i);
                    continue;
                }
                float ratio = Mathf.Clamp01(fp.life / Mathf.Max(0.2f, fp.maxLife));
                float flick = 0.92f + Mathf.Sin(Time.time * 18f + i) * 0.10f;
                fp.tr.localScale = new Vector3(flick * ratio + 0.35f, flick * ratio + 0.35f, 1f);
                fp.tickCd -= dt;
                if (fp.tickCd <= 0f)
                {
                    fp.tickCd = 0.28f;
                    DamageZombiesInRadius(fp.pos, 1.45f, fp.dmg, isCrit: false);
                }
            }

            // 7. 感应阔剑地雷引爆（仅靠指示灯闪烁，0 地面红圈！）
            for (int i = _mines.Count - 1; i >= 0; i--)
            {
                ProximityMineObj m = _mines[i];
                m.life -= dt;
                if (m.armTimer > 0f) m.armTimer -= dt;
                if (m.life <= 0f || m.tr == null)
                {
                    if (m.tr != null) KillGo(m.tr.gameObject);
                    _mines.RemoveAt(i);
                    continue;
                }
                if (m.sr != null)
                {
                    float blink = Mathf.Sin(Time.time * 12f + i * 1.7f) > 0.2f ? 1f : 0.78f;
                    m.sr.color = new Color(1f, blink, blink, 1f);
                }
                if (m.armTimer <= 0f)
                {
                    bool triggered = false;
                    for (int z = 0; z < _zombies.Count; z++)
                    {
                        if (!_zombies[z].launched && Vector2.Distance(m.pos, _zombies[z].tr.localPosition) < 1.25f)
                        { triggered = true; break; }
                    }
                    if (triggered)
                    {
                        SpawnExplosionBurst(m.pos, new Color(1f, 0.38f, 0.16f, 1f), 0.92f);
                        DamageZombiesInRadius(m.pos, 2.65f, m.dmg, isCrit: true);
                        AddTrauma(0.28f);
                        KillGo(m.tr.gameObject);
                        _mines.RemoveAt(i);
                    }
                }
            }

            // 8. 引力黑洞漩涡（手绘旋转涡轮球核心牵引 + 紫电内爆，0 双层大圈！）
            for (int i = _vortices.Count - 1; i >= 0; i--)
            {
                GravitySingularity v = _vortices[i];
                v.life -= dt;
                v.zapTick -= dt;
                if (v.tr != null)
                {
                    v.tr.Rotate(0f, 0f, -540f * dt);
                    float pulse = 0.95f + Mathf.Sin(Time.time * 14f) * 0.12f;
                    v.tr.localScale = new Vector3(pulse, pulse, 1f);
                }
                for (int z = 0; z < _zombies.Count; z++)
                {
                    StreetZombie sz = _zombies[z];
                    if (sz.launched) continue;
                    float d = Vector2.Distance(v.pos, sz.tr.localPosition);
                    if (d < v.pullRadius && d > 0.25f)
                    {
                        Vector2 pull = (v.pos - (Vector2)sz.tr.localPosition).normalized * (sz.isBoss ? 1.9f : 5.0f) * dt;
                        sz.tr.localPosition += (Vector3)pull;
                        if (v.zapTick <= 0f)
                            SpawnLightningBolt(v.pos, sz.tr.localPosition + new Vector3(0f, 0.25f, 0f), new Color(0.76f, 0.38f, 1f, 1f), 0.10f);
                    }
                }
                if (v.zapTick <= 0f) v.zapTick = 0.22f;
                if (v.life <= 0f)
                {
                    SpawnExplosionBurst(v.pos, new Color(0.76f, 0.30f, 1f, 1f), 1.15f);
                    DamageZombiesInRadius(v.pos, v.pullRadius * 0.88f, v.explodeDmg, isCrit: true);
                    AddTrauma(0.42f);
                    TriggerHitStop(0.030f);
                    if (v.tr != null) KillGo(v.tr.gameObject);
                    _vortices.RemoveAt(i);
                }
            }

            if (_goldDozerTimer > 0.05f) ActiveOrbBannerText = $"★ 黄金推土铲霸体 ({_goldDozerTimer:0.0}s)";
            else if (_teslaStormTimer > 0.05f) ActiveOrbBannerText = $"★ 高压磁暴电网 ({_teslaStormTimer:0.0}s)";
            else if (_hellfireTrailTimer > 0.05f) ActiveOrbBannerText = $"★ 烈焰漂移火墙 ({_hellfireTrailTimer:0.0}s)";
            else ActiveOrbBannerText = string.Empty;
        }

        void TriggerSkillOrbEffect(CitySkillOrbKind kind)
        {
            OrbComboCount = Mathf.Min(5, OrbComboCount + 1);
            OrbComboTimer = 8.5f;
            Buffs.SetCondition(CityBuffId.OrbOverdrive, OrbComboCount >= 2, OrbComboCount);
            RebuildCombatStats();

            float pwr = Stats.BeaconPowerMul;
            float durMul = Stats.BeaconDurationMul;

            float healAmt = MaxTruckHp * Stats.BeaconHealPct;
            TruckHp = Mathf.Min(MaxTruckHp, TruckHp + healAmt);
            AddTrauma(0.22f);

            SpawnElectricHitBurst(_truckPos + new Vector2(0f, 0.40f), 0.88f);
            string comboTag = OrbComboCount >= 2 ? $" [超载×{OrbComboCount}]" : "";
            OnCityToast?.Invoke($"★ 激活信标【{ForestSurvivalSim.GetSkillOrbName(kind)}】{comboTag}");

            switch (kind)
            {
                case CitySkillOrbKind.TeslaStorm:
                    _teslaStormTimer = 6.2f * durMul;
                    _teslaZapTick = 0.02f;
                    Buffs.SetTimed(CityBuffId.TeslaStorm, _teslaStormTimer);
                    break;

                case CitySkillOrbKind.RicochetSaw:
                {
                    int count = 4 + Mathf.Min(3, OrbComboCount);
                    Sprite sawSp = ForestArt.Get("mod_side_saw", () => ForestArt.Get("orb_ricochet_saw", ForestPlaceholderArt.LogPile));
                    for (int i = 0; i < count; i++)
                    {
                        float ang = (Mathf.PI * 2f * i) / count;
                        var go = new GameObject("RicochetSaw_" + i);
                        go.transform.SetParent(_arenaRoot.transform, false);
                        go.transform.localPosition = _truckPos;
                        go.transform.localScale = new Vector3(0.86f, 0.86f, 1f);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = sawSp;
                        sr.sortingOrder = 9200;
                        _sawDiscs.Add(new RicochetSawDisc
                        {
                            tr = go.transform,
                            pos = _truckPos,
                            vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 8.0f,
                            life = 5.6f * durMul,
                            dmg = 72f * pwr,
                        });
                    }
                    break;
                }

                case CitySkillOrbKind.HellfireTrail:
                    _hellfireTrailTimer = 6.4f * durMul;
                    _hellfireDropTick = 0.02f;
                    Buffs.SetTimed(CityBuffId.HellfireTrail, _hellfireTrailTimer);
                    break;

                case CitySkillOrbKind.CryoNova:
                {
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        StreetZombie z = _zombies[i];
                        if (z.launched) continue;
                        if (Vector2.Distance(_truckPos, z.tr.localPosition) <= 5.8f)
                        {
                            z.frozenTimer = 4.5f * durMul;
                            SpawnElectricHitBurst(z.tr.localPosition + new Vector3(0f, 0.28f, 0f), 0.70f);
                            DamageCityZombie(z, 46f * pwr, Vector2.up, isCrit: false);
                        }
                    }
                    break;
                }

                case CitySkillOrbKind.GoldDozer:
                    _goldDozerTimer = 5.0f * durMul;
                    Buffs.SetTimed(CityBuffId.GoldDozer, _goldDozerTimer);
                    RebuildCombatStats();
                    break;

                case CitySkillOrbKind.DroneBarrage:
                {
                    int missiles = 8 + OrbComboCount * 2;
                    for (int i = 0; i < missiles; i++)
                    {
                        Vector2 targetPos = _truckPos + Random.insideUnitCircle * 5.2f;
                        if (i < _zombies.Count && !_zombies[i].launched)
                            targetPos = _zombies[i].tr.localPosition;
                        SpawnExplosionBurst(targetPos, new Color(1f, 0.54f, 0.16f, 1f), 0.88f);
                        DamageZombiesInRadius(targetPos, 2.3f, 140f * pwr, isCrit: true);
                    }
                    break;
                }

                case CitySkillOrbKind.GravityVortex:
                {
                    Vector2 vPos = _truckPos + _truckFacing.normalized * 2.8f;
                    var vGo = new GameObject("GravitySingularityCore");
                    vGo.transform.SetParent(_arenaRoot.transform, false);
                    vGo.transform.localPosition = vPos;
                    var vSr = vGo.AddComponent<SpriteRenderer>();
                    vSr.sprite = ForestArt.Get("orb_gravity_vortex", () => _muzzleStarSprite);
                    vSr.sortingOrder = 9180;
                    _vortices.Add(new GravitySingularity
                    {
                        tr = vGo.transform,
                        pos = vPos,
                        life = 3.2f * durMul,
                        pullRadius = 5.5f,
                        explodeDmg = 220f * pwr,
                        zapTick = 0.05f,
                    });
                    break;
                }

                default: // MegaMagnet
                {
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + MaxTruckHp * 0.24f);
                    SpawnHitSparks(_truckPos + new Vector2(0f, 0.42f), new Color(0.38f, 1f, 0.66f, 1f), 8);
                    for (int i = 0; i < _loots.Count; i++)
                    {
                        if (!_loots[i].magnetizing && Vector2.Distance(_truckPos, _loots[i].tr.localPosition) < 12f)
                        {
                            _loots[i].magnetizing = true;
                            _loots[i].magT = 0f;
                            _loots[i].startPos = _loots[i].tr.localPosition;
                        }
                    }
                    break;
                }
            }
        }

        void SpawnFirePuddleAt(Vector2 pos, float life, float dmg)
        {
            if (_firePuddles.Count > 24) return;
            var mr = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "HellfirePool", 1.15f, 0.58f, new Color(1f, 0.42f, 0.10f, 0.68f), -9380, additive: true);
            mr.transform.localPosition = pos;
            _firePuddles.Add(new FirePuddle { tr = mr.transform, mr = mr, pos = pos, life = life, maxLife = life, dmg = dmg });
        }

        void SpawnProximityMine(Vector2 pos, float dmg)
        {
            var go = new GameObject("RearMine");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("mod_rear_mine", () => _softGlowSprite);
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);

            var sh = ForestCityVectorVfx.BuildSoftGlowEllipse(go.transform, "MineShadow", 0.42f, 0.21f, new Color(0f, 0f, 0f, 0.42f), -9560, additive: false);
            sh.transform.localPosition = new Vector3(0f, -0.14f, 0f);
            _mines.Add(new ProximityMineObj { tr = go.transform, sr = sr, pos = pos, armTimer = 0.45f, life = 18f, dmg = dmg });
        }

        void TickLooseCratesAndBarrels(float dt, bool nitroOn)
        {
            float magR = Stats.MagnetRadius;
            for (int i = _loots.Count - 1; i >= 0; i--)
            {
                StreetLoot l = _loots[i];
                if (l.tr == null) { _loots.RemoveAt(i); continue; }
                if (!l.magnetizing)
                {
                    if (Vector2.Distance(_truckPos, l.tr.localPosition) < magR)
                    {
                        l.magnetizing = true;
                        l.magT = 0f;
                        l.startPos = l.tr.localPosition;
                    }
                }
                else
                {
                    l.magT += dt * 5.6f;
                    Vector3 bedTop = _truckRoot.localPosition + new Vector3(0f, 0.46f + ActiveCargoLayerCount() * 0.18f, 0f);
                    l.tr.localPosition = Vector3.Lerp(l.startPos, bedTop, Mathf.Clamp01(l.magT)) + new Vector3(0f, Mathf.Sin(Mathf.Clamp01(l.magT) * Mathf.PI) * 0.55f, 0f);
                    l.tr.localScale = Vector3.one * Mathf.Lerp(0.72f, 0.26f, l.magT);
                    if (l.magT >= 1f)
                    {
                        RecordGain(l.resA, l.amtA);
                        if (l.amtB > 0) RecordGain(l.resB, l.amtB);
                        CurrentCargo = Mathf.Min(MaxCargo, CurrentCargo + l.cargoWeight);
                        KillGo(l.tr.gameObject);
                        _loots.RemoveAt(i);
                    }
                }
            }

            for (int i = _barrels.Count - 1; i >= 0; i--)
            {
                Transform bt = _barrels[i];
                if (bt == null) { _barrels.RemoveAt(i); continue; }
                if (Vector2.Distance(_truckPos, bt.localPosition) < 1.12f)
                    DetonateBarrel(i);
            }
        }

        void TickZombies(float dt, bool nitroOn)
        {
            float ramHitRadius = _goldDozerTimer > 0f ? 1.90f : 1.12f;
            float ramDmg = Stats.RamDamage;

            for (int i = _zombies.Count - 1; i >= 0; i--)
            {
                StreetZombie z = _zombies[i];
                if (z.tr == null) { _zombies.RemoveAt(i); continue; }

                if (!z.launched)
                {
                    z.phase += dt;
                    if (z.contactCd > 0f) z.contactCd -= dt;
                    if (z.frozenTimer > 0f) z.frozenTimer -= dt;
                    if (z.hitFlash > 0f) z.hitFlash -= dt;
                    if (z.squashTimer > 0f) z.squashTimer -= dt;

                    Vector2 p = z.tr.localPosition;
                    float distToTruck = Vector2.Distance(_truckPos, p);
                    float bossTelegraph01 = 0f;

                    if (z.frozenTimer <= 0f)
                    {
                        // 广角联动仇恨半径：丧尸刚踏入广角视野即成群合围，展现震撼大片尸潮阵型！
                        float aggroRange = ActivePoi != null ? 15.5f : (10.5f + HeatLevel * 1.1f);
                        if (z.isBoss)
                        {
                            bool bossAwake = distToTruck < 11.5f || (ActivePoi != null && ActivePoi.tier == 2);
                            if (z.slamTelegraphTimer > 0f)
                            {
                                // 尸王蓄力高举工字钢巨锤 0.88s + 地面手绘红黑裂地靶标！
                                z.slamTelegraphTimer -= dt;
                                float prog = 1f - Mathf.Clamp01(z.slamTelegraphTimer / 0.88f);
                                bossTelegraph01 = prog;
                                if (z.slamTargetTr != null)
                                {
                                    if (!z.slamTargetTr.gameObject.activeSelf) z.slamTargetTr.gameObject.SetActive(true);
                                    z.slamTargetTr.localPosition = z.slamTargetPos;
                                    float sc = Mathf.Lerp(1.18f, 1.38f, prog);
                                    z.slamTargetTr.localScale = new Vector3(sc, sc, 1f);
                                    if (z.slamTargetSr != null)
                                    {
                                        float flk = 0.72f + Mathf.Abs(Mathf.Sin(Time.time * 18f)) * 0.28f;
                                        z.slamTargetSr.color = new Color(1f, 1f, 1f, flk);
                                    }
                                }
                                if (z.slamTelegraphTimer <= 0f)
                                {
                                    if (z.slamTargetTr != null) z.slamTargetTr.gameObject.SetActive(false);
                                    SpawnExplosionBurst(z.slamTargetPos, new Color(1f, 0.25f, 0.18f, 1f), 1.30f);
                                    AddTrauma(0.45f);
                                    TriggerHitStop(0.032f);
                                    if (Vector2.Distance(_truckPos, z.slamTargetPos) <= 2.35f)
                                        DamageTruckArmor(34f, ignoreZoneDr: false);
                                }
                            }
                            else
                            {
                                if (z.slamTargetTr != null && z.slamTargetTr.gameObject.activeSelf)
                                    z.slamTargetTr.gameObject.SetActive(false);
                                Vector2 anchor = bossAwake ? _truckPos : ForestCityVectorVfx.Iso(13.8f, 0.4f);
                                Vector2 toA = anchor - p;
                                if (toA.sqrMagnitude > 0.08f) z.vel = Vector2.Lerp(z.vel, toA.normalized * 1.05f, dt * 3.4f);
                                p += z.vel * dt;
                                if (bossAwake && distToTruck < 5.5f)
                                {
                                    z.slamCd -= dt;
                                    if (z.slamCd <= 0f)
                                    {
                                        z.slamCd = 5.2f;
                                        z.slamTelegraphTimer = 0.88f;
                                        z.slamTargetPos = _truckPos;
                                    }
                                }
                            }
                        }
                        else if (z.isSpitter && distToTruck < aggroRange)
                        {
                            // 【酸液喷吐者】中距离 4.6..7.8u 停步瞄准，每 3.2s 向战车喷射抛物线强酸毒弹！
                            Vector2 toTruck = (_truckPos - p).normalized;
                            if (distToTruck > 6.8f)
                            {
                                z.vel = Vector2.Lerp(z.vel, toTruck * 1.08f, dt * 4.0f);
                                p += z.vel * dt;
                            }
                            else if (distToTruck < 3.6f)
                            {
                                z.vel = Vector2.Lerp(z.vel, -toTruck * 0.85f, dt * 4.0f);
                                p += z.vel * dt;
                            }
                            else
                            {
                                z.vel = Vector2.Lerp(z.vel, toTruck * 0.08f, dt * 6.0f);
                            }
                            z.specialCd -= dt;
                            if (z.specialCd <= 0f && distToTruck <= 8.2f)
                            {
                                z.specialCd = 3.2f;
                                float zU = ForestCityVectorVfx.WorldToIso(p).x;
                                float dAtk = zU >= 7.5f ? 1.75f : (zU >= -7.5f ? 1.30f : 1.0f);
                                SpawnEnemyAcidBolt(p + new Vector2(0f, 0.42f), _truckPos, 17f * dAtk);
                            }
                        }
                        else if (z.isCharger && distToTruck < aggroRange)
                        {
                            // 【狂暴冲锋者】红线蓄力 0.85s 瞄准战车 -> 直线高速蛮牛撞击！逼迫玩家侧闪或交氮气反撞！
                            if (z.chargeTelegraphTimer > 0f)
                            {
                                z.chargeTelegraphTimer -= dt;
                                z.vel = Vector2.Lerp(z.vel, z.chargeDir * 0.05f, dt * 10f);
                                if (z.chargeLineTr != null)
                                {
                                    if (!z.chargeLineTr.gameObject.activeSelf) z.chargeLineTr.gameObject.SetActive(true);
                                    float angDeg = Mathf.Atan2(z.chargeDir.y, z.chargeDir.x) * Mathf.Rad2Deg;
                                    z.chargeLineTr.localPosition = new Vector3(p.x, p.y + 0.06f, 0f);
                                    z.chargeLineTr.localRotation = Quaternion.Euler(0f, 0f, angDeg);
                                    float prog = 1f - Mathf.Clamp01(z.chargeTelegraphTimer / 0.85f);
                                    z.chargeLineTr.localScale = new Vector3(Mathf.Lerp(2.2f, 5.6f, prog), 0.24f, 1f);
                                    if (z.chargeLineSr != null)
                                        z.chargeLineSr.color = new Color(1f, 0.20f, 0.14f, 0.48f + Mathf.Abs(Mathf.Sin(Time.time * 22f)) * 0.36f);
                                }
                                if (z.chargeTelegraphTimer <= 0f)
                                {
                                    if (z.chargeLineTr != null) z.chargeLineTr.gameObject.SetActive(false);
                                    z.chargeRunTimer = 0.88f;
                                    z.vel = z.chargeDir * 6.4f;
                                    SpawnHitSparks(p + new Vector2(0f, 0.25f), new Color(1f, 0.45f, 0.16f, 1f), 5);
                                }
                            }
                            else if (z.chargeRunTimer > 0f)
                            {
                                z.chargeRunTimer -= dt;
                                p += z.vel * dt;
                                if (z.chargeRunTimer <= 0f)
                                {
                                    z.specialCd = 3.8f;
                                    z.vel *= 0.25f;
                                }
                            }
                            else
                            {
                                if (z.chargeLineTr != null && z.chargeLineTr.gameObject.activeSelf)
                                    z.chargeLineTr.gameObject.SetActive(false);
                                float chaseSpd = 1.05f * (1f + (HeatLevel - 1) * 0.07f);
                                z.vel = Vector2.Lerp(z.vel, (_truckPos - p).normalized * chaseSpd, dt * 4.0f);
                                p += z.vel * dt;
                                z.specialCd -= dt;
                                if (z.specialCd <= 0f && distToTruck >= 2.8f && distToTruck <= 8.2f)
                                {
                                    z.chargeDir = (_truckPos - p).normalized;
                                    z.chargeTelegraphTimer = 0.85f;
                                }
                            }
                        }
                        else if (distToTruck < aggroRange)
                        {
                            float chaseSpd = (z.isRunner ? 1.75f : (z.isArmored ? 0.74f : 1.04f)) * (1f + (HeatLevel - 1) * 0.08f);
                            z.vel = Vector2.Lerp(z.vel, (_truckPos - p).normalized * chaseSpd, dt * 4.0f);
                            p += z.vel * dt;
                        }
                        else
                        {
                            p += z.vel * dt;
                        }

                        // Boids 尸群软体积排斥力（广角同步扩至 16.0u，100+ 尸潮仍稳跑 60FPS！）
                        if (!z.isBoss && distToTruck < 16.0f)
                        {
                            Vector2 sepPush = Vector2.zero;
                            for (int j = 0; j < _zombies.Count; j++)
                            {
                                if (j == i) continue;
                                StreetZombie oz = _zombies[j];
                                if (oz.launched || oz.tr == null) continue;
                                Vector3 op = oz.tr.localPosition;
                                float dx = p.x - op.x;
                                if (dx > 1.25f || dx < -1.25f) continue;
                                float dy = p.y - op.y;
                                if (dy > 0.85f || dy < -0.85f) continue;
                                Vector2 diff = new Vector2(dx, dy);
                                Vector2 isoDiff = new Vector2(dx, dy * 1.75f);
                                float minSep = oz.isBoss ? 1.08f : 0.58f;
                                float sqrD = isoDiff.sqrMagnitude;
                                if (sqrD < minSep * minSep && sqrD > 0.0001f)
                                {
                                    float d = Mathf.Sqrt(sqrD);
                                    sepPush += (diff / Mathf.Max(0.05f, diff.magnitude)) * ((minSep - d) * 2.8f);
                                }
                            }
                            p += Vector2.ClampMagnitude(sepPush, 2.2f) * dt;
                        }

                        p = ClampToIsoArena(p);
                    }

                    // 屏外远距降频优化：广角 17.5u 内满帧骨骼步态，屏外远怪降频保障 110+ 尸群 60FPS！
                    if (distToTruck < 17.5f || z.isBoss || (++z.offscreenSkipCtr & 3) == 0)
                    {
                        z.puppet?.TickVisual(
                            distToTruck < 17.5f || z.isBoss ? dt : dt * 4f,
                            p,
                            z.vel,
                            attacking: distToTruck < 1.65f,
                            bossSlamTelegraph01: bossTelegraph01,
                            hitFlashTimer: z.hitFlash,
                            frozenTimer: z.frozenTimer,
                            squashTimer: z.squashTimer);
                    }
                    else
                    {
                        z.tr.localPosition = new Vector3(p.x, p.y, 0f);
                    }

                    // 世界血条策略：按实时相机视口动态判定屏内可见，普通怪受伤浮现、精英与尸王常驻显示！
                    if (z.hpBarRoot != null)
                    {
                        Vector2 curZp = z.tr.localPosition;
                        Vector2 camHalf = GetCameraHalfExtentsWorld();
                        Vector2 camC = CameraCenterWorld;
                        bool inScreen = Mathf.Abs(curZp.x - camC.x) < camHalf.x + 1.0f && Mathf.Abs(curZp.y - camC.y) < camHalf.y + 1.0f;
                        bool hurtOrElite = z.isBoss || z.isArmored || z.isBoomer || z.isSpitter || z.isCharger || z.isPyro || z.isHazmat || (z.hp < z.maxHp * 0.992f);
                        bool showBar = inScreen && hurtOrElite;
                        if (z.hpBarRoot.gameObject.activeSelf != showBar)
                            z.hpBarRoot.gameObject.SetActive(showBar);
                        if (showBar)
                        {
                            float barY = z.isBoss ? 1.48f : (z.isBoomer ? 1.04f : 1.06f);
                            z.hpBarRoot.localPosition = new Vector3(curZp.x, curZp.y + barY, 0f);
                            float ratio = z.maxHp > 0f ? Mathf.Clamp01(z.hp / z.maxHp) : 0f;
                            z.hpLagRatio = Mathf.MoveTowards(Mathf.Max(ratio, z.hpLagRatio), ratio, dt * 2.6f);
                            float barH = z.isBoss ? (0.138f - 0.032f) : ((z.isArmored || z.isBoomer) ? (0.088f - 0.032f) : (0.074f - 0.032f));
                            if (z.hpFillTr != null) z.hpFillTr.localScale = new Vector3(z.hpInnerW * ratio, barH, 1f);
                            if (z.hpLagTr != null) z.hpLagTr.localScale = new Vector3(z.hpInnerW * z.hpLagRatio, barH, 1f);
                        }
                    }

                    float hitR = z.isBoss ? (ramHitRadius + 0.30f) : ramHitRadius;
                    if (distToTruck < hitR)
                    {
                        Vector2 hitDir = (_truckVel.sqrMagnitude > 0.2f ? _truckVel.normalized : (p - _truckPos).normalized);
                        Vector2 toZombieDir = (p - _truckPos).sqrMagnitude > 0.001f ? (p - _truckPos).normalized : _truckFacing;
                        float frontDot = Vector2.Dot(toZombieDir, _truckFacing);
                        float isoSpeed = _isoVel.magnitude;

                        if (z.frozenTimer > 0f && !z.isBoss)
                        {
                            SpawnElectricHitBurst(p + new Vector2(0f, 0.25f), 0.78f);
                            if (RunMods.cryoShotLevel > 0) RecordGain(SurvRes.Scrap, 2);
                            _toonTruckRig?.TriggerRamImpact();
                            AddTrauma(0.22f, hitDir);
                            TriggerHitStop(0.024f);
                            DamageCityZombie(z, z.hp + 50f, hitDir, isCrit: true);
                        }
                        else if (nitroOn || _goldDozerTimer > 0f)
                        {
                            _toonTruckRig?.TriggerRamImpact();
                            AddTrauma(0.24f, hitDir);
                            TriggerHitStop(0.022f);
                            DamageCityZombie(z, ramDmg, hitDir, isCrit: true);
                            SpawnHitSparks(p + new Vector2(0f, 0.2f), new Color(1f, 0.85f, 0.32f, 1f), 5);
                        }
                        else if (!z.isBoss && !z.isBoomer && !z.isArmored && isoSpeed > 1.85f && frontDot > 0.30f && z.contactCd <= 0f)
                        {
                            // 正面车头高速撞击普通丧尸：零掉血！车体微压 + 顿帧 + 冲击波 + 暴击飞尸（飞尸还能保龄球连锁撞翻后排！）
                            z.contactCd = 0.40f;
                            float boostRam = ramDmg * (1.12f + isoSpeed * 0.14f);
                            _toonTruckRig?.TriggerRamImpact();
                            AddTrauma(0.22f, hitDir);
                            TriggerHitStop(0.022f);
                            ForestAudioManager.Play(GameSfx.TruckRam, 0.72f, 0.08f, 0.10f);
                            SpawnHitSparks(p + new Vector2(0f, 0.22f), new Color(1f, 0.84f, 0.28f, 1f), 6);
                            if (isoSpeed > 3.2f)
                                SpawnShockwaveRing(p, new Color(1f, 0.78f, 0.32f, 0.85f), 1.45f, 0.20f);
                            DamageCityZombie(z, boostRam, hitDir, isCrit: isoSpeed > 3.2f);
                        }
                        else if (!z.isBoss && isoSpeed > 2.0f && frontDot > 0.25f && z.contactCd <= 0f)
                        {
                            // 正面硬撞重甲/自爆胖子：重甲正面减伤 45%，且车体承受真实装甲反震损耗！
                            z.contactCd = 0.42f;
                            float zU = ForestCityVectorVfx.WorldToIso(p).x;
                            float dAtk = zU >= 7.5f ? 1.75f : (zU >= -7.5f ? 1.30f : 1.0f);
                            DamageTruckArmor((z.isBoomer ? 30f : 12.5f) * dAtk, ignoreZoneDr: false);
                            _toonTruckRig?.TriggerRamImpact();
                            SpawnHitSparks(p + new Vector2(0f, 0.25f), new Color(1f, 0.56f, 0.24f, 1f), 5);
                            DamageCityZombie(z, ramDmg * (z.isArmored ? 0.55f : 1f), hitDir, isCrit: false);
                            if (IsSettling || _wreckCinematicTimer > 0f) return;
                        }
                        else if (z.contactCd <= 0f)
                        {
                            // 低速被尸潮围堵或侧/尾部遭扑咬：持续啃噬车体耐久，越往深区伤害越高！
                            z.contactCd = 0.44f;
                            float zU = ForestCityVectorVfx.WorldToIso(p).x;
                            float dAtk = zU >= 7.5f ? 1.75f : (zU >= -7.5f ? 1.30f : 1.0f);
                            float zDmg = (z.isBoss ? 45f : (z.isBoomer ? 34f : (z.isCharger ? (z.chargeRunTimer > 0f ? 32f : 22f) : (z.isHazmat ? 28f : (z.isPyro ? 26f : (z.isArmored ? 24f : (z.isRunner ? 15f : 16f))))))) * dAtk;
                            if (z.isBoomer)
                            {
                                SpawnExplosionBurst(p, new Color(0.52f, 1f, 0.36f, 1f), 1.02f);
                                DamageZombiesInRadius(p, 2.4f, 75f, isCrit: false);
                                LaunchZombie(z, hitDir);
                            }
                            DamageTruckArmor(zDmg, ignoreZoneDr: false);
                            _truckPos += (_truckPos - p).normalized * 0.16f;
                            if (IsSettling || _wreckCinematicTimer > 0f) return;
                        }
                    }
                }
                else
                {
                    z.launchT += dt;
                    z.ragdollGroundPos += z.ragdollHorizVel * dt;
                    z.ragdollHorizVel = Vector2.Lerp(z.ragdollHorizVel, Vector2.zero, Mathf.Min(1f, dt * 1.4f));

                    // 【保龄球连锁击飞】被战车撞飞的尸骸在高速飞行前 0.34s 内，可将后排站立丧尸整片撞翻连锁暴击！
                    if (z.launchT < 0.34f && z.ragdollBowlCount < 2 && z.ragdollHorizVel.sqrMagnitude > 3.2f)
                    {
                        Vector2 bowlDir = z.ragdollHorizVel.normalized;
                        for (int j = 0; j < _zombies.Count && z.ragdollBowlCount < 2; j++)
                        {
                            if (j == i) continue;
                            StreetZombie oz = _zombies[j];
                            if (oz.launched || oz.isBoss || oz.tr == null) continue;
                            Vector3 op = oz.tr.localPosition;
                            float dx = z.ragdollGroundPos.x - op.x;
                            float dy = z.ragdollGroundPos.y - op.y;
                            if (dx * dx + dy * dy < 0.62f)
                            {
                                z.ragdollBowlCount++;
                                SpawnHitSparks(op + new Vector3(0f, 0.28f, 0f), new Color(1f, 0.86f, 0.36f, 1f), 3);
                                DamageCityZombie(oz, Mathf.Max(46f, oz.maxHp * 0.78f), bowlDir, isCrit: true);
                            }
                        }
                    }

                    z.ragdollHeight += z.ragdollVelZ * dt;
                    z.ragdollVelZ -= 15.5f * dt;
                    if (z.ragdollHeight <= 0f)
                    {
                        z.ragdollHeight = 0f;
                        if (!z.ragdollBounced)
                        {
                            z.ragdollBounced = true;
                            z.ragdollVelZ = 1.9f;
                            z.ragdollHorizVel *= 0.48f;
                            SpawnExhaustPuff(z.ragdollGroundPos, 0.26f, new Color(0.60f, 0.58f, 0.54f, 0.46f));
                        }
                        else
                        {
                            z.ragdollVelZ = 0f;
                            z.ragdollHorizVel *= 0.65f;
                        }
                    }
                    z.tr.localPosition = new Vector3(z.ragdollGroundPos.x, z.ragdollGroundPos.y, 0f);
                    float fadeAlpha = 1f - Mathf.Clamp01((z.launchT - 0.42f) / 0.34f);
                    z.puppet?.TickRagdoll(dt, fadeAlpha, z.ragdollHeight, z.ragdollSpinDir);
                    if (z.launchT >= 0.76f)
                    {
                        if (z.slamTargetTr != null) KillGo(z.slamTargetTr.gameObject);
                        if (z.hpBarRoot != null) KillGo(z.hpBarRoot.gameObject);
                        KillGo(z.tr.gameObject);
                        _zombies.RemoveAt(i);
                    }
                }
            }
        }

        void TickAmbientSpawns(float dt)
        {
            _orbSpawnTimer -= dt * (1f + _sim.LeaderGearTiers[(int)LeaderGearSlot.Goggles] * 0.08f);
            if (_orbSpawnTimer <= 0f)
            {
                _orbSpawnTimer = Mathf.Max(3.6f, 6.0f - HeatLevel * 0.45f);
                if (_orbs.Count < 7)
                {
                    float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    Vector2 p = ClampToIsoArena(_truckPos + new Vector2(Mathf.Cos(ang) * 4.6f, Mathf.Sin(ang) * 2.8f));
                    SpawnRandomSkillOrb(p);
                }
            }

            // 持续成群涌现高密度尸潮（自适应刷在实时广角屏幕外缘之外，彻底杜绝视野内突然凭空刷怪！）
            _ambientZombieTimer -= dt * (1.05f + HeatLevel * 0.22f);
            if (_ambientZombieTimer <= 0f)
            {
                _ambientZombieTimer = 1.25f;
                int hordeCap = 108 + HeatLevel * 8;
                if (_zombies.Count < hordeCap)
                {
                    int batch = Mathf.Min(6 + _rng.Next(0, 3), hordeCap - _zombies.Count);
                    Vector2 camHalf = GetCameraHalfExtentsWorld();
                    float edgeDist = Mathf.Max(camHalf.x + 2.6f, camHalf.y * 0.88f + 2.2f);
                    float fwdAng = Mathf.Atan2(_truckFacing.y, _truckFacing.x);
                    float clusterAng = fwdAng + ((float)_rng.NextDouble() - 0.5f) * 1.85f;
                    float dist = edgeDist + (float)_rng.NextDouble() * 2.2f;
                    Vector2 clusterCenter = ClampToIsoArena(CameraCenterWorld + new Vector2(Mathf.Cos(clusterAng) * dist, Mathf.Sin(clusterAng) * dist * 0.72f));
                    // 兜底安全检查：若贴地图边被夹回屏幕内，改往对侧街口刷出，绝不贴脸凭空生成
                    if (Mathf.Abs(clusterCenter.x - CameraCenterWorld.x) < camHalf.x + 0.6f &&
                        Mathf.Abs(clusterCenter.y - CameraCenterWorld.y) < camHalf.y + 0.6f)
                    {
                        float oppAng = clusterAng + Mathf.PI;
                        clusterCenter = ClampToIsoArena(CameraCenterWorld + new Vector2(Mathf.Cos(oppAng) * dist, Mathf.Sin(oppAng) * dist * 0.72f));
                    }
                    for (int k = 0; k < batch; k++)
                    {
                        float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                        float r = 0.55f + (float)_rng.NextDouble() * 1.65f;
                        Vector2 p = ClampToIsoArena(clusterCenter + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.56f));
                        SpawnStreetZombie(p, 500 + _rng.Next(0, 999), isBoss: false);
                    }
                }
            }
        }

        Vector2 ClampToIsoArena(Vector2 w)
        {
            Vector2 iso = ForestCityVectorVfx.WorldToIso(w);
            iso.x = Mathf.Clamp(iso.x, -IsoClamp + 0.5f, IsoClamp - 0.5f);
            iso.y = Mathf.Clamp(iso.y, -IsoClamp + 0.5f, IsoClamp - 0.5f);
            return ForestCityVectorVfx.Iso(iso.x, iso.y);
        }

        StreetZombie FindBestTargetZombie(float maxRange)
        {
            StreetZombie best = null;
            float bestD = maxRange;
            for (int i = 0; i < _zombies.Count; i++)
            {
                StreetZombie z = _zombies[i];
                if (z.launched) continue;
                float d = Vector2.Distance(_truckPos, z.tr.localPosition);
                if (z.isBoss && d <= maxRange + 0.8f) return z;
                if (d < bestD) { bestD = d; best = z; }
            }
            return best;
        }

        Transform FindStrategicBarrel(float maxRange)
        {
            for (int b = 0; b < _barrels.Count; b++)
            {
                Transform bt = _barrels[b];
                if (bt == null || Vector2.Distance(_truckPos, bt.localPosition) > maxRange) continue;
                for (int z = 0; z < _zombies.Count; z++)
                {
                    if (!_zombies[z].launched && Vector2.Distance(bt.localPosition, _zombies[z].tr.localPosition) < 2.8f)
                        return bt;
                }
            }
            return null;
        }

        void SpawnCityProjectile(string spKey, Vector3 fromPos, Vector3 toPos, StreetZombie targetZ, Transform targetBarrel, float dmg, float splashR, bool spin, bool isCrit, bool cryoProc)
        {
            bool isTracerBolt = spKey == "vfx_tracer_bolt";
            var go = new GameObject("CityProj_" + spKey);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = fromPos;
            go.transform.localScale = isTracerBolt
                ? new Vector3(isCrit ? 1.15f : 0.94f, isCrit ? 0.72f : 0.56f, 1f)
                : new Vector3(splashR > 0f ? 0.54f : 0.68f, splashR > 0f ? 0.54f : 0.68f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            if (isTracerBolt && _tracerBoltSprite != null)
            {
                sr.sprite = _tracerBoltSprite;
                sr.color = cryoProc ? new Color(0.55f, 0.96f, 1f, 1f) : (isCrit ? new Color(1f, 0.96f, 0.45f, 1f) : new Color(1f, 0.76f, 0.24f, 1f));
            }
            else
            {
                sr.sprite = ForestArt.Get(spKey, () => _tracerBoltSprite ?? ForestArt.Get("proj_arrow", ForestPlaceholderArt.LogPile));
            }
            sr.sortingOrder = 9500;
            Vector3 dir = toPos - fromPos;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, ang);

            // 高辨识度发光曳光弹尾迹！
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = ForestCityVectorVfx.GetAdditiveMaterial();
            lr.sortingOrder = 9480;
            lr.startWidth = splashR > 0f ? 0.16f : (isTracerBolt ? (isCrit ? 0.18f : 0.14f) : 0.10f);
            lr.endWidth = 0.015f;
            Color trCol = cryoProc ? new Color(0.45f, 0.95f, 1f, 0.95f) : (isCrit ? new Color(1f, 0.90f, 0.30f, 1f) : new Color(1f, 0.64f, 0.18f, 0.92f));
            lr.startColor = trCol;
            lr.endColor = new Color(trCol.r, trCol.g, trCol.b, 0f);
            lr.positionCount = 2;
            lr.SetPosition(0, fromPos);
            lr.SetPosition(1, fromPos);

            _projectiles.Add(new CityProjectile
            {
                tr = go.transform,
                sr = sr,
                tracerLr = lr,
                fromPos = fromPos,
                toPos = toPos,
                targetZombie = targetZ,
                targetBarrel = targetBarrel,
                damage = dmg,
                splashRadius = splashR,
                spin = spin,
                isCrit = isCrit,
                cryoProc = cryoProc,
                t = 0f,
                dur = Mathf.Clamp(dir.magnitude / (isTracerBolt ? 16.5f : 13.5f), 0.08f, 0.24f),
            });
        }

        void SpawnShellCasing(Vector3 origin, Vector2 fireDir)
        {
            if (_arenaRoot == null || _shellCasingSprite == null || _puffs.Count > 82) return;
            Vector2 n = fireDir.sqrMagnitude > 0.01f ? fireDir.normalized : Vector2.right;
            Vector2 ejectDir = new Vector2(-n.y, n.x) * ((_rng.Next(0, 2) == 0 ? 1f : -1f) * (1.2f + (float)_rng.NextDouble() * 0.9f));
            var go = new GameObject("BrassShell");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = origin;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f);
            go.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _shellCasingSprite;
            Color brass = new Color(1f, 0.84f, 0.34f, 0.95f);
            sr.color = brass;
            sr.sortingOrder = 9520;
            _puffs.Add(new PuffFx
            {
                tr = go.transform,
                sr = sr,
                life = 0.28f,
                maxLife = 0.28f,
                vel = new Vector3(ejectDir.x, ejectDir.y + 1.15f, 0f),
                growRate = -0.35f,
                tint = brass,
            });
        }

        void TickCityProjectiles(float dt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                CityProjectile p = _projectiles[i];
                if (p.tr == null) { _projectiles.RemoveAt(i); continue; }
                p.t += dt;
                if (p.targetZombie != null && !p.targetZombie.launched && p.targetZombie.tr != null)
                    p.toPos = p.targetZombie.tr.localPosition + new Vector3(0f, 0.28f, 0f);
                else if (p.targetBarrel != null)
                    p.toPos = p.targetBarrel.localPosition + new Vector3(0f, 0.25f, 0f);

                float u = Mathf.Clamp01(p.t / Mathf.Max(0.05f, p.dur));
                Vector3 cur = Vector3.Lerp(p.fromPos, p.toPos, u);
                if (p.splashRadius > 0.1f) cur.y += Mathf.Sin(u * Mathf.PI) * 0.65f; // 榴弹真实抛物线弧度！
                p.tr.localPosition = cur;
                if (p.tracerLr != null)
                {
                    Vector3 tail = Vector3.Lerp(p.fromPos, p.toPos, Mathf.Max(0f, u - 0.30f));
                    p.tracerLr.SetPosition(0, cur);
                    p.tracerLr.SetPosition(1, tail);
                }
                if (p.spin) p.tr.Rotate(0f, 0f, -720f * dt);

                if (u >= 1f)
                {
                    if (p.targetBarrel != null)
                    {
                        int bIdx = _barrels.IndexOf(p.targetBarrel);
                        if (bIdx >= 0) DetonateBarrel(bIdx);
                    }
                    else if (p.splashRadius > 0.1f)
                    {
                        SpawnExplosionBurst(p.toPos, new Color(1f, 0.52f, 0.16f, 1f), 0.85f);
                        DamageZombiesInRadius(p.toPos, p.splashRadius, p.damage, p.isCrit);
                    }
                    else if (p.targetZombie != null && !p.targetZombie.launched)
                    {
                        Vector2 dir = ((Vector2)(p.toPos - p.fromPos)).normalized;
                        DamageCityZombie(p.targetZombie, p.damage, dir, p.isCrit);
                        SpawnHitSparks(p.toPos, p.isCrit ? new Color(1f, 0.88f, 0.26f, 1f) : Color.white, p.isCrit ? 5 : 2);
                    }
                    if (p.cryoProc)
                    {
                        SpawnElectricHitBurst(p.toPos, 0.85f);
                        for (int z = 0; z < _zombies.Count; z++)
                            if (!_zombies[z].launched && Vector2.Distance(p.toPos, _zombies[z].tr.localPosition) <= 2.3f)
                                _zombies[z].frozenTimer = Mathf.Max(_zombies[z].frozenTimer, 2.4f);
                    }
                    KillGo(p.tr.gameObject);
                    _projectiles.RemoveAt(i);
                }
            }
            TickEnemyAcidBolts(dt);
        }

        void SpawnEnemyAcidBolt(Vector2 fromPos, Vector2 targetPos, float damage)
        {
            if (_arenaRoot == null || _enemyAcidBolts.Count >= 14) return;
            var go = new GameObject("EnemyAcidBolt");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = fromPos;
            go.transform.localScale = new Vector3(0.46f, 0.46f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _softGlowSprite;
            sr.color = new Color(0.42f, 1f, 0.30f, 0.96f);
            sr.sortingOrder = 9640;

            float dist = Vector2.Distance(fromPos, targetPos);
            _enemyAcidBolts.Add(new EnemyAcidBolt
            {
                tr = go.transform,
                fromPos = fromPos,
                toPos = targetPos,
                damage = damage,
                t = 0f,
                dur = Mathf.Clamp(dist / 6.2f, 0.42f, 1.05f),
            });
        }

        void TickEnemyAcidBolts(float dt)
        {
            for (int i = _enemyAcidBolts.Count - 1; i >= 0; i--)
            {
                EnemyAcidBolt b = _enemyAcidBolts[i];
                if (b.tr == null) { _enemyAcidBolts.RemoveAt(i); continue; }
                b.t += dt;
                float u = Mathf.Clamp01(b.t / Mathf.Max(0.1f, b.dur));
                Vector3 cur = Vector3.Lerp(b.fromPos, b.toPos, u);
                cur.y += Mathf.Sin(u * Mathf.PI) * 0.95f;
                b.tr.localPosition = cur;

                if (u >= 1f)
                {
                    Vector2 landPos = b.toPos;
                    SpawnExplosionBurst(landPos, new Color(0.44f, 1f, 0.32f, 1f), 0.62f);
                    if (Vector2.Distance(_truckPos, landPos) <= 1.38f)
                        DamageTruckArmor(b.damage, ignoreZoneDr: false);
                    KillGo(b.tr.gameObject);
                    _enemyAcidBolts.RemoveAt(i);
                }
            }
        }

        void DetonateBarrel(int idx)
        {
            if (idx < 0 || idx >= _barrels.Count) return;
            Transform bt = _barrels[idx];
            if (bt == null) { _barrels.RemoveAt(idx); return; }
            Vector2 bp = bt.localPosition;
            SpawnExplosionBurst(bp, new Color(1f, 0.48f, 0.14f, 1f), 1.25f);
            AddTrauma(0.48f, (bp - _truckPos).normalized);
            TriggerHitStop(0.036f);
            float radius = 3.4f * (1f + _sim.LeaderTalentLvs[0] * 0.05f) * (RunMods.barrelPowerMul > 1.2f ? 1.35f : 1f);
            DamageZombiesInRadius(bp, radius, 235f * _sim.MountedWeaponDamageMultiplier * RunMods.barrelPowerMul, isCrit: true);
            DestroyBarricadesInRadius(bp, 2.5f, 99);
            if (RunMods.barrelBonusOrb)
                SpawnRandomSkillOrb(bp);
            if (CurrentSite != null && CurrentSite.zoneIndex == 0)
            {
                NitroActiveTimer = Mathf.Max(NitroActiveTimer, 1.5f);
                OnCityToast?.Invoke("★ 【燃油爆燃】油桶引爆触发免费氮气加速 1.5s！");
            }
            KillGo(bt.gameObject);
            _barrels.RemoveAt(idx);
        }

        int DamageZombiesInRadius(Vector2 center, float radius, float dmg, bool isCrit)
        {
            int hits = 0;
            for (int i = 0; i < _zombies.Count; i++)
            {
                StreetZombie z = _zombies[i];
                if (z.launched || z.tr == null) continue;
                if (Vector2.Distance(center, z.tr.localPosition) <= radius)
                {
                    Vector2 push = ((Vector2)z.tr.localPosition - center).normalized;
                    DamageCityZombie(z, dmg, push, isCrit);
                    hits++;
                }
            }
            return hits;
        }

        void PushBackZombiesAround(Vector2 center, float radius, float pushDist, float dmg)
        {
            for (int i = 0; i < _zombies.Count; i++)
            {
                StreetZombie z = _zombies[i];
                if (z.launched || z.tr == null) continue;
                float d = Vector2.Distance(center, z.tr.localPosition);
                if (d <= radius)
                {
                    Vector2 dir = d > 0.01f ? ((Vector2)z.tr.localPosition - center).normalized : Vector2.up;
                    if (!z.isBoss)
                        z.tr.localPosition = ClampToIsoArena((Vector2)z.tr.localPosition + dir * pushDist);
                    if (dmg > 0f)
                        DamageCityZombie(z, dmg, dir, isCrit: false);
                }
            }
        }

        void DamageCityZombie(StreetZombie z, float dmg, Vector2 hitDir, bool isCrit)
        {
            if (z == null || z.launched) return;
            if (z.isArmored && !isCrit)
            {
                dmg *= 0.72f;
                SpawnHitSparks(z.tr.localPosition + new Vector3(0f, 0.35f, 0f), new Color(0.85f, 0.92f, 1f, 1f), 2);
            }
            z.hp -= dmg;
            z.hitFlash = 0.11f;
            z.squashTimer = 0.14f;
            z.puppet?.TriggerHitStagger();
            if (z.tr != null)
            {
                // 微幅错位散布跳字，杜绝数字糊成一团！
                Vector3 jitter = new Vector3(((float)_rng.NextDouble() - 0.5f) * 0.65f, 0.48f + (float)_rng.NextDouble() * 0.25f, 0f);
                OnCityDamageNumber?.Invoke(z.tr.position + jitter, Mathf.Max(1, Mathf.RoundToInt(dmg)), isCrit);
            }
            if (z.hp <= 0f)
                LaunchZombie(z, hitDir.sqrMagnitude > 0.01f ? hitDir : Vector2.up);
        }

        /// <summary>供外部/测试或环境机关对车体造成装甲耐久损伤。</summary>
        public void ApplyExternalDamage(float rawDmg, bool ignoreZoneDr = true)
        {
            DamageTruckArmor(rawDmg, ignoreZoneDr);
        }

        void DamageTruckArmor(float rawDmg, bool ignoreZoneDr)
        {
            if (IsSettling || _wreckCinematicTimer > 0f || Stats.IsInvulnerableNow || NitroActiveTimer > 0f || _goldDozerTimer > 0f || ShieldImmuneTimer > 0f) return;
            float mul = (!ignoreZoneDr && ActivePoi != null) ? Stats.DamageTakenMulInZone : Stats.DamageTakenMulInOpen;
            float finalDmg = Mathf.Max(2.0f, rawDmg * mul);
            TruckHp = Mathf.Max(0f, TruckHp - finalDmg);
            _truckHitFlash = 0.16f;
            AddTrauma(0.24f);
            SpawnHitSparks(_truckPos + new Vector2(0f, 0.25f), new Color(1f, 0.42f, 0.28f, 1f), 4);

            if (TruckHp <= 0f && !IsSettling && _wreckCinematicTimer <= 0f)
            {
                // 触发 1.12s 战车损毁连锁大爆炸慢镜头演出，车体瞬间焦黑碳化！
                _wreckCinematicTimer = 1.12f;
                _wreckBlastStep = 0;
                _toonTruckRig?.SetWreckedCharred(true);
                SpawnExplosionBurst(_truckPos + new Vector2(0f, 0.22f), new Color(1f, 0.42f, 0.12f, 1f), 1.32f);
                SpawnShockwaveRing(_truckPos, new Color(1f, 0.36f, 0.14f, 1f), 3.6f, 0.45f);
                AddTrauma(0.78f);
                ForestAudioManager.Play(GameSfx.BarrelExplode, 1.0f, 0.02f, 0.10f);
                OnCityToast?.Invoke("★ 战车装甲彻底损毁！紧急弃车逃生...");
            }
        }

        void LaunchZombie(StreetZombie z, Vector2 dir)
        {
            if (z.launched) return;
            z.launched = true;
            z.launchT = 0f;
            z.launchVel = new Vector3(dir.x * 5.8f, Mathf.Abs(dir.y) * 2.6f + 4.4f, 0f);
            z.ragdollGroundPos = z.tr != null ? (Vector2)z.tr.localPosition : _truckPos;
            z.ragdollHorizVel = (dir.sqrMagnitude > 0.01f ? dir.normalized : Vector2.right) * (z.isBoss ? 3.4f : 5.4f);
            z.ragdollHeight = 0.10f;
            z.ragdollVelZ = z.isBoss ? 3.2f : 4.8f;
            z.ragdollSpinDir = dir.x >= 0f ? -1f : 1f;
            z.ragdollBounced = false;
            if (z.slamTargetTr != null) z.slamTargetTr.gameObject.SetActive(false);
            if (z.chargeLineTr != null) z.chargeLineTr.gameObject.SetActive(false);
            if (z.hpBarRoot != null) z.hpBarRoot.gameObject.SetActive(false);
            // 不再隐藏投影：让阴影贴地跟随抛物线轨迹，彻底告别“悬空浮尸”！
            AddTrauma(z.isBoss ? 0.52f : 0.14f, dir);
            if (z.isBoss) TriggerHitStop(0.042f);

            KillStreak++;
            KillStreakTimer = 4.6f;

            // 割草连斩里程碑播报（×10 / ×25 / ×50 / ×80 / ×120）+ 升调爽感音效！
            if (KillStreak >= 10 && KillStreak != _lastStreakMilestone &&
                (KillStreak == 10 || KillStreak == 25 || KillStreak == 50 || KillStreak == 80 || KillStreak == 120))
            {
                _lastStreakMilestone = KillStreak;
                string title = KillStreak >= 120 ? "末日割草之神"
                             : (KillStreak >= 80 ? "末日清道夫"
                             : (KillStreak >= 50 ? "无双割草机"
                             : (KillStreak >= 25 ? "公路死神" : "尸潮收割")));
                OnCityToast?.Invoke($"★ {KillStreak}连斩 · {title}！搜刮提速 +{KillStreakScavengeBonusPct}%");
                ForestAudioManager.PlayCombo(GameSfx.UpgradeBurst, 0.78f, 0.05f, Mathf.Min(8, KillStreak / 10), 0.92f, 0.07f);
                AddTrauma(0.18f);
            }

            // 多层物理溅射反馈：暗色漫画溅痕 + 抛物线飞散骨屑/零件碎片 + Boss/重击冲击波！
            if (z.tr != null)
            {
                Color splatCol = z.isBoomer ? new Color(0.32f, 0.78f, 0.24f, 0.56f) : new Color(0.13f, 0.17f, 0.13f, 0.48f);
                SpawnGroundDecal(z.tr.localPosition, z.isBoss ? 1.55f : 0.68f, splatCol, 7.5f);
                SpawnComicDebris(z.tr.localPosition + new Vector3(0f, 0.28f, 0f), dir, z.isArmored ? new Color32(196, 206, 222, 255) : new Color32(118, 146, 98, 255), z.isBoss ? 8 : 4);
                if (z.isBoss)
                    SpawnShockwaveRing(z.tr.localPosition, new Color(1f, 0.45f, 0.24f, 1f), 3.4f, 0.42f);
            }

            if (z.isBoomer && z.tr != null)
            {
                SpawnExplosionBurst(z.tr.localPosition, new Color(0.45f, 1f, 0.36f, 1f), 0.90f);
                DamageZombiesInRadius(z.tr.localPosition, 2.3f, 70f, isCrit: false);
            }
            if (z.isPyro && z.tr != null)
            {
                SpawnExplosionBurst(z.tr.localPosition, new Color(1f, 0.48f, 0.14f, 1f), 1.05f);
                SpawnFirePuddleAt(z.tr.localPosition, 3.2f, 24f);
                DamageZombiesInRadius(z.tr.localPosition, 2.4f, 82f, isCrit: false);
            }
            if (z.isHazmat && z.tr != null)
            {
                SpawnShockwaveRing(z.tr.localPosition, new Color(0.28f, 0.92f, 1f, 1f), 2.8f, 0.34f);
                SpawnExplosionBurst(z.tr.localPosition, new Color(0.32f, 0.90f, 1f, 1f), 0.85f);
                DamageZombiesInRadius(z.tr.localPosition, 2.2f, 64f, isCrit: false);
            }

            if (z.isBoss)
            {
                int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
                RecordGain(SurvRes.MutantChip, 2 + zIdx);
                RecordGain(SurvRes.HeroMedal, 2);
                RecordGain(SurvRes.Scrap, 12);
                if (z.tr != null)
                {
                    Vector2 bp = z.tr.localPosition;
                    SpawnOverclockPod(ClampToIsoArena(bp + new Vector2(0.45f, 0.22f)));
                    SpawnSkillOrbOfKind(CitySkillOrbKind.MegaMagnet, ClampToIsoArena(bp + new Vector2(-0.55f, -0.22f)));
                }
                OnCityToast?.Invoke($"★ 击毙首领【{(CurrentSite != null ? CurrentSite.bossName : "区域尸王")}】！掉落【超频芯片舱】(3选1) 与芯片+{2 + zIdx}！");
            }
            else
            {
                if (_rng.NextDouble() < 0.12) RecordGain(SurvRes.Scrap, 1);
                if ((z.isArmored || z.isBoomer || z.isSpitter || z.isCharger || z.isPyro || z.isHazmat) && _orbs.Count < 3 && _rng.NextDouble() < 0.22)
                    SpawnRandomSkillOrb(z.tr.localPosition);
                if (CurrentSite != null)
                {
                    if (CurrentSite.zoneIndex == 0 && _rng.NextDouble() < 0.08)
                        NitroActiveTimer = Mathf.Max(NitroActiveTimer, 1.5f);
                    else if (CurrentSite.zoneIndex == 3 && z.isBoomer)
                    {
                        float zh = MaxTruckHp * 0.08f;
                        TruckHp = Mathf.Min(MaxTruckHp, TruckHp + zh);
                        OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.85f), Mathf.RoundToInt(zh));
                    }
                }
            }
            CurrentCargo = Mathf.Min(MaxCargo, CurrentCargo + (z.isBoss ? 8 : 1));
        }

        void RecordGain(SurvRes r, int amt)
        {
            if (amt <= 0) return;
            SessionGains[r] = (SessionGains.TryGetValue(r, out int cur) ? cur : 0) + amt;
            OnStreetPickup?.Invoke(r, amt);
        }

        int ActiveCargoLayerCount()
        {
            float ratio = MaxCargo > 0 ? CurrentCargo / (float)MaxCargo : 0f;
            return Mathf.Clamp(Mathf.CeilToInt(ratio * 7f - 0.05f), 0, 7);
        }

        // =====================================================================
        // 真四向 2:1 战车底盘切换 + 车灯体积光 + 漂移悬架动态 + 炮塔后坐力
        // =====================================================================
        public void RefreshTruckPaintSkin()
        {
            if (_toonTruckRig != null && _sim != null)
                _toonTruckRig.ApplyPaintSkin(_sim.SelectedTruckPaint);
        }

        void SyncTruckVisual(float dt)
        {
            if (_truckRoot == null) return;

            if (_turretRecoil > 0f) _turretRecoil = Mathf.Max(0f, _turretRecoil - dt * 8.5f);
            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= dt;
                if (_muzzleFlashTimer <= 0f && _muzzleFlashTr != null)
                    _muzzleFlashTr.gameObject.SetActive(false);
            }
            if (_truckHitFlash > 0f) _truckHitFlash = Mathf.Max(0f, _truckHitFlash - dt);

            float speed = _truckVel.magnitude;
            _truckRoot.localPosition = new Vector3(_truckPos.x, _truckPos.y, 0f);
            int baseSort = Mathf.RoundToInt(-_truckPos.y * 100f);

            // 1. 驱动真 360° 丝滑转向 3D 美漫描边战车（四轮花纹滚动 + 前轮 Ackermann 摆角 + 弹簧侧倾 + 独立 360° 炮塔）
            _toonTruckRig?.SyncFrame(
                dt,
                _truckPos,
                _truckVel,
                _truckFacing,
                _lastTurretAimWorldPos,
                _turretRecoil,
                ActiveCargoLayerCount(),
                baseSort,
                hitFlash: _truckHitFlash > 0f,
                goldDozer: _goldDozerTimer > 0f,
                shieldOn: ShieldImmuneTimer > 0f,
                nitroOn: NitroActiveTimer > 0f);

            if (_muzzleFlashSr != null) _muzzleFlashSr.sortingOrder = baseSort + 14;

            // 2. 动态前大灯体积光锥始终跟随真实 360° 航向柔和铺亮前方路面
            if (_headlightPivotTr != null)
            {
                _headlightPivotTr.localPosition = _truckPos + _truckFacing * 0.62f + new Vector2(0f, 0.04f);
                float hAng = Mathf.Atan2(_truckFacing.y, _truckFacing.x) * Mathf.Rad2Deg;
                _headlightPivotTr.localRotation = Quaternion.Euler(0f, 0f, hAng);
            }

            // 3. 贴合 2:1 地面压扁透视的车头破风冲击波与排气管喷射火舌（彻底杜绝青×黄染绿爪！）
            bool boostVis = NitroActiveTimer > 0f || _goldDozerTimer > 0f;
            float fAng = Mathf.Atan2(_truckFacing.y, _truckFacing.x) * Mathf.Rad2Deg;
            if (_nitroWindPivotTr != null)
            {
                _nitroWindPivotTr.gameObject.SetActive(boostVis);
                if (boostVis)
                {
                    // 紧贴车头防撞梁前端并压扁透视，不再悬空伸出车头一大截！
                    _nitroWindPivotTr.localPosition = _truckPos + _truckFacing * 0.78f + new Vector2(0f, 0.10f);
                    _nitroWindPivotTr.localRotation = Quaternion.Euler(0f, 0f, fAng);
                    float wPulse = 0.72f + Mathf.Abs(Mathf.Sin(Time.time * 26f)) * 0.10f;
                    _nitroWindPivotTr.localScale = new Vector3(wPulse * 0.85f, wPulse * 0.62f, 1f);
                    if (_nitroWindSr != null)
                    {
                        // 黄金推土铲改用星芒暖金流光，氮气保留干净冷白青色（绝不拿青图乘黄染成绿色！）
                        if (_goldDozerTimer > 0f)
                        {
                            _nitroWindSr.sprite = _muzzleStarSprite;
                            _nitroWindSr.color = new Color(1f, 0.84f, 0.28f, 0.72f);
                        }
                        else
                        {
                            _nitroWindSr.sprite = ForestArt.Get("vfx_nitro_wind", () => _muzzleStarSprite);
                            _nitroWindSr.color = new Color(0.86f, 0.97f, 1f, 0.68f);
                        }
                        _nitroWindSr.sortingOrder = baseSort + 16;
                    }
                }
            }
            if (_nitroFlamePivotTr != null)
            {
                _nitroFlamePivotTr.gameObject.SetActive(NitroActiveTimer > 0f);
                if (NitroActiveTimer > 0f)
                {
                    _nitroFlamePivotTr.localPosition = _truckPos - _truckFacing * 0.98f + new Vector2(0f, 0.18f);
                    _nitroFlamePivotTr.localRotation = Quaternion.Euler(0f, 0f, fAng);
                    float fPulse = 0.68f + Mathf.Abs(Mathf.Sin(Time.time * 32f)) * 0.22f;
                    _nitroFlamePivotTr.localScale = new Vector3(fPulse, 0.56f, 1f);
                    if (_nitroFlameSr != null) _nitroFlameSr.sortingOrder = baseSort + (_truckFacing.y > 0.1f ? 6 : -3);
                }
            }

            if (speed > 0.55f && !boostVis)
            {
                _dustTick -= dt;
                if (_dustTick <= 0f)
                {
                    _dustTick = 0.16f;
                    Vector2 tailPos = _truckPos - _truckFacing * 0.78f + new Vector2(0f, 0.16f);
                    SpawnExhaustPuff(tailPos, 0.18f, new Color(0.88f, 0.86f, 0.80f, 0.42f));
                }
            }

            // 4. 紧凑车底世界耐久条 + 3 阶段车损冒烟/黑烟火花 + <35% 红边危急警告遮罩！
            float hpRatio = MaxTruckHp > 0f ? Mathf.Clamp01(TruckHp / MaxTruckHp) : 0f;
            if (_truckWorldHpRoot != null)
            {
                bool showWorldBar = hpRatio < 0.985f && _wreckCinematicTimer <= 0f;
                if (_truckWorldHpRoot.gameObject.activeSelf != showWorldBar)
                    _truckWorldHpRoot.gameObject.SetActive(showWorldBar);
                if (showWorldBar)
                {
                    _truckWorldHpRoot.localPosition = new Vector3(_truckPos.x, _truckPos.y - 0.64f, 0f);
                    if (_truckWorldHpFillTr != null)
                        _truckWorldHpFillTr.localScale = new Vector3(_truckWorldHpInnerW * hpRatio, 0.125f - 0.036f, 1f);
                    if (_truckWorldHpFillSr != null)
                    {
                        if (hpRatio < 0.35f)
                        {
                            float blink = 0.72f + Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.28f;
                            _truckWorldHpFillSr.color = new Color(1f, 0.22f * blink, 0.24f * blink, 1f);
                        }
                        else if (hpRatio < 0.65f)
                            _truckWorldHpFillSr.color = new Color32(246, 178, 48, 255);
                        else
                            _truckWorldHpFillSr.color = new Color32(66, 222, 108, 255);
                    }
                }
            }

            if (hpRatio < 0.65f || _wreckCinematicTimer > 0f)
            {
                _damageSmokeTick -= dt;
                bool critical = hpRatio < 0.35f || _wreckCinematicTimer > 0f;
                if (_damageSmokeTick <= 0f)
                {
                    _damageSmokeTick = critical ? 0.13f : 0.25f;
                    Vector2 hoodPos = _truckPos + _truckFacing * 0.48f + new Vector2(0f, 0.42f);
                    if (critical)
                    {
                        SpawnExhaustPuff(hoodPos, 0.34f, new Color(0.14f, 0.14f, 0.16f, 0.78f));
                        if (_rng.NextDouble() < 0.65)
                            SpawnHitSparks(hoodPos, new Color(1f, 0.54f, 0.16f, 1f), 2);
                    }
                    else
                    {
                        SpawnExhaustPuff(hoodPos, 0.24f, new Color(0.86f, 0.88f, 0.92f, 0.56f));
                    }
                }
            }

            if (_lowHpDangerMr != null)
            {
                bool showDanger = hpRatio < 0.35f && !IsSettling;
                if (_lowHpDangerMr.gameObject.activeSelf != showDanger)
                    _lowHpDangerMr.gameObject.SetActive(showDanger);
                if (showDanger && _lowHpDangerMr.sharedMaterial != null)
                {
                    float pulse = 0.36f + Mathf.Abs(Mathf.Sin(Time.time * 6.5f)) * 0.44f;
                    _lowHpDangerMr.sharedMaterial.color = new Color(1f, 1f, 1f, pulse);
                }
            }

            // 5. 随车副驾驶英雄骨骼小人（站立于敞开货斗前排防滚架射击位）
            if (_coDriverPuppet != null)
            {
                Vector2 rearDir = -_truckFacing.normalized;
                Vector3 gp = new Vector3(_truckPos.x + rearDir.x * 0.24f, _truckPos.y + 0.46f + rearDir.y * 0.12f, 0f);
                _coDriverPuppet.SyncWorldPos(gp, null, sortingBias: 15);
            }
        }

        // =====================================================================
        // 屏幕边缘战术导航指针 + 小雷达数据提供
        // =====================================================================
        public void GetNearestNavigationTargets(out Vector2? nearestPoi, out Vector2? nearestOrb, out Vector2? nearestGate, out bool gateRecommended)
        {
            nearestPoi = null;
            nearestOrb = null;
            nearestGate = null;
            gateRecommended = (SessionGains.Count > 0 || ClearedPoiCount > 0) &&
                              (CurrentCargo >= MaxCargo * 0.72f || TruckHp < MaxTruckHp * 0.38f || ClearedPoiCount >= 2);

            float bestPoiD = 999f;
            for (int i = 0; i < _pois.Count; i++)
            {
                if (_pois[i].completed) continue;
                float d = Vector2.Distance(_truckPos, _pois[i].pos);
                if (d < bestPoiD) { bestPoiD = d; nearestPoi = _pois[i].pos; }
            }

            float bestOrbD = 999f;
            for (int i = 0; i < _orbs.Count; i++)
            {
                float d = Vector2.Distance(_truckPos, _orbs[i].pos);
                if (d < bestOrbD) { bestOrbD = d; nearestOrb = _orbs[i].pos; }
            }

            float bestGateD = 999f;
            for (int i = 0; i < _extractGatePositions.Count; i++)
            {
                float d = Vector2.Distance(_truckPos, _extractGatePositions[i]);
                if (d < bestGateD) { bestGateD = d; nearestGate = _extractGatePositions[i]; }
            }
        }

        static Vector2 WorldToRadarNorm(Vector2 worldPos)
        {
            Vector2 uv = ForestCityVectorVfx.WorldToIso(worldPos) / IsoClamp;
            return new Vector2(Mathf.Clamp(uv.x, -0.94f, 0.94f), Mathf.Clamp(uv.y, -0.94f, 0.94f));
        }

        public void FillRadarBlips(List<RadarBlip> outBlips)
        {
            outBlips.Clear();
            for (int i = 0; i < _pois.Count; i++)
            {
                if (_pois[i].completed) continue;
                outBlips.Add(new RadarBlip
                {
                    normPos = WorldToRadarNorm(_pois[i].pos),
                    kind = _pois[i].tier == 2 ? 1 : 0,
                });
            }
            for (int i = 0; i < _extractGatePositions.Count; i++)
                outBlips.Add(new RadarBlip { normPos = WorldToRadarNorm(_extractGatePositions[i]), kind = 2 });
            for (int i = 0; i < _orbs.Count; i++)
                outBlips.Add(new RadarBlip { normPos = WorldToRadarNorm(_orbs[i].pos), kind = 3 });
            for (int i = 0; i < _overclockPods.Count; i++)
                outBlips.Add(new RadarBlip { normPos = WorldToRadarNorm(_overclockPods[i].pos), kind = 5 });
            if (IsBossAlive && _bossZombie != null && _bossZombie.tr != null)
                outBlips.Add(new RadarBlip { normPos = WorldToRadarNorm((Vector2)_bossZombie.tr.localPosition), kind = 4 });
        }

        /// <summary>向战术小地图/全城总览提供均匀采样的实时尸潮红点分布（一眼看清全城哪条街僵尸最密集！）。</summary>
        public void FillZombieHeatBlips(List<Vector2> outNormPositions, int maxSamples = 36)
        {
            outNormPositions.Clear();
            int live = 0;
            for (int i = 0; i < _zombies.Count; i++)
                if (_zombies[i] != null && !_zombies[i].launched && !_zombies[i].isBoss && _zombies[i].tr != null) live++;
            if (live <= 0) return;

            int stride = Mathf.Max(1, (live + maxSamples - 1) / maxSamples);
            int seen = 0;
            for (int i = 0; i < _zombies.Count && outNormPositions.Count < maxSamples; i++)
            {
                StreetZombie z = _zombies[i];
                if (z == null || z.launched || z.isBoss || z.tr == null) continue;
                if ((seen++ % stride) != 0) continue;
                outNormPositions.Add(WorldToRadarNorm((Vector2)z.tr.localPosition));
            }
        }

        /// <summary>提供当前实时相机视口在 2:1 等距战术雷达上的精准归一化中心与旋转 -45° 后的真实宽高半尺寸。</summary>
        public void GetCameraRadarViewport(out Vector2 centerNorm, out Vector2 halfSizeNorm)
        {
            Vector2 c = CameraCenterWorld;
            Vector2 he = GetCameraHalfExtentsWorld();
            centerNorm = WorldToRadarNorm(c);
            // WorldToIso(+1,0)=(+0.5,-0.5) [长度 0.7071，沿 -45°]，WorldToIso(0,+1)=(+1,+1) [长度 1.4142，沿 +45°]
            // 扣除顶部战况卡与底部技能区约 14% 不可玩遮挡，精确映射当前可见屏幕足迹！
            float localHalfW = (he.x * 0.7071f) / IsoClamp;
            float localHalfH = (he.y * 1.18f) / IsoClamp;
            halfSizeNorm = new Vector2(Mathf.Clamp(localHalfW, 0.10f, 0.72f), Mathf.Clamp(localHalfH, 0.14f, 0.92f));
        }

        /// <summary>提供屏边多目标战术指引（最近据点、撤离门、尸王、超频舱、以及屏外尸潮最密集来袭方向）。</summary>
        public void GetOffscreenTacticalTargets(
            out Vector2? nearestPoi,
            out bool nearestPoiIsVault,
            out Vector2? nearestGate,
            out bool gateRecommended,
            out Vector2? bossPos,
            out Vector2? nearestPod,
            out Vector2 threatDirWorld,
            out int offscreenThreatCount)
        {
            GetNearestNavigationTargets(out nearestPoi, out _, out nearestGate, out gateRecommended);
            nearestPoiIsVault = false;
            if (nearestPoi.HasValue)
            {
                for (int i = 0; i < _pois.Count; i++)
                    if (!_pois[i].completed && Vector2.SqrMagnitude(_pois[i].pos - nearestPoi.Value) < 0.01f)
                    { nearestPoiIsVault = _pois[i].tier == 2; break; }
            }

            bossPos = (IsBossAlive && _bossZombie != null && _bossZombie.tr != null)
                ? (Vector2?)_bossZombie.tr.localPosition
                : null;

            nearestPod = null;
            float bestPodD = 999f;
            for (int i = 0; i < _overclockPods.Count; i++)
            {
                float d = Vector2.Distance(_truckPos, _overclockPods[i].pos);
                if (d < bestPodD) { bestPodD = d; nearestPod = _overclockPods[i].pos; }
            }

            // 统计屏外近邻（视野外 1.0~11.0u 内）丧尸重心方向，提供红色来袭波次预警
            Vector2 camC = CameraCenterWorld;
            Vector2 camHalf = GetCameraHalfExtentsWorld();
            Vector2 sumDir = Vector2.zero;
            int cnt = 0;
            for (int i = 0; i < _zombies.Count; i++)
            {
                StreetZombie z = _zombies[i];
                if (z == null || z.launched || z.tr == null) continue;
                Vector2 zp = z.tr.localPosition;
                bool inside = Mathf.Abs(zp.x - camC.x) < camHalf.x && Mathf.Abs(zp.y - camC.y) < camHalf.y;
                if (inside) continue;
                Vector2 diff = zp - _truckPos;
                float dist = diff.magnitude;
                if (dist > 1.5f && dist < 15.5f)
                {
                    float weight = z.isBoss ? 4f : (z.isArmored || z.isBoomer ? 1.8f : 1f);
                    sumDir += (diff / dist) * weight;
                    cnt++;
                }
            }
            offscreenThreatCount = cnt;
            threatDirWorld = sumDir.sqrMagnitude > 0.04f ? sumDir.normalized : Vector2.zero;
        }

        // =====================================================================
        // 去光圈化美漫手绘特效池（爆炸翻页序列帧 / 毒爆帧 / 电击爆星 / 飞箱入斗 / 弹坑胎印）
        // =====================================================================
        static Sprite[] _boomFramesCache;
        static Sprite[] _bioBoomFramesCache;

        static Sprite[] GetFieryBoomFrames()
        {
            if (_boomFramesCache == null || _boomFramesCache[0] == null)
            {
                _boomFramesCache = new[]
                {
                    ForestArt.Get("vfx_comic_boom_0", () => _muzzleStarSprite),
                    ForestArt.Get("vfx_comic_boom_1", () => _muzzleStarSprite),
                    ForestArt.Get("vfx_comic_boom_2", () => _muzzleStarSprite),
                    ForestArt.Get("vfx_comic_boom_3", () => _muzzleStarSprite),
                };
            }
            return _boomFramesCache;
        }

        static Sprite[] GetBioBoomFrames()
        {
            if (_bioBoomFramesCache == null || _bioBoomFramesCache[0] == null)
            {
                _bioBoomFramesCache = new[]
                {
                    ForestArt.Get("vfx_bio_boom_0", () => _muzzleStarSprite),
                    ForestArt.Get("vfx_bio_boom_1", () => _muzzleStarSprite),
                };
            }
            return _bioBoomFramesCache;
        }

        void SpawnElectricHitBurst(Vector3 pos, float scale)
        {
            if (_arenaRoot == null || _flipbooks.Count > 32) return;
            ForestAudioManager.Play(GameSfx.SkillElectric, 0.50f, 0.10f, 0.18f);
            Sprite sp = ForestArt.Get("vfx_hit_electric", () => _muzzleStarSprite);
            var go = new GameObject("ElectricHitSpark");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f);
            go.transform.localScale = Vector3.one * (scale * 0.55f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = 9580;
            _flipbooks.Add(new ComicFlipbookFx
            {
                tr = go.transform,
                sr = sr,
                frames = new[] { sp },
                age = 0f,
                dur = 0.16f,
                baseScale = scale * 0.58f,
            });
        }

        void SpawnFlyingParcel(Vector2 fromDoorPos, SurvRes? resIcon = null, float flightDur = 0.56f)
        {
            if (_arenaRoot == null || _flyingParcels.Count > 24) return;
            var go = new GameObject("FlyingLootParcel");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = fromDoorPos;
            go.transform.localScale = new Vector3(0.66f, 0.66f, 1f);

            // 若传入真实物资枚举，飞出真实资源图标 + 金色暖光衬底，让玩家一眼看清飞进货斗的是什么物资！
            if (resIcon.HasValue)
            {
                var bgGo = new GameObject("ItemGlow");
                bgGo.transform.SetParent(go.transform, false);
                bgGo.transform.localScale = new Vector3(1.24f, 1.24f, 1f);
                var bgSr = bgGo.AddComponent<SpriteRenderer>();
                bgSr.sprite = _softGlowSprite;
                bgSr.color = new Color(1f, 0.86f, 0.28f, 0.84f);
                bgSr.sortingOrder = 9448;
            }

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = resIcon.HasValue
                ? (ForestComicUiSkin.ResIcon(resIcon.Value) ?? ForestArt.Get("vfx_flying_parcel", ForestPlaceholderArt.LogPile))
                : ForestArt.Get("vfx_flying_parcel", () => ForestArt.Get("cargo_stack_unit", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = 9455;
            _flyingParcels.Add(new FlyingParcelFx
            {
                tr = go.transform,
                startPos = fromDoorPos,
                t = 0f,
                dur = Mathf.Max(0.32f, flightDur),
                spinSpd = resIcon.HasValue ? (((_rng.Next(0, 2) == 0) ? 1f : -1f) * 95f) : (((_rng.Next(0, 2) == 0) ? 1f : -1f) * 260f),
            });
        }

        void SpawnLightningBolt(Vector3 from, Vector3 to, Color col, float dur)
        {
            if (_arenaRoot == null || _lightningBolts.Count > 22) return;
            var go = new GameObject("TeslaLightningBolt");
            go.transform.SetParent(_arenaRoot.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = ForestCityVectorVfx.GetAdditiveMaterial();
            lr.sortingOrder = 9650;
            lr.startWidth = 0.11f;
            lr.endWidth = 0.04f;
            lr.startColor = Color.white;
            lr.endColor = col;

            const int pts = 7;
            lr.positionCount = pts;
            Vector3 diff = to - from;
            Vector3 perp = new Vector3(-diff.y, diff.x, 0f).normalized;
            for (int i = 0; i < pts; i++)
            {
                float t = i / (float)(pts - 1);
                float jag = (i == 0 || i == pts - 1) ? 0f : (((float)_rng.NextDouble() * 2f - 1f) * 0.28f);
                lr.SetPosition(i, Vector3.Lerp(from, to, t) + perp * jag);
            }
            _lightningBolts.Add(new LightningBoltFx { lr = lr, life = dur, maxLife = dur, col = col });
        }

        void SpawnTwinSkidMarks(Vector2 from, Vector2 to, Color col)
        {
            if (_arenaRoot == null || _skidMarks.Count > 56) return;
            Vector2 dir = (to - from);
            if (dir.sqrMagnitude < 0.002f) return;
            Vector2 n = dir.normalized;
            Vector2 side = new Vector2(-n.y, n.x) * 0.28f;
            float ang = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg;
            float len = Mathf.Clamp(dir.magnitude * 1.45f, 0.22f, 0.55f);

            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 p = to - n * 0.35f + side * s + new Vector2(0f, -0.22f);
                var mr = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "Skid", len * 0.5f, 0.075f, col, -9780, additive: false);
                mr.transform.localPosition = p;
                mr.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                _skidMarks.Add(new SkidMarkFx { tr = mr.transform, mr = mr, life = 3.2f, maxLife = 3.2f, col = col });
            }
        }

        void SpawnGroundDecal(Vector2 pos, float rx, Color col, float dur)
        {
            if (_arenaRoot == null || _skidMarks.Count > 64) return;
            var mr = ForestCityVectorVfx.BuildSoftGlowEllipse(_arenaRoot.transform, "RoadDecal", rx, rx * 0.52f, col, -9750, additive: false);
            mr.transform.localPosition = pos;
            _skidMarks.Add(new SkidMarkFx { tr = mr.transform, mr = mr, life = dur, maxLife = dur, col = col });
        }

        void SpawnHitSparks(Vector3 pos, Color tint, int count)
        {
            if (_arenaRoot == null || _puffs.Count > 85) return;
            Sprite sp = ForestArt.Get("vfx_hit_spark", () => _muzzleStarSprite);
            for (int i = 0; i < count; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * (1.6f + (float)_rng.NextDouble() * 2.2f);
                var go = new GameObject("Spark");
                go.transform.SetParent(_arenaRoot.transform, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f);
                go.transform.localScale = Vector3.one * 0.28f;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.color = tint;
                sr.sortingOrder = 9550;
                _puffs.Add(new PuffFx { tr = go.transform, sr = sr, life = 0.20f, maxLife = 0.20f, vel = new Vector3(v.x, v.y + 0.45f, 0f), growRate = -0.42f, tint = tint });
            }
        }

        void SpawnExplosionBurst(Vector2 pos, Color tint, float scale)
        {
            if (_arenaRoot == null) return;
            ForestAudioManager.Play(scale < 0.72f ? GameSfx.TruckRam : GameSfx.BarrelExplode,
                Mathf.Clamp(0.55f + scale * 0.28f, 0.55f, 0.92f), 0.08f, 0.14f);
            bool isBio = tint.g > tint.r + 0.15f;

            // 1. 贴地手绘美漫焦黑弹坑（毒爆留毒绿蚀痕）—— 0 扩散圆圈！
            if (!isBio)
            {
                Sprite craterSp = ForestArt.Get("vfx_scorch_crater", null);
                if (craterSp != null && _puffs.Count < 80)
                {
                    var cGo = new GameObject("ScorchCrater");
                    cGo.transform.SetParent(_arenaRoot.transform, false);
                    cGo.transform.localPosition = pos;
                    cGo.transform.localScale = Vector3.one * (0.85f * scale);
                    var cSr = cGo.AddComponent<SpriteRenderer>();
                    cSr.sprite = craterSp;
                    cSr.color = new Color(1f, 1f, 1f, 0.85f);
                    cSr.sortingOrder = -9740;
                    _puffs.Add(new PuffFx { tr = cGo.transform, sr = cSr, life = 7.5f, maxLife = 7.5f, vel = Vector3.zero, growRate = 0f, tint = cSr.color });
                }
            }
            else
            {
                SpawnGroundDecal(pos, 0.95f * scale, new Color(0.28f, 0.68f, 0.22f, 0.48f), 6.5f);
            }

            // 2. 主体美漫厚描边爆炸序列帧动画（vfx_comic_boom_0..3 或 vfx_bio_boom_0..1）
            if (_flipbooks.Count < 28)
            {
                Sprite[] frames = isBio ? GetBioBoomFrames() : GetFieryBoomFrames();
                var bGo = new GameObject(isBio ? "ComicBioBoom" : "ComicFireBoom");
                bGo.transform.SetParent(_arenaRoot.transform, false);
                bGo.transform.localPosition = pos + new Vector2(0f, 0.22f);
                bGo.transform.localScale = Vector3.one * (scale * 0.95f);
                var bSr = bGo.AddComponent<SpriteRenderer>();
                bSr.sprite = frames[0];
                bSr.sortingOrder = 9460;
                _flipbooks.Add(new ComicFlipbookFx
                {
                    tr = bGo.transform,
                    sr = bSr,
                    frames = frames,
                    age = 0f,
                    dur = isBio ? 0.34f : 0.40f,
                    baseScale = scale * 1.12f,
                });
            }

            // 2b. GPU 矢量薄冲击波扩散环（爆炸瞬间的速度与压强感！）
            SpawnShockwaveRing(pos, isBio ? new Color(0.54f, 1f, 0.36f, 0.90f) : new Color(1f, 0.72f, 0.26f, 0.92f), 1.95f * scale, 0.28f);

            // 3. 干脆的漫画弹片火星 + 抛物线金属/碎石飞散
            SpawnHitSparks(pos + new Vector2(0f, 0.20f), isBio ? new Color(0.65f, 1f, 0.38f, 1f) : new Color(1f, 0.82f, 0.28f, 1f), 5);
            SpawnComicDebris(pos + new Vector2(0f, 0.24f), Vector2.up, isBio ? new Color32(128, 224, 96, 255) : new Color32(62, 58, 56, 255), 5);
        }

        static bool IsOnRaisedSidewalk(Vector2 isoPos)
        {
            float ax = Mathf.Abs(isoPos.x);
            float ay = Mathf.Abs(isoPos.y);
            return ax >= 3.2f && ax <= 16.5f && ay >= 3.2f && ay <= 16.5f;
        }

        void SpawnShockwaveRing(Vector2 pos, Color col, float maxScale, float dur)
        {
            if (_arenaRoot == null || _shockwaves.Count >= 12) return;
            var mr = ForestCityVectorVfx.BuildExpandingShockwaveRing(_arenaRoot.transform, "ShockwaveRing", col, -9260);
            mr.transform.localPosition = pos;
            mr.transform.localScale = Vector3.one * 0.24f;
            _shockwaves.Add(new ShockwaveRingFx
            {
                tr = mr.transform,
                mr = mr,
                age = 0f,
                dur = Mathf.Max(0.12f, dur),
                maxScale = maxScale,
                col = new Color(col.r, col.g, col.b, col.a * 0.68f),
            });
        }

        void SpawnComicDebris(Vector3 pos, Vector2 biasDir, Color tint, int count)
        {
            if (_arenaRoot == null || _puffs.Count > 105) return;
            Sprite sp = _shellCasingSprite ?? _barCenterSprite;
            if (sp == null) return;
            Vector2 dirN = biasDir.sqrMagnitude > 0.01f ? biasDir.normalized : Vector2.up;
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = Random.insideUnitCircle * 1.8f + dirN * (1.2f + (float)_rng.NextDouble() * 1.6f);
                var go = new GameObject("ComicDebris");
                go.transform.SetParent(_arenaRoot.transform, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, (float)_rng.NextDouble() * 360f);
                float sz = 0.28f + (float)_rng.NextDouble() * 0.22f;
                go.transform.localScale = new Vector3(sz, sz, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.color = tint;
                sr.sortingOrder = 9540;
                _puffs.Add(new PuffFx
                {
                    tr = go.transform,
                    sr = sr,
                    life = 0.42f + (float)_rng.NextDouble() * 0.16f,
                    maxLife = 0.54f,
                    vel = new Vector3(spread.x, spread.y + 1.8f + (float)_rng.NextDouble() * 1.2f, 0f),
                    growRate = -0.18f,
                    gravity = 9.5f,
                    spinDegPerSec = (_rng.Next(0, 2) == 0 ? 1f : -1f) * (360f + (float)_rng.NextDouble() * 320f),
                    tint = tint,
                });
            }
        }

        void SpawnExhaustPuff(Vector2 pos, float scale, Color tint)
        {
            if (_arenaRoot == null || _puffs.Count > 85) return;
            var go = new GameObject("Puff");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("ico_dust", ForestPlaceholderArt.FogBlob);
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f) - 1;
            _puffs.Add(new PuffFx { tr = go.transform, sr = sr, life = 0.36f, maxLife = 0.36f, vel = new Vector3(0f, 0.38f, 0f), growRate = 0.42f, tint = tint });
        }

        void TickVfxPools(float dt)
        {
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                PuffFx pf = _puffs[i];
                pf.life -= dt;
                if (pf.life <= 0f || pf.tr == null)
                {
                    if (pf.tr != null) KillGo(pf.tr.gameObject);
                    _puffs.RemoveAt(i);
                    continue;
                }
                if (pf.gravity > 0.01f)
                    pf.vel.y -= pf.gravity * dt;
                pf.tr.localPosition += pf.vel * dt;
                if (Mathf.Abs(pf.spinDegPerSec) > 0.1f)
                    pf.tr.Rotate(0f, 0f, pf.spinDegPerSec * dt);
                if (Mathf.Abs(pf.growRate) > 0.001f)
                {
                    float ns = Mathf.Max(0.05f, pf.tr.localScale.x + dt * pf.growRate);
                    pf.tr.localScale = new Vector3(ns, ns, 1f);
                }
                float fadeRatio = pf.maxLife > 2.0f ? Mathf.Clamp01(pf.life / 1.5f) : Mathf.Clamp01(pf.life / Mathf.Max(0.08f, pf.maxLife));
                pf.sr.color = new Color(pf.tint.r, pf.tint.g, pf.tint.b, fadeRatio * pf.tint.a);
            }

            for (int i = _flipbooks.Count - 1; i >= 0; i--)
            {
                ComicFlipbookFx fb = _flipbooks[i];
                fb.age += dt;
                if (fb.age >= fb.dur || fb.tr == null || fb.frames == null || fb.frames.Length == 0)
                {
                    if (fb.tr != null) KillGo(fb.tr.gameObject);
                    _flipbooks.RemoveAt(i);
                    continue;
                }
                float u = Mathf.Clamp01(fb.age / Mathf.Max(0.04f, fb.dur));
                int fIdx = Mathf.Clamp(Mathf.FloorToInt(u * fb.frames.Length), 0, fb.frames.Length - 1);
                fb.sr.sprite = fb.frames[fIdx];
                float pop = u < 0.25f ? Mathf.Lerp(0.72f, 1.12f, u / 0.25f) : Mathf.Lerp(1.12f, 1.24f, (u - 0.25f) / 0.75f);
                fb.tr.localScale = Vector3.one * (fb.baseScale * pop);
                float alpha = u > 0.75f ? (1f - (u - 0.75f) / 0.25f) : 1f;
                fb.sr.color = new Color(1f, 1f, 1f, alpha);
            }

            for (int i = _flyingParcels.Count - 1; i >= 0; i--)
            {
                FlyingParcelFx fp = _flyingParcels[i];
                fp.t += dt / Mathf.Max(0.15f, fp.dur);
                if (fp.t >= 1f || fp.tr == null)
                {
                    if (fp.tr != null)
                    {
                        _toonTruckRig?.TriggerCargoSlamDip(0.16f);
                        SpawnHitSparks(_truckPos - _truckFacing * 0.34f + new Vector2(0f, 0.38f), new Color(1f, 0.88f, 0.36f, 1f), 2);
                        KillGo(fp.tr.gameObject);
                    }
                    _flyingParcels.RemoveAt(i);
                    continue;
                }
                Vector2 rearBed = _truckPos - _truckFacing.normalized * 0.36f;
                Vector3 targetBed = new Vector3(rearBed.x, rearBed.y + 0.36f, 0f);
                Vector3 pos = Vector3.Lerp(fp.startPos, targetBed, fp.t);
                pos.y += Mathf.Sin(fp.t * Mathf.PI) * 1.15f;
                fp.tr.localPosition = pos;
                fp.tr.Rotate(0f, 0f, fp.spinSpd * dt);
                float s = Mathf.Lerp(0.68f, 0.40f, fp.t);
                fp.tr.localScale = new Vector3(s, s, 1f);
            }

            // 温压集束雷抛物线飞行 + 红色落点预警圈脉动 + 落地三连爆破！
            for (int i = _lobbedGrenades.Count - 1; i >= 0; i--)
            {
                LobbedGrenadeFx g = _lobbedGrenades[i];
                g.age += dt;
                float u = Mathf.Clamp01(g.age / Mathf.Max(0.08f, g.dur));
                if (g.tr != null)
                {
                    Vector3 cur = Vector3.Lerp(g.fromPos, (Vector3)g.targetPos, u);
                    cur.y += Mathf.Sin(u * Mathf.PI) * 1.65f;
                    g.tr.localPosition = cur;
                    g.tr.Rotate(0f, 0f, -640f * dt);
                    float gs = Mathf.Lerp(0.46f, 0.72f, Mathf.Sin(u * Mathf.PI));
                    g.tr.localScale = new Vector3(gs, gs, 1f);
                }
                if (g.reticleTr != null)
                {
                    float rScale = Mathf.Lerp(0.65f, 1.15f, u);
                    g.reticleTr.localScale = new Vector3(rScale, rScale, 1f);
                    if (g.reticleMr != null && g.reticleMr.sharedMaterial != null)
                    {
                        float blink = 0.55f + Mathf.Abs(Mathf.Sin(Time.time * 28f)) * 0.45f;
                        g.reticleMr.sharedMaterial.color = new Color(1f, 0.24f, 0.14f, blink * 0.85f);
                    }
                }
                if (u >= 1f)
                {
                    if (g.tr != null) KillGo(g.tr.gameObject);
                    if (g.reticleTr != null) KillGo(g.reticleTr.gameObject);
                    SpawnExplosionBurst(g.targetPos, new Color(1f, 0.48f, 0.14f, 1f), 1.18f);
                    SpawnShockwaveRing(g.targetPos, new Color(1f, 0.54f, 0.18f, 0.92f), 3.10f, 0.34f);
                    SpawnFirePuddleAt(g.targetPos, 4.8f, g.fireDmg);
                    DamageZombiesInRadius(g.targetPos, 3.2f, g.blastDmg, isCrit: true);
                    DestroyBarricadesInRadius(g.targetPos, 2.6f, 99);
                    AddTrauma(0.32f);
                    TriggerHitStop(0.026f);
                    _lobbedGrenades.RemoveAt(i);
                }
            }

            for (int i = _lightningBolts.Count - 1; i >= 0; i--)
            {
                LightningBoltFx lb = _lightningBolts[i];
                lb.life -= dt;
                if (lb.life <= 0f || lb.lr == null)
                {
                    if (lb.lr != null) KillGo(lb.lr.gameObject);
                    _lightningBolts.RemoveAt(i);
                    continue;
                }
                float a = Mathf.Clamp01(lb.life / Mathf.Max(0.04f, lb.maxLife));
                lb.lr.startWidth = 0.13f * a;
                lb.lr.endWidth = 0.04f * a;
            }

            for (int i = _skidMarks.Count - 1; i >= 0; i--)
            {
                SkidMarkFx sk = _skidMarks[i];
                sk.life -= dt;
                if (sk.life <= 0f || sk.tr == null)
                {
                    if (sk.tr != null) KillGo(sk.tr.gameObject);
                    _skidMarks.RemoveAt(i);
                    continue;
                }
                if (sk.life < 1.0f && sk.mr != null && sk.mr.material != null)
                    sk.mr.material.color = new Color(1f, 1f, 1f, Mathf.Clamp01(sk.life));
            }

            for (int i = _shockwaves.Count - 1; i >= 0; i--)
            {
                ShockwaveRingFx sw = _shockwaves[i];
                sw.age += dt;
                if (sw.age >= sw.dur || sw.tr == null)
                {
                    if (sw.tr != null) KillGo(sw.tr.gameObject);
                    _shockwaves.RemoveAt(i);
                    continue;
                }
                float u = Mathf.Clamp01(sw.age / sw.dur);
                float ease = 1f - (1f - u) * (1f - u);
                float sc = Mathf.Lerp(0.24f, sw.maxScale, ease);
                sw.tr.localScale = new Vector3(sc, sc, 1f);
                if (sw.mr != null && sw.mr.sharedMaterial != null)
                    sw.mr.sharedMaterial.color = new Color(sw.col.r, sw.col.g, sw.col.b, sw.col.a * (1f - u));
            }
        }

        void TickWeatherMotes(float dt)
        {
            for (int i = 0; i < _weatherMotes.Count; i++)
            {
                WeatherMote m = _weatherMotes[i];
                if (m.tr == null) continue;
                m.phase += dt * 2.5f;
                m.offset += m.vel * dt;
                if (m.offset.x < -5.5f) m.offset.x += 11f;
                if (m.offset.y < -6.8f) m.offset.y += 13.6f;
                if (m.offset.y > 6.8f) m.offset.y -= 13.6f;
                m.tr.localPosition = new Vector3(_truckPos.x + m.offset.x, _truckPos.y + m.offset.y + Mathf.Sin(m.phase) * 0.15f, 0f);
            }
        }

        static void EnsureHelperSprites()
        {
            if (_barCenterSprite == null || _barLeftSprite == null)
            {
                var wTex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var wPx = new Color32[16];
                for (int i = 0; i < 16; i++) wPx[i] = new Color32(255, 255, 255, 255);
                wTex.SetPixels32(wPx);
                wTex.Apply();
                _barCenterSprite = Sprite.Create(wTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
                _barLeftSprite = Sprite.Create(wTex, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
            }

            if (_softGlowSprite == null)
            {
                int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                float half = S * 0.5f;
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float g = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
                        px[y * S + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(g * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _softGlowSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            }

            if (_muzzleStarSprite == null)
            {
                int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                float half = S * 0.5f;
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float ang = Mathf.Atan2(dy, dx);
                        float star = 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(ang * 3f));
                        float a = Mathf.Clamp01(1f - r / Mathf.Max(0.1f, star));
                        px[y * S + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Pow(a, 1.3f) * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _muzzleStarSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            }

            if (_tracerBoltSprite == null)
            {
                // 高对比度美漫热核曳光弹头（白热核心 + 烈焰橙外晕，彻底取代木箭！）
                const int W = 64, H = 16;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                {
                    float ny = (y + 0.5f - H * 0.5f) / (H * 0.5f);
                    for (int x = 0; x < W; x++)
                    {
                        float nx = (x + 0.5f) / W; // 0=tail, 1=nose
                        float taper = nx > 0.72f ? Mathf.Clamp01((1f - nx) / 0.28f) : Mathf.Clamp01(nx / 0.72f);
                        float radial = Mathf.Abs(ny) / Mathf.Max(0.14f, taper);
                        float outer = Mathf.Clamp01(1f - radial);
                        float core = Mathf.Clamp01(1f - radial * 2.1f) * Mathf.Clamp01(nx * 1.4f);
                        byte r = 255;
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(130f, 252f, core));
                        byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(26f, 224f, core));
                        byte a = (byte)Mathf.RoundToInt(Mathf.Pow(outer, 0.85f) * 255f);
                        px[y * W + x] = new Color32(r, g, b, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _tracerBoltSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.70f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            }

            if (_shellCasingSprite == null)
            {
                // 抛壳黄铜弹壳（16x8，附带深褐漫画描边！）
                const int W = 16, H = 8;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        bool edge = x == 0 || x == W - 1 || y == 0 || y == H - 1;
                        bool rim = x <= 2;
                        if (edge) px[y * W + x] = new Color32(36, 26, 16, 255);
                        else if (rim) px[y * W + x] = new Color32(215, 152, 46, 255);
                        else px[y * W + x] = y >= 4 ? new Color32(255, 224, 108, 255) : new Color32(228, 172, 54, 255);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _shellCasingSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            }
        }

        static void KillGo(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        void ClearArenaObjects()
        {
            _toonTruckRig?.Cleanup();
            if (_atmosphereOverlayGo != null) { KillGo(_atmosphereOverlayGo); _atmosphereOverlayGo = null; }
            if (_nitroSpeedLinesMr != null) { KillGo(_nitroSpeedLinesMr.gameObject); _nitroSpeedLinesMr = null; }
            if (_lowHpDangerMr != null) { KillGo(_lowHpDangerMr.gameObject); _lowHpDangerMr = null; }
            if (_truckWorldHpRoot != null) { KillGo(_truckWorldHpRoot.gameObject); _truckWorldHpRoot = null; }
            for (int i = 0; i < _navChevronPool.Count; i++)
                if (_navChevronPool[i] != null) KillGo(_navChevronPool[i].gameObject);
            _navChevronPool.Clear();
            for (int i = 0; i < _shockwaves.Count; i++) if (_shockwaves[i].tr != null) KillGo(_shockwaves[i].tr.gameObject);
            _shockwaves.Clear();
            for (int i = 0; i < _projectiles.Count; i++) if (_projectiles[i].tr != null) KillGo(_projectiles[i].tr.gameObject);
            _projectiles.Clear();
            for (int i = 0; i < _enemyAcidBolts.Count; i++) if (_enemyAcidBolts[i].tr != null) KillGo(_enemyAcidBolts[i].tr.gameObject);
            _enemyAcidBolts.Clear();
            if (_coDriverPuppet != null && _coDriverPuppet.Root != null) KillGo(_coDriverPuppet.Root.gameObject);
            _coDriverPuppet = null;
            if (_headlightPivotTr != null) KillGo(_headlightPivotTr.gameObject);
            _headlightPivotTr = null;
            if (_muzzleFlashTr != null) KillGo(_muzzleFlashTr.gameObject);
            if (_nitroWindPivotTr != null) KillGo(_nitroWindPivotTr.gameObject);
            if (_nitroFlamePivotTr != null) KillGo(_nitroFlamePivotTr.gameObject);
            _nitroWindPivotTr = _nitroFlamePivotTr = null;
            _nitroWindSr = _nitroFlameSr = null;
            _frontRamTr = _turretTr = _muzzleFlashTr = _leftSideModTr = _rightSideModTr = null;

            for (int i = 0; i < _loots.Count; i++) if (_loots[i].tr != null) KillGo(_loots[i].tr.gameObject);
            _loots.Clear();
            for (int i = 0; i < _overclockPods.Count; i++)
                if (_overclockPods[i].tr != null) KillGo(_overclockPods[i].tr.gameObject);
            _overclockPods.Clear();
            for (int i = 0; i < _orbs.Count; i++)
                if (_orbs[i].tr != null) KillGo(_orbs[i].tr.gameObject);
            _orbs.Clear();
            for (int i = 0; i < _sawDiscs.Count; i++) if (_sawDiscs[i].tr != null) KillGo(_sawDiscs[i].tr.gameObject);
            _sawDiscs.Clear();
            for (int i = 0; i < _firePuddles.Count; i++) if (_firePuddles[i].tr != null) KillGo(_firePuddles[i].tr.gameObject);
            _firePuddles.Clear();
            for (int i = 0; i < _mines.Count; i++)
                if (_mines[i].tr != null) KillGo(_mines[i].tr.gameObject);
            _mines.Clear();
            for (int i = 0; i < _vortices.Count; i++)
                if (_vortices[i].tr != null) KillGo(_vortices[i].tr.gameObject);
            _vortices.Clear();
            for (int i = 0; i < _barricades.Count; i++) if (_barricades[i].tr != null) KillGo(_barricades[i].tr.gameObject);
            _barricades.Clear();
            _hazards.Clear();
            _pois.Clear();
            _extractGatePositions.Clear();
            _extractChevrons.Clear();
            _solidRects.Clear();

            for (int i = 0; i < _zombies.Count; i++)
            {
                if (_zombies[i].tr != null) KillGo(_zombies[i].tr.gameObject);
                if (_zombies[i].slamTargetTr != null) KillGo(_zombies[i].slamTargetTr.gameObject);
                if (_zombies[i].chargeLineTr != null) KillGo(_zombies[i].chargeLineTr.gameObject);
                if (_zombies[i].hpBarRoot != null) KillGo(_zombies[i].hpBarRoot.gameObject);
            }
            _zombies.Clear();
            _bossZombie = null;
            for (int i = 0; i < _barrels.Count; i++) if (_barrels[i] != null) KillGo(_barrels[i].gameObject);
            _barrels.Clear();
            for (int i = 0; i < _puffs.Count; i++) if (_puffs[i].tr != null) KillGo(_puffs[i].tr.gameObject);
            _puffs.Clear();
            for (int i = 0; i < _flipbooks.Count; i++) if (_flipbooks[i].tr != null) KillGo(_flipbooks[i].tr.gameObject);
            _flipbooks.Clear();
            for (int i = 0; i < _flyingParcels.Count; i++) if (_flyingParcels[i].tr != null) KillGo(_flyingParcels[i].tr.gameObject);
            _flyingParcels.Clear();
            for (int i = 0; i < _lobbedGrenades.Count; i++)
            {
                if (_lobbedGrenades[i].tr != null) KillGo(_lobbedGrenades[i].tr.gameObject);
                if (_lobbedGrenades[i].reticleTr != null) KillGo(_lobbedGrenades[i].reticleTr.gameObject);
            }
            _lobbedGrenades.Clear();
            for (int i = 0; i < _lightningBolts.Count; i++) if (_lightningBolts[i].lr != null) KillGo(_lightningBolts[i].lr.gameObject);
            _lightningBolts.Clear();
            for (int i = 0; i < _skidMarks.Count; i++) if (_skidMarks[i].tr != null) KillGo(_skidMarks[i].tr.gameObject);
            _skidMarks.Clear();
            for (int i = 0; i < _weatherMotes.Count; i++) if (_weatherMotes[i].tr != null) KillGo(_weatherMotes[i].tr.gameObject);
            _weatherMotes.Clear();
            for (int i = 0; i < _spawnedStatic.Count; i++) if (_spawnedStatic[i] != null) KillGo(_spawnedStatic[i]);
            _spawnedStatic.Clear();
            _solidBlockers.Clear();
            _cargoLayers.Clear();
            if (_cityGeometryRoot != null) KillGo(_cityGeometryRoot);
            _cityGeometryRoot = null;
            if (_truckRoot != null) KillGo(_truckRoot.gameObject);
            _truckRoot = null;
        }
    }
}
