using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》重制版进城搜打撤战车割草舞台：
    /// 1. 3×3 无缝美漫十字街区大地图（5大递进城区：加油站/步行街/汽修厂/急诊疫区/防卫总库，含机油打滑与尸毒雾环境机制）
    /// 2. 搜打撤（Extraction Looter）三级驻点搜刮圈（快搜亭 / 3段锁进度主力店铺 / 破障高危金库）+ 离圈缓冲保护 + 绿色高速撤离闸口
    /// 3. 《宫爆老奶奶》式 8 种发光战术技能球走位拾取爆发 + 连吃 OVERDRIVE 升阶
    /// 4. 可视化战车改装（三阶车体、前置碎尸滚筒、车顶旋转三炮塔、侧翼双圆锯/喷火器、车尾感应地雷）+ 主角车长主动绝技 + 英雄副驾三大阵营联动
    /// 5. 预留局内肉鸽动态修正上下文 CityRunModifierContext
    /// </summary>
    public sealed class ForestCityScavengeArena
    {
        public sealed class ScavengePoi
        {
            public int index;
            public int tier; // 0=快搜点(1段), 1=主力商店(3段), 2=高危金库(3段+惊动尸王)
            public string title;
            public Vector2 pos;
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
            public SpriteRenderer ringSr;
            public float waveSpawnAccum;
        }

        public struct RadarBlip
        {
            public Vector2 normPos; // -1..1 within HalfBound
            public int kind;        // 0=Shop, 1=Vault, 2=ExtractGate, 3=SkillOrb, 4=Boss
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
            public bool isToxic; // false=oil slick, true=biohazard toxic fog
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

        sealed class SkillOrbPickup
        {
            public CitySkillOrbKind kind;
            public Transform tr;
            public SpriteRenderer sr;
            public Transform haloTr;
            public Vector2 pos;
            public float life;
            public float phase;
        }

        sealed class RicochetSawDisc
        {
            public Transform tr;
            public Vector2 pos;
            public Vector2 vel;
            public float life;
            public float dmg;
            public float hitCd;
        }

        sealed class FirePuddle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 pos;
            public float life;
            public float tickCd;
            public float dmg;
        }

        sealed class ProximityMineObj
        {
            public Transform tr;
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
        }

        sealed class StreetZombie
        {
            public Transform tr;
            public SpriteRenderer sr;
            public ForestSpriteFlipbook flipbook;
            public bool isBoss;
            public bool isRunner;
            public bool isArmored;
            public bool isBoomer;
            public float hp;
            public float maxHp;
            public float hitFlash;
            public float frozenTimer;
            public float contactCd;
            public Vector2 vel;
            public float phase;
            public bool launched;
            public float launchT;
            public Vector3 launchVel;
        }

        sealed class CityProjectile
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 fromPos;
            public Vector3 toPos;
            public StreetZombie targetZombie;
            public Transform targetBarrel;
            public float damage;
            public float splashRadius;
            public bool spin;
            public bool isCrit;
            public float t;
            public float dur;
        }

        sealed class PuffFx
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float life;
            public float maxLife;
            public Vector3 vel;
            public Color tint = Color.white;
        }

        readonly Camera _cam;
        readonly ForestSurvivalSim _sim;
        readonly ForestSurvivalWorld _world;
        readonly System.Random _rng = new System.Random(2026);

        public readonly CityRunModifierContext RunMods = new CityRunModifierContext();

        GameObject _arenaRoot;
        Transform _groundGridRoot;
        readonly List<SpriteRenderer> _groundTiles = new List<SpriteRenderer>();

        Transform _truckRoot;
        SpriteRenderer _truckSr;
        Transform _frontRamTr;
        Transform _turretTr;
        SpriteRenderer _turretSr;
        Transform _leftSideModTr, _rightSideModTr;
        ForestHeroPuppet _coDriverPuppet;

        readonly List<Transform> _cargoLayers = new List<Transform>();
        readonly List<ScavengePoi> _pois = new List<ScavengePoi>();
        readonly List<Vector2> _extractGatePositions = new List<Vector2>();
        readonly List<Transform> _extractGateTransforms = new List<Transform>();
        readonly List<DestructibleBarricade> _barricades = new List<DestructibleBarricade>();
        readonly List<GroundHazard> _hazards = new List<GroundHazard>();
        readonly List<StreetLoot> _loots = new List<StreetLoot>();
        readonly List<SkillOrbPickup> _orbs = new List<SkillOrbPickup>();
        readonly List<RicochetSawDisc> _sawDiscs = new List<RicochetSawDisc>();
        readonly List<FirePuddle> _firePuddles = new List<FirePuddle>();
        readonly List<ProximityMineObj> _mines = new List<ProximityMineObj>();
        readonly List<GravitySingularity> _vortices = new List<GravitySingularity>();
        readonly List<CityProjectile> _projectiles = new List<CityProjectile>();
        readonly List<StreetZombie> _zombies = new List<StreetZombie>();
        readonly List<Vector2> _solidBlockers = new List<Vector2>();
        readonly List<Transform> _barrels = new List<Transform>();
        readonly List<PuffFx> _puffs = new List<PuffFx>();
        readonly List<GameObject> _spawnedStatic = new List<GameObject>();

        StreetZombie _bossZombie;
        Transform _teslaAuraTr;
        SpriteRenderer _teslaAuraSr;
        Transform _goldDozerAuraTr;

        static Sprite _ringCircleSprite;
        static Sprite _whiteDiscSprite;

        public const float HalfBound = 15.6f;

        public bool IsRunning { get; private set; }
        public bool IsSettling { get; private set; }
        public bool AutoPilot { get; set; }
        public CitySiteDef CurrentSite { get; private set; }
        public int CurrentCargo { get; private set; }
        public int MaxCargo { get; private set; }
        public float TruckHp { get; private set; }
        public float MaxTruckHp { get; private set; }
        public float NitroCooldown { get; private set; }
        public float NitroMaxCooldown => _sim != null ? _sim.TruckNitroCooldownMax : 8.0f;
        public float NitroActiveTimer { get; private set; }

        public float LeaderSkillCooldown { get; private set; }
        public float LeaderSkillMaxCooldown => _sim != null ? _sim.LeaderActiveSkillCooldownMax : 12f;
        public float SalvoOverdriveTimer { get; private set; }
        public float ShieldImmuneTimer { get; private set; }

        // 宫爆技能球持续状态与连击
        public int OrbComboCount { get; private set; }
        public float OrbComboTimer { get; private set; }
        public string ActiveOrbBannerText { get; private set; } = string.Empty;
        float _teslaStormTimer;
        float _teslaZapTick;
        float _hellfireTrailTimer;
        float _hellfireDropTick;
        float _goldDozerTimer;

        // 搜打撤核心状态
        public ScavengePoi ActivePoi { get; private set; }
        public int ClearedPoiCount { get; private set; }
        public int TotalPoiCount => _pois.Count;
        public int HeatLevel { get; private set; } = 1; // 1..5 城区尸潮警戒度
        public float ExtractGateProgress01 { get; private set; }
        public bool IsInExtractGate { get; private set; }
        public bool LastExtractSuccess { get; private set; } = true;
        public string SettlementHeadline { get; private set; } = "完美撤离 · 满载入库";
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
        Vector2 _truckFacing = new Vector2(-1f, -0.5f);
        Vector2 _joyInput;
        float _swayVel;
        float _dustTick;
        float _shakeTimer;
        float _turretFireCd;
        float _coDriverFireCd;
        float _coDriverPulseCd;
        float _sideWeaponTickCd;
        float _rearMineDropCd;
        float _orbSpawnTimer;
        float _ambientZombieTimer;
        float _toxicDamageTick;

        Vector3 _savedCamPos;
        float _savedOrtho;
        Color _savedBg;

        public event System.Action<SurvRes, int> OnStreetPickup;
        public event System.Action OnCargoFullSettlement;
        public event System.Action<Vector3, int, bool> OnCityDamageNumber;
        public event System.Action<string> OnCityToast;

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

            IsRunning = true;
            IsSettling = false;
            AutoPilot = false;
            CurrentCargo = 0;
            MaxCargo = _sim.TruckMaxCargo;
            MaxTruckHp = _sim.TruckMaxHp;
            TruckHp = MaxTruckHp;
            NitroCooldown = 0f;
            NitroActiveTimer = 0f;
            LeaderSkillCooldown = 0f;
            SalvoOverdriveTimer = 0f;
            ShieldImmuneTimer = 0f;
            OrbComboCount = 0;
            OrbComboTimer = 0f;
            ActiveOrbBannerText = string.Empty;
            _teslaStormTimer = 0f;
            _hellfireTrailTimer = 0f;
            _goldDozerTimer = 0f;

            ActivePoi = null;
            ClearedPoiCount = 0;
            HeatLevel = 1;
            ExtractGateProgress01 = 0f;
            IsInExtractGate = false;
            LastExtractSuccess = true;
            SettlementHeadline = "完美撤离 · 满载入库";
            RunElapsedSec = 0f;
            InToxicHazardNow = false;
            InOilSlickNow = false;
            _orbSpawnTimer = 2.5f;
            _ambientZombieTimer = 3.2f;
            _rearMineDropCd = 2.0f;
            _coDriverPulseCd = 3.5f;
            SessionGains.Clear();

            _savedCamPos = _cam.transform.position;
            _savedOrtho = _cam.orthographicSize;
            _savedBg = _cam.backgroundColor;

            _world.SliceRootGo.SetActive(false);
            _cam.backgroundColor = GetZoneAtmosphereBg(CurrentSite.zoneIndex);
            _cam.orthographicSize = 5.25f;

            BuildArenaWorld();
            _truckPos = new Vector2(0f, -11.4f);
            _truckVel = Vector2.zero;
            _truckFacing = new Vector2(0f, 1f);
            SyncTruckVisual(0.016f);
            _cam.transform.position = new Vector3(_truckPos.x, _truckPos.y + 0.45f, -20f);
        }

        static Color GetZoneAtmosphereBg(int zoneIdx)
        {
            switch (zoneIdx)
            {
                case 0: return new Color32(58, 52, 46, 255);
                case 1: return new Color32(48, 52, 58, 255);
                case 2: return new Color32(42, 48, 58, 255);
                case 3: return new Color32(38, 54, 46, 255);
                default: return new Color32(46, 38, 44, 255);
            }
        }

        static Color GetZoneGroundTint(int zoneIdx)
        {
            switch (zoneIdx)
            {
                case 0: return new Color(1.02f, 0.98f, 0.92f, 1f);
                case 1: return Color.white;
                case 2: return new Color(0.90f, 0.94f, 1.02f, 1f);
                case 3: return new Color(0.86f, 1.00f, 0.88f, 1f);
                default: return new Color(0.96f, 0.88f, 0.90f, 1f);
            }
        }

        public bool TriggerNitroBoost()
        {
            if (!IsRunning || IsSettling) return false;
            if (NitroCooldown > 0.05f || NitroActiveTimer > 0.05f) return false;
            NitroActiveTimer = 2.0f;
            NitroCooldown = NitroMaxCooldown;
            _shakeTimer = 0.25f;
            OnCityToast?.Invoke("【氮气狂飙】霸体开启！无视碰撞碾碎尸群！");
            return true;
        }

        public bool TriggerLeaderActiveSkill()
        {
            if (!IsRunning || IsSettling) return false;
            if (LeaderSkillCooldown > 0.05f) return false;
            LeaderSkillCooldown = LeaderSkillMaxCooldown;
            float scale = _sim.LeaderActiveSkillPowerScale;

            switch (_sim.SelectedLeaderSkill)
            {
                case LeaderActiveSkillId.ThermobaricGrenade:
                {
                    _shakeTimer = 0.32f;
                    Vector2 baseCenter = _truckPos + _truckFacing.normalized * 2.4f;
                    if (_zombies.Count > 0)
                    {
                        float bestD = 6.5f;
                        for (int i = 0; i < _zombies.Count; i++)
                        {
                            if (_zombies[i].launched) continue;
                            float d = Vector2.Distance(_truckPos, _zombies[i].tr.localPosition);
                            if (d < bestD) { bestD = d; baseCenter = _zombies[i].tr.localPosition; }
                        }
                    }
                    Vector2[] offsets = { Vector2.zero, new Vector2(-1.3f, 0.8f), new Vector2(1.3f, -0.7f) };
                    float blastDmg = 210f * scale;
                    for (int k = 0; k < offsets.Length; k++)
                    {
                        Vector2 bp = baseCenter + offsets[k];
                        SpawnExplosionBurst(bp, new Color(1f, 0.48f, 0.14f, 1f), 1.05f);
                        SpawnFirePuddleAt(bp, 4.5f, 38f * scale);
                        DamageZombiesInRadius(bp, 3.1f, blastDmg, isCrit: true);
                        DestroyBarricadesInRadius(bp, 2.5f, 99);
                    }
                    OnCityToast?.Invoke("车长绝技【温压集束雷】！烈焰覆盖轰平尸群！");
                    break;
                }
                case LeaderActiveSkillId.NanoRepairWrench:
                {
                    float heal = MaxTruckHp * Mathf.Clamp(0.32f + (_sim.LeaderGearTiers[(int)LeaderGearSlot.TacticalBelt] * 0.05f), 0.32f, 0.58f);
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + heal);
                    ShieldImmuneTimer = 1.8f;
                    _shakeTimer = 0.20f;
                    SpawnExplosionBurst(_truckPos, new Color(0.28f, 1f, 0.62f, 1f), 0.95f);
                    PushBackZombiesAround(_truckPos, 3.4f, 3.2f, 85f * scale);
                    OnCityToast?.Invoke($"车长绝技【纳米快修】！恢复 {Mathf.RoundToInt(heal)} 装甲并震飞近身丧尸！");
                    break;
                }
                default:
                {
                    SalvoOverdriveTimer = 6.0f;
                    _shakeTimer = 0.22f;
                    SpawnExplosionBurst(_truckPos, new Color(1f, 0.84f, 0.24f, 1f), 0.90f);
                    OnCityToast?.Invoke("车长绝技【全弹超载号角】！车载全武器射速翻倍！");
                    break;
                }
            }
            return true;
        }

        public void FinishAndReturnCamp()
        {
            if (!IsRunning) return;

            foreach (var kv in SessionGains)
                _sim.Add(kv.Key, kv.Value, notifyToast: true);

            _sim.CityRunsCompleted++;
            _sim.AddXp(LastExtractSuccess ? 48 : 20, new Vector2(13.4f, 19.3f));

            if (LastExtractSuccess && CurrentSite != null && ClearedPoiCount >= 1)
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
        }

        /// <summary>左上角返回键：若已在撤离口旁或无货则正常撤离，否则视为中途弃点紧急突围（遗失蓝图/芯片，保留60%基础散料）</summary>
        public void TriggerManualSettlement()
        {
            if (!IsRunning || IsSettling) return;
            bool nearGate = false;
            for (int i = 0; i < _extractGatePositions.Count; i++)
            {
                if (Vector2.Distance(_truckPos, _extractGatePositions[i]) < 3.6f)
                { nearGate = true; break; }
            }

            if (nearGate || ClearedPoiCount >= 2)
            {
                CompleteSuccessfulExtraction("成功驶出安全撤离点！100% 战利品完好带回！");
            }
            else
            {
                TriggerEmergencyEjectSettlement("中途紧急弃点返营（未走撤离口，稀有蓝图/芯片遗落，保留60%基础材料）");
            }
        }

        void CompleteSuccessfulExtraction(string bannerMsg)
        {
            if (IsSettling) return;
            LastExtractSuccess = true;
            SettlementHeadline = "完美撤离 · 100% 满载入库";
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

        void TriggerEmergencyEjectSettlement(string reasonMsg)
        {
            if (IsSettling) return;
            LastExtractSuccess = false;
            SettlementHeadline = "紧急烟雾撤离 · 遗失稀有蓝图";

            // 搜打撤惩罚：爆车或强行弃点将遗失稀有蓝图、芯片、勋章、招募卡，普通材料保留 55%~60%
            var keys = new List<SurvRes>(SessionGains.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                SurvRes k = keys[i];
                if (k == SurvRes.Blueprint || k == SurvRes.MutantChip || k == SurvRes.HeroMedal || k == SurvRes.RecruitTicket)
                    SessionGains.Remove(k);
                else
                    SessionGains[k] = Mathf.Max(1, Mathf.RoundToInt(SessionGains[k] * 0.55f));
            }
            if (SessionGains.Count == 0)
                SessionGains[SurvRes.Scrap] = 4;

            OnCityToast?.Invoke(reasonMsg);
            IsSettling = true;
            OnCargoFullSettlement?.Invoke();
        }

        // =====================================================================
        // 构建 3×3 无缝美漫城市街区 + 7大搜刮据点 + 2处绿色撤离高速口 + 改装战车
        // =====================================================================
        void BuildArenaWorld()
        {
            EnsureHelperSprites();
            if (_arenaRoot == null)
            {
                _arenaRoot = new GameObject("ZombieCityScavengeArena");
                BuildSeamlessCityGroundGrid(_arenaRoot.transform);
            }
            _arenaRoot.SetActive(true);
            ClearArenaObjects();

            Color groundTint = GetZoneGroundTint(CurrentSite.zoneIndex);
            for (int i = 0; i < _groundTiles.Count; i++)
                if (_groundTiles[i] != null) _groundTiles[i].color = groundTint;

            int zIdx = CurrentSite.zoneIndex;

            // 1. 南北两处常驻绿色发光【安全撤离高速口】
            SpawnExtractionGate(new Vector2(0f, -13.6f));
            SpawnExtractionGate(new Vector2(0f, 13.6f));

            // 2. 构建本城区 7 处差异化【搜打撤物资据点 (POIs)】
            // 2处外围快搜点 (Tier 0)
            SpawnScavengePoi(0, 0, "街角便利亭", "city_poi_kiosk", new Vector2(-5.4f, -8.2f), 2.35f, 3.4f, 1,
                SurvRes.Cloth, 5 + zIdx * 2, SurvRes.Ration, 3, 0, 0);
            SpawnScavengePoi(1, 0, "公路加油岛", "city_poi_gas", new Vector2(5.6f, -7.8f), 2.40f, 3.6f, 1,
                SurvRes.Water, 5 + zIdx * 2, SurvRes.Scrap, 6 + zIdx * 2, 0, 0);

            // 4处主力商店据点 (Tier 1, 3段锁进度!)
            SpawnScavengePoi(2, 1, "生鲜百货超市", "city_market", new Vector2(-8.6f, -1.2f), 2.65f, 7.0f, 3,
                CurrentSite.mainRes, Mathf.Max(6, CurrentSite.mainMin / 2), SurvRes.Water, 6, 0, 0);
            SpawnScavengePoi(3, 1, "五金汽修工坊", "city_garage", new Vector2(8.6f, -1.0f), 2.65f, 7.2f, 3,
                SurvRes.Scrap, 10 + zIdx * 4, SurvRes.Plank, 5 + zIdx, 1, 0);
            SpawnScavengePoi(4, 1, "急诊医疗药房", "city_pharmacy", new Vector2(-7.8f, 6.8f), 2.65f, 7.5f, 3,
                SurvRes.Parts, 3 + zIdx * 2, SurvRes.Herb, 6 + zIdx * 2, 0, 1);
            SpawnScavengePoi(5, 1, "前哨军需仓库", "city_depot", new Vector2(7.8f, 6.8f), 2.65f, 7.8f, 3,
                CurrentSite.subRes, Mathf.Max(5, CurrentSite.subMin / 2), SurvRes.Scrap, 8 + zIdx * 3, 1, 1);

            // 1处核心高危重宝金库 (Tier 2, 位于街区中心广场，由破障路障与尸王镇守!)
            SpawnScavengePoi(6, 2, zIdx >= 4 ? "军方防卫总金库" : "装甲押运金库车", "city_poi_bank_van",
                new Vector2(0f, 2.2f), 2.90f, 9.8f, 3,
                CurrentSite.mainRes, CurrentSite.mainMax / 2, SurvRes.HeroMedal, 1 + zIdx / 2,
                CurrentSite.blueprintDrop, CurrentSite.chipDrop);

            // 金库外围可撞碎路障防线（检验前置撞铲等级！）
            if (CurrentSite.reqRamLv >= 2)
            {
                Vector2[] barPos = { new Vector2(-2.2f, 0.4f), new Vector2(2.2f, 0.4f), new Vector2(0f, -0.3f) };
                for (int i = 0; i < barPos.Length; i++)
                    SpawnDestructibleBarricade(barPos[i], CurrentSite.reqRamLv);
            }

            // 3. 街景细节：歪斜路灯红绿灯、报废车路障、红油桶与行道枯树
            Vector2[] lampSpots =
            {
                new Vector2(-3.2f, -4.2f), new Vector2(3.2f, -4.2f),
                new Vector2(-3.2f, 4.4f), new Vector2(3.2f, 4.4f),
                new Vector2(-11.2f, -4.2f), new Vector2(11.2f, 4.4f),
            };
            for (int i = 0; i < lampSpots.Length; i++)
                SpawnStaticProp("city_prop_streetlight", lampSpots[i], 0.92f, addBlocker: false);

            Vector2[] wreckSpots = { new Vector2(-4.4f, 2.6f), new Vector2(4.6f, -3.6f), new Vector2(-11.0f, 3.0f), new Vector2(11.0f, -3.4f) };
            for (int i = 0; i < wreckSpots.Length; i++)
                SpawnStaticProp("city_wreck_blocker", wreckSpots[i], 0.95f, addBlocker: true, flip: (i % 2 == 1));

            Vector2[] barrelSpots =
            {
                new Vector2(-6.4f, -1.8f), new Vector2(6.4f, -1.6f),
                new Vector2(-5.8f, 5.4f), new Vector2(5.8f, 5.4f),
                new Vector2(-1.9f, 2.8f), new Vector2(1.9f, 2.8f),
            };
            for (int i = 0; i < barrelSpots.Length; i++)
            {
                var bgo = new GameObject("BoomBarrel_" + i);
                bgo.transform.SetParent(_arenaRoot.transform, false);
                bgo.transform.localPosition = barrelSpots[i];
                bgo.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
                var sr = bgo.AddComponent<SpriteRenderer>();
                sr.sprite = ForestArt.Get("city_barrel_boom", () => ForestPlaceholderArt.Stump(0));
                sr.sortingOrder = Mathf.RoundToInt(-barrelSpots[i].y * 100f);
                _barrels.Add(bgo.transform);
            }

            // 4. 城区差异化环境机关（Zone 2+ 机油湿滑水洼，Zone 3+ 绿色尸毒雾区！）
            if (zIdx >= 2)
            {
                Vector2[] oilSpots = { new Vector2(-2.5f, -6.2f), new Vector2(3.8f, 1.2f), new Vector2(-4.2f, 8.6f), new Vector2(6.2f, -4.0f) };
                for (int i = 0; i < oilSpots.Length; i++)
                    SpawnGroundHazard(oilSpots[i], isToxic: false);
            }
            if (zIdx >= 3)
            {
                Vector2[] toxSpots = { new Vector2(-7.2f, 6.2f), new Vector2(0f, 3.0f), new Vector2(7.0f, 6.2f), new Vector2(-3.5f, -1.2f) };
                for (int i = 0; i < toxSpots.Length; i++)
                    SpawnGroundHazard(toxSpots[i], isToxic: true);
            }

            // 5. 散落小补给箱 + 初始 4 颗《宫爆》发光战术技能球 + 街区巡游尸群 + 区域首领 Boss！
            for (int i = 0; i < 14; i++)
            {
                Vector2 lp = PickOpenStreetSpot(avoidSouthSpawn: true);
                SpawnLooseCrate(lp, i);
            }
            for (int i = 0; i < 4; i++)
            {
                SpawnRandomSkillOrb(PickOpenStreetSpot(avoidSouthSpawn: false));
            }
            int initialZombies = 22 + zIdx * 5;
            for (int i = 0; i < initialZombies; i++)
            {
                Vector2 zp = PickOpenStreetSpot(avoidSouthSpawn: true);
                SpawnStreetZombie(zp, i, isBoss: false);
            }
            _bossZombie = SpawnStreetZombie(new Vector2(0f, 3.4f), 999, isBoss: true);

            // 6. 构建模块化可视化武装战车 + 货斗堆叠层 + 英雄副驾驶
            BuildModularPlayerTruck();
        }

        void BuildSeamlessCityGroundGrid(Transform parent)
        {
            _groundGridRoot = new GameObject("CityMirroredBlocks3x3").transform;
            _groundGridRoot.SetParent(parent, false);
            _groundTiles.Clear();

            Texture2D roadTex = ForestArt.Tex("city_road_cross_bg");
            Sprite tileSp;
            if (roadTex != null)
            {
                // 单块 1024px 对应 11.2 世界单位，3×3 共覆盖 33.6×33.6 世界单位，镜像拼接保证所有马路牙子与斑马线 100% 严丝合缝！
                tileSp = Sprite.Create(roadTex, new Rect(0, 0, roadTex.width, roadTex.height), new Vector2(0.5f, 0.5f), roadTex.width / 11.2f, 0, SpriteMeshType.FullRect);
            }
            else
            {
                tileSp = ForestArt.Get("city_road_cross_bg", ForestPlaceholderArt.FogBlob);
            }

            const float tileWorldSize = 11.2f;
            for (int gy = -2; gy <= 2; gy++)
            {
                for (int gx = -2; gx <= 2; gx++)
                {
                    var tgo = new GameObject($"StreetBlock_{gx}_{gy}");
                    tgo.transform.SetParent(_groundGridRoot, false);
                    tgo.transform.localPosition = new Vector3(gx * tileWorldSize, gy * tileWorldSize, 0f);
                    var sr = tgo.AddComponent<SpriteRenderer>();
                    sr.sprite = tileSp;
                    sr.flipX = (Mathf.Abs(gx) % 2 == 1);
                    sr.flipY = (Mathf.Abs(gy) % 2 == 1);
                    sr.sortingOrder = -10000;
                    _groundTiles.Add(sr);
                }
            }
        }

        void BuildModularPlayerTruck()
        {
            var truckGo = new GameObject("PlayerWarTruck");
            truckGo.transform.SetParent(_arenaRoot.transform, false);
            _truckRoot = truckGo.transform;
            _truckSr = truckGo.AddComponent<SpriteRenderer>();
            _truckSr.sprite = ForestArt.Get(_sim.ActiveTruckBodySpriteKey, () => ForestArt.Get("truck_active", ForestPlaceholderArt.Tent));
            _truckRoot.localScale = new Vector3(0.92f, 0.92f, 1f);

            // 落地阴影
            var shGo = new GameObject("TruckShadow");
            shGo.transform.SetParent(_truckRoot, false);
            shGo.transform.localPosition = new Vector3(0f, -0.10f, 0f);
            shGo.transform.localScale = new Vector3(1.65f, 0.95f, 1f);
            var shSr = shGo.AddComponent<SpriteRenderer>();
            shSr.sprite = ForestPlaceholderArt.FogBlob();
            shSr.color = new Color(0f, 0f, 0f, 0.46f);
            shSr.sortingOrder = -9500;

            // 前置碎尸滚筒撞铲挂载 (FrontRam Lv.3+ 常驻显示，或吃黄金推土铲球时金光放大！)
            var ramGo = new GameObject("FrontCrusherRam");
            ramGo.transform.SetParent(_truckRoot, false);
            ramGo.transform.localPosition = new Vector3(-0.38f, -0.18f, 0f);
            ramGo.transform.localScale = new Vector3(0.56f, 0.56f, 1f);
            var ramSr = ramGo.AddComponent<SpriteRenderer>();
            ramSr.sprite = ForestArt.Get("mod_ram_sawroller", null);
            _frontRamTr = ramGo.transform;
            _frontRamTr.gameObject.SetActive(_sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam] >= 3);

            // 车顶旋转主炮塔挂载
            var turGo = new GameObject("RoofTurretMount");
            turGo.transform.SetParent(_truckRoot, false);
            turGo.transform.localPosition = new Vector3(-0.04f, 0.52f, 0f);
            turGo.transform.localScale = new Vector3(0.58f, 0.58f, 1f);
            _turretSr = turGo.AddComponent<SpriteRenderer>();
            _turretSr.sprite = ForestArt.Get(ForestSurvivalSim.GetTurretIconKey(_sim.EquippedTurret), null);
            _turretTr = turGo.transform;

            // 左右侧翼武器挂载（旋转碎尸圆锯盘 / 烈焰喷射器）
            if (_sim.EquippedSideWeapon != TruckSideWeaponType.None)
            {
                string sideKey = ForestSurvivalSim.GetSideWeaponIconKey(_sim.EquippedSideWeapon);
                Sprite sideSp = ForestArt.Get(sideKey, null);
                _leftSideModTr = CreateChildMod(_truckRoot, "LeftSideWeapon", sideSp, new Vector3(-0.34f, 0.08f, 0f), 0.46f);
                _rightSideModTr = CreateChildMod(_truckRoot, "RightSideWeapon", sideSp, new Vector3(0.34f, -0.06f, 0f), 0.46f);
                if (_rightSideModTr != null) _rightSideModTr.GetComponent<SpriteRenderer>().flipX = true;
            }

            // 宫爆【高压磁暴电网】与【黄金推土铲】环绕光圈
            var teslaGo = new GameObject("TeslaStormRing");
            teslaGo.transform.SetParent(_arenaRoot.transform, false);
            _teslaAuraSr = teslaGo.AddComponent<SpriteRenderer>();
            _teslaAuraSr.sprite = _ringCircleSprite;
            _teslaAuraSr.color = new Color(0.22f, 0.92f, 1f, 0.55f);
            _teslaAuraSr.sortingOrder = -8800;
            _teslaAuraTr = teslaGo.transform;
            _teslaAuraTr.gameObject.SetActive(false);

            var goldGo = new GameObject("GoldDozerAura");
            goldGo.transform.SetParent(_truckRoot, false);
            goldGo.transform.localPosition = new Vector3(-0.45f, -0.15f, 0f);
            goldGo.transform.localScale = new Vector3(2.2f, 1.5f, 1f);
            var goldSr = goldGo.AddComponent<SpriteRenderer>();
            goldSr.sprite = _ringCircleSprite;
            goldSr.color = new Color(1f, 0.85f, 0.18f, 0.65f);
            goldSr.sortingOrder = -8700;
            _goldDozerAuraTr = goldGo.transform;
            _goldDozerAuraTr.gameObject.SetActive(false);

            // 7层车斗堆高货架
            Sprite cargoSp = ForestArt.Get("cargo_stack_unit", () => ForestArt.Get("loot_pile", ForestPlaceholderArt.LogPile));
            _cargoLayers.Clear();
            for (int k = 0; k < 7; k++)
            {
                var cgo = new GameObject("CargoStack_" + k);
                cgo.transform.SetParent(_truckRoot, false);
                cgo.transform.localScale = new Vector3(0.72f - k * 0.02f, 0.72f - k * 0.02f, 1f);
                var csr = cgo.AddComponent<SpriteRenderer>();
                csr.sprite = cargoSp;
                cgo.SetActive(false);
                _cargoLayers.Add(cgo.transform);
            }

            // 副驾协战英雄（1名随车骨骼小人坐镇车斗防滚架！）
            _coDriverPuppet = null;
            HeroSpec coHero = _sim.GetActiveCoDriverHero();
            if (coHero != null)
            {
                _coDriverPuppet = new ForestHeroPuppet(_arenaRoot.transform, PuppetRegistry.GetProfile(coHero.characterId), "TruckCoDriver_" + coHero.id);
                _coDriverPuppet.SetSkinTier(coHero.skinTier);
                _coDriverPuppet.Root.localScale = new Vector3(0.56f, 0.56f, 1f);
                _coDriverPuppet.SetMode(HeroAnimMode.Idle);
            }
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

        void SpawnExtractionGate(Vector2 pos)
        {
            var go = new GameObject("ExtractionGate");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(1.22f, 1.22f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("city_extract_gate", () => ForestArt.Get("road_gate", ForestPlaceholderArt.Tent));
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);
            _spawnedStatic.Add(go);

            var padGo = new GameObject("ExtractZoneRing");
            padGo.transform.SetParent(go.transform, false);
            padGo.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            padGo.transform.localScale = new Vector3(2.5f, 1.45f, 1f);
            var padSr = padGo.AddComponent<SpriteRenderer>();
            padSr.sprite = _ringCircleSprite;
            padSr.color = new Color(0.18f, 1f, 0.48f, 0.65f);
            padSr.sortingOrder = -9200;

            _extractGatePositions.Add(pos);
            _extractGateTransforms.Add(padGo.transform);
        }

        void SpawnScavengePoi(int idx, int tier, string title, string bldgKey, Vector2 bldgPos, float zoneRadius, float dur, int stages,
            SurvRes mainR, int mainA, SurvRes subR, int subA, int bpAmt, int chipAmt)
        {
            var root = new GameObject("POI_" + idx + "_" + title);
            root.transform.SetParent(_arenaRoot.transform, false);
            root.transform.localPosition = bldgPos;
            _spawnedStatic.Add(root);

            var bGo = new GameObject("Building");
            bGo.transform.SetParent(root.transform, false);
            float bScale = tier == 2 ? 1.15f : (tier == 1 ? 1.18f : 0.96f);
            bGo.transform.localScale = new Vector3(bScale, bScale, 1f);
            var bSr = bGo.AddComponent<SpriteRenderer>();
            bSr.sprite = ForestArt.Get(bldgKey, () => ForestArt.Get("city_market", ForestPlaceholderArt.Tent));
            bSr.sortingOrder = Mathf.RoundToInt(-bldgPos.y * 100f);
            _solidBlockers.Add(bldgPos);

            // 店铺门前黄色/橙红装卸搜刮圈（偏南侧门前 1.65 单位，方便战车自由驶入转圈！）
            Vector2 ringWorldPos = bldgPos + new Vector2(0f, -1.68f);
            var ringGo = new GameObject("ScavengeZoneRing");
            ringGo.transform.SetParent(_arenaRoot.transform, false);
            ringGo.transform.localPosition = ringWorldPos;
            ringGo.transform.localScale = new Vector3(zoneRadius * 1.55f, zoneRadius * 0.96f, 1f);
            var ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = _ringCircleSprite;
            ringSr.color = tier == 2
                ? new Color(1f, 0.34f, 0.24f, 0.72f)
                : (tier == 1 ? new Color(1f, 0.80f, 0.18f, 0.68f) : new Color(0.45f, 0.95f, 0.42f, 0.62f));
            ringSr.sortingOrder = -9300;
            _spawnedStatic.Add(ringGo);

            _pois.Add(new ScavengePoi
            {
                index = idx,
                tier = tier,
                title = title,
                pos = ringWorldPos,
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
                ringSr = ringSr,
            });
        }

        void SpawnDestructibleBarricade(Vector2 pos, int reqTier)
        {
            var go = new GameObject("CityBarricade_T" + reqTier);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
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
            go.transform.localScale = new Vector3(isToxic ? 1.55f : 1.32f, isToxic ? 1.35f : 1.15f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(isToxic ? "city_hazard_toxic" : "city_hazard_oil", ForestPlaceholderArt.FogBlob);
            sr.color = isToxic ? new Color(1f, 1f, 1f, 0.86f) : new Color(1f, 1f, 1f, 0.90f);
            sr.sortingOrder = -9600;
            _spawnedStatic.Add(go);
            _hazards.Add(new GroundHazard
            {
                tr = go.transform,
                pos = pos,
                radius = isToxic ? 1.95f : 1.55f,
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
            _spawnedStatic.Add(go);
            if (addBlocker) _solidBlockers.Add(pos);
        }

        Vector2 PickOpenStreetSpot(bool avoidSouthSpawn)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float x = ((float)_rng.NextDouble() * 2f - 1f) * (HalfBound - 2.2f);
                float y = ((float)_rng.NextDouble() * 2f - 1f) * (HalfBound - 2.6f);
                Vector2 cand = new Vector2(x, y);
                if (avoidSouthSpawn && Vector2.Distance(cand, new Vector2(0f, -11.4f)) < 3.6f) continue;
                bool ok = true;
                for (int b = 0; b < _solidBlockers.Count; b++)
                    if (Vector2.Distance(cand, _solidBlockers[b]) < 1.85f) { ok = false; break; }
                if (ok) return cand;
            }
            return new Vector2(((float)_rng.NextDouble() - 0.5f) * 10f, ((float)_rng.NextDouble() - 0.5f) * 8f);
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
            CitySkillOrbKind kind = (CitySkillOrbKind)_rng.Next(0, 8);
            SpawnSkillOrbOfKind(kind, pos);
        }

        public void SpawnSkillOrbOfKind(CitySkillOrbKind kind, Vector2 pos)
        {
            var go = new GameObject("SkillOrb_" + kind);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.76f, 0.76f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(ForestSurvivalSim.GetSkillOrbSpriteKey(kind), () => ForestArt.Get("ico_nitro", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f) + 8;

            var haloGo = new GameObject("OrbHalo");
            haloGo.transform.SetParent(go.transform, false);
            haloGo.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            haloGo.transform.localScale = new Vector3(1.15f, 0.85f, 1f);
            var haloSr = haloGo.AddComponent<SpriteRenderer>();
            haloSr.sprite = _whiteDiscSprite;
            haloSr.color = new Color(0.45f, 0.96f, 1f, 0.55f);
            haloSr.sortingOrder = -9100;

            _orbs.Add(new SkillOrbPickup
            {
                kind = kind,
                tr = go.transform,
                sr = sr,
                haloTr = haloGo.transform,
                pos = pos,
                life = 26f,
                phase = (float)_rng.NextDouble() * 6.28f,
            });
        }

        StreetZombie SpawnStreetZombie(Vector2 pos, int idx, bool isBoss)
        {
            int tier = CurrentSite != null ? CurrentSite.zoneIndex : 0;
            bool runner = !isBoss && (idx % 4 == 1);
            bool armored = !isBoss && !runner && tier >= 2 && (idx % 5 == 2);
            bool boomer = !isBoss && !runner && !armored && tier >= 1 && (idx % 7 == 3);

            string stripKey = isBoss ? "anim_zom_boss"
                            : (runner ? "anim_zom_runner"
                            : (armored ? "anim_zom_armored" : "anim_zom_shambler"));
            string fallbackKey = isBoss ? "zombie_boss_brute" : (runner ? "zombie_runner" : (idx % 2 == 0 ? "zombie_0" : "zombie_1"));
            float ppu = isBoss ? 384f : 256f;
            float fps = isBoss ? 5.8f : (runner ? 9.5f : 6.5f);

            var go = new GameObject(isBoss ? "CityBossBrute" : ("CityZombie_" + idx));
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            float sc = isBoss ? 1.32f : (armored ? 1.06f : (runner ? 0.92f : 0.96f));
            go.transform.localScale = new Vector3(sc, sc, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            Sprite fbSp = ForestArt.Get(fallbackKey, () => ForestArt.Get("zombie_0", () => ForestPlaceholderArt.Survivor(8)));
            var flip = new ForestSpriteFlipbook(stripKey, 4, FlipbookPlayMode.SplitMoveAttack, fps, fbSp, ppu, 0.08f, idx * 0.7f);
            sr.sprite = flip.CurrentSprite;
            if (boomer) sr.color = new Color(1f, 0.76f, 0.58f, 1f);
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);

            float hp = isBoss ? (420f + tier * 240f)
                     : (armored ? (115f + tier * 38f)
                     : (runner ? (46f + tier * 18f) : (64f + tier * 24f)));
            float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
            float spd = isBoss ? 0.65f : (runner ? 1.35f : (armored ? 0.58f : 0.75f));

            var z = new StreetZombie
            {
                tr = go.transform,
                sr = sr,
                flipbook = flip,
                isBoss = isBoss,
                isRunner = runner,
                isArmored = armored,
                isBoomer = boomer,
                hp = hp,
                maxHp = hp,
                vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd,
                phase = idx * 0.9f,
            };
            _zombies.Add(z);
            return z;
        }

        // =====================================================================
        // 核心帧推进：驾驶手感、搜打撤读条、宫爆技能球、车载全武器与撤离判定
        // =====================================================================
        public void Tick(float dt)
        {
            if (!IsRunning || IsSettling) return;
            RunElapsedSec += dt;

            if (NitroCooldown > 0f) NitroCooldown = Mathf.Max(0f, NitroCooldown - dt);
            if (NitroActiveTimer > 0f) NitroActiveTimer = Mathf.Max(0f, NitroActiveTimer - dt);
            if (LeaderSkillCooldown > 0f) LeaderSkillCooldown = Mathf.Max(0f, LeaderSkillCooldown - dt);
            if (SalvoOverdriveTimer > 0f) SalvoOverdriveTimer = Mathf.Max(0f, SalvoOverdriveTimer - dt);
            if (ShieldImmuneTimer > 0f) ShieldImmuneTimer = Mathf.Max(0f, ShieldImmuneTimer - dt);

            if (OrbComboTimer > 0f)
            {
                OrbComboTimer -= dt;
                if (OrbComboTimer <= 0f) OrbComboCount = 0;
            }

            // 1. 计算驾驶方向（手动虚拟摇杆 / 自动巡航搜打撤 AI）
            Vector2 desiredDir = _joyInput;
            if (AutoPilot && desiredDir.sqrMagnitude < 0.02f)
                desiredDir = ComputeAutoPilotDirection();

            bool nitroOn = NitroActiveTimer > 0f || _goldDozerTimer > 0f;
            float speedMul = nitroOn ? 1.62f : (SalvoOverdriveTimer > 0f ? 1.28f : 1.0f);

            // 检查地面机油湿滑与尸毒雾环境
            InOilSlickNow = false;
            InToxicHazardNow = false;
            for (int i = 0; i < _hazards.Count; i++)
            {
                GroundHazard hz = _hazards[i];
                if (Vector2.Distance(_truckPos, hz.pos) <= hz.radius)
                {
                    if (hz.isToxic) InToxicHazardNow = true;
                    else if (!_sim.TruckOilSlipImmune) InOilSlickNow = true;
                }
            }
            if (InOilSlickNow && !nitroOn) speedMul *= 0.62f;

            if (InToxicHazardNow)
            {
                _toxicDamageTick -= dt;
                if (_toxicDamageTick <= 0f)
                {
                    _toxicDamageTick = 0.85f;
                    int resist = _sim.LeaderHazardResistPct;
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

            float maxSpeed = _sim.TruckMaxMoveSpeed * speedMul;
            float accelLerp = InOilSlickNow ? 2.4f : (nitroOn ? 11.5f : 8.2f);
            Vector2 prevVel = _truckVel;
            _truckVel = Vector2.Lerp(_truckVel, desiredDir * maxSpeed, dt * accelLerp);
            if (_truckVel.sqrMagnitude > 0.08f)
                _truckFacing = _truckVel.normalized;

            _truckPos += _truckVel * dt;
            _truckPos.x = Mathf.Clamp(_truckPos.x, -HalfBound, HalfBound);
            _truckPos.y = Mathf.Clamp(_truckPos.y, -HalfBound, HalfBound);

            // 建筑硬碰撞弹开
            for (int i = 0; i < _solidBlockers.Count; i++)
            {
                Vector2 delta = _truckPos - _solidBlockers[i];
                float d = delta.magnitude;
                if (d < 1.50f && d > 0.001f)
                {
                    _truckPos = _solidBlockers[i] + delta / d * 1.50f;
                    if (!nitroOn) _truckVel *= 0.65f;
                }
            }

            // 可破拆路障碰撞检测（检验前置撞铲等级！）
            TickBarricadeCollisions(nitroOn);

            float lateralAccel = (_truckVel.x - prevVel.x) / Mathf.Max(0.001f, dt);
            _swayVel = Mathf.Lerp(_swayVel, Mathf.Clamp(-lateralAccel * 0.025f, -0.18f, 0.18f), dt * 8f);

            // 2. 推进【搜打撤】据点读条与【撤离高速口】判定
            TickScavengePois(dt);
            if (IsSettling) return;
            TickExtractionGates(dt);
            if (IsSettling) return;

            // 3. 推进车载改装武器、副驾驶、宫爆技能球效果与持续刷怪
            SyncTruckVisual(dt);
            TickMountedWeaponsAndCoDriver(dt);
            TickSkillOrbsAndActiveEffects(dt);
            TickCityProjectiles(dt);
            TickLooseCratesAndBarrels(dt, nitroOn);
            if (IsSettling) return;
            TickZombies(dt, nitroOn);
            if (IsSettling) return;
            TickAmbientSpawns(dt);
            TickPuffs(dt);

            // 镜头丝滑跟随 + 撞击震屏
            Vector3 shake = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                shake = (Vector3)(Random.insideUnitCircle * 0.15f);
            }
            Vector3 targetCam = new Vector3(_truckPos.x, _truckPos.y + 0.42f, -20f) + shake;
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, targetCam, dt * 8.8f);
        }

        Vector2 ComputeAutoPilotDirection()
        {
            // 若残血(<26%)或车斗满(>92%)或据点全清 -> 自动冲向最近绿色撤离高速口！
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

            // 若身边 4.2m 内有宫爆技能球，顺路吃球清场！
            for (int i = 0; i < _orbs.Count; i++)
            {
                if (Vector2.Distance(_truckPos, _orbs[i].pos) < 4.2f)
                    return (_orbs[i].pos - _truckPos).normalized;
            }

            // 寻找最近未完成的物资搜刮点驻圈读条
            ScavengePoi bestPoi = null;
            float bestScore = 999f;
            for (int i = 0; i < _pois.Count; i++)
            {
                ScavengePoi p = _pois[i];
                if (p.completed) continue;
                float d = Vector2.Distance(_truckPos, p.pos) + p.tier * 2.2f;
                if (d < bestScore) { bestScore = d; bestPoi = p; }
            }
            if (bestPoi != null)
            {
                Vector2 toP = bestPoi.pos - _truckPos;
                if (toP.magnitude > bestPoi.radius * 0.55f)
                    return toP.normalized;
                // 在圈内微幅绕圈巡航碾压扑来的丧尸！
                float t = Time.time * 2.1f;
                return new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 0.65f;
            }
            return Vector2.zero;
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
                        SpawnExplosionBurst(b.pos, new Color(0.95f, 0.76f, 0.35f, 1f), 0.72f);
                        RecordGain(SurvRes.Scrap, 3 + b.reqRamTier);
                        OnCityToast?.Invoke($"前置破障铲撞碎 {b.reqRamTier} 阶路障！废铁+{3 + b.reqRamTier}");
                        _shakeTimer = 0.18f;
                        KillGo(b.tr.gameObject);
                        _barricades.RemoveAt(i);
                    }
                    else
                    {
                        _truckPos = b.pos + (d > 0.001f ? delta / d : Vector2.down) * 1.35f;
                        _truckVel *= -0.35f;
                        OnCityToast?.Invoke($"需【前置破障铲 Lv.{b.reqRamTier}】或开启【氮气/温压雷】破开此路障！");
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
                    KillGo(_barricades[i].tr.gameObject);
                    _barricades.RemoveAt(i);
                }
            }
        }

        void TickScavengePois(float dt)
        {
            ActivePoi = null;
            HeroSpec co = _sim.GetActiveCoDriverHero();
            float graceMax = (co != null && co.faction == HeroFaction.ForestPact) ? 4.5f : 2.5f;
            float scavengeRate = _sim.TruckScavengeSpeedMultiplier * RunMods.scavengeSpeedMul;

            for (int i = 0; i < _pois.Count; i++)
            {
                ScavengePoi p = _pois[i];
                if (p.completed) continue;

                float dist = Vector2.Distance(_truckPos, p.pos);
                p.truckInside = dist <= p.radius;

                if (p.truckInside)
                {
                    ActivePoi = p;
                    p.outOfZoneGraceTimer = graceMax;
                    p.progress01 = Mathf.Min(1f, p.progress01 + (dt / Mathf.Max(1.5f, p.duration)) * scavengeRate);

                    // 脉冲高亮圆环
                    float pulse = 1f + Mathf.Sin(Time.time * 9f) * 0.05f;
                    p.ringSr.transform.localScale = new Vector3(p.radius * 1.55f * pulse, p.radius * 0.96f * pulse, 1f);

                    // 读条噪音吸引周边丧尸扑圈 & 动态刷一波扑圈尸潮！
                    p.waveSpawnAccum += dt * (p.tier == 2 ? 1.55f : (p.tier == 1 ? 1.0f : 0.55f));
                    if (p.waveSpawnAccum >= 2.2f && _zombies.Count < 48)
                    {
                        p.waveSpawnAccum = 0f;
                        int cnt = p.tier == 2 ? 3 : (p.tier == 1 ? 2 : 1);
                        for (int k = 0; k < cnt; k++)
                        {
                            float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            Vector2 spPos = p.pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (p.radius + 3.8f);
                            spPos.x = Mathf.Clamp(spPos.x, -HalfBound + 0.8f, HalfBound - 0.8f);
                            spPos.y = Mathf.Clamp(spPos.y, -HalfBound + 0.8f, HalfBound - 0.8f);
                            StreetZombie nz = SpawnStreetZombie(spPos, 200 + _rng.Next(0, 500), isBoss: false);
                            nz.vel = (p.pos - spPos).normalized * (nz.isRunner ? 1.65f : 1.05f);
                        }
                        // 在圈外不远处顺势刷新宫爆技能球，鼓励“出圈吃球清场 -> 回圈拿完尾箱”！
                        if (_orbs.Count < 6 && _rng.NextDouble() < 0.48)
                        {
                            float oAng = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            Vector2 oPos = p.pos + new Vector2(Mathf.Cos(oAng), Mathf.Sin(oAng)) * (p.radius + 1.85f);
                            oPos.x = Mathf.Clamp(oPos.x, -HalfBound + 1f, HalfBound - 1f);
                            oPos.y = Mathf.Clamp(oPos.y, -HalfBound + 1f, HalfBound - 1f);
                            SpawnRandomSkillOrb(oPos);
                        }
                    }

                    // 检查分段锁进度奖励 (33% / 66% / 100%)
                    int targetStage = Mathf.FloorToInt(p.progress01 * p.stages + 0.0001f);
                    while (p.grantedStages < targetStage && p.grantedStages < p.stages)
                    {
                        p.grantedStages++;
                        p.lockedProgress01 = p.grantedStages / (float)p.stages;
                        GrantPoiStageReward(p, p.grantedStages == p.stages);
                        if (IsSettling) return;
                    }

                    if (p.progress01 >= 0.999f)
                    {
                        p.completed = true;
                        p.ringSr.color = new Color(0.35f, 0.40f, 0.45f, 0.25f);
                        ClearedPoiCount++;
                        HeatLevel = Mathf.Clamp(1 + ClearedPoiCount * 4 / Mathf.Max(1, _pois.Count), 1, 5);
                    }
                }
                else if (p.progress01 > p.lockedProgress01)
                {
                    if (p.outOfZoneGraceTimer > 0f)
                        p.outOfZoneGraceTimer -= dt;
                    else
                        p.progress01 = Mathf.Max(p.lockedProgress01, p.progress01 - dt * 0.08f);
                }
            }
        }

        void GrantPoiStageReward(ScavengePoi p, bool isFinalStage)
        {
            int div = Mathf.Max(1, p.stages);
            int mAmt = Mathf.Max(1, p.mainAmt / div);
            int sAmt = p.subAmt > 0 ? Mathf.Max(1, p.subAmt / div) : 0;

            bool doubleCrit = isFinalStage && (_rng.NextDouble() < _sim.VaultBonusDropChance);
            int mult = doubleCrit ? 2 : 1;

            RecordGain(p.mainRes, mAmt * mult);
            if (sAmt > 0) RecordGain(p.subRes, sAmt * mult);
            CurrentCargo = Mathf.Min(MaxCargo, CurrentCargo + (isFinalStage ? 10 : 6));

            if (isFinalStage)
            {
                if (p.blueprintAmt > 0) RecordGain(SurvRes.Blueprint, p.blueprintAmt * mult);
                if (p.chipAmt > 0) RecordGain(SurvRes.MutantChip, p.chipAmt * mult);
                if (p.tier == 2 && CurrentSite != null && CurrentSite.bonusCount > 0)
                    RecordGain(CurrentSite.bonusRes, Mathf.Max(1, CurrentSite.bonusCount / 2));

                string critTag = doubleCrit ? " ★暴击双倍大奖！" : "";
                OnCityToast?.Invoke($"搜空【{p.title}】尾箱！{critTag}（可继续搜刮或驶向南北绿色撤离口）");
            }
        }

        void TickExtractionGates(float dt)
        {
            IsInExtractGate = false;
            for (int i = 0; i < _extractGatePositions.Count; i++)
            {
                float pulse = 2.45f + Mathf.Sin(Time.time * 4.5f + i) * 0.12f;
                if (i < _extractGateTransforms.Count && _extractGateTransforms[i] != null)
                    _extractGateTransforms[i].localScale = new Vector3(pulse, 1.45f, 1f);

                if (Vector2.Distance(_truckPos, _extractGatePositions[i]) < 2.25f)
                {
                    IsInExtractGate = true;
                }
            }

            // 至少已有物资装车或搜过 1 个点后，驶入绿色撤离闸口 1.2s 即完美通关撤离！
            if (IsInExtractGate && (SessionGains.Count > 0 || ClearedPoiCount > 0) && RunElapsedSec > 3.0f)
            {
                ExtractGateProgress01 = Mathf.Clamp01(ExtractGateProgress01 + dt / 1.15f);
                if (ExtractGateProgress01 >= 1f)
                {
                    CompleteSuccessfulExtraction("冲出绿色高速撤离闸口！100% 战利品与蓝图芯片安全入库！");
                }
            }
            else
            {
                ExtractGateProgress01 = Mathf.Max(0f, ExtractGateProgress01 - dt * 1.5f);
            }
        }

        // =====================================================================
        // 车载常驻改装武器 + 副驾驶阵营被动 + 8种《宫爆》战术技能球
        // =====================================================================
        void TickMountedWeaponsAndCoDriver(float dt)
        {
            float haste = _sim.MountedWeaponFireRateMultiplier * RunMods.turretFireRateMul * (SalvoOverdriveTimer > 0f ? 2.0f : 1.0f);
            float dmgMul = _sim.MountedWeaponDamageMultiplier * RunMods.turretDamageMul;

            // 1. 车顶主炮塔旋转索敌与开火
            _turretFireCd -= dt * haste;
            if (_turretFireCd <= 0f)
            {
                StreetZombie target = FindBestTargetZombie(6.2f);
                Transform hitBarrel = FindStrategicBarrel(5.2f);
                if (hitBarrel != null || target != null)
                {
                    int tLv = Mathf.Max(1, _sim.TruckTurretLvs[(int)_sim.EquippedTurret]);
                    Vector3 from = _truckPos + new Vector2(0f, 0.62f);
                    Vector3 to = hitBarrel != null ? hitBarrel.localPosition : target.tr.localPosition + new Vector3(0f, 0.28f, 0f);
                    if (_turretTr != null)
                    {
                        Vector2 aim = (Vector2)(to - from);
                        if (_turretSr != null) _turretSr.flipX = aim.x > 0f;
                    }

                    bool isCrit = _rng.NextDouble() < _sim.LeaderCritChance;
                    float critMul = isCrit ? 1.75f : 1f;

                    switch (_sim.EquippedTurret)
                    {
                        case TruckTurretType.TwinMg:
                        {
                            _turretFireCd = 0.24f;
                            float dmg = (22f + tLv * 9f) * dmgMul * critMul;
                            int shots = 1 + RunMods.bonusTurretProjectiles;
                            for (int s = 0; s < shots; s++)
                                SpawnCityProjectile("proj_arrow", from + new Vector3(s * 0.12f, 0f, 0f), to, target, hitBarrel, dmg, 0f, false, isCrit);
                            break;
                        }
                        case TruckTurretType.RotaryGrenade:
                        {
                            _turretFireCd = 0.72f;
                            float dmg = (58f + tLv * 22f) * dmgMul * critMul;
                            SpawnCityProjectile("city_barrel_boom", from, to, target, hitBarrel, dmg, 2.2f, true, isCrit);
                            break;
                        }
                        default: // TeslaCoil
                        {
                            _turretFireCd = 0.56f;
                            float dmg = (36f + tLv * 15f) * dmgMul * critMul;
                            ChainTeslaArc(from, 3 + tLv / 2, dmg, isCrit);
                            break;
                        }
                    }
                }
                else
                {
                    _turretFireCd = 0.15f;
                }
            }

            // 2. 左右侧翼挂载武器（旋转圆锯盘 / 烈焰喷射器）
            if (_sim.EquippedSideWeapon != TruckSideWeaponType.None)
            {
                int sLv = Mathf.Max(1, _sim.TruckSideWeaponLvs[(int)_sim.EquippedSideWeapon]);
                if (_sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw)
                {
                    if (_leftSideModTr != null) _leftSideModTr.Rotate(0f, 0f, 720f * dt);
                    if (_rightSideModTr != null) _rightSideModTr.Rotate(0f, 0f, -720f * dt);
                }
                _sideWeaponTickCd -= dt * haste;
                if (_sideWeaponTickCd <= 0f)
                {
                    _sideWeaponTickCd = _sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw ? 0.28f : 0.32f;
                    float radius = _sim.EquippedSideWeapon == TruckSideWeaponType.Buzzsaw ? 1.85f : 2.35f;
                    float sDmg = (18f + sLv * 8f) * dmgMul * RunMods.sideWeaponDamageMul;
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        StreetZombie z = _zombies[i];
                        if (z.launched) continue;
                        if (Vector2.Distance(_truckPos, z.tr.localPosition) <= radius)
                        {
                            Vector2 push = ((Vector2)z.tr.localPosition - _truckPos).normalized;
                            DamageCityZombie(z, sDmg, push, isCrit: false);
                        }
                    }
                    if (_sim.EquippedSideWeapon == TruckSideWeaponType.Flamethrower && _zombies.Count > 0)
                    {
                        SpawnExhaustPuff(_truckPos + new Vector2(-0.85f, 0.1f), 0.36f, new Color(1f, 0.48f, 0.12f, 0.85f));
                        SpawnExhaustPuff(_truckPos + new Vector2(0.85f, 0.1f), 0.36f, new Color(1f, 0.48f, 0.12f, 0.85f));
                    }
                }
            }

            // 3. 车尾感应阔剑地雷自动布设
            if (_sim.EquippedRearGadget == TruckRearGadgetType.ProximityMine && _sim.TruckRearMineLv > 0)
            {
                _rearMineDropCd -= dt;
                if (_rearMineDropCd <= 0f && _mines.Count < 6)
                {
                    _rearMineDropCd = Mathf.Max(1.6f, 2.8f - _sim.TruckRearMineLv * 0.2f);
                    SpawnProximityMine(_truckPos - _truckFacing.normalized * 0.85f, (95f + _sim.TruckRearMineLv * 35f) * dmgMul);
                }
            }

            // 4. 副驾驶英雄随车副炮 + 铁卫团圈内震退脉冲
            HeroSpec co = _sim.GetActiveCoDriverHero();
            if (co != null && _coDriverPuppet != null)
            {
                _coDriverPuppet.Tick(dt);
                _coDriverFireCd -= dt;
                if (_coDriverFireCd <= 0f)
                {
                    StreetZombie tz = FindBestTargetZombie(5.6f);
                    if (tz != null)
                    {
                        _coDriverFireCd = 0.55f;
                        Vector3 from = _coDriverPuppet.Root.localPosition + new Vector3(0f, 0.30f, 0f);
                        Vector3 to = tz.tr.localPosition + new Vector3(0f, 0.28f, 0f);
                        _coDriverPuppet.SetFacing(to.x >= from.x);
                        _coDriverPuppet.SetMode(HeroAnimMode.Chop);
                        float coDmg = ForestSurvivalSim.GetHeroCoDriverSubGunDps(co) * 0.58f;
                        SpawnCityProjectile(co.projKey, from, to, tz, null, coDmg, 0f, false, false);
                    }
                    else
                    {
                        _coDriverFireCd = 0.20f;
                    }
                }

                // 铁卫团专属副驾机制：驻圈读条期间每 3.8s 释放铁壁震荡波推开扑车尸潮！
                if (co.faction == HeroFaction.IronGuard && ActivePoi != null)
                {
                    _coDriverPulseCd -= dt;
                    if (_coDriverPulseCd <= 0f)
                    {
                        _coDriverPulseCd = 3.8f;
                        SpawnExplosionBurst(_truckPos, new Color(0.45f, 0.78f, 1f, 0.85f), 0.78f);
                        PushBackZombiesAround(_truckPos, 2.7f, 2.2f, ForestSurvivalSim.GetHeroCoDriverSubGunDps(co) * 0.45f);
                    }
                }
            }
        }

        void ChainTeslaArc(Vector3 origin, int maxTargets, float dmg, bool isCrit)
        {
            int hit = 0;
            for (int i = 0; i < _zombies.Count && hit < maxTargets; i++)
            {
                StreetZombie z = _zombies[i];
                if (z.launched) continue;
                if (Vector2.Distance(origin, z.tr.localPosition) <= 5.4f)
                {
                    SpawnExhaustPuff(z.tr.localPosition + new Vector3(0f, 0.3f, 0f), 0.42f, new Color(0.25f, 0.95f, 1f, 1f));
                    z.frozenTimer = Mathf.Max(z.frozenTimer, 0.35f);
                    DamageCityZombie(z, dmg, ((Vector2)(z.tr.localPosition - origin)).normalized, isCrit);
                    hit++;
                }
            }
        }

        void TickSkillOrbsAndActiveEffects(float dt)
        {
            float pickRadius = _sim.TruckMagnetRadius * 0.95f + RunMods.magnetRadiusBonus;

            // 1. 场上《宫爆》技能球呼吸动画与拾取爆发
            for (int i = _orbs.Count - 1; i >= 0; i--)
            {
                SkillOrbPickup o = _orbs[i];
                o.life -= dt;
                o.phase += dt * 4.5f;
                if (o.life <= 0f || o.tr == null)
                {
                    if (o.tr != null) KillGo(o.tr.gameObject);
                    _orbs.RemoveAt(i);
                    continue;
                }

                float bob = Mathf.Sin(o.phase) * 0.10f;
                o.tr.localPosition = new Vector3(o.pos.x, o.pos.y + 0.16f + bob, 0f);
                float hScale = 1.42f + Mathf.Sin(o.phase * 1.6f) * 0.14f;
                if (o.haloTr != null) o.haloTr.localScale = new Vector3(hScale, hScale * 0.65f, 1f);

                if (Vector2.Distance(_truckPos, o.pos) <= pickRadius)
                {
                    TriggerSkillOrbEffect(o.kind);
                    KillGo(o.tr.gameObject);
                    _orbs.RemoveAt(i);
                }
            }

            // 2. 高压磁暴电网持续电击
            if (_teslaStormTimer > 0f)
            {
                _teslaStormTimer -= dt;
                if (_teslaAuraTr != null)
                {
                    _teslaAuraTr.gameObject.SetActive(_teslaStormTimer > 0f);
                    _teslaAuraTr.localPosition = _truckPos;
                    float rad = 3.2f * (1f + Mathf.Min(2, OrbComboCount - 1) * 0.22f);
                    _teslaAuraTr.localScale = new Vector3(rad * 1.4f, rad * 1.0f, 1f);
                    _teslaAuraTr.Rotate(0f, 0f, 140f * dt);
                }
                _teslaZapTick -= dt;
                if (_teslaZapTick <= 0f)
                {
                    _teslaZapTick = 0.28f;
                    float zDmg = 46f * _sim.SkillOrbPowerMultiplier * RunMods.orbDamageMul * (1f + Mathf.Max(0, OrbComboCount - 1) * 0.28f);
                    DamageZombiesInRadius(_truckPos, 3.3f, zDmg, isCrit: OrbComboCount >= 2);
                }
            }
            else if (_teslaAuraTr != null && _teslaAuraTr.gameObject.activeSelf)
            {
                _teslaAuraTr.gameObject.SetActive(false);
            }

            // 3. 地狱火漂移火墙尾迹
            if (_hellfireTrailTimer > 0f)
            {
                _hellfireTrailTimer -= dt;
                _hellfireDropTick -= dt;
                if (_hellfireDropTick <= 0f)
                {
                    _hellfireDropTick = 0.16f;
                    float fDmg = 34f * _sim.SkillOrbPowerMultiplier * RunMods.orbDamageMul;
                    SpawnFirePuddleAt(_truckPos - _truckFacing.normalized * 0.55f, 4.2f, fDmg);
                }
            }

            // 4. 黄金无敌推土铲
            if (_goldDozerTimer > 0f)
            {
                _goldDozerTimer -= dt;
                if (_goldDozerAuraTr != null) _goldDozerAuraTr.gameObject.SetActive(_goldDozerTimer > 0f);
                if (_frontRamTr != null)
                {
                    _frontRamTr.gameObject.SetActive(true);
                    _frontRamTr.localScale = _goldDozerTimer > 0f ? new Vector3(0.95f, 0.95f, 1f) : new Vector3(0.68f, 0.68f, 1f);
                }
            }
            else
            {
                if (_goldDozerAuraTr != null && _goldDozerAuraTr.gameObject.activeSelf) _goldDozerAuraTr.gameObject.SetActive(false);
                if (_frontRamTr != null)
                    _frontRamTr.gameObject.SetActive(_sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam] >= 3);
            }

            // 5. 弹射暴走飞锯盘运动与切割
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
                if (Mathf.Abs(s.pos.x - _truckPos.x) > 7.8f || Mathf.Abs(s.pos.x) > HalfBound - 0.4f) s.vel.x = -s.vel.x;
                if (Mathf.Abs(s.pos.y - _truckPos.y) > 6.2f || Mathf.Abs(s.pos.y) > HalfBound - 0.4f) s.vel.y = -s.vel.y;
                s.tr.localPosition = s.pos;
                s.tr.Rotate(0f, 0f, 960f * dt);
                s.hitCd -= dt;
                if (s.hitCd <= 0f)
                {
                    s.hitCd = 0.14f;
                    DamageZombiesInRadius(s.pos, 1.15f, s.dmg, isCrit: true);
                }
            }

            // 6. 火焰地毯持续灼烧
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
                fp.sr.color = new Color(1f, 0.46f, 0.14f, Mathf.Clamp01(fp.life * 0.55f));
                fp.tickCd -= dt;
                if (fp.tickCd <= 0f)
                {
                    fp.tickCd = 0.30f;
                    DamageZombiesInRadius(fp.pos, 1.35f, fp.dmg, isCrit: false);
                }
            }

            // 7. 感应地雷踩踏引爆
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
                if (m.armTimer <= 0f)
                {
                    bool triggered = false;
                    for (int z = 0; z < _zombies.Count; z++)
                    {
                        if (!_zombies[z].launched && Vector2.Distance(m.pos, _zombies[z].tr.localPosition) < 1.15f)
                        { triggered = true; break; }
                    }
                    if (triggered)
                    {
                        SpawnExplosionBurst(m.pos, new Color(1f, 0.38f, 0.16f, 1f), 0.85f);
                        DamageZombiesInRadius(m.pos, 2.45f, m.dmg, isCrit: true);
                        _shakeTimer = Mathf.Max(_shakeTimer, 0.15f);
                        KillGo(m.tr.gameObject);
                        _mines.RemoveAt(i);
                    }
                }
            }

            // 8. 引力黑洞聚怪与终结内爆
            for (int i = _vortices.Count - 1; i >= 0; i--)
            {
                GravitySingularity v = _vortices[i];
                v.life -= dt;
                if (v.tr != null) v.tr.Rotate(0f, 0f, -380f * dt);
                for (int z = 0; z < _zombies.Count; z++)
                {
                    StreetZombie sz = _zombies[z];
                    if (sz.launched) continue;
                    float d = Vector2.Distance(v.pos, sz.tr.localPosition);
                    if (d < v.pullRadius && d > 0.25f)
                    {
                        Vector2 pull = (v.pos - (Vector2)sz.tr.localPosition).normalized * (sz.isBoss ? 1.8f : 4.6f) * dt;
                        sz.tr.localPosition += (Vector3)pull;
                    }
                }
                if (v.life <= 0f)
                {
                    SpawnExplosionBurst(v.pos, new Color(0.72f, 0.28f, 1f, 1f), 1.15f);
                    DamageZombiesInRadius(v.pos, v.pullRadius * 0.85f, v.explodeDmg, isCrit: true);
                    _shakeTimer = 0.24f;
                    if (v.tr != null) KillGo(v.tr.gameObject);
                    _vortices.RemoveAt(i);
                }
            }

            // 更新顶栏球技状态提示
            if (_goldDozerTimer > 0.05f) ActiveOrbBannerText = $"★ 黄金推土铲霸体 ({_goldDozerTimer:0.0}s)";
            else if (_teslaStormTimer > 0.05f) ActiveOrbBannerText = $"⚡ 高压磁暴电网 ({_teslaStormTimer:0.0}s)";
            else if (_hellfireTrailTimer > 0.05f) ActiveOrbBannerText = $"🔥 地狱火漂移火墙 ({_hellfireTrailTimer:0.0}s)";
            else ActiveOrbBannerText = string.Empty;
        }

        void TriggerSkillOrbEffect(CitySkillOrbKind kind)
        {
            OrbComboCount = Mathf.Min(5, OrbComboCount + 1);
            OrbComboTimer = 8.5f;

            float pwr = _sim.SkillOrbPowerMultiplier * RunMods.orbDamageMul * (1f + (OrbComboCount - 1) * 0.25f);
            float durMul = _sim.SkillOrbDurationMultiplier * RunMods.orbDurationMul;

            // 主角【宫爆球技系】天赋：每次吃球自动回血！
            float healPct = 0.02f + _sim.LeaderTalentLvs[1] * 0.006f;
            TruckHp = Mathf.Min(MaxTruckHp, TruckHp + MaxTruckHp * healPct);
            _shakeTimer = Mathf.Max(_shakeTimer, 0.16f);

            string comboTag = OrbComboCount >= 2 ? $" [OVERDRIVE ×{OrbComboCount}!]" : "";
            OnCityToast?.Invoke($"拾取【{ForestSurvivalSim.GetSkillOrbName(kind)}】{comboTag}");

            switch (kind)
            {
                case CitySkillOrbKind.TeslaStorm:
                    _teslaStormTimer = 6.0f * durMul;
                    _teslaZapTick = 0.02f;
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
                        go.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = sawSp;
                        sr.sortingOrder = 9200;
                        _sawDiscs.Add(new RicochetSawDisc
                        {
                            tr = go.transform,
                            pos = _truckPos,
                            vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 7.8f,
                            life = 5.5f * durMul,
                            dmg = 68f * pwr,
                        });
                    }
                    break;
                }

                case CitySkillOrbKind.HellfireTrail:
                    _hellfireTrailTimer = 6.2f * durMul;
                    _hellfireDropTick = 0.02f;
                    break;

                case CitySkillOrbKind.CryoNova:
                {
                    SpawnExplosionBurst(_truckPos, new Color(0.35f, 0.88f, 1f, 1f), 1.25f);
                    for (int i = 0; i < _zombies.Count; i++)
                    {
                        StreetZombie z = _zombies[i];
                        if (z.launched) continue;
                        if (Vector2.Distance(_truckPos, z.tr.localPosition) <= 5.6f)
                        {
                            z.frozenTimer = 4.2f * durMul;
                            DamageCityZombie(z, 42f * pwr, Vector2.up, isCrit: false);
                        }
                    }
                    break;
                }

                case CitySkillOrbKind.GoldDozer:
                    _goldDozerTimer = 4.8f * durMul;
                    break;

                case CitySkillOrbKind.DroneBarrage:
                {
                    int missiles = 8 + OrbComboCount * 2;
                    for (int i = 0; i < missiles; i++)
                    {
                        Vector2 targetPos = _truckPos + Random.insideUnitCircle * 5.2f;
                        if (i < _zombies.Count && !_zombies[i].launched)
                            targetPos = _zombies[i].tr.localPosition;
                        SpawnExplosionBurst(targetPos, new Color(1f, 0.55f, 0.18f, 1f), 0.78f);
                        DamageZombiesInRadius(targetPos, 2.2f, 135f * pwr, isCrit: true);
                    }
                    break;
                }

                case CitySkillOrbKind.GravityVortex:
                {
                    Vector2 vPos = _truckPos + _truckFacing.normalized * 2.6f;
                    var go = new GameObject("GravityVortex");
                    go.transform.SetParent(_arenaRoot.transform, false);
                    go.transform.localPosition = vPos;
                    go.transform.localScale = new Vector3(1.55f, 1.55f, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ForestArt.Get("orb_gravity_vortex", () => _ringCircleSprite);
                    sr.color = new Color(0.85f, 0.55f, 1f, 0.88f);
                    sr.sortingOrder = -8500;
                    _vortices.Add(new GravitySingularity
                    {
                        tr = go.transform,
                        pos = vPos,
                        life = 3.4f * durMul,
                        pullRadius = 5.4f,
                        explodeDmg = 210f * pwr,
                    });
                    break;
                }

                default: // MegaMagnet
                {
                    TruckHp = Mathf.Min(MaxTruckHp, TruckHp + MaxTruckHp * 0.22f);
                    for (int i = 0; i < _loots.Count; i++)
                    {
                        if (!_loots[i].magnetizing && Vector2.Distance(_truckPos, _loots[i].tr.localPosition) < 11f)
                        {
                            _loots[i].magnetizing = true;
                            _loots[i].magT = 0f;
                            _loots[i].startPos = _loots[i].tr.localPosition;
                        }
                    }
                    SpawnExplosionBurst(_truckPos, new Color(1f, 0.88f, 0.25f, 1f), 0.95f);
                    break;
                }
            }
        }

        void SpawnFirePuddleAt(Vector2 pos, float life, float dmg)
        {
            if (_firePuddles.Count > 28) return;
            var go = new GameObject("HellfirePool");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(1.15f, 0.85f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whiteDiscSprite;
            sr.color = new Color(1f, 0.44f, 0.12f, 0.72f);
            sr.sortingOrder = -9000;
            _firePuddles.Add(new FirePuddle { tr = go.transform, sr = sr, pos = pos, life = life, dmg = dmg });
        }

        void SpawnProximityMine(Vector2 pos, float dmg)
        {
            var go = new GameObject("RearMine");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(0.68f, 0.68f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("mod_rear_mine", () => _whiteDiscSprite);
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f);
            _mines.Add(new ProximityMineObj { tr = go.transform, pos = pos, armTimer = 0.45f, life = 18f, dmg = dmg });
        }

        void TickLooseCratesAndBarrels(float dt, bool nitroOn)
        {
            float magR = _sim.TruckMagnetRadius + RunMods.magnetRadiusBonus;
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
                    l.magT += dt * 5.2f;
                    Vector3 bedTop = _truckRoot.localPosition + new Vector3(0f, 0.45f + ActiveCargoLayerCount() * 0.20f, 0f);
                    l.tr.localPosition = Vector3.Lerp(l.startPos, bedTop, Mathf.Clamp01(l.magT)) + new Vector3(0f, Mathf.Sin(Mathf.Clamp01(l.magT) * Mathf.PI) * 0.45f, 0f);
                    l.tr.localScale = Vector3.one * Mathf.Lerp(0.72f, 0.28f, l.magT);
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
                if (Vector2.Distance(_truckPos, bt.localPosition) < 1.05f)
                    DetonateBarrel(i);
            }
        }

        void TickZombies(float dt, bool nitroOn)
        {
            float ramHitRadius = _goldDozerTimer > 0f ? 1.85f : 1.08f;
            float ramDmg = _sim.TruckRamBaseDamage * RunMods.ramDamageMul * (_goldDozerTimer > 0f ? 2.6f : (nitroOn ? 2.2f : 1.0f));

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

                    if (z.hitFlash > 0f) z.sr.color = new Color(1f, 0.42f, 0.38f, 1f);
                    else if (z.frozenTimer > 0f) z.sr.color = new Color(0.45f, 0.88f, 1f, 1f);
                    else if (z.isBoomer) z.sr.color = new Color(1f, 0.75f, 0.52f, 1f);
                    else z.sr.color = Color.white;

                    Vector2 p = z.tr.localPosition;
                    float distToTruck = Vector2.Distance(_truckPos, p);

                    if (z.frozenTimer <= 0f)
                    {
                        float aggroRange = ActivePoi != null ? 8.5f : (4.2f + HeatLevel * 0.8f);
                        if (z.isBoss)
                        {
                            bool bossAwake = distToTruck < 6.2f || (ActivePoi != null && ActivePoi.tier == 2);
                            Vector2 anchor = bossAwake ? _truckPos : new Vector2(0f, 3.2f);
                            Vector2 toA = anchor - p;
                            if (toA.sqrMagnitude > 0.08f) z.vel = Vector2.Lerp(z.vel, toA.normalized * 0.92f, dt * 3.2f);
                        }
                        else if (distToTruck < aggroRange)
                        {
                            float chaseSpd = (z.isRunner ? 1.65f : (z.isArmored ? 0.72f : 0.98f)) * (1f + (HeatLevel - 1) * 0.08f);
                            z.vel = Vector2.Lerp(z.vel, (_truckPos - p).normalized * chaseSpd, dt * 3.8f);
                        }

                        p += z.vel * dt;
                        if (Mathf.Abs(p.x) > HalfBound - 0.5f) z.vel.x = -z.vel.x;
                        if (Mathf.Abs(p.y) > HalfBound - 0.5f) z.vel.y = -z.vel.y;
                        z.sr.flipX = z.vel.x > 0f;
                        z.tr.localPosition = new Vector3(p.x, p.y, 0f);
                        z.sr.sortingOrder = Mathf.RoundToInt(-p.y * 100f);

                        if (z.flipbook != null)
                            z.sr.sprite = z.flipbook.Sample(dt, moving: true, attacking: distToTruck < 1.55f);
                    }

                    float hitR = z.isBoss ? (ramHitRadius + 0.25f) : ramHitRadius;
                    if (distToTruck < hitR)
                    {
                        Vector2 hitDir = (_truckVel.sqrMagnitude > 0.2f ? _truckVel.normalized : (p - _truckPos).normalized);

                        // 冰封丧尸：开车一撞直接碎冰秒杀！
                        if (z.frozenTimer > 0f && !z.isBoss)
                        {
                            SpawnExplosionBurst(p, new Color(0.55f, 0.92f, 1f, 1f), 0.55f);
                            DamageCityZombie(z, z.hp + 50f, hitDir, isCrit: true);
                        }
                        else if (nitroOn || _goldDozerTimer > 0f)
                        {
                            DamageCityZombie(z, ramDmg, hitDir, isCrit: true);
                        }
                        else if (!z.isBoss && _truckVel.magnitude > 2.2f && z.contactCd <= 0f)
                        {
                            z.contactCd = 0.45f;
                            DamageTruckArmor(z.isBoomer ? 16f : 4.5f, ignoreZoneDr: false);
                            DamageCityZombie(z, ramDmg, hitDir, isCrit: false);
                            if (IsSettling) return;
                        }
                        else if (z.contactCd <= 0f)
                        {
                            z.contactCd = 0.65f;
                            float zDmg = z.isBoss ? 28f : (z.isBoomer ? 22f : (z.isArmored ? 15f : 11f));
                            if (z.isBoomer)
                            {
                                SpawnExplosionBurst(p, new Color(1f, 0.5f, 0.15f, 1f), 0.72f);
                                LaunchZombie(z, hitDir);
                            }
                            DamageTruckArmor(zDmg, ignoreZoneDr: false);
                            _truckPos += (_truckPos - p).normalized * 0.24f;
                            if (IsSettling) return;
                        }
                    }
                }
                else
                {
                    z.launchT += dt;
                    z.tr.localPosition += z.launchVel * dt;
                    z.launchVel.y -= 9.5f * dt;
                    z.tr.Rotate(0f, 0f, 540f * dt);
                    z.sr.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((z.launchT - 0.35f) / 0.35f));
                    if (z.launchT >= 0.7f)
                    {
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
                _orbSpawnTimer = Mathf.Max(3.6f, 6.2f - HeatLevel * 0.45f);
                if (_orbs.Count < 7)
                {
                    float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    Vector2 p = _truckPos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (3.6f + (float)_rng.NextDouble() * 3.0f);
                    p.x = Mathf.Clamp(p.x, -HalfBound + 1.2f, HalfBound - 1.2f);
                    p.y = Mathf.Clamp(p.y, -HalfBound + 1.2f, HalfBound - 1.2f);
                    SpawnRandomSkillOrb(p);
                }
            }

            _ambientZombieTimer -= dt * (0.85f + HeatLevel * 0.22f);
            if (_ambientZombieTimer <= 0f)
            {
                _ambientZombieTimer = 3.2f;
                if (_zombies.Count < 38 + HeatLevel * 3)
                {
                    float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    Vector2 p = _truckPos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 7.8f;
                    p.x = Mathf.Clamp(p.x, -HalfBound + 0.8f, HalfBound - 0.8f);
                    p.y = Mathf.Clamp(p.y, -HalfBound + 0.8f, HalfBound - 0.8f);
                    SpawnStreetZombie(p, 500 + _rng.Next(0, 999), isBoss: false);
                }
            }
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
                if (z.isBoss && d <= maxRange + 0.6f) return z;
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
                    if (!_zombies[z].launched && Vector2.Distance(bt.localPosition, _zombies[z].tr.localPosition) < 2.6f)
                        return bt;
                }
            }
            return null;
        }

        void SpawnCityProjectile(string spKey, Vector3 fromPos, Vector3 toPos, StreetZombie targetZ, Transform targetBarrel, float dmg, float splashR, bool spin, bool isCrit)
        {
            var go = new GameObject("CityProj_" + spKey);
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = fromPos;
            go.transform.localScale = new Vector3(splashR > 0f ? 0.56f : 0.74f, splashR > 0f ? 0.56f : 0.74f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get(spKey, () => ForestArt.Get("proj_arrow", ForestPlaceholderArt.LogPile));
            sr.sortingOrder = 9500;
            Vector3 dir = toPos - fromPos;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, ang);

            _projectiles.Add(new CityProjectile
            {
                tr = go.transform,
                sr = sr,
                fromPos = fromPos,
                toPos = toPos,
                targetZombie = targetZ,
                targetBarrel = targetBarrel,
                damage = dmg,
                splashRadius = splashR,
                spin = spin,
                isCrit = isCrit,
                t = 0f,
                dur = Mathf.Clamp(dir.magnitude / 12f, 0.10f, 0.28f),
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
                p.tr.localPosition = Vector3.Lerp(p.fromPos, p.toPos, u);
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
                        SpawnExplosionBurst(p.toPos, new Color(1f, 0.55f, 0.18f, 1f), 0.72f);
                        DamageZombiesInRadius(p.toPos, p.splashRadius, p.damage, p.isCrit);
                    }
                    else if (p.targetZombie != null && !p.targetZombie.launched)
                    {
                        Vector2 dir = ((Vector2)(p.toPos - p.fromPos)).normalized;
                        DamageCityZombie(p.targetZombie, p.damage, dir, p.isCrit);
                    }
                    KillGo(p.tr.gameObject);
                    _projectiles.RemoveAt(i);
                }
            }
        }

        void DetonateBarrel(int idx)
        {
            if (idx < 0 || idx >= _barrels.Count) return;
            Transform bt = _barrels[idx];
            if (bt == null) { _barrels.RemoveAt(idx); return; }
            Vector2 bp = bt.localPosition;
            SpawnExplosionBurst(bp, new Color(1f, 0.52f, 0.16f, 1f), 1.05f);
            _shakeTimer = 0.24f;
            float radius = 3.2f * (1f + _sim.LeaderTalentLvs[0] * 0.05f);
            DamageZombiesInRadius(bp, radius, 220f * _sim.MountedWeaponDamageMultiplier, isCrit: true);
            DestroyBarricadesInRadius(bp, 2.4f, 99);
            KillGo(bt.gameObject);
            _barrels.RemoveAt(idx);
        }

        void DamageZombiesInRadius(Vector2 center, float radius, float dmg, bool isCrit)
        {
            for (int i = 0; i < _zombies.Count; i++)
            {
                StreetZombie z = _zombies[i];
                if (z.launched || z.tr == null) continue;
                if (Vector2.Distance(center, z.tr.localPosition) <= radius)
                {
                    Vector2 push = ((Vector2)z.tr.localPosition - center).normalized;
                    DamageCityZombie(z, dmg, push, isCrit);
                }
            }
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
                        z.tr.localPosition += (Vector3)(dir * pushDist);
                    if (dmg > 0f)
                        DamageCityZombie(z, dmg, dir, isCrit: false);
                }
            }
        }

        void DamageCityZombie(StreetZombie z, float dmg, Vector2 hitDir, bool isCrit)
        {
            if (z == null || z.launched) return;
            if (z.isArmored && !isCrit) dmg *= 0.72f;
            z.hp -= dmg;
            z.hitFlash = 0.12f;
            if (z.tr != null)
                OnCityDamageNumber?.Invoke(z.tr.position + new Vector3(0f, 0.45f, 0f), Mathf.Max(1, Mathf.RoundToInt(dmg)), isCrit);
            if (z.hp <= 0f)
                LaunchZombie(z, hitDir.sqrMagnitude > 0.01f ? hitDir : Vector2.up);
        }

        void DamageTruckArmor(float rawDmg, bool ignoreZoneDr)
        {
            if (IsSettling || NitroActiveTimer > 0f || _goldDozerTimer > 0f || ShieldImmuneTimer > 0f) return;
            float mul = 1f - _sim.TruckCollisionReduceRatio;
            if (!ignoreZoneDr && ActivePoi != null)
            {
                float ironDr = ForestSurvivalSim.GetCoDriverZoneDamageReduce(_sim.GetActiveCoDriverHero());
                mul *= (1f - ironDr);
            }
            float finalDmg = Mathf.Max(1.5f, rawDmg * mul);
            TruckHp = Mathf.Max(0f, TruckHp - finalDmg);
            _shakeTimer = Mathf.Max(_shakeTimer, 0.12f);

            if (TruckHp <= 0f && !IsSettling)
            {
                TriggerEmergencyEjectSettlement("战车装甲归零受损！烟雾弹紧急弃车突围（稀有蓝图/芯片遗落，保留半数散料）");
            }
        }

        void LaunchZombie(StreetZombie z, Vector2 dir)
        {
            if (z.launched) return;
            z.launched = true;
            z.launchT = 0f;
            z.launchVel = new Vector3(dir.x * 5.6f, Mathf.Abs(dir.y) * 2.5f + 4.2f, 0f);
            _shakeTimer = Mathf.Max(_shakeTimer, 0.12f);

            if (z.isBoss)
            {
                int zIdx = CurrentSite != null ? CurrentSite.zoneIndex : 0;
                RecordGain(SurvRes.MutantChip, 2 + zIdx);
                RecordGain(SurvRes.HeroMedal, 2);
                RecordGain(SurvRes.Scrap, 12);
                // 击毙尸王必爆一颗黄金推土铲或超距磁吸球助玩家爽快收尾！
                if (z.tr != null)
                    SpawnSkillOrbOfKind(CitySkillOrbKind.MegaMagnet, z.tr.localPosition);
                OnCityToast?.Invoke($"击毙首领【{(CurrentSite != null ? CurrentSite.bossName : "区域尸王")}】！战术芯片+{2 + zIdx}！");
            }
            else
            {
                if (_rng.NextDouble() < 0.55) RecordGain(SurvRes.Scrap, 1);
                // 精英/普通尸死亡概率掉落宫爆技能球！
                if (_orbs.Count < 8 && _rng.NextDouble() < (z.isArmored ? 0.35 : 0.08))
                    SpawnRandomSkillOrb(z.tr.localPosition);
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

        void SyncTruckVisual(float dt)
        {
            if (_truckRoot == null) return;
            float rumble = _truckVel.sqrMagnitude > 0.25f ? Mathf.Sin(Time.time * 32f) * 0.025f : 0f;
            _truckRoot.localPosition = new Vector3(_truckPos.x, _truckPos.y + rumble, 0f);
            if (Mathf.Abs(_truckVel.x) > 0.15f)
                _truckSr.flipX = _truckVel.x > 0f;

            bool faceRight = _truckSr.flipX;
            float dirSign = faceRight ? 1f : -1f; // 默认贴图朝左下 (-x)，flipX=true 时朝右下 (+x)

            if (_goldDozerTimer > 0f) _truckSr.color = new Color(1f, 0.92f, 0.55f, 1f);
            else if (ShieldImmuneTimer > 0f) _truckSr.color = new Color(0.65f, 1f, 0.85f, 1f);
            else if (NitroActiveTimer > 0f) _truckSr.color = new Color(1f, 0.90f, 0.72f, 1f);
            else _truckSr.color = Color.white;

            float tilt = Mathf.Clamp(-_truckVel.x * 1.6f, -7.5f, 7.5f);
            _truckRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            int baseSort = Mathf.RoundToInt(-_truckPos.y * 100f);
            _truckSr.sortingOrder = baseSort;

            if (_frontRamTr != null && _frontRamTr.gameObject.activeSelf)
            {
                _frontRamTr.localPosition = new Vector3(0.38f * dirSign, -0.18f, 0f);
                var rSr = _frontRamTr.GetComponent<SpriteRenderer>();
                if (rSr != null) { rSr.flipX = faceRight; rSr.sortingOrder = baseSort + 3; }
            }

            if (_turretSr != null)
                _turretSr.sortingOrder = baseSort + 12;

            if (_leftSideModTr != null) _leftSideModTr.GetComponent<SpriteRenderer>().sortingOrder = baseSort + 4;
            if (_rightSideModTr != null) _rightSideModTr.GetComponent<SpriteRenderer>().sortingOrder = baseSort - 2;

            // 尾气粒子
            if (_truckVel.sqrMagnitude > 0.45f || NitroActiveTimer > 0f)
            {
                _dustTick -= dt;
                if (_dustTick <= 0f)
                {
                    _dustTick = NitroActiveTimer > 0f ? 0.06f : 0.14f;
                    SpawnExhaustPuff(_truckPos + new Vector2(-0.62f * dirSign, 0.22f),
                        NitroActiveTimer > 0f ? 0.34f : 0.20f,
                        NitroActiveTimer > 0f ? new Color(1f, 0.62f, 0.18f, 1f) : new Color(0.95f, 0.94f, 0.90f, 0.85f));
                }
            }

            // 车斗货物摇晃层
            int layers = ActiveCargoLayerCount();
            float bedOffsetX = -0.34f * dirSign;
            for (int k = 0; k < _cargoLayers.Count; k++)
            {
                Transform ct = _cargoLayers[k];
                bool show = k < layers;
                ct.gameObject.SetActive(show);
                if (!show) continue;
                float sway = _swayVel * (k + 1) * 0.45f;
                ct.localPosition = new Vector3(bedOffsetX + sway, 0.60f + k * 0.19f, 0f);
                ct.localRotation = Quaternion.Euler(0f, 0f, -sway * 38f);
                ct.GetComponent<SpriteRenderer>().sortingOrder = baseSort + 2 + k;
            }

            // 副驾驶骨骼小人位置
            if (_coDriverPuppet != null)
            {
                Vector3 gp = new Vector3(_truckPos.x - 0.18f * dirSign, _truckPos.y + 0.56f + rumble, 0f);
                _coDriverPuppet.SyncWorldPos(gp, null, sortingBias: 15);
            }
        }

        public void FillRadarBlips(List<RadarBlip> outBlips)
        {
            outBlips.Clear();
            float inv = 1f / HalfBound;
            for (int i = 0; i < _pois.Count; i++)
            {
                if (_pois[i].completed) continue;
                outBlips.Add(new RadarBlip
                {
                    normPos = Vector2.ClampMagnitude(_pois[i].pos * inv, 0.95f),
                    kind = _pois[i].tier == 2 ? 1 : 0,
                });
            }
            for (int i = 0; i < _extractGatePositions.Count; i++)
            {
                outBlips.Add(new RadarBlip
                {
                    normPos = Vector2.ClampMagnitude(_extractGatePositions[i] * inv, 0.96f),
                    kind = 2,
                });
            }
            for (int i = 0; i < _orbs.Count; i++)
            {
                outBlips.Add(new RadarBlip
                {
                    normPos = Vector2.ClampMagnitude(_orbs[i].pos * inv, 0.95f),
                    kind = 3,
                });
            }
            if (IsBossAlive && _bossZombie != null && _bossZombie.tr != null)
            {
                outBlips.Add(new RadarBlip
                {
                    normPos = Vector2.ClampMagnitude((Vector2)_bossZombie.tr.localPosition * inv, 0.95f),
                    kind = 4,
                });
            }
        }

        void SpawnExplosionBurst(Vector2 pos, Color tint, float scale)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 v = Random.insideUnitCircle * 2.2f;
                if (_arenaRoot == null) return;
                var go = new GameObject("BlastPuff");
                go.transform.SetParent(_arenaRoot.transform, false);
                go.transform.localPosition = pos + v * 0.2f;
                go.transform.localScale = Vector3.one * (scale * 0.55f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ForestArt.Get("ico_dust", ForestPlaceholderArt.FogBlob);
                sr.color = tint;
                sr.sortingOrder = 9300;
                _puffs.Add(new PuffFx { tr = go.transform, sr = sr, life = 0.42f, maxLife = 0.42f, vel = new Vector3(v.x, v.y + 0.6f, 0f), tint = tint });
            }
        }

        void SpawnExhaustPuff(Vector2 pos, float scale, Color tint)
        {
            if (_arenaRoot == null) return;
            var go = new GameObject("Puff");
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ForestArt.Get("ico_dust", ForestPlaceholderArt.FogBlob);
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100f) - 1;
            _puffs.Add(new PuffFx { tr = go.transform, sr = sr, life = 0.48f, maxLife = 0.48f, vel = new Vector3(0f, 0.45f, 0f), tint = tint });
        }

        void TickPuffs(float dt)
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
                pf.tr.localPosition += pf.vel * dt;
                pf.tr.localScale += Vector3.one * (dt * 0.55f);
                float a = Mathf.Clamp01(pf.life / Mathf.Max(0.1f, pf.maxLife)) * pf.tint.a;
                pf.sr.color = new Color(pf.tint.r, pf.tint.g, pf.tint.b, a);
            }
        }

        static void EnsureHelperSprites()
        {
            if (_ringCircleSprite == null)
            {
                int S = 128;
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
                        bool dash = Mathf.Sin(ang * 12f) > -0.25f;
                        byte a = 0;
                        if (r <= 0.98f && r >= 0.80f && dash)
                            a = 235;
                        else if (r < 0.80f)
                            a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - r * 0.65f) * 58f);
                        px[y * S + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _ringCircleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            }

            if (_whiteDiscSprite == null)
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
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - r) * 220f);
                        px[y * S + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _whiteDiscSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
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
            for (int i = 0; i < _projectiles.Count; i++) if (_projectiles[i].tr != null) KillGo(_projectiles[i].tr.gameObject);
            _projectiles.Clear();
            if (_coDriverPuppet != null && _coDriverPuppet.Root != null) KillGo(_coDriverPuppet.Root.gameObject);
            _coDriverPuppet = null;
            if (_teslaAuraTr != null) KillGo(_teslaAuraTr.gameObject);
            _teslaAuraTr = null;
            _goldDozerAuraTr = null;
            _frontRamTr = null;
            _turretTr = null;
            _leftSideModTr = null;
            _rightSideModTr = null;

            for (int i = 0; i < _loots.Count; i++) if (_loots[i].tr != null) KillGo(_loots[i].tr.gameObject);
            _loots.Clear();
            for (int i = 0; i < _orbs.Count; i++) if (_orbs[i].tr != null) KillGo(_orbs[i].tr.gameObject);
            _orbs.Clear();
            for (int i = 0; i < _sawDiscs.Count; i++) if (_sawDiscs[i].tr != null) KillGo(_sawDiscs[i].tr.gameObject);
            _sawDiscs.Clear();
            for (int i = 0; i < _firePuddles.Count; i++) if (_firePuddles[i].tr != null) KillGo(_firePuddles[i].tr.gameObject);
            _firePuddles.Clear();
            for (int i = 0; i < _mines.Count; i++) if (_mines[i].tr != null) KillGo(_mines[i].tr.gameObject);
            _mines.Clear();
            for (int i = 0; i < _vortices.Count; i++) if (_vortices[i].tr != null) KillGo(_vortices[i].tr.gameObject);
            _vortices.Clear();
            for (int i = 0; i < _barricades.Count; i++) if (_barricades[i].tr != null) KillGo(_barricades[i].tr.gameObject);
            _barricades.Clear();
            _hazards.Clear();
            _pois.Clear();
            _extractGatePositions.Clear();
            _extractGateTransforms.Clear();

            for (int i = 0; i < _zombies.Count; i++) if (_zombies[i].tr != null) KillGo(_zombies[i].tr.gameObject);
            _zombies.Clear();
            _bossZombie = null;
            for (int i = 0; i < _barrels.Count; i++) if (_barrels[i] != null) KillGo(_barrels[i].gameObject);
            _barrels.Clear();
            for (int i = 0; i < _puffs.Count; i++) if (_puffs[i].tr != null) KillGo(_puffs[i].tr.gameObject);
            _puffs.Clear();
            for (int i = 0; i < _spawnedStatic.Count; i++) if (_spawnedStatic[i] != null) KillGo(_spawnedStatic[i]);
            _spawnedStatic.Clear();
            _solidBlockers.Clear();
            _cargoLayers.Clear();
            if (_truckRoot != null) KillGo(_truckRoot.gameObject);
            _truckRoot = null;
        }
    }
}
