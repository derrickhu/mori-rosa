using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mori
{
    /// <summary>
    /// 微信小游戏平台桥接：统一真机/编辑器宏判定、InitSDK、wx.login、wx.onHide、
    /// 胶囊安全区（全0不缓存）、原生字体获取与首帧转发注册。
    /// </summary>
    public static class WxBridge
    {
        static Font _cachedFont;
        static float _cachedSafeTop = -1f;
        static bool _sdkInited;
        static int _devtoolsCached = -1; // -1=unknown, 0=false, 1=true
        static readonly Dictionary<string, object> AdInstances = new Dictionary<string, object>();

        public static bool IsMiniGame
        {
            get
            {
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// 仅在 Unity Editor 或微信/抖音开发者工具（platform == "devtools"）返回 true，真机严格 fail-closed 为 false。
        /// 微信端直接强类型调用 WeChatWASM.WX.GetSystemInfoSync()，严禁反射以防 IL2CPP AOT 裁剪。
        /// </summary>
        public static bool IsDevtools
        {
            get
            {
                if (Application.isEditor) return true;
                if (_devtoolsCached >= 0) return _devtoolsCached == 1;
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
                try
                {
                    var info = WeChatWASM.WX.GetSystemInfoSync();
                    string platform = info != null ? (info.platform ?? "") : "";
                    if (!string.IsNullOrEmpty(platform))
                    {
                        _devtoolsCached = string.Equals(platform, "devtools", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                        return _devtoolsCached == 1;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[WxBridge] GetSystemInfoSync failed: " + e.Message);
                }
                return false;
#else
                return false;
#endif
            }
        }

        public static void InitSdk(Action ready)
        {
            if (_sdkInited || !IsMiniGame)
            {
                _sdkInited = true;
                ready?.Invoke();
                return;
            }
            bool fired = false;
            void Complete()
            {
                if (fired) return;
                fired = true;
                _sdkInited = true;
                ready?.Invoke();
            }
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
            try
            {
                WeChatWASM.WX.InitSDK(_ => Complete());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WxBridge] InitSDK fallback: " + e.Message);
                Complete();
            }
#else
            Complete();
#endif
        }

        public static void HideLoadingCover()
        {
            Gp.PublishSdk.WxLoadingPage.Hide();
        }

        /// <summary>微信原生 wx.login 获取一次性 code，交由服务端换取 openid。</summary>
        public static void Login(Action<string> ok, Action<string> fail)
        {
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
            try
            {
                WeChatWASM.WX.Login(new WeChatWASM.LoginOption
                {
                    success = r => ok?.Invoke(r != null ? r.code : ""),
                    fail = e => fail?.Invoke(e != null ? e.errMsg : "wx.login fail"),
                });
            }
            catch (Exception e)
            {
                fail?.Invoke("wx.login exception: " + e.Message);
            }
#else
            fail?.Invoke("not minigame");
#endif
        }

        /// <summary>注册微信切前台回调（用于切回游戏时刷新旁路远程 GM 白名单）。</summary>
        public static bool OnShow(Action show)
        {
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
            try
            {
                WeChatWASM.WX.OnShow(_ => show?.Invoke());
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WxBridge] OnShow register failed: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }

        /// <summary>注册微信切后台回调（锁屏、回桌面、切换聊天）。非微信宿主返回 false 交由 OnApplicationPause 兜底。</summary>
        public static bool OnHide(Action hide)
        {
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
            try
            {
                WeChatWASM.WX.OnHide(_ => hide?.Invoke());
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WxBridge] OnHide register failed: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }

        public static Font GetUiFont()
        {
            if (_cachedFont != null) return _cachedFont;
            var res = Resources.Load<Font>("Fonts/MoriBold") ?? Resources.Load<Font>("Fonts/UiFont");
            if (res != null)
            {
                _cachedFont = res;
                return _cachedFont;
            }
            _cachedFont = Font.CreateDynamicFontFromOSFont(
                new[] { "PingFang SC", "Heiti SC", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" }, 30);
            if (_cachedFont == null)
                _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _cachedFont;
        }

        /// <summary>计算顶部避让高度（逻辑 720 宽换算），胶囊返回全0时不缓存。</summary>
        public static float GetSafeTop720()
        {
            if (_cachedSafeTop > 0f) return _cachedSafeTop;
            if (!IsMiniGame) return 44f;

            object wx = WxType();
            if (wx == null) return 44f;
            object info = GetSystemInfo();
            float winW = ReadFloat(info, "windowWidth");
            float statusBar = ReadFloat(info, "statusBarHeight");

            var menuMethod = ((Type)wx).GetMethod("GetMenuButtonBoundingClientRect", Type.EmptyTypes);
            object rect = menuMethod?.Invoke(null, null);
            float bottom = ReadFloat(rect, "bottom");
            float width = ReadFloat(rect, "width");
            if (winW <= 0f || (bottom <= 0f && width <= 0f))
                return Mathf.Max(44f, statusBar);

            float scale = 720f / winW;
            _cachedSafeTop = Mathf.Max(bottom, statusBar) * scale + 8f;
            return _cachedSafeTop;
        }

        public static void EnableShareMenu(string title, string imageUrl)
        {
            Type wx = WxType();
            if (wx == null || !IsMiniGame) return;
            wx.GetMethod("ShowShareMenu")?.Invoke(null, new object[] { null });
        }

        static Type WxType()
        {
            return Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX");
        }

        static object GetSystemInfo()
        {
            return WxType()?.GetMethod("GetSystemInfoSync", Type.EmptyTypes)?.Invoke(null, null);
        }

        static float ReadFloat(object obj, string field)
        {
            if (obj == null) return 0f;
            var f = obj.GetType().GetField(field);
            if (f != null && f.GetValue(obj) is IConvertible cf) return Convert.ToSingle(cf);
            var p = obj.GetType().GetProperty(field);
            if (p != null && p.GetValue(obj) is IConvertible cp) return Convert.ToSingle(cp);
            return 0f;
        }

        static string ReadString(object obj, string field)
        {
            if (obj == null) return "";
            var f = obj.GetType().GetField(field);
            if (f != null) return f.GetValue(obj) as string ?? "";
            var p = obj.GetType().GetProperty(field);
            if (p != null) return p.GetValue(obj) as string ?? "";
            return "";
        }

        /// <summary>
        /// 微信小游戏激励视频统一桥接（严格采用 multiton = true 避免复用实例报错，并防止双回调）。
        /// </summary>
        public static void ShowRewardedVideo(string adUnitId, Action<bool> onComplete, Action<string> onError)
        {
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN)
            try
            {
                if (string.IsNullOrEmpty(adUnitId))
                {
                    onComplete?.Invoke(true);
                    return;
                }
                bool settled = false;
                var ad = WeChatWASM.WX.CreateRewardedVideoAd(new WeChatWASM.WXCreateRewardedVideoAdParam
                {
                    adUnitId = adUnitId,
                    multiton = true,
                });
                ad.OnClose(res =>
                {
                    if (settled) return;
                    settled = true;
                    bool ended = res == null || res.isEnded;
                    onComplete?.Invoke(ended);
                });
                ad.OnError(err =>
                {
                    if (settled) return;
                    settled = true;
                    onError?.Invoke(err != null ? err.errMsg : "rewarded video error");
                });
                ad.Show(
                    success: _ => { },
                    failed: err =>
                    {
                        if (settled) return;
                        ad.Load(
                            success: _ => ad.Show(
                                success: _2 => { },
                                failed: err2 =>
                                {
                                    if (settled) return;
                                    settled = true;
                                    onError?.Invoke(err2 != null ? err2.errMsg : "ad show failed");
                                }),
                            failed: errLoad =>
                            {
                                if (settled) return;
                                settled = true;
                                onError?.Invoke(errLoad != null ? errLoad.errMsg : "ad load failed");
                            });
                    });
            }
            catch (Exception e)
            {
                onError?.Invoke(e.Message);
            }
#else
            onComplete?.Invoke(true);
#endif
        }
    }
}
