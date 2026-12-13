using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEngine;

namespace Mori
{
    // 云端存档固定单字段 save（兼容 Unity JsonUtility 无字典反序列化限制）
    [Serializable]
    public sealed class CloudPayload
    {
        public string save;
    }

    [Serializable]
    public sealed class CloudRemote
    {
        public int schemaVersion;
        public long updatedAt;
        public int wipeEpoch;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class CloudData
    {
        public string token;
        public string userId;
        public string openId;
        public string unionId;
        public string platform;
        public string gameKey;
        public long expiresAt;
        public bool exists;
        public bool wiped;
        public int schemaVersion;
        public long updatedAt;
        public int wipeEpoch;
        public long savedAt;
        public string mode;
        public int sizeBytes;
        public CloudPayload payload;
        public CloudRemote remote;
    }

    [Serializable]
    public sealed class CloudReply
    {
        public bool ok;
        public string code;
        public string error;
        public CloudData data;
    }

    [Serializable]
    public sealed class PushBody
    {
        public int schemaVersion;
        public long updatedAt;
        public long baseRemoteUpdatedAt;
        public int wipeEpoch;
        public string clientFingerprint;
        public bool force;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class WipeBody
    {
        public int schemaVersion;
        public long updatedAt;
        public string clientFingerprint;
        public CloudPayload payload;
    }

    /// <summary>
    /// 《末日囤货狂》云端鉴权与 HTTPS 传输层：
    /// - 微信小游戏真机：wx.login 取 code -> mori-api jscode2session -> wx:&lt;openid&gt; + unionId + 7 天 JWT；
    /// - 编辑器/桌面：本机持久 anonId -> anon:&lt;uuid&gt; + 7 天 JWT（与 wx 身份完全隔离）；
    /// - 网络传输复用 com.gp.publish-sdk 的 CloudBaseHttpClient（主域 *.service.tcloudbase.com 优先，status==0 自动双域兜底）；
    /// - 每次登录就绪/命中本地缓存必同步 PublishAuthClient.SyncSession 并输出标准 [Identity] 诊断日志，联动旁路 GameManage 刷新远程 GM。
    /// </summary>
    public static class MoriBackend
    {
        [Serializable]
        sealed class LoginBody
        {
            public string platform;
            public string code;
            public string anonId;
        }

        [Serializable]
        sealed class StoredToken
        {
            public string token;
            public string userId;
            public string openId;
            public string unionId;
            public string platform;
            public long expiresAt;
        }

        static StoredToken _tok;
        static bool _loggedIdentityThisRun;
        static bool _unionRefreshedThisRun;

        public static string UserId => _tok != null ? (_tok.userId ?? "") : "";
        public static string OpenId => _tok != null && !string.IsNullOrEmpty(_tok.openId) ? _tok.openId : StripPlatformPrefix(UserId);
        public static string UnionId => _tok != null ? (_tok.unionId ?? "") : "";
        public static bool LiveLoginAttempted => _unionRefreshedThisRun;
        public static string PlatformCode => UseWx ? "wx" : "anon";

        public static string ShortUserId
        {
            get
            {
                string uid = UserId;
                if (string.IsNullOrEmpty(uid)) return "未登录";
                if (uid.Length <= 14) return uid;
                return uid.Substring(0, 8) + "…" + uid.Substring(uid.Length - 4);
            }
        }

        static bool UseWx => WxBridge.IsMiniGame && !Application.isEditor;

        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>供 PublishSdk.Manage（如 5 连点申请 6 位认领码缺 UnionID）主动触发身份补刷。</summary>
        public static Task EnsureIdentityTaskAsync(bool forceRefresh = false)
        {
            var tcs = new TaskCompletionSource<bool>();
            PublishCoroutineRunner.Run(EnsureTokenRoutine(forceRefresh, _ => tcs.TrySetResult(true)));
            return tcs.Task;
        }

        /// <summary>确保拿到有效 JWT；done(null) 表示成功，否则返回失败原因。</summary>
        public static IEnumerator EnsureToken(Action<string> done, bool forceRefresh = false)
        {
            return EnsureTokenRoutine(forceRefresh, done);
        }

