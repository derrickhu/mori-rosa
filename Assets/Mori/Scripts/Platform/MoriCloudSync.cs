using System;
using System.Collections;
using UnityEngine;

namespace Mori
{
    /// <summary>
    /// 《末日囤货狂》云存档同步器（对齐 black-rosa / huahua 线上铁律）：
    /// 1. 启动先登录拉云（超时 6s），按 updatedAt 决定下行覆盖或保留本地，完成后才读档进营地；
    /// 2. 登录/拉云失败或超时进入 Authority.CacheOnly，严禁上行，杜绝新档覆盖云端进度；
    /// 3. 云端空档绝不删除本地缓存，反标脏待上行；
    /// 4. 本地保存标脏后 1.5s 防抖推云；切后台（WX.OnHide / OnApplicationPause）立即 FlushNow；
    /// 5. 服务端返回 409 STALE_UPDATE 且 remote 非空时，自动下行覆写本地并派发 Imported 事件热刷新营地。
    /// </summary>
    public sealed class MoriCloudSync : MonoBehaviour
    {
        public enum Authority { Unknown, Confirmed, CacheOnly }

        [Serializable]
        sealed class SyncMeta
        {
            public long updatedAt;
            public long baseRemote;
            public bool dirty;
        }

        /// <summary>进入营地之后若因 409 STALE_UPDATE 拉回更新的云端存档，触发此事件通知业务层热重载。</summary>
        public static event Action Imported;

        /// <summary>微信切后台/应用挂起前触发，允许业务层先把防抖中的脏数据立即写入本地再推云。</summary>
        public static event Action BeforeHideFlush;

        /// <summary>同步状态发生变化时通知设置面板刷新文案。</summary>
        public static event Action OnStatusChanged;

        static Func<bool> _hasLocalFn;
        static Func<string> _readRawLocalFn;
        static Action<string> _writeRawLocalFn;

        static MoriCloudSync _it;

        Authority _auth = Authority.Unknown;
        SyncMeta _m;
        bool _booted;
        bool _initDone;
        bool _ready;
        bool _syncing;
        bool _pending;
        bool _disabled;
        bool _hideHooked;
        int _fail;
        float _pushAt = -1f;
        float _retryAt = -1f;
        long _lastSyncedUtcMs;
        string _lastError = "";

        static MoriCloudSync It
        {
            get
            {
                if (_it != null) return _it;
                var go = new GameObject("MoriCloudSync");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<MoriCloudSync>();
                _it.LoadMeta();
                return _it;
            }
        }

        public static bool IsReady => _it != null && _it._ready;
        public static bool IsCacheOnly => _it != null && _it._auth == Authority.CacheOnly;
        public static bool IsSyncing => _it != null && _it._syncing;
        public static bool IsDirty => _it != null && _it._m != null && _it._m.dirty;
        public static long LastSyncedUtcMs => _it != null ? _it._lastSyncedUtcMs : 0L;
        public static string LastError => _it != null ? (_it._lastError ?? "") : "";
        public static Authority CurrentAuthority => _it != null ? _it._auth : Authority.Unknown;

        public static string GetStatusSummary()
        {
            if (_it == null || !_it._initDone) return "连接云端中...";
            if (_it._auth == Authority.CacheOnly) return "离线缓存模式（本地已保存）";
            if (_it._syncing) return "云端同步中...";
            if (_it._disabled) return "网络波动（待自动重试）";
            if (_it._m != null && _it._m.dirty) return "等待同步至云端...";
            if (_it._lastSyncedUtcMs > 0L)
            {
                long agoSec = Math.Max(0L, (MoriBackend.NowMs() - _it._lastSyncedUtcMs) / 1000L);
                if (agoSec < 15) return "已云同步 · 刚刚";
                if (agoSec < 60) return $"已云同步 · {agoSec}秒前";
                long mins = agoSec / 60;
                return mins < 60 ? $"已云同步 · {mins}分钟前" : "已云同步";
            }
            return "云存档已就绪";
        }

