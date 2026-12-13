using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 沦陷都市「公路推进式·搜打撤」核心控制器（Pure Armed War Truck Solo Highway Extraction）：
    /// - 极简操作：全屏单指 1:1 水平拖拽横移（零死区、零转弯延迟、零撞墙卡死）+ 右下双主动技；
    /// - 紧凑聚焦：占屏宽 84% 的 2.5D 透视高架公路高速迎面推进，战车大特写稳居下方 C 位；
    /// - 爽感反馈：红转蓝可射击策略门、可破坏物资押运箱、高亮多束进化弹幕、大号暴击飘字与车体实装脉冲；
    /// - 三段撤离：每段 ~28s 出现【左道安全撤离 100%】vs【右道深入加倍掉率 / 第3段决战尸王】岔口抉择！
    /// </summary>
    public sealed partial class ForestCityScavengeArena
    {
        public sealed class ScavengePoi
        {
            public int index;
            public int tier;
            public string title;
            public Vector2 pos;
            public Vector2 bldgPos;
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
            public float completedAge;
        }

        public struct RadarBlip
        {
            public Vector2 normPos;
            public int kind;
        }

        public enum HighwayGateKind
        {
            BulletStream = 0, // 弹道 +1（多束宽屏弹幕进化！）
            FireRate = 1,     // 射速 -XX% -> +XX%（红转蓝可射门）
            AttackPower = 2,  // 攻击 -XX% -> +XX%（红转蓝可射门）
            SideSawBoost = 3, // 双侧电锯 / 侧武超频
            GoldDozer = 4,    // 黄金无敌推土铲
            TeslaField = 5,   // 高压磁暴电网
            NanoRepair = 6,   // 纳米修复装甲
            OverclockPod = 7, // 战地超频舱 3选1
            ForkExtract = 8,  // 左道：安全撤离 100%带回
            ForkDeepen = 9,   // 右道：继续深入 掉率倍率提升
        }

        public struct HighwayGateHudView
        {
            public int id;
            public Vector3 worldPos;
            public float scale;
            public HighwayGateKind kind;
            public string headerText;
            public string mainValueText;
            public string subText;
            public Color accentColor;
            public bool isPositive;
            public bool isFork;
            public float hitPop01;
            public float alpha;
        }

        public struct HighwayCrateHudView
        {
            public Vector3 worldPos;
            public float scale;
            public SurvRes iconRes;
            public string label;
            public float hpRatio;
            public bool isRare;
            public float hitPop01;
            public float alpha;
        }

        sealed class HighwayGate
        {
            public int id;
            public HighwayGateKind kind;
            public float laneX;      // -0.49 (左道) 或 +0.49 (右道)
            public float halfLaneW;  // 0.44
            public float distZ;      // 距离战车的逻辑纵深 (0..MaxRoadDist)
            public int value;        // 红转蓝数值门当前值（<0 红，>=0 蓝）
            public int maxValue;
            public int stepPerHit;
            public bool shootable;
            public bool triggered;
            public bool isFork;
            public int forkSegment;  // 1 或 2
            public float hitPopTimer;
            public float flipFlashTimer;
            public Transform rootTr;
            public SpriteRenderer frameSr;
            public MeshRenderer panelMr;
            public Material panelMat;
            public MeshRenderer shadowLeftMr;
            public MeshRenderer shadowRightMr;
            public float cachedFrameH;
        }

        sealed class HighwayCrate
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Transform hpBarRoot;
            public Transform hpFillTr;
            public float hpInnerW;
            public float laneX;
            public float distZ;
            public float hp;
            public float maxHp;
            public float hitFlash;
            public float hitPop;
            public SurvRes resA;
            public int amtA;
            public SurvRes resB;
            public int amtB;
            public int blueprintAmt;
            public int chipAmt;
            public int cargoWeight;
            public bool isRare;
            public string label;
        }

        sealed class HighwayBarrel
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float laneX;
            public float distZ;
            public float hp;
            public float hitFlash;
        }

        sealed class HighwayBarricade
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float laneX;
            public float distZ;
            public float hp;
            public int reqRamTier;
        }

        sealed class HighwayHazard
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float laneX;
            public float halfLaneW;
            public float distZ;
            public float lengthZ;
            public bool isToxic;
        }

        sealed class HighwayZombie
        {
            public Transform tr;
            public ForestZombiePuppet puppet;
            public Transform hpBarRoot;
            public Transform hpFillTr;
            public Transform hpLagTr;
            public float hpInnerW;
            public float hpLagRatio;
            public float laneX;
            public float distZ;
            public float speedZ;
            public float lateralSpeed;
            public float hp;
            public float maxHp;
            public float hitFlash;
            public float squashTimer;
            public float frozenTimer;
            public float contactCd;
            public float attackAnimTimer;
            public float baseScale;
            public float phase;
            public bool isBoss;
            public bool isRunner;
            public bool isArmored;
            public bool isBoomer;
            public bool isSpitter;
            public bool isCharger;
            public bool isPyro;
            public bool isHazmat;
            public float spitCd;
            public float bossSlamCd;
            public float bossSlamTelegraph;
            public float bossSlamLaneX; // -0.5 or +0.5
            public float bossTargetLaneX;
            public float bossStrafeTimer;
            public bool launched;
            public float launchT;
            public Vector2 ragdollPos;
            public Vector2 ragdollVel;
            public float ragdollHeight;
            public float ragdollVelZ;
            public float ragdollSpinDir;
            public bool ragdollBounced;
        }

        sealed class HighwayProjectile
        {
            public Transform tr;
            public SpriteRenderer sr;
            public SpriteRenderer glowSr;
            public float laneX;
            public float distZ;
            public float velLaneX;
            public float speedZ;
            public float dmg;
            public float splashRadiusZ;
            public bool isExplosive;
            public bool isCrit;
            public bool cryoProc;
            public float life;
        }

        sealed class EnemyAcidBolt
        {
            public Transform tr;
            public float laneX;
            public float distZ;
            public float startDistZ;
            public float targetLaneX;
            public float age;
            public float dur;
            public float dmg;
        }

        sealed class LobbedGrenadeFx
        {
            public Transform tr;
            public Transform warnTr;
            public Vector2 startPos;
            public float targetLaneX;
            public float targetDistZ;
            public float age;
            public float dur;
            public float dmg;
            public float radiusZ;
        }

        sealed class HighwayMine
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float laneX;
            public float distZ;
            public float targetDistZ;
            public float flyT;
            public float life;
            public float dmg;
        }

        sealed class ComicFlipbookFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Sprite[] frames;
            public float age;
            public float dur;
            public float startScale;
            public float endScale;
        }

        sealed class FlyingParcelFx
        {
            public Transform tr;
            public Vector2 startPos;
            public float t;
            public float dur;
            public float arcH;
            public SurvRes res;
            public int amount;
            public int cargoWeight;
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

        sealed class LightningBoltFx
        {
            public LineRenderer lr;
            public float age;
            public float dur;
        }

        sealed class PuffFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 vel;
            public float age;
            public float dur;
            public float startScale;
            public float endScale;
            public Color col;
        }

        sealed class RoadsidePropSlot
        {
            public Transform tr;
            public SpriteRenderer sr;
            public MeshRenderer shadowMr;
            public float side;   // -1 or +1
            public float laneOff; // 1.24 .. 1.65
            public float distZ;
            public float baseScale;
            public float yLift;
            public float shadowW;
        }

        sealed class RoadDecalSlot
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float laneX;
            public float distZ;
            public float baseScaleX;
            public float baseScaleY;
            public float baseAlpha;
            public int sortBias;
        }

        // =====================================================================
        // 核心常量与公共状态（全面兼容 Sim / HUD / QA 脚本）
        // =====================================================================
        public const float IsoClamp = 20.4f; // 兼容旧 HUD 引用常量
        public const float MaxRoadDist = 34f;
        const float MaxBulletDistZ = 23.2f; // 弹幕打在画面中上黄金可视区，绝不把丧尸消灭在顶栏屏外！
        const float TruckMaxLaneX = 0.80f;
        const float RoadNearHalfW = 2.66f;  // 晴日破败公路主干道（近端占屏宽 78%，左右稳托起宽敞龟裂人行道与3D路沿石！）
        const float RoadFarHalfW = 1.62f;   // 强梯形纵深透视汇聚，打开两侧晴日街景视野
        const float TargetVisibleWorldWidth = 6.80f;
        const float PerspFocalK = 1.25f;

        readonly Camera _cam;
        readonly ForestSurvivalSim _sim;
        readonly ForestSurvivalWorld _world;
        readonly System.Random _rng = new System.Random();

        GameObject _arenaRoot;
        Transform _truckRoot;
        ForestCityToonTruckRig _toonTruckRig;
        Transform _muzzleFlashTr;
        SpriteRenderer _muzzleFlashSr;
        Transform _nitroWindPivotTr;
        SpriteRenderer _nitroWindSr;
        Transform _nitroFlamePivotTr;
        SpriteRenderer _nitroFlameSr;
        Transform _truckWorldHpRoot;
        Transform _truckWorldHpFillTr;
        SpriteRenderer _truckWorldHpFillSr;
        float _truckWorldHpInnerW = 1.24f;
        MeshRenderer _nitroSpeedLinesMr;
        MeshRenderer _lowHpVignetteMr;
        GameObject _atmosphereOverlayGo;

        // 晴日破败 2.5D 透视柏油主干道 + 两侧抬高龟裂人行道 + 3D手绘路沿石 + 冷蓝路沿影 + 滚动路面贴花
        MeshRenderer _roadDeckMr;
        Material _roadDeckMat;
        Mesh _roadDeckMesh;
        MeshRenderer _sidewalkLeftMr;
        MeshRenderer _sidewalkRightMr;
        Material _sidewalkMat;
        Mesh _sidewalkLeftMesh;
        Mesh _sidewalkRightMesh;
        MeshRenderer _curbLeftMr;
        MeshRenderer _curbRightMr;
        Material _curbMat;
        Mesh _curbLeftMesh;
        Mesh _curbRightMesh;
        MeshRenderer _gutterShadowMr;
        Mesh _gutterShadowMesh;
        MeshRenderer _horizonMistMr;
        Mesh _horizonMistMesh;
        MeshRenderer _laneDashMr;
        Material _laneDashMat;
        Mesh _laneDashMesh;
        MeshRenderer _bossWarnStripMr;
        Material _bossWarnStripMat;
        readonly List<RoadsidePropSlot> _roadsideProps = new List<RoadsidePropSlot>(32);
        readonly List<RoadDecalSlot> _roadDecals = new List<RoadDecalSlot>(42);
        readonly List<Transform> _guardrailPosts = new List<Transform>(4);

        // 活跃实体集合
        readonly List<ScavengePoi> _pois = new List<ScavengePoi>(4);
        readonly List<HighwayGate> _gates = new List<HighwayGate>(10);
        readonly List<HighwayCrate> _crates = new List<HighwayCrate>(12);
        readonly List<HighwayBarrel> _barrels = new List<HighwayBarrel>(10);
        readonly List<HighwayBarricade> _barricades = new List<HighwayBarricade>(8);
        readonly List<HighwayHazard> _hazards = new List<HighwayHazard>(8);
        readonly List<HighwayZombie> _zombies = new List<HighwayZombie>(96);
        readonly List<HighwayProjectile> _projectiles = new List<HighwayProjectile>(128);
        readonly List<EnemyAcidBolt> _acidBolts = new List<EnemyAcidBolt>(16);
        readonly List<LobbedGrenadeFx> _lobbedGrenades = new List<LobbedGrenadeFx>(8);
        readonly List<HighwayMine> _mines = new List<HighwayMine>(10);
        readonly List<ComicFlipbookFx> _flipbookFx = new List<ComicFlipbookFx>(28);
        readonly List<FlyingParcelFx> _flyingParcels = new List<FlyingParcelFx>(24);
        readonly List<ShockwaveRingFx> _shockRings = new List<ShockwaveRingFx>(14);
        readonly List<LightningBoltFx> _lightningBolts = new List<LightningBoltFx>(14);
        readonly List<PuffFx> _puffs = new List<PuffFx>(72);

        public readonly CityRunModifierContext RunMods = new CityRunModifierContext();
        public readonly CityCombatStatSheet Stats = new CityCombatStatSheet();
        public readonly CityBuffTracker Buffs = new CityBuffTracker();

        public bool IsRunning { get; private set; }
        public bool IsSettling { get; private set; }
        public bool IsPausedForOverclock { get; private set; }
        public bool IsPausedForStats { get; set; }
        public bool WideCameraMode { get; set; } = false;
        public bool IsHighwayMode => true;
        public CityOverclockPerkId[] PendingOverclockChoices { get; private set; }
        public bool AutoPilot { get; set; }
        public CitySiteDef CurrentSite { get; private set; }
        public int CurrentCargo { get; private set; }
        public int MaxCargo { get; private set; }
        public float TruckHp { get; private set; }
        public float MaxTruckHp { get; private set; }
        public float NitroCooldown { get; private set; }
        public float NitroMaxCooldown => Stats.NitroCooldownMax > 0.1f ? Stats.NitroCooldownMax : 7.5f;
        public float NitroActiveTimer { get; private set; }
        public float LeaderSkillCooldown { get; private set; }
        public float LeaderSkillMaxCooldown => Stats.LeaderSkillCooldownMax > 0.1f ? Stats.LeaderSkillCooldownMax : 11f;
        public float SalvoOverdriveTimer { get; private set; }
        public float ShieldImmuneTimer { get; private set; }

        public int OrbComboCount { get; private set; }
        public float OrbComboTimer { get; private set; }
        public string ActiveOrbBannerText { get; private set; } = string.Empty;

        public int KillStreak { get; private set; }
        public float KillStreakTimer { get; private set; }
        public int TotalKillCount { get; private set; }
        public int KillStreakScavengeBonusPct => Mathf.Min(25, (KillStreak / 5) * 3);

        // 三段式公路撤离核心公开状态
        public int CurrentSegment { get; private set; } = 1; // 1=外环高速, 2=中危封锁, 3=深区尸王
        public int CurrentDepthRing => Mathf.Clamp(CurrentSegment - 1, 0, 2);
        public float SegmentElapsedSec { get; private set; }
        public float SegmentDurationSec => CurrentSegment == 1 ? 26f : (CurrentSegment == 2 ? 28f : 34f);
        public float SegmentProgress01 => Mathf.Clamp01(SegmentElapsedSec / Mathf.Max(1f, SegmentDurationSec));
        public float TotalDistanceMeters { get; private set; }
        public float LootMultiplier => CurrentSegment == 1 ? 1.0f : (CurrentSegment == 2 ? 1.4f : 1.8f);
        public bool IsForkActive { get; private set; }
        public int ActivePowerTier { get; private set; }
        public int BonusGateStreams { get; private set; }
        public float BonusGateFireRatePct { get; private set; }
        public float BonusGateDamagePct { get; private set; }

        public ScavengePoi ActivePoi => null;
        public float ActivePodCapture01 => 0f;
        public int ClearedPoiCount { get; private set; }
        public int TotalPoiCount => 3;
        public int HeatLevel => CurrentSegment;
        public float ExtractGateProgress01 => _victoryExitTimer > 0f ? Mathf.Clamp01(1f - _victoryExitTimer / 1.15f) : 0f;
        public bool IsInExtractGate => _victoryExitTimer > 0f;
        public bool LastExtractSuccess { get; private set; } = true;
        public bool IsWreckedFailure { get; private set; }
        public bool IsWreckingCinematic => _wreckCinematicTimer > 0f;
        public string SettlementHeadline { get; private set; } = "完美撤离 · 100% 满载入库";
        public float RunElapsedSec { get; private set; }
        public bool InToxicHazardNow { get; private set; }
        public bool InOilSlickNow { get; private set; }

        public bool IsBossAlive => _bossZombie != null && !_bossZombie.launched && _bossZombie.hp > 0f;
        public float BossHpRatio => IsBossAlive && _bossZombie.maxHp > 0f ? Mathf.Clamp01(_bossZombie.hp / _bossZombie.maxHp) : 0f;
        public int LiveZombieCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _zombies.Count; i++)
                    if (!_zombies[i].launched && _zombies[i].hp > 0f) c++;
                return c;
            }
        }

        public readonly Dictionary<SurvRes, int> SessionGains = new Dictionary<SurvRes, int>();
        public IReadOnlyList<ScavengePoi> Pois => _pois;
        public Vector2 TruckWorldPos => _truckPos;
        public Vector2 TruckFacingDir => Vector2.up;
        public Vector2 CameraCenterWorld => _cam != null ? (Vector2)_cam.transform.position : Vector2.zero;

        // 车辆横向控制状态（1:1 零延迟直驱）
        float _truckLaneX;
        float _targetLaneX;
        float _truckLateralVel;
        bool _hasDirectDragTarget;
        Vector2 _joyInput;
        Vector2 _truckPos;
        float _roadScrollDist;
        float _currentRoadSpeed = 5.2f;
        float _currentCamOrtho = 6.2f;
        float _savedOrtho;
        Vector3 _savedCamPos;

        // 波次导演与计时器
        int _nextGateId = 1;
        int _waveCursor;
        float _waveTimer;
        float _hordeTrickleTimer;
        bool _forkSpawnedForSegment;
        bool _bossSpawned;
        HighwayZombie _bossZombie;
        float _victoryExitTimer;
        string _victoryExitMsg;
        bool _victoryExitFullClear;

        // 战斗与特效计时器
        float _turretFireCd;
        float _coDriverFireCd;
        float _sideWeaponTickCd;
        float _rearMineCd;
        float _turretRecoil;
        float _muzzleFlashTimer;
        float _truckHitFlash;
        float _teslaStormTimer;
        float _teslaZapTick;
        float _goldDozerTimer;
        float _tempSideSawTimer;
        float _toxicDamageTick;
        float _dustTick;
        float _hitStopTimer;
        float _camTrauma;
        Vector2 _camKickOffset;
        float _wreckCinematicTimer;
        int _wreckBlastStep;
        int _turretShotSeq;
        Vector2? _lastTurretAimWorldPos;

        // 动态生成的轻量贴图缓存
        static Sprite _softGlowSprite;
        static Sprite _hollowRingSprite;
        static Sprite _tracerCoreSprite;
        static Sprite _muzzleStarSprite;
        static Sprite _whiteQuadSprite;
        static Texture2D _gateGlassTex;

        public event System.Action<SurvRes, int> OnStreetPickup;
        public event System.Action OnCargoFullSettlement;
        public event System.Action<Vector3, int, bool> OnCityDamageNumber;
        public event System.Action<Vector3, int> OnCityHealNumber;
        public event System.Action<string> OnCityToast;
        public event System.Action<CityOverclockPerkId[]> OnOverclockChoicesReady;
        public event System.Action<Vector3, string, Color> OnTruckUpgradeCallout;
        public event System.Action<int, int> OnKillCountChanged;

        public ForestCityScavengeArena(Camera cam, ForestSurvivalSim sim, ForestSurvivalWorld world)
        {
            _cam = cam;
            _sim = sim;
            _world = world;
        }

        // =====================================================================
        // 输入接口：支持全屏 1:1 水平拖拽（首选）+ 键盘/自动化兼容
        // =====================================================================
        public void SetHighwayDragDeltaNormalized(float deltaNormScreenX)
        {
            if (IsSettling || IsPausedForOverclock || IsPausedForStats || _wreckCinematicTimer > 0f || _victoryExitTimer > 0f) return;
            // 全屏宽的 74% 拖拽即覆盖左右满车道，单拇指横扫轻松直达两端，零死区、零延迟！
            float laneDelta = deltaNormScreenX * 2.55f;
            _targetLaneX = Mathf.Clamp(_targetLaneX + laneDelta, -TruckMaxLaneX, TruckMaxLaneX);
            _hasDirectDragTarget = true;
            if (Mathf.Abs(deltaNormScreenX) > 0.002f) AutoPilot = false;
        }

        public void SyncDragTargetToCurrent()
        {
            _targetLaneX = _truckLaneX;
            _hasDirectDragTarget = true;
        }

        public void SetJoystickInput(Vector2 dir)
        {
            _joyInput = Vector2.ClampMagnitude(dir, 1f);
            if (Mathf.Abs(_joyInput.x) > 0.04f)
            {
                _hasDirectDragTarget = false;
                AutoPilot = false;
            }
        }

        // =====================================================================
        // 进城开跑 & 返营清理
        // =====================================================================
        public int CurrentThreatTier { get; private set; }
        public int SessionOverflowCoins { get; private set; }
        public bool UsedHighwayReviveThisRun { get; private set; }
        float _cargoFullToastCd;

        public void StartRun(CitySiteDef site)
        {
            CurrentSite = site ?? _sim.CitySites[0];
            CurrentThreatTier = Mathf.Clamp(_sim.SelectedCityThreatTier, 0, 2);
            SessionOverflowCoins = 0;
            UsedHighwayReviveThisRun = false;
            _cargoFullToastCd = 0f;
            IsRunning = true;
            IsSettling = false;
            IsPausedForOverclock = false;
            IsPausedForStats = false;
            PendingOverclockChoices = null;
            AutoPilot = false;
            SessionGains.Clear();
            RunMods.Reset();
            Buffs.Reset();

            CurrentCargo = 0;
            CurrentSegment = 1;
            SegmentElapsedSec = 0f;
            TotalDistanceMeters = 0f;
            ClearedPoiCount = 0;
            IsForkActive = false;
            _forkSpawnedForSegment = false;
            _bossSpawned = false;
            _bossZombie = null;
            _victoryExitTimer = 0f;
            _victoryExitFullClear = false;
            _victoryExitMsg = string.Empty;

            BonusGateStreams = 0;
            BonusGateFireRatePct = 0f;
            BonusGateDamagePct = 0f;
            ActivePowerTier = 0;
            TotalKillCount = 0;
            KillStreak = 0;
            KillStreakTimer = 0f;
            OrbComboCount = 0;
            OrbComboTimer = 0f;
            ActiveOrbBannerText = string.Empty;

            NitroCooldown = 0f;
            NitroActiveTimer = 0f;
            LeaderSkillCooldown = 0f;
            SalvoOverdriveTimer = 0f;
            ShieldImmuneTimer = 0f;
            _teslaStormTimer = 0f;
            _goldDozerTimer = 0f;
            _tempSideSawTimer = 0f;
            _toxicDamageTick = 0f;
            _wreckCinematicTimer = 0f;
            _wreckBlastStep = 0;
            _hitStopTimer = 0f;
            _camTrauma = 0f;
            _camKickOffset = Vector2.zero;
            LastExtractSuccess = true;
            IsWreckedFailure = false;
            SettlementHeadline = "完美撤离 · 100% 满载入库";
            RunElapsedSec = 0f;
            InToxicHazardNow = false;
            InOilSlickNow = false;
            _turretShotSeq = 0;

            RebuildCombatStats(syncHpFull: true);

            _savedOrtho = _cam.orthographicSize;
            _savedCamPos = _cam.transform.position;
            _currentCamOrtho = ComputeHighwayOrthoSize();
            _cam.orthographicSize = _currentCamOrtho;
            _cam.transform.position = new Vector3(0f, 0f, -20f);

            _truckLaneX = 0f;
            _targetLaneX = 0f;
            _truckLateralVel = 0f;
            _hasDirectDragTarget = true;
            _joyInput = Vector2.zero;
            _roadScrollDist = 0f;
            _currentRoadSpeed = 5.2f;
            _waveCursor = 0;
            _waveTimer = 3.2f;
            _hordeTrickleTimer = 1.8f;

            if (_world != null && _world.SliceRootGo != null)
                _world.SliceRootGo.SetActive(false);
            BuildHighwayWorld();

            ProjectRoad(_truckLaneX, 0f, out _truckPos, out _);
            SyncTruckVisual(0.016f);

            // 开局即有目标：0.5 秒内迎面就有首波尸潮 + 爆破红油桶，拒绝 1 秒空跑！
            SpawnOpeningWelcomeWave();
            OnCityToast?.Invoke($"★ 驶入【{CurrentSite.name}】！左右滑动扫射变蓝门、抢箱突围！");
            OnKillCountChanged?.Invoke(0, 0);
        }

        void RebuildCombatStats(bool syncHpFull = false)
        {
            float prevMaxHp = MaxTruckHp;
            Stats.Rebuild(
                _sim,
                RunMods,
                Buffs,
                killStreakScavengePct: KillStreakScavengeBonusPct,
                inActivePoi: true, // 公路持续交火：让铁卫团副驾防御被动全程有效！
                inOilSlick: InOilSlickNow,
                zoneIndex: CurrentSite != null ? CurrentSite.zoneIndex : 0,
                clearedPoiCount: ClearedPoiCount,
                gateBonusStreams: BonusGateStreams,
                gateFireRateAddPct: BonusGateFireRatePct,
                gateDamageAddPct: BonusGateDamagePct);
            Buffs.ClearDirty();

            MaxTruckHp = Stats.MaxHp;
            MaxCargo = Stats.MaxCargo;
            if (syncHpFull)
                TruckHp = MaxTruckHp;
            else if (prevMaxHp > 0.1f && MaxTruckHp > prevMaxHp)
                TruckHp = Mathf.Min(MaxTruckHp, TruckHp + (MaxTruckHp - prevMaxHp));
            else
                TruckHp = Mathf.Clamp(TruckHp, 0f, MaxTruckHp);

            RecomputeTruckPowerTierVisuals();
        }

        void RecomputeTruckPowerTierVisuals()
        {
            int score = BonusGateStreams * 2
                      + Mathf.FloorToInt(BonusGateDamagePct / 0.25f)
                      + Mathf.FloorToInt(BonusGateFireRatePct / 0.25f)
                      + RunMods.totalPicks;
            ActivePowerTier = score >= 7 ? 3 : (score >= 4 ? 2 : (score >= 2 ? 1 : 0));

            Color auraCol = _goldDozerTimer > 0f
                ? new Color(1f, 0.86f, 0.22f, 0.68f)
                : (_teslaStormTimer > 0f
                    ? new Color(0.24f, 0.92f, 1f, 0.65f)
                    : (ActivePowerTier >= 3
                        ? new Color(1f, 0.48f, 0.18f, 0.60f)
                        : (ActivePowerTier == 2
                            ? new Color(1f, 0.82f, 0.28f, 0.56f)
                            : (ActivePowerTier == 1
                                ? new Color(0.32f, 0.88f, 1f, 0.50f)
                                : new Color(0.68f, 0.96f, 1f, 0.42f)))));

            bool showTempSaws = _tempSideSawTimer > 0f || RunMods.GetPerkLevel(CityOverclockPerkId.OverclockSaws) > 0;
            _toonTruckRig?.SetHighwayPowerVisuals(ActivePowerTier, showTempSaws, _goldDozerTimer > 0f, auraCol);
        }

        // =====================================================================
        // 主循环 Tick
        // =====================================================================
        public void Tick(float dt)
        {
            if (!IsRunning) return;
            dt = Mathf.Min(dt, 0.05f);

            // 动态适配屏宽（横竖切换/窗口缩放零拉伸）
            UpdateHighwayCamera(dt);

            if (IsSettling || IsPausedForOverclock || IsPausedForStats)
                return;

            // 战车损毁爆炸慢镜收尾
            if (_wreckCinematicTimer > 0f)
            {
                _wreckCinematicTimer -= dt;
                float prog = 1f - Mathf.Clamp01(_wreckCinematicTimer / 1.05f);
                if (prog > 0.30f && _wreckBlastStep == 0)
                {
                    _wreckBlastStep = 1;
                    SpawnExplosionBurst(_truckPos + new Vector2(-0.32f, 0.26f), new Color(1f, 0.56f, 0.18f, 1f), 1.25f);
                    AddTrauma(0.55f);
                }
                else if (prog > 0.64f && _wreckBlastStep == 1)
                {
                    _wreckBlastStep = 2;
                    SpawnExplosionBurst(_truckPos + new Vector2(0.34f, 0.16f), new Color(1f, 0.34f, 0.12f, 1f), 1.45f);
                    AddTrauma(0.70f);
                }
                TickVisualFxOnly(dt);
                SyncTruckVisual(dt);
                if (_wreckCinematicTimer <= 0f)
                    TriggerFailureSettlement(isWreckedFailure: true, "战车装甲彻底损毁！仅抢救回极少量保底残骸");
                return;
            }

            // 凯旋撤离冲出高速演出
            if (_victoryExitTimer > 0f)
            {
                _victoryExitTimer -= dt;
                _currentRoadSpeed = Mathf.Lerp(_currentRoadSpeed, 14.5f, dt * 6f);
                _roadScrollDist += _currentRoadSpeed * dt;
                UpdateRoadScrollingVisuals(dt);
                TickFlyingParcels(dt);
                TickVisualFxOnly(dt);
                SyncTruckVisual(dt);
                if (_victoryExitTimer <= 0f)
                    CompleteSuccessfulExtraction(_victoryExitMsg, _victoryExitFullClear);
                return;
            }

            // 短促打击顿帧（仅顿打击瞬间，不粘操作）
            if (_hitStopTimer > 0f)
            {
                _hitStopTimer -= dt;
                dt *= 0.22f;
            }

            RunElapsedSec += dt;
            if (!IsForkActive && !_bossSpawned)
                SegmentElapsedSec += dt;

            // 1. 倒计时与状态刷新
            if (NitroCooldown > 0f) NitroCooldown = Mathf.Max(0f, NitroCooldown - dt);
            if (NitroActiveTimer > 0f) NitroActiveTimer = Mathf.Max(0f, NitroActiveTimer - dt);
            if (LeaderSkillCooldown > 0f) LeaderSkillCooldown = Mathf.Max(0f, LeaderSkillCooldown - dt);
            if (SalvoOverdriveTimer > 0f) SalvoOverdriveTimer = Mathf.Max(0f, SalvoOverdriveTimer - dt);
            if (ShieldImmuneTimer > 0f) ShieldImmuneTimer = Mathf.Max(0f, ShieldImmuneTimer - dt);
            if (_teslaStormTimer > 0f) _teslaStormTimer = Mathf.Max(0f, _teslaStormTimer - dt);
            if (_goldDozerTimer > 0f) _goldDozerTimer = Mathf.Max(0f, _goldDozerTimer - dt);
            if (_tempSideSawTimer > 0f) _tempSideSawTimer = Mathf.Max(0f, _tempSideSawTimer - dt);

            Buffs.Tick(dt);
            if (KillStreakTimer > 0f)
            {
                KillStreakTimer -= dt;
                if (KillStreakTimer <= 0f) KillStreak = 0;
            }

            // 2. 公路推进速度（清晰可读黄金节奏：常规 ~4.2s 完整阅览并射翻策略门；岔口降至 3.6m/s 留足 ~6s 从容抉择；氮气 1.4× 爽快冲刺且仍看得清！）
            bool nitroOn = NitroActiveTimer > 0f || _goldDozerTimer > 0f;
            float baseSpeed = CurrentSegment == 1 ? 5.2f : (CurrentSegment == 2 ? 5.8f : 4.8f);
            float wantSpeed = nitroOn ? baseSpeed * 1.40f : (IsForkActive ? 3.6f : (_bossSpawned ? 4.6f : baseSpeed));
            _currentRoadSpeed = Mathf.Lerp(_currentRoadSpeed, wantSpeed, Mathf.Min(1f, dt * 6.5f));
            _roadScrollDist += _currentRoadSpeed * dt;
            TotalDistanceMeters += _currentRoadSpeed * dt * 2.4f;

            // 3. 1:1 零延迟水平移动（彻底根治旧版开车漂移不灵敏！）
            UpdateTruckHorizontalControl(dt);

            // 4. 地面毒雾/机油判定与数值刷新
            TickHighwayHazards(dt, nitroOn);
            Buffs.SetCondition(CityBuffId.ToxicHazard, InToxicHazardNow && Stats.HazardResistPct < 100);
            Buffs.SetCondition(CityBuffId.OilSlick, InOilSlickNow && !nitroOn);
            if (Buffs.IsDirty) RebuildCombatStats();

            // 5. 波次导演 + 分段撤离岔口 + 第3段区域尸王
            TickWaveDirector(dt);

            // 6. 公路滚动、路景、战车武装开火、射门、补给箱、油桶、丧尸与特效更新
            UpdateRoadScrollingVisuals(dt);
            TickHighwayWeapons(dt);
            TickHighwayProjectiles(dt);
            TickHighwayGates(dt);
            TickHighwayCrates(dt, nitroOn);
            TickHighwayBarrelsAndBarricades(dt, nitroOn);
            TickHighwayZombies(dt, nitroOn);
            TickActiveBuffPowers(dt);
            TickFlyingParcels(dt);
            TickVisualFxOnly(dt);
            SyncTruckVisual(dt);
        }

        void UpdateTruckHorizontalControl(float dt)
        {
            float prevLaneX = _truckLaneX;
            bool slippy = InOilSlickNow && NitroActiveTimer <= 0f && _goldDozerTimer <= 0f;

            if (AutoPilot)
            {
                float aiTarget = ComputeHighwayAutoPilotLaneX();
                float aiSpeed = slippy ? 1.55f : 2.95f;
                _truckLaneX = Mathf.MoveTowards(_truckLaneX, aiTarget, aiSpeed * dt);
                _targetLaneX = _truckLaneX;
            }
            else if (_hasDirectDragTarget)
            {
                // 真 1:1 极速跟手（正常 32/s 几乎零帧滞后；机油打滑带略降阻尼体现地形机关！）
                float followRate = slippy ? 7.5f : 34f;
                _truckLaneX = Mathf.Lerp(_truckLaneX, _targetLaneX, Mathf.Min(1f, dt * followRate));
                if (Mathf.Abs(_truckLaneX - _targetLaneX) < 0.002f) _truckLaneX = _targetLaneX;
            }
            else if (Mathf.Abs(_joyInput.x) > 0.02f)
            {
                float moveSpeed = (slippy ? 1.65f : 2.95f) * (1f + (_sim.TruckChassisLvs[(int)TruckChassisSlot.TurboEngine] - 1) * 0.07f);
                _truckLaneX = Mathf.Clamp(_truckLaneX + _joyInput.x * moveSpeed * dt, -TruckMaxLaneX, TruckMaxLaneX);
                _targetLaneX = _truckLaneX;
            }

            _truckLaneX = Mathf.Clamp(_truckLaneX, -TruckMaxLaneX, TruckMaxLaneX);
            _truckLateralVel = dt > 0.0005f ? (_truckLaneX - prevLaneX) / dt : 0f;
            ProjectRoad(_truckLaneX, 0f, out _truckPos, out _);
            ForestAudioManager.SetTruckEngineState(Mathf.Clamp01(_currentRoadSpeed / 22f), NitroActiveTimer > 0f || _goldDozerTimer > 0f);
        }

        float ComputeHighwayAutoPilotLaneX()
        {
            // 1. 躲避 Boss 红区重砸
            if (_bossZombie != null && !_bossZombie.launched && _bossZombie.bossSlamTelegraph > 0.05f)
                return _bossZombie.bossSlamLaneX > 0f ? -0.52f : 0.52f;

            // 2. 岔口抉择：血量充裕往右深入、低血往左撤离
            if (IsForkActive)
                return TruckHp < MaxTruckHp * 0.35f ? -0.48f : 0.48f;

            // 3. 优先对准最近的增益门（蓝门直接吃，红门先对准射绿再吃）
            HighwayGate bestGate = null;
            float bestGateZ = 24f;
            for (int i = 0; i < _gates.Count; i++)
            {
                var g = _gates[i];
                if (g.triggered || g.isFork) continue;
                if (g.distZ > 0.8f && g.distZ < bestGateZ)
                {
                    if (bestGate == null || g.value > bestGate.value || g.distZ < bestGateZ - 4f)
                    {
                        bestGate = g;
                        bestGateZ = g.distZ;
                    }
                }
            }
            if (bestGate != null) return Mathf.Clamp(bestGate.laneX, -0.68f, 0.68f);

            // 4. 其次打爆补给箱抢货
            for (int i = 0; i < _crates.Count; i++)
            {
                if (_crates[i].distZ > 3f && _crates[i].distZ < 22f)
                    return Mathf.Clamp(_crates[i].laneX, -0.68f, 0.68f);
            }

            // 5. 对准最近的丧尸密集线扫射
            float sumX = 0f;
            int cnt = 0;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.launched || z.distZ < 1.5f || z.distZ > 22f) continue;
                sumX += z.laneX;
                cnt++;
                if (cnt >= 5) break;
            }
            if (cnt > 0) return Mathf.Clamp(sumX / cnt, -0.65f, 0.65f);
            return Mathf.Sin(RunElapsedSec * 1.1f) * 0.35f;
        }

        // =====================================================================
        // 主动技 & 肉鸽超频 & 结算闭环
        // =====================================================================
        public bool TriggerNitroBoost()
        {
            if (!IsRunning || IsSettling || IsPausedForOverclock || _wreckCinematicTimer > 0f || NitroCooldown > 0.05f)
                return false;
            NitroActiveTimer = 2.4f;
            NitroCooldown = NitroMaxCooldown;
            Buffs.SetTimed(CityBuffId.NitroBoost, NitroActiveTimer);
            RebuildCombatStats();
            AddTrauma(0.32f, Vector2.up);
            _toonTruckRig?.TriggerPowerUpPulse(new Color(1f, 0.62f, 0.16f, 1f), 0.22f, 0.42f);
            SpawnShockwaveRing(_truckPos, new Color(1f, 0.66f, 0.22f, 1f), 2.8f, 0.34f);
            ForestAudioManager.Play(GameSfx.TruckNitro, 0.94f, 0.05f, 0.12f);
            OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), "氮气狂飙 · 霸体碾压!", new Color32(255, 198, 64, 255));
            OnCityToast?.Invoke("★ 氮气冲撞激活！2.4s 霸体加速 + 2.2倍碾压撞碎一切路障！");
            return true;
        }

        public bool TriggerLeaderActiveSkill()
        {
            if (!IsRunning || IsSettling || IsPausedForOverclock || _wreckCinematicTimer > 0f || LeaderSkillCooldown > 0.05f)
                return false;
            LeaderSkillCooldown = LeaderSkillMaxCooldown;
            float pwr = Stats.LeaderSkillPowerScale;

            switch (_sim.SelectedLeaderSkill)
            {
                case LeaderActiveSkillId.ThermobaricGrenade:
                {
                    float[] laneTargets = { -0.52f, 0.0f, 0.52f };
                    float[] distTargets = { 13.5f, 18.0f, 14.5f };
                    for (int k = 0; k < 3; k++)
                    {
                        SpawnLobbedThermobaricGrenade(laneTargets[k], distTargets[k], 245f * pwr);
                    }
                    AddTrauma(0.30f, Vector2.up);
                    _toonTruckRig?.TriggerPowerUpPulse(new Color(1f, 0.42f, 0.16f, 1f), 0.18f, 0.32f);
                    ForestAudioManager.Play(GameSfx.AtkShotgun, 0.88f, 0.05f, 0.10f);
                    OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), "温压集束雷 齐射!", new Color32(255, 138, 64, 255));
                    OnCityToast?.Invoke("★ 车长绝技【温压集束雷】三连覆盖轰炸前方车道！");
                    break;
                }
                case LeaderActiveSkillId.NanoRepairWrench:
                {
                    float healPct = Mathf.Clamp(0.32f + _sim.LeaderGearTiers[(int)LeaderGearSlot.TacticalBelt] * 0.065f, 0.32f, 0.58f);
                    float healAmt = MaxTruckHp * healPct;
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + healAmt);
                    ShieldImmuneTimer = 2.4f;
                    Buffs.SetTimed(CityBuffId.NanoShield, ShieldImmuneTimer);
                    RebuildCombatStats();
                    // 冲击波把前方 16m 内尸群全数震退 + 重创
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        var z = _zombies[i];
                        if (z.launched || z.distZ > 16f) continue;
                        if (!z.isBoss) z.distZ = Mathf.Min(MaxRoadDist - 2f, z.distZ + 7.5f);
                        DamageHighwayZombie(z, 92f * pwr, isCrit: false);
                    }
                    SpawnShockwaveRing(_truckPos, new Color(0.28f, 1f, 0.66f, 1f), 3.6f, 0.40f);
                    _toonTruckRig?.TriggerPowerUpPulse(new Color(0.28f, 1f, 0.64f, 1f), 0.22f, 0.40f);
                    OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.85f), Mathf.RoundToInt(healAmt));
                    OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.25f), $"纳米快修 +{Mathf.RoundToInt(healAmt)}", new Color32(82, 255, 152, 255));
                    ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.90f, 0.04f, 0.12f);
                    OnCityToast?.Invoke($"★ 【纳米快修】恢复 {Mathf.RoundToInt(healAmt)} 装甲并震退全屏尸潮！");
                    break;
                }
                default: // FullSalvoOverdrive
                {
                    SalvoOverdriveTimer = 6.2f;
                    Buffs.SetTimed(CityBuffId.SalvoOverdrive, SalvoOverdriveTimer);
                    RebuildCombatStats();
                    SpawnShockwaveRing(_truckPos, new Color(1f, 0.82f, 0.22f, 1f), 3.2f, 0.36f);
                    _toonTruckRig?.TriggerPowerUpPulse(new Color(1f, 0.78f, 0.20f, 1f), 0.24f, 0.45f);
                    OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.15f), "全弹超载 火力全开!", new Color32(255, 224, 72, 255));
                    ForestAudioManager.Play(GameSfx.UpgradeBurst, 0.92f, 0.04f, 0.12f);
                    OnCityToast?.Invoke("★ 【全弹超载】6秒全武器射速飙升，弹幕铺屏！");
                    break;
                }
            }
            return true;
        }

        public void TriggerOverclockModal()
        {
            if (IsSettling || IsPausedForOverclock) return;
            var pool = new List<CityOverclockPerkId>(12);
            for (int i = 0; i < CityRunModifierContext.AllPerks.Length; i++)
            {
                var pid = (CityOverclockPerkId)i;
                if (RunMods.GetPerkLevel(pid) < 3 && CityRunModifierContext.IsPerkEligible(pid, _sim))
                    pool.Add(pid);
            }
            if (pool.Count < 3)
            {
                pool.Clear();
                for (int i = 0; i < CityRunModifierContext.AllPerks.Length; i++)
                    if (CityRunModifierContext.IsPerkEligible((CityOverclockPerkId)i, _sim))
                        pool.Add((CityOverclockPerkId)i);
            }
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(0, i + 1);
                var tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            }
            PendingOverclockChoices = new[] { pool[0], pool[1 % pool.Count], pool[2 % pool.Count] };
            IsPausedForOverclock = true;
            OnOverclockChoicesReady?.Invoke(PendingOverclockChoices);
        }

        public void ApplyOverclockChoice(int choiceIdx)
        {
            if (!IsPausedForOverclock || PendingOverclockChoices == null) return;
            choiceIdx = Mathf.Clamp(choiceIdx, 0, PendingOverclockChoices.Length - 1);
            CityOverclockPerkId pid = PendingOverclockChoices[choiceIdx];
            float healRatio = RunMods.ApplyPerk(pid);
            RebuildCombatStats();
            if (healRatio > 0f)
            {
                float healAmt = MaxTruckHp * healRatio;
                TruckHp = Mathf.Min(MaxTruckHp, TruckHp + healAmt);
                OnCityHealNumber?.Invoke(_truckPos + new Vector2(0f, 0.78f), Mathf.RoundToInt(healAmt));
            }
            IsPausedForOverclock = false;
            PendingOverclockChoices = null;

            CityOverclockPerkDef def = CityRunModifierContext.GetDynamicDef(pid, _sim);
            _toonTruckRig?.TriggerPowerUpPulse(new Color(0.32f, 0.94f, 1f, 1f), 0.24f, 0.45f);
            SpawnShockwaveRing(_truckPos, new Color(0.32f, 0.94f, 1f, 1f), 3.4f, 0.36f);
            OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.20f), $"超频：{def.title}!", new Color32(102, 244, 255, 255));
            OnCityToast?.Invoke($"★ 战车超频升级【{def.title} Lv.{RunMods.GetPerkLevel(pid)}】火力即刻进化！");
        }

        public void FinishAndReturnCamp()
        {
            if (!IsRunning) return;
            IsRunning = false;
            IsSettling = false;
            IsPausedForOverclock = false;
            IsPausedForStats = false;
            PendingOverclockChoices = null;

            foreach (var kv in SessionGains)
                _sim.Add(kv.Key, kv.Value, notifyToast: true);
            if (SessionOverflowCoins > 0)
                _sim.Coins += SessionOverflowCoins;
            _sim.CityRunsCompleted++;
            _sim.DailyCityRunsDone++;
            int baseXp = LastExtractSuccess ? (36 + ClearedPoiCount * 16) : (IsWreckedFailure ? 8 : 16);
            _sim.AddXp(Mathf.RoundToInt(baseXp * ForestSurvivalSim.CityThreatLootMuls[CurrentThreatTier]), new Vector2(13.4f, 19.3f));

            // 必须击杀区域尸王（ClearedPoiCount >= 3）才解锁下一城区与更高难度阶；1/2 段安全撤离仅保全物资！
            if (LastExtractSuccess && !IsWreckedFailure && CurrentSite != null && ClearedPoiCount >= 3)
            {
                if (CurrentSite.zoneIndex > _sim.MaxClearedCityZone)
                    _sim.MaxClearedCityZone = CurrentSite.zoneIndex;
                int z = CurrentSite.zoneIndex;
                if (z >= 0 && z < _sim.CityZoneThreatCleared.Length)
                    _sim.CityZoneThreatCleared[z] = Mathf.Max(_sim.CityZoneThreatCleared[z], CurrentThreatTier + 1);
            }
            _sim.NotifyCityRunCompleted();

            ClearArenaObjects();
            if (_arenaRoot != null) _arenaRoot.SetActive(false);
            if (_cam != null)
            {
                _cam.orthographicSize = _savedOrtho;
                _cam.transform.position = _savedCamPos;
            }
            if (_world != null && _world.SliceRootGo != null)
                _world.SliceRootGo.SetActive(true);
        }

        public bool TryReviveOnHighway()
        {
            if (!IsRunning || !IsWreckedFailure || UsedHighwayReviveThisRun) return false;
            UsedHighwayReviveThisRun = true;
            IsSettling = false;
            IsWreckedFailure = false;
            _wreckCinematicTimer = 0f;
            TruckHp = MaxTruckHp;
            ShieldImmuneTimer = 3.5f;
            _toonTruckRig?.SetWreckedCharred(false);
            _toonTruckRig?.TriggerPowerUpPulse(new Color(0.28f, 1f, 0.56f, 1f), 0.28f, 0.50f);
            DamageZombiesInRoadArea(0f, 3.0f, 1.5f, 8.0f, 9999f, isCrit: true);
            OnCityToast?.Invoke("★ 战车紧急修复复活！装甲回满并震飞周围尸群！");
            return true;
        }

        public bool IsNearExtractionGate() => IsForkActive || _victoryExitTimer > 0f;

        public void TriggerManualSettlement()
        {
            if (IsSettling) return;
            if (IsForkActive || _victoryExitTimer > 0f)
                CompleteSuccessfulExtraction("成功驶入安全撤离高速口！100% 战利品完好带回！", fullBossClear: false);
            else
                TriggerFailureSettlement(isWreckedFailure: false, "中途放弃突围！稀有蓝图/芯片已遗失，仅保留 25% 基础散料");
        }

        void BeginVictoryExitRollout(string msg, bool fullBossClear)
        {
            if (_victoryExitTimer > 0f || IsSettling) return;
            _victoryExitTimer = 1.15f;
            _victoryExitMsg = msg;
            _victoryExitFullClear = fullBossClear;
            IsForkActive = false;
            _toonTruckRig?.TriggerPowerUpPulse(new Color(0.32f, 1f, 0.58f, 1f), 0.24f, 0.45f);
            SpawnShockwaveRing(_truckPos, new Color(0.32f, 1f, 0.58f, 1f), 4.0f, 0.42f);
            ForestAudioManager.Play(GameSfx.ExtractSuccess, 0.96f, 0.02f, 0.25f);
            OnTruckUpgradeCallout?.Invoke(_truckPos + new Vector2(0f, 1.35f), "安全撤离 · 满载归营!", new Color32(96, 255, 148, 255));
            OnCityToast?.Invoke($"★ {msg}");
        }

        void CompleteSuccessfulExtraction(string bannerMsg, bool fullBossClear)
        {
            if (IsSettling) return;
            LastExtractSuccess = true;
            IsWreckedFailure = false;
            SettlementHeadline = fullBossClear
                ? $"★ 击破尸王全线通关 · 100% 满载入库（击杀 {TotalKillCount}）"
                : $"安全撤离 · 100% 战利品满载入库（击杀 {TotalKillCount}）";
            if (SessionGains.Count == 0 && CurrentSite != null)
                SessionGains[CurrentSite.mainRes] = Mathf.Max(4, CurrentSite.mainMin / 2);
            OnCityToast?.Invoke(bannerMsg);
            IsSettling = true;
            OnCargoFullSettlement?.Invoke();
        }

        void TriggerFailureSettlement(bool isWreckedFailure, string reasonMsg)
        {
            if (IsSettling) return;
            LastExtractSuccess = false;
            IsWreckedFailure = isWreckedFailure;
            SettlementHeadline = isWreckedFailure
                ? "战车损毁 · 探索失败（稀有物资已遗失）"
                : "紧急弃路撤离 · 仅保留 25% 散料";

            float keepRatio = isWreckedFailure ? 0.12f : 0.25f;
            var keys = new List<SurvRes>(SessionGains.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                SurvRes k = keys[i];
                if (k == SurvRes.Blueprint || k == SurvRes.MutantChip || k == SurvRes.HeroMedal)
                    SessionGains.Remove(k);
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

        public void ApplyExternalDamage(float rawDmg, bool ignoreZoneDr = true)
        {
            DamageTruckArmor(rawDmg, ignoreZoneDr);
        }

        public void RefreshTruckPaintSkin()
        {
            if (_toonTruckRig != null && _sim != null)
                _toonTruckRig.ApplyPaintSkin(_sim.SelectedTruckPaint);
        }

        // =====================================================================
        // HUD 投影视图填充（给高清 TMP 门/箱/岔口 UI 层实时同步坐标，零 GC！）
        // =====================================================================
        public void FillHighwayGateHudViews(List<HighwayGateHudView> outList)
        {
            outList.Clear();
            for (int i = 0; i < _gates.Count; i++)
            {
                var g = _gates[i];
                if (g.triggered || g.distZ < -0.5f || g.distZ > MaxRoadDist - 1.2f) continue;
                ProjectRoad(g.laneX, g.distZ, out Vector2 wp, out float sc);
                float fadeIn = Mathf.Clamp01((MaxRoadDist - 1.2f - g.distZ) / 4.5f);
                GetGateHudCopy(g, out string header, out string mainVal, out string sub, out Color acc);
                float frameH = g.cachedFrameH > 0.1f ? g.cachedFrameH : (g.isFork ? 1.85f : 1.48f) * sc;
                float hudScale = Mathf.Clamp(frameH / 1.56f, 0.46f, 1.18f);
                outList.Add(new HighwayGateHudView
                {
                    id = g.id,
                    worldPos = new Vector3(wp.x, wp.y + frameH * (g.isFork ? 0.34f : 0.36f), 0f),
                    scale = hudScale,
                    kind = g.kind,
                    headerText = header,
                    mainValueText = mainVal,
                    subText = sub,
                    accentColor = acc,
                    isPositive = g.isFork ? (g.kind == HighwayGateKind.ForkExtract) : (g.value >= 0),
                    isFork = g.isFork,
                    hitPop01 = Mathf.Clamp01(g.hitPopTimer / 0.16f),
                    alpha = fadeIn,
                });
            }
        }

        public void FillHighwayCrateHudViews(List<HighwayCrateHudView> outList)
        {
            outList.Clear();
            for (int i = 0; i < _crates.Count; i++)
            {
                var c = _crates[i];
                if (c.tr == null || c.distZ < 0.2f || c.distZ > MaxRoadDist - 2.0f) continue;
                ProjectRoad(c.laneX, c.distZ, out Vector2 wp, out float sc);
                float fadeIn = Mathf.Clamp01((MaxRoadDist - 2.0f - c.distZ) / 4.0f);
                outList.Add(new HighwayCrateHudView
                {
                    worldPos = new Vector3(wp.x, wp.y + 0.88f * sc, 0f),
                    scale = sc,
                    iconRes = c.blueprintAmt > 0 ? SurvRes.Blueprint : (c.chipAmt > 0 ? SurvRes.MutantChip : c.resA),
                    label = c.label,
                    hpRatio = c.maxHp > 0.01f ? Mathf.Clamp01(c.hp / c.maxHp) : 0f,
                    isRare = c.isRare,
                    hitPop01 = Mathf.Clamp01(c.hitPop / 0.14f),
                    alpha = fadeIn,
                });
            }
        }

        // 兼容旧版 HUD/Radar/Editor 的无害占位方法
        public void FillOverclockPodPositions(List<Vector2> outList) { outList?.Clear(); }
        public void FillRadarBlips(List<RadarBlip> outBlips) { outBlips?.Clear(); }
        public void FillZombieHeatBlips(List<Vector2> outNormPositions, int maxSamples = 36) { outNormPositions?.Clear(); }
        public void GetCameraRadarViewport(out Vector2 centerNorm, out Vector2 halfSizeNorm) { centerNorm = Vector2.zero; halfSizeNorm = new Vector2(0.3f, 0.4f); }
        public void GetNearestNavigationTargets(out Vector2? nearestPoi, out Vector2? nearestOrb, out Vector2? nearestGate, out bool gateRecommended)
        {
            nearestPoi = null; nearestOrb = null; nearestGate = null; gateRecommended = false;
        }
        public void GetOffscreenTacticalTargets(
            out Vector2? nearestPoi, out bool nearestPoiIsVault, out Vector2? nearestExtractGate, out bool extractRecommended,
            out Vector2? bossPos, out Vector2? nearestPod, out Vector2 threatDirWorld, out int offscreenThreatCount)
        {
            nearestPoi = null; nearestPoiIsVault = false; nearestExtractGate = null; extractRecommended = false;
            bossPos = null; nearestPod = null; threatDirWorld = Vector2.zero; offscreenThreatCount = 0;
        }
        public void SpawnRandomSkillOrb(Vector2 pos) { }
        public void SpawnSkillOrbOfKind(CitySkillOrbKind kind, Vector2 pos) { }
    }
}
