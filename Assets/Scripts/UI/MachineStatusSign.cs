using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    internal readonly struct MachineStatus
    {
        internal readonly string Name, Action, State, Detail;
        internal readonly Color Accent;
        internal readonly float Progress;
        internal static readonly Color Warning = new Color32(255, 164, 129, 255);
        internal static string Quantity(double amount) => new BigDouble(amount).Format(1);

        internal MachineStatus(string name, string action, string state, string detail, Color accent, float progress = -1f)
        {
            Name = name;
            Action = action;
            State = state;
            Detail = detail;
            Accent = accent;
            Progress = progress;
        }
    }

    // Project the station's anchor onto the Game view after the player camera has moved.
    // Nearby installations share one sign so their labels never cover each other.
    [DefaultExecutionOrder(2000)]
    public sealed class MachineStatusSign : MonoBehaviour
    {
        private sealed class Station
        {
            internal Transform Machine;
            internal Vector3 Anchor;
            internal Func<MachineStatus> Read;
        }

        private static MachineStatusSign _instance;
        private readonly List<Station> _stations = new();
        private Station _current;
        private Transform _hudRelay;
        private bool _compact;
        private Camera _camera;
        private Canvas _canvas;
        private RectTransform _panel, _fill;
        private Image _meter, _meterFill;
        private TMP_Text _title, _action, _state, _detail;
        private float _nextRefresh;

        internal static void SetHudRelay(Transform machine)
        {
            if (_instance) _instance._hudRelay = machine;
        }

        internal static void Register(Transform machine, Vector3 anchor, Func<MachineStatus> read)
        {
            if (!_instance)
            {
                var overlay = new GameObject("Stare utilaj", typeof(RectTransform), typeof(Canvas));
                _instance = overlay.AddComponent<MachineStatusSign>();
                _instance.Build();
            }
            _instance._stations.Add(new Station { Machine = machine, Anchor = anchor, Read = read });
        }

        private void Build()
        {
            _canvas = GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = -20;
            _canvas.enabled = false;
            var card = WorkshopMenuWindow.CreateBox(transform, "Plăcuță", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.zero, new Vector2(214f, 68f), WorkshopUI.Ink);
            _panel = (RectTransform)card.transform;
            var surface = card.GetComponent<Image>();
            WorkshopUI.Round(surface);
            surface.raycastTarget = false;
            _title = Line("Utilaj", 14f, 5f, 23f, TextAlignmentOptions.Left);
            _title.fontStyle = FontStyles.Bold;
            _action = Line("Comandă", 12f, 5f, 23f, TextAlignmentOptions.Right);
            _action.color = WorkshopUI.Honey;
            _state = Line("Stare", 15f, 23f, 42f, TextAlignmentOptions.Left);
            _state.fontStyle = FontStyles.Bold;
            _detail = Line("Detalii", 13f, 42f, 59f, TextAlignmentOptions.Left);
            _detail.color = WorkshopUI.Muted;
            _meter = WorkshopMenuWindow.CreateBox(_panel, "Indicator", Vector2.zero, Vector2.right,
                new Vector2(.5f, 0), new Vector2(0, 5f), new Vector2(-20f, 3f), WorkshopUI.Raised).GetComponent<Image>();
            _meterFill = WorkshopMenuWindow.CreateBox(_meter.transform, "Nivel", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, Vector2.zero, WorkshopUI.Honey).GetComponent<Image>();
            _meter.raycastTarget = _meterFill.raycastTarget = false;
            _fill = _meterFill.rectTransform;
        }

        private TMP_Text Line(string name, float size, float top, float bottom, TextAlignmentOptions align)
        {
            var label = WorkshopMenuWindow.CreateText(_panel, name, "", size, align);
            WorkshopMenuWindow.SetRect(label.rectTransform, Vector2.up, Vector2.one,
                new Vector2(10f, -bottom), new Vector2(-10f, -top));
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            label.enableAutoSizing = true;
            label.fontSizeMin = size - 2f;
            label.fontSizeMax = size;
            return label;
        }

        private void LateUpdate()
        {
            var player = PlayerSuck.LocalInstance;
            if (!_camera || !_camera.isActiveAndEnabled) _camera = Camera.main;
            Station nearest = null;
            Vector3 screenPoint = default;
            float best = float.MaxValue;
            bool visible = player && _camera && !WorkshopUI.MenuOpen;
            for (int i = _stations.Count - 1; i >= 0; i--)
            {
                var station = _stations[i];
                if (!station.Machine) { _stations.RemoveAt(i); continue; }
                if (!visible || !station.Machine.gameObject.activeInHierarchy) continue;
                Vector3 delta = player.transform.position - station.Machine.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 12f * 12f) continue;
                float distance = delta.magnitude - (station == _current ? .45f : 0f);
                if (distance >= best) continue;
                Vector3 point = _camera.WorldToScreenPoint(station.Machine.TransformPoint(station.Anchor));
                if (point.z <= 0f || !_camera.pixelRect.Contains(new Vector2(point.x, point.y))) continue;
                nearest = station;
                screenPoint = point;
                best = distance;
            }

            _canvas.enabled = nearest != null;
            if (nearest == null) { _current = null; return; }
            bool compact = nearest.Machine == _hudRelay;
            bool layoutChanged = compact != _compact;
            if (layoutChanged)
            {
                _compact = compact;
                _state.gameObject.SetActive(!compact);
                _detail.gameObject.SetActive(!compact);
                _panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, compact ? 28f : 68f);
            }
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 1350f, Screen.height / 800f), .85f, 1.5f);
            _canvas.scaleFactor = scale;
            Vector2 size = _panel.sizeDelta * scale;
            // Place the sign beside the machine; mirror it near the right screen edge.
            float x = screenPoint.x + 8f + size.x <= Screen.width - 6f
                ? screenPoint.x + 8f : screenPoint.x - size.x - 8f;
            _panel.anchoredPosition = new Vector2(Mathf.Clamp(x, 6f, Mathf.Max(6f, Screen.width - size.x - 6f)),
                Mathf.Clamp(screenPoint.y, 6f, Mathf.Max(6f, Screen.height - size.y - 6f))) / scale;
            if (nearest == _current && !layoutChanged && Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + .2f;
            _current = nearest;
            var data = nearest.Read();
            _title.text = data.Name;
            _action.text = data.Action;
            float actionWidth = string.IsNullOrEmpty(data.Action) ? 0f : Mathf.Ceil(_action.GetPreferredValues(data.Action).x);
            _action.rectTransform.anchorMin = Vector2.one;
            _action.rectTransform.offsetMin = new Vector2(-10f - actionWidth, -23f);
            _title.rectTransform.offsetMax = new Vector2(-10f - actionWidth - (actionWidth > 0f ? 6f : 0f), -5f);
            _state.text = data.State;
            _state.color = data.Accent;
            _detail.text = data.Detail;
            _meter.gameObject.SetActive(!compact && data.Progress >= 0f);
            _meterFill.color = data.Accent;
            _fill.anchorMax = new Vector2(Mathf.Clamp01(data.Progress), 1f);
        }
    }
}
