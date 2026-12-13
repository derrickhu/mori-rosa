using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    public enum TruckChassisSlot
    {
        FrontRam = 0,      // 前置破障铲 (冲撞伤害 + 冲撞免伤 + 破拆高等级路障!)
        BodyArmor = 1,     // 车体复合装甲 (战车最大耐久 HP + 爆炸/首领减伤)
        TurboEngine = 2,   // 越野涡轮引擎 (最高车速 + 防机油打滑 + 氮气冷却缩短)
        CargoMagnet = 3,   // 扩容电磁货斗 (车斗最大载重 + 驻点读条提速 + 磁吸半径)
    }

    public enum TruckTurretType
    {
        TwinMg = 0,        // 车顶双联重机枪 (高频速射单体压制)
        RotaryGrenade = 1, // 车顶加特林榴弹巢 (范围轰炸破甲)
        TeslaCoil = 2,     // 车顶特斯拉电弧塔 (多目标连锁麻痹闪电)
    }

    public enum TruckSideWeaponType
    {
        None = 0,
        Buzzsaw = 1,       // 左右外伸旋转圆锯盘 (贴身360度切割扑车尸群)
        Flamethrower = 2,  // 左右侧舷烈焰喷射器 (持续扇形灼烧近身尸潮)
    }

    public enum TruckRearGadgetType
    {
        None = 0,
        ProximityMine = 1, // 车尾感应阔剑地雷 (行驶/驻守自动布雷炸飞追兵)
    }

    public enum TruckPaintSkin
    {
        RescueOrange = 0,  // 救援橘红（方案A经典：明快橘红 + 奶油白条，冷灰废城最强C位）
        HazardYellow = 1,  // 警戒明黄（方案B经典：高饱和工程明黄 + 炭黑装甲）
        ArcticAqua = 2,    // 溪蓝特勤（方案E同系：清透溪水青蓝 + 冰川白）
        CrimsonGuard = 3,  // 赤焰重装（高燃烈红战涂）
        ForestRanger = 4,  // 森绿游骑（阳光森林营地同系翠绿涂装）
    }

    public enum LeaderGearSlot
    {
        Goggles = 0,       // 战术护目镜 (暴击率 + 技能球刷新率)
        HazmatArmor = 1,   // 重装防化服 (裁缝坊衣服打造 -> 护甲HP + 疫区毒雾抗性!)
        MechGloves = 2,    // 机械操控手套 (车载武器攻速 + 技能球持续时长)
        OffroadBoots = 3,  // 越野尖刺战靴 (裁缝坊皮靴打造 -> 起步加速 + 碰撞减伤)
        TacticalBelt = 4,  // 车长战术腰带 (主动绝技威力 + 冷却缩减)
        RadarScanner = 5,  // 改装探测电台 (高危据点尾箱蓝图/芯片额外掉率)
    }

    public enum LeaderActiveSkillId
    {
        ThermobaricGrenade = 0, // 温压集束雷 (大范围高爆清场 + 燃烧区)
        NanoRepairWrench = 1,   // 纳米修车扳手 (瞬间修复32%+装甲 + 震退护盾，抢尾箱神技!)
        FullSalvoOverdrive = 2, // 全弹超载号角 (6秒内车载全武器射速翻倍 + 移速提升)
    }

    public enum CitySkillOrbKind
    {
        TeslaStorm = 0,     // 高压磁暴线圈球
        RicochetSaw = 1,    // 暴走弹射飞锯球
        HellfireTrail = 2,  // 地狱火漂移尾焰球
        CryoNova = 3,       // 液氮急冻震荡球
        GoldDozer = 4,      // 黄金无敌推土铲球
        DroneBarrage = 5,   // 无人机地毯轰炸球
        GravityVortex = 6,  // 引力黑洞涡轮球
        MegaMagnet = 7,     // 超距磁吸维修球
    }

    public enum CityOverclockPerkId
    {
        TwinArcCoil = 0,       // 双联磁暴线圈：主炮命中附带连锁闪电链
        HeavyApShells = 1,     // 重型穿甲弹头：车顶主炮伤害+32%且弹道+1
        RapidLoaderArm = 2,    // 极速液压搜刮臂：据点搜刮+35%，每次锁段回甲8%
        NitroFlameWing = 3,    // 氮气烈焰尾翼：氮气冷却-25%，氮气期间沿途铺设火墙
        OverclockSaws = 4,     // 超频锯盘烈焰：侧舷副武伤害+45%、半径+28%
        OrbMastery = 5,        // 宫爆球技增幅：技能球时长+40%、威力+35%，吃球额外回血+6%
        FoldingCargoRack = 6,  // 折叠扩容货箱：本局载重+45%、磁吸+2.2m、尾箱双倍率+20%
        NanoReactiveArmor = 7, // 战地纳米反应甲：立即修复38%装甲，最大耐久+22%，碰撞减伤+15%
        BarrelChainMaster = 8, // 爆桶连锁专家：油桶爆炸伤害范围翻倍，引爆额外掉落1颗技能球
        CoDriverAwaken = 9,    // 副驾战术激发：随车副驾射速+50%，阵营被动效能翻倍
        CryoShrapnel = 10,     // 急冻破片弹幕：每第4发主炮附带液氮急冻冲击波
        MinefieldCarpet = 11,  // 地雷矩阵布设：自动定时布设高爆阔剑雷，雷伤+55%
    }

    public sealed class CityOverclockPerkDef
    {
        public CityOverclockPerkId id;
        public string title;
        public string tag;
        public string desc;
        public string iconKey;
        public int rarity; // 1=绿 2=蓝 3=紫 4=橙
    }

    /// <summary>
    /// 局内战地超频肉鸽三选一（Roguelike Field Overclock）动态上下文：
    /// 单局内仅通过街头空投超频舱与击毙城区首领掉落触发 3 选 1 战车改装芯片，
    /// 并严格按当前战车已装配件过滤流派池（未装侧武/地雷不抽取对应芯片，改装车库真实拓展局内构筑深度）。
    /// </summary>
    public sealed class CityRunModifierContext
    {
        public static readonly CityOverclockPerkDef[] AllPerks =
        {
            new CityOverclockPerkDef { id = CityOverclockPerkId.TwinArcCoil, title = "双联磁暴线圈", tag = "雷电连锁", desc = "主炮命中附带连锁闪电弧，伤害 +10%（每层 +1 跳数）", iconKey = "orb_tesla_storm", rarity = 3 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.HeavyApShells, title = "重型穿甲弹巢", tag = "火力倍增", desc = "车顶主炮伤害 +28%，单轮齐射弹道数 +1（Lv.2 进化超速枪管）", iconKey = "mod_turret_grenade", rarity = 4 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.RapidLoaderArm, title = "液压极速吊臂", tag = "搜打撤专精", desc = "据点搜刮读条 +28%（总封顶 2.2x），搜空据点恢复 18% 装甲", iconKey = "ico_truck_cargo", rarity = 3 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.NitroFlameWing, title = "氮气烈焰尾翼", tag = "漂移火海", desc = "氮气冷却缩短 18%，撞击伤害 +22%，氮气期间沿途铺设燃烧火墙", iconKey = "orb_hellfire_trail", rarity = 3 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.OverclockSaws, title = "超频侧舷锯焰", tag = "近战割草", desc = "已装侧舷圆锯/喷火器伤害 +40%，攻击半径扩大 22%", iconKey = "mod_side_saw", rarity = 2 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.OrbMastery, title = "信标超频增幅", tag = "信标觉醒", desc = "街头能量信标时长 +35%、威力 +32%，激活额外回甲 6%", iconKey = "orb_ricochet_saw", rarity = 4 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.FoldingCargoRack, title = "折叠扩容货斗", tag = "满载囤货", desc = "本局载重上限 +40%，磁吸范围 +2.0m，尾箱双倍暴击 +18%", iconKey = "orb_mega_magnet", rarity = 2 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.NanoReactiveArmor, title = "纳米反应装甲", tag = "铁壁续航", desc = "立即修复 35% 装甲，最大装甲 +20%，获得独立折算减伤 14%", iconKey = "ico_skill_nanowrench", rarity = 3 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.BarrelChainMaster, title = "爆桶连锁专家", tag = "清屏奇谋", desc = "红油桶威力与范围大幅提升，引爆额外掉落 1 颗能量信标", iconKey = "city_barrel_boom", rarity = 2 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.CoDriverAwaken, title = "副驾战术觉醒", tag = "阵营联动", desc = "副驾射速 +45%、主炮攻速 +14%，阵营被动增效至 1.35x/1.7x/2.0x", iconKey = "ico_skill_overdrive", rarity = 4 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.CryoShrapnel, title = "液氮急冻破片", tag = "控场碎冰", desc = "每第 4 发主炮引爆急冻波冻结尸群，攻速 +10%，撞碎冰尸爆废铁", iconKey = "orb_cryo_nova", rarity = 3 },
            new CityOverclockPerkDef { id = CityOverclockPerkId.MinefieldCarpet, title = "阔剑地雷矩阵", tag = "断后布雷", desc = "已装感应地雷布设加速且爆炸伤害 +55%，撞击伤害 +16%", iconKey = "mod_rear_mine", rarity = 2 },
        };

        public readonly int[] PerkLevels = new int[12];
        public int bonusTurretProjectiles = 0;
        public float turretDamageMul = 1f;
        public float turretFireRateMul = 1f;
        public float sideWeaponDamageMul = 1f;
        public float sideWeaponRadiusMul = 1f;
        public float ramDamageMul = 1f;
        public float orbDurationMul = 1f;
        public float orbDamageMul = 1f;
        public float orbBonusHealPct = 0f;
        public float scavengeSpeedMul = 1f;
        public float stageLockHealPct = 0f;
        public float magnetRadiusBonus = 0f;
        public float cargoCapMul = 1f;
        public float vaultCritBonus = 0f;
        public float nitroCdMul = 1f;
        public bool nitroFlameTrail = false;
        public int twinArcChainLevel = 0;
        public float bonusCollisionDr = 0f;
        public bool barrelBonusOrb = false;
        public float barrelPowerMul = 1f;
        public float coDriverRateMul = 1f;
        public int cryoShotLevel = 0;
        public int autoMineLevel = 0;
        public float maxHpMul = 1f;
        public bool superGatlingEvolved = false;
        public bool superSawStormEvolved = false;
        public int totalPicks = 0;

        public void Reset()
        {
            for (int i = 0; i < PerkLevels.Length; i++) PerkLevels[i] = 0;
            bonusTurretProjectiles = 0;
            turretDamageMul = 1f;
            turretFireRateMul = 1f;
            sideWeaponDamageMul = 1f;
            sideWeaponRadiusMul = 1f;
            ramDamageMul = 1f;
            orbDurationMul = 1f;
            orbDamageMul = 1f;
            orbBonusHealPct = 0f;
            scavengeSpeedMul = 1f;
            stageLockHealPct = 0f;
            magnetRadiusBonus = 0f;
            cargoCapMul = 1f;
            vaultCritBonus = 0f;
            nitroCdMul = 1f;
            nitroFlameTrail = false;
            twinArcChainLevel = 0;
            bonusCollisionDr = 0f;
            barrelBonusOrb = false;
            barrelPowerMul = 1f;
            coDriverRateMul = 1f;
            cryoShotLevel = 0;
            autoMineLevel = 0;
            maxHpMul = 1f;
            superGatlingEvolved = false;
            superSawStormEvolved = false;
            totalPicks = 0;
        }

        public int GetPerkLevel(CityOverclockPerkId id) => PerkLevels[(int)id];

        public static CityOverclockPerkDef GetDef(CityOverclockPerkId id) => AllPerks[(int)id];

        /// <summary>
        /// 装备联动池资格判定：未在车库装备对应配件时，局内绝不抽取对应超频芯片，
        /// 让车库改装真实扩展局内可抽取的构筑方向，消除“抽到了却没装”的割裂感。
        /// </summary>
        public static bool IsPerkEligible(CityOverclockPerkId id, ForestSurvivalSim sim)
        {
            if (sim == null) return true;
            switch (id)
            {
                case CityOverclockPerkId.OverclockSaws:
                    return sim.EquippedSideWeapon != TruckSideWeaponType.None
                        && sim.TruckSideWeaponLvs[(int)sim.EquippedSideWeapon] > 0;
                case CityOverclockPerkId.MinefieldCarpet:
                    return sim.EquippedRearGadget == TruckRearGadgetType.ProximityMine
                        && sim.TruckRearMineLv > 0;
                case CityOverclockPerkId.CoDriverAwaken:
                    return sim.GetActiveCoDriverHero() != null;
                default:
                    return true;
            }
        }

        /// <summary>统计当前因车库尚未装备对应配件而暂未进入局内池的芯片数（供面板引导提示）。</summary>
        public static int CountLockedEquipmentPerks(ForestSurvivalSim sim)
        {
            if (sim == null) return 0;
            int locked = 0;
            for (int i = 0; i < AllPerks.Length; i++)
            {
                if (!IsPerkEligible((CityOverclockPerkId)i, sim)) locked++;
            }
            return locked;
        }

        /// <summary>按当前实装配件动态渲染芯片标题/文案/图标（如圆锯 vs 烈焰喷射器、副驾阵营）。</summary>
        public static CityOverclockPerkDef GetDynamicDef(CityOverclockPerkId id, ForestSurvivalSim sim)
        {
            CityOverclockPerkDef baseDef = AllPerks[(int)id];
            if (sim == null) return baseDef;

            if (id == CityOverclockPerkId.OverclockSaws)
            {
                if (sim.EquippedSideWeapon == TruckSideWeaponType.Flamethrower)
                {
                    return new CityOverclockPerkDef
                    {
                        id = id,
                        title = "超频侧舷烈焰",
                        tag = "烈焰割草",
                        desc = "已装烈焰喷射器伤害 +40%，扇形火焰半径扩大 22%（Lv.2 进化风暴烈焰）",
                        iconKey = "mod_side_flame",
                        rarity = baseDef.rarity,
                    };
                }
                return new CityOverclockPerkDef
                {
                    id = id,
                    title = "超频侧舷圆锯",
                    tag = "近战割草",
                    desc = "已装旋转圆锯伤害 +40%，切割半径扩大 22%（Lv.2 进化锯刃风暴）",
                    iconKey = "mod_side_saw",
                    rarity = baseDef.rarity,
                };
            }

            if (id == CityOverclockPerkId.CoDriverAwaken)
            {
                HeroSpec co = sim.GetActiveCoDriverHero();
                if (co != null)
                {
                    string facHint = co.faction == HeroFaction.IronGuard ? "铁壁死守驻圈免伤"
                        : (co.faction == HeroFaction.ForestPact ? "巧手快搜与尾箱暴击" : "高能超频信标与攻速");
                    return new CityOverclockPerkDef
                    {
                        id = id,
                        title = $"副驾觉醒 · {co.name}",
                        tag = "阵营联动",
                        desc = $"副驾射速 +45%、主炮攻速 +14%，【{facHint}】增效至 1.35x/1.7x/2.0x",
                        iconKey = baseDef.iconKey,
                        rarity = baseDef.rarity,
                    };
                }
            }
            return baseDef;
        }

        public float ApplyPerk(CityOverclockPerkId id)
        {
            int idx = (int)id;
            PerkLevels[idx] = Mathf.Min(3, PerkLevels[idx] + 1);
            totalPicks++;
            float instantHealRatio = 0f;
            switch (id)
            {
                case CityOverclockPerkId.TwinArcCoil:
                    twinArcChainLevel++;
                    turretDamageMul += 0.10f;
                    break;
                case CityOverclockPerkId.HeavyApShells:
                    turretDamageMul += 0.28f;
                    bonusTurretProjectiles += 1;
                    if (PerkLevels[idx] >= 2) superGatlingEvolved = true;
                    break;
                case CityOverclockPerkId.RapidLoaderArm:
                    scavengeSpeedMul += 0.28f;
                    stageLockHealPct += 0.18f;
                    break;
                case CityOverclockPerkId.NitroFlameWing:
                    nitroCdMul *= 0.82f;
                    nitroFlameTrail = true;
                    ramDamageMul += 0.22f;
                    break;
                case CityOverclockPerkId.OverclockSaws:
                    sideWeaponDamageMul += 0.40f;
                    sideWeaponRadiusMul += 0.22f;
                    if (PerkLevels[idx] >= 2) superSawStormEvolved = true;
                    break;
                case CityOverclockPerkId.OrbMastery:
                    orbDurationMul += 0.35f;
                    orbDamageMul += 0.32f;
                    orbBonusHealPct += 0.06f;
                    break;
                case CityOverclockPerkId.FoldingCargoRack:
                    cargoCapMul += 0.40f;
                    magnetRadiusBonus += 2.0f;
                    vaultCritBonus += 0.18f;
                    break;
                case CityOverclockPerkId.NanoReactiveArmor:
                    maxHpMul += 0.20f;
                    bonusCollisionDr = Mathf.Min(0.42f, bonusCollisionDr + 0.14f);
                    instantHealRatio = 0.35f;
                    break;
                case CityOverclockPerkId.BarrelChainMaster:
                    barrelBonusOrb = true;
                    barrelPowerMul += 0.85f;
                    break;
                case CityOverclockPerkId.CoDriverAwaken:
                    coDriverRateMul += 0.45f;
                    turretFireRateMul += 0.14f;
                    break;
                case CityOverclockPerkId.CryoShrapnel:
                    cryoShotLevel++;
                    turretFireRateMul += 0.10f;
                    break;
                case CityOverclockPerkId.MinefieldCarpet:
                    autoMineLevel++;
                    ramDamageMul += 0.16f;
                    break;
            }
            return instantHealRatio;
        }

        public CityOverclockPerkId[] RollThreeChoices(System.Random rng, ForestSurvivalSim sim = null)
        {
            var pool = new List<CityOverclockPerkId>(AllPerks.Length);
            for (int i = 0; i < AllPerks.Length; i++)
            {
                CityOverclockPerkId pid = (CityOverclockPerkId)i;
                if (PerkLevels[i] < 3 && IsPerkEligible(pid, sim))
                    pool.Add(pid);
            }
            if (pool.Count < 3)
            {
                pool.Clear();
                for (int i = 0; i < AllPerks.Length; i++)
                {
                    CityOverclockPerkId pid = (CityOverclockPerkId)i;
                    if (IsPerkEligible(pid, sim)) pool.Add(pid);
                }
            }
            int pickCount = Mathf.Min(3, pool.Count);
            var picks = new CityOverclockPerkId[pickCount];
            for (int k = 0; k < pickCount; k++)
            {
                int r = rng.Next(0, pool.Count);
                picks[k] = pool[r];
                pool.RemoveAt(r);
            }
            return picks;
        }
    }

    public sealed partial class ForestSurvivalSim
    {
        public const int MaxTruckSlotLv = 6;
        public const int MaxLeaderGearTier = 4;
        public const int MaxLeaderTalentLv = 10;

        // --- 1. 战车模块化改装状态 ---
        public readonly int[] TruckChassisLvs = new int[4] { 1, 1, 1, 1 };
        public readonly int[] TruckTurretLvs = new int[3] { 1, 0, 0 }; // TwinMg 初始 Lv.1 解锁，榴弹/电弧可解锁升阶
        public readonly int[] TruckSideWeaponLvs = new int[3] { 0, 0, 0 }; // index 1=Buzzsaw, 2=Flamethrower
        public int TruckRearMineLv = 0; // 0=未解锁, 1..5

        public TruckTurretType EquippedTurret = TruckTurretType.TwinMg;
        public TruckSideWeaponType EquippedSideWeapon = TruckSideWeaponType.None;
        public TruckRearGadgetType EquippedRearGadget = TruckRearGadgetType.None;
        public TruckPaintSkin SelectedTruckPaint = TruckPaintSkin.RescueOrange;
        public string CoDriverHeroId = "dachui";

        // --- 2. 主角（车长阿澈）6部位装具 + 3系天赋树 + 车长主动绝技 ---
        public readonly int[] LeaderGearTiers = new int[6] { 0, 0, 0, 0, 0, 0 };
        public readonly int[] LeaderTalentLvs = new int[3] { 0, 0, 0 }; // 0=重装火力, 1=宫爆球技, 2=搜刮大亨
        public LeaderActiveSkillId SelectedLeaderSkill = LeaderActiveSkillId.ThermobaricGrenade;

        // --- 3. 城区推进首通记录 (Zone 0..4) ---
        public int MaxClearedCityZone = -1; // -1 表示尚未首通 Zone 0，默认开放 Zone 0；首通解锁下一城区

        public event Action OnWarTruckOrLeaderChanged;

        void InitWarTruckAndLeader()
        {
            for (int i = 0; i < 4; i++) TruckChassisLvs[i] = 1;
            TruckTurretLvs[0] = 1;
            TruckTurretLvs[1] = 0;
            TruckTurretLvs[2] = 0;
            TruckSideWeaponLvs[1] = 0;
            TruckSideWeaponLvs[2] = 0;
            TruckRearMineLv = 0;
            EquippedTurret = TruckTurretType.TwinMg;
            EquippedSideWeapon = TruckSideWeaponType.None;
            EquippedRearGadget = TruckRearGadgetType.None;
            SelectedTruckPaint = TruckPaintSkin.RescueOrange;
            CoDriverHeroId = "dachui";
            SelectedLeaderSkill = LeaderActiveSkillId.ThermobaricGrenade;
            MaxClearedCityZone = -1;
        }

        // =====================================================================
        // 五大递进沦陷城区定义（搜打撤据点 + 破障门槛 + 环境抗性 + 专属首领）
        // =====================================================================
        static CitySiteDef[] BuildProgressiveCityZones()
        {
            return new[]
            {
                new CitySiteDef
                {
                    zoneIndex = 0, id = "gas_station", name = "盘山公路加油站", spriteKey = "city_poi_gas",
                    dangerTag = "危险 ★☆☆☆☆",
                    lootSummary = "主产：粗麻布 · 净水 · 基础废铁 · 战术芯片×1",
                    envFeatureDesc = "地貌：荒野蔓延盘山公路 · 荒草裂路 + 密集红油桶",
                    zonePerkTitle = "燃油爆燃",
                    zonePerkDesc = "引爆油桶或击杀概率触发 1.5s 免费氮气加速",
                    bossName = "加油站胖厨屠夫",
                    rationCost = 3, requireShelterLv = 1, recTruckPower = 450, reqRamLv = 1, reqHazardResistPct = 0,
                    mainRes = SurvRes.Cloth, mainMin = 10, mainMax = 15,
                    subRes = SurvRes.Water, subMin = 8, subMax = 12,
                    bonusRes = SurvRes.Scrap, bonusChancePct = 100, bonusCount = 10,
                    blueprintDrop = 1, chipDrop = 1,
                },
                new CitySiteDef
                {
                    zoneIndex = 1, id = "market", name = "旧城商业步行街", spriteKey = "city_market",
                    dangerTag = "危险 ★★☆☆☆",
                    lootSummary = "主产：大宗废铁 · 厚木板 · 工程手稿×2 · 芯片×2",
                    envFeatureDesc = "地貌：晴日冷灰破败商业街 · 铁丝网拒马（撞铲Lv.2破障）",
                    zonePerkTitle = "商铺连搜",
                    zonePerkDesc = "每搜空1个据点，搜刮速度+12%、货斗上限+15%",
                    bossName = "变异巨锤尸王",
                    rationCost = 4, requireShelterLv = 1, recTruckPower = 900, reqRamLv = 2, reqHazardResistPct = 0,
                    mainRes = SurvRes.Scrap, mainMin = 18, mainMax = 26,
                    subRes = SurvRes.Plank, subMin = 8, subMax = 12,
                    bonusRes = SurvRes.Ration, bonusChancePct = 100, bonusCount = 8,
                    blueprintDrop = 2, chipDrop = 2,
                },
                new CitySiteDef
                {
                    zoneIndex = 2, id = "garage", name = "五金重工汽修区", spriteKey = "city_garage",
                    dangerTag = "危险 ★★★☆☆",
                    lootSummary = "主产：医疗电子件 · 锻打铁锭 · 手稿×3 · 芯片×3",
                    envFeatureDesc = "地貌：晴日冷钢汽修废区 · 机油打滑路面 + 盾牌尸",
                    zonePerkTitle = "重工磁暴",
                    zonePerkDesc = "战车行驶充能，每4.5秒自动释放高压连锁电弧",
                    bossName = "铁甲叉车暴君",
                    rationCost = 4, requireShelterLv = 2, recTruckPower = 1550, reqRamLv = 2, reqHazardResistPct = 0,
                    mainRes = SurvRes.Parts, mainMin = 6, mainMax = 10,
                    subRes = SurvRes.Scrap, subMin = 20, subMax = 28,
                    bonusRes = SurvRes.IronIngot, bonusChancePct = 90, bonusCount = 4,
                    blueprintDrop = 3, chipDrop = 3,
                },
                new CitySiteDef
                {
                    zoneIndex = 3, id = "pharmacy", name = "中心急诊疫病区", spriteKey = "city_pharmacy",
                    dangerTag = "危险 ★★★★☆",
                    lootSummary = "主产：高阶电子件 · 山草药 · 手稿×4 · 芯片×5",
                    envFeatureDesc = "地貌：清透薄荷隔离疫区 · 毒雾池（防化服抗毒≥45%）",
                    zonePerkTitle = "抗毒血清",
                    zonePerkDesc = "击杀毒胖或搜空医疗据点立即回复 8% 战车装甲",
                    bossName = "缝合实验巨兽",
                    rationCost = 5, requireShelterLv = 2, recTruckPower = 2300, reqRamLv = 3, reqHazardResistPct = 45,
                    mainRes = SurvRes.Parts, mainMin = 10, mainMax = 15,
                    subRes = SurvRes.Herb, subMin = 12, subMax = 18,
                    bonusRes = SurvRes.MedKit, bonusChancePct = 85, bonusCount = 2,
                    blueprintDrop = 4, chipDrop = 5,
                },
                new CitySiteDef
                {
                    zoneIndex = 4, id = "depot", name = "军方防卫物资总库", spriteKey = "city_depot",
                    dangerTag = "危险 ★★★★★",
                    lootSummary = "主产：手稿×6 · 芯片×8 · 英雄勋章×3 · 招募卡×2",
                    envFeatureDesc = "地貌：晴日沙尘军事废垒 · 水泥重障（撞铲Lv.4）",
                    zonePerkTitle = "战备弹药库",
                    zonePerkDesc = "全武器射速+18%，主动技能冷却缩短15%",
                    bossName = "重装坦克尸皇",
                    rationCost = 6, requireShelterLv = 3, recTruckPower = 3400, reqRamLv = 4, reqHazardResistPct = 75,
                    mainRes = SurvRes.Scrap, mainMin = 28, mainMax = 38,
                    subRes = SurvRes.Parts, subMin = 12, subMax = 18,
                    bonusRes = SurvRes.RecruitTicket, bonusChancePct = 100, bonusCount = 2,
                    blueprintDrop = 6, chipDrop = 8,
                },
            };
        }

        public bool IsCityZoneUnlocked(int zoneIdx)
        {
            if (zoneIdx <= 0) return TruckRepaired;
            if (!RoadOpened) return false;
            return MaxClearedCityZone >= zoneIdx - 1;
        }

        public bool IsCityThreatTierUnlocked(int zoneIdx, int threatTier)
        {
            if (threatTier <= 0) return IsCityZoneUnlocked(zoneIdx);
            if (zoneIdx < 0 || zoneIdx >= CityZoneThreatCleared.Length) return false;
            return IsCityZoneUnlocked(zoneIdx) && CityZoneThreatCleared[zoneIdx] >= threatTier;
        }

        public bool CanStartCityRun(int zoneIdx, int threatTier, out string reason)
        {
            EnsureDailyReset();
            if (zoneIdx < 0 || zoneIdx >= CitySites.Length) { reason = "无效城区"; return false; }
            CitySiteDef s = CitySites[zoneIdx];
            if (!IsCityZoneUnlocked(zoneIdx))
            {
                reason = zoneIdx <= 0 ? "请先修复【末日武装皮卡】" : (!RoadOpened ? "请先打通【盘山公路关卡】解锁深度城区" : $"需先击杀上一城区尸王解锁【{s.name}】");
                return false;
            }
            if (ShelterLevel < s.requireShelterLv)
            {
                reason = $"需将营地避难所升至 Lv.{s.requireShelterLv} 方可进入【{s.name}】";
                return false;
            }
            if (!IsCityThreatTierUnlocked(zoneIdx, threatTier))
            {
                string prevNm = threatTier == 1 ? "普通" : "精英";
                reason = $"需先击杀本区【{prevNm}】尸王解锁【{CityThreatTierNames[Mathf.Clamp(threatTier, 0, 2)]}】难度！";
                return false;
            }
            if (DieselFuel < 1)
            {
                int remMin = Mathf.CeilToInt((DieselFuelRegenIntervalSec - DieselFuelRegenSec) / 60f);
                reason = $"战车燃油不足 (0/{MaxDieselFuel}，{remMin}分后恢复1格，或看视频立补+2)！";
                return false;
            }
            if (Get(SurvRes.Ration) < s.rationCost)
            {
                reason = $"营地口粮不足 ({Get(SurvRes.Ration)}/{s.rationCost})，请前往炊事房烹制口粮！";
                return false;
            }
            reason = null;
            return true;
        }

        public bool TryConsumeCityRunEntryCost(int zoneIdx, int threatTier, out string reason)
        {
            if (!CanStartCityRun(zoneIdx, threatTier, out reason)) return false;
            CitySiteDef s = CitySites[zoneIdx];
            DieselFuel = Mathf.Max(0, DieselFuel - 1);
            Add(SurvRes.Ration, -s.rationCost, false);
            SelectedCityThreatTier = Mathf.Clamp(threatTier, 0, 2);
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        // =====================================================================
        // 综合战车属性计算（底盘改装 + 主角车长装备/天赋 + 英雄副驾阵营联动）
        // =====================================================================
        public int TotalTruckModLevel
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < 4; i++) sum += TruckChassisLvs[i];
                for (int i = 0; i < 3; i++) sum += TruckTurretLvs[i];
                sum += TruckSideWeaponLvs[1] + TruckSideWeaponLvs[2] + TruckRearMineLv;
                return sum;
            }
        }

        public string ActiveTruckBodySpriteKey
        {
            get
            {
                int lv = TotalTruckModLevel;
                if (lv >= 24) return "truck_tier4";
                if (lv >= 16) return "truck_tier3";
                if (lv >= 8) return "truck_tier2";
                return "truck_active";
            }
        }

        public string ActiveTruckBackSpriteKey
        {
            get
            {
                int lv = TotalTruckModLevel;
                if (lv >= 16) return "truck_tier3_back";
                if (lv >= 8) return "truck_tier2_back";
                return "truck_active_back";
            }
        }

        public static string GetTruckPaintName(TruckPaintSkin skin)
        {
            switch (skin)
            {
                case TruckPaintSkin.HazardYellow: return "警戒明黄";
                case TruckPaintSkin.ArcticAqua: return "清溪青蓝";
                case TruckPaintSkin.CrimsonGuard: return "烈焰猩红";
                case TruckPaintSkin.ForestRanger: return "山林青绿";
                default: return "救援橙红";
            }
        }

        public static Color GetTruckPaintPrimaryColor(TruckPaintSkin skin)
        {
            switch (skin)
            {
                case TruckPaintSkin.HazardYellow: return new Color32(248, 198, 42, 255);
                case TruckPaintSkin.ArcticAqua:   return new Color32(68, 196, 224, 255);
                case TruckPaintSkin.CrimsonGuard: return new Color32(236, 68, 68, 255);
                case TruckPaintSkin.ForestRanger: return new Color32(94, 202, 108, 255);
                default:                          return new Color32(242, 98, 42, 255);
            }
        }

        public static Color GetTruckPaintPreviewTint(TruckPaintSkin skin)
        {
            switch (skin)
            {
                case TruckPaintSkin.HazardYellow: return new Color32(255, 244, 192, 255);
                case TruckPaintSkin.ArcticAqua:   return new Color32(182, 240, 255, 255);
                case TruckPaintSkin.CrimsonGuard: return new Color32(255, 192, 190, 255);
                case TruckPaintSkin.ForestRanger: return new Color32(198, 248, 204, 255);
                default:                          return new Color32(255, 206, 178, 255);
            }
        }

        public static int GetTruckPaintUnlockModLv(TruckPaintSkin skin)
        {
            switch (skin)
            {
                case TruckPaintSkin.RescueOrange: return 1;
                case TruckPaintSkin.HazardYellow: return 1;
                case TruckPaintSkin.ArcticAqua:   return 6;
                case TruckPaintSkin.CrimsonGuard: return 10;
                case TruckPaintSkin.ForestRanger: return 16;
                default: return 1;
            }
        }

        public bool IsTruckPaintUnlocked(TruckPaintSkin skin)
        {
            return TotalTruckModLevel >= GetTruckPaintUnlockModLv(skin);
        }

        public bool TrySelectTruckPaint(TruckPaintSkin skin, out string msg)
        {
            int req = GetTruckPaintUnlockModLv(skin);
            if (TotalTruckModLevel < req)
            {
                msg = $"【{GetTruckPaintName(skin)}】需总改装达到 Lv.{req} 解锁（当前 Lv.{TotalTruckModLevel}）";
                return false;
            }
            SelectedTruckPaint = skin;
            msg = $"战车配色已切换为【{GetTruckPaintName(skin)}】！";
            OnWarTruckOrLeaderChanged?.Invoke();
            return true;
        }

        public HeroSpec GetActiveCoDriverHero()
        {
            EnsureCoDriverValid();
            return !string.IsNullOrEmpty(CoDriverHeroId) ? FindHero(CoDriverHeroId) : null;
        }

        public void EnsureCoDriverValid()
        {
            HeroSpec cur = !string.IsNullOrEmpty(CoDriverHeroId) ? FindHero(CoDriverHeroId) : null;
            if (cur != null && cur.unlocked) return;
            HeroSpec best = null;
            for (int i = 0; i < Heroes.Count; i++)
            {
                if (Heroes[i].unlocked && (best == null || Heroes[i].CombatPower > best.CombatPower))
                    best = Heroes[i];
            }
            CoDriverHeroId = best != null ? best.id : "";
        }

        // --- 英雄副驾：三大阵营统一折算公式（按 品质 × 星级 × 等级 × 面板属性 自动换算！） ---
        public static float GetHeroCoDriverScale(HeroSpec h)
        {
            if (h == null) return 0f;
            float q = h.rarity == HeroRarity.Legendary ? 1.60f : (h.rarity == HeroRarity.Epic ? 1.28f : 1.00f);
            float g = 1f + h.star * 0.18f + Mathf.Max(0, h.level - 1) * 0.012f;
            return q * g;
        }

        public static int GetHeroCoDriverBonusHp(HeroSpec h)
        {
            if (h == null) return 0;
            int arm = h.baseArmor + Mathf.Max(0, h.level - 1) * 3;
            return Mathf.RoundToInt(h.MaxHp * 0.36f + arm * 0.85f);
        }

        public static int GetHeroCoDriverSubGunDps(HeroSpec h)
        {
            if (h == null) return 0;
            return Mathf.RoundToInt(h.Attack * 0.92f + h.SkillPower * 0.62f);
        }

        /// <summary>铁卫团：圈内驻守免伤比例 (0..0.52)</summary>
        public static float GetCoDriverZoneDamageReduce(HeroSpec h)
        {
            if (h == null || h.faction != HeroFaction.IronGuard) return 0f;
            return Mathf.Clamp(0.12f * GetHeroCoDriverScale(h), 0.12f, 0.52f);
        }

        /// <summary>山林盟：据点搜刮进度条提速比例 (0..0.65) 与 尾箱双倍暴击率 (0..0.50)</summary>
        public static void GetCoDriverScavengeBonuses(HeroSpec h, out float speedBonus, out float doubleLootChance)
        {
            speedBonus = 0f;
            doubleLootChance = 0f;
            if (h == null || h.faction != HeroFaction.ForestPact) return;
            float sc = GetHeroCoDriverScale(h);
            speedBonus = Mathf.Clamp(0.16f * sc, 0.16f, 0.65f);
            doubleLootChance = Mathf.Clamp(0.14f * sc, 0.14f, 0.50f);
        }

        /// <summary>废土科工：宫爆技能球增伤延时比例 (0..0.68) 与 车载机械攻速加成 (0..0.45)</summary>
        public static void GetCoDriverTechBonuses(HeroSpec h, out float orbPowerBonus, out float weaponHasteBonus)
        {
            orbPowerBonus = 0f;
            weaponHasteBonus = 0f;
            if (h == null || h.faction != HeroFaction.WasteTech) return;
            float sc = GetHeroCoDriverScale(h);
            orbPowerBonus = Mathf.Clamp(0.18f * sc, 0.18f, 0.68f);
            weaponHasteBonus = Mathf.Clamp(0.13f * sc, 0.13f, 0.45f);
        }

        public static string GetFactionCoDriverTitle(HeroFaction f)
        {
            switch (f)
            {
                case HeroFaction.IronGuard: return "铁壁死守";
                case HeroFaction.ForestPact: return "巧手快搜";
                default: return "高能超频";
            }
        }

        public static string GetHeroCoDriverBriefLine(HeroSpec h)
        {
            if (h == null) return "未指派副驾驶";
            int hp = GetHeroCoDriverBonusHp(h);
            int dps = GetHeroCoDriverSubGunDps(h);
            switch (h.faction)
            {
                case HeroFaction.IronGuard:
                    int dr = Mathf.RoundToInt(GetCoDriverZoneDamageReduce(h) * 100f);
                    return $"副驾【铁壁死守】驻圈免伤+{dr}%·震退 | 护甲+{hp} 副炮{dps}";
                case HeroFaction.ForestPact:
                    GetCoDriverScavengeBonuses(h, out float spd, out float dbl);
                    return $"副驾【巧手快搜】读条+{Mathf.RoundToInt(spd * 100f)}%·尾箱暴击{Mathf.RoundToInt(dbl * 100f)}% | 护甲+{hp}";
                default:
                    GetCoDriverTechBonuses(h, out float orb, out float hst);
                    return $"副驾【高能超频】球技+{Mathf.RoundToInt(orb * 100f)}%·射速+{Mathf.RoundToInt(hst * 100f)}% | 副炮{dps}";
            }
        }

        int GetWarTruckBonusCargo()
        {
            int cmLv = TruckChassisLvs[(int)TruckChassisSlot.CargoMagnet];
            int[] table = { 0, 0, 35, 75, 125, 185, 255 };
            int chassisCargo = table[Mathf.Clamp(cmLv, 1, MaxTruckSlotLv)];
            int talentCargo = LeaderTalentLvs[2] * 12;
            return chassisCargo + talentCargo;
        }

        int GetWarTruckBonusHp()
        {
            int armLv = TruckChassisLvs[(int)TruckChassisSlot.BodyArmor];
            int[] table = { 0, 0, 190, 430, 740, 1120, 1580 };
            int chassisHp = table[Mathf.Clamp(armLv, 1, MaxTruckSlotLv)];
            int hazTier = LeaderGearTiers[(int)LeaderGearSlot.HazmatArmor];
            int[] gearHp = { 0, 120, 250, 410, 600 };
            int bootTier = LeaderGearTiers[(int)LeaderGearSlot.OffroadBoots];
            int coHp = GetHeroCoDriverBonusHp(GetActiveCoDriverHero());
            return chassisHp + gearHp[Mathf.Clamp(hazTier, 0, 4)] + bootTier * 65 + coHp;
        }

        public int LeaderHazardResistPct
        {
            get
            {
                int hazTier = LeaderGearTiers[(int)LeaderGearSlot.HazmatArmor];
                int[] hazTable = { 0, 28, 52, 78, 100 };
                int bootBonus = LeaderGearTiers[(int)LeaderGearSlot.OffroadBoots] * 5;
                return Mathf.Clamp(hazTable[Mathf.Clamp(hazTier, 0, 4)] + bootBonus, 0, 100);
            }
        }

        public int TruckBreakableBarricadeTier => Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.FrontRam], 1, MaxTruckSlotLv);

        public float TruckRamBaseDamage
        {
            get
            {
                int lv = Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.FrontRam], 1, MaxTruckSlotLv);
                float[] baseDmg = { 0f, 48f, 86f, 138f, 205f, 290f, 395f };
                float mul = 1f + LeaderTalentLvs[0] * 0.08f;
                HeroSpec co = GetActiveCoDriverHero();
                if (co != null && co.faction == HeroFaction.IronGuard)
                    mul += 0.22f;
                return baseDmg[lv] * mul;
            }
        }

        public float TruckCollisionReduceRatio
        {
            get
            {
                int ramLv = Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.FrontRam], 1, MaxTruckSlotLv);
                int bootTier = LeaderGearTiers[(int)LeaderGearSlot.OffroadBoots];
                return Mathf.Clamp((ramLv - 1) * 0.13f + bootTier * 0.06f, 0f, 0.72f);
            }
        }

        public float TruckMaxMoveSpeed
        {
            get
            {
                int engLv = Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.TurboEngine], 1, MaxTruckSlotLv);
                int bootTier = LeaderGearTiers[(int)LeaderGearSlot.OffroadBoots];
                return 4.9f + (engLv - 1) * 0.42f + bootTier * 0.18f;
            }
        }

        public bool TruckOilSlipImmune => TruckChassisLvs[(int)TruckChassisSlot.TurboEngine] >= 2;

        public float TruckNitroCooldownMax
        {
            get
            {
                int engLv = Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.TurboEngine], 1, 5);
                float cd = 8.0f - (engLv - 1) * 0.65f;
                HeroSpec co = GetActiveCoDriverHero();
                if (co != null && co.faction == HeroFaction.WasteTech) cd *= 0.85f;
                return Mathf.Max(4.2f, cd);
            }
        }

        public float TruckScavengeSpeedMultiplier
        {
            get
            {
                int cmLv = Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.CargoMagnet], 1, 5);
                float mul = 1f + (cmLv - 1) * 0.12f + LeaderTalentLvs[2] * 0.07f;
                GetCoDriverScavengeBonuses(GetActiveCoDriverHero(), out float coSpd, out _);
                return mul + coSpd;
            }
        }

        public float TruckMagnetRadius
        {
            get
            {
                int cmLv = Mathf.Clamp(TruckChassisLvs[(int)TruckChassisSlot.CargoMagnet], 1, 5);
                return 1.55f + (cmLv - 1) * 0.36f;
            }
        }

        public float LeaderCritChance
        {
            get
            {
                int gog = LeaderGearTiers[(int)LeaderGearSlot.Goggles];
                return Mathf.Clamp(0.08f + gog * 0.06f + LeaderTalentLvs[0] * 0.015f, 0.08f, 0.60f);
            }
        }

        public float MountedWeaponDamageMultiplier
        {
            get => 1f + LeaderTalentLvs[0] * 0.09f + LeaderGearTiers[(int)LeaderGearSlot.Goggles] * 0.08f;
        }

        public float MountedWeaponFireRateMultiplier
        {
            get
            {
                int glv = LeaderGearTiers[(int)LeaderGearSlot.MechGloves];
                GetCoDriverTechBonuses(GetActiveCoDriverHero(), out _, out float coHaste);
                return 1f + glv * 0.08f + coHaste;
            }
        }

        public float SkillOrbPowerMultiplier
        {
            get
            {
                GetCoDriverTechBonuses(GetActiveCoDriverHero(), out float coOrb, out _);
                return 1f + LeaderTalentLvs[1] * 0.10f + coOrb;
            }
        }

        public float SkillOrbDurationMultiplier
        {
            get
            {
                int glv = LeaderGearTiers[(int)LeaderGearSlot.MechGloves];
                GetCoDriverTechBonuses(GetActiveCoDriverHero(), out float coOrb, out _);
                return 1f + glv * 0.09f + LeaderTalentLvs[1] * 0.06f + coOrb * 0.5f;
            }
        }

        public float VaultBonusDropChance
        {
            get
            {
                int scan = LeaderGearTiers[(int)LeaderGearSlot.RadarScanner];
                GetCoDriverScavengeBonuses(GetActiveCoDriverHero(), out _, out float coDbl);
                return Mathf.Clamp(scan * 0.11f + LeaderTalentLvs[2] * 0.04f + coDbl, 0f, 0.85f);
            }
        }

        public int WarTruckTotalPowerScore
        {
            get
            {
                int score = Mathf.RoundToInt(TruckMaxHp * 0.55f + TruckRamBaseDamage * 3.2f + TotalTruckModLevel * 65f);
                for (int i = 0; i < 6; i++) score += LeaderGearTiers[i] * 95;
                for (int i = 0; i < 3; i++) score += LeaderTalentLvs[i] * 55;
                HeroSpec co = GetActiveCoDriverHero();
                if (co != null) score += Mathf.RoundToInt(co.CombatPower * 0.28f);
                return score;
            }
        }

        // =====================================================================
        // 升级消耗表与升级动作（底盘、武器挂点、主角6装具、主角3天赋树）
        // =====================================================================
        public static string GetChassisSlotName(TruckChassisSlot s)
        {
            switch (s)
            {
                case TruckChassisSlot.FrontRam: return "前置破障铲";
                case TruckChassisSlot.BodyArmor: return "复合防爆装甲";
                case TruckChassisSlot.TurboEngine: return "越野涡轮引擎";
                default: return "电磁扩容货斗";
            }
        }

        public static string GetChassisSlotIconKey(TruckChassisSlot s)
        {
            switch (s)
            {
                case TruckChassisSlot.FrontRam: return "mod_ram_sawroller";
                case TruckChassisSlot.BodyArmor: return "ico_armor";
                case TruckChassisSlot.TurboEngine: return "ico_skill_overdrive";
                default: return "orb_mega_magnet";
            }
        }

        public string GetChassisSlotDesc(TruckChassisSlot s)
        {
            int lv = TruckChassisLvs[(int)s];
            switch (s)
            {
                case TruckChassisSlot.FrontRam:
                    return $"冲撞伤害 {Mathf.RoundToInt(TruckRamBaseDamage)} · 可撞碎 {lv} 阶路障";
                case TruckChassisSlot.BodyArmor:
                    return $"战车总耐久 {TruckMaxHp} · 减免碰撞与爆炸损血";
                case TruckChassisSlot.TurboEngine:
                    return $"极速 {TruckMaxMoveSpeed:0.0} · {(lv >= 2 ? "免疫机油打滑" : "Lv.2免疫机油")} · 氮气CD {TruckNitroCooldownMax:0.0}s";
                default:
                    return $"载重上限 {TruckMaxCargo} · 搜刮读条 +{Mathf.RoundToInt((TruckScavengeSpeedMultiplier - 1f) * 100f)}%";
            }
        }

        public CostPair[] GetChassisUpgradeCosts(TruckChassisSlot s, out int coinCost)
        {
            int lv = TruckChassisLvs[(int)s];
            coinCost = 180 + lv * 220;
            if (lv >= MaxTruckSlotLv) return Array.Empty<CostPair>();
            switch (s)
            {
                case TruckChassisSlot.FrontRam:
                    return lv == 1 ? new[] { new CostPair(SurvRes.Scrap, 12), new CostPair(SurvRes.Nails, 4) }
                         : lv == 2 ? new[] { new CostPair(SurvRes.IronIngot, 3), new CostPair(SurvRes.Blueprint, 2) }
                         : lv == 3 ? new[] { new CostPair(SurvRes.IronBeam, 3), new CostPair(SurvRes.Parts, 4), new CostPair(SurvRes.Blueprint, 3) }
                                   : new[] { new CostPair(SurvRes.MetalPipe, 4), new CostPair(SurvRes.Blueprint, 5), new CostPair(SurvRes.MutantChip, 3) };
                case TruckChassisSlot.BodyArmor:
                    return lv == 1 ? new[] { new CostPair(SurvRes.Plank, 10), new CostPair(SurvRes.Scrap, 10) }
                         : lv == 2 ? new[] { new CostPair(SurvRes.IronIngot, 3), new CostPair(SurvRes.Nails, 6) }
                         : lv == 3 ? new[] { new CostPair(SurvRes.IronBeam, 4), new CostPair(SurvRes.Blueprint, 3) }
                                   : new[] { new CostPair(SurvRes.PlateArmor, 1), new CostPair(SurvRes.Blueprint, 5), new CostPair(SurvRes.MutantChip, 3) };
                case TruckChassisSlot.TurboEngine:
                    return lv == 1 ? new[] { new CostPair(SurvRes.Scrap, 10), new CostPair(SurvRes.Parts, 2) }
                         : lv == 2 ? new[] { new CostPair(SurvRes.Parts, 5), new CostPair(SurvRes.IronIngot, 2) }
                         : lv == 3 ? new[] { new CostPair(SurvRes.MetalPipe, 3), new CostPair(SurvRes.Parts, 7), new CostPair(SurvRes.MutantChip, 2) }
                                   : new[] { new CostPair(SurvRes.MetalPipe, 5), new CostPair(SurvRes.Blueprint, 4), new CostPair(SurvRes.MutantChip, 4) };
                default:
                    return lv == 1 ? new[] { new CostPair(SurvRes.Plank, 12), new CostPair(SurvRes.Cloth, 8) }
                         : lv == 2 ? new[] { new CostPair(SurvRes.IronBeam, 2), new CostPair(SurvRes.Parts, 3) }
                         : lv == 3 ? new[] { new CostPair(SurvRes.Parts, 6), new CostPair(SurvRes.Blueprint, 3) }
                                   : new[] { new CostPair(SurvRes.MetalPipe, 4), new CostPair(SurvRes.Blueprint, 5), new CostPair(SurvRes.MutantChip, 3) };
            }
        }

        public bool TryUpgradeTruckChassis(TruckChassisSlot s, out string msg)
        {
            int idx = (int)s;
            if (TruckChassisLvs[idx] >= MaxTruckSlotLv) { msg = "该底盘部件已升至满阶"; return false; }
            CostPair[] costs = GetChassisUpgradeCosts(s, out int coinCost);
            if (Coins < coinCost) { msg = $"铜币不足（需 {coinCost}）"; return false; }
            if (!CanAfford(costs)) { msg = "改装所需材料不足，可前往工坊生产或进城搜刮"; return false; }
            Coins -= coinCost;
            Pay(costs);
            TruckChassisLvs[idx]++;
            TruckModsTotal++;
            DailyUpgradesDone++;
            msg = $"【{GetChassisSlotName(s)}】升至 Lv.{TruckChassisLvs[idx]}！战车评分为 {WarTruckTotalPowerScore}";
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        // --- 车载武器挂点解锁与升阶 ---
        public static string GetTurretName(TruckTurretType t)
        {
            switch (t)
            {
                case TruckTurretType.TwinMg: return "双联重机枪塔";
                case TruckTurretType.RotaryGrenade: return "加特林榴弹巢";
                default: return "特斯拉电弧塔";
            }
        }

        public static string GetTurretIconKey(TruckTurretType t)
        {
            switch (t)
            {
                case TruckTurretType.TwinMg: return "mod_turret_mg";
                case TruckTurretType.RotaryGrenade: return "mod_turret_grenade";
                default: return "mod_turret_tesla";
            }
        }

        public CostPair[] GetTurretUpgradeCosts(TruckTurretType t, out int coinCost)
        {
            int lv = TruckTurretLvs[(int)t];
            coinCost = 220 + lv * 240;
            if (lv >= MaxTruckSlotLv) return Array.Empty<CostPair>();
            if (lv == 0)
            {
                if (t == TruckTurretType.RotaryGrenade)
                    return new[] { new CostPair(SurvRes.Scrap, 16), new CostPair(SurvRes.Parts, 4), new CostPair(SurvRes.Blueprint, 2) };
                return new[] { new CostPair(SurvRes.Parts, 8), new CostPair(SurvRes.Blueprint, 3), new CostPair(SurvRes.MutantChip, 2) };
            }
            return new[]
            {
                new CostPair(SurvRes.Scrap, 10 + lv * 6),
                new CostPair(SurvRes.Parts, 2 + lv * 2),
                new CostPair(SurvRes.MutantChip, Mathf.Max(1, lv)),
            };
        }

        public bool TryUpgradeOrEquipTurret(TruckTurretType t, bool upgradeOnly, out string msg)
        {
            int idx = (int)t;
            int lv = TruckTurretLvs[idx];
            if (!upgradeOnly && lv > 0 && EquippedTurret != t)
            {
                EquippedTurret = t;
                msg = $"车顶已换装【{GetTurretName(t)} Lv.{lv}】";
                OnWarTruckOrLeaderChanged?.Invoke();
                return true;
            }
            if (lv >= MaxTruckSlotLv) { msg = "该炮塔已满阶"; return false; }
            CostPair[] costs = GetTurretUpgradeCosts(t, out int coinCost);
            if (Coins < coinCost || !CanAfford(costs)) { msg = "解锁/升阶炮塔材料或铜币不足"; return false; }
            Coins -= coinCost;
            Pay(costs);
            TruckTurretLvs[idx]++;
            EquippedTurret = t;
            TruckModsTotal++;
            DailyUpgradesDone++;
            msg = $"【{GetTurretName(t)}】{(lv == 0 ? "成功研发并挂载" : $"升至 Lv.{TruckTurretLvs[idx]}")}！";
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        public static string GetSideWeaponName(TruckSideWeaponType w)
        {
            if (w == TruckSideWeaponType.Buzzsaw) return "外伸碎尸圆锯盘";
            if (w == TruckSideWeaponType.Flamethrower) return "侧舷烈焰喷射器";
            return "未挂载侧武";
        }

        public static string GetSideWeaponIconKey(TruckSideWeaponType w)
        {
            return w == TruckSideWeaponType.Flamethrower ? "mod_side_flame" : "mod_side_saw";
        }

        public CostPair[] GetSideWeaponUpgradeCosts(TruckSideWeaponType w, out int coinCost)
        {
            int lv = TruckSideWeaponLvs[(int)w];
            coinCost = 240 + lv * 240;
            if (lv >= MaxTruckSlotLv) return Array.Empty<CostPair>();
            if (lv == 0)
            {
                return w == TruckSideWeaponType.Buzzsaw
                    ? new[] { new CostPair(SurvRes.Scrap, 14), new CostPair(SurvRes.Nails, 6), new CostPair(SurvRes.Blueprint, 1) }
                    : new[] { new CostPair(SurvRes.Parts, 5), new CostPair(SurvRes.IronIngot, 3), new CostPair(SurvRes.MutantChip, 2) };
            }
            return new[]
            {
                new CostPair(SurvRes.Scrap, 12 + lv * 5),
                new CostPair(SurvRes.Nails, 4 + lv * 2),
                new CostPair(SurvRes.MutantChip, Mathf.Max(1, lv)),
            };
        }

        public bool TryUpgradeOrEquipSideWeapon(TruckSideWeaponType w, bool upgradeOnly, out string msg)
        {
            if (w == TruckSideWeaponType.None) { msg = ""; return false; }
            int idx = (int)w;
            int lv = TruckSideWeaponLvs[idx];
            if (!upgradeOnly && lv > 0 && EquippedSideWeapon != w)
            {
                EquippedSideWeapon = w;
                msg = $"侧翼已换装【{GetSideWeaponName(w)} Lv.{lv}】";
                OnWarTruckOrLeaderChanged?.Invoke();
                return true;
            }
            if (lv >= MaxTruckSlotLv) { msg = "该侧翼武器已满阶"; return false; }
            CostPair[] costs = GetSideWeaponUpgradeCosts(w, out int coinCost);
            if (Coins < coinCost || !CanAfford(costs)) { msg = "侧翼武器材料或铜币不足"; return false; }
            Coins -= coinCost;
            Pay(costs);
            TruckSideWeaponLvs[idx]++;
            EquippedSideWeapon = w;
            TruckModsTotal++;
            DailyUpgradesDone++;
            msg = $"【{GetSideWeaponName(w)}】{(lv == 0 ? "成功挂载至车身两侧" : $"升至 Lv.{TruckSideWeaponLvs[idx]}")}！";
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        public CostPair[] GetRearMineUpgradeCosts(out int coinCost)
        {
            coinCost = 260 + TruckRearMineLv * 250;
            if (TruckRearMineLv >= MaxTruckSlotLv) return Array.Empty<CostPair>();
            if (TruckRearMineLv == 0)
                return new[] { new CostPair(SurvRes.Parts, 4), new CostPair(SurvRes.Scrap, 14), new CostPair(SurvRes.MutantChip, 1) };
            return new[] { new CostPair(SurvRes.Parts, 3 + TruckRearMineLv * 2), new CostPair(SurvRes.MutantChip, TruckRearMineLv + 1) };
        }

        public bool TryUpgradeRearMine(out string msg)
        {
            if (TruckRearMineLv >= MaxTruckSlotLv) { msg = "车尾感应地雷已满阶"; return false; }
            CostPair[] costs = GetRearMineUpgradeCosts(out int coinCost);
            if (Coins < coinCost || !CanAfford(costs)) { msg = "研发车尾地雷材料或铜币不足"; return false; }
            Coins -= coinCost;
            Pay(costs);
            TruckRearMineLv++;
            EquippedRearGadget = TruckRearGadgetType.ProximityMine;
            TruckModsTotal++;
            DailyUpgradesDone++;
            msg = $"【车尾感应阔剑雷】{(TruckRearMineLv == 1 ? "已激活自动布雷" : $"升至 Lv.{TruckRearMineLv}")}！";
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        // --- 主角车长 6 部位装具打造（直接消耗营地裁缝坊/锻造坊/草药坊成品，打通经济闭环！） ---
        public static string GetLeaderGearName(LeaderGearSlot s, int tier)
        {
            string prefix = tier <= 1 ? "制式" : (tier == 2 ? "精锻" : (tier == 3 ? "重装" : "传奇"));
            switch (s)
            {
                case LeaderGearSlot.Goggles: return prefix + "战术护目镜";
                case LeaderGearSlot.HazmatArmor: return prefix + "防化重装服";
                case LeaderGearSlot.MechGloves: return prefix + "液压驾驶手套";
                case LeaderGearSlot.OffroadBoots: return prefix + "越野尖刺战靴";
                case LeaderGearSlot.TacticalBelt: return prefix + "车长战术腰带";
                default: return prefix + "改装探测电台";
            }
        }

        public static string GetLeaderGearIconKey(LeaderGearSlot s)
        {
            switch (s)
            {
                case LeaderGearSlot.Goggles: return "ico_ldr_goggles";
                case LeaderGearSlot.HazmatArmor: return "ico_ldr_hazmat";
                case LeaderGearSlot.MechGloves: return "ico_ldr_gloves";
                case LeaderGearSlot.OffroadBoots: return "ico_ldr_boots";
                case LeaderGearSlot.TacticalBelt: return "ico_ldr_belt";
                default: return "ico_ldr_scanner";
            }
        }

        public string GetLeaderGearStatLine(LeaderGearSlot s)
        {
            int t = LeaderGearTiers[(int)s];
            int showT = Mathf.Max(1, t);
            string tag = t == 0 ? "(待打造) " : "";
            switch (s)
            {
                case LeaderGearSlot.Goggles: return $"{tag}暴击+{showT * 6}% · 车载伤害+{showT * 8}%";
                case LeaderGearSlot.HazmatArmor:
                    int[] hp = { 0, 120, 250, 410, 600 };
                    int[] hz = { 0, 28, 52, 78, 100 };
                    return $"{tag}装甲+{hp[showT]} · 毒雾抗性+{hz[showT]}%";
                case LeaderGearSlot.MechGloves: return $"{tag}攻速+{showT * 8}% · 技能球时长+{showT * 9}%";
                case LeaderGearSlot.OffroadBoots: return $"{tag}装甲+{showT * 65} · 碰撞减伤+{showT * 6}%";
                case LeaderGearSlot.TacticalBelt: return $"{tag}车长绝技威力+{showT * 22}% · CD缩短";
                default: return $"{tag}金库尾箱额外掉率+{showT * 11}%";
            }
        }

        public CostPair[] GetLeaderGearUpgradeCosts(LeaderGearSlot s, out int coinCost)
        {
            int cur = LeaderGearTiers[(int)s];
            int next = cur + 1;
            coinCost = 140 + cur * 190;
            if (cur >= MaxLeaderGearTier) return Array.Empty<CostPair>();
            switch (s)
            {
                case LeaderGearSlot.Goggles:
                    return next == 1 ? new[] { new CostPair(SurvRes.Scrap, 8), new CostPair(SurvRes.Parts, 2) }
                         : next == 2 ? new[] { new CostPair(SurvRes.Parts, 4), new CostPair(SurvRes.Nails, 4) }
                         : next == 3 ? new[] { new CostPair(SurvRes.Parts, 7), new CostPair(SurvRes.IronIngot, 2) }
                                     : new[] { new CostPair(SurvRes.Parts, 10), new CostPair(SurvRes.MutantChip, 3) };
                case LeaderGearSlot.HazmatArmor:
                    // 直接对接裁缝防具坊 + 山林草药坊产线！
                    return next == 1 ? new[] { new CostPair(SurvRes.LinenShirt, 2), new CostPair(SurvRes.HerbPoultice, 1) }
                         : next == 2 ? new[] { new CostPair(SurvRes.LinenShirt, 3), new CostPair(SurvRes.WarmTea, 2) }
                         : next == 3 ? new[] { new CostPair(SurvRes.FurCoat, 2), new CostPair(SurvRes.MedKit, 1) }
                                     : new[] { new CostPair(SurvRes.PlateArmor, 1), new CostPair(SurvRes.MedKit, 2) };
                case LeaderGearSlot.MechGloves:
                    return next == 1 ? new[] { new CostPair(SurvRes.Cloth, 6), new CostPair(SurvRes.Nails, 3) }
                         : next == 2 ? new[] { new CostPair(SurvRes.LinenShirt, 2), new CostPair(SurvRes.IronIngot, 2) }
                         : next == 3 ? new[] { new CostPair(SurvRes.Pelt, 4), new CostPair(SurvRes.MetalPipe, 2) }
                                     : new[] { new CostPair(SurvRes.FurCoat, 1), new CostPair(SurvRes.MutantChip, 3) };
                case LeaderGearSlot.OffroadBoots:
                    return next == 1 ? new[] { new CostPair(SurvRes.Cloth, 6), new CostPair(SurvRes.Scrap, 6) }
                         : next == 2 ? new[] { new CostPair(SurvRes.LeatherBoots, 1), new CostPair(SurvRes.Nails, 4) }
                         : next == 3 ? new[] { new CostPair(SurvRes.LeatherBoots, 2), new CostPair(SurvRes.IronIngot, 2) }
                                     : new[] { new CostPair(SurvRes.LeatherBoots, 3), new CostPair(SurvRes.MutantChip, 3) };
                case LeaderGearSlot.TacticalBelt:
                    return next == 1 ? new[] { new CostPair(SurvRes.Cloth, 5), new CostPair(SurvRes.Nails, 3) }
                         : next == 2 ? new[] { new CostPair(SurvRes.Pelt, 3), new CostPair(SurvRes.Parts, 3) }
                         : next == 3 ? new[] { new CostPair(SurvRes.MetalPipe, 2), new CostPair(SurvRes.Parts, 5) }
                                     : new[] { new CostPair(SurvRes.MetalPipe, 4), new CostPair(SurvRes.MutantChip, 3) };
                default:
                    return next == 1 ? new[] { new CostPair(SurvRes.Parts, 2), new CostPair(SurvRes.Scrap, 8) }
                         : next == 2 ? new[] { new CostPair(SurvRes.Parts, 4), new CostPair(SurvRes.Blueprint, 1) }
                         : next == 3 ? new[] { new CostPair(SurvRes.Parts, 7), new CostPair(SurvRes.Blueprint, 2) }
                                     : new[] { new CostPair(SurvRes.Parts, 10), new CostPair(SurvRes.Blueprint, 4), new CostPair(SurvRes.MutantChip, 2) };
            }
        }

        public bool TryUpgradeLeaderGear(LeaderGearSlot s, out string msg)
        {
            int idx = (int)s;
            if (LeaderGearTiers[idx] >= MaxLeaderGearTier) { msg = "该部位特战装具已升至传奇满阶"; return false; }
            CostPair[] costs = GetLeaderGearUpgradeCosts(s, out int coinCost);
            if (Coins < coinCost) { msg = $"铜币不足（需 {coinCost}）"; return false; }
            if (!CanAfford(costs)) { msg = "缺少工坊防具或零件，可前往裁缝/锻造/草药坊生产"; return false; }
            Coins -= coinCost;
            Pay(costs);
            LeaderGearTiers[idx]++;
            int newTier = LeaderGearTiers[idx];

            // 打造特战装具时同步联动主角对应骨骼部位外观进阶（若玩家尚未手动锁定更高等级混搭）
            OutfitTier mappedVisual = newTier >= 2 ? OutfitTier.Armored : OutfitTier.Reinforced;
            PuppetEquipSlot targetVisualSlot = PuppetEquipSlot.BodyArmor;
            switch (s)
            {
                case LeaderGearSlot.Goggles:
                    targetVisualSlot = PuppetEquipSlot.Headgear;
                    break;
                case LeaderGearSlot.HazmatArmor:
                case LeaderGearSlot.MechGloves:
                    targetVisualSlot = PuppetEquipSlot.BodyArmor;
                    break;
                case LeaderGearSlot.OffroadBoots:
                    targetVisualSlot = PuppetEquipSlot.LegsBoots;
                    break;
                default:
                    targetVisualSlot = PuppetEquipSlot.WeaponTool;
                    break;
            }
            if (mappedVisual > ActiveLeaderLoadout.GetSlot(targetVisualSlot))
            {
                ActiveLeaderLoadout.SetSlot(targetVisualSlot, mappedVisual);
                OnLeaderOutfitChanged?.Invoke();
            }

            LeaderGearForgedTotal++;
            DailyUpgradesDone++;
            msg = $"车长穿戴【{GetLeaderGearName(s, newTier)}】！外观同步进阶 · 毒雾抗性 {LeaderHazardResistPct}%";
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        // --- 主角三大车长天赋树 ---
        public static string GetLeaderTalentName(int branch)
        {
            if (branch == 0) return "重装火力系";
            if (branch == 1) return "宫爆球技系";
            return "搜刮大亨系";
        }

        public string GetLeaderTalentDesc(int branch)
        {
            int lv = LeaderTalentLvs[Mathf.Clamp(branch, 0, 2)];
            if (branch == 0) return $"车载伤害 +{lv * 9}% · 暴击 +{lv * 1.5f:0.#}%";
            if (branch == 1) return $"技能球威力+{lv * 10}% · 吃球回装甲+{2f + lv * 0.6f:0.#}%";
            return $"搜刮提速 +{lv * 7}% · 载重 +{lv * 12} · 掉宝+{lv * 4}%";
        }

        public void GetLeaderTalentCost(int branch, out int chipCost, out int coinCost)
        {
            int lv = LeaderTalentLvs[Mathf.Clamp(branch, 0, 2)];
            chipCost = 1 + lv / 2;
            coinCost = 150 + lv * 120;
        }

        public bool TryUpgradeLeaderTalent(int branch, out string msg)
        {
            branch = Mathf.Clamp(branch, 0, 2);
            if (LeaderTalentLvs[branch] >= MaxLeaderTalentLv) { msg = "该系车长天赋已点满"; return false; }
            GetLeaderTalentCost(branch, out int chips, out int coins);
            if (Get(SurvRes.MutantChip) < chips) { msg = $"战术芯片不足（需 {chips}，进城搜刮金库或击败尸王产出）"; return false; }
            if (Coins < coins) { msg = $"铜币不足（需 {coins}）"; return false; }
            Coins -= coins;
            Add(SurvRes.MutantChip, -chips);
            LeaderTalentLvs[branch]++;
            DailyUpgradesDone++;
            msg = $"【{GetLeaderTalentName(branch)}】提升至 Lv.{LeaderTalentLvs[branch]}！";
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        public static string GetLeaderSkillName(LeaderActiveSkillId id)
        {
            switch (id)
            {
                case LeaderActiveSkillId.ThermobaricGrenade: return "温压集束雷";
                case LeaderActiveSkillId.NanoRepairWrench: return "纳米修车扳手";
                default: return "全弹超载号角";
            }
        }

        public static string GetLeaderSkillIconKey(LeaderActiveSkillId id)
        {
            switch (id)
            {
                case LeaderActiveSkillId.ThermobaricGrenade: return "ico_skill_thermobaric";
                case LeaderActiveSkillId.NanoRepairWrench: return "ico_skill_nanowrench";
                default: return "ico_skill_overdrive";
            }
        }

        public static string GetLeaderSkillShortDesc(LeaderActiveSkillId id)
        {
            switch (id)
            {
                case LeaderActiveSkillId.ThermobaricGrenade: return "向尸群密集处投掷3枚温压爆破弹，大范围高伤清圈";
                case LeaderActiveSkillId.NanoRepairWrench: return "瞬间修复战车32%+装甲并震飞近身尸群（硬扛抢尾箱神技）";
                default: return "6秒内全车载武器射速翻倍且车速提升30%";
            }
        }

        public float LeaderActiveSkillCooldownMax
        {
            get
            {
                float baseCd = SelectedLeaderSkill == LeaderActiveSkillId.ThermobaricGrenade ? 10.5f
                             : SelectedLeaderSkill == LeaderActiveSkillId.NanoRepairWrench ? 13.5f : 12.5f;
                int belt = LeaderGearTiers[(int)LeaderGearSlot.TacticalBelt];
                return Mathf.Max(6.5f, baseCd - belt * 0.8f);
            }
        }

        public float LeaderActiveSkillPowerScale => 1f + LeaderGearTiers[(int)LeaderGearSlot.TacticalBelt] * 0.22f + LeaderTalentLvs[0] * 0.08f;

        // --- 宫爆老奶奶式技能球元数据 ---
        public static string GetSkillOrbName(CitySkillOrbKind k)
        {
            switch (k)
            {
                case CitySkillOrbKind.TeslaStorm: return "高压磁暴电网";
                case CitySkillOrbKind.RicochetSaw: return "暴走弹射飞锯";
                case CitySkillOrbKind.HellfireTrail: return "地狱火漂移墙";
                case CitySkillOrbKind.CryoNova: return "液氮急冻碎冰";
                case CitySkillOrbKind.GoldDozer: return "黄金无敌推土铲";
                case CitySkillOrbKind.DroneBarrage: return "导弹地毯洗地";
                case CitySkillOrbKind.GravityVortex: return "引力黑洞聚怪";
                default: return "超距磁吸快修";
            }
        }

        public static string GetSkillOrbSpriteKey(CitySkillOrbKind k)
        {
            switch (k)
            {
                case CitySkillOrbKind.TeslaStorm: return "orb_tesla_storm";
                case CitySkillOrbKind.RicochetSaw: return "orb_ricochet_saw";
                case CitySkillOrbKind.HellfireTrail: return "orb_hellfire_trail";
                case CitySkillOrbKind.CryoNova: return "orb_cryo_nova";
                case CitySkillOrbKind.GoldDozer: return "orb_gold_dozer";
                case CitySkillOrbKind.DroneBarrage: return "orb_drone_barrage";
                case CitySkillOrbKind.GravityVortex: return "orb_gravity_vortex";
                default: return "orb_mega_magnet";
            }
        }
    }
}
