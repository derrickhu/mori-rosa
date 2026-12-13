using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEditor;
using UnityEngine;

namespace Mori.ForestSlice.EditorTools
{
    /// <summary>
    /// 《末日囤货狂》工作室标准 GM 体系自动化验收门禁：
    /// 1. 双轨门控 fail-closed + 经分远程 GM 授权与广告模拟严格隔离；
    /// 2. 未授权状态下每条 GM 入口与指令零状态变更（四层真机封锁第 2 层）；
    /// 3. ResetToFreshDefaults 全量字段归零验证（含 v1.0.23+ 燃油/鱼饵/广告计数/7日目标/徽章精炼/5大尸城）；
    /// 4. 统一包 LocalDualSlotStore 主备轮转、坏档回退与 RemoveBoth 双槽清空；
    /// 5. 统一包 FiveTapTrigger 3 秒 5 连点状态机 + AppVersionInfo 动态版本号；
    /// 6. 统一包 GameManageClient.ExecuteStandardWipeAsync 权限校验（拒无权 / 拒缺 wipe / 正常闭环序）；
    /// 7. 源码红线扫描：零未鉴权 7 连点后门、零 Debug.isDebugBuild 充当 GM 门控。
    /// </summary>
    public static class MoriGmStandardAudit
    {
        sealed class MemoryPublishStorage : IPublishStorage
        {
            readonly Dictionary<string, string> _kv = new Dictionary<string, string>();
            public string GetString(string key) => _kv.TryGetValue(key, out var v) ? v : "";
            public void SetString(string key, string value) => _kv[key] = value ?? "";
            public void Remove(string key) => _kv.Remove(key);
            public bool Has(string key) => _kv.ContainsKey(key);
        }

        [MenuItem("Mori/Audit/Run Studio GM Standard Audit")]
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
                finally
                {
                    MoriPublishBridge.ResetForTest();
                    MoriPublishBridge.EnsureInitialized();
                }
            }

            RunCase("01_DualTrackGate_FailClosed_And_AdIsolation", Audit_DualTrackGateAndAdIsolation);
            RunCase("02_GmConsole_Guards_ZeroMutationWhenUnauthorized", Audit_GmConsoleUnauthorizedGuards);
            RunCase("03_ResetToFreshDefaults_ZeroLeakageAllV23Fields", Audit_ResetToFreshDefaultsZeroLeakage);
            RunCase("04_LocalDualSlotStore_RotationFallbackAndRemoveBoth", Audit_LocalDualSlotStore);
            RunCase("05_FiveTapTrigger_And_DynamicAppVersion", Audit_FiveTapAndDynamicVersion);
            RunCase("06_ExecuteStandardWipeAsync_PermissionsAndOrder", Audit_StandardWipeLifecycle);
            RunCase("07_SourceCompliance_NoBackdoor_NoDebugBuildGate", Audit_SourceCompliance);

