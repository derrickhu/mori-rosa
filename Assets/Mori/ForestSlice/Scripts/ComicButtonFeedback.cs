using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mori.ForestSlice
{
    /// <summary>
    /// 通用按钮手感组件：按压果冻缩放（0.92 -> 1.04 -> 1.0）+ 音效 + 微信短震动 + 可选长按连点（如英雄连续升级）。
    /// 独立脚本文件以保证预制体序列化时不丢失 Script GUID。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ComicButtonFeedback : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public GameSfx clickSfx = GameSfx.UiClick;
        public bool playSfx = true;
        public bool lightHaptic = true;
        public bool holdRepeat = false;
        public float holdDelay = 0.34f;
        public float repeatInterval = 0.09f;
        public UnityAction onHoldRepeatAction;

        Selectable _selectable;
        RectTransform _rt;
        bool _pressed;
        bool _repeating;
        bool _didRepeatSinceDown;
        float _holdTimer;
        float _repeatTimer;

        void Awake()
        {
            _rt = GetComponent<RectTransform>();
            _selectable = GetComponent<Selectable>();
        }

        void OnDisable()
        {
            _pressed = false;
            _repeating = false;
            _didRepeatSinceDown = false;
            if (_rt != null) _rt.localScale = Vector3.one;
        }

        public bool ConsumeHoldRepeatSuppressClick()
        {
            if (!_didRepeatSinceDown) return false;
            _didRepeatSinceDown = false;
            return true;
        }

        bool IsInteractive => _selectable == null || _selectable.IsInteractable();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractive) return;
            _pressed = true;
            _repeating = false;
            _didRepeatSinceDown = false;
            _holdTimer = 0f;
            _repeatTimer = 0f;
            ComicUiTween.ScaleTo(_rt, new Vector3(0.92f, 0.92f, 1f), 0.07f, ComicEase.OutQuad);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed) return;
            _pressed = false;
            ComicUiTween.ScaleTo(_rt, Vector3.one, 0.16f, ComicEase.OutBack);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_pressed) return;
            _pressed = false;
            _repeating = false;
            ComicUiTween.ScaleTo(_rt, Vector3.one, 0.12f, ComicEase.OutQuad);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInteractive) return;
            if (_repeating)
            {
                _repeating = false;
                return;
            }
            TriggerFeedback();
        }

        void Update()
        {
            if (!holdRepeat || !_pressed || !IsInteractive || onHoldRepeatAction == null) return;
            float dt = Time.unscaledDeltaTime;
            if (!_repeating)
            {
                _holdTimer += dt;
                if (_holdTimer >= holdDelay)
                {
                    _repeating = true;
                    _repeatTimer = 0f;
                    FireRepeatStep();
                }
            }
            else
            {
                _repeatTimer += dt;
                if (_repeatTimer >= repeatInterval)
                {
                    _repeatTimer -= repeatInterval;
                    FireRepeatStep();
                }
            }
        }

        void FireRepeatStep()
        {
            _didRepeatSinceDown = true;
            if (_rt != null)
            {
                _rt.localScale = new Vector3(0.94f, 0.94f, 1f);
                ComicUiTween.ScaleTo(_rt, Vector3.one, 0.08f, ComicEase.OutQuad);
            }
            TriggerFeedback();
            onHoldRepeatAction?.Invoke();
        }

        void TriggerFeedback()
        {
            if (playSfx) ForestAudioManager.Play(clickSfx, 0.85f);
            if (lightHaptic) TryWxLightHaptic();
        }

        static float _lastHapticAt = -1f;
        public static void TryWxLightHaptic()
        {
            if (ForestAudioManager.HapticMuted) return;
            float now = Time.unscaledTime;
            if (now - _lastHapticAt < 0.06f) return;
            _lastHapticAt = now;
#if !UNITY_EDITOR && (UNITY_WEBGL || PLATFORM_WEIXINMINIGAME || WEIXINMINIGAME || UNITY_MINIGAME)
            try
            {
                WeChatWASM.WX.VibrateShort(new WeChatWASM.VibrateShortOption { type = "light" });
            }
            catch { }
#endif
        }
    }
}