        /// <summary>绑定本地存档读写桥（由 ForestSaveManager 初始化时注册一次）。</summary>
        public static void BindLocalStore(Func<bool> hasLocal, Func<string> readRaw, Action<string> writeRaw)
        {
            _hasLocalFn = hasLocal;
            _readRawLocalFn = readRaw;
            _writeRawLocalFn = writeRaw;
        }

        public static void Startup(Action ready)
        {
            var s = It;
            s.StartCoroutine(s.RunStartup(ready));
        }

        /// <summary>本地存档落盘时调用：更新单调时间戳并安排 1.5s 防抖上行。</summary>
        public static void Touch()
        {
            var s = It;
            s._m.updatedAt = Math.Max(MoriBackend.NowMs(), s._m.updatedAt + 1);
            s._m.dirty = true;
            s.WriteMeta();
            s.Schedule("dirty");
            NotifyStatus();
        }

        /// <summary>立即推云（关键里程碑 / 切后台 / 手动点同步 / GM 强清云档）。</summary>
        public static void FlushNow(string reason, bool forceOverwrite = false)
        {
            var s = It;
            if (!s._ready || s._auth == Authority.CacheOnly) return;
            s._pushAt = -1f;
            if (forceOverwrite)
            {
                s._m.updatedAt = Math.Max(MoriBackend.NowMs(), s._m.updatedAt + 1);
                s._m.dirty = true;
                s.WriteMeta();
            }
            s.StartCoroutine(s.Push(reason, force: true, forceOverwrite: forceOverwrite));
        }

        /// <summary>设置页手动点「立即同步」：若当前处于 CacheOnly 尝试重新登录拉/推，否则立即 Flush。</summary>
        public static void RequestManualSync(Action<bool, string> onDone = null)
        {
            var s = It;
            s.StartCoroutine(s.RunManualSync(onDone));
        }

        /// <summary>仅清空同步元数据（GM「清本地测云拉取」专用，绝不向云端写入）。</summary>
        public static void ResetLocalMetaOnly()
        {
            var s = It;
            s._m = new SyncMeta();
            s._pushAt = -1f;
            s._pending = false;
            PlayerPrefs.DeleteKey(CloudConfig.SyncMetaKey);
            PlayerPrefs.Save();
            NotifyStatus();
        }

        IEnumerator RunManualSync(Action<bool, string> onDone)
        {
            BeforeHideFlush?.Invoke();
            if (!_ready || _auth == Authority.CacheOnly)
            {
                _disabled = false;
                _fail = 0;
                bool done = false;
                yield return Initialize(() => done = true);
                if (!done || !_ready || _auth == Authority.CacheOnly)
                {
                    NotifyStatus();
                    onDone?.Invoke(false, "网络暂不可用，进度已安全保存在本地");
                    yield break;
                }
            }
            if (!_m.dirty)
            {
                // 即使未脏也校验一次云端状态或直接反馈最新
                _m.updatedAt = Math.Max(MoriBackend.NowMs(), _m.updatedAt + 1);
                _m.dirty = true;
                WriteMeta();
            }
            yield return Push("manual", force: true, forceOverwrite: false);
            bool ok = !_m.dirty && _auth == Authority.Confirmed;
            NotifyStatus();
            onDone?.Invoke(ok, ok ? "云端存档同步成功！" : ("同步稍后重试：" + (string.IsNullOrEmpty(_lastError) ? "网络波动" : _lastError)));
        }

        IEnumerator RunStartup(Action ready)
        {
            HookHide();
            _initDone = false;
            _auth = Authority.Unknown;
            _disabled = false;
            _fail = 0;
            LoadMeta();

            bool done = false;
            StartCoroutine(Initialize(() => done = true));
            float until = Time.realtimeSinceStartup + CloudConfig.StartupTimeout;
            while (!done && Time.realtimeSinceStartup < until) yield return null;
            if (!done) EnterCacheOnly("startup-timeout");
            _booted = true;
            NotifyStatus();
            ready?.Invoke();
        }

