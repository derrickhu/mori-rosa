using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Mori.ForestSlice.EditorTools
{
    /// <summary>
    /// 《末日囤货狂》v1.0.23 商业化节奏、经济闭环、45步主线与30天三档玩家数值跑道自动化审计器。
    /// 直接驱动真实 ForestSurvivalSim 运行，确保零死锁、零刷资源漏洞、零整数溢出、全系统闭环绿灯。
    /// </summary>
    public static class MoriEconomyRunwayAudit
    {
        [MenuItem("Mori/Audit/Run Full Commercial Pacing & 30-Day Economy Audit")]
        public static string RunAllAudits()
        {
            var sb = new StringBuilder();
            int passed = 0;
            int failed = 0;

            void RunCase(string name, Action fn)
            {
                try
                {
                    fn();
                    passed++;
                    sb.AppendLine($"[PASS] {name}");
                }
                catch (Exception ex)
                {
                    failed++;
                    sb.AppendLine($"[FAIL] {name}: {ex.Message}");
                }
            }

            RunCase("01_T0_CleanFtueAndFeatureGates", Audit_T0_CleanFtueAndFeatureGates);
            RunCase("02_RealBuildTimers_NoShrinkBug_And_NoFreeInstant", Audit_RealBuildTimersAndNoFreeInstant);
            RunCase("03_WorkshopTimingFloors_And_QueueCaps", Audit_WorkshopTimingFloorsAndQueueCaps);
            RunCase("04_AntiExploit_Caravan_CityRationFuel_FishBait_FarmTend", Audit_AntiExploitSeals);
            RunCase("05_45QuestSpine_FullSystemCoverage_And_Endless", Audit_45QuestSpineCoverage);
            RunCase("06_HeroMedalBreakthrough_BadgeEnhance_And_TruckHalo", Audit_HeroMedalBadgeAndHalo);
            RunCase("07_City5Zones_3Tiers_And_LegacySaveMigration", Audit_CityZonesAndLegacyMigration);
            RunCase("08_Daily9Tasks_5Chests_7DayGoals_And_AdCaps", Audit_RetentionAndAdCaps);
            RunCase("09_FishMarket_And_RanchCompostCoupling", Audit_FishMarketAndCompost);
            RunCase("10_30Day_ThreeArchetypes_EconomyRunway", Audit_30DayThreeArchetypes);

            string summary = $"=== Mori Commercial Pacing Audit: {passed}/{passed + failed} PASSED ===\n" + sb;
            if (failed > 0) Debug.LogError(summary);
            else Debug.Log(summary);
            return summary;
        }

        static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        static void Audit_T0_CleanFtueAndFeatureGates()
        {
            var sim = new ForestSurvivalSim();
            Assert(sim.IsFeatureUnlocked(FeatureGateId.Build), "t=0s Build must be unlocked");
            FeatureGateId[] lockedAtT0 =
            {
                FeatureGateId.Orders, FeatureGateId.Delegation, FeatureGateId.Battle,
                FeatureGateId.HeroGrowth, FeatureGateId.Bag, FeatureGateId.RadioGacha,
                FeatureGateId.WarGarage, FeatureGateId.CityScavenge, FeatureGateId.Fishing,
                FeatureGateId.DailyAndSevenDay, FeatureGateId.BadgeEnhance
            };
            foreach (var g in lockedAtT0)
                Assert(!sim.IsFeatureUnlocked(g), $"t=0s gate {g} must be locked");

            Assert(!sim.IsLeaderOutfitTierUnlocked(OutfitTier.Reinforced), "t=0s Reinforced outfit must be locked");
            Assert(!sim.IsLeaderOutfitTierUnlocked(OutfitTier.Armored), "t=0s Armored outfit must be locked");

            CampNode truck = sim.Find("relic_truck");
            CampNode road = sim.Find("relic_road_gate");
            Assert(truck != null && truck.unlockPlayerLv == 3, $"relic_truck unlockPlayerLv expected 3, got {truck?.unlockPlayerLv}");
            Assert(road != null && road.unlockPlayerLv == 6, $"relic_road_gate unlockPlayerLv expected 6, got {road?.unlockPlayerLv}");
            Assert(ForestSurvivalSim.MaxCampLevel == 30, "MaxCampLevel must be 30");
            Assert(ForestSurvivalSim.MaxTruckSlotLv == 6, "MaxTruckSlotLv must be 6");
        }

        static void Audit_RealBuildTimersAndNoFreeInstant()
        {
            float d1 = ForestSurvivalSim.GetBaseBuildDurationSec("sawmill", 1);
            float d2 = ForestSurvivalSim.GetBaseBuildDurationSec("sawmill", 2);
            float d3 = ForestSurvivalSim.GetBaseBuildDurationSec("sawmill", 3);
            Assert(d1 >= 5f && d2 >= 180f && d2 > d1 && d3 > d2, $"Sawmill build durations must strictly grow: {d1}, {d2}, {d3}");

            float s2 = ForestSurvivalSim.GetBaseBuildDurationSec("shelter", 2);
            float s3 = ForestSurvivalSim.GetBaseBuildDurationSec("shelter", 3);
            Assert(s3 > s2 && s2 >= 180f, $"Shelter build durations must be commercial scale: {s2}, {s3}");

            var sim = new ForestSurvivalSim();
            CampNode saw = sim.Find("sawmill");
            saw.state = NodeState.Discovered;
            sim.Add(SurvRes.Wood, 100);
            sim.Coins = 1000;
            Assert(sim.StartBuildOrUpgrade(saw, out string err), $"Build sawmill failed: {err}");
            Assert(saw.state == NodeState.Constructing && saw.buildDuration >= 3.5f, $"Sawmill duration invalid: {saw.buildDuration}");

            // 模拟长工期节点：剩余 > 15s 不允许免费秒完
            saw.buildDuration = 120f;
            saw.buildTimer = 0f;
            Assert(!sim.CanFreeFinishBuild(saw), "Cannot free finish when rem=120s");
            Assert(!sim.TryFreeFinishNodeBuild(saw, out _), "TryFreeFinishNodeBuild must fail when rem=120s");

            // 单施工队硬拦截
            CampNode kit = sim.Find("kitchen");
            kit.state = NodeState.Discovered;
            Assert(!sim.StartBuildOrUpgrade(kit, out string qErr), "2nd concurrent build must be blocked without 2nd builder queue");
            Assert(qErr.Contains("施工队"), $"Unexpected queue error: {qErr}");

            // 推进至剩余 10s -> 可免费收尾
            saw.buildTimer = 110f;
            Assert(sim.CanFreeFinishBuild(saw), "CanFreeFinishBuild must be true at rem=10s");
            Assert(sim.TryFreeFinishNodeBuild(saw, out _), "TryFreeFinishNodeBuild must succeed at rem=10s");
            Assert(saw.state == NodeState.ReadyToHammer, "Node must enter ReadyToHammer");
        }

        static void Audit_WorkshopTimingFloorsAndQueueCaps()
        {
            var sim = new ForestSurvivalSim();
            CampNode saw = sim.Find("sawmill");
            saw.state = NodeState.Active;
            saw.level = 1;
            Assert(ForestSurvivalSim.GetWorkshopSlotCap(saw) == 4, $"Lv.1 workshop cap expected 4, got {ForestSurvivalSim.GetWorkshopSlotCap(saw)}");
            saw.level = 4;
            Assert(ForestSurvivalSim.GetWorkshopSlotCap(saw) == 10, $"Lv.4 workshop cap expected 10, got {ForestSurvivalSim.GetWorkshopSlotCap(saw)}");

            sim.Add(SurvRes.Wood, 100);
            WorkshopRecipe[] sawRecipes = sim.GetWorkshopRecipes(saw);
            Assert(sim.TryEnqueueRecipe(saw, sawRecipes[0], out string msg), $"Enqueue failed: {msg}");
            Assert(saw.queue.Count == 1 && saw.queue[0].duration >= 8f, $"Queue item duration below floor: {saw.queue[0].duration}");

            // 0 沙漏且剩余 > 5s 时禁止免费秒完
            sim.Add(SurvRes.SpeedHourglass, -sim.Get(SurvRes.SpeedHourglass));
            saw.queue[0].timer = 0f;
            saw.queue[0].duration = 30f;
            Assert(!sim.SpeedUpWorkshopFirstSlot(saw), "Workshop slot 0 cannot free instant when rem=30s and 0 hourglass");

            // 剩余 4s 时允许免费收尾
            saw.queue[0].timer = 26f;
            Assert(sim.SpeedUpWorkshopFirstSlot(saw), "Workshop slot 0 must free-finish when rem=4s");
            Assert(saw.queue.Count == 0, "Queue item must finish");
        }

        static void Audit_AntiExploitSeals()
        {
            var sim = new ForestSurvivalSim();
            sim.Coins = 5000;
            sim.Add(SurvRes.Ration, 100);

            // 1. 行商招募卡 2/日 限购 + 营地等级动态溢价（杜绝180币无限抽卡）
            sim.CampLevel = 3;
            sim.Coins = 10000;
            int p1 = sim.GetDailyCaravanTicketPrice();
            Assert(p1 >= 900, $"Caravan ticket price too cheap: {p1}");
            Assert(sim.TryBuyDailyCaravanTicket(out _), "1st ticket buy must succeed");
            Assert(sim.TryBuyDailyCaravanTicket(out _), "2nd ticket buy must succeed");
            Assert(!sim.TryBuyDailyCaravanTicket(out _), "3rd ticket buy must be blocked");
            Assert(sim.TryBuyDailyCaravanSkillBooks(out _), "1st book buy must succeed");
            Assert(sim.TryBuyDailyCaravanSkillBooks(out _), "2nd book buy must succeed");
            Assert(!sim.TryBuyDailyCaravanSkillBooks(out _), "3rd book buy must be blocked");

            // 2. 丧尸城 0 口粮 & 0 燃油硬拦截
            CampNode truck = sim.Find("relic_truck");
            truck.state = NodeState.Active;
            truck.level = 1;
            sim.Add(SurvRes.Ration, -sim.Get(SurvRes.Ration)); // 归零口粮
            Assert(!sim.TryConsumeCityRunEntryCost(0, 0, out _), "0 ration must block city launch");

            sim.Add(SurvRes.Ration, 20);
            sim.DieselFuel = 0;
            Assert(!sim.TryConsumeCityRunEntryCost(0, 0, out _), "0 diesel fuel must block city launch");

            sim.DieselFuel = 3;
            Assert(sim.TryConsumeCityRunEntryCost(0, 0, out _), "Valid fuel + ration must launch Zone 0");
            Assert(sim.DieselFuel == 2, "DieselFuel must decrement by 1");

            // 3. 垂钓万能鱼饵硬消耗
            sim.FishBait = 1;
            Assert(sim.TryConsumeFishBaitForCast(out _), "1st cast with 1 bait must pass");
            Assert(sim.FishBait == 0, "Bait must reach 0");
            Assert(!sim.TryConsumeFishBaitForCast(out _), "Cast at 0 bait must be blocked");

            // 4. 农田单茬限 1 次免费浇水
            CampNode farm = sim.Find("farm_a");
            farm.state = NodeState.Active;
            farm.level = 1;
            sim.Add(SurvRes.SeedVeggie, 5);
            Assert(sim.TryPlantFarmPlot(0, CropSeedKind.Veggie, false, out _), "Plant plot 0 failed");
            Assert(sim.TryTendGrowingFarmPlot(0, out _, out _, out _), "1st free tend must pass");
            Assert(!sim.TryTendGrowingFarmPlot(0, out _, out _, out _), "2nd free tend in same cycle must be blocked");
        }

        static void Audit_45QuestSpineCoverage()
        {
            var sim = new ForestSurvivalSim();
            var kindsSeen = new HashSet<ForestSurvivalSim.QuestActionKind>();
            // 先扫描空营地态（验证建房/拓荒路由），再扫描关键设施已建成态（验证工坊/农牧/垂钓/都市/战车路由）
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1)
                {
                    foreach (var n in sim.Nodes)
                    {
                        n.state = NodeState.Active;
                        n.level = 1;
                    }
                    sim.CampLevel = 15;
                    sim.OrdersCompletedTotal = 1;
                }
                for (int step = 0; step < ForestSurvivalSim.StoryQuestTotalSteps; step++)
                {
                    sim.QuestIndex = step;
                    var q = sim.GetCurrentQuest();
                    Assert(!string.IsNullOrEmpty(q.text), $"Quest step {step} has empty text");
                    Assert(q.max >= 1, $"Quest step {step} has invalid max {q.max}");
                    kindsSeen.Add(q.actionKind);
                }
            }

            ForestSurvivalSim.QuestActionKind[] requiredKinds =
            {
                ForestSurvivalSim.QuestActionKind.FocusWorld,
                ForestSurvivalSim.QuestActionKind.BuildOrUpgradeNode,
                ForestSurvivalSim.QuestActionKind.OpenWorkshop,
                ForestSurvivalSim.QuestActionKind.OpenFarmDrawer,
                ForestSurvivalSim.QuestActionKind.OpenRanchDrawer,
                ForestSurvivalSim.QuestActionKind.OpenResidentOrders,
                ForestSurvivalSim.QuestActionKind.OpenHeroDelegation,
                ForestSurvivalSim.QuestActionKind.OpenHeroGrowth,
                ForestSurvivalSim.QuestActionKind.OpenBattle,
                ForestSurvivalSim.QuestActionKind.OpenCaravan,
                ForestSurvivalSim.QuestActionKind.OpenWarGarage,
                ForestSurvivalSim.QuestActionKind.OpenCityRun,
                ForestSurvivalSim.QuestActionKind.OpenFishing,
            };
            foreach (var k in requiredKinds)
                Assert(kindsSeen.Contains(k), $"45-Quest spine missing system ActionKind: {k}");

            // Endless loop check at step 45..49
            for (int step = 45; step < 50; step++)
            {
                sim.QuestIndex = step;
                var q = sim.GetCurrentQuest();
                Assert(!string.IsNullOrEmpty(q.text) && q.max >= 1, $"Endless quest {step} invalid");
            }
        }

        static void Audit_HeroMedalBadgeAndHalo()
        {
            var sim = new ForestSurvivalSim();
            sim.CampLevel = 12; // MaxHeroLevelCap = 36
            sim.Coins = 10000;
            sim.Add(SurvRes.HeroExp, 100000);
            sim.UnlockHero("dachui", silent: true);
            HeroSpec h = sim.Heroes[0];
            h.level = 10;

            // Lv.10 -> Lv.11 需要 1 枚英雄勋章突破，Lv.20 -> Lv.21 需要 2 枚
            Assert(ForestSurvivalSim.GetHeroBreakthroughMedalCost(10) == 1 && ForestSurvivalSim.GetHeroBreakthroughMedalCost(20) == 2,
                $"Breakthrough cost unexpected: lv10={ForestSurvivalSim.GetHeroBreakthroughMedalCost(10)} lv20={ForestSurvivalSim.GetHeroBreakthroughMedalCost(20)}");
            sim.Add(SurvRes.HeroMedal, -sim.Get(SurvRes.HeroMedal));
            Assert(!sim.TryLevelUpHeroWithExp(0, out _), "Lv.10->11 must fail without HeroMedal");

            sim.Add(SurvRes.HeroMedal, 20);
            Assert(sim.TryLevelUpHeroWithExp(0, out _), "Lv.10->11 must pass with HeroMedal");
            Assert(h.level == 11 && sim.HeroMedalBreakthroughsTotal == 1, "Hero must reach Lv.11 and increment breakthrough counter");

            // 徽章精炼 + 战力提升验证
            int powBefore = sim.CalcHeroFullStats(0, 0, false).combatPower;
            sim.AddBadge(TacticalBadgeId.ThornShield, 1);
            Assert(sim.TryEnhanceTacticalBadge(TacticalBadgeId.ThornShield, out _), "Badge enhance must succeed");
            int powAfterBadge = sim.CalcHeroFullStats(0, 0, false).combatPower;
            Assert(powAfterBadge > powBefore, $"Badge enhance must raise hero power: {powBefore} -> {powAfterBadge}");

            // 战车营地光环反哺
            sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam] = 6;
            sim.TruckChassisLvs[(int)TruckChassisSlot.BodyArmor] = 6;
            sim.TruckChassisLvs[(int)TruckChassisSlot.TurboEngine] = 6;
            float halo = sim.GetTruckCampHaloPct();
            Assert(halo >= 0.02f && halo <= 0.1801f, $"Truck camp halo out of range: {halo}");
            int powAfterTruck = sim.CalcHeroFullStats(0, 0, false).combatPower;
            Assert(powAfterTruck > powAfterBadge, $"Truck halo must raise hero power: {powAfterBadge} -> {powAfterTruck}");
        }

        static void Audit_CityZonesAndLegacyMigration()
        {
            var sim = new ForestSurvivalSim();
            CampNode truck = sim.Find("relic_truck");
            truck.state = NodeState.Active;
            truck.level = 1;
            // 未修路障即可开 Zone 0，但不可开 Zone 1
            Assert(sim.IsCityZoneUnlocked(0), "Zone 0 must unlock when TruckRepaired");
            Assert(!sim.IsCityZoneUnlocked(1), "Zone 1 must stay locked before RoadOpened");
            Assert(sim.IsCityThreatTierUnlocked(0, 0), "Zone 0 Normal must be unlocked");
            Assert(!sim.IsCityThreatTierUnlocked(0, 1), "Zone 0 Elite must stay locked before Normal clear");

            // 模拟 v1.0.22 老存档迁移
            var legacy = new ForestSurvivalSim();
            legacy.PacingSchemaVersion = 0;
            legacy.CampLevel = 8;
            legacy.MaxClearedCityZone = 2;
            CampNode well = legacy.Find("relic_well");
            well.state = NodeState.Active;
            well.level = 2;
            well.maxStored = 10; // 老存档可能未刷新
            legacy.SyncLegacyProgression(fromLegacySave: true);
            Assert(legacy.PacingSchemaVersion == ForestSurvivalSim.CurrentPacingSchemaVersion, "Schema must upgrade to v2");
            Assert(legacy.DieselFuel == ForestSurvivalSim.MaxDieselFuel, "Legacy migration must seed full diesel fuel");
            Assert(legacy.CityZoneThreatCleared[0] >= 1 && legacy.CityZoneThreatCleared[1] >= 1, "Cleared zones must migrate");
            Assert(well.maxStored >= 20, $"RelicWell Lv2 maxStored restore failed: {well.maxStored}");
        }

        static void Audit_RetentionAndAdCaps()
        {
            var sim = new ForestSurvivalSim();
            sim.EnsureDailyReset(20261213);
            DailyTaskInfo[] tasks = sim.GetDailyTasks();
            Assert(tasks.Length == 9, $"Expected 9 daily tasks, got {tasks.Length}");

            sim.DailyOrdersDone = 5;
            sim.DailyCraftsDone = 6;
            sim.DailyCityRunsDone = 2;
            sim.DailyBattleDone = 3;
            sim.DailyUpgradesDone = 2;
            sim.DailyGatherActionsDone = 10;
            sim.DailyPatrolClaimed = 1;
            sim.DailyRadioOrTradeDone = 2;
            sim.DailyAdsWatched = 3;
            for (int i = 0; i < 9; i++)
                Assert(sim.TryClaimDailyTask(i, out _), $"Claim daily task {i} failed");
            Assert(sim.GetDailyActivityPoints() >= 100, $"Activity points expected >=100, got {sim.GetDailyActivityPoints()}");
            for (int c = 0; c < 5; c++)
                Assert(sim.TryClaimDailyChest(c, out _), $"Claim daily chest {c} failed");

            // 7日目标按天解锁校验 (14项: 每日2项)
            sim.LoginDayCount = 1;
            SevenDayGoalInfo[] g1 = sim.GetSevenDayGoals();
            Assert(g1.Length == 14 && g1[0].dayUnlocked && g1[1].dayUnlocked && !g1[2].dayUnlocked, "Day 1 must only unlock D1 goals");
            sim.LoginDayCount = 7;
            SevenDayGoalInfo[] g7 = sim.GetSevenDayGoals();
            Assert(g7[13].dayUnlocked, "Day 7 must unlock D7 goals");

            // 激励视频每日封顶校验
            int cap = ForestSurvivalSim.GetAdDailyLimit(MoriAdPlacement.CityFuelRefill);
            for (int k = 0; k < cap; k++)
            {
                Assert(sim.CanWatchAd(MoriAdPlacement.CityFuelRefill, out _), $"Ad {k} should be allowed");
                sim.RecordAdWatched(MoriAdPlacement.CityFuelRefill);
            }
            Assert(!sim.CanWatchAd(MoriAdPlacement.CityFuelRefill, out _), "Exceeding daily ad cap must be blocked");
        }

        static void Audit_FishMarketAndCompost()
        {
            var sim = new ForestSurvivalSim();
            CampNode ranch = sim.Find("beast_ranch");
            ranch.state = NodeState.Active;
            ranch.level = 1;
            sim.Add(SurvRes.Fish, 100);
            sim.Add(SurvRes.Veggie, 10);
            sim.FishBait = 5;
            Assert(sim.TryBuyFishMarketOffer(0, out _), "FishMarket offer 0 must pass");
            Assert(sim.TryBuyFishMarketOffer(2, out _), "FishMarket hourglass offer must pass");
            Assert(sim.Get(SurvRes.SpeedHourglass) >= 1, "Must receive SpeedHourglass");
            Assert(sim.TryCraftFishCompost(out _), "Fish compost must pass");
            Assert(sim.Get(SurvRes.Compost) >= 2, "Must receive Compost");
            Assert(sim.TryCraftFishBait(out _), "Veggie -> FishBait must pass");
            Assert(sim.FishBait == 8, $"FishBait expected 8, got {sim.FishBait}");
        }

        static void Audit_30DayThreeArchetypes()
        {
            // 三档玩家 30 天模拟：轻度休闲 / 标准主力 / 硬核冲榜
            string[] names = { "Casual", "Standard", "Hardcore" };
            int[] ordersPerDay = { 4, 8, 12 };
            int[] cityRunsPerDay = { 1, 3, 5 };
            int[] battlesPerDay = { 1, 3, 4 };
            int[] adsPerDay = { 1, 5, 8 };

            for (int a = 0; a < 3; a++)
            {
                var sim = new ForestSurvivalSim();
                sim.UnlockHero("dachui", silent: true);
                sim.UnlockHero("xiaotang", silent: true);
                sim.UnlockHero("leimeng", silent: true);
                sim.UnlockHero("linyan", silent: true);
                sim.UnlockHero("tieshu", silent: true);
                sim.EnsureCombatSquad();
                sim.AutoDeployRecommendedFormation();
                sim.AddBadge(TacticalBadgeId.ThornShield, 2);
                sim.AddBadge(TacticalBadgeId.EagleScope, 2);

                int prevPower = sim.CalcDeployedSquadPower();
                int medalSpent = 0;

                for (int day = 1; day <= 30; day++)
                {
                    sim.EnsureDailyReset(20261200 + day);

                    // 1. 模拟每日离线上线巡逻与燃料恢复
                    sim.PatrolAccumSec = Mathf.Min(43200f, sim.PatrolAccumSec + (a == 0 ? 28800f : 43200f));
                    sim.TryClaimPatrolChest(out _, out _, out _, out _, doubleReward: a >= 1);
                    sim.TickCommercialPacingTimers(43200f, out _, out _);

                    // 2. 模拟每日订单 + 营地建造经验推进
                    int xpDay = ordersPerDay[a] * (28 + sim.CampLevel * 9);
                    sim.AddXp(xpDay, Vector2.zero);
                    sim.Coins += ordersPerDay[a] * Mathf.RoundToInt(42 * sim.GetStageEconomyScale());

                    // 3. 模拟丧尸城搜刮掉落（燃油限制）
                    for (int cr = 0; cr < cityRunsPerDay[a] && sim.DieselFuel > 0; cr++)
                    {
                        sim.DieselFuel--;
                        sim.Add(SurvRes.Blueprint, 2 + a, false);
                        sim.Add(SurvRes.MutantChip, 2 + a, false);
                        sim.Add(SurvRes.HeroMedal, 1 + (a >= 1 ? 1 : 0), false);
                    }

                    // 4. 模拟战车改装（6阶上限）
                    if (sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam] < ForestSurvivalSim.MaxTruckSlotLv && day % (4 - a) == 0)
                        sim.TruckChassisLvs[(int)TruckChassisSlot.FrontRam]++;
                    if (sim.TruckChassisLvs[(int)TruckChassisSlot.BodyArmor] < ForestSurvivalSim.MaxTruckSlotLv && day % (5 - a) == 0)
                        sim.TruckChassisLvs[(int)TruckChassisSlot.BodyArmor]++;

                    // 5. 模拟主力 5 英雄升级与 10 级英雄勋章突破
                    for (int hIdx = 0; hIdx < 5; hIdx++)
                    {
                        for (int tries = 0; tries < 3; tries++)
                        {
                            HeroSpec h = sim.Heroes[hIdx];
                            int mBefore = sim.Get(SurvRes.HeroMedal);
                            if (sim.TryLevelUpHeroWithExp(hIdx, out _))
                            {
                                int mAfter = sim.Get(SurvRes.HeroMedal);
                                if (mBefore > mAfter) medalSpent += (mBefore - mAfter);
                            }
                            else break;
                        }
                    }

                    // 6. 模拟徽章精炼消耗英雄勋章
                    if (sim.IsFeatureUnlocked(FeatureGateId.BadgeEnhance))
                    {
                        int mBefore = sim.Get(SurvRes.HeroMedal);
                        if (sim.TryEnhanceTacticalBadge(TacticalBadgeId.ThornShield, out _))
                            medalSpent += Mathf.Max(0, mBefore - sim.Get(SurvRes.HeroMedal));
                    }

                    // 7. 模拟主线迎击推进
                    int curPow = sim.CalcDeployedSquadPower();
                    for (int b = 0; b < battlesPerDay[a]; b++)
                    {
                        if (sim.CurrentBattleStage > ForestSurvivalSim.MaxBattleStages) break;
                        var st = sim.GetBattleStageSpec(sim.CurrentBattleStage);
                        if (curPow >= st.recommendedPower * 0.85f)
                        {
                            sim.Coins += st.rewardCoins;
                            sim.Add(SurvRes.HeroExp, st.rewardHeroExp, false);
                            sim.Add(SurvRes.HeroMedal, st.isBossStage ? 3 : 1, false);
                            sim.HordeWaveCleared = Mathf.Max(sim.HordeWaveCleared, sim.CurrentBattleStage);
                        }
                    }

                    // 8. 观影激励计数（受每日上限约束）
                    sim.DailyAdsWatched = Mathf.Min(9, adsPerDay[a]);
                    for (int m = 0; m < 4; m++) sim.TryClaimDailyAdMilestone(m, out _);

                    // 每日不变量检查
                    Assert(sim.Coins >= 0 && sim.Coins < 50_000_000, $"{names[a]} Day {day} Coins overflow/negative: {sim.Coins}");
                    Assert(sim.CampLevel >= 1 && sim.CampLevel <= ForestSurvivalSim.MaxCampLevel, $"{names[a]} Day {day} CampLevel invalid: {sim.CampLevel}");
                    Assert(curPow >= prevPower, $"{names[a]} Day {day} power regressed: {prevPower} -> {curPow}");
                    prevPower = curPow;

                    if (day == 1)
                        Assert(sim.CampLevel <= 12, $"{names[a]} Day 1 blew past early game too fast: Lv.{sim.CampLevel}");
                }

                int minExpectedLv = a == 0 ? 12 : (a == 1 ? 16 : 19);
                Assert(medalSpent > 0, $"{names[a]} HeroMedal was NEVER consumed across 30 days!");
                Assert(sim.CampLevel >= minExpectedLv, $"{names[a]} Day 30 CampLevel too stalled: Lv.{sim.CampLevel} < {minExpectedLv}");
                Debug.Log($"[Runway30D][{names[a]}] D30 CampLv={sim.CampLevel}/30, SquadPow={prevPower}, StageCleared={sim.HordeWaveCleared}/90, MedalsSpent={medalSpent}, Coins={sim.Coins}");
            }
        }
    }
}
