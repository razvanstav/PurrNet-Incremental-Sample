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
        private static readonly Color Ink = new(.055f, .079f, .099f);
        private static readonly Color Mint = new(.49f, .92f, .72f);
        private static readonly Color[] RingColors =
        {
            new(.44f, .76f, .47f), new(.87f, .55f, .33f), new(.94f, .77f, .41f),
            new(.43f, .80f, .87f), new(.90f, .46f, .35f), new(.71f, .57f, .88f)
        };
        private static CoreVictoryUI _current;
        private static int _closedFrame = -1;

        private CanvasGroup _visibility;
        private RectTransform _panel;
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
            root.GetComponent<Image>().color = new Color(.035f, .057f, .074f, .70f);
            _current = root.AddComponent<CoreVictoryUI>();
            _current.Build(canvas.GetComponentInChildren<TMP_Text>(true)?.font);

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
            _font = font;
            _openedFrame = Time.frameCount;
            _openedAt = Time.unscaledTime;
            _visibility = GetComponent<CanvasGroup>();
            _visibility.alpha = 0f;
            _panel = Box(transform, "VictoryPanel", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero,
                new Vector2(792f, 420f), new Color(.059f, .087f, .11f, .99f)).rectTransform;
            OnRectTransformDimensionsChange();
            Box(_panel, "TopEdge", new Vector2(0, 1), Vector2.one, new Vector2(0, -1.5f),
                new Vector2(0, 3f), Mint);
            Box(_panel, "Footer", Vector2.zero, Vector2.right, new Vector2(0, 51f),
                new Vector2(0, 102f), new Color(.037f, .063f, .083f));

            DrawSeed(_panel);
            Label(_panel, "VictoryTitle", "PLANETĂ STABILIZATĂ", 46f, 149f, Mint, true)
                .characterSpacing = 2.4f;
            Label(_panel, "VictoryMessage",
                "Sămânța Colosului a prins viață.\nRețeaua construită de tine a adus ultimul fragment acasă.",
                24f, 221f, new Color(.85f, .91f, .92f), false);

            var footer = Box(_panel, "ContinueButton", new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(0, 57f), new Vector2(316f, 54f), Mint);
            footer.raycastTarget = true;
            _continue = footer.gameObject.AddComponent<Button>();
            _continue.targetGraphic = footer;
            _continue.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(.88f, 1f, .94f),
                selectedColor = new Color(.92f, 1f, .96f),
                pressedColor = new Color(.72f, .85f, .77f),
                disabledColor = new Color(.55f, .65f, .60f),
                colorMultiplier = 1f,
                fadeDuration = .12f
            };
            _continue.onClick.AddListener(RequestDismiss);
            var action = Label(footer.transform, "ButtonText", "Continuă explorarea", 24f, 0f, Ink, true);
            SetRect(action.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var shortcut = Label(_panel, "KeyboardHint", "Enter  /  Esc", 14f, 399f,
                new Color(.60f, .72f, .75f), false);
            shortcut.characterSpacing = 1f;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_panel) return;
            var canvasBounds = ((RectTransform)transform).rect;
            float scale = Mathf.Min(1f, canvasBounds.width / 830f, canvasBounds.height / 460f);
            _panel.localScale = Vector3.one * Mathf.Max(.1f, scale);
        }

        private void DrawSeed(Transform parent)
        {
            Vector2 top = new(.5f, 1f);
            var orbit = Box(parent, "ConnectingRing", top, top, new Vector2(0, -78f),
                new Vector2(28f, 28f), new Color(.17f, .36f, .31f));
            orbit.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            var seed = Box(parent, "ColossusSeed", top, top, new Vector2(0, -78f),
                new Vector2(13f, 13f), Mint);
            seed.transform.localRotation = Quaternion.Euler(0, 0, 45f);

            for (int i = 0; i < RingColors.Length; i++)
            {
                float angle = (i * 60f + 30f) * Mathf.Deg2Rad;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                var facet = Box(parent, "RingFacet", top, top, new Vector2(0, -78f) + direction * 34f,
                    new Vector2(12f, 4f), RingColors[i]);
                facet.transform.localRotation = Quaternion.Euler(0, 0, i * 60f + 120f);
            }
        }

        private void LateUpdate()
        {
            float reveal = Mathf.Clamp01((Time.unscaledTime - _openedAt) / .20f);
            _visibility.alpha = Mathf.SmoothStep(0f, 1f, reveal);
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

        private TextMeshProUGUI Label(Transform parent, string name, string message, float fontSize, float fromTop,
            Color color, bool bold)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            SetRect(text.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(0, -fromTop),
                new Vector2(-40f, 80f));
            if (_font) text.font = _font;
            text.text = message;
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.alignment = TextAlignmentOptions.Center;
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