        IEnumerator Initialize(Action done)
        {
            string err = null;
            yield return MoriBackend.EnsureToken(e => err = e);
            _ready = err == null && !string.IsNullOrEmpty(MoriBackend.UserId);
            Analytics.BindUser(_ready ? MoriBackend.UserId : "");
            if (!_ready)
            {
                _lastError = err ?? "login failed";
                Debug.LogWarning("[MoriCloudSync] login failed, keep local save: " + _lastError);
                EnterCacheOnly("login-failed");
            }
            else
            {
                yield return PullOnStartup();
            }

            _initDone = true;
            NotifyStatus();
            done?.Invoke();
            if (_pending && _ready && _auth == Authority.Confirmed)
            {
                _pending = false;
                Schedule("pending-after-init");
            }
        }

        IEnumerator PullOnStartup()
        {
            CloudReply reply = null;
            string err = null;
            yield return MoriBackend.Call(CloudConfig.PullPath, "{}", (s, r, e) => { reply = r; err = e; });
            if (err != null)
            {
                _lastError = err;
                Debug.LogWarning("[MoriCloudSync] startup pull failed, keep local save: " + err);
                EnterCacheOnly("startup-pull-failed");
                yield break;
            }

            CloudData d = reply.data;
            bool hasLocal = _hasLocalFn != null && _hasLocalFn();
            string remoteSave = d != null && d.payload != null ? d.payload.save : null;
            long remoteAt = d != null ? d.updatedAt : 0L;

            // 云端无档或空档：保留本地并上行，绝不清本地！
            if (d == null || !d.exists || string.IsNullOrEmpty(remoteSave))
            {
                Confirm();
                if (!hasLocal) yield break;
                if (!_m.dirty) Touch();
                else Schedule("startup-no-remote");
                yield break;
            }

            // 本地无档 或 云端明确更新 -> 下行覆盖本地
            if (!hasLocal || remoteAt > _m.updatedAt)
            {
                Import(remoteAt, remoteSave, "startup");
                yield break;
            }

            Confirm();
            _m.baseRemote = Math.Max(_m.baseRemote, remoteAt);
            WriteMeta();
            if (_m.updatedAt > remoteAt && !_m.dirty) Touch();
            else if (_m.dirty) Schedule("startup-local-newer");
            else _lastSyncedUtcMs = MoriBackend.NowMs();
        }

        void Schedule(string reason)
        {
            if (_auth == Authority.CacheOnly || !_initDone)
            {
                _pending = true;
                return;
            }
            if (!_ready || _disabled) return;
            float delay = _fail > 0
                ? Mathf.Min(CloudConfig.BaseDelay * Mathf.Pow(2f, _fail - 1), CloudConfig.MaxBackoff)
                : CloudConfig.DebounceSec;
            _pushAt = Time.realtimeSinceStartup + delay;
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_pushAt > 0f && now >= _pushAt)
            {
                _pushAt = -1f;
                StartCoroutine(Push("debounce", force: false, forceOverwrite: false));
            }
            if (_disabled && _retryAt > 0f && now >= _retryAt)
            {
                _retryAt = now + CloudConfig.RetryInterval;
                if (!_syncing && _m != null && _m.dirty)
                    StartCoroutine(Push("retry-interval", force: true, forceOverwrite: false));
            }
        }