            string summary = $"=== Mori Studio GM Standard Audit: {passed}/{passed + failed} PASSED ===\n" + sb;
            if (failed > 0) Debug.LogError(summary);
            else Debug.Log(summary);
            return summary;
        }

        static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        static void Audit_DualTrackGateAndAdIsolation()
        {
            MoriPublishBridge.ResetForTest();
            MoriPublishBridge.DevEnvOverrideForTest = () => false;
            MoriPublishBridge.EnsureInitialized();

            // 1) 真机非白名单：严格 fail-closed
            Assert(!MoriPublishBridge.IsDevEnv, "IsDevEnv must be false on real device");
            Assert(!MoriPublishBridge.IsGmAllowed, "IsGmAllowed must be fail-closed false on real device");
            Assert(!MoriPublishBridge.HasGmPermission("wipe"), "wipe permission must be false without auth");

            // 2) 经分后台远程授 tester 角色（无 wipe 权限）：仅开放 GM，广告仍不走 DevEnv 模拟
            PublishSdk.Manage.ApplyRemote(true, "game", "tester", "测试员A", new[] { "read", "grant" }, "openid");
            Assert(MoriPublishBridge.IsGmAllowed, "Remote GM whitelist must enable IsGmAllowed");
            Assert(MoriPublishBridge.RemoteGmEnabled, "RemoteGmEnabled must be true");
            Assert(!MoriPublishBridge.IsDevEnv, "Remote GM MUST NOT flip IsDevEnv (ads stay real)");
            Assert(MoriPublishBridge.HasGmPermission("grant"), "grant permission should pass");
            Assert(!MoriPublishBridge.HasGmPermission("wipe"), "tester without wipe must NOT pass wipe check");

            // 3) 经分后台授全局超级 GM（*）：包含 wipe 权限
            PublishSdk.Manage.ApplyRemote(true, "global", "super_gm", "负责人", new[] { "*" }, "unionid");
            Assert(MoriPublishBridge.HasGmPermission("wipe"), "super_gm(*) must pass wipe check");
            Assert(MoriPublishBridge.GmSourceSummary.Contains("经分远程授权"), "GmSourceSummary should indicate remote auth");

            // 4) 撤销远程授权后立即恢复 fail-closed
            PublishSdk.Manage.ClearRemote();
            Assert(!MoriPublishBridge.IsGmAllowed, "ClearRemote must immediately disable IsGmAllowed");
        }

        static void Audit_GmConsoleUnauthorizedGuards()
        {
            MoriPublishBridge.ResetForTest();
            MoriPublishBridge.DevEnvOverrideForTest = () => false;
            MoriPublishBridge.EnsureInitialized();

            var sim = new ForestSurvivalSim();
            var go = new GameObject("TestGmConsoleGuard");
            try
            {
                var gm = go.AddComponent<ForestGmConsole>();
                gm.Init(sim, null, null, null, null);

                int lv0 = sim.CampLevel;
                int xp0 = sim.CampXp;
                int wood0 = sim.Get(SurvRes.Wood);
                int stage0 = sim.CurrentBattleStage;
                int quest0 = sim.QuestIndex;

                gm.OpenPanel();
                Assert(!ForestGmConsole.IsGmPanelOpen, "OpenPanel must be blocked when unauthorized");

                gm.AddPlayerXp(500);
                gm.JumpToPlayerLevel(15);
                gm.GrantMaterial(SurvRes.Wood, 100);
                gm.SetBattleStage(20);
                gm.CompleteCurrentQuest();
                gm.UnlockTruckAndAllCity();
                gm.RequestConfirmStandardWipe();

                Assert(!gm.IsWipeConfirmOpen, "Wipe confirm modal must not open when unauthorized");
                Assert(sim.CampLevel == lv0 && sim.CampXp == xp0, "XP/Level mutated while unauthorized!");
                Assert(sim.Get(SurvRes.Wood) == wood0, "Wood mutated while unauthorized!");
                Assert(sim.CurrentBattleStage == stage0, "Stage mutated while unauthorized!");
                Assert(sim.QuestIndex == quest0, "Quest mutated while unauthorized!");

                Task<GmWipeResult> wipeTask = gm.ExecuteStandardWipeAsync();
                Assert(wipeTask.IsCompleted && wipeTask.Result != null && wipeTask.Result.PermissionDenied && !wipeTask.Result.Ok,
                    "ExecuteStandardWipeAsync must reject with PermissionDenied when unauthorized");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void Audit_ResetToFreshDefaultsZeroLeakage()
        {
            var sim = new ForestSurvivalSim();
            sim.CampLevel = 18;
            sim.Coins = 99999;
            sim.QuestIndex = 32;
            sim.DieselFuel = 1;
            sim.FishBait = 2;
            sim.LoginDayCount = 7;
            sim.DailyAdsWatched = 9;
            sim.DailyAdUsedByPlacement[0] = 2;
            sim.DailyTaskClaimedMask = 0x1FF;
            sim.DailyChestClaimedMask = 0x1F;
            sim.DailyAdMilestoneMask = 0xF;
            sim.SevenDayClaimedMask = 0x7F;
            sim.SecondBuilderSec = 3600f;
            sim.WorkshopOverclockSec = 900f;
            sim.DefeatBreakthroughBuffSec = 600f;
            sim.BadgeEnhanceLvs[0] = 8;
            sim.CityZoneThreatCleared[4] = 3;
            sim.MaxClearedCityZone = 4;
            sim.SelectedCityThreatTier = 2;
            sim.TruckChassisLvs[0] = 5;
            sim.LeaderGearTiers[0] = 4;
            sim.HeroMedalBreakthroughsTotal = 9;
            sim.HasPendingOfflineModal = true;

            sim.ResetToFreshDefaults();

            Assert(sim.CampLevel == 1, $"CampLevel not reset: {sim.CampLevel}");
            Assert(sim.Coins == 120, $"Coins not reset: {sim.Coins}");
            Assert(sim.QuestIndex == 0, $"QuestIndex not reset: {sim.QuestIndex}");
            Assert(sim.DieselFuel == ForestSurvivalSim.MaxDieselFuel, $"DieselFuel not reset: {sim.DieselFuel}");
            Assert(sim.FishBait == 15, $"FishBait not reset: {sim.FishBait}");
            Assert(sim.LoginDayCount == 1, $"LoginDayCount not reset: {sim.LoginDayCount}");
            Assert(sim.DailyAdsWatched == 0 && sim.DailyAdUsedByPlacement[0] == 0, "Daily ads not reset");
            Assert(sim.DailyTaskClaimedMask == 0 && sim.DailyChestClaimedMask == 0 && sim.DailyAdMilestoneMask == 0, "Daily masks not reset");
            Assert(sim.SevenDayClaimedMask == 0, "SevenDayClaimedMask not reset");
            Assert(sim.SecondBuilderSec == 0f && sim.WorkshopOverclockSec == 0f && sim.DefeatBreakthroughBuffSec == 0f, "Timed buffs not reset");
            Assert(sim.BadgeEnhanceLvs[0] == 0, "BadgeEnhanceLvs not reset");
            Assert(sim.CityZoneThreatCleared[4] == 0 && sim.MaxClearedCityZone == -1 && sim.SelectedCityThreatTier == 0, "City progression not reset");
            Assert(sim.TruckChassisLvs[0] == 1 && sim.LeaderGearTiers[0] == 0, "Truck/Leader gear not reset");
            Assert(sim.HeroMedalBreakthroughsTotal == 0 && !sim.HasPendingOfflineModal, "Totals/Offline modal not reset");
        }

        static void Audit_LocalDualSlotStore()
        {
            var store = new MemoryPublishStorage();
            const string kMain = "test_mori_save_v1";
            const string kBak = "test_mori_save_v1_bak";
            string v1 = "{\"schemaVersion\":1,\"campLevel\":2}";
            string v2 = "{\"schemaVersion\":1,\"campLevel\":5}";

            LocalDualSlotStore.WriteWithBackupRotation(store, kMain, kBak, v1);
            LocalDualSlotStore.WriteWithBackupRotation(store, kMain, kBak, v2);
            Assert(store.GetString(kMain) == v2, "Primary slot must hold v2");
            Assert(store.GetString(kBak) == v1, "Backup slot must hold rotated v1");

            // 模拟主槽半写损坏 -> 自动无缝回退备份槽
            store.SetString(kMain, "{corrupted_half_write");
            string recovered = LocalDualSlotStore.ReadWithBackupFallback(store, kMain, kBak);
            Assert(recovered == v1, "Corrupted primary slot must fallback to backup v1");

            // RemoveBoth 彻底双清
            LocalDualSlotStore.RemoveBoth(store, kMain, kBak);
            Assert(!store.Has(kMain) && !store.Has(kBak), "RemoveBoth must clear both slots");
        }

        static void Audit_FiveTapAndDynamicVersion()
        {
            var trig = new FiveTapTrigger(5, 3f);
            Assert(!trig.RecordTap(10.0f), "Tap 1 should not trigger");
            Assert(!trig.RecordTap(10.3f), "Tap 2 should not trigger");
            Assert(!trig.RecordTap(10.6f), "Tap 3 should not trigger");
            Assert(!trig.RecordTap(10.9f), "Tap 4 should not trigger");
            Assert(trig.RecordTap(11.2f), "Tap 5 within 3s must trigger");
            // 超时重置验证
            Assert(!trig.RecordTap(20.0f), "Post-reset tap 1 should not trigger");
            Assert(!trig.RecordTap(25.0f), "Tap after >3s window must reset counter");

            string footer = AppVersionInfo.FormatFooter("末日囤货狂", "ABCD1234");
            Assert(footer.Contains("末日囤货狂") && footer.Contains("v" + AppVersionInfo.RawVersion) && footer.Contains("ABCD1234"),
                $"Unexpected version footer: {footer}");
        }

        static void Audit_StandardWipeLifecycle()
        {
            MoriPublishBridge.ResetForTest();
            MoriPublishBridge.DevEnvOverrideForTest = () => false;
            MoriPublishBridge.EnsureInitialized();

            var store = new MemoryPublishStorage();
            store.SetString("mori_s", "{\"campLevel\":10}");
            store.SetString("mori_s_bak", "{\"campLevel\":9}");
            store.SetString("mori_meta", "{\"wipeEpoch\":0}");

            // 无权拒绝
            var deny1 = PublishSdk.Manage.ExecuteStandardWipeAsync(new GmWipeRequest
            {
                SavePrimaryKey = "mori_s",
                SaveBackupKey = "mori_s_bak",
                Storage = store,
            }).GetAwaiter().GetResult();
            Assert(!deny1.Ok && deny1.PermissionDenied && store.Has("mori_s"), "Unauthorized wipe must fail-closed without deleting local save");

            // 缺少 wipe 权限拒绝
            PublishSdk.Manage.ApplyRemote(true, "game", "tester", "只读", new[] { "read" }, "openid");
            var deny2 = PublishSdk.Manage.ExecuteStandardWipeAsync(new GmWipeRequest
            {
                SavePrimaryKey = "mori_s",
                SaveBackupKey = "mori_s_bak",
                Storage = store,
            }).GetAwaiter().GetResult();
            Assert(!deny2.Ok && deny2.PermissionDenied && store.Has("mori_s"), "Missing wipe perm must fail-closed");

            // 具备 wipe 权限：严格按 清双槽 -> 重置内存 -> 远端删档 -> 重载入场 顺序执行
            PublishSdk.Manage.ApplyRemote(true, "global", "super_gm", "负责人", new[] { "*" }, "unionid");
            var order = new List<string>();
            var okRes = PublishSdk.Manage.ExecuteStandardWipeAsync(new GmWipeRequest
            {
                SavePrimaryKey = "mori_s",
                SaveBackupKey = "mori_s_bak",
                ExtraLocalKeys = new[] { "mori_meta" },
                Storage = store,
                ResetMemoryAndInitFresh = () =>
                {
                    Assert(!store.Has("mori_s") && !store.Has("mori_s_bak") && !store.Has("mori_meta"),
                        "Local dual-slot + meta must be cleared BEFORE ResetMemoryAndInitFresh");
                    order.Add("reset_memory");
                },
                WipeRemoteAsync = () =>
                {
                    order.Add("wipe_remote");
                    return Task.FromResult(new GmRemoteWipeOutcome { Available = true, Success = true });
                },
                ReloadToFreshEntry = () => order.Add("reload_entry"),
            }).GetAwaiter().GetResult();

            Assert(okRes.Ok && okRes.LocalCleared && okRes.RemoteAvailable && okRes.RemoteWiped,
                $"Expected full wipe success, got ok={okRes.Ok} msg={okRes.Message}");
            Assert(order.Count == 3 && order[0] == "reset_memory" && order[1] == "wipe_remote" && order[2] == "reload_entry",
                "Unexpected wipe step order: " + string.Join("->", order));
        }

        static void Audit_SourceCompliance()
        {
            string projRoot = Directory.GetParent(Application.dataPath).FullName;
            string hudSrc = File.ReadAllText(Path.Combine(projRoot, "Assets/Mori/ForestSlice/Scripts/ForestSurvivalHud.cs"));
            Assert(!hudSrc.Contains("HandleAvatarOrStarSevenTapGmEgg"), "Unauthenticated 7-tap GM backdoor must be removed from ForestSurvivalHud.cs");

            string gmSrc = File.ReadAllText(Path.Combine(projRoot, "Assets/Mori/ForestSlice/Scripts/ForestGmConsole.cs"));
            Assert(!gmSrc.Contains("Debug.isDebugBuild"), "ForestGmConsole.cs must NOT use Debug.isDebugBuild for GM gating");

            string settingsSrc = File.ReadAllText(Path.Combine(projRoot, "Assets/Mori/ForestSlice/Scripts/ForestSurvivalHud.AudioSettings.cs"));
            Assert(!settingsSrc.Contains("立即同步") && !settingsSrc.Contains("BtnCloudSync"), "Player settings modal must NOT expose manual cloud sync button");
            Assert(settingsSrc.Contains("FiveTapTrigger") && settingsSrc.Contains("PublishDiagnosticDialog") && settingsSrc.Contains("AppVersionInfo"),
                "Settings modal must wire FiveTapTrigger + PublishDiagnosticDialog + AppVersionInfo");

            string bridgeSrc = File.ReadAllText(Path.Combine(projRoot, "Assets/Mori/Scripts/Platform/MoriPublishBridge.cs"));
            Assert(bridgeSrc.Contains("WxRuntimeDriver.EnsureRegistered()"), "MoriPublishBridge must explicitly register WxRuntimeDriver");
            Assert(!bridgeSrc.Contains("#if WECHAT_WASM_SDK"), "MoriPublishBridge must NOT guard WxRuntimeDriver behind #if WECHAT_WASM_SDK (undefined in Assembly-CSharp)");

            string backendSrc = File.ReadAllText(Path.Combine(projRoot, "Assets/Mori/Scripts/Platform/MoriBackend.cs"));
            Assert(backendSrc.Contains("_unionRefreshedThisRun") && backendSrc.Contains("NormalizePublishPlatform"),
                "MoriBackend must auto-refresh unionId-less WeChat caches and normalize platform=wechat");

            string analyticsSrc = File.ReadAllText(Path.Combine(projRoot, "Assets/Mori/Scripts/Platform/Analytics.cs"));
            Assert(analyticsSrc.Contains("PublishSdk.Analytics"), "Mori.Analytics must delegate to PublishSdk.Analytics");
        }
    }
}
