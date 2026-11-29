using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Pooled lightweight 3D floating combat/economy popups ("+24 Cr", "MĂCINARE CRITICĂ!", "SILOZ PLIN!").
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        public static FloatingTextManager Instance { get; private set; }

        private struct ActivePopup
        {
            public Transform Transform;
            public TextMeshPro Text;
            public Vector3 Velocity;
            public float Elapsed;
            public float Duration;
            public Color BaseColor;
            public float BaseScale;
        }

        private readonly Queue<TextMeshPro> _pool = new();
        private readonly List<ActivePopup> _active = new();
        private TMP_FontAsset _cachedFont;
        private Camera _mainCam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveFont();
            for (int i = 0; i < 24; i++)
                _pool.Enqueue(CreateInstance());
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void ResolveFont()
        {
            var anyTmp = FindFirstObjectByType<TMP_Text>();
            if (anyTmp != null && anyTmp.font != null)
                _cachedFont = anyTmp.font;
        }

        private TextMeshPro CreateInstance()
        {
            var go = new GameObject("FloatingPopup3D");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            if (_cachedFont != null)
                tmp.font = _cachedFont;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 4.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.sortingOrder = 50;
            go.SetActive(false);
            return tmp;
        }

        public static void Spawn(Vector3 worldPos, string message, Color color, float scale = 1f, float duration = 1.05f)
        {
            if (Instance == null) return;
            Instance.SpawnInternal(worldPos, message, color, scale, duration);
        }

        private void SpawnInternal(Vector3 worldPos, string message, Color color, float scale, float duration)
        {
            // Cap simultaneous active popups to keep screen crisp and 120+ FPS
            if (_active.Count >= 40)
                return;

            var tmp = _pool.Count > 0 ? _pool.Dequeue() : CreateInstance();
            var tr = tmp.transform;
            Vector3 jitter = new(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.25f), Random.Range(-0.35f, 0.35f));
            tr.position = worldPos + jitter;
            tr.localScale = Vector3.one * (scale * 0.5f);

            tmp.text = message;
            tmp.color = color;
            tmp.gameObject.SetActive(true);

            _active.Add(new ActivePopup
            {
                Transform = tr,
                Text = tmp,
                Velocity = new Vector3(Random.Range(-0.4f, 0.4f), 2.1f, Random.Range(-0.2f, 0.2f)),
                Elapsed = 0f,
                Duration = Mathf.Max(0.3f, duration),
                BaseColor = color,
                BaseScale = scale
            });
        }

        private void LateUpdate()
        {
            if (_active.Count == 0) return;

            if (_mainCam == null)
                _mainCam = Camera.main;

            Quaternion camRot = _mainCam != null ? _mainCam.transform.rotation : Quaternion.identity;
            float dt = Time.deltaTime;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                p.Elapsed += dt;
                if (p.Elapsed >= p.Duration || p.Transform == null)
                {
                    if (p.Text != null)
                    {
                        p.Text.gameObject.SetActive(false);
                        _pool.Enqueue(p.Text);
                    }
                    _active.RemoveAt(i);
                    continue;
                }

                float t = p.Elapsed / p.Duration;
                p.Transform.position += p.Velocity * dt;
                p.Velocity.y = Mathf.Lerp(p.Velocity.y, 0.5f, dt * 3f);
                p.Transform.rotation = camRot;

                // Snappy pop-in scale in first 18%, smooth settle after
                float pop = t < 0.18f ? Mathf.Lerp(0.55f, 1.18f, t / 0.18f) : Mathf.Lerp(1.18f, 0.92f, (t - 0.18f) / 0.82f);
                p.Transform.localScale = Vector3.one * (p.BaseScale * pop);

                float alpha = t > 0.65f ? 1f - ((t - 0.65f) / 0.35f) : 1f;
                var c = p.BaseColor;
                c.a = alpha;
                p.Text.color = c;

                _active[i] = p;
            }
        }
    }
}