        IEnumerator Push(string reason, bool force, bool forceOverwrite)
        {
            if (!_ready || (!force && _disabled)) yield break;
            if (_auth == Authority.CacheOnly || _syncing)
            {
                _pending = true;
                yield break;
            }
            if (!_m.dirty && !forceOverwrite) yield break;
            string raw = _readRawLocalFn != null ? _readRawLocalFn() : "";
            if (string.IsNullOrEmpty(raw)) yield break;

            _syncing = true;
            NotifyStatus();
            long sent = _m.updatedAt;
            var body = new PushBody
            {
                schemaVersion = CloudConfig.SchemaVersion,
                updatedAt = sent,
                baseRemoteUpdatedAt = _m.baseRemote,
                clientFingerprint = Fingerprint(),
                force = forceOverwrite,
                payload = new CloudPayload { save = raw },
            };

            CloudReply reply = null;
            string err = null;
            yield return MoriBackend.Call(CloudConfig.PushPath, JsonUtility.ToJson(body), (s, r, e) => { reply = r; err = e; });

            if (err == null)
            {
                _m.baseRemote = reply != null && reply.data != null && reply.data.updatedAt > 0L ? reply.data.updatedAt : sent;
                if (_m.updatedAt == sent) _m.dirty = false;
                WriteMeta();
                PlayerPrefs.Save();
                Confirm();
                _fail = 0;
                _disabled = false;
                _retryAt = -1f;
                _lastError = "";
                _lastSyncedUtcMs = MoriBackend.NowMs();
                Debug.Log($"[MoriCloudSync] push ok reason={reason} bytes={raw.Length}");
            }
            else if (reply != null && reply.code == "STALE_UPDATE" && reply.data != null && reply.data.remote != null)
            {
                CloudRemote remote = reply.data.remote;
                string remoteSave = remote.payload != null ? remote.payload.save : null;
                _fail = 0;
                _disabled = false;
                _lastError = "";
                if (string.IsNullOrEmpty(remoteSave))
                {
                    Debug.LogWarning("[MoriCloudSync] STALE_UPDATE with empty remote, keep local");
                }
                else
                {
                    Debug.LogWarning("[MoriCloudSync] remote is newer (409 STALE_UPDATE), overwrite local");
                    Import(remote.updatedAt > 0L ? remote.updatedAt : MoriBackend.NowMs(), remoteSave, "stale-update");
                }
            }
            else
            {
                _fail++;
                _lastError = err;
                if (_fail <= 3)
                    Debug.LogWarning($"[MoriCloudSync] push failed ({_fail}/{CloudConfig.MaxFail}) {reason}: {err}");
                if (_fail >= CloudConfig.MaxFail)
                {
                    _disabled = true;
                    _retryAt = Time.realtimeSinceStartup + CloudConfig.RetryInterval;
                }
                else if (_m.dirty)
                {
                    Schedule("retry-after-fail");
                }
            }

            _syncing = false;
            NotifyStatus();
            if (_pending && !_disabled && _auth == Authority.Confirmed)
            {
                _pending = false;
                Schedule("pending-resume");
            }
        }

        void Import(long remoteAt, string saveJson, string reason)
        {
            _writeRawLocalFn?.Invoke(saveJson);
            _m.updatedAt = remoteAt;
            _m.baseRemote = remoteAt;
            _m.dirty = false;
            WriteMeta();
            PlayerPrefs.Save();
            Confirm();
            _lastSyncedUtcMs = MoriBackend.NowMs();
            _lastError = "";
            Debug.Log("[MoriCloudSync] save restored from cloud reason=" + reason);
            NotifyStatus();
            if (_booted) Imported?.Invoke();
        }

        void Confirm() => _auth = Authority.Confirmed;

        void EnterCacheOnly(string reason)
        {
            if (_auth == Authority.CacheOnly) return;
            _auth = Authority.CacheOnly;
            Debug.LogWarning("[MoriCloudSync] cacheOnly, push disabled reason=" + reason);
            NotifyStatus();
        }

        void HookHide()
        {
            if (_hideHooked) return;
            _hideHooked = WxBridge.OnHide(() =>
            {
                BeforeHideFlush?.Invoke();
                FlushNow("hide");
                Analytics.OnHide("hide");
            });
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !_hideHooked)
            {
                BeforeHideFlush?.Invoke();
                FlushNow("pause");
                Analytics.OnHide("pause");
            }
        }

        void OnApplicationQuit()
        {
            BeforeHideFlush?.Invoke();
            PlayerPrefs.Save();
        }

        void LoadMeta()
        {
            string raw = PlayerPrefs.GetString(CloudConfig.SyncMetaKey, "");
            _m = null;
            if (!string.IsNullOrEmpty(raw))
            {
                try { _m = JsonUtility.FromJson<SyncMeta>(raw); }
                catch (Exception) { _m = null; }
            }
            if (_m == null) _m = new SyncMeta();
        }

        void WriteMeta()
        {
            PlayerPrefs.SetString(CloudConfig.SyncMetaKey, JsonUtility.ToJson(_m));
        }

        static void NotifyStatus() => OnStatusChanged?.Invoke();

        static string Fingerprint()
        {
            string s = SystemInfo.deviceModel + "|" + SystemInfo.operatingSystem;
            return s.Length > 160 ? s.Substring(0, 160) : s;
        }
    }
}
