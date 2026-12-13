using System;
using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 诚实纯 IAA 激励视频广告位枚举（零强制插屏、零永久免费漏水、全部当日封顶 UTC+8 重置）。
    /// </summary>
    public enum MoriAdPlacement
    {
        OfflineOrPatrolDouble = 0, // 离线/巡逻收益 2× 翻倍 (2/日)
        BuildSpeedup          = 1, // 建筑加速 -15 分钟 (4/日)
        SecondBuilderQueue    = 2, // 第 2 施工队 (1次=2h, 2次=今日全天)
        WorkshopOverclock     = 3, // 工坊超频 2× 15 分钟 (2/日)
        CityFuelRefill        = 4, // 战车燃油 +2 (2/日)
        CityHighwayRevive     = 5, // 公路战车原地满血复活 (单局限1次)
        DefeatBreakthrough    = 6, // 迎击战败破壁增益 10 分钟 +20% 攻血 (2/日)
        RadioFreePull         = 7, // 短波电台免费加抽 +1 (2/日)
        FishBaitRefill        = 8, // 垂钓万能鱼饵 +10 (2/日)
    }

    /// <summary>
    /// 统一微信小游戏激励视频封装器：
    /// - 微信真机走 WxBridge.ShowRewardedVideo（配置 AdUnitId 后直通 wx.createRewardedVideoAd，含未配置 AdUnitId 的开发体验兜底）；
    /// - Unity Editor / DevTools 环境下执行即时回调模拟，确保全链路单测与实机验收畅通。
    /// </summary>
    public static class MoriAdManager
    {
        // 微信后台开通流量主后直接在此填入真实 adUnitId（留空时体验版走内部安全模拟发放并记录观影计数）
        public static string DefaultRewardedAdUnitId = "adunit-eea6ec8cfcb7d0e0";

        public static void ShowRewarded(
            ForestSurvivalSim sim,
            MoriAdPlacement placement,
            string sceneLabel,
            Action onRewarded,
            Action<string> onFailed = null)
        {
            if (sim == null)
            {
                onFailed?.Invoke("游戏尚未就绪");
                return;
            }
            sim.EnsureDailyReset();
            if (!sim.CanWatchAd(placement, out string reason))
            {
                onFailed?.Invoke(reason);
                return;
            }

            void GrantSuccess()
            {
                sim.RecordAdWatched(placement);
                onRewarded?.Invoke();
            }

            // 严格权限隔离铁律：开发期广告模拟仅认 IsDevEnv（Editor / 开发者工具），绝不因真机远程 GM 白名单跳过真实广告！
            if (MoriPublishBridge.IsDevEnv || !WxBridge.IsMiniGame)
            {
                Debug.Log($"[MoriAdManager] DevEnv simulated RV rewarded: {placement} ({sceneLabel})");
                GrantSuccess();
                return;
            }

            if (string.IsNullOrEmpty(DefaultRewardedAdUnitId))
            {
                Debug.LogWarning($"[MoriAdManager] Missing adUnitId on real device ({placement})");
                onFailed?.Invoke("当前广告位暂未开放，请稍后再试");
                return;
            }

            WxBridge.ShowRewardedVideo(
                DefaultRewardedAdUnitId,
                onComplete: (completed) =>
                {
                    if (completed) GrantSuccess();
                    else onFailed?.Invoke("完整观看视频后才可领取奖励");
                },
                onError: (err) =>
                {
                    Debug.LogWarning($"[MoriAdManager] RV error ({placement}): {err}");
                    onFailed?.Invoke("广告加载稍慢，请稍后再试");
                });
        }
    }
}
