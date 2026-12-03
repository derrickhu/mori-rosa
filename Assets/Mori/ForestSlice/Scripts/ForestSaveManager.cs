using System;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 《末日囤货狂》本地双备份 + 云同步协调器：
    /// - 本地使用 mori_save_v1 + mori_save_v1_bak 双槽轮转防损坏；
    /// - 关键里程碑（建/升建筑完工、升级、解锁英雄、战斗胜利、进城撤离、切后台）立即落盘并推云；
    /// - 常规高频变更通过 0.5s 零分配状态哈希检测 + 0.8s 本地防抖 + 1.5s 云端防抖无感持久化。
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
            !string.IsNullOrEmpty(PlayerPrefs.GetString(CloudConfig.SaveKey, "")) ||
            !string.IsNullOrEmpty(PlayerPrefs.GetString(CloudConfig.SaveBackupKey, ""));

        public static string RawLocal
        {
            get
            {
                string raw = PlayerPrefs.GetString(CloudConfig.SaveKey, "");
                if (!string.IsNullOrEmpty(raw)) return raw;
                return PlayerPrefs.GetString(CloudConfig.SaveBackupKey, "");
            }
        }

        public static void EnsureCloudStoreBound()
        {
            if (_storeBound) return;
            _storeBound = true;
            MoriCloudSync.BindLocalStore(
                hasLocal: () => HasLocal,
                readRaw: () => RawLocal,
                writeRaw: WriteRawLocal);
        }

        /// <summary>原子轮转写入本地主槽与备份槽（不触发 CloudSync.Touch，由调用方按需触发）。</summary>
        public static void WriteRawLocal(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            string prev = PlayerPrefs.GetString(CloudConfig.SaveKey, "");
            if (!string.IsNullOrEmpty(prev) && prev != json && IsValidSaveJson(prev))
                PlayerPrefs.SetString(CloudConfig.SaveBackupKey, prev);
            PlayerPrefs.SetString(CloudConfig.SaveKey, json);
            PlayerPrefs.Save();
        }

        public static bool TryLoadLocal(out MoriSaveData data)
        {
            data = TryParseKey(CloudConfig.SaveKey);
            if (data != null)
            {
                MigrateIfNeeded(data);
                return true;
            }

            data = TryParseKey(CloudConfig.SaveBackupKey);
            if (data != null)
            {
                Debug.LogWarning("[ForestSaveManager] primary save corrupted/missing, recovered from backup slot");
                MigrateIfNeeded(data);
                return true;
            }
            return false;
        }

        static MoriSaveData TryParseKey(string key)
        {
            string raw = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                var d = JsonUtility.FromJson<MoriSaveData>(raw);
                if (d == null || d.schemaVersion <= 0 || d.campLevel <= 0) return null;
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ForestSaveManager] failed to parse {key}: {e.Message}");
                return null;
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
            // 未来版本 v1 -> v2 在此渐进迁移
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
            if (!_enabled || _sim == null || _map == null) return;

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
            if (!_enabled || _sim == null || _map == null) return;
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

        /// <summary>GM 调试专用：仅清空本地缓存（不推云，并暂停本局自动回写），下次重启即验证从云端自动拉回。</summary>
        public void ClearLocalCacheOnlyForPullTest()
        {
            Detach();
            PlayerPrefs.DeleteKey(CloudConfig.SaveKey);
            PlayerPrefs.DeleteKey(CloudConfig.SaveBackupKey);
            MoriCloudSync.ResetLocalMetaOnly();
            PlayerPrefs.Save();
            Debug.Log("[ForestSaveManager] local cache cleared & auto-save paused (cloud preserved for pull verification)");
        }

        /// <summary>GM 调试专用：重置为 Lv.1 全新开局并立即同步覆盖云端。</summary>
        public void ResetFreshSaveAndSyncCloud()
        {
            if (_sim == null || _map == null) return;
            _localSaveAt = -1f;
            _sim.ResetToFreshDefaults();
            _map.ApplyClearedGridInstant(null);
            _map.ClearRectInstant(12, 15, 20, 23);
            _map.RebuildMask();

            if (_enabled)
            {
                MoriSaveData fresh = _sim.CaptureSaveData(_map, _startStage);
                string json = JsonUtility.ToJson(fresh);
                PlayerPrefs.DeleteKey(CloudConfig.SaveBackupKey);
                PlayerPrefs.SetString(CloudConfig.SaveKey, json);
                PlayerPrefs.Save();
                SyncBaselineHash();
                MoriCloudSync.Touch();
                MoriCloudSync.FlushNow("gm-reset", forceOverwrite: true);
            }
            Debug.Log("[ForestSaveManager] reset to fresh save and flushed to cloud");
        }

        void OnBeforeHideFlush()
        {
            if (!_enabled || _sim == null || _map == null) return;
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
            if (_localSaveAt < 0f)
                _localSaveAt = Time.realtimeSinceStartup + CloudConfig.LocalDebounceSec;
        }
    }
}
