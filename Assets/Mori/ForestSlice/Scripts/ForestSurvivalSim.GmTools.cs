using System;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》工作室标准 GM 扩展业务指令（独立 partial 文件防热点冲突）：
    /// 覆盖 v1.0.23+ 最新玩法验收：主线跳步、全营地解锁、战车改装/车长装备/全尸城、轻体力、模拟离线与每日重置。
    /// </summary>
    public sealed partial class ForestSurvivalSim
    {
        public string GmCompleteCurrentQuest()
        {
            QuestInfo q = GetCurrentQuest();
            QuestIndex++;
            QuestRewardPending = false;
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
            return $"已跳过主线 #{QuestIndex}（原：{q.text}）";
        }

        public int GmUnlockAllCampBuildings(ForestMap map)
        {
            int activated = 0;
            if (map != null)
            {
                map.ClearRectInstant(3, 3, 28, 28);
                map.RebuildMask();
            }
            for (int i = 0; i < Nodes.Count; i++)
            {
                CampNode n = Nodes[i];
                if (n == null) continue;
                if (n.kind == NodeKind.RelicLoot) continue;
                n.siteUncovered = true;
                n.siteSalvageCleared = true;
                if (n.state != NodeState.Active)
                {
                    n.state = NodeState.Active;
                    n.isUpgradingExisting = false;
                    n.level = Mathf.Max(1, n.level);
                    activated++;
                }
            }
            if (CampLevel < 8) CampLevel = 8;
            CheckLevelHeroUnlocks(silent: true);
            AutoAssignHeroes();
            EnsureCombatSquad();
            EnsureActiveOrders();
            RefreshCaravanOffers();
            EvaluateQuestProgress();
            OnRetentionOrGoalsChanged?.Invoke();
            return activated;
        }

        public string GmUnlockTruckAndAllCityZones(ForestMap map)
        {
            if (CampLevel < 6) CampLevel = 6;
            CampNode truck = Find("relic_truck");
            if (truck != null)
            {
                truck.siteUncovered = true;
                truck.siteSalvageCleared = true;
                truck.state = NodeState.Active;
                truck.isUpgradingExisting = false;
                truck.level = Mathf.Max(1, truck.level);
            }
            CampNode road = Find("relic_road_gate");
            if (road != null)
            {
                road.siteUncovered = true;
                road.siteSalvageCleared = true;
                road.state = NodeState.Active;
                road.isUpgradingExisting = false;
                road.level = Mathf.Max(1, road.level);
            }
            MaxClearedCityZone = 4;
            for (int z = 0; z < CityZoneThreatCleared.Length; z++)
                CityZoneThreatCleared[z] = Mathf.Max(CityZoneThreatCleared[z], 2);
            DieselFuel = Mathf.Max(DieselFuel, MaxDieselFuel);
            if (map != null) SyncRevealedNodes(map, silent: true);
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return $"已解锁武装战车与全 5 大丧尸城区（含精英/极危难度），燃油已满 ({DieselFuel}/{MaxDieselFuel})";
        }

        public string GmUpgradeAllTruckSlots(int addLv = 1)
        {
            int delta = Mathf.Max(1, addLv);
            CampNode truck = Find("relic_truck");
            if (truck != null && truck.state != NodeState.Active)
            {
                truck.siteUncovered = true;
                truck.siteSalvageCleared = true;
                truck.state = NodeState.Active;
                truck.level = Mathf.Max(1, truck.level);
            }
            for (int i = 0; i < TruckChassisLvs.Length; i++)
                TruckChassisLvs[i] = Mathf.Clamp(TruckChassisLvs[i] + delta, 1, MaxTruckSlotLv);
            for (int i = 0; i < TruckTurretLvs.Length; i++)
                TruckTurretLvs[i] = Mathf.Clamp(Mathf.Max(1, TruckTurretLvs[i]) + delta, 1, MaxTruckSlotLv);
            for (int i = 1; i < TruckSideWeaponLvs.Length; i++)
                TruckSideWeaponLvs[i] = Mathf.Clamp(Mathf.Max(1, TruckSideWeaponLvs[i]) + delta, 1, MaxTruckSlotLv);
            TruckRearMineLv = Mathf.Clamp(TruckRearMineLv + delta, 1, MaxTruckSlotLv);
            TruckModsTotal += delta;
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return $"战车全部底盘与武器位 +{delta} 级（战车评分 {WarTruckTotalPowerScore}）";
        }

        public string GmUpgradeAllLeaderGear(int addTier = 1)
        {
            int delta = Mathf.Max(1, addTier);
            for (int i = 0; i < LeaderGearTiers.Length; i++)
                LeaderGearTiers[i] = Mathf.Clamp(LeaderGearTiers[i] + delta, 0, MaxLeaderGearTier);
            for (int i = 0; i < LeaderTalentLvs.Length; i++)
                LeaderTalentLvs[i] = Mathf.Clamp(LeaderTalentLvs[i] + delta, 0, MaxLeaderTalentLv);
            LeaderGearForgedTotal += delta;
            EvaluateQuestProgress();
            OnWarTruckOrLeaderChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return $"车长全套装备与天赋 +{delta} 阶（总装备阶数 {GetTotalLeaderGearTiers()}）";
        }

        public string GmGrantFuelAndBait(int fuelDelta, int baitDelta)
        {
            if (fuelDelta > 0) DieselFuel = Mathf.Min(MaxDieselFuel + 20, DieselFuel + fuelDelta);
            if (baitDelta > 0) FishBait = Mathf.Min(MaxFishBait + 100, FishBait + baitDelta);
            OnRetentionOrGoalsChanged?.Invoke();
            return $"燃油={DieselFuel} · 万能鱼饵={FishBait}";
        }

        public OfflineProgressSummary GmSimulateOfflineHours(float hours)
        {
            float sec = Mathf.Clamp(hours * 3600f, 60f, 43200f);
            OfflineProgressSummary sum = AdvanceOfflineTime(sec);
            PendingOfflineSummary = sum;
            HasPendingOfflineModal = sum.HasNotableProgress;
            OnRetentionOrGoalsChanged?.Invoke();
            return sum;
        }

        public string GmResetDailyLimitsAndAds()
        {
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
            DieselFuel = MaxDieselFuel;
            FishBait = MaxFishBait;
            LoginDayCount = Mathf.Min(7, LoginDayCount + 1);
            OnRetentionOrGoalsChanged?.Invoke();
            return $"已重置今日全部广告/限购/活跃次数，累计登录天数推进至第 {LoginDayCount} 天！";
        }
    }
}
