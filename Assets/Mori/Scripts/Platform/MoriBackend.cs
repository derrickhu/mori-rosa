using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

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
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class CloudData
    {
        public string token;
        public string userId;
        public string platform;
        public string gameKey;
        public long expiresAt;
        public bool exists;
        public int schemaVersion;
        public long updatedAt;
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
        public string clientFingerprint;
        public bool force;
        public CloudPayload payload;
    }

    /// <summary>
    /// 《末日囤货狂》云端鉴权与 HTTPS 传输层：
    /// - 微信小游戏真机：wx.login 取 code -> 服务端 jscode2session -> wx:&lt;openid&gt; + 7 天 JWT
    /// - 编辑器/桌面：本机持久 anonId -> anon:&lt;uuid&gt; + 7 天 JWT（与 wx 身份完全隔离）
    /// - 宿主切换自动清旧 Token；401 自动静默重登一次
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
            public string platform;
            public long expiresAt;
        }

        static StoredToken _tok;

        public static string UserId => _tok != null ? (_tok.userId ?? "") : "";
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

        /// <summary>确保拿到有效 JWT；done(null) 表示成功，否则返回失败原因。</summary>
        public static IEnumerator EnsureToken(Action<string> done)
        {
            long now = NowMs();
            if (_tok != null && _tok.platform == PlatformCode && _tok.expiresAt - now > 60000L)
            {
                done?.Invoke(null);
                yield break;
            }

            StoredToken cached = LoadToken();
            if (cached != null && cached.expiresAt - now > 60000L)
            {
                _tok = cached;
                done?.Invoke(null);
                yield break;
            }

            var body = new LoginBody { platform = PlatformCode };
            if (UseWx)
            {
                string code = null, fail = null;
                bool back = false;
                WxBridge.Login(c => { code = c; back = true; }, e => { fail = e; back = true; });
                float until = Time.realtimeSinceStartup + CloudConfig.RequestTimeoutSec;
                while (!back && Time.realtimeSinceStartup < until) yield return null;
                if (string.IsNullOrEmpty(code))
                {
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
                done?.Invoke(Describe(status, reply));
                yield break;
            }

            _tok = new StoredToken
            {
                token = reply.data.token,
                userId = reply.data.userId ?? "",
                platform = string.IsNullOrEmpty(reply.data.platform) ? body.platform : reply.data.platform,
                expiresAt = reply.data.expiresAt,
            };
            PlayerPrefs.SetString(CloudConfig.TokenKey, JsonUtility.ToJson(_tok));
            PlayerPrefs.Save();
            Debug.Log("[MoriBackend] login ok userId=" + _tok.userId);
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
                yield return EnsureToken(e => err = e);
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
            PlayerPrefs.DeleteKey(CloudConfig.TokenKey);
        }

        static IEnumerator Post(string path, string json, string token, Action<long, CloudReply> done)
        {
#if PROMO_CAPTURE
            done?.Invoke(0, null);
            yield break;
#endif
            using (var req = new UnityWebRequest(CloudConfig.BaseUrl + path, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json ?? "{}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(token))
                    req.SetRequestHeader("Authorization", "Bearer " + token);
                req.timeout = CloudConfig.RequestTimeoutSec;
                yield return req.SendWebRequest();

                CloudReply reply = null;
                string text = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (!string.IsNullOrEmpty(text))
                {
                    try { reply = JsonUtility.FromJson<CloudReply>(text); }
                    catch (Exception) { reply = null; }
                }
                done?.Invoke(req.responseCode, reply);
            }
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

        static string Describe(long status, CloudReply r)
        {
            if (r != null && (!string.IsNullOrEmpty(r.code) || !string.IsNullOrEmpty(r.error)))
                return $"HTTP {status} {r.code}: {r.error}";
            return "HTTP " + status;
        }
    }
}