        static IEnumerator EnsureTokenRoutine(bool forceRefresh, Action<string> done)
        {
            MoriPublishBridge.EnsureInitialized();
            long now = NowMs();
            StoredToken fallbackCached = null;
            bool isUnionRefresh = forceRefresh;

            if (!forceRefresh && _tok != null && _tok.platform == PlatformCode && _tok.expiresAt - now > 60000L)
            {
                if (UseWx && string.IsNullOrEmpty(_tok.unionId) && !_unionRefreshedThisRun)
                {
                    _unionRefreshedThisRun = true;
                    fallbackCached = _tok;
                    isUnionRefresh = true;
                }
                else
                {
                    if (!_loggedIdentityThisRun)
                    {
                        _loggedIdentityThisRun = true;
                        SyncPublishIdentity(_tok, "cache");
                    }
                    done?.Invoke(null);
                    yield break;
                }
            }

            if (!forceRefresh && fallbackCached == null)
            {
                StoredToken cached = LoadToken();
                if (cached != null && cached.expiresAt - now > 60000L)
                {
                    if (UseWx && string.IsNullOrEmpty(cached.unionId) && !_unionRefreshedThisRun)
                    {
                        // 兼容老版本 7 天旧缓存（缺 unionId）及开放平台刚绑定场景：
                        // 立即走一次 wx.login -> mori-api/login 补齐 unionId 再触发 /game-config，
                        // 确保首帧即携带真实 union_id 命中全局白名单；若离线/失败则无缝回退旧缓存不阻断进游。
                        _unionRefreshedThisRun = true;
                        fallbackCached = cached;
                        isUnionRefresh = true;
                    }
                    else
                    {
                        _tok = cached;
                        _loggedIdentityThisRun = true;
                        SyncPublishIdentity(_tok, "cache");
                        done?.Invoke(null);
                        yield break;
                    }
                }
            }

            var body = new LoginBody { platform = PlatformCode };
            if (UseWx)
            {
                _unionRefreshedThisRun = true;
                string code = null, fail = null;
                bool back = false;
                WxBridge.Login(c => { code = c; back = true; }, e => { fail = e; back = true; });
                float until = Time.realtimeSinceStartup + CloudConfig.RequestTimeoutSec;
                while (!back && Time.realtimeSinceStartup < until) yield return null;
                if (string.IsNullOrEmpty(code))
                {
                    if (fallbackCached != null)
                    {
                        _tok = fallbackCached;
                        _loggedIdentityThisRun = true;
                        SyncPublishIdentity(_tok, "cache");
                        done?.Invoke(null);
                        yield break;
                    }
                    done?.Invoke("wx.login gave no code: " + (fail ?? "timeout"));
                    yield break;
                }
                body.code = code;
            }
            else
            {
                body.anonId = GetOrCreateAnonId();
            }

            long status = 0;
            CloudReply reply = null;
            yield return Post(CloudConfig.LoginPath, JsonUtility.ToJson(body), null, (s, r) => { status = s; reply = r; });
            if (status != 200 || reply == null || !reply.ok || reply.data == null || string.IsNullOrEmpty(reply.data.token))
            {
                if (fallbackCached != null)
                {
                    _tok = fallbackCached;
                    _loggedIdentityThisRun = true;
                    SyncPublishIdentity(_tok, "cache");
                    done?.Invoke(null);
                    yield break;
                }
                done?.Invoke(Describe(status, reply));
                yield break;
            }

            string resolvedUid = reply.data.userId ?? "";
            string resolvedOpenId = !string.IsNullOrEmpty(reply.data.openId) ? reply.data.openId : StripPlatformPrefix(resolvedUid);
            string resolvedUnionId = reply.data.unionId ?? "";
            _tok = new StoredToken
            {
                token = reply.data.token,
                userId = resolvedUid,
                openId = resolvedOpenId,
                unionId = resolvedUnionId,
                platform = string.IsNullOrEmpty(reply.data.platform) ? body.platform : reply.data.platform,
                expiresAt = reply.data.expiresAt,
            };
            PlayerPrefs.SetString(CloudConfig.TokenKey, JsonUtility.ToJson(_tok));
            PlayerPrefs.Save();
            _loggedIdentityThisRun = true;
            SyncPublishIdentity(_tok, isUnionRefresh ? "union_refresh" : "login");
            done?.Invoke(null);
        }

        /// <summary>带 Bearer 鉴权的 POST 调用，401 自动刷新一次 Token。</summary>
        public static IEnumerator Call(string path, string json, Action<long, CloudReply, string> done)
        {
            string err = null;
            yield return EnsureToken(e => err = e);
            if (err != null)
            {
                done?.Invoke(0, null, err);
                yield break;
            }

            long status = 0;
            CloudReply reply = null;
            yield return Post(path, json, _tok.token, (s, r) => { status = s; reply = r; });
            if (status == 401)
            {
                ClearToken();
                yield return EnsureToken(e => err = e, forceRefresh: true);
                if (err != null)
                {
                    done?.Invoke(401, reply, err);
                    yield break;
                }
                yield return Post(path, json, _tok.token, (s, r) => { status = s; reply = r; });
            }

            bool ok = status == 200 && reply != null && reply.ok;
            done?.Invoke(status, reply, ok ? null : Describe(status, reply));
        }

