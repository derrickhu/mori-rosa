using System.Collections.Generic;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 沦陷都市「单一数值真源」（Single Source of Truth）：
    /// - 严格采用「三桶聚合（Flat + AddPct + BurstMult）+ 硬上下限封顶 + 溢出转化」模型，彻底消除跨系统数值冲突；
    /// - 仅在开局、选超频芯片、Buff 变更、进出据点或连斩档位变化时调用 Rebuild()，60FPS 战斗零 GC；
    /// - 所有战斗执行（主炮、侧武、冲撞、受伤减免、搜刮读条、移速与 CD）及 UI 属性详情卡一律只读取本表！
    /// </summary>
    public sealed class CityCombatStatSheet
    {
        // 硬护栏常量（防止连乘失控、无限减伤与 WebGL 射速卡顿）
        public const float MaxTotalDamageReduce = 0.75f;  // 总承伤最低 25%（乘算永不浪费也永不锁死无敌）
        public const float MaxFireRateMul = 3.00f;        // 最高射速倍率 3.0x；溢出部分 1:1 自动转单发增伤！
        public const float MaxCritChance = 0.65f;         // 最高暴击率 65%；溢出部分 1:1.5 自动转暴伤！
        public const float MaxScavengeSpeedMul = 2.20f;   // 搜刮提速封顶 2.2x，保证警报尸潮正面交战节奏！
        public const float MaxBaseMoveSpeed = 8.20f;      // 常规极速上限（防穿墙难控）
        public const float MaxBoostMoveSpeed = 11.50f;    // 氮气/超载极速上限
        public const float MinNitroCooldown = 3.80f;
        public const float MinLeaderSkillCooldown = 6.00f;

        // --- 最终实算面板（只读供战场与 UI 消费） ---
        public float MaxHp { get; private set; }
        public int MaxCargo { get; private set; }
        public float MagnetRadius { get; private set; }

        public float MoveSpeed { get; private set; }
        public float NitroCooldownMax { get; private set; }
        public float LeaderSkillCooldownMax { get; private set; }
        public float LeaderSkillPowerScale { get; private set; }

        public float RamDamage { get; private set; }
        public float TurretDamageMul { get; private set; }
        public float TurretFireRateMul { get; private set; }
        public float OverflowFireRateToDmgBonus { get; private set; } // 超过 3.0x 攻速自动转化成的额外增伤
        public int TurretBonusProjectiles { get; private set; }

        public float SideWeaponDamageMul { get; private set; }
        public float SideWeaponRadiusMul { get; private set; }
        public float CoDriverFireRateMul { get; private set; }
        public float CoDriverPassiveMul { get; private set; }

        public float CritChance { get; private set; }
        public float CritDamageMul { get; private set; }

        // 乘算减伤明细：FinalTakenMul = Clamp((1-ChassisDR)*(1-OverclockDR)*(1-ZoneDR), 0.25, 1.0)
        public float ChassisDamageReduce { get; private set; }
        public float OverclockDamageReduce { get; private set; }
        public float IronGuardZoneReduce { get; private set; }
        public float DamageTakenMulInOpen { get; private set; }
        public float DamageTakenMulInZone { get; private set; }
        public float EffectiveTotalReducePct { get; private set; }

        public float ScavengeSpeedMul { get; private set; }
        public float VaultDoubleChance { get; private set; }
        public float BeaconPowerMul { get; private set; }
        public float BeaconDurationMul { get; private set; }
        public float BeaconHealPct { get; private set; }

        public int HazardResistPct { get; private set; }
        public int BreakableBarricadeTier { get; private set; }
        public bool OilSlipImmune { get; private set; }
        public bool IsInvulnerableNow { get; private set; }
        public float EstimatedTurretDps { get; private set; }

        /// <summary>重算完整战斗面板。仅在事件变更时调用，60FPS 零分配。</summary>
        public void Rebuild(
            ForestSurvivalSim sim,
            CityRunModifierContext mods,
            CityBuffTracker buffs,
            int killStreakScavengePct,
            bool inActivePoi,
            bool inOilSlick,
            int zoneIndex = -1,
            int clearedPoiCount = 0,
            int gateBonusStreams = 0,
            float gateFireRateAddPct = 0f,
            float gateDamageAddPct = 0f)
        {
            if (sim == null) return;
            mods = mods ?? new CityRunModifierContext();
            bool z2ShopChain = (zoneIndex == 1);
            bool z5AmmoDepot = (zoneIndex == 4);

            // 1. 副驾阵营觉醒倍率（实装 Lv.1 1.35x / Lv.2 1.70x / Lv.3 2.00x，彻底兑现芯片承诺！）
            int coAwakenLv = mods.GetPerkLevel(CityOverclockPerkId.CoDriverAwaken);
            CoDriverPassiveMul = coAwakenLv <= 0 ? 1.0f : (coAwakenLv == 1 ? 1.35f : (coAwakenLv == 2 ? 1.70f : 2.00f));
            CoDriverFireRateMul = Mathf.Min(2.8f, mods.coDriverRateMul * (z5AmmoDepot ? 1.18f : 1f));

            HeroSpec co = sim.GetActiveCoDriverHero();
            float rawZoneDr = ForestSurvivalSim.GetCoDriverZoneDamageReduce(co) * CoDriverPassiveMul;
            IronGuardZoneReduce = Mathf.Clamp(rawZoneDr, 0f, 0.62f);

            ForestSurvivalSim.GetCoDriverScavengeBonuses(co, out float rawCoScav, out float rawCoVault);
            float coScavSpd = Mathf.Clamp(rawCoScav * CoDriverPassiveMul, 0f, 0.85f);
            float coVaultCrit = Mathf.Clamp(rawCoVault * CoDriverPassiveMul, 0f, 0.65f);

            ForestSurvivalSim.GetCoDriverTechBonuses(co, out float rawCoOrb, out float rawCoHaste);
            float coOrbPwr = Mathf.Clamp(rawCoOrb * CoDriverPassiveMul, 0f, 0.90f);
            float coHaste = Mathf.Clamp(rawCoHaste * CoDriverPassiveMul, 0f, 0.65f);

            // 2. 耐久与货斗载重（含 Z2【商铺连搜】每搜空1据点货斗上限 +15%）
            MaxHp = Mathf.Max(200f, sim.TruckMaxHp * mods.maxHpMul);
            float z2CargoMul = z2ShopChain ? (1f + Mathf.Max(0, clearedPoiCount) * 0.15f) : 1f;
            MaxCargo = Mathf.Max(40, Mathf.RoundToInt(sim.TruckMaxCargo * mods.cargoCapMul * z2CargoMul));
            MagnetRadius = Mathf.Clamp(sim.TruckMagnetRadius + mods.magnetRadiusBonus, 1.4f, 5.2f);

            // 3. 乘算独立减伤（封顶 75% 总减伤，杜绝旧版相加 >100% 导致芯片失效！）
            ChassisDamageReduce = Mathf.Clamp(sim.TruckCollisionReduceRatio, 0f, 0.58f);
            OverclockDamageReduce = Mathf.Clamp(mods.bonusCollisionDr, 0f, 0.42f);
            float openTaken = (1f - ChassisDamageReduce) * (1f - OverclockDamageReduce);
            DamageTakenMulInOpen = Mathf.Clamp(openTaken, 1f - MaxTotalDamageReduce, 1f);
            float zoneTaken = openTaken * (1f - IronGuardZoneReduce);
            DamageTakenMulInZone = Mathf.Clamp(zoneTaken, 1f - MaxTotalDamageReduce, 1f);
            EffectiveTotalReducePct = (1f - (inActivePoi ? DamageTakenMulInZone : DamageTakenMulInOpen)) * 100f;

            // 4. 攻速三桶聚合（同源进 AddPct 桶，封顶 3.0x，溢出 1:1 自动转增伤！）
            bool nitroOn = buffs != null && buffs.IsActive(CityBuffId.NitroBoost);
            bool goldOn = buffs != null && buffs.IsActive(CityBuffId.GoldDozer);
            bool salvoOn = buffs != null && buffs.IsActive(CityBuffId.SalvoOverdrive);
            bool shieldOn = buffs != null && buffs.IsActive(CityBuffId.NanoShield);
            IsInvulnerableNow = nitroOn || goldOn || shieldOn;

            float gearHasteAdd = sim.LeaderGearTiers[(int)LeaderGearSlot.MechGloves] * 0.08f;
            float overclockHasteAdd = Mathf.Max(0f, mods.turretFireRateMul - 1f);
            float z5HasteAdd = z5AmmoDepot ? 0.18f : 0f;
            float rawFireRate = (1f + gearHasteAdd + coHaste + overclockHasteAdd + z5HasteAdd + Mathf.Max(0f, gateFireRateAddPct)) * (salvoOn ? 1.65f : 1f);
            if (rawFireRate > MaxFireRateMul)
            {
                OverflowFireRateToDmgBonus = rawFireRate - MaxFireRateMul;
                TurretFireRateMul = MaxFireRateMul;
            }
            else
            {
                OverflowFireRateToDmgBonus = 0f;
                TurretFireRateMul = rawFireRate;
            }

            // 5. 伤害与暴击（暴击率封顶 65%，溢出按 1:1.5 转暴伤！）
            float rawCrit = sim.LeaderCritChance;
            if (rawCrit > MaxCritChance)
            {
                CritChance = MaxCritChance;
                CritDamageMul = 1.75f + (rawCrit - MaxCritChance) * 1.5f;
            }
            else
            {
                CritChance = rawCrit;
                CritDamageMul = 1.75f;
            }

            float baseDmgAdd = Mathf.Max(0f, sim.MountedWeaponDamageMultiplier - 1f);
            float overclockDmgAdd = Mathf.Max(0f, mods.turretDamageMul - 1f);
            TurretDamageMul = 1f + baseDmgAdd + overclockDmgAdd + Mathf.Max(0f, gateDamageAddPct) + OverflowFireRateToDmgBonus;
            TurretBonusProjectiles = Mathf.Min(4, mods.bonusTurretProjectiles + Mathf.Max(0, gateBonusStreams));

            SideWeaponDamageMul = (1f + baseDmgAdd + Mathf.Max(0f, mods.sideWeaponDamageMul - 1f));
            SideWeaponRadiusMul = Mathf.Clamp(mods.sideWeaponRadiusMul, 1f, 1.85f);

            float ramBurst = goldOn ? 2.50f : (nitroOn ? 2.15f : 1.0f);
            RamDamage = sim.TruckRamBaseDamage * mods.ramDamageMul * ramBurst;

            // 6. 搜刮速度（封顶 2.2x，含 Z2【商铺连搜】每搜空1据点 +12%）与尾箱暴击（封顶 85%）
            int cmLv = Mathf.Clamp(sim.TruckChassisLvs[(int)TruckChassisSlot.CargoMagnet], 1, 5);
            float z2ScavAdd = z2ShopChain ? (Mathf.Max(0, clearedPoiCount) * 0.12f) : 0f;
            float rawScav = 1f
                + (cmLv - 1) * 0.12f
                + sim.LeaderTalentLvs[2] * 0.07f
                + coScavSpd
                + Mathf.Max(0f, mods.scavengeSpeedMul - 1f)
                + killStreakScavengePct * 0.01f
                + z2ScavAdd;
            ScavengeSpeedMul = Mathf.Clamp(rawScav, 1f, MaxScavengeSpeedMul);

            float rawVault = sim.LeaderGearTiers[(int)LeaderGearSlot.RadarScanner] * 0.11f
                + sim.LeaderTalentLvs[2] * 0.04f
                + coVaultCrit
                + mods.vaultCritBonus;
            VaultDoubleChance = Mathf.Clamp(rawVault, 0f, 0.85f);

            // 7. 3D 能量信标（含连吃 OVERDRIVE 加成）
            int orbCombo = buffs != null ? Mathf.Max(0, buffs.Stacks(CityBuffId.OrbOverdrive) - 1) : 0;
            float orbAdd = sim.LeaderTalentLvs[1] * 0.10f + coOrbPwr + Mathf.Max(0f, mods.orbDamageMul - 1f) + orbCombo * 0.20f;
            BeaconPowerMul = 1f + orbAdd;
            float orbDurAdd = sim.LeaderGearTiers[(int)LeaderGearSlot.MechGloves] * 0.09f
                + sim.LeaderTalentLvs[1] * 0.06f
                + coOrbPwr * 0.45f
                + Mathf.Max(0f, mods.orbDurationMul - 1f);
            BeaconDurationMul = Mathf.Clamp(1f + orbDurAdd, 1f, 2.4f);
            BeaconHealPct = Mathf.Clamp(0.02f + sim.LeaderTalentLvs[1] * 0.006f + mods.orbBonusHealPct, 0.02f, 0.22f);

            // 8. 移速与主动技能冷却（硬底线保护）
            bool boostActive = nitroOn || goldOn;
            float baseSpd = Mathf.Min(MaxBaseMoveSpeed, sim.TruckMaxMoveSpeed * 0.92f);
            float spdMul = boostActive ? 1.55f : (salvoOn ? 1.25f : 1.0f);
            if (inOilSlick && !sim.TruckOilSlipImmune && !boostActive) spdMul *= 0.62f;
            MoveSpeed = Mathf.Min(boostActive ? MaxBoostMoveSpeed : MaxBaseMoveSpeed, baseSpd * spdMul);

            float z5CdMul = z5AmmoDepot ? 0.85f : 1f;
            NitroCooldownMax = Mathf.Max(MinNitroCooldown, sim.TruckNitroCooldownMax * mods.nitroCdMul * z5CdMul);
            LeaderSkillCooldownMax = Mathf.Max(MinLeaderSkillCooldown, sim.LeaderActiveSkillCooldownMax * z5CdMul);
            LeaderSkillPowerScale = sim.LeaderActiveSkillPowerScale;

            HazardResistPct = sim.LeaderHazardResistPct;
            BreakableBarricadeTier = sim.TruckBreakableBarricadeTier;
            OilSlipImmune = sim.TruckOilSlipImmune;

            // 估算当前主炮实算秒伤（供战前/局内属性详情卡直观展示！）
            int tLv = Mathf.Max(1, sim.TruckTurretLvs[(int)sim.EquippedTurret]);
            float perShot, baseCd;
            int shots = 1;
            switch (sim.EquippedTurret)
            {
                case TruckTurretType.TwinMg:
                    perShot = (24f + tLv * 9f) * TurretDamageMul;
                    baseCd = mods.superGatlingEvolved ? 0.15f : 0.21f;
                    shots = 1 + TurretBonusProjectiles;
                    break;
                case TruckTurretType.RotaryGrenade:
                    perShot = (60f + tLv * 22f) * TurretDamageMul;
                    baseCd = mods.superGatlingEvolved ? 0.52f : 0.68f;
                    break;
                default:
                    perShot = (38f + tLv * 15f) * TurretDamageMul * 2.2f;
                    baseCd = 0.52f;
                    break;
            }
            float realInterval = Mathf.Max(0.095f, baseCd / Mathf.Max(0.1f, TurretFireRateMul));
            float expectedCritMul = 1f + CritChance * (CritDamageMul - 1f);
            EstimatedTurretDps = (perShot * shots * expectedCritMul) / realInterval;
        }

        public float ComputeTurretFireInterval(TruckTurretType turret, bool superGatlingEvolved)
        {
            float baseCd = turret == TruckTurretType.TwinMg ? (superGatlingEvolved ? 0.15f : 0.21f)
                         : (turret == TruckTurretType.RotaryGrenade ? (superGatlingEvolved ? 0.52f : 0.68f) : 0.52f);
            return Mathf.Max(0.095f, baseCd / Mathf.Max(0.1f, TurretFireRateMul));
        }
    }
}
