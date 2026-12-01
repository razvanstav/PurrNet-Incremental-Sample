using System;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public sealed class WorkshopMenuWindow : MonoBehaviour
    {
        internal enum Page { Shop, Lab, Settings, Map }

        private Button _closeButton;
        private RectTransform _focusLine;
        private CanvasGroup _surface;
        private float _openedAt;

        private void OnEnable()
        {
            Fit();
            _openedAt = Time.unscaledTime;
            if (!_surface && !TryGetComponent(out _surface)) _surface = gameObject.AddComponent<CanvasGroup>();
            _surface.alpha = WorkshopUI.ReducedMotion ? 1f : .8f;
            if (_closeButton && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
        }

        private void LateUpdate()
        {
            if (_surface && _surface.alpha < 1f)
                _surface.alpha = WorkshopUI.ReducedMotion ? 1f : Mathf.SmoothStep(.8f, 1f, (Time.unscaledTime - _openedAt) / .16f);
            if (!_focusLine) return;
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            bool inside = selected && selected.transform.IsChildOf(transform) &&
                          selected.TryGetComponent<Button>(out var button) && button.IsInteractable();
            if (inside && _focusLine.parent != selected.transform)
                _focusLine.SetParent(selected.transform, false);
            if (_focusLine.gameObject.activeSelf != inside)
                _focusLine.gameObject.SetActive(inside);
        }

        private void OnDisable()
        {
            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (selected && selected.transform.IsChildOf(transform) && !events.alreadySelecting)
                events.SetSelectedGameObject(null);
        }

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (transform.parent is not RectTransform parent) return;
            var window = (RectTransform)transform;
            float scale = Mathf.Min(1.38f, (parent.rect.width - 32f) / window.rect.width,
                (parent.rect.height - 32f) / window.rect.height);
            if (scale > 0f) window.localScale = Vector3.one * scale;
        }

        internal static GameObject CreateWindow(Transform root, Page current, Action close, out GameObject header)
        {
            var center = new Vector2(.5f, .5f);
            var window = CreateBox(root, "Window", center, center, center, Vector2.zero,
                new Vector2(1220f, 650f), WorkshopUI.Ink);
            WorkshopUI.Round(window.GetComponent<Image>());
            var layout = window.AddComponent<WorkshopMenuWindow>();

            header = CreateBox(window.transform, "Header", Vector2.up, Vector2.one, new Vector2(.5f, 1f),
                new Vector2(0f, -8f), new Vector2(-16f, 48f), WorkshopUI.Panel);
            WorkshopUI.Round(header.GetComponent<Image>());
            AddTab(header.transform, "Magazin", "Tab", 6f, 145f, current == Page.Shop, () =>
            {
                if (InstanceHandler.TryGetInstance(out UpgradeShopView shop)) shop.Show();
            });
            AddTab(header.transform, "Laborator", "R", 156f, 151f, current == Page.Lab, () => ResearchAndPrestigeUI.Instance?.Show());
            AddTab(header.transform, "Setări", "O", 312f, 122f, current == Page.Settings, () => SettingsModalUI.Instance?.Show());
            AddTab(header.transform, "Hartă", "K", 439f, 106f, current == Page.Map, () => MissionMapUI.Instance?.Show());
            var right = new Vector2(1f, .5f);
            var closeButton = CreateButton(header.transform, "CloseBtn", "×", right, right, right,
                new Vector2(-6f, 0f), new Vector2(38f, 36f), WorkshopUI.Raised, out var cross);
            cross.fontSize = 24f;
            closeButton.onClick.AddListener(() => close());
            layout._closeButton = closeButton;
            var line = CreateBox(closeButton.transform, "Focus", Vector2.zero, Vector2.right,
                new Vector2(.5f, 0f), new Vector2(0f, 2f), new Vector2(-14f, 2f), WorkshopUI.Honey);
            line.GetComponent<Image>().raycastTarget = false;
            layout._focusLine = (RectTransform)line.transform;
            return window;
        }

        private static void AddTab(Transform header, string title, string key, float left, float width,
            bool active, Action open)
        {
            var anchor = new Vector2(0f, .5f);
            var tab = CreateBox(header, title, anchor, anchor, anchor, new Vector2(left, 0f),
                new Vector2(width, 36f), active ? WorkshopUI.Honey : WorkshopUI.Panel);
            WorkshopUI.Round(tab.GetComponent<Image>());
            if (!active)
            {
                var button = tab.AddComponent<Button>();
                button.onClick.AddListener(() => open());
            }
            var label = CreateText(tab.transform, "Label", title, 19f, TextAlignmentOptions.Left);
            label.color = active ? WorkshopUI.Ink : WorkshopUI.Cream;
            label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            Stretch(label.rectTransform, 12f, 0f, -30f, 0f);
            var shortcut = CreateText(tab.transform, "Shortcut", key, 13f, TextAlignmentOptions.Right);
            shortcut.color = active ? WorkshopUI.Ink : WorkshopUI.Muted;
            Stretch(shortcut.rectTransform, 0f, 0f, -12f, 0f);
        }

        internal static GameObject CreateBox(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            return go;
        }

        internal static Button CreateButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax,
            Vector2 pivot, Vector2 pos, Vector2 size, Color bg, out TMP_Text labelTxt)
        {
            var go = CreateBox(parent, name, aMin, aMax, pivot, pos, size, bg);
            WorkshopUI.Round(go.GetComponent<Image>());
            var btn = go.AddComponent<Button>();
            labelTxt = CreateText(go.transform, "Label", label, 16f, TextAlignmentOptions.Center);
            Stretch(labelTxt.rectTransform, 6f, 1f, -6f, -1f);
            return btn;
        }

        internal static TMP_Text CreateText(Transform parent, string name, string content, float fontSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            if (WorkshopUI.BodyFont) label.font = WorkshopUI.BodyFont;
            label.fontSize = fontSize;
            label.text = content;
            label.alignment = align;
            label.color = WorkshopUI.Cream;
            label.raycastTarget = false;
            return label;
        }

        internal static void Stretch(RectTransform rt, float left, float bottom, float right, float top) =>
            SetRect(rt, Vector2.zero, Vector2.one, new Vector2(left, bottom), new Vector2(right, top));

        internal static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