        public static void ClearToken()
        {
            _tok = null;
            _loggedIdentityThisRun = false;
            _unionRefreshedThisRun = false;
            PlayerPrefs.DeleteKey(CloudConfig.TokenKey);
        }

        static string NormalizePublishPlatform(string raw)
        {
            string low = (raw ?? "").Trim().ToLowerInvariant();
            if (low == "wx" || low == "wechat") return "wechat";
            if (low == "dy" || low == "tt" || low == "douyin") return "douyin";
            if (low == "ks" || low == "kuaishou") return "kuaishou";
            return "anon";
        }

        static void SyncPublishIdentity(StoredToken tok, string source)
        {
            if (tok == null || string.IsNullOrEmpty(tok.userId)) return;
            string openId = !string.IsNullOrEmpty(tok.openId) ? tok.openId : StripPlatformPrefix(tok.userId);
            string unionId = tok.unionId ?? "";
            string plt = NormalizePublishPlatform(string.IsNullOrEmpty(tok.platform) ? PlatformCode : tok.platform);

            var session = new PublishSession
            {
                gameKey = CloudConfig.GameKey,
                platform = plt,
                userId = tok.userId,
                openId = openId,
                unionId = unionId,
                unionReady = !string.IsNullOrEmpty(unionId),
                token = tok.token ?? "",
                expiresAt = tok.expiresAt,
            };
            PublishAuthClient.SyncSession(session, persist: true);
            PublishAuthClient.LogIdentity(source, plt, openId, tok.userId, unionId);
            MoriPublishBridge.OnAccountResolved(tok.userId);
        }

        static IEnumerator Post(string path, string json, string token, Action<long, CloudReply> done)
        {
#if PROMO_CAPTURE
            done?.Invoke(0, null);
            yield break;
#endif
            MoriPublishBridge.EnsureInitialized();
            var headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json",
            };
            if (!string.IsNullOrEmpty(token))
                headers["Authorization"] = "Bearer " + token;

            Task<PublishHttpResponse> task = PublishSdk.Http.PostPathAsync(
                path,
                json ?? "{}",
                headers,
                CloudConfig.RequestTimeoutSec * 1000);
            while (!task.IsCompleted) yield return null;

            PublishHttpResponse resp = task.IsFaulted ? null : task.Result;
            long status = resp != null ? resp.StatusCode : 0;
            CloudReply reply = null;
            string text = resp != null ? resp.RawText : null;
            if (!string.IsNullOrEmpty(text))
            {
                try { reply = JsonUtility.FromJson<CloudReply>(text); }
                catch (Exception) { reply = null; }
            }
            done?.Invoke(status, reply);
        }

        static StoredToken LoadToken()
        {
            string raw = PlayerPrefs.GetString(CloudConfig.TokenKey, "");
            if (string.IsNullOrEmpty(raw)) return null;
            StoredToken t;
            try { t = JsonUtility.FromJson<StoredToken>(raw); }
            catch (Exception) { return null; }
            if (t == null || string.IsNullOrEmpty(t.token)) return null;
            if (!string.IsNullOrEmpty(t.platform) && t.platform != PlatformCode)
            {
                Debug.Log("[MoriBackend] platform switched, discard cached token");
                return null;
            }
            if (string.IsNullOrEmpty(t.openId))
                t.openId = StripPlatformPrefix(t.userId);
            return t;
        }

        static string GetOrCreateAnonId()
        {
            string id = PlayerPrefs.GetString(CloudConfig.AnonKey, "");
            if (!string.IsNullOrEmpty(id)) return id;
            id = "mori_" + Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(CloudConfig.AnonKey, id);
            PlayerPrefs.Save();
            return id;
        }

        static string StripPlatformPrefix(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return "";
            int idx = userId.IndexOf(':');
            return idx >= 0 && idx + 1 < userId.Length ? userId.Substring(idx + 1) : userId;
        }

        static string Describe(long status, CloudReply r)
        {
            if (r != null && (!string.IsNullOrEmpty(r.code) || !string.IsNullOrEmpty(r.error)))
                return $"HTTP {status} {r.code}: {r.error}";
            return "HTTP " + status;
        }
    }
}
