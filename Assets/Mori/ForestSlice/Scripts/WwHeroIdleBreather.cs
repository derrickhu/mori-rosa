using UnityEngine;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 轻量漫画全身像呼吸与点按弹跳组件（锚定脚底：待机 1.00-&gt;1.022 scaleY / 0.992 scaleX + 点击果冻轻跃）。
    /// 独立脚本文件以保证预制体序列化时不丢失 Script GUID。
    /// </summary>
    public sealed class WwHeroIdleBreather : MonoBehaviour
    {
        public Vector2 baseAnchoredPos;
        public float phaseOffset;
        public float hopHeight = 14f;

        RectTransform _rt;
        float _hopElapsed = 99f;
        const float HopDuration = 0.34f;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
        }

        void OnEnable()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            _hopElapsed = 99f;
            if (_rt != null)
            {
                _rt.anchoredPosition = baseAnchoredPos;
                _rt.localScale = Vector3.one;
            }
        }

        public void TriggerHop()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            _hopElapsed = 0f;
        }

        void Update()
        {
            if (_rt == null) return;
            float dt = Mathf.Min(0.08f, Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime));
            float t = Time.unscaledTime;

            float w = 0.5f + 0.5f * Mathf.Sin(t * 2.8f + phaseOffset);
            float sx = Mathf.Lerp(1.000f, 0.992f, w);
            float sy = Mathf.Lerp(1.000f, 1.022f, w);
            float hopY = 0f;

            if (_hopElapsed < HopDuration)
            {
                _hopElapsed += dt;
                float u = Mathf.Clamp01(_hopElapsed / HopDuration);
                if (u < 0.20f)
                {
                    float k = u / 0.20f;
                    sx = Mathf.Lerp(1.00f, 1.08f, k);
                    sy = Mathf.Lerp(1.00f, 0.91f, k);
                }
                else if (u < 0.65f)
                {
                    float k = (u - 0.20f) / 0.45f;
                    float arc = Mathf.Sin(k * Mathf.PI);
                    hopY = arc * hopHeight;
                    sx = Mathf.Lerp(1.08f, 0.94f, Mathf.Sin(k * Mathf.PI * 0.85f));
                    sy = Mathf.Lerp(0.91f, 1.07f, Mathf.Sin(k * Mathf.PI * 0.85f));
                }
                else
                {
                    float k = (u - 0.65f) / 0.35f;
                    sx = Mathf.Lerp(1.04f, sx, k);
                    sy = Mathf.Lerp(0.96f, sy, k);
                }
            }

            _rt.anchoredPosition = baseAnchoredPos + new Vector2(0f, hopY);
            _rt.localScale = new Vector3(sx, sy, 1f);
        }
    }
}
