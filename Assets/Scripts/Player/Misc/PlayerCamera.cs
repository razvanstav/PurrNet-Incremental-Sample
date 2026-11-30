using PurrNet;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    public class PlayerCamera : PlayerIdentity<PlayerCamera>
    {
        [Header("Base Deposit FOV")]
        [SerializeField] private float _zoomFov = 52f;
        [SerializeField] private float _fovZoomTime = 2f;
        [SerializeField] private AnimationCurve _fovZoomCurve;
        [SerializeField] private float _fovReverseZoomTime = 0.65f;
        [SerializeField] private AnimationCurve _fovZoomOutCurve;

        [Header("User Scroll Zoom")]
        [SerializeField] private float _minZoomScale = 0.6f;
        [SerializeField] private float _maxZoomScale = 3.2f;
        [SerializeField] private float _zoomStepPerScroll = 0.14f;
        [SerializeField] private float _zoomSmoothSpeed = 10f;

        private CinemachineCamera _camera;
        private CinemachineFollow _follow;
        private Vector3 _baseFollowOffset = new(0f, 20f, -10f);

        private float _defaultFov;
        private float _targetZoomScale = 1f;
        private float _currentZoomScale = 1f;
        private float _shakeTimeLeft;
        private float _shakeDuration = 0.15f;
        private float _shakeIntensity;

        private bool _zooming;
        private float _zoomInTime;
        private float _zoomOutTime;
        private float _zoomOutStartFov;

        private void Awake()
        {
            if (!TryGetComponent(out _camera))
            {
                Debug.LogError($"Failed to get player camera!", this);
                return;
            }

            _defaultFov = _camera.Lens.FieldOfView;
            _zoomOutStartFov = _defaultFov;
            _zoomOutTime = _fovReverseZoomTime;

            if (TryGetComponent(out _follow) && _follow.FollowOffset.sqrMagnitude > 0.01f)
                _baseFollowOffset = _follow.FollowOffset;

            float savedZoom = PlayerPrefs.GetFloat("Setting_DefaultZoomScale", 1f);
            _targetZoomScale = Mathf.Clamp(savedZoom, _minZoomScale, _maxZoomScale);
            _currentZoomScale = _targetZoomScale;
            if (_follow != null)
                _follow.FollowOffset = _baseFollowOffset * _currentZoomScale;
        }

        public void SetZoomScale(float scale)
        {
            _targetZoomScale = Mathf.Clamp(scale, _minZoomScale, _maxZoomScale);
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (_camera != null)
            {
                _camera.Priority.Enabled = true;
                _camera.Priority.Value = isOwner ? 10 : 0;
            }

            if (isServer)
            {
                if (InstanceHandler.TryGetInstance(out ResourceSpawner resourceSpawner))
                    resourceSpawner.RegisterPlayer(transform);
            }
        }

        protected override void OnDespawned()
        {
            base.OnDespawned();

            if (InstanceHandler.TryGetInstance(out ResourceSpawner resourceSpawner))
                resourceSpawner.UnregisterPlayer(transform);
        }

        private void Update()
        {
            if (isOwner)
                UpdateUserZoom();

            if (_camera == null)
                return;

            if (_zooming)
            {
                _zoomInTime += Time.deltaTime;
                var step = _fovZoomTime > 0f ? Mathf.Clamp01(_zoomInTime / _fovZoomTime) : 1f;
                var eval = _fovZoomCurve != null && _fovZoomCurve.length > 0 ? _fovZoomCurve.Evaluate(step) : step;
                _camera.Lens.FieldOfView = Mathf.Lerp(_defaultFov, _zoomFov, eval);
                return;
            }

            if (_zoomOutTime < _fovReverseZoomTime)
            {
                _zoomOutTime += Time.deltaTime;
                var step = _fovReverseZoomTime > 0f ? Mathf.Clamp01(_zoomOutTime / _fovReverseZoomTime) : 1f;
                var eval = _fovZoomOutCurve != null && _fovZoomOutCurve.length > 0 ? _fovZoomOutCurve.Evaluate(step) : step;
                _camera.Lens.FieldOfView = Mathf.Lerp(_zoomOutStartFov, _defaultFov, eval);
            }
        }

        private void UpdateUserZoom()
        {
            if (_follow == null)
                return;

            bool menuOpen = CoreVictoryUI.BlocksGameInput || (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                            (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen) ||
                            (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen);

            if (!menuOpen)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        float notch = Mathf.Abs(scrollY) >= 10f ? scrollY / 120f : scrollY;
                        notch = Mathf.Clamp(notch, -2.5f, 2.5f);
                        _targetZoomScale = Mathf.Clamp(_targetZoomScale - notch * _zoomStepPerScroll, _minZoomScale, _maxZoomScale);
                    }
                }

                var kb = Keyboard.current;
                if (kb != null)
                {
                    float keyDelta = 0f;
                    if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) keyDelta -= 1.2f * Time.unscaledDeltaTime;
                    if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) keyDelta += 1.2f * Time.unscaledDeltaTime;
                    if (Mathf.Abs(keyDelta) > 0.0001f)
                        _targetZoomScale = Mathf.Clamp(_targetZoomScale + keyDelta, _minZoomScale, _maxZoomScale);
                }
            }

            float lerpT = 1f - Mathf.Exp(-_zoomSmoothSpeed * Time.unscaledDeltaTime);
            _currentZoomScale = Mathf.Lerp(_currentZoomScale, _targetZoomScale, lerpT);

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimeLeft > 0f)
            {
                _shakeTimeLeft = Mathf.Max(0f, _shakeTimeLeft - Time.unscaledDeltaTime);
                float damper = _shakeDuration > 0.001f ? (_shakeTimeLeft / _shakeDuration) : 0f;
                float amp = _shakeIntensity * damper * damper;
                float t = Time.unscaledTime * 55f;
                shakeOffset = new Vector3(
                    Mathf.Sin(t * 1.13f) * amp,
                    Mathf.Cos(t * 1.47f) * amp * 0.45f,
                    Mathf.Sin(t * 0.89f + 1.3f) * amp);
            }

            _follow.FollowOffset = _baseFollowOffset * _currentZoomScale + shakeOffset;
        }

        public static void TriggerShake(float intensity, float duration = 0.16f)
        {
            if (TryGetLocal(out var cam))
                cam.AddShake(intensity, duration);
        }

        public void AddShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;
            if (intensity >= _shakeIntensity || _shakeTimeLeft <= 0.02f)
            {
                _shakeIntensity = Mathf.Clamp(intensity, 0.02f, 1.2f);
                _shakeDuration = Mathf.Clamp(duration, 0.05f, 0.6f);
                _shakeTimeLeft = _shakeDuration;
            }
        }

        public void StartZoom()
        {
            _zooming = true;
            _zoomInTime = 0;
        }

        public void StopZoom()
        {
            _zooming = false;
            _zoomOutStartFov = _camera != null ? _camera.Lens.FieldOfView : _defaultFov;
            _zoomOutTime = 0;
        }
    }
}
