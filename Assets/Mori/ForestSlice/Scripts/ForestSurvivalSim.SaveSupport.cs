using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// ForestSurvivalSim 存档快照导出/恢复、离线挂机结算与轻量状态签名（用于自动脏检测）。
    /// </summary>
    public sealed partial class ForestSurvivalSim
    {
        public bool HasStoryFlag(string flag) => !string.IsNullOrEmpty(flag) && _storyFlags.Contains(flag);

        public void AddStoryFlag(string flag)
        {
            if (!string.IsNullOrEmpty(flag))
                _storyFlags.Add(flag);
        }

        public WorkshopRecipe FindRecipeById(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return null;
            WorkshopRecipe[][] tables =
            {
                SawmillRecipes, SmithyRecipes, TailorRecipes, KitchenRecipes, HerbHutRecipes,
            };
            for (int t = 0; t < tables.Length; t++)
            {
                var arr = tables[t];
                if (arr == null) continue;
                for (int i = 0; i < arr.Length; i++)
                    if (arr[i] != null && arr[i].id == recipeId) return arr[i];
            }
            return null;
        }

        /// <summary>将 Sim 重置为纯净初始状态（供读档前清空残留或 GM 重开新档使用）。</summary>
        public void ResetToFreshDefaults()
        {
            foreach (SurvRes r in Enum.GetValues(typeof(SurvRes)))
                _res[r] = 0;

            _res[SurvRes.Wood] = 10;
            _res[SurvRes.Ration] = 6;
            _res[SurvRes.Veggie] = 2;
            _res[SurvRes.Cloth] = 2;
            _res[SurvRes.SeedVeggie] = 3;
            _res[SurvRes.SeedFlax] = 2;
            _res[SurvRes.SeedHerb] = 1;
            _res[SurvRes.HeroExp] = 600;
            _res[SurvRes.RecruitTicket] = 5;
            _res[SurvRes.SkillBook] = 15;
            _res[SurvRes.ChoiceResBox] = 2;
            _res[SurvRes.SpeedHourglass] = 2;

            _revealedRes.Clear();
            _revealedRes.Add(SurvRes.Wood);
            _revealedRes.Add(SurvRes.Ration);
            _revealedRes.Add(SurvRes.HeroExp);
            _revealedRes.Add(SurvRes.RecruitTicket);
            _revealedRes.Add(SurvRes.SkillBook);
            _revealedRes.Add(SurvRes.ChoiceResBox);
            _revealedRes.Add(SurvRes.SpeedHourglass);
            _revealedRes.Add(SurvRes.MutantChip);

            _storyFlags.Clear();
            _unlockedFormations.Clear();
            _unlockedFormations.Add(TacticalFormationId.StandardLine);
            SelectedFormation = TacticalFormationId.StandardLine;
            for (int i = 0; i < FormationSlots.Length; i++) FormationSlots[i] = -1;

            OwnedBadges.Clear();
            foreach (TacticalBadgeId b in Enum.GetValues(typeof(TacticalBadgeId)))
            {
                if (b != TacticalBadgeId.None) OwnedBadges[b] = 0;
            }
            OwnedBadges[TacticalBadgeId.EnergyCore] = 1;

            CampLevel = 1;
            CampXp = 0;
            Coins = 120;
            HordeWaveCleared = 0;
            AutoChainNextStage = false;
            AutoReplantFarm = true;
            AutoFeedRanch = true;
            AutoExchangeUniversalShards = true;
            PatrolAccumSec = 480f;
            TotalRecruitPulls = 0;
            RecruitPityCounter = 0;
            _gmUnlockFullSquad = false;
            _manualFormationEdited = false;
            SweepCooldownSec = 0f;
            SatisfiedToday = 0;
            OrderRefreshCooldown = 0f;
            CaravanRefreshTimer = 90f;
            _demandSeq = 0;

            HordeWarningTriggered = false;
            HordePosterShown = false;
            HordeRepelled = false;
            HordeTimerSec = 1799f;

            QuestIndex = 0;
            QuestRewardPending = false;
            PlanksCraftedTotal = 0;
            NailsCraftedTotal = 0;
            RationsCookedTotal = 0;
            ClothesCraftedTotal = 0;
            FurCoatsCraftedTotal = 0;
            PlateArmorsCraftedTotal = 0;
            MedsCraftedTotal = 0;
            ScrapSalvagedTotal = 0;
            FishCaughtTotal = 0;
            FishRodLevel = 1;
            FishCodexClaimedMilestones = 0;
            FishManualPityCounter = 0;
            CaughtFishRecords.Clear();
            FarmHarvestedTotal = 0;
            FarmToolLevel = 1;
            FloraCodexClaimedMilestones = 0;
            FarmManualPityCounter = 0;
            FarmBasketCount = 0;
            FarmBasketClaimedTotal = 0;
            DiscoveredFloraRecords.Clear();
            RanchCollectedTotal = 0;
            CompostUsedTotal = 0;
            HeroLevelUpsTotal = 0;
            OrdersCompletedTotal = 0;
            MedicalOrdersCompletedTotal = 0;
            CaravanTradesTotal = 0;
            CityRunsCompleted = 0;
            _patrolWoodTimer = 0f;
            _patrolScrapTimer = 0f;

            ActiveLeaderLoadout = PuppetPartLoadout.Uniform(OutfitTier.Refugee);
            LeaderOutfitManuallyCustomized = false;
            for (int i = 0; i < LeaderGearTiers.Length; i++) LeaderGearTiers[i] = 0;
            for (int i = 0; i < LeaderTalentLvs.Length; i++) LeaderTalentLvs[i] = 0;

            // v1.0.23+ 商业化节奏、轻体力、每日活跃、真 7 日目标、徽章精炼、都市 5 区 × 3 难度全量归零
            PacingSchemaVersion = CurrentPacingSchemaVersion;
            int todayYmd = GetUtc8TodayYmd();
            LastDailyResetYmd = todayYmd;
            AccountCreatedYmd = todayYmd;
            LoginDayCount = 1;

            DieselFuel = MaxDieselFuel;
            DieselFuelRegenSec = 0f;
            FishBait = 15;
            FishBaitRegenSec = 0f;

            DailyCaravanTicketsBought = 0;
            DailyCaravanBooksBought = 0;
            DailyOrderBagsWithTicket = 0;
            DailyFreeSweepsUsed = 0;
            for (int i = 0; i < DailyFishMarketBuys.Length; i++) DailyFishMarketBuys[i] = 0;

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
            for (int i = 0; i < DailyAdUsedByPlacement.Length; i++) DailyAdUsedByPlacement[i] = 0;

            SecondBuilderSec = 0f;
            WorkshopOverclockSec = 0f;
            DefeatBreakthroughBuffSec = 0f;

            SevenDayClaimedMask = 0;
            for (int i = 0; i < BadgeEnhanceLvs.Length; i++) BadgeEnhanceLvs[i] = 0;
            for (int i = 0; i < CityZoneThreatCleared.Length; i++) CityZoneThreatCleared[i] = 0;
            SelectedCityThreatTier = 0;
            MaxClearedCityZone = -1;

            HeroMedalBreakthroughsTotal = 0;
            BadgeEnhancesTotal = 0;
            TruckModsTotal = 0;
            LeaderGearForgedTotal = 0;
            FarmToolUpgradesTotal = 0;
            FishRodUpgradesTotal = 0;
            DelegatesAssignedTotal = 0;
            PatrolClaimedTotal = 0;
            PendingOfflineSummary = default;
            HasPendingOfflineModal = false;

            Nodes.Clear();
            InitNodes();
            FarmPlots.Clear();
            RanchPens.Clear();
            InitFarmAndRanchSlots();
            InitHeroes();
            InitWarTruckAndLeader();
            InitDelegationPosts();
            AutoAssignHeroes();
            EnsureCombatSquad();
            ActiveOrders.Clear();
            EnsureActiveOrders();
            RefreshCaravanOffers();
            SyncFarmVisualPhase();
            OnRetentionOrGoalsChanged?.Invoke();
        }

        /// <summary>采集当前完整游戏状态为 MoriSaveData 快照。</summary>
        public MoriSaveData CaptureSaveData(ForestMap map, int startStage)
        {
            var d = new MoriSaveData
            {
                schemaVersion = CloudConfig.SchemaVersion,
                savedAtUtcMs = MoriBackend.NowMs(),
                startStage = startStage,

                campLevel = CampLevel,
                campXp = CampXp,
                coins = Coins,
                questIndex = QuestIndex,
                questRewardPending = QuestRewardPending,
                satisfiedToday = SatisfiedToday,
                demandSeq = _demandSeq,

                hordeWaveCleared = HordeWaveCleared,
                hordeWarningTriggered = HordeWarningTriggered,
                hordePosterShown = HordePosterShown,
                hordeRepelled = HordeRepelled,
                hordeTimerSec = HordeTimerSec,

                autoChainNextStage = AutoChainNextStage,
                autoReplantFarm = AutoReplantFarm,
                autoFeedRanch = AutoFeedRanch,
                autoExchangeUniversalShards = AutoExchangeUniversalShards,
                patrolAccumSec = PatrolAccumSec,
                orderRefreshCooldown = OrderRefreshCooldown,
                sweepCooldownSec = SweepCooldownSec,
                caravanRefreshTimer = CaravanRefreshTimer,
                totalRecruitPulls = TotalRecruitPulls,
                recruitPityCounter = RecruitPityCounter,
                gmUnlockFullSquad = _gmUnlockFullSquad,
                manualFormationEdited = _manualFormationEdited,

                planksCraftedTotal = PlanksCraftedTotal,
                nailsCraftedTotal = NailsCraftedTotal,
                rationsCookedTotal = RationsCookedTotal,
                clothesCraftedTotal = ClothesCraftedTotal,
                furCoatsCraftedTotal = FurCoatsCraftedTotal,
                plateArmorsCraftedTotal = PlateArmorsCraftedTotal,
                medsCraftedTotal = MedsCraftedTotal,
                scrapSalvagedTotal = ScrapSalvagedTotal,
                fishCaughtTotal = FishCaughtTotal,
                farmHarvestedTotal = FarmHarvestedTotal,
                ranchCollectedTotal = RanchCollectedTotal,
                compostUsedTotal = CompostUsedTotal,
                heroLevelUpsTotal = HeroLevelUpsTotal,
                ordersCompletedTotal = OrdersCompletedTotal,
                medicalOrdersCompletedTotal = MedicalOrdersCompletedTotal,
                caravanTradesTotal = CaravanTradesTotal,
                cityRunsCompleted = CityRunsCompleted,

                clearedMaskB64 = MoriSaveData.EncodeClearedMask(map),

                selectedFormation = (int)SelectedFormation,
                leaderHeadTier = (int)ActiveLeaderLoadout.headTier,
                leaderBodyTier = (int)ActiveLeaderLoadout.bodyTier,
                leaderLegsTier = (int)ActiveLeaderLoadout.legsTier,
                leaderWeaponTier = (int)ActiveLeaderLoadout.weaponTier,
                leaderOutfitManuallyCustomized = LeaderOutfitManuallyCustomized,
                selectedLeaderSkill = (int)SelectedLeaderSkill,

                truckRearMineLv = TruckRearMineLv,
                equippedTurret = (int)EquippedTurret,
                equippedSideWeapon = (int)EquippedSideWeapon,
                equippedRearGadget = (int)EquippedRearGadget,
                selectedTruckPaint = (int)SelectedTruckPaint,
                coDriverHeroId = CoDriverHeroId ?? "",
                maxClearedCityZone = MaxClearedCityZone,

                fishRodLevel = FishRodLevel,
                fishCodexClaimedMilestones = FishCodexClaimedMilestones,
                fishManualPityCounter = FishManualPityCounter,

                farmToolLevel = FarmToolLevel,
                floraCodexClaimedMilestones = FloraCodexClaimedMilestones,
                farmManualPityCounter = FarmManualPityCounter,
                farmBasketCount = FarmBasketCount,
                farmBasketClaimedTotal = FarmBasketClaimedTotal,

                pacingSchemaVersion = CurrentPacingSchemaVersion,
                lastDailyResetYmd = LastDailyResetYmd,
                accountCreatedYmd = AccountCreatedYmd,
                loginDayCount = LoginDayCount,
                dieselFuel = DieselFuel,
                dieselFuelRegenSec = DieselFuelRegenSec,
                fishBait = FishBait,
                fishBaitRegenSec = FishBaitRegenSec,
                dailyCaravanTicketsBought = DailyCaravanTicketsBought,
                dailyCaravanBooksBought = DailyCaravanBooksBought,
                dailyOrderBagsWithTicket = DailyOrderBagsWithTicket,
                dailyFreeSweepsUsed = DailyFreeSweepsUsed,
                dailyFishMarketBuys = (int[])DailyFishMarketBuys.Clone(),
                dailyOrdersDone = DailyOrdersDone,
                dailyCraftsDone = DailyCraftsDone,
                dailyCityRunsDone = DailyCityRunsDone,
                dailyBattleDone = DailyBattleDone,
                dailyUpgradesDone = DailyUpgradesDone,
                dailyGatherActionsDone = DailyGatherActionsDone,
                dailyPatrolClaimed = DailyPatrolClaimed,
                dailyRadioOrTradeDone = DailyRadioOrTradeDone,
                dailyAdsWatched = DailyAdsWatched,
                dailyTaskClaimedMask = DailyTaskClaimedMask,
                dailyChestClaimedMask = DailyChestClaimedMask,
                dailyAdMilestoneMask = DailyAdMilestoneMask,
                dailyAdUsedByPlacement = (int[])DailyAdUsedByPlacement.Clone(),
                secondBuilderSec = SecondBuilderSec,
                workshopOverclockSec = WorkshopOverclockSec,
                defeatBreakthroughBuffSec = DefeatBreakthroughBuffSec,
                sevenDayClaimedMask = SevenDayClaimedMask,
                badgeEnhanceLvs = (int[])BadgeEnhanceLvs.Clone(),
                cityZoneThreatCleared = (int[])CityZoneThreatCleared.Clone(),
                selectedCityThreatTier = SelectedCityThreatTier,
                heroMedalBreakthroughsTotal = HeroMedalBreakthroughsTotal,
                badgeEnhancesTotal = BadgeEnhancesTotal,
                truckModsTotal = TruckModsTotal,
                leaderGearForgedTotal = LeaderGearForgedTotal,
                farmToolUpgradesTotal = FarmToolUpgradesTotal,
                fishRodUpgradesTotal = FishRodUpgradesTotal,
                delegatesAssignedTotal = DelegatesAssignedTotal,
                patrolClaimedTotal = PatrolClaimedTotal,
            };

            foreach (var kv in DiscoveredFloraRecords)
            {
                if (!string.IsNullOrEmpty(kv.Key) && kv.Value != null && kv.Value.count > 0)
                {
                    d.discoveredFloraEntries.Add(new FloraCodexSaveEntry
                    {
                        id = kv.Key,
                        count = kv.Value.count,
                        maxSize10 = Mathf.Max(1, Mathf.RoundToInt(kv.Value.maxSizeVal * 10f)),
                    });
                }
            }

            foreach (var kv in CaughtFishRecords)
            {
                if (!string.IsNullOrEmpty(kv.Key) && kv.Value != null && kv.Value.count > 0)
                {
                    d.caughtFishEntries.Add(new FishCodexSaveEntry
                    {
                        id = kv.Key,
                        count = kv.Value.count,
                        maxWeightKg10 = Mathf.Max(1, Mathf.RoundToInt(kv.Value.maxWeightKg * 10f)),
                    });
                }
            }

            foreach (string flag in _storyFlags) d.storyFlags.Add(flag);
            foreach (SurvRes rr in _revealedRes) d.revealedRes.Add((int)rr);
            foreach (var kv in _res)
            {
                if (kv.Value > 0)
                    d.resources.Add(new ResSaveEntry { id = (int)kv.Key, count = kv.Value });
            }

            for (int i = 0; i < Nodes.Count; i++)
            {
                CampNode n = Nodes[i];
                var ne = new NodeSaveEntry
                {
                    id = n.id,
                    state = (int)n.state,
                    level = n.level,
                    siteUncovered = n.siteUncovered,
                    siteSalvageCleared = n.siteSalvageCleared,
                    storedRes = (int)n.storedRes,
                    storedAmount = n.storedAmount,
                    storedAmount2 = n.storedAmount2,
                    prodTimer = n.prodTimer,
                    isUpgradingExisting = n.isUpgradingExisting,
                    buildTimer = n.buildTimer,
                    buildDuration = n.buildDuration,
                    activeTitle = n.activeTitle ?? "",
                };
                for (int q = 0; q < n.queue.Count; q++)
                {
                    QueueItem qi = n.queue[q];
                    if (qi != null && qi.recipe != null)
                    {
                        ne.queue.Add(new QueueItemSaveEntry
                        {
                            recipeId = qi.recipe.id,
                            timer = qi.timer,
                            duration = qi.duration,
                        });
                    }
                }
                for (int ro = 0; ro < n.readyOutputs.Count; ro++)
                {
                    if (n.readyOutputs[ro].amount > 0)
                        ne.readyOutputs.Add(new ResSaveEntry { id = (int)n.readyOutputs[ro].res, count = n.readyOutputs[ro].amount });
                }
                d.nodes.Add(ne);
            }

            for (int i = 0; i < FarmPlots.Count; i++)
            {
                FarmPlotSlot f = FarmPlots[i];
                d.farmPlots.Add(new FarmPlotSaveEntry
                {
                    index = f.index,
                    phase = (int)f.phase,
                    seedKind = (int)f.seedKind,
                    lastSeedKind = (int)f.lastSeedKind,
                    timer = f.timer,
                    duration = f.duration,
                    watered = f.watered,
                    fertilized = f.fertilized,
                    pollinated = f.pollinated,
                    tendedThisCycle = f.tendedThisCycle,
                    mutantFloraId = f.mutantFloraId ?? "",
                    mutantSizeVal = f.mutantSizeVal,
                    mutantRolled = f.mutantRolled,
                });
            }

            for (int i = 0; i < RanchPens.Count; i++)
            {
                RanchPenSlot r = RanchPens[i];
                d.ranchPens.Add(new RanchPenSaveEntry
                {
                    index = r.index,
                    animal = (int)r.animal,
                    feeding = r.feeding,
                    readyToCollect = r.readyToCollect,
                    timer = r.timer,
                    duration = r.duration,
                });
            }

            for (int i = 0; i < Heroes.Count; i++)
            {
                HeroSpec h = Heroes[i];
                var he = new HeroSaveEntry
                {
                    id = h.id,
                    unlocked = h.unlocked,
                    level = h.level,
                    star = h.star,
                    starPetals = h.starPetals,
                    shards = h.shards,
                    spentHeroExp = h.spentHeroExp,
                    spentSkillBooks = h.spentSkillBooks,
                    skinTier = (int)h.skinTier,
                };
                for (int k = 0; k < 4; k++)
                {
                    he.skillLevels[k] = h.skillLevels[k];
                    he.equipTiers[k] = h.equipTiers[k];
                }
                for (int b = 0; b < 3; b++)
                    he.equippedBadges[b] = (int)h.equippedBadges[b];
                d.heroes.Add(he);
            }

            for (int i = 0; i < DelegationPosts.Count; i++)
            {
                DelegationPostState p = DelegationPosts[i];
                var copy = new string[p.assignedHeroIds.Length];
                for (int s = 0; s < copy.Length; s++) copy[s] = p.assignedHeroIds[s] ?? "";
                d.delegationPosts.Add(new DelegationPostSaveEntry
                {
                    kind = (int)p.kind,
                    assignedHeroIds = copy,
                });
            }

            foreach (TacticalFormationId fmt in _unlockedFormations)
                d.unlockedFormations.Add((int)fmt);

            for (int s = 0; s < 9; s++)
            {
                int hIdx = FormationSlots[s];
                d.formationSlotHeroIds[s] = (hIdx >= 0 && hIdx < Heroes.Count) ? Heroes[hIdx].id : "";
            }

            foreach (var kv in OwnedBadges)
            {
                if (kv.Key != TacticalBadgeId.None && kv.Value > 0)
                    d.ownedBadges.Add(new BadgeSaveEntry { id = (int)kv.Key, count = kv.Value });
            }

            Array.Copy(LeaderGearTiers, d.leaderGearTiers, Math.Min(LeaderGearTiers.Length, d.leaderGearTiers.Length));
            Array.Copy(LeaderTalentLvs, d.leaderTalentLvs, Math.Min(LeaderTalentLvs.Length, d.leaderTalentLvs.Length));
            Array.Copy(TruckChassisLvs, d.truckChassisLvs, Math.Min(TruckChassisLvs.Length, d.truckChassisLvs.Length));
            Array.Copy(TruckTurretLvs, d.truckTurretLvs, Math.Min(TruckTurretLvs.Length, d.truckTurretLvs.Length));
            Array.Copy(TruckSideWeaponLvs, d.truckSideWeaponLvs, Math.Min(TruckSideWeaponLvs.Length, d.truckSideWeaponLvs.Length));

            for (int i = 0; i < ActiveOrders.Count; i++)
            {
                ResidentDemand o = ActiveOrders[i];
                d.activeOrders.Add(new OrderSaveEntry
                {
                    slotIndex = o.slotIndex,
                    category = (int)o.category,
                    walkerIndex = o.walkerIndex,
                    speakerName = o.speakerName ?? "",
                    portraitKey = o.portraitKey ?? "",
                    categoryTag = o.categoryTag ?? "",
                    complaint = o.complaint ?? "",
                    thanksLine = o.thanksLine ?? "",
                    res1 = (int)o.res1,
                    amt1 = o.amt1,
                    res2 = (int)o.res2,
                    amt2 = o.amt2,
                    xpReward = o.xpReward,
                    coinReward = o.coinReward,
                    blueprintBonus = o.blueprintBonus,
                });
            }

            for (int i = 0; i < CaravanOffers.Count; i++)
            {
                CaravanOffer c = CaravanOffers[i];
                d.caravanOffers.Add(new CaravanSaveEntry
                {
                    title = c.title ?? "",
                    giveRes = (int)c.giveRes,
                    giveAmt = c.giveAmt,
                    coinGain = c.coinGain,
                    blueprintGain = c.blueprintGain,
                    traded = c.traded,
                });
            }

            return d;
        }

        /// <summary>从 MoriSaveData 快照完整还原 Sim + ForestMap，并可选执行离线挂机结算。</summary>
        public void ApplySaveData(MoriSaveData d, ForestMap map, bool settleOffline, out OfflineProgressSummary offline)
        {
            offline = default;
            if (d == null) return;

            ResetToFreshDefaults();

            CampLevel = Mathf.Clamp(d.campLevel, 1, MaxCampLevel);
            CampXp = Mathf.Max(0, d.campXp);
            Coins = Mathf.Max(0, d.coins);
            QuestIndex = Mathf.Max(0, d.questIndex);
            QuestRewardPending = d.questRewardPending;
            SatisfiedToday = Mathf.Max(0, d.satisfiedToday);
            _demandSeq = Mathf.Max(0, d.demandSeq);

            HordeWaveCleared = Mathf.Clamp(d.hordeWaveCleared, 0, MaxBattleStages);
            HordeWarningTriggered = d.hordeWarningTriggered;
            HordePosterShown = d.hordePosterShown;
            HordeRepelled = d.hordeRepelled;
            HordeTimerSec = Mathf.Clamp(d.hordeTimerSec, 0f, 3600f);

            AutoChainNextStage = d.autoChainNextStage;
            AutoReplantFarm = d.autoReplantFarm;
            AutoFeedRanch = d.autoFeedRanch;
            AutoExchangeUniversalShards = d.autoExchangeUniversalShards;
            PatrolAccumSec = Mathf.Clamp(d.patrolAccumSec, 0f, 43200f);
            OrderRefreshCooldown = Mathf.Clamp(d.orderRefreshCooldown, 0f, 120f);
            SweepCooldownSec = Mathf.Clamp(d.sweepCooldownSec, 0f, 120f);
            CaravanRefreshTimer = Mathf.Clamp(d.caravanRefreshTimer, 1f, 300f);
            TotalRecruitPulls = Mathf.Max(0, d.totalRecruitPulls);
            RecruitPityCounter = Mathf.Clamp(d.recruitPityCounter, 0, 100);
            _gmUnlockFullSquad = d.gmUnlockFullSquad;
            _manualFormationEdited = d.manualFormationEdited;

            PlanksCraftedTotal = Mathf.Max(0, d.planksCraftedTotal);
            NailsCraftedTotal = Mathf.Max(0, d.nailsCraftedTotal);
            RationsCookedTotal = Mathf.Max(0, d.rationsCookedTotal);
            ClothesCraftedTotal = Mathf.Max(0, d.clothesCraftedTotal);
            FurCoatsCraftedTotal = Mathf.Max(0, d.furCoatsCraftedTotal);
            PlateArmorsCraftedTotal = Mathf.Max(0, d.plateArmorsCraftedTotal);
            MedsCraftedTotal = Mathf.Max(0, d.medsCraftedTotal);
            ScrapSalvagedTotal = Mathf.Max(0, d.scrapSalvagedTotal);
            FishCaughtTotal = Mathf.Max(0, d.fishCaughtTotal);
            FishRodLevel = Mathf.Clamp(d.fishRodLevel <= 0 ? 1 : d.fishRodLevel, 1, MaxFishRodLevel);
            FishCodexClaimedMilestones = Mathf.Clamp(d.fishCodexClaimedMilestones, 0, FishMilestones.Length);
            FishManualPityCounter = Mathf.Clamp(d.fishManualPityCounter, 0, ManualRareSoftPityLimit);
            CaughtFishRecords.Clear();
            if (d.caughtFishEntries != null)
            {
                for (int i = 0; i < d.caughtFishEntries.Count; i++)
                {
                    var fe = d.caughtFishEntries[i];
                    if (fe == null || string.IsNullOrEmpty(fe.id) || fe.count <= 0) continue;
                    CaughtFishRecords[fe.id] = new FishCatchRecord
                    {
                        count = fe.count,
                        maxWeightKg = Mathf.Max(0.1f, fe.maxWeightKg10 / 10f),
                    };
                }
            }
            FarmHarvestedTotal = Mathf.Max(0, d.farmHarvestedTotal);
            FarmToolLevel = Mathf.Clamp(d.farmToolLevel <= 0 ? 1 : d.farmToolLevel, 1, MaxFarmToolLevel);
            FloraCodexClaimedMilestones = Mathf.Clamp(d.floraCodexClaimedMilestones, 0, FloraMilestones.Length);
            FarmManualPityCounter = Mathf.Clamp(d.farmManualPityCounter, 0, FarmManualPityLimit);
            FarmBasketCount = Mathf.Clamp(d.farmBasketCount, 0, FarmBasketCap * 3);
            FarmBasketClaimedTotal = Mathf.Max(0, d.farmBasketClaimedTotal);
            DiscoveredFloraRecords.Clear();
            if (d.discoveredFloraEntries != null)
            {
                for (int i = 0; i < d.discoveredFloraEntries.Count; i++)
                {
                    var fe = d.discoveredFloraEntries[i];
                    if (fe == null || string.IsNullOrEmpty(fe.id) || fe.count <= 0) continue;
                    DiscoveredFloraRecords[fe.id] = new FloraRecord
                    {
                        count = fe.count,
                        maxSizeVal = Mathf.Max(0.1f, fe.maxSize10 / 10f),
                    };
                }
            }
            RanchCollectedTotal = Mathf.Max(0, d.ranchCollectedTotal);
            CompostUsedTotal = Mathf.Max(0, d.compostUsedTotal);
            HeroLevelUpsTotal = Mathf.Max(0, d.heroLevelUpsTotal);
            OrdersCompletedTotal = Mathf.Max(0, d.ordersCompletedTotal);
            MedicalOrdersCompletedTotal = Mathf.Max(0, d.medicalOrdersCompletedTotal);
            CaravanTradesTotal = Mathf.Max(0, d.caravanTradesTotal);
            CityRunsCompleted = Mathf.Max(0, d.cityRunsCompleted);

            _storyFlags.Clear();
            if (d.storyFlags != null)
            {
                for (int i = 0; i < d.storyFlags.Count; i++)
                    if (!string.IsNullOrEmpty(d.storyFlags[i])) _storyFlags.Add(d.storyFlags[i]);
            }

            if (d.revealedRes != null)
            {
                for (int i = 0; i < d.revealedRes.Count; i++)
                {
                    if (Enum.IsDefined(typeof(SurvRes), d.revealedRes[i]))
                        _revealedRes.Add((SurvRes)d.revealedRes[i]);
                }
            }

            // 资源全清零后按存档直写，避免叠加默认开局包
            foreach (SurvRes r in Enum.GetValues(typeof(SurvRes)))
                _res[r] = 0;
            if (d.resources != null)
            {
                for (int i = 0; i < d.resources.Count; i++)
                {
                    var e = d.resources[i];
                    if (e != null && e.count > 0 && Enum.IsDefined(typeof(SurvRes), e.id))
                    {
                        var r = (SurvRes)e.id;
                        _res[r] = e.count;
                        _revealedRes.Add(r);
                    }
                }
            }

            // 恢复 32×32 林地开垦图
            if (map != null)
            {
                bool[,] grid = MoriSaveData.DecodeClearedMask(d.clearedMaskB64);
                if (grid != null)
                {
                    map.ApplyClearedGridInstant(grid);
                }
                else
                {
                    map.ApplyClearedGridInstant(null);
                    map.ClearRectInstant(12, 15, 20, 23);
                    map.RebuildMask();
                }
            }

            // 恢复建筑与工坊队列
            if (d.nodes != null)
            {
                for (int i = 0; i < d.nodes.Count; i++)
                {
                    var ne = d.nodes[i];
                    if (ne == null || string.IsNullOrEmpty(ne.id)) continue;
                    CampNode n = Find(ne.id);
                    if (n == null) continue;
                    n.state = Enum.IsDefined(typeof(NodeState), ne.state) ? (NodeState)ne.state : n.state;
                    n.level = Mathf.Clamp(ne.level, 0, Mathf.Max(n.maxLevel, 5));
                    n.siteUncovered = ne.siteUncovered;
                    n.siteSalvageCleared = ne.siteSalvageCleared;
                    if (Enum.IsDefined(typeof(SurvRes), ne.storedRes))
                        n.storedRes = (SurvRes)ne.storedRes;
                    n.storedAmount = Mathf.Clamp(ne.storedAmount, 0, n.maxStored);
                    n.storedAmount2 = Mathf.Clamp(ne.storedAmount2, 0, n.maxStored);
                    n.prodTimer = Mathf.Max(0f, ne.prodTimer);
                    n.isUpgradingExisting = ne.isUpgradingExisting;
                    n.buildTimer = Mathf.Max(0f, ne.buildTimer);
                    if (ne.buildDuration > 0.1f) n.buildDuration = ne.buildDuration;
                    if (!string.IsNullOrEmpty(ne.activeTitle)) n.activeTitle = ne.activeTitle;

                    n.queue.Clear();
                    if (ne.queue != null)
                    {
                        for (int q = 0; q < ne.queue.Count; q++)
                        {
                            var qe = ne.queue[q];
                            if (qe == null) continue;
                            WorkshopRecipe rec = FindRecipeById(qe.recipeId);
                            if (rec == null) continue;
                            n.queue.Add(new QueueItem
                            {
                                recipe = rec,
                                timer = Mathf.Max(0f, qe.timer),
                                duration = qe.duration > 0.1f ? qe.duration : rec.duration,
                            });
                        }
                    }
                    n.readyOutputs.Clear();
                    if (ne.readyOutputs != null)
                    {
                        for (int ro = 0; ro < ne.readyOutputs.Count; ro++)
                        {
                            var re = ne.readyOutputs[ro];
                            if (re != null && re.count > 0 && Enum.IsDefined(typeof(SurvRes), re.id))
                                AddWorkshopReadyOutput(n, (SurvRes)re.id, re.count);
                        }
                    }
                }
            }

            // 恢复农田与畜牧栏
            if (d.farmPlots != null)
            {
                for (int i = 0; i < d.farmPlots.Count; i++)
                {
                    var fe = d.farmPlots[i];
                    if (fe == null || fe.index < 0 || fe.index >= FarmPlots.Count) continue;
                    FarmPlotSlot f = FarmPlots[fe.index];
                    f.phase = Enum.IsDefined(typeof(FarmPhase), fe.phase) ? (FarmPhase)fe.phase : FarmPhase.DryTilled;
                    f.seedKind = Enum.IsDefined(typeof(CropSeedKind), fe.seedKind) ? (CropSeedKind)fe.seedKind : CropSeedKind.Veggie;
                    f.lastSeedKind = Enum.IsDefined(typeof(CropSeedKind), fe.lastSeedKind) ? (CropSeedKind)fe.lastSeedKind : f.seedKind;
                    f.timer = Mathf.Max(0f, fe.timer);
                    if (fe.duration > 0.5f) f.duration = fe.duration;
                    f.watered = fe.watered;
                    f.fertilized = fe.fertilized;
                    f.pollinated = fe.pollinated;
                    f.tendedThisCycle = fe.tendedThisCycle;
                    f.mutantFloraId = string.IsNullOrEmpty(fe.mutantFloraId) ? null : fe.mutantFloraId;
                    f.mutantSizeVal = Mathf.Max(0f, fe.mutantSizeVal);
                    f.mutantRolled = fe.mutantRolled;
                }
            }

            if (d.ranchPens != null)
            {
                for (int i = 0; i < d.ranchPens.Count; i++)
                {
                    var re = d.ranchPens[i];
                    if (re == null || re.index < 0 || re.index >= RanchPens.Count) continue;
                    RanchPenSlot r = RanchPens[re.index];
                    r.animal = Enum.IsDefined(typeof(RanchAnimalKind), re.animal) ? (RanchAnimalKind)re.animal : RanchAnimalKind.SnowRabbit;
                    r.feeding = re.feeding;
                    r.readyToCollect = re.readyToCollect;
                    r.timer = Mathf.Max(0f, re.timer);
                    if (re.duration > 0.5f) r.duration = re.duration;
                }
            }

            // 恢复英雄
            if (d.heroes != null)
            {
                for (int i = 0; i < d.heroes.Count; i++)
                {
                    var he = d.heroes[i];
                    if (he == null || string.IsNullOrEmpty(he.id)) continue;
                    HeroSpec h = FindHero(he.id);
                    if (h == null) continue;
                    h.unlocked = he.unlocked;
                    h.level = Mathf.Clamp(he.level, 1, 200);
                    h.star = Mathf.Clamp(he.star, 0, 5);
                    h.starPetals = Mathf.Clamp(he.starPetals, 0, 5);
                    h.shards = Mathf.Max(0, he.shards);
                    h.spentHeroExp = Mathf.Max(0, he.spentHeroExp);
                    h.spentSkillBooks = Mathf.Max(0, he.spentSkillBooks);
                    h.skinTier = Enum.IsDefined(typeof(OutfitTier), he.skinTier) ? (OutfitTier)he.skinTier : OutfitTier.Refugee;
                    h.portraitKey = PuppetRegistry.ResolveBustKey(h.characterId, h.skinTier);
                    if (he.skillLevels != null)
                    {
                        for (int k = 0; k < 4 && k < he.skillLevels.Length; k++)
                            h.skillLevels[k] = Mathf.Clamp(he.skillLevels[k], 0, 5);
                    }
                    if (he.equipTiers != null)
                    {
                        for (int k = 0; k < 4 && k < he.equipTiers.Length; k++)
                            h.equipTiers[k] = Mathf.Clamp(he.equipTiers[k], 0, 4);
                    }
                    if (he.equippedBadges != null)
                    {
                        for (int b = 0; b < 3 && b < he.equippedBadges.Length; b++)
                        {
                            h.equippedBadges[b] = Enum.IsDefined(typeof(TacticalBadgeId), he.equippedBadges[b])
                                ? (TacticalBadgeId)he.equippedBadges[b]
                                : TacticalBadgeId.None;
                        }
                    }
                }
            }

            // 恢复徽章库存
            foreach (TacticalBadgeId b in Enum.GetValues(typeof(TacticalBadgeId)))
            {
                if (b != TacticalBadgeId.None) OwnedBadges[b] = 0;
            }
            if (d.ownedBadges != null)
            {
                for (int i = 0; i < d.ownedBadges.Count; i++)
                {
                    var be = d.ownedBadges[i];
                    if (be != null && be.count > 0 && Enum.IsDefined(typeof(TacticalBadgeId), be.id))
                    {
                        var bid = (TacticalBadgeId)be.id;
                        if (bid != TacticalBadgeId.None) OwnedBadges[bid] = be.count;
                    }
                }
            }

            // 恢复岗位委任
            for (int p = 0; p < DelegationPosts.Count; p++)
                for (int s = 0; s < DelegationPosts[p].assignedHeroIds.Length; s++)
                    DelegationPosts[p].assignedHeroIds[s] = null;
            if (d.delegationPosts != null)
            {
                for (int i = 0; i < d.delegationPosts.Count; i++)
                {
                    var pe = d.delegationPosts[i];
                    if (pe == null || pe.assignedHeroIds == null) continue;
                    for (int p = 0; p < DelegationPosts.Count; p++)
                    {
                        if ((int)DelegationPosts[p].kind != pe.kind) continue;
                        var dst = DelegationPosts[p].assignedHeroIds;
                        for (int s = 0; s < dst.Length && s < pe.assignedHeroIds.Length; s++)
                        {
                            string hid = pe.assignedHeroIds[s];
                            HeroSpec h = !string.IsNullOrEmpty(hid) ? FindHero(hid) : null;
                            dst[s] = (h != null && h.unlocked) ? h.id : null;
                        }
                        break;
                    }
                }
            }
            SyncHeroAssignedFlags();

            // 恢复阵型与九宫格上阵
            _unlockedFormations.Clear();
            _unlockedFormations.Add(TacticalFormationId.StandardLine);
            if (d.unlockedFormations != null)
            {
                for (int i = 0; i < d.unlockedFormations.Count; i++)
                {
                    if (Enum.IsDefined(typeof(TacticalFormationId), d.unlockedFormations[i]))
                        _unlockedFormations.Add((TacticalFormationId)d.unlockedFormations[i]);
                }
            }
            SelectedFormation = Enum.IsDefined(typeof(TacticalFormationId), d.selectedFormation) &&
                                _unlockedFormations.Contains((TacticalFormationId)d.selectedFormation)
                ? (TacticalFormationId)d.selectedFormation
                : TacticalFormationId.StandardLine;

            for (int s = 0; s < FormationSlots.Length; s++) FormationSlots[s] = -1;
            if (d.formationSlotHeroIds != null)
            {
                var seen = new HashSet<int>();
                for (int s = 0; s < 9 && s < d.formationSlotHeroIds.Length; s++)
                {
                    int idx = FindHeroIndex(d.formationSlotHeroIds[s]);
                    if (idx >= 0 && Heroes[idx].unlocked && seen.Add(idx))
                        FormationSlots[s] = idx;
                }
            }
            SyncCombatSquadFromFormation();
            EnsureCombatSquad();

            // 恢复领主阿澈 & 武装战车 & 沦陷城区
            ActiveLeaderLoadout = new PuppetPartLoadout
            {
                headTier = ClampTier(d.leaderHeadTier),
                bodyTier = ClampTier(d.leaderBodyTier),
                legsTier = ClampTier(d.leaderLegsTier),
                weaponTier = ClampTier(d.leaderWeaponTier),
            };
            LeaderOutfitManuallyCustomized = d.leaderOutfitManuallyCustomized;
            CopyClamped(d.leaderGearTiers, LeaderGearTiers, 0, MaxLeaderGearTier);
            CopyClamped(d.leaderTalentLvs, LeaderTalentLvs, 0, MaxLeaderTalentLv);
            SelectedLeaderSkill = Enum.IsDefined(typeof(LeaderActiveSkillId), d.selectedLeaderSkill)
                ? (LeaderActiveSkillId)d.selectedLeaderSkill
                : LeaderActiveSkillId.ThermobaricGrenade;

            CopyClamped(d.truckChassisLvs, TruckChassisLvs, 1, MaxTruckSlotLv);
            CopyClamped(d.truckTurretLvs, TruckTurretLvs, 0, MaxTruckSlotLv);
            if (TruckTurretLvs[0] < 1) TruckTurretLvs[0] = 1;
            CopyClamped(d.truckSideWeaponLvs, TruckSideWeaponLvs, 0, MaxTruckSlotLv);
            TruckRearMineLv = Mathf.Clamp(d.truckRearMineLv, 0, MaxTruckSlotLv);
            EquippedTurret = Enum.IsDefined(typeof(TruckTurretType), d.equippedTurret) ? (TruckTurretType)d.equippedTurret : TruckTurretType.TwinMg;
            EquippedSideWeapon = Enum.IsDefined(typeof(TruckSideWeaponType), d.equippedSideWeapon) ? (TruckSideWeaponType)d.equippedSideWeapon : TruckSideWeaponType.None;
            EquippedRearGadget = Enum.IsDefined(typeof(TruckRearGadgetType), d.equippedRearGadget) ? (TruckRearGadgetType)d.equippedRearGadget : TruckRearGadgetType.None;
            SelectedTruckPaint = Enum.IsDefined(typeof(TruckPaintSkin), d.selectedTruckPaint) ? (TruckPaintSkin)d.selectedTruckPaint : TruckPaintSkin.RescueOrange;
            CoDriverHeroId = d.coDriverHeroId ?? "dachui";
            EnsureCoDriverValid();
            MaxClearedCityZone = Mathf.Clamp(d.maxClearedCityZone, -1, 4);

            // 恢复居民订单与行商货单
            ActiveOrders.Clear();
            if (d.activeOrders != null && d.activeOrders.Count > 0)
            {
                for (int i = 0; i < d.activeOrders.Count && i < 3; i++)
                {
                    var oe = d.activeOrders[i];
                    if (oe == null || !Enum.IsDefined(typeof(SurvRes), oe.res1)) continue;
                    ActiveOrders.Add(new ResidentDemand
                    {
                        slotIndex = i,
                        category = Enum.IsDefined(typeof(OrderCategory), oe.category) ? (OrderCategory)oe.category : OrderCategory.Food,
                        walkerIndex = oe.walkerIndex,
                        speakerName = string.IsNullOrEmpty(oe.speakerName) ? "营地居民" : oe.speakerName,
                        portraitKey = string.IsNullOrEmpty(oe.portraitKey) ? "bust_vil_0" : oe.portraitKey,
                        categoryTag = oe.categoryTag ?? "",
                        complaint = oe.complaint ?? "",
                        thanksLine = oe.thanksLine ?? "",
                        res1 = (SurvRes)oe.res1,
                        amt1 = Mathf.Max(1, oe.amt1),
                        res2 = Enum.IsDefined(typeof(SurvRes), oe.res2) ? (SurvRes)oe.res2 : SurvRes.Water,
                        amt2 = Mathf.Max(0, oe.amt2),
                        xpReward = Mathf.Max(10, oe.xpReward),
                        coinReward = Mathf.Max(10, oe.coinReward),
                        blueprintBonus = Mathf.Max(0, oe.blueprintBonus),
                    });
                }
            }
            EnsureActiveOrders();

            if (d.caravanOffers != null && d.caravanOffers.Count > 0)
            {
                CaravanOffers.Clear();
                for (int i = 0; i < d.caravanOffers.Count; i++)
                {
                    var ce = d.caravanOffers[i];
                    if (ce == null || !Enum.IsDefined(typeof(SurvRes), ce.giveRes)) continue;
                    CaravanOffers.Add(new CaravanOffer
                    {
                        title = ce.title ?? "",
                        giveRes = (SurvRes)ce.giveRes,
                        giveAmt = Mathf.Max(1, ce.giveAmt),
                        coinGain = Mathf.Max(1, ce.coinGain),
                        blueprintGain = Mathf.Max(0, ce.blueprintGain),
                        traded = ce.traded,
                    });
                }
            }
            if (CaravanOffers.Count == 0) RefreshCaravanOffers();

            // 恢复商业化节奏、轻体力、每日活跃、7 日目标、徽章精炼与都市难度阶
            bool fromLegacySave = d.pacingSchemaVersion < CurrentPacingSchemaVersion;
            PacingSchemaVersion = CurrentPacingSchemaVersion;
            LastDailyResetYmd = d.lastDailyResetYmd;
            AccountCreatedYmd = d.accountCreatedYmd;
            LoginDayCount = Mathf.Max(1, d.loginDayCount);
            DieselFuel = fromLegacySave ? MaxDieselFuel : Mathf.Clamp(d.dieselFuel, 0, MaxDieselFuel + 6);
            DieselFuelRegenSec = Mathf.Max(0f, d.dieselFuelRegenSec);
            FishBait = fromLegacySave ? 15 : Mathf.Clamp(d.fishBait, 0, MaxFishBait + 20);
            FishBaitRegenSec = Mathf.Max(0f, d.fishBaitRegenSec);

            DailyCaravanTicketsBought = Mathf.Max(0, d.dailyCaravanTicketsBought);
            DailyCaravanBooksBought = Mathf.Max(0, d.dailyCaravanBooksBought);
            DailyOrderBagsWithTicket = Mathf.Max(0, d.dailyOrderBagsWithTicket);
            DailyFreeSweepsUsed = Mathf.Max(0, d.dailyFreeSweepsUsed);
            CopyClamped(d.dailyFishMarketBuys, DailyFishMarketBuys, 0, 99);
            DailyOrdersDone = Mathf.Max(0, d.dailyOrdersDone);
            DailyCraftsDone = Mathf.Max(0, d.dailyCraftsDone);
            DailyCityRunsDone = Mathf.Max(0, d.dailyCityRunsDone);
            DailyBattleDone = Mathf.Max(0, d.dailyBattleDone);
            DailyUpgradesDone = Mathf.Max(0, d.dailyUpgradesDone);
            DailyGatherActionsDone = Mathf.Max(0, d.dailyGatherActionsDone);
            DailyPatrolClaimed = Mathf.Max(0, d.dailyPatrolClaimed);
            DailyRadioOrTradeDone = Mathf.Max(0, d.dailyRadioOrTradeDone);
            DailyAdsWatched = Mathf.Max(0, d.dailyAdsWatched);
            DailyTaskClaimedMask = d.dailyTaskClaimedMask;
            DailyChestClaimedMask = d.dailyChestClaimedMask;
            DailyAdMilestoneMask = d.dailyAdMilestoneMask;
            CopyClamped(d.dailyAdUsedByPlacement, DailyAdUsedByPlacement, 0, 99);

            SecondBuilderSec = Mathf.Max(0f, d.secondBuilderSec);
            WorkshopOverclockSec = Mathf.Max(0f, d.workshopOverclockSec);
            DefeatBreakthroughBuffSec = Mathf.Max(0f, d.defeatBreakthroughBuffSec);
            SevenDayClaimedMask = d.sevenDayClaimedMask;
            CopyClamped(d.badgeEnhanceLvs, BadgeEnhanceLvs, 0, MaxBadgeEnhanceLv);
            CopyClamped(d.cityZoneThreatCleared, CityZoneThreatCleared, 0, 3);
            SelectedCityThreatTier = Mathf.Clamp(d.selectedCityThreatTier, 0, 2);

            HeroMedalBreakthroughsTotal = Mathf.Max(0, d.heroMedalBreakthroughsTotal);
            BadgeEnhancesTotal = Mathf.Max(0, d.badgeEnhancesTotal);
            TruckModsTotal = Mathf.Max(0, d.truckModsTotal);
            LeaderGearForgedTotal = Mathf.Max(0, d.leaderGearForgedTotal);
            FarmToolUpgradesTotal = Mathf.Max(0, d.farmToolUpgradesTotal);
            FishRodUpgradesTotal = Mathf.Max(0, d.fishRodUpgradesTotal);
            DelegatesAssignedTotal = Mathf.Max(0, d.delegatesAssignedTotal);
            PatrolClaimedTotal = Mathf.Max(0, d.patrolClaimedTotal);
            SyncLegacyProgression(fromLegacySave);

            // 离线挂机结算（上限 12 小时）
            if (settleOffline && d.savedAtUtcMs > 0L)
            {
                long deltaMs = MoriBackend.NowMs() - d.savedAtUtcMs;
                if (deltaMs > 5000L)
                {
                    float elapsed = Mathf.Clamp((float)(deltaMs / 1000.0), 0f, 43200f);
                    offline = AdvanceOfflineTime(elapsed);
                    if (offline.HasNotableProgress)
                    {
                        PendingOfflineSummary = offline;
                        HasPendingOfflineModal = true;
                    }
                }
            }

            if (map != null) SyncRevealedNodes(map, silent: true);
            SyncFarmVisualPhase();
            EvaluateQuestProgress();
        }

        /// <summary>
        /// 离线重登进度结算（最多 12 小时）：
        /// 1. 巡逻挂机累计 +elapsed（封顶 43200s）
        /// 2. 冷却时间递减；尸潮倒计时离线暂停（绝不偷家）
        /// 3. 施工中建筑推进至 ReadyToHammer（保留敲锤落成爽感）
        /// 4. 工坊队列按顺序静默结算入仓
        /// 5. 农田/畜牧栏仅推进当前轮次至成熟待收（不离线自动消耗种子/鲜蔬续播）
        /// 6. 无消耗挂机采集点累加至 maxStored
        /// </summary>
        public OfflineProgressSummary AdvanceOfflineTime(float elapsedSec)
        {
            var sum = new OfflineProgressSummary { elapsedSec = elapsedSec };
            if (elapsedSec <= 0.5f) return sum;

            float prevPatrol = PatrolAccumSec;
            PatrolAccumSec = Mathf.Min(43200f, PatrolAccumSec + elapsedSec);
            sum.patrolMinutesAdded = Mathf.Max(0, Mathf.FloorToInt((PatrolAccumSec - prevPatrol) / 60f));
            GetPatrolPendingRewards(out sum.patrolExpPreview, out sum.patrolCoinsPreview, out sum.patrolBooksPreview, out _);

            TickCommercialPacingTimers(elapsedSec, out sum.fuelRegened, out sum.baitRegened);

            OrderRefreshCooldown = Mathf.Max(0f, OrderRefreshCooldown - elapsedSec);
            SweepCooldownSec = Mathf.Max(0f, SweepCooldownSec - elapsedSec);

            float gatherMul = PopulationGatherMultiplier;

            for (int i = 0; i < Nodes.Count; i++)
            {
                CampNode n = Nodes[i];
                if (n.state == NodeState.Constructing)
                {
                    n.buildTimer += elapsedSec;
                    if (n.buildTimer >= n.buildDuration)
                    {
                        n.buildTimer = n.buildDuration;
                        n.state = NodeState.ReadyToHammer;
                        sum.buildingsReadyCount++;
                    }
                    continue;
                }

                if (n.state != NodeState.Active) continue;

                // 工坊队列按剩余离线时间顺序结算
                if (n.queue.Count > 0)
                {
                    float rem = elapsedSec;
                    while (n.queue.Count > 0 && rem > 0f)
                    {
                        QueueItem q = n.queue[0];
                        float need = Mathf.Max(0.01f, q.duration - q.timer);
                        if (rem >= need)
                        {
                            rem -= need;
                            n.queue.RemoveAt(0);
                            DeliverRecipeOutputOffline(n, q.recipe);
                            sum.workshopItemsFinished++;
                        }
                        else
                        {
                            q.timer += rem;
                            rem = 0f;
                        }
                    }
                    continue;
                }

                // 农田仅结算当前已播田垄至 Ripe
                if (n.kind == NodeKind.Farm)
                {
                    int fCap = GetFarmPlotCap();
                    bool autoIrr = HasAutoIrrigation;
                    float fMul = FarmSpeedMultiplier;
                    for (int p = 0; p < fCap && p < FarmPlots.Count; p++)
                    {
                        FarmPlotSlot sl = FarmPlots[p];
                        if (sl.phase != FarmPhase.Growing) continue;
                        if (autoIrr && !sl.watered) sl.watered = true;
                        float waterFactor = sl.watered ? 1.0f : 0.68f;
                        sl.timer += elapsedSec * fMul * waterFactor;
                        if (sl.timer >= sl.duration)
                        {
                            sl.timer = sl.duration;
                            sl.phase = FarmPhase.Ripe;
                            RollMutantOnRipen(sl, allowHighRarity: true);
                            sum.farmPlotsRipened++;
                        }
                    }
                    continue;
                }

                // 畜牧栏仅结算当前已投喂围栏至 readyToCollect
                if (n.kind == NodeKind.Ranch)
                {
                    int rCap = GetRanchPenCap();
                    float rMul = RanchSpeedMultiplier;
                    for (int p = 0; p < rCap && p < RanchPens.Count; p++)
                    {
                        RanchPenSlot pen = RanchPens[p];
                        if (!pen.feeding) continue;
                        pen.timer += elapsedSec * rMul;
                        if (pen.timer >= pen.duration)
                        {
                            pen.timer = pen.duration;
                            pen.feeding = false;
                            pen.readyToCollect = true;
                            sum.ranchPensReady++;
                        }
                    }
                    continue;
                }

                // 无消耗挂机采集建筑累加至满仓
                if (n.prodInterval > 0f && n.prodInCount == 0 && n.storedAmount < n.maxStored)
                {
                    float nodeMul = n.kind == NodeKind.Watchtower ? gatherMul * DefensePostBonusMultiplier : gatherMul;
                    float totalTime = n.prodTimer + elapsedSec * nodeMul;
                    int cycles = Mathf.FloorToInt(totalTime / n.prodInterval);
                    n.prodTimer = totalTime - cycles * n.prodInterval;
                    if (cycles > 0)
                    {
                        int outPer = n.prodOutCount;
                        if ((n.kind == NodeKind.RiverDock || n.kind == NodeKind.Watchtower) && FindHero("linyan")?.assigned == true)
                            outPer += 1;
                        n.storedRes = n.prodOutRes;
                        n.storedAmount = Mathf.Min(n.maxStored, n.storedAmount + cycles * outPer);
                        if (n.prodOutCount2 > 0)
                            n.storedAmount2 = Mathf.Min(n.maxStored, n.storedAmount2 + cycles * n.prodOutCount2);
                    }
                }
            }

            return sum;
        }

        void DeliverRecipeOutputOffline(CampNode workshop, WorkshopRecipe r)
        {
            if (workshop == null || r == null) return;
            AddWorkshopReadyOutput(workshop, r.outRes, r.outAmt);
            if (r.bonusRation > 0)
            {
                AddWorkshopReadyOutput(workshop, SurvRes.Ration, r.bonusRation);
                RationsCookedTotal += r.bonusRation;
            }
            if (r.outRes == SurvRes.Plank) PlanksCraftedTotal += r.outAmt;
            if (r.outRes == SurvRes.Nails) NailsCraftedTotal += r.outAmt;
            if (r.outRes == SurvRes.LinenShirt || r.outRes == SurvRes.LeatherBoots || r.outRes == SurvRes.FurCoat || r.outRes == SurvRes.PlateArmor)
                ClothesCraftedTotal += r.outAmt;
            if (r.outRes == SurvRes.HerbPoultice || r.outRes == SurvRes.WarmTea || r.outRes == SurvRes.MedKit)
                MedsCraftedTotal += r.outAmt;
            if (r.outRes == SurvRes.FurCoat) FurCoatsCraftedTotal += r.outAmt;
            if (r.outRes == SurvRes.PlateArmor) PlateArmorsCraftedTotal += r.outAmt;
            DailyCraftsDone++;
            workshop.readyXpPending += 10 + r.unlockBuildingLv * 4;
        }

        /// <summary>零分配快速哈希，用于自动捕获所有游戏状态变化并触发防抖存档。</summary>
        public int ComputeSaveDirtyHash(ForestMap map)
        {
            unchecked
            {
                int h = 17;
                if (map != null) h = h * 31 + map.ClearedVersion;
                h = h * 31 + CampLevel;
                h = h * 31 + CampXp;
                h = h * 31 + Coins;
                h = h * 31 + QuestIndex;
                h = h * 31 + (QuestRewardPending ? 1 : 0);
                h = h * 31 + SatisfiedToday;
                h = h * 31 + _demandSeq;
                h = h * 31 + HordeWaveCleared;
                h = h * 31 + (HordeWarningTriggered ? 1 : 0);
                h = h * 31 + (HordePosterShown ? 1 : 0);
                h = h * 31 + (HordeRepelled ? 1 : 0);
                h = h * 31 + TotalRecruitPulls;
                h = h * 31 + RecruitPityCounter;
                h = h * 31 + (int)SelectedFormation;
                h = h * 31 + _unlockedFormations.Count;
                h = h * 31 + _storyFlags.Count;
                h = h * 31 + MaxClearedCityZone;
                h = h * 31 + (int)ActiveLeaderLoadout.headTier;
                h = h * 31 + (int)ActiveLeaderLoadout.bodyTier;
                h = h * 31 + (int)ActiveLeaderLoadout.legsTier;
                h = h * 31 + (int)ActiveLeaderLoadout.weaponTier;
                h = h * 31 + (int)SelectedLeaderSkill;
                h = h * 31 + TruckRearMineLv;
                h = h * 31 + (int)EquippedTurret;
                h = h * 31 + (int)EquippedSideWeapon;
                h = h * 31 + (int)EquippedRearGadget;
                h = h * 31 + (int)SelectedTruckPaint;
                h = h * 31 + (CoDriverHeroId != null ? CoDriverHeroId.GetHashCode() : 0);
                h = h * 31 + (AutoReplantFarm ? 1 : 0);
                h = h * 31 + (AutoFeedRanch ? 1 : 0);
                h = h * 31 + (AutoChainNextStage ? 1 : 0);
                h = h * 31 + Mathf.FloorToInt(PatrolAccumSec / 60f);

                foreach (var kv in _res)
                    if (kv.Value != 0) h = h * 31 + ((int)kv.Key * 131 + kv.Value);

                for (int i = 0; i < Nodes.Count; i++)
                {
                    CampNode n = Nodes[i];
                    h = h * 31 + ((int)n.state * 17 + n.level * 5 + n.storedAmount + n.storedAmount2 * 3 + n.TotalReadyOutputCount * 11 + n.queue.Count * 29 + (n.siteUncovered ? 7 : 0) + (n.siteSalvageCleared ? 13 : 0));
                }

                for (int i = 0; i < FarmPlots.Count; i++)
                {
                    FarmPlotSlot f = FarmPlots[i];
                    h = h * 31 + ((int)f.phase * 11 + (int)f.seedKind * 3 + (f.watered ? 1 : 0) + (f.fertilized ? 2 : 0) + (f.pollinated ? 4 : 0) + (string.IsNullOrEmpty(f.mutantFloraId) ? 0 : 17));
                }
                h = h * 31 + FarmBasketCount * 13 + FarmBasketClaimedTotal * 7;

                for (int i = 0; i < RanchPens.Count; i++)
                {
                    RanchPenSlot r = RanchPens[i];
                    h = h * 31 + ((int)r.animal * 7 + (r.feeding ? 1 : 0) + (r.readyToCollect ? 2 : 0));
                }

                for (int i = 0; i < Heroes.Count; i++)
                {
                    HeroSpec hs = Heroes[i];
                    h = h * 31 + ((hs.unlocked ? 1 : 0) + hs.level * 13 + hs.star * 37 + hs.starPetals * 7 + hs.shards * 3 + (int)hs.skinTier * 19);
                    for (int k = 0; k < 4; k++) h = h * 31 + (hs.skillLevels[k] * 7 + hs.equipTiers[k] * 3);
                    for (int b = 0; b < 3; b++) h = h * 31 + (int)hs.equippedBadges[b];
                }

                for (int i = 0; i < FormationSlots.Length; i++) h = h * 31 + FormationSlots[i];
                for (int i = 0; i < LeaderGearTiers.Length; i++) h = h * 31 + LeaderGearTiers[i];
                for (int i = 0; i < LeaderTalentLvs.Length; i++) h = h * 31 + LeaderTalentLvs[i];
                for (int i = 0; i < TruckChassisLvs.Length; i++) h = h * 31 + TruckChassisLvs[i];
                for (int i = 0; i < TruckTurretLvs.Length; i++) h = h * 31 + TruckTurretLvs[i];
                for (int i = 0; i < TruckSideWeaponLvs.Length; i++) h = h * 31 + TruckSideWeaponLvs[i];

                for (int i = 0; i < DelegationPosts.Count; i++)
                {
                    var arr = DelegationPosts[i].assignedHeroIds;
                    for (int s = 0; s < arr.Length; s++)
                        h = h * 31 + (arr[s] != null ? arr[s].GetHashCode() : 0);
                }

                for (int i = 0; i < CaravanOffers.Count; i++)
                    h = h * 31 + (CaravanOffers[i].traded ? 1 : 0);

                h = h * 31 + PlanksCraftedTotal + NailsCraftedTotal + RationsCookedTotal + ClothesCraftedTotal +
                    MedsCraftedTotal + FishCaughtTotal + FarmHarvestedTotal + RanchCollectedTotal +
                    OrdersCompletedTotal + CaravanTradesTotal + CityRunsCompleted;
                h = h * 31 + FishRodLevel * 17 + FishCodexClaimedMilestones * 31 + FishManualPityCounter * 7 + CaughtFishRecords.Count * 13;
                foreach (var kv in CaughtFishRecords)
                    if (kv.Value != null) h = h * 31 + kv.Value.count * 5 + Mathf.RoundToInt(kv.Value.maxWeightKg * 10f);
                h = h * 31 + FarmToolLevel * 19 + FloraCodexClaimedMilestones * 29 + FarmManualPityCounter * 11 + DiscoveredFloraRecords.Count * 23;
                foreach (var kv in DiscoveredFloraRecords)
                    if (kv.Value != null) h = h * 31 + kv.Value.count * 7 + Mathf.RoundToInt(kv.Value.maxSizeVal * 10f);

                return h;
            }
        }

        static OutfitTier ClampTier(int v) => (OutfitTier)Mathf.Clamp(v, 0, 2);

        static void CopyClamped(int[] src, int[] dst, int min, int max)
        {
            if (src == null || dst == null) return;
            for (int i = 0; i < src.Length && i < dst.Length; i++)
                dst[i] = Mathf.Clamp(src[i], min, max);
        }
    }
}
