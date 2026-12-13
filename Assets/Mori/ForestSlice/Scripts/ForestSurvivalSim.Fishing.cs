using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    public enum FishRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
    }

    public sealed class FishSpeciesDef
    {
        public readonly string id;
        public readonly string name;
        public readonly FishRarity rarity;
        public readonly string spriteKey;
        public readonly int baseFishYield;
        public readonly int bonusCoins;
        public readonly int codexPoints;
        public readonly float minWeightKg;
        public readonly float maxWeightKg;
        public readonly string habitatNote;

        public FishSpeciesDef(string id, string name, FishRarity rarity, string spriteKey,
            int baseFishYield, int bonusCoins, float minWeightKg, float maxWeightKg, string habitatNote)
        {
            this.id = id;
            this.name = name;
            this.rarity = rarity;
            this.spriteKey = spriteKey;
            this.baseFishYield = baseFishYield;
            this.bonusCoins = bonusCoins;
            this.codexPoints = rarity == FishRarity.Legendary ? 30 : (rarity == FishRarity.Epic ? 20 : 10);
            this.minWeightKg = minWeightKg;
            this.maxWeightKg = maxWeightKg;
            this.habitatNote = habitatNote;
        }
    }

    public sealed class FishCatchRecord
    {
        public int count;
        public float maxWeightKg;
    }

    public struct FishHookPreview
    {
        public bool isManual;
        public bool isSpecial;
        public FishSpeciesDef species; // 非空代表本竿上钩的稀有/史诗/传说鱼种
        public float struggleSpeed;    // 搏斗阻力倍率（普通 1.0，稀有 1.25，史诗 1.48，传说 1.72）
    }

    public struct FishCatchOutcome
    {
        public bool isManual;
        public bool isSpecial;
        public FishSpeciesDef species;
        public bool isNewDiscovery;
        public bool isNewWeightRecord;
        public float weightKg;
        public bool isPerfectHook;
        public bool isCritMultiplier;
        public int critMultiplierPct;
        public int totalFishYield;
        public int bonusCoins;
        public int xpGained;
        public int codexPointsDelta;
    }

    public readonly struct FishMilestoneDef
    {
        public readonly int targetPoints;
        public readonly int rewardCoins;
        public readonly int rewardFish;
        public readonly SurvRes bonusItem;
        public readonly int bonusItemCount;
        public readonly string crateTitle;

        public FishMilestoneDef(int targetPoints, int rewardCoins, int rewardFish, SurvRes bonusItem, int bonusItemCount, string crateTitle)
        {
            this.targetPoints = targetPoints;
            this.rewardCoins = rewardCoins;
            this.rewardFish = rewardFish;
            this.bonusItem = bonusItem;
            this.bonusItemCount = bonusItemCount;
            this.crateTitle = crateTitle;
        }
    }

    /// <summary>
    /// 南岸溪流趣味垂钓核心系统（对标《水世界》并深度融入《末日囤货狂》经济闭环）：
    /// - 20 种手绘山溪/变异珍稀鱼类图鉴（8 稀有 + 7 史诗 + 5 传说，最高 370 图鉴积分，7 档补给箱里程碑）
    /// - 30 级 6 阶鱼竿强化系统（加倍概率 / 加倍倍率 / 大鱼概率三维度直观成长）
    /// - 手动垂钓专属优势：完美提竿 + 大鱼概率翻倍 + 6 竿必出珍稀软保底 + 独占史诗/传说鱼王
    /// </summary>
    public sealed partial class ForestSurvivalSim
    {
        public const int MaxFishRodLevel = 30;
        public const int ManualRareSoftPityLimit = 6;

        public int FishRodLevel { get; set; } = 1;
        public int FishCodexClaimedMilestones { get; set; }
        public int FishManualPityCounter { get; set; }
        public readonly Dictionary<string, FishCatchRecord> CaughtFishRecords = new Dictionary<string, FishCatchRecord>(32);
        public event Action OnFishingStateChanged;

        public static readonly FishSpeciesDef[] FishCatalog =
        {
            // --- 稀有（8 种 · 蓝色半调卡 · 图鉴积分 +10） ---
            new FishSpeciesDef("fish_r01", "山溪虹鳟", FishRarity.Rare, "fish_r01", 12, 18, 0.8f, 2.8f, "清澈急流中的粉纹虹鳟，烤制香气四溢。"),
            new FishSpeciesDef("fish_r02", "金线鲤鱼", FishRarity.Rare, "fish_r02", 14, 22, 1.2f, 4.2f, "鳞片泛着暖金光泽的丰腴河鲤，营地最受欢迎。"),
            new FishSpeciesDef("fish_r03", "溪涧虎鱼", FishRarity.Rare, "fish_r03", 16, 26, 1.5f, 5.0f, "身披虎斑纵纹的凶猛溪鱼，咬钩力道极猛！"),
            new FishSpeciesDef("fish_r04", "翡翠草鱼", FishRarity.Rare, "fish_r04", 13, 20, 1.6f, 5.8f, "潜伏在岸边芦苇丛中的翠绿大草鱼，肉质紧实。"),
            new FishSpeciesDef("fish_r05", "花斑河豚", FishRarity.Rare, "fish_r05", 15, 28, 0.5f, 1.9f, "受惊就鼓成圆球的豹纹小河豚，可爱又带刺。"),
            new FishSpeciesDef("fish_r06", "蓝鳍鲈鱼", FishRarity.Rare, "fish_r06", 16, 24, 1.0f, 3.6f, "背鳍如天蓝绸缎的溪涧猎手，极爱追逐亮饵。"),
            new FishSpeciesDef("fish_r07", "红尾溪鲶", FishRarity.Rare, "fish_r07", 18, 28, 2.2f, 7.5f, "沉在石缝深潭底的火红尾巨鲶，长须灵敏。"),
            new FishSpeciesDef("fish_r08", "银针梭鱼", FishRarity.Rare, "fish_r08", 17, 26, 1.1f, 4.4f, "形如利箭的银白快攻手，常在水面划出飞沫。"),

            // --- 史诗（7 种 · 紫色半调卡 · 图鉴积分 +20） ---
            new FishSpeciesDef("fish_e01", "幽蓝电鳗", FishRarity.Epic, "fish_e01", 28, 48, 3.0f, 11.5f, "脊背跳跃着微弱冰蓝电弧的末日异变溪鳗！"),
            new FishSpeciesDef("fish_e02", "斑纹溪鳐", FishRarity.Epic, "fish_e02", 30, 52, 4.2f, 14.0f, "平贴河床滑行的豹斑淡水鳐，极难察觉踪迹。"),
            new FishSpeciesDef("fish_e03", "赤焰斗鱼", FishRarity.Epic, "fish_e03", 26, 55, 0.4f, 1.6f, "尾鳍如熊熊火幕舒展的艳红珍品，营地士气最爱。"),
            new FishSpeciesDef("fish_e04", "铁甲鳄雀鳝", FishRarity.Epic, "fish_e04", 34, 58, 6.5f, 22.0f, "身披菱形硬鳞的远古长吻猛兽，咬断过无数钓线！"),
            new FishSpeciesDef("fish_e05", "紫晶狮头鱼", FishRarity.Epic, "fish_e05", 29, 50, 1.8f, 6.2f, "顶着滑稽肉冠的紫罗兰胖头鱼，颇具几分憨态。"),
            new FishSpeciesDef("fish_e06", "幽灵透明鱼", FishRarity.Epic, "fish_e06", 32, 62, 0.6f, 2.1f, "通体如山泉水晶般澄澈，能清晰看见内部鱼骨。"),
            new FishSpeciesDef("fish_e07", "巨颚食人鲳", FishRarity.Epic, "fish_e07", 35, 60, 1.4f, 4.8f, "下颚森寒獠牙的红腹凶鱼，需快速拉线抢先制伏。"),

            // --- 传说（5 种 · 耀金半调卡 · 图鉴积分 +30） ---
            new FishSpeciesDef("fish_l01", "金鳞锦鲤王", FishRarity.Legendary, "fish_l01", 56, 110, 5.5f, 18.5f, "传说能给末日营地带来整季丰收的祥瑞金鲤王！"),
            new FishSpeciesDef("fish_l02", "远古中华鲟", FishRarity.Legendary, "fish_l02", 64, 125, 14.0f, 46.0f, "沿上游洪流迁徙而来的活化石巨鲟，披满金铜骨板。"),
            new FishSpeciesDef("fish_l03", "深潭巨骨舌", FishRarity.Legendary, "fish_l03", 72, 140, 22.0f, 68.0f, "潜藏在深潭底的红尾巨兽，跃出水面宛如小舟！"),
            new FishSpeciesDef("fish_l04", "霓虹变异龙鱼", FishRarity.Legendary, "fish_l04", 68, 150, 4.8f, 15.2f, "翡翠金鳞闪耀金属光泽的稀世龙鱼，行商愿出天价。"),
            new FishSpeciesDef("fish_l05", "黄金白鲟王", FishRarity.Legendary, "fish_l05", 80, 180, 28.0f, 88.0f, "长着标志性巨型桨状长吻的溪流终极霸主！"),
        };

        public static readonly FishMilestoneDef[] FishMilestones =
        {
            new FishMilestoneDef(20,  180,  20, SurvRes.SpeedHourglass, 2, "初阶渔获补给箱"),
            new FishMilestoneDef(50,  320,  35, SurvRes.RecruitTicket,  2, "溪流珍稀补给箱"),
            new FishMilestoneDef(90,  500,  50, SurvRes.HeroMedal,      3, "老钓客荣誉补给箱"),
            new FishMilestoneDef(140, 750,  70, SurvRes.SkillBook,      4, "深潭异变补给箱"),
            new FishMilestoneDef(200, 1100, 95, SurvRes.ShardUnivEpic,  5, "珍稀图鉴大师箱"),
            new FishMilestoneDef(270, 1600, 130, SurvRes.RecruitTicket, 4, "传奇渔王密藏箱"),
            new FishMilestoneDef(370, 2500, 200, SurvRes.ShardUnivLeg,  6, "全图鉴山海至尊箱"),
        };

        public static FishSpeciesDef FindFishSpecies(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < FishCatalog.Length; i++)
                if (FishCatalog[i].id == id) return FishCatalog[i];
            return null;
        }

        public static string GetFishRarityLabel(FishRarity r)
        {
            switch (r)
            {
                case FishRarity.Legendary: return "传说";
                case FishRarity.Epic: return "史诗";
                case FishRarity.Rare: return "稀有";
                default: return "普通";
            }
        }

        // ---------------- 鱼竿强化数值公式（Lv.1..30） ----------------
        public static string GetFishRodTierTitle(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFishRodLevel);
            if (lv <= 5) return "山林竹木竿";
            if (lv <= 10) return "韧性碳素竿";
            if (lv <= 15) return "精钢海钓竿";
            if (lv <= 20) return "废土液压竿";
            if (lv <= 25) return "雷霆电磁竿";
            return "传奇深潭王竿";
        }

        public static int GetRodCritChancePct(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFishRodLevel);
            return 4 + (lv - 1) * 2; // Lv.1: 4% -> Lv.30: 62%
        }

        public static int GetRodCritMultiplierPct(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFishRodLevel);
            return 250 + (lv - 1) * 15; // Lv.1: 250% -> Lv.30: 685%
        }

        public static float GetRodBigFishChancePct(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxFishRodLevel);
            return 8f + (lv - 1) * 1.5f; // Lv.1: 8.0% -> Lv.30: 51.5%
        }

        public static int GetRodUpgradeCoinCost(int curLv)
        {
            curLv = Mathf.Clamp(curLv, 1, MaxFishRodLevel);
            int step = curLv - 1;
            return 50 + step * 35 + step * step * 12;
        }

        public bool CanUpgradeFishRod()
        {
            return FishRodLevel < MaxFishRodLevel && Coins >= GetRodUpgradeCoinCost(FishRodLevel);
        }

        public bool TryUpgradeFishRod(out string msg)
        {
            if (FishRodLevel >= MaxFishRodLevel)
            {
                msg = "鱼竿已升至满级【传奇深潭王竿】！";
                return false;
            }
            int cost = GetRodUpgradeCoinCost(FishRodLevel);
            if (Coins < cost)
            {
                msg = $"铜币不足，强化需 {cost} 铜币";
                return false;
            }
            Coins -= cost;
            string oldTier = GetFishRodTierTitle(FishRodLevel);
            FishRodLevel++;
            FishRodUpgradesTotal++;
            DailyUpgradesDone++;
            string newTier = GetFishRodTierTitle(FishRodLevel);
            msg = oldTier != newTier
                ? $"鱼竿进阶至 Lv.{FishRodLevel}【{newTier}】！"
                : $"鱼竿强化成功！Lv.{FishRodLevel}";
            EvaluateQuestProgress();
            OnFishingStateChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return true;
        }

        public bool TryConsumeFishBaitForCast(out string msg)
        {
            EnsureDailyReset();
            if (FishBait < 1)
            {
                int remMin = Mathf.CeilToInt((FishBaitRegenIntervalSec - FishBaitRegenSec) / 60f);
                msg = $"万能鱼饵不足 (0/{MaxFishBait}，{remMin}分后恢复1枚，或用鲜蔬制饵/看视频补+10)！";
                return false;
            }
            FishBait--;
            msg = null;
            OnFishingStateChanged?.Invoke();
            return true;
        }

        public bool TryRefundBaitOnEscape()
        {
            if (UnityEngine.Random.value < 0.50f && FishBait < MaxFishBait)
            {
                FishBait++;
                OnFishingStateChanged?.Invoke();
                return true;
            }
            return false;
        }

        // ---------------- 钓鱼图鉴积分与里程碑补给箱 ----------------
        public int GetDiscoveredFishCount()
        {
            int c = 0;
            for (int i = 0; i < FishCatalog.Length; i++)
                if (CaughtFishRecords.TryGetValue(FishCatalog[i].id, out var rec) && rec != null && rec.count > 0)
                    c++;
            return c;
        }

        public int GetFishCodexPoints()
        {
            int pts = 0;
            for (int i = 0; i < FishCatalog.Length; i++)
                if (CaughtFishRecords.TryGetValue(FishCatalog[i].id, out var rec) && rec != null && rec.count > 0)
                    pts += FishCatalog[i].codexPoints;
            return pts;
        }

        public static int GetMaxFishCodexPoints()
        {
            int pts = 0;
            for (int i = 0; i < FishCatalog.Length; i++)
                pts += FishCatalog[i].codexPoints;
            return pts;
        }

        public bool HasNextFishMilestone() => FishCodexClaimedMilestones < FishMilestones.Length;

        public FishMilestoneDef GetCurrentOrFinalFishMilestone()
        {
            int idx = Mathf.Clamp(FishCodexClaimedMilestones, 0, FishMilestones.Length - 1);
            return FishMilestones[idx];
        }

        public bool CanClaimFishCodexMilestone()
        {
            if (!HasNextFishMilestone()) return false;
            return GetFishCodexPoints() >= FishMilestones[FishCodexClaimedMilestones].targetPoints;
        }

        public bool TryClaimNextFishCodexMilestone(out string rewardSummary)
        {
            if (!CanClaimFishCodexMilestone())
            {
                rewardSummary = "图鉴积分未达领取条件";
                return false;
            }
            FishMilestoneDef m = FishMilestones[FishCodexClaimedMilestones];
            FishCodexClaimedMilestones++;

            Coins += m.rewardCoins;
            Add(SurvRes.Fish, m.rewardFish, notifyToast: false);
            Add(m.bonusItem, m.bonusItemCount, notifyToast: false);
            AddXp(40 + FishCodexClaimedMilestones * 15, new Vector2(12.4f, 4.3f));

            rewardSummary = $"{m.crateTitle}：铜币+{m.rewardCoins} · 鲜鱼+{m.rewardFish} · {ResName(m.bonusItem)}×{m.bonusItemCount}";
            OnFishingStateChanged?.Invoke();
            return true;
        }

        // ---------------- 垂钓核心随机池（手动高收益 + 6 竿软保底） ----------------
        public FishHookPreview RollIncomingFishHook(bool isManual)
        {
            float baseBigChance = GetRodBigFishChancePct(FishRodLevel) / 100f;
            float effChance = isManual
                ? Mathf.Clamp(baseBigChance * 1.85f, 0.14f, 0.85f)
                : Mathf.Clamp(baseBigChance * 0.22f, 0.02f, 0.14f);

            bool hitPity = isManual && FishManualPityCounter >= (ManualRareSoftPityLimit - 1);
            bool isSpecial = hitPity || UnityEngine.Random.value < effChance;

            if (!isSpecial)
            {
                return new FishHookPreview
                {
                    isManual = isManual,
                    isSpecial = false,
                    species = null,
                    struggleSpeed = 1.0f,
                };
            }

            FishRarity rarity;
            if (!isManual)
            {
                // 自动挂机仅能偶遇普通稀有鱼；史诗与传说鱼王为手动垂钓专属！
                rarity = FishRarity.Rare;
            }
            else
            {
                float rodProgress = Mathf.Clamp01((FishRodLevel - 1) / 24f);
                float legChance = Mathf.Lerp(0.08f, 0.22f, rodProgress);
                float epicChance = Mathf.Lerp(0.24f, 0.36f, rodProgress);
                float roll = UnityEngine.Random.value;
                if (roll < legChance) rarity = FishRarity.Legendary;
                else if (roll < legChance + epicChance) rarity = FishRarity.Epic;
                else rarity = FishRarity.Rare;
            }

            FishSpeciesDef picked = PickSpeciesByRarity(rarity);
            float struggle = rarity == FishRarity.Legendary ? 1.65f
                : (rarity == FishRarity.Epic ? 1.42f : 1.22f);

            return new FishHookPreview
            {
                isManual = isManual,
                isSpecial = true,
                species = picked,
                struggleSpeed = struggle,
            };
        }

        FishSpeciesDef PickSpeciesByRarity(FishRarity rarity)
        {
            // 优先倾向未解锁的新鱼种（权重 ×2.4），让点亮图鉴节奏极其爽快
            float totalW = 0f;
            for (int i = 0; i < FishCatalog.Length; i++)
            {
                if (FishCatalog[i].rarity != rarity) continue;
                bool known = CaughtFishRecords.TryGetValue(FishCatalog[i].id, out var r) && r != null && r.count > 0;
                totalW += known ? 1f : 2.4f;
            }
            float pick = UnityEngine.Random.value * totalW;
            FishSpeciesDef last = null;
            for (int i = 0; i < FishCatalog.Length; i++)
            {
                if (FishCatalog[i].rarity != rarity) continue;
                last = FishCatalog[i];
                bool known = CaughtFishRecords.TryGetValue(FishCatalog[i].id, out var r) && r != null && r.count > 0;
                pick -= known ? 1f : 2.4f;
                if (pick <= 0f) return FishCatalog[i];
            }
            return last ?? FishCatalog[0];
        }

        public FishCatchOutcome ResolveFishCatch(FishHookPreview preview, bool perfectHook)
        {
            bool archer = FindHero("linyan")?.assigned == true;
            int rodTierBonus = (FishRodLevel - 1) / 5; // 每 5 级额外 +1 基础鱼产

            // 若手速精准提竿 (PERFECT!) 却原本只是普通鱼，再给一次 22% 逆袭变稀有鱼的惊喜机会！
            if (preview.isManual && perfectHook && !preview.isSpecial && UnityEngine.Random.value < 0.22f)
            {
                preview.isSpecial = true;
                preview.species = PickSpeciesByRarity(UnityEngine.Random.value < 0.25f ? FishRarity.Epic : FishRarity.Rare);
            }

            int critChancePct = GetRodCritChancePct(FishRodLevel) + (perfectHook ? 12 : 0);
            bool isCrit = UnityEngine.Random.value * 100f < critChancePct;
            int critMultPct = GetRodCritMultiplierPct(FishRodLevel);

            var outcome = new FishCatchOutcome
            {
                isManual = preview.isManual,
                isSpecial = preview.isSpecial && preview.species != null,
                species = preview.species,
                isPerfectHook = perfectHook,
                isCritMultiplier = isCrit,
                critMultiplierPct = critMultPct,
            };

            if (outcome.isSpecial)
            {
                FishSpeciesDef sp = outcome.species;
                if (preview.isManual) FishManualPityCounter = 0;

                float w = Mathf.Lerp(sp.minWeightKg, sp.maxWeightKg,
                    Mathf.Pow(UnityEngine.Random.value, perfectHook ? 0.72f : 1.0f));
                outcome.weightKg = Mathf.Round(w * 10f) / 10f;

                if (!CaughtFishRecords.TryGetValue(sp.id, out FishCatchRecord rec) || rec == null)
                {
                    rec = new FishCatchRecord();
                    CaughtFishRecords[sp.id] = rec;
                }
                if (rec.count == 0)
                {
                    outcome.isNewDiscovery = true;
                    outcome.codexPointsDelta = sp.codexPoints;
                }
                if (outcome.weightKg > rec.maxWeightKg)
                {
                    if (rec.count > 0) outcome.isNewWeightRecord = true;
                    rec.maxWeightKg = outcome.weightKg;
                }
                rec.count++;

                int baseYield = sp.baseFishYield + (archer ? 4 : 0) + rodTierBonus * 2;
                outcome.totalFishYield = isCrit
                    ? Mathf.RoundToInt(baseYield * (critMultPct / 100f))
                    : baseYield;
                outcome.bonusCoins = sp.bonusCoins + (outcome.isNewDiscovery ? sp.bonusCoins / 2 : 0);
                outcome.xpGained = sp.rarity == FishRarity.Legendary ? 30 : (sp.rarity == FishRarity.Epic ? 18 : 10);
            }
            else
            {
                if (preview.isManual) FishManualPityCounter++;
                int baseYield = (archer ? 4 : 2) + rodTierBonus;
                outcome.totalFishYield = isCrit
                    ? Mathf.RoundToInt(baseYield * (critMultPct / 100f))
                    : baseYield;
                outcome.bonusCoins = isCrit ? 12 : 4;
                outcome.xpGained = 4;
            }

            Add(SurvRes.Fish, outcome.totalFishYield, notifyToast: !outcome.isSpecial);
            Coins += outcome.bonusCoins;
            FishCaughtTotal++;
            DailyGatherActionsDone++;
            AddXp(outcome.xpGained, new Vector2(12.4f, 4.3f));
            EvaluateQuestProgress();
            OnFishingStateChanged?.Invoke();
            OnRetentionOrGoalsChanged?.Invoke();
            return outcome;
        }
    }
}
