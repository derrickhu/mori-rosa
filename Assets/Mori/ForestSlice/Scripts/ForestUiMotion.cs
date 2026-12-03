using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    public enum ComicEase
    {
        Linear = 0,
        OutQuad = 1,
        OutCubic = 2,
        OutBack = 3,
        InOutQuad = 4,
    }

    /// <summary>
    /// 零第三方依赖、零 GC 复用池 UI 缓动引擎：
    /// 驱动弹窗 PopIn、底部轻抽屉滑出、按钮果冻弹性、战力数字飞跃。
    /// </summary>
    public sealed class ComicUiTween : MonoBehaviour
    {
        enum PropKind { Scale, AnchoredPos, CanvasAlpha }

        sealed class TweenItem
        {
            public bool active;
            public UnityEngine.Object target;
            public RectTransform rt;
            public CanvasGroup cg;
            public PropKind prop;
            public Vector2 fromV2;
            public Vector2 toV2;
            public float fromF;
            public float toF;
            public float elapsed;
            public float duration;
            public ComicEase ease;
            public Action onComplete;
        }

        static ComicUiTween _inst;
        readonly List<TweenItem> _pool = new List<TweenItem>(64);

        static ComicUiTween Instance
        {
            get
            {
                if (_inst != null) return _inst;
                var go = new GameObject("ComicUiTweenRunner");
                if (Application.isPlaying) DontDestroyOnLoad(go);
                _inst = go.AddComponent<ComicUiTween>();
                return _inst;
            }
        }

        TweenItem Rent(UnityEngine.Object target, PropKind prop)
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].active && _pool[i].target == target && _pool[i].prop == prop)
                    return _pool[i];
            }
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].active) return _pool[i];
            }
            var item = new TweenItem();
            _pool.Add(item);
            return item;
        }

        public static void ScaleTo(RectTransform rt, Vector3 toScale, float duration, ComicEase ease = ComicEase.OutBack, Action onComplete = null)
        {
            if (rt == null) return;
            if (!Application.isPlaying || duration <= 0.001f)
            {
                rt.localScale = toScale;
                onComplete?.Invoke();
                return;
            }
            var it = Instance.Rent(rt, PropKind.Scale);
            it.active = true;
            it.target = rt;
            it.rt = rt;
            it.prop = PropKind.Scale;
            it.fromV2 = rt.localScale;
            it.toV2 = toScale;
            it.elapsed = 0f;
            it.duration = duration;
            it.ease = ease;
            it.onComplete = onComplete;
        }

        public static void AnchoredPosTo(RectTransform rt, Vector2 fromPos, Vector2 toPos, float duration, ComicEase ease = ComicEase.OutCubic, Action onComplete = null)
        {
            if (rt == null) return;
            if (!Application.isPlaying || duration <= 0.001f)
            {
                rt.anchoredPosition = toPos;
                onComplete?.Invoke();
                return;
            }
            rt.anchoredPosition = fromPos;
            var it = Instance.Rent(rt, PropKind.AnchoredPos);
            it.active = true;
            it.target = rt;
            it.rt = rt;
            it.prop = PropKind.AnchoredPos;
            it.fromV2 = fromPos;
            it.toV2 = toPos;
            it.elapsed = 0f;
            it.duration = duration;
            it.ease = ease;
            it.onComplete = onComplete;
        }

        public static void AlphaTo(CanvasGroup cg, float fromA, float toA, float duration, ComicEase ease = ComicEase.OutQuad, Action onComplete = null)
        {
            if (cg == null) return;
            if (!Application.isPlaying || duration <= 0.001f)
            {
                cg.alpha = toA;
                onComplete?.Invoke();
                return;
            }
            cg.alpha = fromA;
            var it = Instance.Rent(cg, PropKind.CanvasAlpha);
            it.active = true;
            it.target = cg;
            it.cg = cg;
            it.prop = PropKind.CanvasAlpha;
            it.fromF = fromA;
            it.toF = toA;
            it.elapsed = 0f;
            it.duration = duration;
            it.ease = ease;
            it.onComplete = onComplete;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                TweenItem it = _pool[i];
                if (!it.active) continue;
                if (it.target == null)
                {
                    it.active = false;
                    continue;
                }

                it.elapsed += dt;
                float u = Mathf.Clamp01(it.elapsed / Mathf.Max(0.001f, it.duration));
                float k = Evaluate(u, it.ease);

                switch (it.prop)
                {
                    case PropKind.Scale:
                        if (it.rt != null)
                        {
                            float x = Mathf.LerpUnclamped(it.fromV2.x, it.toV2.x, k);
                            float y = Mathf.LerpUnclamped(it.fromV2.y, it.toV2.y, k);
                            it.rt.localScale = new Vector3(x, y, 1f);
                        }
                        break;
                    case PropKind.AnchoredPos:
                        if (it.rt != null)
                            it.rt.anchoredPosition = Vector2.LerpUnclamped(it.fromV2, it.toV2, k);
                        break;
                    case PropKind.CanvasAlpha:
                        if (it.cg != null)
                            it.cg.alpha = Mathf.Lerp(it.fromF, it.toF, k);
                        break;
                }

                if (u >= 1f)
                {
                    it.active = false;
                    Action cb = it.onComplete;
                    it.onComplete = null;
                    cb?.Invoke();
                }
            }
        }

        /// <summary>立即将所有进行中的 UI 缓动推至终点并触发回调（供同期同步 QA 截图使用）。</summary>
        public static void CompleteAll()
        {
            if (_inst == null) return;
            for (int i = 0; i < _inst._pool.Count; i++)
            {
                TweenItem it = _inst._pool[i];
                if (!it.active) continue;
                it.active = false;
                if (it.target != null)
                {
                    switch (it.prop)
                    {
                        case PropKind.Scale:
                            if (it.rt != null) it.rt.localScale = new Vector3(it.toV2.x, it.toV2.y, 1f);
                            break;
                        case PropKind.AnchoredPos:
                            if (it.rt != null) it.rt.anchoredPosition = it.toV2;
                            break;
                        case PropKind.CanvasAlpha:
                            if (it.cg != null) it.cg.alpha = it.toF;
                            break;
                    }
                }
                Action cb = it.onComplete;
                it.onComplete = null;
                cb?.Invoke();
            }
        }

        static float Evaluate(float t, ComicEase ease)
        {
            switch (ease)
            {
                case ComicEase.OutQuad:
                    return 1f - (1f - t) * (1f - t);
                case ComicEase.OutCubic:
                {
                    float inv = 1f - t;
                    return 1f - inv * inv * inv;
                }
                case ComicEase.OutBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    float tm1 = t - 1f;
                    return 1f + c3 * tm1 * tm1 * tm1 + c1 * tm1 * tm1;
                }
                case ComicEase.InOutQuad:
                    return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
                default:
                    return t;
            }
        }
    }

    /// <summary>弹窗 & 底部抽屉入场统一缓动触发器。</summary>
    public static class ComicModalAnimator
    {
        public static void PlayPopIn(GameObject modalRoot, RectTransform cardRt = null)
        {
            if (modalRoot == null) return;
            var cg = modalRoot.GetComponent<CanvasGroup>();
            if (cg == null) cg = modalRoot.AddComponent<CanvasGroup>();
            ComicUiTween.AlphaTo(cg, 0f, 1f, 0.15f, ComicEase.OutQuad);

            RectTransform target = cardRt != null ? cardRt : FindPrimaryCard(modalRoot.transform);
            if (target != null)
            {
                target.localScale = new Vector3(0.88f, 0.88f, 1f);
                ComicUiTween.ScaleTo(target, Vector3.one, 0.21f, ComicEase.OutBack);
            }
        }

        public static void PlayDrawerSlideIn(GameObject modalRoot, RectTransform drawerRt, float targetY = 0f, float slideOffset = 420f)
        {
            if (modalRoot == null) return;
            var cg = modalRoot.GetComponent<CanvasGroup>();
            if (cg == null) cg = modalRoot.AddComponent<CanvasGroup>();
            ComicUiTween.AlphaTo(cg, 0.2f, 1f, 0.16f, ComicEase.OutQuad);

            if (drawerRt != null)
            {
                Vector2 toPos = new Vector2(drawerRt.anchoredPosition.x, targetY);
                Vector2 fromPos = new Vector2(toPos.x, targetY - slideOffset);
                ComicUiTween.AnchoredPosTo(drawerRt, fromPos, toPos, 0.22f, ComicEase.OutCubic);
            }
            ForestAudioManager.Play(GameSfx.UiDrawer, 0.78f);
        }

        static RectTransform FindPrimaryCard(Transform root)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.gameObject.activeSelf && (c.name.Contains("Card") || c.name.Contains("Sheet") || c.name.Contains("Panel")))
                    return c as RectTransform;
            }
            return null;
        }
    }
}
