using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    // The text asset doubles as the handbook players can share outside of the game.
    internal sealed class ExpeditionGuideView : MonoBehaviour
    {
        private static readonly Vector2 TopLeft = Vector2.up;
        private const float RowHeight = 42f;
        private readonly List<(string title, string body, Button button)> _pages = new();
        private ScrollRect _index, _reader;
        private GuideLevelLookup _levels;
        private TMP_Text _title, _body, _position;
        private Button _previous, _next, _back;
        private int _selected;

        internal static ExpeditionGuideView Create(Transform window, Action close)
        {
            var panel = CreateBox(window, "Legenda jocului", TopLeft, TopLeft, TopLeft,
                new Vector2(16, -70), new Vector2(1188, 564), WorkshopUI.Panel);
            WorkshopUI.Round(panel.GetComponent<Image>());
            var guide = panel.AddComponent<ExpeditionGuideView>();
            guide.Build(close);
            return guide;
        }

        private void Build(Action close)
        {
            var contents = CreateBox(transform, "Cuprins", TopLeft, TopLeft, TopLeft, new Vector2(12,-12),
                new Vector2(311,540), WorkshopUI.Ink);
            WorkshopUI.Round(contents.GetComponent<Image>());
            Label(contents.transform, "Cuprins", 16, 10, 274, 38, 24, WorkshopUI.Cream, true);
            _index = ScrollArea(contents.transform, "Capitole", 10, 60, 292, 466);
            _back = ButtonAt(transform, "Înapoi la hartă", 993, 12, 179, 38, () => close());
            _title = Label(transform, "", 355, 14, 622, 46, 28, WorkshopUI.Honey, true);
            _reader = ScrollArea(transform, "Textul paginii", 355, 77, 809, 417);
            _body = CreateText(_reader.content, "Text", "", 21f, TextAlignmentOptions.TopLeft);
            Stretch(_body.rectTransform, 0, 0, -12, 0);
            _body.lineSpacing = 6f;
            _previous = ButtonAt(transform, "Anterior", 355, 509, 148, 39, () => SelectPage(_selected - 1));
            _next = ButtonAt(transform, "Următor", 1015, 509, 149, 39, () => SelectPage(_selected + 1));
            _position = Label(transform, "", 520, 509, 477, 39, 16, WorkshopUI.Muted);
            _position.alignment = TextAlignmentOptions.Center;

            var manual = Resources.Load<TextAsset>("LegendaJocului");
            if (manual)
            {
                var sections = Regex.Split(manual.text.Replace("\r", ""), @"(?m)^## ");
                for (int i = 1; i < sections.Length; i++)
                {
                    int newline = sections[i].IndexOf('\n');
                    if (newline < 1) continue;
                    string title = sections[i].Substring(0, newline).Trim();
                    string body = Regex.Replace(sections[i].Substring(newline + 1).Trim(), @"\*\*(.+?)\*\*", "<b>$1</b>");
                    int index = _pages.Count;
                    var item = ButtonAt(_index.content, title, 0, index * RowHeight, 266, RowHeight - 4,
                        () => SelectPage(index));
                    var text = item.GetComponentInChildren<TMP_Text>();
                    text.alignment = TextAlignmentOptions.MidlineLeft;
                    Stretch(text.rectTransform, 10, 1, -6, -1);
                    _pages.Add((title, body, item));
                }
            }
            _index.content.sizeDelta = new Vector2(0, _pages.Count * RowHeight);
        }

        internal void Open()
        {
            gameObject.SetActive(true);
            SelectPage(_selected);
            _back.Select();
        }

        private void SelectPage(int index)
        {
            if (index < 0 || index >= _pages.Count) return;
            SetSelectedStyle(_pages[_selected].button, false);
            _selected = index;
            var page = _pages[index];
            SetSelectedStyle(page.button, true);
            _title.text = page.title;
            _body.text = page.body;
            _position.text = $"{index + 1} / {_pages.Count}";
            _previous.interactable = index > 0;
            _next.interactable = index + 1 < _pages.Count;
            bool showLevels = page.title == "Fișa fiecărui nivel";
            if (showLevels && !_levels)
            {
                var area = new GameObject("Fișele pieselor", typeof(RectTransform)).GetComponent<RectTransform>();
                area.SetParent(transform, false);
                var bounds = (RectTransform)_reader.transform;
                area.anchorMin = bounds.anchorMin;
                area.anchorMax = bounds.anchorMax;
                area.pivot = bounds.pivot;
                area.anchoredPosition = bounds.anchoredPosition;
                area.sizeDelta = bounds.sizeDelta;
                _levels = GuideLevelLookup.Create(area);
            }
            if (showLevels) _levels.Open();
            else if (_levels) _levels.gameObject.SetActive(false);
            _reader.gameObject.SetActive(!showLevels);
            Canvas.ForceUpdateCanvases();
            if (!showLevels)
            {
                float height = _body.GetPreferredValues(page.body, _body.rectTransform.rect.width, Mathf.Infinity).y;
                _reader.content.sizeDelta = new Vector2(0, Mathf.Ceil(height) + 10);
                _reader.StopMovement();
                _reader.verticalNormalizedPosition = 1f;
            }
            float visible = _index.viewport.rect.height;
            float range = _index.content.rect.height - visible;
            if (range > 0)
            {
                float current = (1 - _index.verticalNormalizedPosition) * range;
                float top = index * RowHeight;
                float offset = Mathf.Clamp(current, top + RowHeight - visible, top);
                _index.StopMovement();
                _index.verticalNormalizedPosition = 1 - Mathf.Clamp01(offset / range);
            }
        }

        private static void SetSelectedStyle(Button b, bool selected)
        {
            b.image.color = selected ? WorkshopUI.Honey : WorkshopUI.Raised;
            b.GetComponentInChildren<TMP_Text>().color = selected ? WorkshopUI.Ink : WorkshopUI.Cream;
        }

        private static TMP_Text Label(Transform parent, string text, float x, float y, float w, float h,
            float size, Color color, bool bold = false)
        {
            var t = CreateText(parent, "Titlu", text, size, TextAlignmentOptions.MidlineLeft);
            SetRect(t.rectTransform, TopLeft, TopLeft, new Vector2(x, -y-h), new Vector2(x+w, -y));
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.color = color;
            return t;
        }

        private static Button ButtonAt(Transform parent, string text, float x, float y, float w, float h,
            UnityEngine.Events.UnityAction click)
        {
            var b = CreateButton(parent, text, text, TopLeft, TopLeft, TopLeft, new Vector2(x,-y),
                new Vector2(w,h), WorkshopUI.Raised, out _);
            b.onClick.AddListener(click);
            return b;
        }

        private static ScrollRect ScrollArea(Transform parent, string name, float x, float y, float w, float h)
        {
            var area = CreateBox(parent, name, TopLeft, TopLeft, TopLeft, new Vector2(x,-y),
                new Vector2(w,h), Color.clear);
            var scroll = area.AddComponent<ScrollRect>();
            var mask = new GameObject("Zonă vizibilă", typeof(RectTransform), typeof(RectMask2D));
            var viewport = (RectTransform)mask.transform;
            viewport.SetParent(area.transform, false);
            Stretch(viewport, 0, 0, -16, 0);
            var content = new GameObject("Conținut", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = TopLeft;
            content.anchorMax = Vector2.one;
            content.pivot = TopLeft;
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 34;
            var rail = CreateBox(area.transform, "Derulare", Vector2.right, Vector2.one, Vector2.right,
                Vector2.zero, new Vector2(12,0), WorkshopUI.Raised);
            var handle = CreateBox(rail.transform, "Mâner", Vector2.zero, Vector2.one, TopLeft,
                Vector2.zero, Vector2.zero, WorkshopUI.Mint);
            var bar = rail.AddComponent<Scrollbar>();
            bar.targetGraphic = handle.GetComponent<Image>();
            bar.handleRect = (RectTransform)handle.transform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }
    }
}
