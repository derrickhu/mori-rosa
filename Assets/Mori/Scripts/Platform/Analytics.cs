using System.Collections.Generic;
using Gp.PublishSdk;
using UnityEngine;

namespace Mori
{
    /// <summary>
    /// 《末日囤货狂》经分埋点薄门面：统一委托至 com.gp.publish-sdk 的 PublishSdk.Analytics
    /// （自动携带归因触点、真实机型档位、网络类型、双域容灾与本地待发/死信队列；编辑器不打点）。
    /// </summary>
    public static class Analytics
    {
        static bool _sessionStarted;
        static string _boundUserId = "";
        static float _lastEndAt = -10f;

        public static void Begin() => BindUser("");

        /// <summary>云登录结束后调用。有 userId 同步绑定并补发 login，随后发出 session_start。</summary>
        public static void BindUser(string userId)
        {
            MoriPublishBridge.EnsureInitialized();
            if (Application.isEditor) return;

            if (!string.IsNullOrEmpty(userId) && !string.Equals(_boundUserId, userId, System.StringComparison.Ordinal))
            {
                _boundUserId = userId;
                PublishSdk.Analytics.SetUserId(userId, trackLogin: true, flushImmediately: true);
            }

            if (_sessionStarted) return;
            _sessionStarted = true;
            PublishSdk.Analytics.CaptureLaunchAttribution();
            PublishSdk.Analytics.TrackSessionStart("main", MoriCloudSync.GetStatusSummary());
            _ = PublishSdk.Analytics.FlushAsync("session_start");
        }

        public static void AdRequest(string scene, string unitId = null, string adType = "reward")
        {
            if (Application.isEditor || !_sessionStarted) return;
            PublishSdk.Analytics.TrackAdRequest(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                string.IsNullOrEmpty(adType) ? "rewarded" : adType,
                unitId ?? "");
        }

        public static void AdShow(string scene, string unitId = null, string adType = "reward")
        {
            if (Application.isEditor || !_sessionStarted) return;
            PublishSdk.Analytics.TrackAdShow(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                string.IsNullOrEmpty(adType) ? "rewarded" : adType,
                unitId ?? "");
        }

        public static void AdClose(string scene, bool ended, string unitId = null, string adType = "reward")
        {
            if (Application.isEditor || !_sessionStarted) return;
            PublishSdk.Analytics.TrackAdClose(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                ended,
                string.IsNullOrEmpty(adType) ? "rewarded" : adType,
                unitId ?? "");
        }

        public static void AdError(string scene, string err, string unitId = null, string adType = "reward")
        {
            if (Application.isEditor || !_sessionStarted) return;
            PublishSdk.Analytics.TrackAdError(
                string.IsNullOrEmpty(scene) ? "unknown" : scene,
                -1,
                err ?? "",
                string.IsNullOrEmpty(adType) ? "rewarded" : adType,
                unitId ?? "");
        }

        public static void TrackCustom(string eventName, Dictionary<string, object> eventParams = null)
        {
            if (Application.isEditor || string.IsNullOrEmpty(eventName)) return;
            MoriPublishBridge.EnsureInitialized();
            PublishSdk.Analytics.Track(eventName, eventParams);
        }

        public static void OnHide(string reason)
        {
            if (Application.isEditor || !_sessionStarted) return;
            if (Time.realtimeSinceStartup - _lastEndAt < 1f)
            {
                Flush();
                return;
            }
            _lastEndAt = Time.realtimeSinceStartup;
            PublishSdk.Analytics.TrackSessionEnd(string.IsNullOrEmpty(reason) ? "app-hide" : reason);
            _ = PublishSdk.Analytics.FlushAsync("session_end");
        }

        public static void Flush()
        {
            if (Application.isEditor) return;
            MoriPublishBridge.EnsureInitialized();
            _ = PublishSdk.Analytics.FlushAsync("manual");
        }
    }
}
