using System;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEngine;

namespace Mori
{
    /// <summary>
    /// 《末日囤货狂》统一发行底座薄适配层（严格接入 com.gp.publish-sdk，零拷贝/零重造）：
    /// - 显式触发 Gp.PublishSdk.WeChat.WxRuntimeDriver.EnsureRegistered() 防 IL2CPP 裁剪；
    /// - 驱动 PublishSdk.Init / PublishSdk.Manage（旁路远程 GM 白名单、8位短码、6位认领码、标准双端清档）；
    /// - 严格双轨门控：
    ///     IsDevEnv     = Application.isEditor || WxBridge.IsDevtools（用于广告开发模拟，绝不认 Debug.isDebugBuild）
    ///     IsGmAllowed  = ForceGmForCapture || PublishSdk.Manage.GmAllowed（即 IsDevEnv || RemoteGmEnabled，fail-closed）
    /// </summary>
    public static class MoriPublishBridge
    {
        sealed class LifecycleHook : MonoBehaviour
        {
            void OnApplicationFocus(bool hasFocus)
            {
                if (hasFocus) OnForeground();
            }

            void OnApplicationPause(bool paused)
            {
                if (!paused) OnForeground();
            }
        }

        static bool _initialized;
        static bool _showHooked;
        static LifecycleHook _hook;

        /// <summary>仅限编辑器离线验收/自动化测试临时开关，正式构建永为 false。</summary>
        public static bool ForceGmForCapture;

        /// <summary>仅限单测覆盖开发态环境判定（默认 null，走真实 Editor / 微信开发者工具判定）。</summary>
        public static Func<bool> DevEnvOverrideForTest;

        public static event Action GmChanged;
        public static event Action IdentityChanged;

        /// <summary>纯开发工具环境（Unity Editor 或微信/抖音开发者工具），与远程 GM 严格隔离。</summary>
        public static bool IsDevEnv
        {
            get
            {
                if (DevEnvOverrideForTest != null) return DevEnvOverrideForTest();
                if (Application.isEditor) return true;
                return WxBridge.IsDevtools;
            }
        }

        /// <summary>是否已通过经分后台获得真机远程 GM 白名单授权。</summary>
        public static bool RemoteGmEnabled => PublishSdk.Manage != null && PublishSdk.Manage.RemoteGmEnabled;

        /// <summary>双轨 GM 门控（fail-closed）：开发工具环境 || 经分后台远程白名单。</summary>
        public static bool IsGmAllowed
        {
            get
            {
                if (ForceGmForCapture) return true;
                EnsureInitialized();
                return PublishSdk.Manage != null && PublishSdk.Manage.GmAllowed;
            }
        }

        public static bool HasGmPermission(string perm)
        {
            if (ForceGmForCapture) return true;
            EnsureInitialized();
            return PublishSdk.Manage != null && PublishSdk.Manage.HasPermission(perm);
        }

        public static string GmSourceSummary
        {
            get
            {
                EnsureInitialized();
                return PublishSdk.Manage != null ? PublishSdk.Manage.GmSourceSummary : (IsDevEnv ? "开发工具环境" : "未授权");
            }
        }

        public static string PlayerCode
        {
            get
            {
                EnsureInitialized();
                return PublishSdk.Manage != null ? (PublishSdk.Manage.PlayerCode ?? "") : "";
            }
        }

        public static string NeutralPlayerId
        {
            get
            {
                EnsureInitialized();
                string id = PublishSdk.Manage != null ? PublishSdk.Manage.ResolveNeutralPlayerId("") : "";
                if (!string.IsNullOrEmpty(id)) return id;
                string fallback = MoriBackend.ShortUserId;
                return string.IsNullOrEmpty(fallback) || fallback == "未登录" ? "本地营地号" : fallback;
            }
        }

