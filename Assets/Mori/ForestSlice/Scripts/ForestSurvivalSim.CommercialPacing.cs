using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 渐进解锁功能门控 ID（杜绝 t=0s 全屏裸奔与未解锁红点轰炸）。
    /// </summary>
    public enum FeatureGateId
    {
        Build = 0,            // t=0s 开放
        Orders = 1,           // 建好炊事房 (~2.5m)
        Delegation = 2,       // 建好1号民居 (~3.5m)
        Battle = 3,           // 完成首单居民订单 (~4.5m)
        HeroGrowth = 4,       // 与迎击同步开放 (~4.5m)
        Bag = 5,              // 修复短波电台 / CampLv>=3 (~6.5m)
        RadioGacha = 6,       // 修复短波电台 / CampLv>=3 (~6.5m)
        WarGarage = 7,        // 修复末日武装皮卡 / CampLv>=3 (~8.0m)
        CityScavenge = 8,     // 修复末日武装皮卡即可首闯 Zone 0 (~8.5m!)
        Fishing = 9,          // 建好河畔钓鱼台 / CampLv>=4 (~13m)
        DailyAndSevenDay = 10,// 完成前10步新手或 CampLv>=4 (~14m)
        BadgeEnhance = 11,    // CampLv>=6 解锁徽章精炼（英雄勋章长线耗口）
    }

    public struct DailyTaskInfo
    {
        public int index;
        public string title;
        public int cur;
        public int target;
        public int activityPts;
        public bool claimed;
        public bool canClaim;
        public ForestSurvivalSim.QuestActionKind jumpAction;
    }

    public struct SevenDayGoalInfo
    {
        public int index;
        public int day; // 1..7
        public string title;
        public string rewardLabel;
        public int cur;
        public int target;
        public bool dayUnlocked;
        public bool claimed;
        public bool canClaim;
        public ForestSurvivalSim.QuestActionKind jumpAction;
    }

    public struct FishMarketOfferInfo
    {
        public int index;
        public string title;
        public int fishCost;
        public string rewardLabel;
        public int boughtToday;
        public int dailyLimit;
        public bool canBuy;
    }

    public struct DefeatTipInfo
    {
        public string title;
        public string sub;
        public string ctaLabel;
        public ForestSurvivalSim.QuestActionKind jumpAction;
    }

    /// <summary>
    /// 《末日囤货狂》商业化节奏、经济闭环、45步全系统串联主线、每日活跃、真7日目标、
    /// 战车燃油/万能鱼饵轻体力、英雄勋章突破与徽章精炼、纯IAA广告配额单一真源模块。
    /// </summary>
    public sealed partial class ForestSurvivalSim
    {
        public const int CurrentPacingSchemaVersion = 2;
        public const int StoryQuestTotalSteps = 45;

        public const int MaxDieselFuel = 6;
        public const float DieselFuelRegenIntervalSec = 7200f; // 2 小时恢复 1 格战车燃油

        public const int MaxFishBait = 20;
        public const float FishBaitRegenIntervalSec = 900f;    // 15 分钟恢复 1 枚万能鱼饵

        public const int DailyCaravanTicketLimit = 2;
        public const int DailyCaravanBookLimit = 2;
        public const int DailyOrderTicketBagLimit = 2;
        public const int DailyFreeSweepLimit = 3;
        public const int MaxBadgeEnhanceLv = 10;

        public static readonly int[] DailyChestThresholds = { 20, 40, 60, 80, 100 };
        public static readonly int[] DailyAdMilestoneThresholds = { 1, 3, 6, 9 };
        public static readonly string[] CityThreatTierNames = { "普通", "精英", "极危" };
        public static readonly float[] CityThreatStatMuls = { 1.00f, 1.75f, 2.85f };
        public static readonly float[] CityThreatLootMuls = { 1.00f, 1.55f, 2.25f };

        // --- 商业化节奏与每日重置核心状态 ---
        public int PacingSchemaVersion { get; set; } = CurrentPacingSchemaVersion;
        public int LastDailyResetYmd { get; set; }
        public int AccountCreatedYmd { get; set; }
        public int LoginDayCount { get; set; } = 1;

        // 轻体力：战车燃油 & 万能鱼饵
        public int DieselFuel { get; set; } = MaxDieselFuel;
        public float DieselFuelRegenSec { get; set; }
        public int FishBait { get; set; } = 15;
        public float FishBaitRegenSec { get; set; }

        // 每日限购/限次（UTC+8 零点自动重置）
        public int DailyCaravanTicketsBought { get; set; }
        public int DailyCaravanBooksBought { get; set; }
        public int DailyOrderBagsWithTicket { get; set; }
        public int DailyFreeSweepsUsed { get; set; }
        public readonly int[] DailyFishMarketBuys = new int[3];

        // 每日活跃进度与领取掩码
        public int DailyOrdersDone { get; set; }
        public int DailyCraftsDone { get; set; }
        public int DailyCityRunsDone { get; set; }
        public int DailyBattleDone { get; set; }
        public int DailyUpgradesDone { get; set; }
        public int DailyGatherActionsDone { get; set; }
        public int DailyPatrolClaimed { get; set; }
        public int DailyRadioOrTradeDone { get; set; }
        public int DailyAdsWatched { get; set; }
        public int DailyTaskClaimedMask { get; set; }
        public int DailyChestClaimedMask { get; set; }
        public int DailyAdMilestoneMask { get; set; }
        public readonly int[] DailyAdUsedByPlacement = new int[9];

        // 计时增益（在线/离线衰减）
        public float SecondBuilderSec { get; set; }
        public float WorkshopOverclockSec { get; set; }
        public float DefeatBreakthroughBuffSec { get; set; }

        // 真 7 日目标、徽章精炼（复活英雄勋章）、都市 5 区 × 3 难度阶
        public int SevenDayClaimedMask { get; set; }
        public readonly int[] BadgeEnhanceLvs = new int[6]; // 对应 TacticalBadgeId 1..6
        public readonly int[] CityZoneThreatCleared = new int[5]; // 每区已通难度数 0..3
        public int SelectedCityThreatTier { get; set; } // 0=普通, 1=精英, 2=噩梦

        // 累计任务防软锁统计
        public int HeroMedalBreakthroughsTotal { get; set; }
        public int BadgeEnhancesTotal { get; set; }
        public int TruckModsTotal { get; set; }
        public int LeaderGearForgedTotal { get; set; }
        public int FarmToolUpgradesTotal { get; set; }
        public int FishRodUpgradesTotal { get; set; }
        public int DelegatesAssignedTotal { get; set; }
        public int PatrolClaimedTotal { get; set; }

        // 待弹出的离线收益结算快照（由 Boot/HUD 读取并弹出结算窗）
        public OfflineProgressSummary PendingOfflineSummary;
        public bool HasPendingOfflineModal { get; set; }

        public event Action OnRetentionOrGoalsChanged;

        // =====================================================================
        // 1. 基础常量曲线、阶段缩放与建筑真工期只读表（根治原地越升越短 Bug）
        // =====================================================================
        public static int GetUtc8TodayYmd()
        {
            DateTime now = DateTime.UtcNow.AddHours(8);
            return now.Year * 10000 + now.Month * 100 + now.Day;
        }

        public void EnsureDailyReset(int? overrideYmd = null)
        {
            int today = overrideYmd ?? GetUtc8TodayYmd();
            if (AccountCreatedYmd <= 0) AccountCreatedYmd = today;
            if (LastDailyResetYmd == 0)
            {
                LastDailyResetYmd = today;
                LoginDayCount = Mathf.Max(1, LoginDayCount);
                return;
            }
            if (today > LastDailyResetYmd)
            {
                LastDailyResetYmd = today;
                LoginDayCount = Mathf.Clamp(LoginDayCount + 1, 1, 999);
                DailyCaravanTicketsBought = 0;
                DailyCaravanBooksBought = 0;
                DailyOrderBagsWithTicket = 0;
                DailyFreeSweepsUsed = 0;
                Array.Clear(DailyFishMarketBuys, 0, DailyFishMarketBuys.Length);
                DailyOrdersDone = 0;
                DailyCraftsDone = 0;
                DailyCityRunsDone = 0;
                DailyBattleDone = 0;
                DailyUpgradesDone = 0;
                DailyGatherActionsDone = 0;
                DailyPatrolClaimed = 0;
                DailyRadioOrTradeDone = 0;
                DailyAdsWatched = 0;
                DailyTaskClaimedMask = 0;
                DailyChestClaimedMask = 0;
                DailyAdMilestoneMask = 0;
                Array.Clear(DailyAdUsedByPlacement, 0, DailyAdUsedByPlacement.Length);
                SecondBuilderSec = 0f; // 严守零永久免费漏水：每日零点重置第2施工队
                OnRetentionOrGoalsChanged?.Invoke();
            }
        }

        /// <summary>单一真源阶段经济缩放因子（杜绝 D5 后日常/鱼市/签到沦为蚊子腿）。</summary>
        public float GetStageEconomyScale()
        {
            int s = Mathf.Max(0, HordeWaveCleared - 1);
            return 1f + 0.12f * s + 0.0014f * s * s;
        }

        /// <summary>免费秒完尾段阈值：CampLv 1..9 为 15 秒，CampLv 10+ 为 30 秒。</summary>
        public float FreeBuildFinishThresholdSec => CampLevel >= 10 ? 30f : 15f;

        public int MaxSimultaneousBuilders => SecondBuilderSec > 0f ? 2 : 1;

        public int CountConstructingNodes()
        {
            int c = 0;
            for (int i = 0; i < Nodes.Count; i++)
                if (Nodes[i].state == NodeState.Constructing) c++;
            return c;
        }

        public bool CanFreeFinishBuild(CampNode n)
        {
            if (n == null || n.state != NodeState.Constructing) return false;
            float rem = Mathf.Max(0f, n.buildDuration - n.buildTimer);
            return rem <= FreeBuildFinishThresholdSec;
        }

        /// <summary>
        /// 建筑建造与升级真工期只读表（按建筑与目标等级阶梯成长，彻底替代原地 *= BuildTimeMultiplier 覆盖）。
        /// Lv.1 新手段 5s..45s -> Lv.2 2m..8m -> Lv.3 10m..30m -> Lv.4 35m..90m -> Lv.5 2h..4h。
        /// </summary>
        public static float GetBaseBuildDurationSec(string nodeId, int targetLv)
        {
            if (targetLv <= 1)
            {
                switch (nodeId)
                {
                    case "sawmill":         return 5f;
                    case "farm_a":          return 10f;
                    case "kitchen":         return 12f;
                    case "house_1":         return 20f;
                    case "smithy":          return 25f;
                    case "radio_post":      return 30f;
                    case "relic_truck":     return 35f;
                    case "relic_well":      return 45f;
                    case "beast_ranch":     return 50f;
                    case "tailor":          return 60f;
                    case "river_dock":      return 60f;
                    case "house_2":         return 90f;
                    case "barricade":       return 90f;
                    case "watchtower":      return 120f;
                    case "relic_road_gate": return 120f;
                    case "herb_hut":        return 150f;
                    case "relic_generator": return 180f;
                    case "house_3":         return 300f;
                    default:                return 30f;
                }
            }
            if (targetLv == 2)
            {
                switch (nodeId)
                {
                    case "house_1":
                    case "warehouse":       return 120f; // 2m
                    case "farm_a":
                    case "kitchen":
                    case "relic_well":      return 180f; // 3m
                    case "heat_tower":
                    case "sawmill":
                    case "tailor":
                    case "river_dock":
                    case "beast_ranch":     return 240f; // 4m
                    case "shelter":
                    case "house_2":
                    case "barricade":
                    case "smithy":
                    case "watchtower":      return 360f; // 6m
                    default:                return 480f; // 8m
                }
            }
            if (targetLv == 3)
            {
                switch (nodeId)
                {
                    case "warehouse":
                    case "house_1":
                    case "sawmill":         return 600f;  // 10m
                    case "kitchen":
                    case "heat_tower":
                    case "tailor":
                    case "house_2":
                    case "farm_a":
                    case "beast_ranch":     return 900f;  // 15m
                    case "smithy":
                    case "herb_hut":
                    case "relic_well":      return 1200f; // 20m
                    default:                return 1800f; // 30m (shelter Lv3, house_3 Lv3, generator Lv3)
                }
            }
            if (targetLv == 4)
            {
                switch (nodeId)
                {
                    case "warehouse":
                    case "house_1":         return 2100f; // 35m
                    case "heat_tower":
                    case "farm_a":          return 3000f; // 50m
                    case "house_2":
                    case "tailor":          return 4200f; // 70m
                    default:                return 5400f; // 90m
                }
            }
            return 7200f; // Lv.5 战略级 2h
        }

        /// <summary>加工厂保底时长地板：防止后期倍率把高阶配方压缩回 1 秒。</summary>
        public static float GetRecipeMinDurationFloor(WorkshopRecipe r)
        {
            if (r == null) return 8f;
            if (r.duration >= 400f) return 180f; // T4: >= 3m
            if (r.duration >= 130f) return 60f;  // T3: >= 1m
            if (r.duration >= 40f)  return 20f;  // T2: >= 20s
            return 8f;                           // T1: >= 8s
        }

        // =====================================================================
        // 2. 渐进解锁门控 & 老存档平滑迁移（t=0s 纯净首屏 0 红点！）
        // =====================================================================
        public bool IsFeatureUnlocked(FeatureGateId gate)
        {
            switch (gate)
            {
                case FeatureGateId.Build:
                    return true;
                case FeatureGateId.Orders:
                    return GetNodeLevel("kitchen", 0) >= 1 || OrdersCompletedTotal >= 1 || CampLevel >= 2 || QuestIndex >= 3;
                case FeatureGateId.Delegation:
                    return GetNodeLevel("house_1", 0) >= 1 || DelegatesAssignedTotal >= 1 || CampLevel >= 2 || QuestIndex >= 4;
                case FeatureGateId.Battle:
                case FeatureGateId.HeroGrowth:
                    return OrdersCompletedTotal >= 1 || HordeWaveCleared >= 1 || CampLevel >= 3 || QuestIndex >= 5;
                case FeatureGateId.Bag:
                case FeatureGateId.RadioGacha:
                    return RadioRepaired || TotalRecruitPulls >= 1 || CampLevel >= 3 || QuestIndex >= 6;
                case FeatureGateId.WarGarage:
                case FeatureGateId.CityScavenge:
                    return TruckRepaired || CityRunsCompleted >= 1 || QuestIndex >= 7;
                case FeatureGateId.Fishing:
                    return HasDock || FishCaughtTotal >= 1 || CampLevel >= 4 || QuestIndex >= 10;
                case FeatureGateId.DailyAndSevenDay:
                    return CampLevel >= 4 || QuestIndex >= 10 || HordeWaveCleared >= 2 || CityRunsCompleted >= 1;
                case FeatureGateId.BadgeEnhance:
                    return CampLevel >= 6 || BadgeEnhancesTotal >= 1;
                default:
                    return true;
            }
        }

        /// <summary>车长时装穿戴门槛（杜绝 t=0s 白穿 3 阶顶配囤货王甲）。</summary>
        public bool IsLeaderOutfitTierUnlocked(OutfitTier tier)
        {
            if (tier == OutfitTier.Refugee) return true;
            int sumTiers = GetTotalLeaderGearTiers();
            if (tier == OutfitTier.Reinforced)
                return sumTiers >= 2 || CampLevel >= 6 || MaxUnlockedSkinTier >= OutfitTier.Reinforced;
            return sumTiers >= 8 || CampLevel >= 12 || MaxUnlockedSkinTier >= OutfitTier.Armored;
        }

        public int GetTotalLeaderGearTiers()
        {
            int sum = 0;
            for (int i = 0; i < LeaderGearTiers.Length; i++) sum += LeaderGearTiers[i];
            return sum;
        }

        /// <summary>战车与车长反哺迎击防线的【车队营地光环】（最高 +18% 全队生命/攻击/技强）。</summary>
        public float GetTruckCampHaloPct()
        {
            int modAboveBase = Mathf.Max(0, TotalTruckModLevel - 5);
            int gearTiers = GetTotalLeaderGearTiers();
            return Mathf.Clamp(modAboveBase * 0.002f + gearTiers * 0.003f, 0f, 0.18f);
        }

        /// <summary>战术徽章总精炼等级（消耗英雄勋章）提供的全队属性加成。</summary>
        public int GetTotalBadgeEnhanceLevels()
        {
            int sum = 0;
            for (int i = 0; i < BadgeEnhanceLvs.Length; i++) sum += BadgeEnhanceLvs[i];
            return sum;
        }

        public float GetBadgeGlobalEnhancePct()
        {
            return Mathf.Min(0.36f, GetTotalBadgeEnhanceLevels() * 0.012f);
        }

        /// <summary>老存档（v1.0.22 及以前）升级平滑迁移：不丢任何进度，并补齐新字段初始值。</summary>
        public void SyncLegacyProgression(bool fromLegacySave)
        {
            EnsureDailyReset();
            // 同步老存档 MaxClearedCityZone -> CityZoneThreatCleared
            for (int z = 0; z < CityZoneThreatCleared.Length; z++)
            {
                if (z <= MaxClearedCityZone && CityZoneThreatCleared[z] < 1)
                    CityZoneThreatCleared[z] = 1;
            }
            // 修复 RelicWell Lv2/3 读档产率未恢复的旧 Bug
            CampNode well = FindNode("relic_well");
            if (well != null && well.level >= 2)
            {
                well.prodOutCount = 3 + well.level * 2;
                well.maxStored = 10 + well.level * 8;
            }
            CampNode dock = FindNode("river_dock");
            if (dock != null && dock.level >= 2)
            {
                dock.prodOutCount = 4;
                dock.maxStored = 20;
            }
            CampNode wt = FindNode("watchtower");
            if (wt != null && wt.level >= 2)
            {
                wt.prodOutCount = 4;
                wt.prodOutCount2 = 3;
                wt.maxStored = 24;
            }
            if (fromLegacySave)
            {
                if (DieselFuel <= 0 && DieselFuelRegenSec <= 0f) DieselFuel = MaxDieselFuel;
                if (FishBait <= 0 && FishBaitRegenSec <= 0f) FishBait = 15;
                // 若老存档已玩过很多步，跳过已经自然达成的新主线前置避免重复卡壳
                int guard = 0;
                while (QuestIndex < StoryQuestTotalSteps && guard < 12)
                {
                    QuestInfo q = GetCurrentQuestV2();
                    if (!q.done) break;
                    // 只自动对齐到老存档原有进度附近，保留领奖爽感
                    if (QuestIndex >= 14) break;
                    guard++;
                    break;
                }
                PacingSchemaVersion = CurrentPacingSchemaVersion;
            }
        }

        // =====================================================================
        // 3. 在线/离线轻体力再生与计时增益推进
        // =====================================================================
        public void TickCommercialPacingTimers(float dt, out int fuelAdded, out int baitAdded)
        {
            fuelAdded = 0;
            baitAdded = 0;
            if (dt <= 0f) return;

            if (DieselFuel < MaxDieselFuel)
            {
                DieselFuelRegenSec += dt;
                while (DieselFuel < MaxDieselFuel && DieselFuelRegenSec >= DieselFuelRegenIntervalSec)
                {
                    DieselFuelRegenSec -= DieselFuelRegenIntervalSec;
                    DieselFuel++;
                    fuelAdded++;
                }
                if (DieselFuel >= MaxDieselFuel) DieselFuelRegenSec = 0f;
            }

            if (FishBait < MaxFishBait)
            {
                FishBaitRegenSec += dt;
                while (FishBait < MaxFishBait && FishBaitRegenSec >= FishBaitRegenIntervalSec)
                {
                    FishBaitRegenSec -= FishBaitRegenIntervalSec;
                    FishBait++;
                    baitAdded++;
                }
                if (FishBait >= MaxFishBait) FishBaitRegenSec = 0f;
            }

            if (SecondBuilderSec > 0f) SecondBuilderSec = Mathf.Max(0f, SecondBuilderSec - dt);
            if (WorkshopOverclockSec > 0f) WorkshopOverclockSec = Mathf.Max(0f, WorkshopOverclockSec - dt);
            if (DefeatBreakthroughBuffSec > 0f) DefeatBreakthroughBuffSec = Mathf.Max(0f, DefeatBreakthroughBuffSec - dt);
        }

        // =====================================================================
        // 4. 复活死货币 HeroMedal：英雄每 10 级突破 + 战术徽章精炼 Lv.1..10
        // =====================================================================
        public static int GetHeroLevelUpCoinCost(int currentLv)
        {
            return Mathf.RoundToInt(20f * Mathf.Pow(Mathf.Max(1, currentLv), 1.38f));
        }

        /// <summary>英雄每逢 10 级（Lv.10/20/30/.../80）升级需消耗英雄勋章突破。</summary>
        public static int GetHeroBreakthroughMedalCost(int currentLv)
        {
            if (currentLv <= 0 || currentLv % 10 != 0) return 0;
            int tier = currentLv / 10;
            int[] table = { 0, 1, 2, 4, 6, 8, 10, 13, 16, 20 };
            return tier < table.Length ? table[tier] : 20;
        }

        public int GetBadgeEnhanceLevel(TacticalBadgeId id)
        {
            int idx = (int)id - 1;
            if (idx < 0 || idx >= BadgeEnhanceLvs.Length) return 0;
            return BadgeEnhanceLvs[idx];
        }

        public void GetBadgeEnhanceCost(TacticalBadgeId id, out int medalCost, out int coinCost)
        {
            int lv = GetBadgeEnhanceLevel(id);
            medalCost = 4 + lv * 3;
            coinCost = 450 + lv * 380;
        }

        public bool TryEnhanceTacticalBadge(TacticalBadgeId id, out string msg)
        {
            int idx = (int)id - 1;
            if (idx < 0 || idx >= BadgeEnhanceLvs.Length) { msg = "无效徽章"; return false; }
            if (!IsFeatureUnlocked(FeatureGateId.BadgeEnhance)) { msg = "营地达 Lv.6 解锁徽章精炼"; return false; }
            if (GetOwnedBadgeCount(id) <= 0) { msg = "尚未获得该徽章"; return false; }
            int lv = BadgeEnhanceLvs[idx];
            if (lv >= MaxBadgeEnhanceLv) { msg = "该徽章已精炼至满阶 Lv.10"; return false; }

            GetBadgeEnhanceCost(id, out int mCost, out int cCost);
            if (Get(SurvRes.HeroMedal) < mCost) { msg = $"英雄勋章不足 ({Get(SurvRes.HeroMedal)}/{mCost})"; return false; }
            if (Coins < cCost) { msg = $"铜币不足 ({Coins}/{cCost})"; return false; }

            Add(SurvRes.HeroMedal, -mCost, false);
            Coins -= cCost;
            BadgeEnhanceLvs[idx] = lv + 1;
            BadgeEnhancesTotal++;
            DailyUpgradesDone++;
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
            msg = $"【{GetBadgeName(id)}】精炼至 +{lv + 1}！全队攻血 +1.2%！";
            return true;
        }

        // =====================================================================
        // 5. 限量行商黑市 & 溪畔鱼市 & 畜牧鲜鱼精饲（全面封堵无限白嫖）
        // =====================================================================
        public int GetDailyCaravanTicketPrice()
        {
            return Mathf.RoundToInt(900f * (1f + 0.16f * CampLevel) / 10f) * 10;
        }

        public bool TryBuyDailyCaravanTicket(out string msg)
        {
            EnsureDailyReset();
            if (!IsFeatureUnlocked(FeatureGateId.RadioGacha)) { msg = "请先修复短波电台"; return false; }
            if (DailyCaravanTicketsBought >= DailyCaravanTicketLimit)
            {
                msg = $"今日招募卡限购已满 ({DailyCaravanTicketsBought}/{DailyCaravanTicketLimit})，明日零点刷新";
                return false;
            }
            int price = GetDailyCaravanTicketPrice();
            if (Coins < price) { msg = $"铜币不足 ({Coins}/{price})"; return false; }

            Coins -= price;
            DailyCaravanTicketsBought++;
            DailyRadioOrTradeDone++;
            Add(SurvRes.RecruitTicket, 1, true);
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
            msg = $"购入电台招募卡×1（今日剩余 {DailyCaravanTicketLimit - DailyCaravanTicketsBought} 次）";
            return true;
        }

        public bool TryBuyDailyCaravanSkillBooks(out string msg)
        {
            EnsureDailyReset();
            if (!IsFeatureUnlocked(FeatureGateId.RadioGacha)) { msg = "请先修复短波电台"; return false; }
            if (DailyCaravanBooksBought >= DailyCaravanBookLimit)
            {
                msg = $"今日技能书兑换已满 ({DailyCaravanBooksBought}/{DailyCaravanBookLimit})，明日零点刷新";
                return false;
            }
            const int rationCost = 8;
            if (Get(SurvRes.Ration) < rationCost) { msg = $"口粮不足 ({Get(SurvRes.Ration)}/{rationCost})"; return false; }

            Add(SurvRes.Ration, -rationCost, false);
            DailyCaravanBooksBought++;
            DailyRadioOrTradeDone++;
            Add(SurvRes.SkillBook, 5, true);
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
            msg = $"口粮换得战术技能书×5（今日剩余 {DailyCaravanBookLimit - DailyCaravanBooksBought} 次）";
            return true;
        }

        public FishMarketOfferInfo[] GetFishMarketOffers()
        {
            EnsureDailyReset();
            float s = GetStageEconomyScale();
            int expAmt = Mathf.RoundToInt(400f * s / 10f) * 10;
            int fishHave = Get(SurvRes.Fish);
            return new[]
            {
                new FishMarketOfferInfo
                {
                    index = 0, title = "鲜鱼换英雄经验", fishCost = 15,
                    rewardLabel = $"英雄经验+{expAmt}", boughtToday = DailyFishMarketBuys[0], dailyLimit = 2,
                    canBuy = DailyFishMarketBuys[0] < 2 && fishHave >= 15,
                },
                new FishMarketOfferInfo
                {
                    index = 1, title = "鲜鱼换技能书", fishCost = 20,
                    rewardLabel = "战术技能书+5", boughtToday = DailyFishMarketBuys[1], dailyLimit = 2,
                    canBuy = DailyFishMarketBuys[1] < 2 && fishHave >= 20,
                },
                new FishMarketOfferInfo
                {
                    index = 2, title = "鲜鱼换加速沙漏", fishCost = 25,
                    rewardLabel = "加速沙漏+1", boughtToday = DailyFishMarketBuys[2], dailyLimit = 2,
                    canBuy = DailyFishMarketBuys[2] < 2 && fishHave >= 25,
                },
            };
        }

        public bool TryBuyFishMarketOffer(int idx, out string msg)
        {
            EnsureDailyReset();
            var offers = GetFishMarketOffers();
            if (idx < 0 || idx >= offers.Length) { msg = "无效兑换项"; return false; }
            var of = offers[idx];
            if (of.boughtToday >= of.dailyLimit) { msg = "今日该档已兑完，明日刷新"; return false; }
            if (Get(SurvRes.Fish) < of.fishCost) { msg = $"山溪鲜鱼不足 ({Get(SurvRes.Fish)}/{of.fishCost})"; return false; }

            Add(SurvRes.Fish, -of.fishCost, false);
            DailyFishMarketBuys[idx]++;
            if (idx == 0)
            {
                int expAmt = Mathf.RoundToInt(400f * GetStageEconomyScale() / 10f) * 10;
                Add(SurvRes.HeroExp, expAmt, true);
            }
            else if (idx == 1)
            {
                Add(SurvRes.SkillBook, 5, true);
            }
            else
            {
                Add(SurvRes.SpeedHourglass, 1, true);
            }
            OnRetentionOrGoalsChanged?.Invoke();
            msg = $"溪畔鱼市兑换成功：{of.rewardLabel}！";
            return true;
        }

        /// <summary>畜牧栏鲜鱼精饲：Fish×2 -> 直接产有机堆肥×2 + 12 营地经验（打通钓鱼→农田堆肥暗链）。</summary>
        public bool TryCraftFishCompost(out string msg)
        {
            if (GetNodeLevel("beast_ranch", 0) < 1) { msg = "请先建造山林畜牧栏"; return false; }
            if (Get(SurvRes.Fish) < 2) { msg = $"鲜鱼不足 ({Get(SurvRes.Fish)}/2)"; return false; }
            Add(SurvRes.Fish, -2, false);
            Add(SurvRes.Compost, 2, true);
            AddXp(12);
            msg = "鲜鱼精饲完成：有机堆肥+2！";
            return true;
        }

        /// <summary>炊事房用鲜蔬制作万能鱼饵：Veggie×2 -> FishBait +3。</summary>
        public bool TryCraftFishBait(out string msg)
        {
            if (FishBait >= MaxFishBait) { msg = $"鱼饵已满 ({FishBait}/{MaxFishBait})"; return false; }
            if (Get(SurvRes.Veggie) < 2) { msg = $"山果鲜蔬不足 ({Get(SurvRes.Veggie)}/2)"; return false; }
            Add(SurvRes.Veggie, -2, false);
            int gain = Mathf.Min(3, MaxFishBait - FishBait);
            FishBait += gain;
            msg = $"制成万能鱼饵 +{gain}（当前 {FishBait}/{MaxFishBait}）";
            return true;
        }

        // =====================================================================
        // 6. 诚实纯 IAA 激励视频配额、执行与观影阶梯宝箱 (1 / 3 / 6 / 9)
        // =====================================================================
        public static int GetAdDailyLimit(MoriAdPlacement p)
        {
            switch (p)
            {
                case MoriAdPlacement.OfflineOrPatrolDouble: return 2;
                case MoriAdPlacement.BuildSpeedup:          return 4;
                case MoriAdPlacement.SecondBuilderQueue:    return 2; // 1次=2h, 2次=今日全天
                case MoriAdPlacement.WorkshopOverclock:     return 2;
                case MoriAdPlacement.CityFuelRefill:        return 2;
                case MoriAdPlacement.CityHighwayRevive:     return 6; // 单局限1次在战场控制
                case MoriAdPlacement.DefeatBreakthrough:    return 2;
                case MoriAdPlacement.RadioFreePull:         return 2;
                case MoriAdPlacement.FishBaitRefill:        return 2;
                default: return 2;
            }
        }

        public bool CanWatchAd(MoriAdPlacement p, out string reason)
        {
            EnsureDailyReset();
            int idx = (int)p;
            int lim = GetAdDailyLimit(p);
            if (DailyAdUsedByPlacement[idx] >= lim)
            {
                reason = $"今日该激励次数已用完 ({lim}/{lim})，明日零点重置";
                return false;
            }
            reason = null;
            return true;
        }

        public void RecordAdWatched(MoriAdPlacement p)
        {
            EnsureDailyReset();
            int idx = (int)p;
            if (idx >= 0 && idx < DailyAdUsedByPlacement.Length)
                DailyAdUsedByPlacement[idx]++;
            DailyAdsWatched++;
            OnRetentionOrGoalsChanged?.Invoke();
        }

        public bool ApplyAdBuildSpeedup(CampNode n, out string msg)
        {
            if (n == null || n.state != NodeState.Constructing) { msg = "当前不在施工中"; return false; }
            n.buildTimer += 900f; // -15 分钟
            if (n.buildTimer >= n.buildDuration)
            {
                n.buildTimer = n.buildDuration;
                n.state = NodeState.ReadyToHammer;
            }
            OnNodeVisualChanged?.Invoke(n);
            msg = n.state == NodeState.ReadyToHammer ? $"【{n.activeTitle}】加速完工，快去敲锤落成！" : $"【{n.activeTitle}】施工时间已缩短 15 分钟！";
            return true;
        }

        public string ApplyAdSecondBuilderQueue()
        {
            int used = DailyAdUsedByPlacement[(int)MoriAdPlacement.SecondBuilderQueue];
            if (used >= 2)
            {
                SecondBuilderSec = Mathf.Max(SecondBuilderSec, 86400f);
                return "今日全天双施工队列已解锁（明日零点重置）！";
            }
            SecondBuilderSec += 7200f;
            return "第 2 施工队列已激活 2 小时！（今日再看 1 次享今日全天）";
        }

        public string ApplyAdWorkshopOverclock()
        {
            WorkshopOverclockSec += 900f;
            return "全营地工坊进入 2× 超频模式（持续 15 分钟）！";
        }

        public string ApplyAdCityFuelRefill()
        {
            DieselFuel = Mathf.Min(MaxDieselFuel + 2, DieselFuel + 2);
            return $"已加注战车燃油 +2（当前 {DieselFuel}/{MaxDieselFuel}）！";
        }

        public string ApplyAdFishBaitRefill()
        {
            FishBait = Mathf.Min(MaxFishBait + 10, FishBait + 10);
            return $"已补领万能鱼饵 +10（当前 {FishBait}/{MaxFishBait}）！";
        }

        public string ApplyAdDefeatBreakthrough()
        {
            DefeatBreakthroughBuffSec = 600f;
            return "破壁增益已激活：10 分钟内全队生命/攻击/技强 +20%！";
        }

        public bool TryClaimDailyAdMilestone(int idx, out string msg)
        {
            EnsureDailyReset();
            if (idx < 0 || idx >= DailyAdMilestoneThresholds.Length) { msg = "无效档位"; return false; }
            int bit = 1 << idx;
            if ((DailyAdMilestoneMask & bit) != 0) { msg = "今日已领取"; return false; }
            int req = DailyAdMilestoneThresholds[idx];
            if (DailyAdsWatched < req) { msg = $"今日观影 {DailyAdsWatched}/{req} 次"; return false; }

            DailyAdMilestoneMask |= bit;
            float s = GetStageEconomyScale();
            switch (idx)
            {
                case 0:
                    Add(SurvRes.RecruitTicket, 1, true);
                    Add(SurvRes.SpeedHourglass, 2, true);
                    msg = "首观破冰礼：招募卡+1 · 加速沙漏+2！";
                    break;
                case 1:
                    int c = Mathf.RoundToInt(400f * s);
                    Coins += c;
                    Add(SurvRes.HeroMedal, 2, true);
                    msg = $"观影 3 次礼：铜币+{c} · 英雄勋章+2！";
                    break;
                case 2:
                    Add(SurvRes.ShardUnivEpic, 5, true);
                    Add(SurvRes.Blueprint, 3, true);
                    msg = "观影 6 次礼：史诗万能碎片+5 · 工程手稿+3！";
                    break;
                default:
                    Add(SurvRes.ShardUnivLeg, 3, true);
                    Add(SurvRes.MutantChip, 4, true);
                    msg = "观影 9 次终礼：传说万能碎片+3 · 战术芯片+4！";
                    break;
            }
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        // =====================================================================
        // 7. 每日活跃 9 项任务 + 5 档宝箱 (20/40/60/80/100) + 真 7 日生存目标
        // =====================================================================
        public DailyTaskInfo[] GetDailyTasks()
        {
            EnsureDailyReset();
            var list = new DailyTaskInfo[9];
            void Set(int i, string t, int cur, int tgt, int pts, QuestActionKind act)
            {
                bool cl = (DailyTaskClaimedMask & (1 << i)) != 0;
                list[i] = new DailyTaskInfo
                {
                    index = i, title = t, cur = Mathf.Min(cur, tgt), target = tgt,
                    activityPts = pts, claimed = cl, canClaim = !cl && cur >= tgt, jumpAction = act
                };
            }
            Set(0, "领取 1 次巡逻挂机宝箱", DailyPatrolClaimed, 1, 15, QuestActionKind.OpenBattle);
            Set(1, "交付 3 单居民订单", DailyOrdersDone, 3, 15, QuestActionKind.OpenResidentOrders);
            Set(2, "工坊完成 6 件加工成品", DailyCraftsDone, 6, 10, QuestActionKind.OpenWorkshop);
            Set(3, "完成 1 趟沦陷都市搜打撤", DailyCityRunsDone, 1, 20, QuestActionKind.OpenCityRun);
            Set(4, "升级任意战车/车长/英雄 1 次", DailyUpgradesDone, 1, 15, QuestActionKind.OpenWarGarage);
            Set(5, "垂钓 5 杆或农田收获 5 次", DailyGatherActionsDone, 5, 10, QuestActionKind.OpenFarmDrawer);
            Set(6, "完成 1 次迎击推进或扫荡", DailyBattleDone, 1, 15, QuestActionKind.OpenBattle);
            Set(7, "短波招募或行商交易 1 次", DailyRadioOrTradeDone, 1, 10, QuestActionKind.OpenCaravan);
            Set(8, "观看 1 次任意激励视频", DailyAdsWatched, 1, 15, QuestActionKind.OpenResidentOrders);
            return list;
        }

        public int GetDailyActivityPoints()
        {
            EnsureDailyReset();
            int pts = 0;
            int[] values = { 15, 15, 10, 20, 15, 10, 15, 10, 15 };
            for (int i = 0; i < values.Length; i++)
                if ((DailyTaskClaimedMask & (1 << i)) != 0) pts += values[i];
            return Mathf.Min(100, pts);
        }

        public bool TryClaimDailyTask(int idx, out string msg)
        {
            var tasks = GetDailyTasks();
            if (idx < 0 || idx >= tasks.Length) { msg = "无效任务"; return false; }
            if (tasks[idx].claimed) { msg = "今日已领取"; return false; }
            if (!tasks[idx].canClaim) { msg = $"进度 {tasks[idx].cur}/{tasks[idx].target}"; return false; }

            DailyTaskClaimedMask |= (1 << idx);
            int xp = 25 + CampLevel * 6;
            int coin = Mathf.RoundToInt(90f * GetStageEconomyScale());
            Coins += coin;
            AddXp(xp);
            OnRetentionOrGoalsChanged?.Invoke();
            msg = $"活跃度 +{tasks[idx].activityPts} · 经验+{xp} · 铜币+{coin}";
            return true;
        }

        public bool TryClaimDailyChest(int idx, out string msg)
        {
            EnsureDailyReset();
            if (idx < 0 || idx >= DailyChestThresholds.Length) { msg = "无效宝箱"; return false; }
            int bit = 1 << idx;
            if ((DailyChestClaimedMask & bit) != 0) { msg = "今日已领取"; return false; }
            int pts = GetDailyActivityPoints();
            int req = DailyChestThresholds[idx];
            if (pts < req) { msg = $"活跃度不足 ({pts}/{req})"; return false; }

            DailyChestClaimedMask |= bit;
            float s = GetStageEconomyScale();
            switch (idx)
            {
                case 0:
                    int c0 = Mathf.RoundToInt(250f * s);
                    Coins += c0;
                    FishBait = Mathf.Min(MaxFishBait + 5, FishBait + 5);
                    msg = $"20 活跃箱：铜币+{c0} · 鱼饵+5！";
                    break;
                case 1:
                    int e1 = Mathf.RoundToInt(450f * s);
                    Add(SurvRes.HeroExp, e1, true);
                    Add(SurvRes.SpeedHourglass, 1, true);
                    msg = $"40 活跃箱：英雄经验+{e1} · 加速沙漏+1！";
                    break;
                case 2:
                    Add(SurvRes.RecruitTicket, 1, true);
                    Add(SurvRes.ChoiceResBox, 1, true);
                    msg = "60 活跃箱：招募卡+1 · 自选箱+1！";
                    break;
                case 3:
                    DieselFuel = Mathf.Min(MaxDieselFuel + 1, DieselFuel + 1);
                    Add(SurvRes.Blueprint, 2, true);
                    Add(SurvRes.MutantChip, 1, true);
                    msg = "80 活跃箱：战车燃油+1 · 手稿+2 · 芯片+1！";
                    break;
                default:
                    Add(SurvRes.RecruitTicket, 2, true);
                    Add(SurvRes.HeroMedal, 2, true);
                    Add(SurvRes.MutantChip, 2, true);
                    msg = "100 满活跃大奖：招募卡+2 · 勋章+2 · 芯片+2！";
                    break;
            }
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        public SevenDayGoalInfo[] GetSevenDayGoals()
        {
            EnsureDailyReset();
            int day = Mathf.Clamp(LoginDayCount, 1, 7);
            int heroes2Star = 0;
            for (int i = 0; i < Heroes.Count; i++)
                if (Heroes[i].unlocked && Heroes[i].star >= 2) heroes2Star++;
            int codexSum = GetDiscoveredFishCount() + GetDiscoveredFloraCount();

            var g = new SevenDayGoalInfo[14];
            void Set(int idx, int d, string title, string rw, int cur, int tgt, QuestActionKind act)
            {
                bool cl = (SevenDayClaimedMask & (1 << idx)) != 0;
                bool unl = day >= d;
                g[idx] = new SevenDayGoalInfo
                {
                    index = idx, day = d, title = title, rewardLabel = rw,
                    cur = Mathf.Min(cur, tgt), target = tgt,
                    dayUnlocked = unl, claimed = cl, canClaim = unl && !cl && cur >= tgt,
                    jumpAction = act,
                };
            }
            Set(0,  1, "营地星级达到 Lv.4",       "招募卡×2 · 铜币+400",     CampLevel, 4, QuestActionKind.BuildOrUpgradeNode);
            Set(1,  1, "完成首趟沦陷都市搜打撤",   "雷猛碎片×10 · 芯片+2",    CityRunsCompleted, 1, QuestActionKind.OpenCityRun);
            Set(2,  2, "战车总改装达到 Lv.10",     "加速沙漏×3 · 蓝图+3",     TotalTruckModLevel, 10, QuestActionKind.OpenWarGarage);
            Set(3,  2, "迎击推进至第 8 关",        "招募卡×2 · 技能书+12",    HordeWaveCleared, 8, QuestActionKind.OpenBattle);
            Set(4,  3, "营地星级达到 Lv.8",        "史诗万能碎片×6 · 铜币+800", CampLevel, 8, QuestActionKind.BuildOrUpgradeNode);
            Set(5,  3, "车长穿戴总装具达 3 阶",    "招募卡×2 · 芯片+4",       GetTotalLeaderGearTiers(), 3, QuestActionKind.OpenWarGarage);
            Set(6,  4, "通关都市商业街尸王(Z1)",    "芯片×6 · 蓝图+6",         MaxClearedCityZone >= 1 ? 1 : 0, 1, QuestActionKind.OpenCityRun);
            Set(7,  4, "生态农田升级至 Lv.2(6垄)", "黄金种×2 · 堆肥+6",       GetNodeLevel("farm_a", 0), 2, QuestActionKind.OpenFarmDrawer);
            Set(8,  5, "迎击推进至第 18 关",       "英雄勋章×10 · 技能书+20", HordeWaveCleared, 18, QuestActionKind.OpenBattle);
            Set(9,  5, "拥有 3 名 2★ 及以上英雄",  "招募卡×2 · 经验+3000",    heroes2Star, 3, QuestActionKind.OpenHeroGrowth);
            Set(10, 6, "营地星级达到 Lv.11",       "招募卡×3 · 沙漏+4",       CampLevel, 11, QuestActionKind.BuildOrUpgradeNode);
            Set(11, 6, "垂钓+奇花图鉴累计 8 种",   "史诗万能碎片×8 · 鱼饵+15", codexSum, 8, QuestActionKind.OpenFishing);
            Set(12, 7, "营地星级达到 Lv.13",       "传说万能碎片×10 · 蓝图+8", CampLevel, 13, QuestActionKind.BuildOrUpgradeNode);
            Set(13, 7, "迎击推进至第 24 关",       "传说林砚/阿飒碎片×20",     HordeWaveCleared, 24, QuestActionKind.OpenBattle);
            return g;
        }

        public int GetSevenDayClaimedCount()
        {
            int c = 0;
            for (int i = 0; i < 14; i++)
                if ((SevenDayClaimedMask & (1 << i)) != 0) c++;
            return c;
        }

        public bool TryClaimSevenDayGoal(int idx, out string msg)
        {
            var goals = GetSevenDayGoals();
            if (idx < 0 || idx >= goals.Length) { msg = "无效目标"; return false; }
            var g = goals[idx];
            if (!g.dayUnlocked) { msg = $"登录第 {g.day} 天解锁"; return false; }
            if (g.claimed) { msg = "已领取"; return false; }
            if (!g.canClaim) { msg = $"尚未达成 ({g.cur}/{g.target})"; return false; }

            SevenDayClaimedMask |= (1 << idx);
            switch (idx)
            {
                case 0: Add(SurvRes.RecruitTicket, 2, true); Coins += 400; break;
                case 1:
                    HeroSpec lm = FindHero("leimeng");
                    if (lm != null) lm.shards += 10;
                    Add(SurvRes.MutantChip, 2, true);
                    break;
                case 2: Add(SurvRes.SpeedHourglass, 3, true); Add(SurvRes.Blueprint, 3, true); break;
                case 3: Add(SurvRes.RecruitTicket, 2, true); Add(SurvRes.SkillBook, 12, true); break;
                case 4: Add(SurvRes.ShardUnivEpic, 6, true); Coins += 800; break;
                case 5: Add(SurvRes.RecruitTicket, 2, true); Add(SurvRes.MutantChip, 4, true); break;
                case 6: Add(SurvRes.MutantChip, 6, true); Add(SurvRes.Blueprint, 6, true); break;
                case 7: Add(SurvRes.SeedGolden, 2, true); Add(SurvRes.Compost, 6, true); break;
                case 8: Add(SurvRes.HeroMedal, 10, true); Add(SurvRes.SkillBook, 20, true); break;
                case 9: Add(SurvRes.RecruitTicket, 2, true); Add(SurvRes.HeroExp, 3000, true); break;
                case 10: Add(SurvRes.RecruitTicket, 3, true); Add(SurvRes.SpeedHourglass, 4, true); break;
                case 11: Add(SurvRes.ShardUnivEpic, 8, true); FishBait = Mathf.Min(MaxFishBait + 15, FishBait + 15); break;
                case 12: Add(SurvRes.ShardUnivLeg, 10, true); Add(SurvRes.Blueprint, 8, true); break;
                case 13:
                    HeroSpec starHero = FindHero("linyan") ?? FindHero("asa");
                    if (starHero != null)
                    {
                        if (!starHero.unlocked) starHero.unlocked = true;
                        else starHero.shards += 20;
                    }
                    Add(SurvRes.ShardUnivLeg, 5, true);
                    break;
            }
            OnRetentionOrGoalsChanged?.Invoke();
            msg = $"7 日目标达成：{g.rewardLabel}！";
            return true;
        }

        public bool HasAnyRetentionRedDot()
        {
            if (!IsFeatureUnlocked(FeatureGateId.DailyAndSevenDay)) return false;
            var tasks = GetDailyTasks();
            for (int i = 0; i < tasks.Length; i++) if (tasks[i].canClaim) return true;
            int pts = GetDailyActivityPoints();
            for (int i = 0; i < DailyChestThresholds.Length; i++)
                if ((DailyChestClaimedMask & (1 << i)) == 0 && pts >= DailyChestThresholds[i]) return true;
            for (int i = 0; i < DailyAdMilestoneThresholds.Length; i++)
                if ((DailyAdMilestoneMask & (1 << i)) == 0 && DailyAdsWatched >= DailyAdMilestoneThresholds[i]) return true;
            var s7 = GetSevenDayGoals();
            for (int i = 0; i < s7.Length; i++) if (s7[i].canClaim) return true;
            return false;
        }

        // =====================================================================
        // 8. 迎击战败「动态 Top-2 破壁诊断」
        // =====================================================================
        public DefeatTipInfo[] BuildDefeatBreakthroughTips()
        {
            var tips = new List<DefeatTipInfo>(4);
            // 1. 可用经验/勋章升英雄
            if (Get(SurvRes.HeroExp) >= 300)
                tips.Add(new DefeatTipInfo { title = "提升上阵英雄等级", sub = $"背包有 {Get(SurvRes.HeroExp)} 英雄经验可直冲战力", ctaLabel = "去升级", jumpAction = QuestActionKind.OpenHeroGrowth });
            // 2. 有招募卡可抽星
            if (Get(SurvRes.RecruitTicket) >= 1 && IsFeatureUnlocked(FeatureGateId.RadioGacha))
                tips.Add(new DefeatTipInfo { title = "短波电台招募升星", sub = $"持有 {Get(SurvRes.RecruitTicket)} 张招募卡，10 抽必出整卡", ctaLabel = "去招募", jumpAction = QuestActionKind.OpenCaravan });
            // 3. 战车/车长车队营地光环
            if (IsFeatureUnlocked(FeatureGateId.WarGarage))
                tips.Add(new DefeatTipInfo { title = "改装战车/打造车长装具", sub = $"当前车队光环 +{Mathf.RoundToInt(GetTruckCampHaloPct() * 100f)}%（上限 +18%）", ctaLabel = "去改装", jumpAction = QuestActionKind.OpenWarGarage });
            // 4. 巡逻箱或徽章精炼
            int patMins = Mathf.FloorToInt(PatrolAccumSec / 60f);
            if (patMins >= 5)
                tips.Add(new DefeatTipInfo { title = "领取巡逻挂机补给", sub = $"已累计 {patMins} 分钟经验与技能书", ctaLabel = "去领取", jumpAction = QuestActionKind.OpenBattle });
            if (tips.Count < 2)
                tips.Add(new DefeatTipInfo { title = "调整九宫格阵型克制", sub = "前排铁卫抗伤 + 后排远程集火切入", ctaLabel = "去布阵", jumpAction = QuestActionKind.OpenHeroGrowth });
            return tips.Count > 2 ? new[] { tips[0], tips[1] } : tips.ToArray();
        }

        // =====================================================================
        // 9. 45 步全玩法串联主线任务链 + 45+ 无尽里程碑（100% 累计防软锁！）
        // =====================================================================
        public void NotifyCityRunCompleted()
        {
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
        }

        public QuestInfo GetCurrentQuestV2()
        {
            QuestInfo q;
            int idx = QuestIndex;
            int equippedBadges = 0;
            int heroGearSum = 0;
            int maxHeroLv = 1;
            int maxHeroStar = 0;
            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroSpec h = Heroes[i];
                if (!h.unlocked) continue;
                if (h.level > maxHeroLv) maxHeroLv = h.level;
                if (h.star > maxHeroStar) maxHeroStar = h.star;
                for (int b = 0; b < 3; b++) if (h.equippedBadges[b] != TacticalBadgeId.None) equippedBadges++;
                for (int e = 0; e < 4; e++) heroGearSum += h.equipTiers[e];
            }
            int talentSum = LeaderTalentLvs[0] + LeaderTalentLvs[1] + LeaderTalentLvs[2];
            int leaderGearSum = GetTotalLeaderGearTiers();

            switch (idx)
            {
                // ==================== 第一章 · 拓荒立营 (Q00-Q05) ====================
                case 0:
                {
                    bool saw = GetNodeLevel("sawmill", 0) >= 1;
                    int w = saw ? 18 : Mathf.Min(Get(SurvRes.Wood), 18);
                    q = MakeQ(0, $"砍树收集原木 ({w}/18)", w, 18, w >= 18, new Vector2(15.8f, 17.2f), null, QuestActionKind.FocusWorld);
                    break;
                }
                case 1:
                {
                    int c = GetNodeLevel("sawmill", 0) >= 1 ? 1 : 0;
                    q = MakeQ(1, $"建造锯木木艺坊 ({c}/1)", c, 1, c >= 1, Vector2.zero, "sawmill", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 2:
                {
                    int p = Mathf.Min(Mathf.Max(PlanksCraftedTotal, Get(SurvRes.Plank)), 4);
                    bool farmBuilt = GetNodeLevel("farm_a", 0) >= 1;
                    int cur = (p >= 4 ? 1 : 0) + (farmBuilt ? 1 : 0);
                    q = MakeQ(2, p < 4 ? $"锯木坊排产厚木板 ({p}/4)" : $"开垦生态农田 ({cur}/2)",
                        p < 4 ? p : cur, p < 4 ? 4 : 2, p >= 4 && farmBuilt, Vector2.zero,
                        p < 4 ? "sawmill" : "farm_a",
                        p < 4 ? QuestActionKind.OpenWorkshop : QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 3:
                {
                    bool hv = FarmHarvestedTotal >= 1 || GetNodeLevel("farm_a", 0) >= 2;
                    bool kit = GetNodeLevel("kitchen", 0) >= 1;
                    bool cook = RationsCookedTotal >= 2 || Get(SurvRes.RoastVeggie) >= 1 || Get(SurvRes.VeggieSoup) >= 1;
                    int cur = (hv ? 1 : 0) + (kit ? 1 : 0) + (cook ? 1 : 0);
                    string txt = !hv ? "进入农田播种收获鲜蔬" : (!kit ? "建造野味炊事房" : "炊事房烹制烤果串");
                    string nid = !hv ? "farm_a" : "kitchen";
                    var act = !hv ? QuestActionKind.OpenFarmDrawer : (!kit ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenWorkshop);
                    q = MakeQ(3, $"{txt} ({cur}/3)", cur, 3, cur >= 3, Vector2.zero, nid, act);
                    break;
                }
                case 4:
                {
                    bool ord = OrdersCompletedTotal >= 1 || SatisfiedToday >= 1;
                    bool h1 = GetNodeLevel("house_1", 0) >= 1;
                    bool del = DelegatesAssignedTotal >= 1 || GetPostScoreSum(DelegationPostKind.WorkshopSpeed) > 0f;
                    int cur = (ord ? 1 : 0) + (h1 ? 1 : 0) + (del ? 1 : 0);
                    string txt = !ord ? "交付首单居民订单" : (!h1 ? "建造 1 号林间民居" : "委任 1 名英雄入驻工坊");
                    string nid = !ord ? null : (!h1 ? "house_1" : null);
                    var act = !ord ? QuestActionKind.OpenResidentOrders : (!h1 ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenHeroDelegation);
                    q = MakeQ(4, $"{txt} ({cur}/3)", cur, 3, cur >= 3, new Vector2(16.2f, 18.8f), nid, act);
                    break;
                }
                case 5:
                {
                    bool stg1 = HordeWaveCleared >= 1;
                    bool lvUp = maxHeroLv >= 3 || HeroLevelUpsTotal >= 2;
                    int cur = (stg1 ? 1 : 0) + (lvUp ? 1 : 0);
                    string txt = !stg1 ? "迎击：打通荒野防线第 1 关" : "将任意英雄升至 Lv.3";
                    q = MakeQ(5, $"{txt} ({cur}/2)", cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null,
                        !stg1 ? QuestActionKind.OpenBattle : QuestActionKind.OpenHeroGrowth);
                    break;
                }

                // ==================== 第二章 · 战车首秀 (Q06-Q13) ====================
                case 6:
                {
                    bool sm = GetNodeLevel("smithy", 0) >= 1;
                    bool rd = RadioRepaired;
                    bool pull = TotalRecruitPulls >= 1;
                    int cur = (sm ? 1 : 0) + (rd ? 1 : 0) + (pull ? 1 : 0);
                    string txt = !sm ? "建造废铁锻造坊" : (!rd ? "修复短波电台" : "前往短波电台首次招募");
                    string nid = !sm ? "smithy" : (!rd ? "radio_post" : null);
                    var act = !sm ? QuestActionKind.BuildOrUpgradeNode : (!rd ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenCaravan);
                    q = MakeQ(6, $"{txt} ({cur}/3)", cur, 3, cur >= 3, new Vector2(16.2f, 18.8f), nid, act);
                    break;
                }
                case 7:
                {
                    bool trk = TruckRepaired;
                    bool mod = TruckModsTotal >= 1 || TotalTruckModLevel >= 6;
                    int cur = (trk ? 1 : 0) + (mod ? 1 : 0);
                    string txt = !trk ? "修复【末日武装皮卡】" : "改装战车任意部件（实时 3D 换装）";
                    q = MakeQ(7, $"{txt} ({cur}/2)", cur, 2, cur >= 2, Vector2.zero, !trk ? "relic_truck" : null,
                        !trk ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenWarGarage);
                    break;
                }
                case 8:
                {
                    int runs = Mathf.Min(CityRunsCompleted, 1);
                    q = MakeQ(8, $"★驾战车首闯沦陷都市公路搜打撤 ({runs}/1)", runs, 1, runs >= 1,
                        new Vector2(21.4f, 16.5f), null, QuestActionKind.OpenCityRun);
                    break;
                }
                case 9:
                {
                    int g = Mathf.Min(leaderGearSum, 1);
                    q = MakeQ(9, $"车长工坊打造首件特战装具 ({g}/1)", g, 1, g >= 1,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenWarGarage);
                    break;
                }
                case 10:
                {
                    bool stg3 = HordeWaveCleared >= 3;
                    bool pat = PatrolClaimedTotal >= 1 || DailyPatrolClaimed >= 1;
                    int cur = (stg3 ? 1 : 0) + (pat ? 1 : 0);
                    q = MakeQ(10, !stg3 ? $"推通迎击第 3 关解锁铁叔 ({HordeWaveCleared}/3)" : "领取 1 次巡逻挂机宝箱",
                        cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 11:
                {
                    bool well = GetNodeLevel("relic_well", 0) >= 1;
                    bool wh = GetNodeLevel("warehouse", 0) >= 2;
                    int cur = (well ? 1 : 0) + (wh ? 1 : 0);
                    q = MakeQ(11, !well ? "修缮净水石井" : "升级物资仓库至 Lv.2",
                        cur, 2, cur >= 2, Vector2.zero, !well ? "relic_well" : "warehouse", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 12:
                {
                    bool dock = HasDock;
                    bool fish = FishCaughtTotal >= 1;
                    int cur = (dock ? 1 : 0) + (fish ? 1 : 0);
                    q = MakeQ(12, !dock ? "修建河畔钓鱼台" : "前往溪边抛竿钓起鲜鱼",
                        cur, 2, cur >= 2, Vector2.zero, "river_dock",
                        !dock ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenFishing);
                    break;
                }
                case 13:
                {
                    bool tail = GetNodeLevel("tailor", 0) >= 1;
                    bool cloth = ClothesCraftedTotal >= 1 || Get(SurvRes.LinenShirt) >= 1;
                    bool hg = heroGearSum >= 1;
                    int cur = (tail ? 1 : 0) + (cloth ? 1 : 0) + (hg ? 1 : 0);
                    string txt = !tail ? "建造裁缝防具坊" : (!cloth ? "缝制耐磨麻布衣" : "为英雄打造 1 件工坊装备");
                    q = MakeQ(13, $"{txt} ({cur}/3)", cur, 3, cur >= 3, Vector2.zero,
                        !tail || !cloth ? "tailor" : null,
                        !tail ? QuestActionKind.BuildOrUpgradeNode : (!cloth ? QuestActionKind.OpenWorkshop : QuestActionKind.OpenHeroGrowth));
                    break;
                }

                // ==================== 第三章 · 产线成形 (Q14-Q21) ====================
                case 14:
                {
                    bool rn = GetNodeLevel("beast_ranch", 0) >= 1;
                    bool col = RanchCollectedTotal >= 1 || Get(SurvRes.Compost) >= 1;
                    int cur = (rn ? 1 : 0) + (col ? 1 : 0);
                    q = MakeQ(14, !rn ? "建造山林畜牧栏" : "畜牧栏投喂收获堆肥", cur, 2, cur >= 2,
                        Vector2.zero, "beast_ranch", !rn ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenRanchDrawer);
                    break;
                }
                case 15:
                {
                    int comp = Mathf.Min(CompostUsedTotal, 1);
                    bool tool = FarmToolLevel >= 2 || FishRodLevel >= 2;
                    int cur = comp + (tool ? 1 : 0);
                    q = MakeQ(15, comp < 1 ? "农田施用有机堆肥催熟" : "升级农具或鱼竿至 Lv.2",
                        cur, 2, cur >= 2, Vector2.zero, "farm_a",
                        comp < 1 ? QuestActionKind.OpenFarmDrawer : QuestActionKind.OpenFarmDrawer);
                    break;
                }
                case 16:
                {
                    bool stg5 = HordeWaveCleared >= 5;
                    bool bdg = equippedBadges >= 1;
                    int cur = (stg5 ? 1 : 0) + (bdg ? 1 : 0);
                    q = MakeQ(16, !stg5 ? $"推通迎击第 5 关解锁林砚 ({HordeWaveCleared}/5)" : "为英雄穿戴首枚战术徽章",
                        cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null,
                        !stg5 ? QuestActionKind.OpenBattle : QuestActionKind.OpenHeroGrowth);
                    break;
                }
                case 17:
                {
                    bool tal = talentSum >= 1;
                    bool mod8 = TotalTruckModLevel >= 8;
                    int cur = (tal ? 1 : 0) + (mod8 ? 1 : 0);
                    q = MakeQ(17, !tal ? "点亮 1 级车长天赋" : $"战车总改装达 Lv.8 进化二阶外观 ({TotalTruckModLevel}/8)",
                        cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenWarGarage);
                    break;
                }
                case 18:
                {
                    bool ht2 = GetNodeLevel("heat_tower", 0) >= 2;
                    bool h2 = GetNodeLevel("house_2", 0) >= 1;
                    int cur = (ht2 ? 1 : 0) + (h2 ? 1 : 0);
                    q = MakeQ(18, !ht2 ? "升级篝火供暖塔至 Lv.2" : "建造 2 号原木民居", cur, 2, cur >= 2,
                        Vector2.zero, !ht2 ? "heat_tower" : "house_2", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 19:
                {
                    bool gate = RoadOpened;
                    bool z0 = MaxClearedCityZone >= 0;
                    int cur = (gate ? 1 : 0) + (z0 ? 1 : 0);
                    q = MakeQ(19, !gate ? "打通【盘山公路关卡】解锁深度城区" : "击杀都市外环尸王解锁商业街",
                        cur, 2, cur >= 2, Vector2.zero, !gate ? "relic_road_gate" : null,
                        !gate ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenCityRun);
                    break;
                }
                case 20:
                {
                    bool trd = CaravanTradesTotal >= 1;
                    bool stg10 = HordeWaveCleared >= 10;
                    int cur = (trd ? 1 : 0) + (stg10 ? 1 : 0);
                    q = MakeQ(20, !trd ? "完成 1 次山口行商大宗贸易" : $"击败迎击第 10 关首领铁脊暴熊 ({HordeWaveCleared}/10)",
                        cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null,
                        !trd ? QuestActionKind.OpenCaravan : QuestActionKind.OpenBattle);
                    break;
                }
                case 21:
                {
                    bool bar = HasBarricade;
                    bool wt = HasWatchtower;
                    int cur = (bar ? 1 : 0) + (wt ? 1 : 0);
                    q = MakeQ(21, !bar ? "布设拒马防线" : "架设捕猎木哨塔", cur, 2, cur >= 2,
                        Vector2.zero, !bar ? "barricade" : "watchtower", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }

                // ==================== 第四章 · 深化经营 (Q22-Q29) ====================
                case 22:
                {
                    bool herb = GetNodeLevel("herb_hut", 0) >= 1;
                    bool med = MedsCraftedTotal >= 1 || Get(SurvRes.HerbPoultice) >= 1;
                    int cur = (herb ? 1 : 0) + (med ? 1 : 0);
                    q = MakeQ(22, !herb ? "建造山林草药坊" : "熬制止血草药包激活 2 阶满士气",
                        cur, 2, cur >= 2, Vector2.zero, "herb_hut",
                        !herb ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenWorkshop);
                    break;
                }
                case 23:
                {
                    bool bt = HeroMedalBreakthroughsTotal >= 1 || maxHeroLv >= 11;
                    bool bdgEnh = BadgeEnhancesTotal >= 1 || GetTotalBadgeEnhanceLevels() >= 1;
                    int cur = (bt ? 1 : 0) + (bdgEnh ? 1 : 0);
                    q = MakeQ(23, !bt ? "消耗英雄勋章完成首次 10 级英雄突破" : "精炼 1 次战术徽章（勋章升阶）",
                        cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenHeroGrowth);
                    break;
                }
                case 24:
                {
                    int gen = GeneratorRepaired ? 1 : 0;
                    q = MakeQ(24, $"修复山涧发电房提速全营地工坊 ({gen}/1)", gen, 1, gen >= 1,
                        Vector2.zero, "relic_generator", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 25:
                {
                    int z1 = MaxClearedCityZone >= 1 ? 1 : 0;
                    int lg = Mathf.Min(leaderGearSum, 4);
                    int cur = z1 + (lg >= 4 ? 1 : 0);
                    q = MakeQ(25, lg < 4 ? $"打造车长装具累计 4 阶 ({lg}/4)" : "击杀都市商业街尸王解锁汽修区",
                        cur, 2, cur >= 2, new Vector2(16.2f, 18.8f), null,
                        lg < 4 ? QuestActionKind.OpenWarGarage : QuestActionKind.OpenCityRun);
                    break;
                }
                case 26:
                {
                    int s15 = Mathf.Min(HordeWaveCleared, 15);
                    q = MakeQ(26, $"迎击推进至第 15 关解锁阿飒 ({s15}/15)", s15, 15, s15 >= 15,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 27:
                {
                    bool well2 = GetNodeLevel("relic_well", 0) >= 2;
                    bool fm2 = GetNodeLevel("farm_a", 0) >= 2;
                    int cur = (well2 ? 1 : 0) + (fm2 ? 1 : 0);
                    q = MakeQ(27, !well2 ? "升级石井至 Lv.2 开启自动灌溉" : "升级生态农田至 Lv.2",
                        cur, 2, cur >= 2, Vector2.zero, !well2 ? "relic_well" : "farm_a", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 28:
                {
                    int m16 = Mathf.Min(TotalTruckModLevel, 16);
                    q = MakeQ(28, $"战车总改装达 Lv.16 进化三阶重装 ({m16}/16)", m16, 16, m16 >= 16,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenWarGarage);
                    break;
                }
                case 29:
                {
                    int s20 = Mathf.Min(HordeWaveCleared, 20);
                    q = MakeQ(29, $"迎击推进至第 20 关解锁周博士 ({s20}/20)", s20, 20, s20 >= 20,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }

                // ==================== 第五章 · 疫病远征 (Q30-Q37) ====================
                case 30:
                {
                    int sh2 = ShelterLevel >= 2 ? 1 : 0;
                    int z2 = MaxClearedCityZone >= 2 ? 1 : 0;
                    int cur = sh2 + z2;
                    q = MakeQ(30, sh2 < 1 ? "升级避难所至 Lv.2 开放汽修区" : "击杀都市汽修区铁甲暴君",
                        cur, 2, cur >= 2, Vector2.zero, sh2 < 1 ? "shelter" : null,
                        sh2 < 1 ? QuestActionKind.BuildOrUpgradeNode : QuestActionKind.OpenCityRun);
                    break;
                }
                case 31:
                {
                    int s30 = Mathf.Min(HordeWaveCleared, 30);
                    q = MakeQ(31, $"击败第一幕终极首领·枯藤鹿皇 ({s30}/30)", s30, 30, s30 >= 30,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 32:
                {
                    int h3 = GetNodeLevel("house_3", 0) >= 1 ? 1 : 0;
                    int wh3 = GetNodeLevel("warehouse", 0) >= 3 ? 1 : 0;
                    int cur = h3 + wh3;
                    q = MakeQ(32, wh3 < 1 ? "升级物资仓库至 Lv.3" : "建造 3 号幸存者木楼",
                        cur, 2, cur >= 2, Vector2.zero, wh3 < 1 ? "warehouse" : "house_3", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 33:
                {
                    int resPct = Mathf.Min(LeaderHazardResistPct, 45);
                    q = MakeQ(33, $"强化车长防化服抗毒达 45% ({resPct}/45%)", resPct, 45, resPct >= 45,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenWarGarage);
                    break;
                }
                case 34:
                {
                    int z3 = MaxClearedCityZone >= 3 ? 1 : 0;
                    q = MakeQ(34, $"击杀都市急诊疫病区尸王 ({z3}/1)", z3, 1, z3 >= 1,
                        new Vector2(21.4f, 16.5f), null, QuestActionKind.OpenCityRun);
                    break;
                }
                case 35:
                {
                    int m24 = Mathf.Min(TotalTruckModLevel, 24);
                    q = MakeQ(35, $"战车总改装达 Lv.24 解锁四阶堡垒 ({m24}/24)", m24, 24, m24 >= 24,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenWarGarage);
                    break;
                }
                case 36:
                {
                    int s45 = Mathf.Min(HordeWaveCleared, 45);
                    q = MakeQ(36, $"迎击深入第二幕·推进至第 45 关 ({s45}/45)", s45, 45, s45 >= 45,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 37:
                {
                    int eliteAny = 0;
                    for (int z = 0; z < CityZoneThreatCleared.Length; z++) if (CityZoneThreatCleared[z] >= 2) eliteAny = 1;
                    q = MakeQ(37, $"通关任意城区【精英难度】搜打撤 ({eliteAny}/1)", eliteAny, 1, eliteAny >= 1,
                        new Vector2(21.4f, 16.5f), null, QuestActionKind.OpenCityRun);
                    break;
                }

                // ==================== 第六章 · 废土霸主 (Q38-Q44) ====================
                case 38:
                {
                    int sh3 = ShelterLevel >= 3 ? 1 : 0;
                    q = MakeQ(38, $"升级核心避难所至 Lv.3 ({sh3}/1)", sh3, 1, sh3 >= 1,
                        Vector2.zero, "shelter", QuestActionKind.BuildOrUpgradeNode);
                    break;
                }
                case 39:
                {
                    int s60 = Mathf.Min(HordeWaveCleared, 60);
                    q = MakeQ(39, $"击败第二幕终极首领·血藤母皇 ({s60}/60)", s60, 60, s60 >= 60,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 40:
                {
                    int z4 = MaxClearedCityZone >= 4 ? 1 : 0;
                    q = MakeQ(40, $"攻克军方总库重装坦克尸皇 ({z4}/1)", z4, 1, z4 >= 1,
                        new Vector2(21.4f, 16.5f), null, QuestActionKind.OpenCityRun);
                    break;
                }
                case 41:
                {
                    int lv22 = Mathf.Min(CampLevel, 22);
                    q = MakeQ(41, $"营地星级晋升至 Lv.22 ({lv22}/22)", lv22, 22, lv22 >= 22,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenResidentOrders);
                    break;
                }
                case 42:
                {
                    int s75 = Mathf.Min(HordeWaveCleared, 75);
                    q = MakeQ(42, $"迎击第三幕·推进至第 75 关 ({s75}/75)", s75, 75, s75 >= 75,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 43:
                {
                    int s90 = Mathf.Min(HordeWaveCleared, 90);
                    q = MakeQ(43, $"终极决战·击败第 90 关焦土督军 ({s90}/90)", s90, 90, s90 >= 90,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenBattle);
                    break;
                }
                case 44:
                {
                    int lv30 = Mathf.Min(CampLevel, 30);
                    q = MakeQ(44, $"传奇避难所·营地晋升至 Lv.30 ({lv30}/30)", lv30, 30, lv30 >= 30,
                        new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenResidentOrders);
                    break;
                }
                default:
                {
                    // 45+ 无尽里程碑循环任务（每轮交替：累计交单/都市出车/升级强化）
                    int loopIdx = idx - StoryQuestTotalSteps;
                    int kind = loopIdx % 3;
                    if (kind == 0)
                    {
                        int target = 40 + (loopIdx / 3 + 1) * 15;
                        int cur = Mathf.Min(OrdersCompletedTotal, target);
                        q = MakeQ(idx, $"无尽里程碑：累计交付订单 ({cur}/{target})", cur, target, cur >= target,
                            new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenResidentOrders);
                    }
                    else if (kind == 1)
                    {
                        int target = 15 + (loopIdx / 3 + 1) * 5;
                        int cur = Mathf.Min(CityRunsCompleted, target);
                        q = MakeQ(idx, $"无尽里程碑：累计都市搜打撤 ({cur}/{target})", cur, target, cur >= target,
                            new Vector2(21.4f, 16.5f), null, QuestActionKind.OpenCityRun);
                    }
                    else
                    {
                        int target = 20 + (loopIdx / 3 + 1) * 6;
                        int cur = Mathf.Min(GetTotalBadgeEnhanceLevels() + TotalTruckModLevel, target + 30);
                        q = MakeQ(idx, $"无尽里程碑：战车与徽章总精进 ({cur}/{target + 30})", cur, target + 30, cur >= target + 30,
                            new Vector2(16.2f, 18.8f), null, QuestActionKind.OpenWarGarage);
                    }
                    break;
                }
            }
            return WrapNodeDiscoveryQuest(q);
        }

        static QuestInfo MakeQ(int step, string text, int cur, int max, bool done, Vector2 focus, string nodeId, QuestActionKind act)
        {
            return new QuestInfo
            {
                step = step, text = text, cur = cur, max = max, done = done,
                focusGrid = focus, targetNodeId = nodeId, actionKind = act,
            };
        }

        public bool ClaimCurrentQuestRewardV2(out string rewardMsg)
        {
            QuestInfo q = GetCurrentQuestV2();
            if (!q.done) { rewardMsg = null; return false; }

            int s = QuestIndex;
            int xpRw = 45 + s * 16;
            int coinRw = Mathf.RoundToInt((90 + s * 35) * Mathf.Min(3.5f, 1f + s * 0.04f));
            string extra = "";

            switch (s)
            {
                case 0: xpRw = 50; coinRw = 100; Add(SurvRes.Wood, 8, true); Add(SurvRes.SeedVeggie, 2, true); extra = " · 原木+8 · 鲜蔬种+2"; break;
                case 1: xpRw = 45; coinRw = 110; Add(SurvRes.Wood, 10, true); extra = " · 原木+10"; break;
                case 2: xpRw = 55; coinRw = 120; Add(SurvRes.Plank, 4, true); Add(SurvRes.SeedFlax, 2, true); extra = " · 厚木板+4 · 亚麻种+2"; break;
                case 3: xpRw = 65; coinRw = 140; Add(SurvRes.Ration, 4, true); extra = " · 口粮+4"; break;
                case 4: xpRw = 75; coinRw = 160; Add(SurvRes.HeroExp, 240, true); extra = " · 英雄经验+240"; break;
                case 5: xpRw = 85; coinRw = 180; Add(SurvRes.HeroMedal, 2, true); Add(SurvRes.Scrap, 8, true); extra = " · 勋章+2 · 废铁+8"; break;
                case 6: xpRw = 100; coinRw = 220; Add(SurvRes.Plank, 8, true); Add(SurvRes.Scrap, 8, true); extra = " · 厚木板+8 · 废铁+8"; break;
                case 7: xpRw = 110; coinRw = 240; Add(SurvRes.Ration, 4, true); Add(SurvRes.Nails, 6, true); extra = " · 口粮+4 · 铁钉+6"; break;
                case 8: xpRw = 130; coinRw = 300; Add(SurvRes.Parts, 4, true); Add(SurvRes.Blueprint, 2, true); extra = " · 电子件+4 · 手稿+2"; break;
                case 9: xpRw = 120; coinRw = 280; Add(SurvRes.HeroExp, 500, true); Add(SurvRes.RecruitTicket, 1, true); extra = " · 经验+500 · 招募卡+1"; break;
                case 10: xpRw = 130; coinRw = 320; Add(SurvRes.SpeedHourglass, 2, true); Add(SurvRes.Water, 6, true); extra = " · 沙漏+2 · 净水+6"; break;
                case 11: xpRw = 135; coinRw = 340; Add(SurvRes.Plank, 8, true); Add(SurvRes.Nails, 4, true); extra = " · 厚木板+8 · 铁钉+4"; break;
                case 12: xpRw = 140; coinRw = 360; Add(SurvRes.Cloth, 6, true); FishBait = Mathf.Min(MaxFishBait, FishBait + 5); extra = " · 麻布+6 · 鱼饵+5"; break;
                default:
                    if (s % 4 == 0) { Add(SurvRes.RecruitTicket, 1, true); Add(SurvRes.Blueprint, 3, true); extra = " · 招募卡+1 · 手稿+3"; }
                    else if (s % 4 == 1) { Add(SurvRes.HeroMedal, 3, true); Add(SurvRes.MutantChip, 2, true); extra = " · 勋章+3 · 芯片+2"; }
                    else if (s % 4 == 2) { Add(SurvRes.SpeedHourglass, 2, true); Add(SurvRes.Parts, 4, true); extra = " · 沙漏+2 · 电子件+4"; }
                    else { Add(SurvRes.Blueprint, 3, true); Add(SurvRes.SkillBook, 8, true); extra = " · 手稿+3 · 技能书+8"; }
                    break;
            }

            Coins += coinRw;
            QuestIndex++;
            AddXp(xpRw, q.focusGrid);
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
            rewardMsg = $"主线奖励：经验+{xpRw} · 铜币+{coinRw}{extra}";
            return true;
        }
    }
}
