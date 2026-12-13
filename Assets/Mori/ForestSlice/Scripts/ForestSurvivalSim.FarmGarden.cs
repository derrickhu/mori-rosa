using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    public enum FloraRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
    }

    public sealed class FloraSpeciesDef
    {
        public readonly string id;
        public readonly string name;
        public readonly FloraRarity rarity;
        public readonly string spriteKey;
        public readonly int bonusCoins;
        public readonly int bonusVeggie;
        public readonly int codexPoints;
        public readonly float minSizeVal;
        public readonly float maxSizeVal;
        public readonly string unitLabel;
        public readonly string botanicalNote;

        public FloraSpeciesDef(string id, string name, FloraRarity rarity, string spriteKey,
            int bonusCoins, int bonusVeggie, float minSizeVal, float maxSizeVal, string unitLabel, string botanicalNote)
        {
            this.id = id;
            this.name = name;
            this.rarity = rarity;
            this.spriteKey = spriteKey;
            this.bonusCoins = bonusCoins;
            this.bonusVeggie = bonusVeggie;
            this.codexPoints = rarity == FloraRarity.Legendary ? 30 : (rarity == FloraRarity.Epic ? 20 : 10);
            this.minSizeVal = minSizeVal;
            this.maxSizeVal = maxSizeVal;
            this.unitLabel = unitLabel;
            this.botanicalNote = botanicalNote;
        }
    }

    public sealed class FloraRecord
    {
        public int count;
        public float maxSizeVal;
    }

    public struct FarmHarvestOutcome
    {
        public bool success;
        public int plotIdx;
        public CropSeedKind seedKind;
        public bool isManual;
        public int swipeComboCount;
        public bool wasFertilized;
        public bool wasPollinated;
        public bool isCritMultiplier;
        public int critMultiplierPct;
        public int mainYieldAmount;
        public SurvRes mainYieldRes;
        public int returnedSeeds;
        public bool gotGoldenSeed;
        public int bonusCoins;
        public int xpGained;

        // 奇花异果变异发现
        public bool isRareFlora;
        public FloraSpeciesDef flora;
        public bool isNewDiscovery;
        public bool isNewSizeRecord;
        public float sizeVal;
        public int codexPointsDelta;
        public string summaryMsg;
    }

    public readonly struct FloraMilestoneDef
    {
        public readonly int targetPoints;
        public readonly int rewardCoins;
        public readonly int rewardCompost;
        public readonly SurvRes bonusItem;
        public readonly int bonusItemCount;
        public readonly string crateTitle;

        public FloraMilestoneDef(int targetPoints, int rewardCoins, int rewardCompost, SurvRes bonusItem, int bonusItemCount, string crateTitle)
        {
            this.targetPoints = targetPoints;
            this.rewardCoins = rewardCoins;
            this.rewardCompost = rewardCompost;
            this.bonusItem = bonusItem;
            this.bonusItemCount = bonusItemCount;
            this.crateTitle = crateTitle;
        }
    }

    /// <summary>
    /// 山林田园 3×3 实景种田、奇花异果图鉴与农具强化核心系统：
    /// - 9 块真实立体耕地（Lv.1 开 4 块 / Lv.2 开 6 块 / Lv.3+ 开满 9 块）
    /// - 20 种手绘奇花异果图鉴（8 稀有 + 7 史诗 + 5 传说，总计 370 积分，7 档补给箱里程碑）
    /// - 30 级 6 阶农具与肥力升级（丰收暴击 / 暴击倍率 / 奇花变异率）
    /// - 手工滑扫连割 + 撒堆肥 + 金蜂授粉大幅提升奇花变异率，6 次手动收割保底出珍稀，史诗/传说为手操独占
    /// </summary>
    public sealed partial class ForestSurvivalSim
    {
        public const int MaxFarmPlots = 9;
        public const int MaxFarmToolLevel = 30;
        public const int FarmManualPityLimit = 6;

        public int FarmToolLevel { get; set; } = 1;
        public int FloraCodexClaimedMilestones { get; set; }
        public int FarmManualPityCounter { get; set; }
        public readonly Dictionary<string, FloraRecord> DiscoveredFloraRecords = new Dictionary<string, FloraRecord>(32);
        public event Action OnFarmGardenStateChanged;

        public static readonly FloraSpeciesDef[] FloraCatalog =
        {
            // --- 稀有（8 种 · 蓝色半调卡 · 图鉴积分 +10） ---
            new FloraSpeciesDef("flora_r01", "四叶幸运草", FloraRarity.Rare, "flora_r01", 22, 6, 8f, 22f, "cm", "清晨露水凝结的四叶奇草，据说能给营地带来好运。"),
            new FloraSpeciesDef("flora_r02", "蜂蜜巨南瓜", FloraRarity.Rare, "flora_r02", 26, 10, 8.5f, 28.0f, "kg", "香甜软糯的巨型蜜瓜，一颗够整个炊事房忙半天！"),
            new FloraSpeciesDef("flora_r03", "七彩山椒",   FloraRarity.Rare, "flora_r03", 24, 7, 12f, 32f, "cm", "红橙金三色同枝的烈焰山椒，炖汤驱寒提神一绝。"),
            new FloraSpeciesDef("flora_r04", "蓝莓铃兰",   FloraRarity.Rare, "flora_r04", 28, 7, 15f, 38f, "cm", "像风铃一样垂落的晴蓝花串，伴生甘甜浆果。"),
            new FloraSpeciesDef("flora_r05", "霜糖白萝卜", FloraRarity.Rare, "flora_r05", 22, 9, 3.2f, 11.5f, "kg", "脆甜如梨的胖墩墩粉头大萝卜，生啃都带冰甜汁水。"),
            new FloraSpeciesDef("flora_r06", "金丝甜玉米", FloraRarity.Rare, "flora_r06", 25, 9, 24f, 52f, "cm", "粒粒饱满闪着金光的高糖玉米，炭烤香飘十里。"),
            new FloraSpeciesDef("flora_r07", "晨露冰薄荷", FloraRarity.Rare, "flora_r07", 24, 8, 16f, 40f, "cm", "叶片沁凉如山泉的冰薄荷，是草药坊最爱的提神良方。"),
            new FloraSpeciesDef("flora_r08", "绯红草莓王", FloraRarity.Rare, "flora_r08", 30, 8, 0.4f, 1.8f, "kg", "拳头般大小的巨型红心草莓，一口爆汁甜到心坎！"),

            // --- 史诗（7 种 · 紫色半调卡 · 图鉴积分 +20） ---
            new FloraSpeciesDef("flora_e01", "月光夜兰",   FloraRarity.Epic, "flora_e01", 52, 14, 28f, 68f, "cm", "在林间暮色里散发清冷月华的幽蓝奇兰，极为稀有。"),
            new FloraSpeciesDef("flora_e02", "晶霜雪莲",   FloraRarity.Epic, "flora_e02", 58, 15, 18f, 45f, "cm", "花瓣如冰晶雕琢的寒谷雪莲，能瞬间压制尸毒热症。"),
            new FloraSpeciesDef("flora_e03", "幽蓝荧光菇", FloraRarity.Epic, "flora_e03", 50, 14, 14f, 38f, "cm", "在沃土深处悄然亮起的电光蓝菌簇，夜间可作灯火。"),
            new FloraSpeciesDef("flora_e04", "琥珀捕蝇草", FloraRarity.Epic, "flora_e04", 56, 13, 22f, 58f, "cm", "脾气火爆的红琥珀锯齿奇植，连田间害虫都闻风丧胆！"),
            new FloraSpeciesDef("flora_e05", "紫晶葡萄藤", FloraRarity.Epic, "flora_e05", 54, 16, 2.5f, 8.8f, "kg", "宛如紫水晶串成的巨型山葡萄，酿果饮士气大涨。"),
            new FloraSpeciesDef("flora_e06", "烈焰火绒花", FloraRarity.Epic, "flora_e06", 60, 14, 26f, 64f, "cm", "花瓣如跳动火舌般炽烈盛放，摸上去竟带着温热！"),
            new FloraSpeciesDef("flora_e07", "星尘蒲公英", FloraRarity.Epic, "flora_e07", 55, 15, 20f, 54f, "cm", "随风飘起金色星芒的巨型绒球，所过之处田土回春。"),

            // --- 传说（5 种 · 耀金半调卡 · 图鉴积分 +30） ---
            new FloraSpeciesDef("flora_l01", "黄金太阳花王", FloraRarity.Legendary, "flora_l01", 120, 26, 85f, 210f, "cm", "高过栅栏的灿金巨型向日葵，整座山谷因它明亮生辉！"),
            new FloraSpeciesDef("flora_l02", "生命古树苗",   FloraRarity.Legendary, "flora_l02", 135, 28, 42f, 118f, "cm", "散发翠绿微光的远古神树幼苗，蕴含磅礴生态灵气。"),
            new FloraSpeciesDef("flora_l03", "彩虹曼陀罗",   FloraRarity.Legendary, "flora_l03", 150, 25, 1.8f, 6.4f, "kg", "拔出泥土时会笑眯眯挥手的传奇彩冠曼陀罗小精灵！"),
            new FloraSpeciesDef("flora_l04", "琉璃仙灵芝",   FloraRarity.Legendary, "flora_l04", 145, 28, 25f, 66f, "cm", "层叠如云霞的玉金赤灵芝，行商愿出天价收购。"),
            new FloraSpeciesDef("flora_l05", "翡翠世界果",   FloraRarity.Legendary, "flora_l05", 175, 34, 4.2f, 14.5f, "kg", "如雕琢翡翠般流淌金脉的末日奇迹之果，田园终极至宝！"),
        };

        public static readonly FloraMilestoneDef[] FloraMilestones =
        {
            new FloraMilestoneDef(20,  180,  4, SurvRes.SeedGolden,     2, "初阶园艺补给箱"),
            new FloraMilestoneDef(50,  320,  6, SurvRes.SpeedHourglass, 3, "山林奇花补给箱"),
            new FloraMilestoneDef(90,  520,  8, SurvRes.RecruitTicket,  2, "丰收农庄荣誉箱"),
            new FloraMilestoneDef(140, 780, 10, SurvRes.HeroMedal,      3, "生态变异珍藏箱"),
            new FloraMilestoneDef(200, 1150, 14, SurvRes.ShardUnivEpic, 5, "奇花图鉴大师箱"),
            new FloraMilestoneDef(270, 1650, 18, SurvRes.RecruitTicket, 4, "传奇花王密藏箱"),
            new FloraMilestoneDef(370, 2600, 25, SurvRes.ShardUnivLeg,  6, "全图鉴翡翠至尊箱"),
        };

        public static string GetFloraRarityLabel(FloraRarity r)
        {
            switch (r)
            {
                case FloraRarity.Legendary: return "传说";
                case FloraRarity.Epic: return "史诗";
                case FloraRarity.Rare: return "稀有";
                default: return "普通";
            }
        }

        // ---------------- 农具与肥力 30 级 6 阶升级 ----------------
        public static string GetFarmToolTierTitle(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFarmToolLevel);
            if (lv <= 5) return "山林木锄水壶";
            if (lv <= 10) return "熟铁镰犁组";
            if (lv <= 15) return "精钢园艺套件";
            if (lv <= 20) return "山泉自动喷灌";
            if (lv <= 25) return "废土育种温室";
            return "传奇丰饶神器";
        }

        public static int GetFarmCritChancePct(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFarmToolLevel);
            return 4 + (lv - 1) * 2; // Lv.1: 4% -> Lv.30: 62%
        }

        public static int GetFarmCritMultiplierPct(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFarmToolLevel);
            return 220 + (lv - 1) * 15; // Lv.1: 220% -> Lv.30: 655%
        }

        public static float GetFarmMutantChancePct(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFarmToolLevel);
            return 8.0f + (lv - 1) * 1.5f; // Lv.1: 8.0% -> Lv.30: 51.5%
        }

        public static int GetFarmToolUpgradeCoinCost(int curLv)
        {
            curLv = Mathf.Clamp(curLv, 1, MaxFarmToolLevel);
            int step = curLv - 1;
            return 50 + step * 35 + step * step * 12;
        }

        public bool CanUpgradeFarmTool()
        {
            return FarmToolLevel < MaxFarmToolLevel && Coins >= GetFarmToolUpgradeCoinCost(FarmToolLevel);
        }

        public bool TryUpgradeFarmTool(out string msg)
        {
            if (FarmToolLevel >= MaxFarmToolLevel)
            {
                msg = "农具已升至满级【传奇丰饶神器】！";
                return false;
            }
            int cost = GetFarmToolUpgradeCoinCost(FarmToolLevel);
            if (Coins < cost)
            {
                msg = $"铜币不足，强化需 {cost} 铜币";
                return false;
            }
            Coins -= cost;
            string oldTier = GetFarmToolTierTitle(FarmToolLevel);
            FarmToolLevel++;
            FarmToolUpgradesTotal++;
            DailyUpgradesDone++;
            string newTier = GetFarmToolTierTitle(FarmToolLevel);
            msg = oldTier != newTier
                ? $"农具进阶至 Lv.{FarmToolLevel}【{newTier}】！"
                : $"农具强化成功！Lv.{FarmToolLevel}";
            EvaluateQuestProgress();
            OnFarmGardenStateChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        // ---------------- 奇花异果图鉴与 7 档补给箱 ----------------
        public int GetDiscoveredFloraCount()
        {
            int c = 0;
            for (int i = 0; i < FloraCatalog.Length; i++)
                if (DiscoveredFloraRecords.TryGetValue(FloraCatalog[i].id, out var rec) && rec != null && rec.count > 0)
                    c++;
            return c;
        }

        public int GetFloraCodexPoints()
        {
            int pts = 0;
            for (int i = 0; i < FloraCatalog.Length; i++)
                if (DiscoveredFloraRecords.TryGetValue(FloraCatalog[i].id, out var rec) && rec != null && rec.count > 0)
                    pts += FloraCatalog[i].codexPoints;
            return pts;
        }

        public static int GetMaxFloraCodexPoints()
        {
            int pts = 0;
            for (int i = 0; i < FloraCatalog.Length; i++)
                pts += FloraCatalog[i].codexPoints;
            return pts;
        }

        public bool HasNextFloraMilestone() => FloraCodexClaimedMilestones < FloraMilestones.Length;

        public FloraMilestoneDef GetCurrentOrFinalFloraMilestone()
        {
            int idx = Mathf.Clamp(FloraCodexClaimedMilestones, 0, FloraMilestones.Length - 1);
            return FloraMilestones[idx];
        }

        public bool CanClaimFloraCodexMilestone()
        {
            if (!HasNextFloraMilestone()) return false;
            return GetFloraCodexPoints() >= FloraMilestones[FloraCodexClaimedMilestones].targetPoints;
        }

        public bool TryClaimNextFloraCodexMilestone(out string rewardSummary)
        {
            if (!CanClaimFloraCodexMilestone())
            {
                rewardSummary = "图鉴积分未达领取条件";
                return false;
            }
            FloraMilestoneDef m = FloraMilestones[FloraCodexClaimedMilestones];
            FloraCodexClaimedMilestones++;

            Coins += m.rewardCoins;
            Add(SurvRes.Compost, m.rewardCompost, notifyToast: false);
            Add(m.bonusItem, m.bonusItemCount, notifyToast: false);
            AddXp(40 + FloraCodexClaimedMilestones * 15, new Vector2(12.6f, 13.8f));

            rewardSummary = $"{m.crateTitle}：铜币+{m.rewardCoins} · 堆肥+{m.rewardCompost} · {ResName(m.bonusItem)}×{m.bonusItemCount}";
            OnFarmGardenStateChanged?.Invoke();
            return true;
        }

        // ---------------- 田间金蜂授粉微交互 ----------------
        public bool TryPollinateFarmPlot(int plotIdx, out string msg)
        {
            msg = null;
            int cap = GetFarmPlotCap();
            if (plotIdx < 0 || plotIdx >= cap || plotIdx >= FarmPlots.Count) return false;
            FarmPlotSlot sl = FarmPlots[plotIdx];
            if (sl.phase == FarmPhase.DryTilled || sl.pollinated) return false;

            sl.pollinated = true;
            if (sl.phase == FarmPhase.Growing)
            {
                sl.timer += sl.duration * 0.32f;
                if (sl.timer >= sl.duration)
                {
                    sl.phase = FarmPhase.Ripe;
                    SyncFarmVisualPhase();
                }
            }
            msg = $"金蜂授粉成功！第 {plotIdx + 1} 块田变异率暴涨且丰收 +60%！";
            OnFarmGardenStateChanged?.Invoke();
            return true;
        }

        // ---------------- 田间互动浇水照料（每茬限免费浇水提速 1 次 +20%，杜绝 0 耗水 4 连点秒熟！） ----------------
        public bool TryTendGrowingFarmPlot(int plotIdx, out float prog01, out bool ripened, out bool becameWet)
        {
            prog01 = 0f;
            ripened = false;
            becameWet = false;
            int cap = GetFarmPlotCap();
            if (plotIdx < 0 || plotIdx >= cap || plotIdx >= FarmPlots.Count) return false;
            FarmPlotSlot sl = FarmPlots[plotIdx];
            if (sl.phase != FarmPhase.Growing) return false;
            float dur = Mathf.Max(4f, sl.duration);
            if (sl.tendedThisCycle)
            {
                prog01 = Mathf.Clamp01(sl.timer / dur);
                return false;
            }

            becameWet = !sl.watered;
            sl.watered = true;
            sl.tendedThisCycle = true;
            sl.timer = Mathf.Min(dur, sl.timer + dur * 0.20f);
            prog01 = Mathf.Clamp01(sl.timer / dur);
            if (sl.timer >= dur - 0.01f)
            {
                sl.phase = FarmPhase.Ripe;
                prog01 = 1f;
                ripened = true;
                SyncFarmVisualPhase();
            }
            OnFarmGardenStateChanged?.Invoke();
            return true;
        }

        // 仓库已满时不弹阻断报错，自动把溢出农产折算为额外铜币，保证滑扫收割丝滑爽快！
        int AddFarmYieldSafe(SurvRes res, int amt, ref int overflowCoins)
        {
            if (amt <= 0) return 0;
            if (!IsWarehouseCapped(res))
            {
                Add(res, amt, false);
                return amt;
            }
            int room = Mathf.Max(0, StorageCap - Get(res));
            int toStore = Mathf.Min(amt, room);
            int overflow = amt - toStore;
            if (toStore > 0) Add(res, toStore, false);
            if (overflow > 0) overflowCoins += overflow * 3;
            return toStore;
        }

        // ---------------- 强化收割与奇花变异结算（手动高回报 + 6 次软保底） ----------------
        FloraSpeciesDef PickFloraByRarity(FloraRarity rarity)
        {
            float totalW = 0f;
            for (int i = 0; i < FloraCatalog.Length; i++)
            {
                if (FloraCatalog[i].rarity != rarity) continue;
                bool known = DiscoveredFloraRecords.TryGetValue(FloraCatalog[i].id, out var r) && r != null && r.count > 0;
                totalW += known ? 1f : 2.5f;
            }
            float pick = UnityEngine.Random.value * totalW;
            FloraSpeciesDef last = null;
            for (int i = 0; i < FloraCatalog.Length; i++)
            {
                if (FloraCatalog[i].rarity != rarity) continue;
                last = FloraCatalog[i];
                bool known = DiscoveredFloraRecords.TryGetValue(FloraCatalog[i].id, out var r) && r != null && r.count > 0;
                pick -= known ? 1f : 2.5f;
                if (pick <= 0f) return FloraCatalog[i];
            }
            return last ?? FloraCatalog[0];
        }

        public bool TryHarvestFarmPlotRich(int plotIdx, bool isManual, int swipeComboCount, out FarmHarvestOutcome outcome)
        {
            outcome = default;
            int cap = GetFarmPlotCap();
            if (plotIdx < 0 || plotIdx >= cap || plotIdx >= FarmPlots.Count) return false;
            FarmPlotSlot sl = FarmPlots[plotIdx];
            if (sl.phase != FarmPhase.Ripe) return false;

            CampNode fn = Find("farm_a");
            int lv = Mathf.Max(1, fn != null ? fn.level : 1);
            bool wasFert = sl.fertilized;
            bool wasPoll = sl.pollinated;
            CropSeedKind seed = sl.seedKind;
            Vector2 pos = fn != null ? new Vector2(fn.gx, fn.gy) : new Vector2(12.6f, 13.8f);

            int critChancePct = GetFarmCritChancePct(FarmToolLevel) + (swipeComboCount >= 3 ? 12 : 0) + (wasPoll ? 15 : 0);
            bool isCrit = UnityEngine.Random.value * 100f < critChancePct;
            int critMultPct = GetFarmCritMultiplierPct(FarmToolLevel);

            float mul = (1f + (lv - 1) * 0.22f)
                * (wasFert ? 1.5f : 1.0f)
                * (wasPoll ? 1.6f : 1.0f)
                * (swipeComboCount >= 3 ? 1.2f : 1.0f)
                * (isCrit ? (critMultPct / 100f) : 1.0f);

            SurvRes mainRes;
            int mainAmt;
            int coinGain = isCrit ? 14 : 5;
            switch (seed)
            {
                case CropSeedKind.Flax:
                    mainRes = SurvRes.Cloth;
                    mainAmt = Mathf.RoundToInt(4 * mul);
                    AddFarmYieldSafe(SurvRes.Cloth, mainAmt, ref coinGain);
                    AddFarmYieldSafe(SurvRes.Veggie, Mathf.RoundToInt(2 * mul), ref coinGain);
                    break;
                case CropSeedKind.Herb:
                    mainRes = SurvRes.Herb;
                    mainAmt = Mathf.RoundToInt(4 * mul);
                    AddFarmYieldSafe(SurvRes.Herb, mainAmt, ref coinGain);
                    AddFarmYieldSafe(SurvRes.Veggie, Mathf.Max(1, Mathf.RoundToInt(1.5f * mul)), ref coinGain);
                    break;
                case CropSeedKind.Golden:
                    mainRes = SurvRes.Veggie;
                    mainAmt = Mathf.RoundToInt(7 * mul);
                    AddFarmYieldSafe(SurvRes.Veggie, mainAmt, ref coinGain);
                    AddFarmYieldSafe(SurvRes.Herb, Mathf.RoundToInt(5 * mul), ref coinGain);
                    AddFarmYieldSafe(SurvRes.Cloth, Mathf.RoundToInt(4 * mul), ref coinGain);
                    coinGain += 80;
                    break;
                default:
                    mainRes = SurvRes.Veggie;
                    mainAmt = Mathf.RoundToInt(5 * mul);
                    AddFarmYieldSafe(SurvRes.Veggie, mainAmt, ref coinGain);
                    break;
            }

            // 留种自循环
            int returnedSeeds = 0;
            bool gotGoldenSeed = false;
            if (seed != CropSeedKind.Golden)
            {
                SurvRes seedRes = SeedResFor(seed);
                float bonusChance = 0.30f + GetPostScoreSum(DelegationPostKind.FarmYield) * 0.008f + (wasFert ? 0.55f : 0f);
                returnedSeeds = _ecoRng.NextDouble() < bonusChance ? 2 : 1;
                Add(seedRes, returnedSeeds, false);
                if (_ecoRng.NextDouble() < (wasFert ? 0.28 : 0.10))
                {
                    Add(SurvRes.SeedGolden, 1, false);
                    gotGoldenSeed = true;
                }
            }

            // 奇花异果变异检定（手动高回报 + 6 次软保底 + 施肥/授粉/黄金种大幅增幅）
            float baseMut = GetFarmMutantChancePct(FarmToolLevel) / 100f;
            float effMut = isManual
                ? baseMut * 1.85f * (wasFert ? 1.55f : 1.0f) * (wasPoll ? 1.95f : 1.0f) * (seed == CropSeedKind.Golden ? 1.80f : 1.0f) + (swipeComboCount >= 3 ? 0.08f : 0f)
                : baseMut * 0.20f;
            effMut = Mathf.Clamp(effMut, isManual ? 0.14f : 0.02f, isManual ? 0.88f : 0.12f);

            bool hitPity = isManual && FarmManualPityCounter >= (FarmManualPityLimit - 1);
            bool gotRareFlora = hitPity || UnityEngine.Random.value < effMut;

            outcome = new FarmHarvestOutcome
            {
                success = true,
                plotIdx = plotIdx,
                seedKind = seed,
                isManual = isManual,
                swipeComboCount = swipeComboCount,
                wasFertilized = wasFert,
                wasPollinated = wasPoll,
                isCritMultiplier = isCrit,
                critMultiplierPct = critMultPct,
                mainYieldAmount = mainAmt,
                mainYieldRes = mainRes,
                returnedSeeds = returnedSeeds,
                gotGoldenSeed = gotGoldenSeed,
                bonusCoins = coinGain,
                xpGained = seed == CropSeedKind.Golden ? 26 : 14,
            };

            if (gotRareFlora)
            {
                FloraRarity rarity;
                if (!isManual)
                {
                    rarity = FloraRarity.Rare; // 自动托管仅偶遇稀有；史诗/传说奇花为手操专属！
                }
                else
                {
                    float toolProg = Mathf.Clamp01((FarmToolLevel - 1) / 24f);
                    float legChance = Mathf.Lerp(0.08f, 0.22f, toolProg) * (wasPoll || seed == CropSeedKind.Golden ? 1.5f : 1f);
                    float epicChance = Mathf.Lerp(0.24f, 0.36f, toolProg) * (wasFert ? 1.25f : 1f);
                    float rRoll = UnityEngine.Random.value;
                    if (rRoll < legChance) rarity = FloraRarity.Legendary;
                    else if (rRoll < legChance + epicChance) rarity = FloraRarity.Epic;
                    else rarity = FloraRarity.Rare;
                }

                FloraSpeciesDef fl = PickFloraByRarity(rarity);
                if (isManual) FarmManualPityCounter = 0;

                float sz = Mathf.Lerp(fl.minSizeVal, fl.maxSizeVal, Mathf.Pow(UnityEngine.Random.value, (wasFert || wasPoll) ? 0.72f : 1.0f));
                sz = Mathf.Round(sz * 10f) / 10f;

                if (!DiscoveredFloraRecords.TryGetValue(fl.id, out FloraRecord rec) || rec == null)
                {
                    rec = new FloraRecord();
                    DiscoveredFloraRecords[fl.id] = rec;
                }
                bool isNew = rec.count == 0;
                bool isRec = rec.count > 0 && sz > rec.maxSizeVal;
                if (sz > rec.maxSizeVal) rec.maxSizeVal = sz;
                rec.count++;

                int flCoins = fl.bonusCoins + (isNew ? fl.bonusCoins / 2 : 0);
                AddFarmYieldSafe(SurvRes.Veggie, fl.bonusVeggie, ref coinGain);
                coinGain += flCoins;
                outcome.isRareFlora = true;
                outcome.flora = fl;
                outcome.isNewDiscovery = isNew;
                outcome.isNewSizeRecord = isRec;
                outcome.sizeVal = sz;
                outcome.codexPointsDelta = isNew ? fl.codexPoints : 0;
                outcome.bonusCoins = coinGain;
                outcome.xpGained += fl.rarity == FloraRarity.Legendary ? 55 : (fl.rarity == FloraRarity.Epic ? 36 : 22);
            }
            else if (isManual)
            {
                FarmManualPityCounter++;
            }

            Coins += coinGain;
            FarmHarvestedTotal++;
            DailyGatherActionsDone++;
            AddXp(outcome.xpGained, pos);

            sl.phase = FarmPhase.DryTilled;
            sl.timer = 0f;
            sl.watered = false;
            sl.fertilized = false;
            sl.pollinated = false;
            sl.tendedThisCycle = false;

            if (AutoReplantFarm && Get(SeedResFor(sl.lastSeedKind)) > 0)
                TryPlantFarmPlot(plotIdx, sl.lastSeedKind, allowCoinEmergencyBuy: false, out _);
            else
                SyncFarmVisualPhase();

            outcome.summaryMsg = outcome.isRareFlora
                ? $"变异收获【{outcome.flora.name}】！{ResName(mainRes)}+{mainAmt} · 铜币+{coinGain}"
                : (isCrit ? $"丰收暴击 ×{critMultPct}%！{ResName(mainRes)}+{mainAmt}" : $"{ResName(mainRes)}+{mainAmt} · 返种×{Mathf.Max(1, returnedSeeds)}");

            OnFarmGardenStateChanged?.Invoke();
            return true;
        }
    }
}