        public static void EnsureInitialized()
        {
            if (_initialized && PublishSdk.Initialized) return;

#if !DOUYIN_MINIGAME
            // 显式强引用防止 UnityLinker 在 WeChat IL2CPP 构建中静默裁剪 Gp.PublishSdk.WeChat 程序集
            // 直接在非抖音构建编译，避免依赖仅在 Gp.PublishSdk.WeChat.asmdef 内部生效的条件宏
            Gp.PublishSdk.WeChat.WxRuntimeDriver.EnsureRegistered();
#endif

            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = CloudConfig.GameKey,
                AppVersion = AppVersionInfo.RawVersion,
                PrimaryOrigin = PublishSdkConfig.DefaultCloudBaseOrigin,
                FallbackOrigin = PublishSdkConfig.FallbackCloudBaseOrigin,
                ManageIdentityCacheKey = CloudConfig.GameKey + "_manage_identity",
                IsDevtoolsProvider = () => IsDevEnv,
                IsWeChatProvider = () => WxBridge.IsMiniGame,
                PlatformNameProvider = () => WxBridge.IsMiniGame ? "wechat" : "dev",
                UserIdProvider = () => MoriBackend.UserId,
                OpenIdProvider = () => MoriBackend.OpenId,
                UnionIdProvider = () => MoriBackend.UnionId,
                EnsureIdentityAsync = forceRefresh => MoriBackend.EnsureIdentityTaskAsync(forceRefresh),
            });

            PublishSdk.Manage.GmChanged -= HandleManageGmChanged;
            PublishSdk.Manage.GmChanged += HandleManageGmChanged;
            PublishSdk.Manage.IdentityChanged -= HandleManageIdentityChanged;
            PublishSdk.Manage.IdentityChanged += HandleManageIdentityChanged;

            if (!_showHooked)
            {
                _showHooked = WxBridge.OnShow(OnForeground);
            }
            if (Application.isPlaying && _hook == null)
            {
                var go = new GameObject("MoriPublishLifecycleHook");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _hook = go.AddComponent<LifecycleHook>();
            }

            _initialized = true;
        }

        public static void OnAccountResolved(string userId)
        {
            EnsureInitialized();
            _ = OnAccountResolvedAsync(userId);
        }

        static async Task OnAccountResolvedAsync(string userId)
        {
            if (PublishSdk.Manage == null) return;
            if (string.IsNullOrEmpty(userId))
            {
                PublishSdk.Manage.OnAccountResolved("");
                return;
            }
            // 若前一次（缺 unionId 的）game-config 仍在 inflight，等其结束后再带最新 unionId 强制补拉一次，彻底消除竞态
            bool hadUnion = !string.IsNullOrEmpty(MoriBackend.UnionId);
            bool ok = await PublishSdk.Manage.RefreshAsync(force: true);
            if (hadUnion && !PublishSdk.Manage.RemoteGmEnabled && string.IsNullOrEmpty(PublishSdk.Manage.UnionId))
            {
                await PublishSdk.Manage.RefreshAsync(force: true);
            }
            _ = ok;
        }

        public static void OnForeground()
        {
            if (!_initialized) return;
            if (WxBridge.IsMiniGame && !RemoteGmEnabled && string.IsNullOrEmpty(MoriBackend.UnionId))
            {
                _ = RefreshRemoteGmAsync(force: true);
                return;
            }
            PublishSdk.Manage?.OnForeground();
        }

        public static async Task<bool> RefreshRemoteGmAsync(bool force = true)
        {
            EnsureInitialized();
            if (PublishSdk.Manage == null) return false;
            if (force && WxBridge.IsMiniGame && string.IsNullOrEmpty(MoriBackend.UnionId))
            {
                try
                {
                    await MoriBackend.EnsureIdentityTaskAsync(forceRefresh: true);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MoriPublishBridge] refresh identity before game-config warn: " + ex.Message);
                }
            }
            return await PublishSdk.Manage.RefreshAsync(force);
        }

        public static void ResetForTest()
        {
            _initialized = false;
            ForceGmForCapture = false;
            DevEnvOverrideForTest = null;
            if (PublishSdk.Manage != null)
            {
                PublishSdk.Manage.GmChanged -= HandleManageGmChanged;
                PublishSdk.Manage.IdentityChanged -= HandleManageIdentityChanged;
            }
            PublishSdk.ResetForTest();
        }

        static void HandleManageGmChanged() => GmChanged?.Invoke();
        static void HandleManageIdentityChanged() => IdentityChanged?.Invoke();
    }
}
