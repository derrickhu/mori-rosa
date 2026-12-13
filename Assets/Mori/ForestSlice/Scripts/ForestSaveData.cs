using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》v1 全量存档数据结构（Unity JsonUtility 原生可序列化，IL2CPP/WASM 零反射风险）。
    /// 全部关键对象按字符串 ID 或枚举整数值映射，保证后续版本新增资源/建筑/英雄时向下兼容。
    /// </summary>
    [Serializable]
    public sealed class MoriSaveData
    {
        public int schemaVersion = CloudConfig.SchemaVersion;
        public long savedAtUtcMs;
        public int startStage;

        // --- 1. 营地主线进度与经济 ---
        public int campLevel = 1;
        public int campXp;
        public int coins = 120;
        public int questIndex;
        public bool questRewardPending;
        public int satisfiedToday;
        public int demandSeq;

        // --- 2. 尸潮与战局状态 ---
        public int hordeWaveCleared;
        public bool hordeWarningTriggered;
        public bool hordePosterShown;
        public bool hordeRepelled;
        public float hordeTimerSec = 1799f;

        // --- 3. 自动化开关与冷却/保底 ---
        public bool autoChainNextStage;
        public bool autoReplantFarm = true;
        public bool autoFeedRanch = true;
        public bool autoExchangeUniversalShards = true;
        public float patrolAccumSec = 480f;
        public float orderRefreshCooldown;
        public float sweepCooldownSec;
        public float caravanRefreshTimer = 90f;
        public int totalRecruitPulls;
        public int recruitPityCounter;
        public bool gmUnlockFullSquad;
        public bool manualFormationEdited;

        // --- 4. 全 17 项主线与生涯累计统计 ---
        public int planksCraftedTotal;
        public int nailsCraftedTotal;
        public int rationsCookedTotal;
        public int clothesCraftedTotal;
        public int furCoatsCraftedTotal;
        public int plateArmorsCraftedTotal;
        public int medsCraftedTotal;
        public int scrapSalvagedTotal;
        public int fishCaughtTotal;
        public int farmHarvestedTotal;
        public int ranchCollectedTotal;
        public int compostUsedTotal;
        public int heroLevelUpsTotal;
        public int ordersCompletedTotal;
        public int medicalOrdersCompletedTotal;
        public int caravanTradesTotal;
        public int cityRunsCompleted;

        // --- 5. 单调剧情标记 & 已发现资源图鉴 ---
        public List<string> storyFlags = new List<string>();
        public List<int> revealedRes = new List<int>();

        // --- 6. 背包资源（仅存 count > 0） ---
        public List<ResSaveEntry> resources = new List<ResSaveEntry>();

        // --- 7. 32×32 林地开垦位图（128 字节 -> 172 字符 Base64） ---
        public string clearedMaskB64 = "";

        // --- 8. 建筑与作坊排产队列 ---
        public List<NodeSaveEntry> nodes = new List<NodeSaveEntry>();

        // --- 9. 生态农田与山林畜牧栏 ---
        public List<FarmPlotSaveEntry> farmPlots = new List<FarmPlotSaveEntry>();
        public List<RanchPenSaveEntry> ranchPens = new List<RanchPenSaveEntry>();

        // --- 10. 英雄、委任、战术布阵与徽章 ---
        public List<HeroSaveEntry> heroes = new List<HeroSaveEntry>();
        public List<DelegationPostSaveEntry> delegationPosts = new List<DelegationPostSaveEntry>();
        public int selectedFormation;
        public List<int> unlockedFormations = new List<int>();
        public string[] formationSlotHeroIds = new string[9];
        public List<BadgeSaveEntry> ownedBadges = new List<BadgeSaveEntry>();

        // --- 11. 领主阿澈换装/装具/天赋 & 末日武装战车 & 沦陷城区 ---
        public int leaderHeadTier;
        public int leaderBodyTier;
        public int leaderLegsTier;
        public int leaderWeaponTier;
        public bool leaderOutfitManuallyCustomized;
        public int[] leaderGearTiers = new int[6];
        public int[] leaderTalentLvs = new int[3];
        public int selectedLeaderSkill;

        public int[] truckChassisLvs = new int[4] { 1, 1, 1, 1 };
        public int[] truckTurretLvs = new int[3] { 1, 0, 0 };
        public int[] truckSideWeaponLvs = new int[3];
        public int truckRearMineLv;
        public int equippedTurret;
        public int equippedSideWeapon;
        public int equippedRearGadget;
        public int selectedTruckPaint;
        public string coDriverHeroId = "dachui";
        public int maxClearedCityZone = -1;

        // --- 12. 居民订单与山口行商 ---
        public List<OrderSaveEntry> activeOrders = new List<OrderSaveEntry>();
        public List<CaravanSaveEntry> caravanOffers = new List<CaravanSaveEntry>();

        // --- 13. 南岸垂钓：鱼竿等级、图鉴鱼种与积分里程碑 ---
        public int fishRodLevel = 1;
        public int fishCodexClaimedMilestones;
        public int fishManualPityCounter;
        public List<FishCodexSaveEntry> caughtFishEntries = new List<FishCodexSaveEntry>();

        // --- 14. 山林田园：农具等级、奇花异果图鉴与积分里程碑 ---
        public int farmToolLevel = 1;
        public int floraCodexClaimedMilestones;
        public int farmManualPityCounter;
        public int farmBasketCount;
        public int farmBasketClaimedTotal;
        public List<FloraCodexSaveEntry> discoveredFloraEntries = new List<FloraCodexSaveEntry>();

        // --- 15. 商业化节奏、轻体力、每日活跃、7 日目标、勋章精炼与都市难度阶 (v1.0.23+) ---
        public int pacingSchemaVersion; // 0 = 老存档需平滑迁移, 2 = v1.0.23+ 新节奏体系
        public int lastDailyResetYmd;
        public int accountCreatedYmd;
        public int loginDayCount = 1;

        public int dieselFuel = 6;
        public float dieselFuelRegenSec;
        public int fishBait = 15;
        public float fishBaitRegenSec;

        public int dailyCaravanTicketsBought;
        public int dailyCaravanBooksBought;
        public int dailyOrderBagsWithTicket;
        public int dailyFreeSweepsUsed;
        public int[] dailyFishMarketBuys = new int[3];

        public int dailyOrdersDone;
        public int dailyCraftsDone;
        public int dailyCityRunsDone;
        public int dailyBattleDone;
        public int dailyUpgradesDone;
        public int dailyGatherActionsDone;
        public int dailyPatrolClaimed;
        public int dailyRadioOrTradeDone;
        public int dailyAdsWatched;
        public int dailyTaskClaimedMask;
        public int dailyChestClaimedMask;
        public int dailyAdMilestoneMask;
        public int[] dailyAdUsedByPlacement = new int[9];

        public float secondBuilderSec;
        public float workshopOverclockSec;
        public float defeatBreakthroughBuffSec;

        public int sevenDayClaimedMask;
        public int[] badgeEnhanceLvs = new int[6];
        public int[] cityZoneThreatCleared = new int[5];
        public int selectedCityThreatTier;

        public int heroMedalBreakthroughsTotal;
        public int badgeEnhancesTotal;
        public int truckModsTotal;
        public int leaderGearForgedTotal;
        public int farmToolUpgradesTotal;
        public int fishRodUpgradesTotal;
        public int delegatesAssignedTotal;
        public int patrolClaimedTotal;

        /// <summary>将 ForestMap 32×32 开垦状态压成 128B Base64 字符串。</summary>
        public static string EncodeClearedMask(ForestMap map)
        {
            if (map == null) return "";
            const int N = ForestMap.N;
            byte[] bits = new byte[(N * N + 7) / 8];
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    if (!map.IsCleared(x, y)) continue;
                    int idx = y * N + x;
                    bits[idx >> 3] |= (byte)(1 << (idx & 7));
                }
            }
            return Convert.ToBase64String(bits);
        }

        /// <summary>解码 Base64 开垦位图；失败时返回 null。</summary>
        public static bool[,] DecodeClearedMask(string b64)
        {
            if (string.IsNullOrEmpty(b64)) return null;
            try
            {
                byte[] bits = Convert.FromBase64String(b64);
                const int N = ForestMap.N;
                if (bits.Length < (N * N + 7) / 8) return null;
                var grid = new bool[N, N];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        int idx = y * N + x;
                        grid[x, y] = (bits[idx >> 3] & (1 << (idx & 7))) != 0;
                    }
                }
                return grid;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    [Serializable]
    public sealed class ResSaveEntry
    {
        public int id;
        public int count;
    }

    [Serializable]
    public sealed class QueueItemSaveEntry
    {
        public string recipeId;
        public float timer;
        public float duration;
    }

    [Serializable]
    public sealed class NodeSaveEntry
    {
        public string id;
        public int state;
        public int level;
        public bool siteUncovered;
        public bool siteSalvageCleared;
        public int storedRes;
        public int storedAmount;
        public int storedAmount2;
        public float prodTimer;
        public bool isUpgradingExisting;
        public float buildTimer;
        public float buildDuration;
        public string activeTitle;
        public List<QueueItemSaveEntry> queue = new List<QueueItemSaveEntry>();
        public List<ResSaveEntry> readyOutputs = new List<ResSaveEntry>();
    }

    [Serializable]
    public sealed class FarmPlotSaveEntry
    {
        public int index;
        public int phase;
        public int seedKind;
        public int lastSeedKind;
        public float timer;
        public float duration;
        public bool watered;
        public bool fertilized;
        public bool pollinated;
        public bool tendedThisCycle;
        public string mutantFloraId = "";
        public float mutantSizeVal;
        public bool mutantRolled;
    }

    [Serializable]
    public sealed class RanchPenSaveEntry
    {
        public int index;
        public int animal;
        public bool feeding;
        public bool readyToCollect;
        public float timer;
        public float duration;
    }

    [Serializable]
    public sealed class HeroSaveEntry
    {
        public string id;
        public bool unlocked;
        public int level;
        public int star;
        public int starPetals;
        public int shards;
        public int spentHeroExp;
        public int spentSkillBooks;
        public int skinTier;
        public int[] skillLevels = new int[4];
        public int[] equipTiers = new int[4];
        public int[] equippedBadges = new int[3];
    }

    [Serializable]
    public sealed class DelegationPostSaveEntry
    {
        public int kind;
        public string[] assignedHeroIds;
    }

    [Serializable]
    public sealed class BadgeSaveEntry
    {
        public int id;
        public int count;
    }

    [Serializable]
    public sealed class OrderSaveEntry
    {
        public int slotIndex;
        public int category;
        public int walkerIndex;
        public string speakerName;
        public string portraitKey;
        public string categoryTag;
        public string complaint;
        public string thanksLine;
        public int res1;
        public int amt1;
        public int res2;
        public int amt2;
        public int xpReward;
        public int coinReward;
        public int blueprintBonus;
    }

    [Serializable]
    public sealed class CaravanSaveEntry
    {
        public string title;
        public int giveRes;
        public int giveAmt;
        public int coinGain;
        public int blueprintGain;
        public bool traded;
    }

    [Serializable]
    public sealed class FishCodexSaveEntry
    {
        public string id;
        public int count;
        public int maxWeightKg10; // 精确到 0.1kg 的整数存储，避免浮点序列化精度漂移
    }

    [Serializable]
    public sealed class FloraCodexSaveEntry
    {
        public string id;
        public int count;
        public int maxSize10; // 精确到 0.1 单位的整数存储
    }

    public struct OfflineProgressSummary
    {
        public float elapsedSec;
        public int buildingsReadyCount;
        public int workshopItemsFinished;
        public int farmPlotsRipened;
        public int ranchPensReady;
        public int patrolMinutesAdded;
        public int patrolCoinsPreview;
        public int patrolExpPreview;
        public int patrolBooksPreview;
        public int fuelRegened;
        public int baitRegened;
        public bool doubleAdClaimed;

        public bool HasNotableProgress =>
            elapsedSec >= 60f &&
            (buildingsReadyCount > 0 || workshopItemsFinished > 0 || farmPlotsRipened > 0 || ranchPensReady > 0 || patrolMinutesAdded >= 1);

        public string BuildSummaryToast()
        {
            int mins = Mathf.Max(1, Mathf.FloorToInt(elapsedSec / 60f));
            string durStr = mins >= 60 ? $"{mins / 60}小时{mins % 60}分" : $"{mins}分钟";
            var parts = new List<string>(5);
            if (buildingsReadyCount > 0) parts.Add($"建筑待敲锤×{buildingsReadyCount}");
            if (workshopItemsFinished > 0) parts.Add($"工坊完工×{workshopItemsFinished}");
            if (farmPlotsRipened > 0) parts.Add($"农田成熟×{farmPlotsRipened}");
            if (ranchPensReady > 0) parts.Add($"畜牧待收×{ranchPensReady}");
            if (patrolMinutesAdded > 0) parts.Add($"巡逻补给+{patrolMinutesAdded}分");
            if (parts.Count == 0) return "";
            return $"离线归来({durStr})：{string.Join(" · ", parts)}";
        }
    }
}
