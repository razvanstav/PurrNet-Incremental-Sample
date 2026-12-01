using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    internal sealed class WorkshopPartIcon : MonoBehaviour
    {
        private static Texture2D _atlas;
        private float _pulseTime;
        private const float Duration = .28f;

        internal static WorkshopPartIcon Add(Transform parent, int tile, Vector2 position, float size)
        {
            if (!_atlas) _atlas = Resources.Load<Texture2D>("WorkshopParts");
            var go = new GameObject("Piesă ilustrată", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<RawImage>();
            image.texture = _atlas;
            image.raycastTarget = false;
            image.uvRect = new Rect((tile % 5) * .2f, (4 - tile / 5) * .2f, .2f, .2f);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;
            var motion = go.AddComponent<WorkshopPartIcon>();
            motion.enabled = false;
            return motion;
        }

        internal void Purchased()
        {
            if (WorkshopUI.ReducedMotion) return;
            _pulseTime = 0f;
            enabled = true;
        }

        private void Update()
        {
            _pulseTime += Time.unscaledDeltaTime;
            if (_pulseTime >= Duration || WorkshopUI.ReducedMotion) { enabled = false; return; }
            float t = _pulseTime / Duration;
            float pulse = Mathf.Sin(t * Mathf.PI) * (1f - t);
            transform.localScale = Vector3.one * (1f + .115f * pulse);
            transform.localRotation = Quaternion.Euler(0, 0, -6f * pulse);
        }

        private void OnDisable()
        {
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
        }
    }
}
