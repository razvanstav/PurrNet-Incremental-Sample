using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public sealed class CoreVictoryUI : MonoBehaviour
    {
        private static readonly Color[] RingColors =
        {
            new(.44f, .76f, .47f), new(.87f, .55f, .33f), new(.94f, .77f, .41f),
            new(.43f, .80f, .87f), new(.90f, .46f, .35f), new(.71f, .57f, .88f)
        };
        private static CoreVictoryUI _current;
        private static int _closedFrame = -1;

        private CanvasGroup _visibility;
        private RectTransform _panel;
        private RectTransform _header, _divider;
        private RawImage _mural;
        private TextMeshProUGUI _title, _message, _shortcut;
        private TMP_FontAsset _font;
        private Button _continue;
        private int _openedFrame;
        private float _openedAt;
        private bool _dismissRequested;

        public static bool IsOpen => _current != null;
        public static bool BlocksGameInput => IsOpen || Time.frameCount == _closedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _current = null;
            _closedFrame = -1;
        }

        public static void Show()
        {
            if (IsOpen) return;
            Canvas canvas = null;
            if (InstanceHandler.TryGetInstance(out HUDView hud))
                canvas = hud.GetComponentInParent<Canvas>();
            if (!canvas) canvas = FindAnyObjectByType<Canvas>();
            if (!canvas) return;

            var root = new GameObject("CoreVictoryOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            root.transform.SetParent(canvas.transform, false);
            root.transform.SetAsLastSibling();
            SetRect((RectTransform)root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.GetComponent<Image>().color = new Color32(16, 24, 21, 194);
            _current = root.AddComponent<CoreVictoryUI>();
            _current.Build(canvas.GetComponentInChildren<TMP_Text>(true)?.font);

            if (MissionMapUI.IsOpen) MissionMapUI.Instance.Hide();
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen) shop.Hide();
            if (ResearchAndPrestigeUI.Instance && ResearchAndPrestigeUI.Instance.IsOpen)
                ResearchAndPrestigeUI.Instance.Hide();
            if (SettingsModalUI.Instance && SettingsModalUI.Instance.IsOpen)
                SettingsModalUI.Instance.Hide();
            PlayerSuck.LocalInstance?.ForceCancelSuck();
            InputManager.Instance?.EnableMenuControls();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(_current._continue.gameObject);
        }

        private void Build(TMP_FontAsset font)
        {
            _font = WorkshopUI.BodyFont ? WorkshopUI.BodyFont : font;
            _openedFrame = Time.frameCount;
            _openedAt = Time.unscaledTime;
            _visibility = GetComponent<CanvasGroup>();
            _visibility.alpha = WorkshopUI.ReducedMotion ? 1f : 0f;
            var surface = Box(transform, "VictoryPanel", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero,
                new Vector2(864f, 546f), WorkshopUI.Panel);
            WorkshopUI.Round(surface);
            surface.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _panel = surface.rectTransform;
            _header = Box(_panel, "VictoryHeader", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                WorkshopUI.Raised).rectTransform;
            var painting = Resources.Load<Texture2D>("VictoryGrove");
            if (painting)
            {
                var art = new GameObject("VictoryGrove", typeof(RectTransform), typeof(RawImage));
                art.transform.SetParent(_header, false);
                _mural = art.GetComponent<RawImage>();
                _mural.texture = painting;
                _mural.raycastTarget = false;
                SetRect(_mural.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            else DrawSeed(_header);
            _divider = Box(_panel, "HeaderEdge", Vector2.zero, Vector2.right, Vector2.zero, Vector2.zero,
                WorkshopUI.Honey).rectTransform;
            _title = Label(_panel, "VictoryTitle", "Colosul a renăscut", 42f, WorkshopUI.Cream, true);
            _message = Label(_panel, "VictoryMessage",
                "Releele tale au adus ultimul fragment acasă. În poiană, sămânța Colosului a prins rădăcini.",
                23f, WorkshopUI.Muted, false);
            var footer = Box(_panel, "ContinueButton", Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(252f, 49f), Color.white);
            WorkshopUI.Round(footer);
            footer.raycastTarget = true;
            _continue = footer.gameObject.AddComponent<Button>();
            _continue.targetGraphic = footer;
            _continue.colors = new ColorBlock
            {
                normalColor = WorkshopUI.Honey,
                highlightedColor = new Color32(255, 226, 160, 255),
                selectedColor = new Color32(255, 220, 147, 255),
                pressedColor = new Color32(224, 172, 87, 255),
                disabledColor = WorkshopUI.Muted,
                colorMultiplier = 1f,
                fadeDuration = WorkshopUI.ReducedMotion ? 0f : .10f
            };
            _continue.onClick.AddListener(RequestDismiss);
            var action = Label(footer.transform, "ButtonText", "Continuă explorarea", 22f, WorkshopUI.Ink, true);
            action.alignment = TextAlignmentOptions.Center;
            SetRect(action.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _shortcut = Label(_panel, "KeyboardHint", "Enter  /  Esc", 16f, WorkshopUI.Muted, false);
            OnRectTransformDimensionsChange();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_shortcut) return;
            Rect bounds = ((RectTransform)transform).rect;
            float scale = Mathf.Clamp(Mathf.Min((bounds.width - 16f) / 300f, (bounds.height - 16f) / 400f), .1f, 1f);
            float width = Mathf.Clamp((bounds.width - 24f) / scale, 300f, 864f);
            float height = Mathf.Clamp((bounds.height - 24f) / scale, 400f, 546f);
            bool narrow = width < 510f;
            float inset = narrow ? 20f : 32f;
            float body = narrow ? 240f : 202f;
            _panel.localScale = Vector3.one * scale;
            _panel.sizeDelta = new Vector2(width, height);
            _header.offsetMin = new Vector2(0, body);
            _header.offsetMax = Vector2.zero;
            SetRect(_divider, Vector2.zero, Vector2.right, Vector2.up * body, new Vector2(0, 2));
            if (_mural)
            {
                float frameAspect = width / (height - body);
                float artAspect = (float)_mural.texture.width / _mural.texture.height;
                float u = Mathf.Min(1f, frameAspect / artAspect);
                float v = Mathf.Min(1f, artAspect / frameAspect);
                _mural.uvRect = new Rect((1f - u) * .45f, (1f - v) * .52f, u, v);
            }
            _title.fontSizeMin = narrow ? 25f : 33f;
            _title.fontSizeMax = narrow ? 32f : 42f;
            SetRect(_title.rectTransform, Vector2.zero, Vector2.right, Vector2.up * (body - 36f),
                new Vector2(-2f * inset, 50f));
            SetRect(_message.rectTransform, Vector2.zero, Vector2.right, Vector2.up * (body - (narrow ? 95f : 88f)),
                new Vector2(-2f * inset, narrow ? 72f : 58f));
            float buttonWidth = Mathf.Min(252f, width - 2f * inset);
            float buttonY = narrow ? 63f : 46f;
            SetRect((RectTransform)_continue.transform, Vector2.zero, Vector2.zero,
                new Vector2(inset + buttonWidth * .5f, buttonY), new Vector2(buttonWidth, 49f));
            _shortcut.alignment = narrow ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            SetRect(_shortcut.rectTransform, Vector2.zero, Vector2.right, Vector2.up * (narrow ? 20f : buttonY),
                new Vector2(-2f * inset, 24f));
        }

        private void DrawSeed(Transform parent)
        {
            Vector2 center = new(.5f, .5f);
            var orbit = Box(parent, "ConnectingRing", center, center, Vector2.zero,
                new Vector2(28f, 28f), new Color(.17f, .36f, .31f));
            orbit.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            var seed = Box(parent, "ColossusSeed", center, center, Vector2.zero,
                new Vector2(13f, 13f), WorkshopUI.Mint);
            seed.transform.localRotation = Quaternion.Euler(0, 0, 45f);

            for (int i = 0; i < RingColors.Length; i++)
            {
                float angle = (i * 60f + 30f) * Mathf.Deg2Rad;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                var facet = Box(parent, "RingFacet", center, center, direction * 34f,
                    new Vector2(12f, 4f), RingColors[i]);
                facet.transform.localRotation = Quaternion.Euler(0, 0, i * 60f + 120f);
            }
        }

        private void LateUpdate()
        {
            if (_visibility.alpha < 1f)
            {
                float reveal = WorkshopUI.ReducedMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - _openedAt) / .20f);
                _visibility.alpha = Mathf.SmoothStep(0f, 1f, reveal);
            }
            var keys = Keyboard.current;
            if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame ||
                keys.escapeKey.wasPressedThisFrame))
                RequestDismiss();
            if (_dismissRequested) Close();
        }

        private void RequestDismiss()
        {
            if (Time.frameCount != _openedFrame) _dismissRequested = true;
        }

        private void Close()
        {
            CoreExpedition.Instance?.AcknowledgeVictory();
            _closedFrame = Time.frameCount;
            _current = null;
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject == _continue.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            InputManager.Instance?.EnableGameControls();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_current == this) _current = null;
        }

        private static Image Box(Transform parent, string name, Vector2 min, Vector2 max, Vector2 position,
            Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            SetRect(image.rectTransform, min, max, position, size);
            return image;
        }

        private TextMeshProUGUI Label(Transform parent, string name, string message, float fontSize, Color color, bool bold)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (_font) text.font = _font;
            text.text = message;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * .78f;
            text.fontSizeMax = fontSize;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.alignment = TextAlignmentOptions.Left;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static void SetRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 position, Vector2 size)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
