using System;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》本地双槽（经统一包 LocalDualSlotStore）+ 云同步协调器：
    /// - 本地通过 Gp.PublishSdk.LocalDualSlotStore 实现 mori_save_v1 + mori_save_v1_bak 双槽轮转与坏档自动回退；
    /// - 关键里程碑（建/升建筑完工、升级、解锁英雄、战斗胜利、进城撤离、切后台）立即落盘并推云；
    /// - 常规高频变更通过 0.5s 零分配状态哈希检测 + 1.0s 本地防抖 + 5.0s 云端防抖无感持久化；
    /// - GM 一键清档严格走 PublishSdk.Manage.ExecuteStandardWipeAsync + MoriCloudSync.WipeRemoteAsync（wipeEpoch 墓碑防多端复活）。
    /// </summary>
    public sealed class ForestSaveManager
    {
        ForestMap _map;
        ForestSurvivalSim _sim;
        int _startStage;
        bool _enabled;
        bool _eventsBound;

        int _lastSavedHash;
        int _lastSeenHash;
        float _pollAccum;
        float _localSaveAt = -1f;
        float _lastSaveRealtime;

        static bool _storeBound;

        public bool IsEnabled => _enabled;

        public static bool HasLocal =>
            !string.IsNullOrEmpty(LocalDualSlotStore.ReadWithBackupFallback(
                PlayerPrefsPublishStorage.Default,
                CloudConfig.SaveKey,
                CloudConfig.SaveBackupKey,
                IsValidSaveJson));

        public static string RawLocal =>
            LocalDualSlotStore.ReadWithBackupFallback(
                PlayerPrefsPublishStorage.Default,
                CloudConfig.SaveKey,
                CloudConfig.SaveBackupKey,
                IsValidSaveJson) ?? "";

        public static void EnsureCloudStoreBound()
        {
            if (_storeBound) return;
            _storeBound = true;
            MoriCloudSync.BindLocalStore(
                hasLocal: () => HasLocal,
                readRaw: () => RawLocal,
                writeRaw: WriteRawLocal);
        }

        /// <summary>经统一包 LocalDualSlotStore 原子轮转写入本地主备双槽（不触发 CloudSync.Touch，由调用方按需触发）。</summary>
        public static void WriteRawLocal(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            LocalDualSlotStore.WriteWithBackupRotation(
                PlayerPrefsPublishStorage.Default,
                CloudConfig.SaveKey,
                CloudConfig.SaveBackupKey,
                json,
                IsValidSaveJson);
            PlayerPrefs.Save();
        }

        public static bool TryLoadLocal(out MoriSaveData data)
        {
            data = null;
            string raw = LocalDualSlotStore.ReadWithBackupFallback(
                PlayerPrefsPublishStorage.Default,
                CloudConfig.SaveKey,
                CloudConfig.SaveBackupKey,
                IsValidSaveJson);
            if (string.IsNullOrEmpty(raw)) return false;

            try
            {
                data = JsonUtility.FromJson<MoriSaveData>(raw);
                if (data == null || data.schemaVersion <= 0 || data.campLevel <= 0)
                {
                    data = null;
                    return false;
                }
                MigrateIfNeeded(data);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ForestSaveManager] failed to parse local save: {e.Message}");
                data = null;
                return false;
            }
        }

        static bool IsValidSaveJson(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length < 16 || raw[0] != '{') return false;
            try
            {
                var d = JsonUtility.FromJson<MoriSaveData>(raw);
                return d != null && d.schemaVersion > 0 && d.campLevel > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static void MigrateIfNeeded(MoriSaveData data)
        {
            if (data == null) return;
            if (data.schemaVersion < CloudConfig.SchemaVersion)
                data.schemaVersion = CloudConfig.SchemaVersion;
        }

        public void Attach(ForestMap map, ForestSurvivalSim sim, int startStage, bool enabled)
        {
            Detach();
            _map = map;
            _sim = sim;
            _startStage = startStage;
            _enabled = enabled;
            EnsureCloudStoreBound();

            if (!_enabled || _sim == null || _map == null) return;

            BindSimEvents();
            MoriCloudSync.BeforeHideFlush -= OnBeforeHideFlush;
            MoriCloudSync.BeforeHideFlush += OnBeforeHideFlush;
            SyncBaselineHash();
        }

        public void Detach()
        {
            UnbindSimEvents();
            MoriCloudSync.BeforeHideFlush -= OnBeforeHideFlush;
            _enabled = false;
            _localSaveAt = -1f;
        }

        /// <summary>在读档/重建完成后重置基线哈希，防止刚加载完立刻误判脏。</summary>
        public void SyncBaselineHash()
        {
            if (_sim == null || _map == null) return;
            _lastSavedHash = _sim.ComputeSaveDirtyHash(_map);
            _lastSeenHash = _lastSavedHash;
            _localSaveAt = -1f;
            _lastSaveRealtime = Time.realtimeSinceStartup;
        }

        public void Tick(float dt)
        {
            if (!_enabled || _sim == null || _map == null || MoriCloudSync.IsWiping) return;

            _pollAccum += dt;
            if (_pollAccum >= 0.5f)
            {
                _pollAccum = 0f;
                int curHash = _sim.ComputeSaveDirtyHash(_map);
                if (curHash != _lastSeenHash)
                {
                    _lastSeenHash = curHash;
                    if (_localSaveAt < 0f)
                        _localSaveAt = Time.realtimeSinceStartup + CloudConfig.LocalDebounceSec;
                }
            }

            float now = Time.realtimeSinceStartup;
            if (_localSaveAt > 0f && now >= _localSaveAt)
            {
                _localSaveAt = -1f;
                SaveNow(immediateCloudFlush: false, reason: "debounced");
                return;
            }

            // 活跃游戏 20 秒保底心跳（记录离线计时器 / 队列倒计时推进）
            if (now - _lastSaveRealtime >= 20f)
            {
                int curHash = _sim.ComputeSaveDirtyHash(_map);
                if (curHash != _lastSavedHash || HasActiveTimers())
                    SaveNow(immediateCloudFlush: false, reason: "heartbeat");
                else
                    _lastSaveRealtime = now;
            }
        }

        public void SaveNow(bool immediateCloudFlush, string reason = "manual", bool forceCloudOverwrite = false)
        {
            if (!_enabled || _sim == null || _map == null || MoriCloudSync.IsWiping) return;
            _localSaveAt = -1f;
            MoriSaveData snap = _sim.CaptureSaveData(_map, _startStage);
            string json = JsonUtility.ToJson(snap);
            WriteRawLocal(json);

            _lastSavedHash = _sim.ComputeSaveDirtyHash(_map);
            _lastSeenHash = _lastSavedHash;
            _lastSaveRealtime = Time.realtimeSinceStartup;

            MoriCloudSync.Touch();
            if (immediateCloudFlush)
                MoriCloudSync.FlushNow(reason, forceOverwrite: forceCloudOverwrite);
        }

        /// <summary>GM 调试专用：仅清空本地双槽缓存（不推云，并暂停本局自动回写），下次重启即验证从云端自动拉回。</summary>
        public void ClearLocalCacheOnlyForPullTest()
        {
            if (!MoriPublishBridge.IsGmAllowed) return;
            Detach();
            LocalDualSlotStore.RemoveBoth(PlayerPrefsPublishStorage.Default, CloudConfig.SaveKey, CloudConfig.SaveBackupKey);
            MoriCloudSync.ResetLocalMetaOnly();
            PlayerPrefs.Save();
            Debug.Log("[ForestSaveManager] local cache cleared & auto-save paused (cloud preserved for pull verification)");
        }

        /// <summary>
        /// 全工作室标准化 GM 一键清档闭环（通过统一包 GameManageClient.ExecuteStandardWipeAsync 驱动）：
        /// 1. 校验 GmAllowed 与 wipe 权限；
        /// 2. 立刻置 MoriCloudSync._wiping 竞态熔断锁；
        /// 3. 经 LocalDualSlotStore.RemoveBoth 清除本地主备双槽及同步元数据；
        /// 4. 内存与地图重置为全新 Lv.1 新手态并立即落盘全新初始档；
        /// 5. 立即调用云端 POST /mori-api/save/wipe 递增 wipeEpoch 墓碑（离线保留 pendingForceOverwrite）；
        /// 6. 触发业务回调重载世界与 HUD 回到第 1 关新手初始态。
        /// </summary>
        public Task<GmWipeResult> ExecuteStandardGmWipeAsync(Action reloadToFreshEntry)
        {
            MoriPublishBridge.EnsureInitialized();
            if (!MoriPublishBridge.IsGmAllowed)
            {
                return Task.FromResult(new GmWipeResult
                {
                    Ok = false,
                    PermissionDenied = true,
                    Error = "GM_NOT_ALLOWED",
                    Message = "当前账号无 GM 权限",
                });
            }

            string freshJson = "";
            MoriCloudSync.BeginWipeLock();
            _localSaveAt = -1f;

            var req = new GmWipeRequest
            {
                SavePrimaryKey = CloudConfig.SaveKey,
                SaveBackupKey = CloudConfig.SaveBackupKey,
                ExtraLocalKeys = new[] { CloudConfig.SyncMetaKey },
                Storage = PlayerPrefsPublishStorage.Default,
                ResetMemoryAndInitFresh = () =>
                {
                    ResetMemoryAndMapToFresh();
                    if (_sim != null && _map != null)
                    {
                        MoriSaveData fresh = _sim.CaptureSaveData(_map, _startStage);
                        freshJson = JsonUtility.ToJson(fresh);
                        if (_enabled)
                        {
                            PlayerPrefs.SetString(CloudConfig.SaveKey, freshJson);
                            PlayerPrefs.Save();
                        }
                        SyncBaselineHash();
                    }
                },
                WipeRemoteAsync = async () =>
                {
                    if (!_enabled)
                    {
                        return new GmRemoteWipeOutcome { Available = false, Success = true, Error = "" };
                    }
                    return await MoriCloudSync.WipeRemoteAsync(freshJson);
                },
                ReloadToFreshEntry = () =>
                {
                    SyncBaselineHash();
                    reloadToFreshEntry?.Invoke();
                },
            };

            return PublishSdk.Manage.ExecuteStandardWipeAsync(req);
        }

        /// <summary>仅本地/内存同步重置（用于跨端 409 WIPED_BY_OTHER_CLIENT 自清或兼容旧调用）。</summary>
        public void ResetFreshSaveAndSyncCloud()
        {
            if (_sim == null || _map == null) return;
            _localSaveAt = -1f;
            ResetMemoryAndMapToFresh();

            if (_enabled)
            {
                MoriSaveData fresh = _sim.CaptureSaveData(_map, _startStage);
                string json = JsonUtility.ToJson(fresh);
                LocalDualSlotStore.RemoveBoth(PlayerPrefsPublishStorage.Default, CloudConfig.SaveKey, CloudConfig.SaveBackupKey);
                PlayerPrefs.SetString(CloudConfig.SaveKey, json);
                PlayerPrefs.Save();
                SyncBaselineHash();
                _ = MoriCloudSync.WipeRemoteAsync(json);
            }
            Debug.Log("[ForestSaveManager] reset to fresh save and triggered cloud wipe tombstone");
        }

        public void ResetMemoryAndMapToFresh()
        {
            if (_sim == null || _map == null) return;
            _sim.ResetToFreshDefaults();
            _map.ApplyClearedGridInstant(null);
            _map.ClearRectInstant(12, 15, 20, 23);
            _map.RebuildMask();
        }

        void OnBeforeHideFlush()
        {
            if (!_enabled || _sim == null || _map == null || MoriCloudSync.IsWiping) return;
            int curHash = _sim.ComputeSaveDirtyHash(_map);
            float elapsed = Time.realtimeSinceStartup - _lastSaveRealtime;
            if (curHash != _lastSavedHash || elapsed >= 3f || !HasLocal)
            {
                MoriSaveData snap = _sim.CaptureSaveData(_map, _startStage);
                WriteRawLocal(JsonUtility.ToJson(snap));
                _lastSavedHash = curHash;
                _lastSeenHash = curHash;
                _lastSaveRealtime = Time.realtimeSinceStartup;
                MoriCloudSync.Touch();
            }
        }

        bool HasActiveTimers()
        {
            if (_sim == null) return false;
            for (int i = 0; i < _sim.Nodes.Count; i++)
            {
                CampNode n = _sim.Nodes[i];
                if (n.state == NodeState.Constructing || n.queue.Count > 0) return true;
            }
            for (int i = 0; i < _sim.FarmPlots.Count; i++)
                if (_sim.FarmPlots[i].phase == FarmPhase.Growing) return true;
            for (int i = 0; i < _sim.RanchPens.Count; i++)
                if (_sim.RanchPens[i].feeding) return true;
            return false;
        }

        void BindSimEvents()
        {
            if (_eventsBound || _sim == null) return;
            _eventsBound = true;
            _sim.OnCampLevelUp += OnCriticalCampLevelUp;
            _sim.OnNodeHammeredComplete += OnCriticalNodeHammered;
            _sim.OnHeroUnlocked += OnCriticalHeroUnlocked;
            _sim.OnHeroSkinChanged += OnCriticalHeroSkinChanged;
            _sim.OnLeaderOutfitChanged += OnCriticalLeaderChanged;
            _sim.OnWarTruckOrLeaderChanged += OnCriticalTruckChanged;
            _sim.OnDelegationChanged += OnDebouncedChange;
            _sim.OnHordeCrisisTriggered += OnCriticalHordeCrisis;
        }

        void UnbindSimEvents()
        {
            if (!_eventsBound || _sim == null) return;
            _eventsBound = false;
            _sim.OnCampLevelUp -= OnCriticalCampLevelUp;
            _sim.OnNodeHammeredComplete -= OnCriticalNodeHammered;
            _sim.OnHeroUnlocked -= OnCriticalHeroUnlocked;
            _sim.OnHeroSkinChanged -= OnCriticalHeroSkinChanged;
            _sim.OnLeaderOutfitChanged -= OnCriticalLeaderChanged;
            _sim.OnWarTruckOrLeaderChanged -= OnCriticalTruckChanged;
            _sim.OnDelegationChanged -= OnDebouncedChange;
            _sim.OnHordeCrisisTriggered -= OnCriticalHordeCrisis;
        }

        void OnCriticalCampLevelUp(int lv, string[] unlocks) => SaveNow(true, "camp-levelup");
        void OnCriticalNodeHammered(CampNode n) => SaveNow(true, "node-hammered");
        void OnCriticalHeroUnlocked(HeroSpec h) => SaveNow(true, "hero-unlocked");
        void OnCriticalHeroSkinChanged(HeroSpec h, OutfitTier t) => SaveNow(false, "hero-skin");
        void OnCriticalLeaderChanged() => SaveNow(false, "leader-outfit");
        void OnCriticalTruckChanged() => SaveNow(false, "war-truck");
        void OnCriticalHordeCrisis() => SaveNow(true, "horde-crisis");

        void OnDebouncedChange()
        {
            if (_localSaveAt < 0f && !MoriCloudSync.IsWiping)
                _localSaveAt = Time.realtimeSinceStartup + CloudConfig.LocalDebounceSec;
        }
    }
}
