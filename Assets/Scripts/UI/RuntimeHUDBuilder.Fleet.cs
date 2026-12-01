using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public partial class RuntimeHUDBuilder
    {
        private enum FleetTab { Drones, Relays, Contract }

        private static readonly CultureInfo FleetNumberCulture = CultureInfo.GetCultureInfo("ro-RO");
        private FleetTab _fleetTab = FleetTab.Contract;
        private RectTransform _fleetTabs;
        private readonly Button[] _fleetButtons = new Button[3];
        private readonly TMP_Text[] _fleetLabels = new TMP_Text[3];
        private TMP_Text _fleetTitle, _fleetDetail, _fleetFootnote;
        private Button _previousRelay, _nextRelay;
        private int _relayIndex;
        private readonly List<int> _localRelayIndices = new();
        private ResourceType _relayRegion;
        private bool _automationAvailable;
        private InputManager _hudCursorOwner;
        private string _lastFleetTitle, _lastFleetDetail, _lastFleetFootnote;
        private float _lastFleetWidth;
        private bool _lastFleetPaging;

        private void RefreshHudCursor(bool showHud)
        {
            bool held = showHud && Keyboard.current != null && Keyboard.current.altKey.isPressed;
            if (held && !_hudCursorOwner)
            {
                _hudCursorOwner = InputManager.Instance;
                if (!_hudCursorOwner) return;
                _hudCursorOwner.EnableMenuControls();
                if (_automationAvailable && EventSystem.current)
                    EventSystem.current.SetSelectedGameObject(_fleetButtons[(int)_fleetTab].gameObject);
            }
            else if (!held && _hudCursorOwner)
            {
                if (showHud) ReleaseHudCursor();
                else _hudCursorOwner = null; // The open menu now owns the pointer.
            }
        }

        private void ReleaseHudCursor()
        {
            if (!_hudCursorOwner) return;
            _hudCursorOwner.EnableGameControls();
            _hudCursorOwner = null;
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject && _overlay &&
                events.currentSelectedGameObject.transform.IsChildOf(_overlay.transform))
                events.SetSelectedGameObject(null);
        }

        private void OnDisable()
        {
            MachineStatusSign.SetHudRelay(null);
            if (!_hudCursorOwner) return;
            if (!WorkshopUI.MenuOpen) ReleaseHudCursor();
            else _hudCursorOwner = null;
        }

        private void BuildFleetHud()
        {
            _fleetTabs = (RectTransform)new GameObject("File", typeof(RectTransform)).transform;
            _fleetTabs.SetParent(_contractRect, false);
            PlaceLine(_fleetTabs, -5f, 35f);
            _fleetTabs.sizeDelta = new Vector2(-14f, 35f);

            AddFleetTab(FleetTab.Drones, "Drone", 0, .28f);
            AddFleetTab(FleetTab.Relays, "Relee active", .28f, .66f);
            AddFleetTab(FleetTab.Contract, "Contract", .66f, 1f);
            for (int i = 0; i < _fleetButtons.Length; i++)
            {
                var button = _fleetButtons[i];
                var nav = button.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnLeft = _fleetButtons[(i + 2) % 3];
                nav.selectOnRight = _fleetButtons[(i + 1) % 3];
                button.navigation = nav;
            }

            _contractText = CreateText(_contractRect, "ContractText", "", 16f, TextAlignmentOptions.Left);
            _fleetTitle = CreateText(_contractRect, "Activitate", "", 18f, TextAlignmentOptions.Left);
            _fleetTitle.fontStyle = FontStyles.Bold;
            _fleetDetail = CreateText(_contractRect, "Detaliu", "", 16f, TextAlignmentOptions.Left);
            _fleetDetail.color = WorkshopUI.Cream;
            _fleetFootnote = CreateText(_contractRect, "Context", "", 15f, TextAlignmentOptions.Left);
            _fleetFootnote.color = WorkshopUI.Muted;

            _previousRelay = RelayPager("Releul precedent", "‹", -68f, -39f, -1);
            _nextRelay = RelayPager("Releul următor", "›", -38f, -9f, 1);
            var relayTab = _fleetButtons[(int)FleetTab.Relays];
            var tabNav = relayTab.navigation;
            tabNav.selectOnDown = _nextRelay;
            relayTab.navigation = tabNav;
            foreach (var button in new[] { _previousRelay, _nextRelay })
            {
                var nav = button.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnLeft = nav.selectOnRight = button == _previousRelay ? _nextRelay : _previousRelay;
                nav.selectOnUp = relayTab;
                button.navigation = nav;
            }
        }

        private void AddFleetTab(FleetTab tab, string title, float left, float right)
        {
            var button = FleetButton(_fleetTabs, title, title, 16f, out var label);
            SetRect((RectTransform)button.transform, new Vector2(left, 0), new Vector2(right, 1),
                new Vector2(2f, 0), new Vector2(-2f, 0));
            _fleetButtons[(int)tab] = button;
            _fleetLabels[(int)tab] = label;
            button.onClick.AddListener(() =>
            {
                _fleetTab = tab;
                RefreshFleetHud();
            });
        }

        private Button RelayPager(string name, string glyph, float left, float right, int direction)
        {
            var button = FleetButton(_contractRect, name, glyph, 23f, out _);
            SetRect((RectTransform)button.transform, Vector2.one, Vector2.one,
                new Vector2(left, -70f), new Vector2(right, -43f));
            button.onClick.AddListener(() =>
            {
                int count = _localRelayIndices.Count;
                if (count < 2) return;
                _relayIndex = (_relayIndex + direction + count) % count;
                RefreshFleetHud();
            });
            return button;
        }

        private Button FleetButton(Transform parent, string name, string title, float size, out TMP_Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var face = go.GetComponent<UnityEngine.UI.Image>();
            face.color = WorkshopUI.Raised;
            WorkshopUI.Round(face);
            var button = go.GetComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(.90f, 1f, .91f);
            colors.pressedColor = new Color(.74f, .86f, .76f);
            button.colors = colors;
            label = CreateText(go.transform, "Nume", title, size, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(label.rectTransform, 1f, 0f, -1f, 0f);
            return button;
        }

        private void RefreshFleetHud()
        {
            var fleet = DroneFleetManager.Instance;
            var relays = FieldRelayManager.Instance;
            bool enteredRegion = _relayRegion != _fieldResource;
            if (enteredRegion)
            {
                _relayRegion = _fieldResource;
                _relayIndex = 0;
            }
            _localRelayIndices.Clear();
            if (relays)
                for (int i = 0; i < relays.RelayPositions.Count; i++)
                    if (BiomeRingCatalog.GetAtPosition(relays.RelayPositions[i]).ResourceType == _fieldResource)
                        _localRelayIndices.Add(i);
            int relayCount = _localRelayIndices.Count;
            int working = 0, waitingTimber = 0, waitingSilo = 0;
            double cargo = 0;
            if (fleet) fleet.ReadActivity(_fieldResource, out working, out waitingTimber, out waitingSilo, out cargo);
            int droneCount = working + waitingTimber + waitingSilo;
            double delivered = fleet ? fleet.DeliveredThisSession(_fieldResource) : 0;
            bool available = (fleet && fleet.ActiveDroneCount > 0) || PlayerUpgrades.FieldRelayCount > 0 ||
                (relays && (relays.RelayPositions.Count > 0 || relays.IsBuilding)) || delivered > 0;
            if (available && !_automationAvailable)
                _fleetTab = droneCount > 0 ? FleetTab.Drones : FleetTab.Relays;
            else if (enteredRegion && _fleetTab == FleetTab.Drones && droneCount == 0 && relayCount > 0)
                _fleetTab = FleetTab.Relays;
            else if (enteredRegion && _fleetTab == FleetTab.Relays && relayCount == 0 && droneCount > 0)
                _fleetTab = FleetTab.Drones;
            if (!available) _fleetTab = FleetTab.Contract;
            _automationAvailable = available;
            if (_fleetTab != FleetTab.Relays || relayCount == 0) MachineStatusSign.SetHudRelay(null);
            _fleetLabels[(int)FleetTab.Drones].text = $"Drone · {droneCount}";
            _fleetLabels[(int)FleetTab.Relays].text = $"Relee active · {relayCount}";
            _fleetTabs.gameObject.SetActive(available);
            _contractText.gameObject.SetActive(_fleetTab == FleetTab.Contract);

            bool details = _fleetTab != FleetTab.Contract;
            _fleetTitle.gameObject.SetActive(details);
            _fleetDetail.gameObject.SetActive(details);
            _fleetFootnote.gameObject.SetActive(details);
            bool paging = _fleetTab == FleetTab.Relays && relayCount > 1;
            _previousRelay.gameObject.SetActive(paging);
            _nextRelay.gameObject.SetActive(paging);

            for (int i = 0; i < _fleetButtons.Length; i++)
            {
                bool selected = i == (int)_fleetTab;
                _fleetButtons[i].image.color = selected ? WorkshopUI.Raised : WorkshopUI.Ink;
                _fleetLabels[i].color = selected ? WorkshopUI.Mint : WorkshopUI.Muted;
                _fleetLabels[i].fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
            }
            if (ContractManager.Instance) _contractText.text = ContractManager.Instance.GetCompactHudLine();
            if (!details)
            {
                _lastFleetWidth = 0;
                float top = available ? 43f : 7f;
                PlaceLine(_contractText.rectTransform, -top, 47f);
                _contractRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top + 54f);
                return;
            }

            if (_fleetTab == FleetTab.Drones) RefreshDroneReadout(droneCount, working, waitingTimber, waitingSilo, cargo, delivered);
            else RefreshRelayReadout(relays, relayCount);

            float y = 44f;
            float width = _contractRect.rect.width - 32f;
            if (width == _lastFleetWidth && paging == _lastFleetPaging && _lastFleetTitle == _fleetTitle.text &&
                _lastFleetDetail == _fleetDetail.text && _lastFleetFootnote == _fleetFootnote.text) return;
            _lastFleetWidth = width;
            _lastFleetPaging = paging;
            _lastFleetTitle = _fleetTitle.text;
            _lastFleetDetail = _fleetDetail.text;
            _lastFleetFootnote = _fleetFootnote.text;
            PlaceFleetText(_fleetTitle, width - (paging ? 60f : 0f), ref y, 3f);
            if (paging) _fleetTitle.rectTransform.offsetMax -= Vector2.right * 60f;
            PlaceFleetText(_fleetDetail, width, ref y, 2f);
            PlaceFleetText(_fleetFootnote, width, ref y, 0f);
            _contractRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y + 9f);
        }

        private static void PlaceFleetText(TMP_Text label, float width, ref float top, float spacing)
        {
            if (string.IsNullOrEmpty(label.text)) return;
            float height = Mathf.Ceil(label.GetPreferredValues(label.text, width, Mathf.Infinity).y) + 2f;
            PlaceLine(label.rectTransform, -top, height);
            top += height + spacing;
        }

        private void RefreshDroneReadout(int count, int working, int waitingTimber, int waitingSilo, double cargo, double delivered)
        {
            _fleetTitle.text = count == 0 ? "Nicio dronă în acest inel" : $"În lucru în acest inel   {working} / {count}";
            _fleetTitle.color = waitingSilo > 0 ? WorkshopUI.Honey : WorkshopUI.Mint;
            string block = waitingSilo > 0 ? $"Siloz plin · {waitingSilo} în așteptare" : "";
            if (waitingTimber > 0) block += (block.Length > 0 ? "   ·   " : "") + $"La gater · {waitingTimber}";
            string resource = _fieldResource == ResourceType.CoreMatter ? "Materie" : ResourceCatalog.Get(_fieldResource).ShortNameRO;
            string load = $"{resource} în transport   {cargo.ToString("#,0.##", FleetNumberCulture)}";
            _fleetDetail.text = count == 0 ? "" : string.IsNullOrEmpty(block) ? load : $"{block}\n{load}";
            _fleetFootnote.text = count == 0 && delivered <= 0 ? "" : $"{resource} · livrări în sesiune   {delivered.ToString("#,0.##", FleetNumberCulture)}";
        }

        private void RefreshRelayReadout(FieldRelayManager relays, int count)
        {
            _fleetTitle.color = WorkshopUI.Mint;
            var construction = relays ? relays.CaptureConstruction() : null;
            bool localSite = construction != null && BiomeRingCatalog.GetAtPosition(construction.position).ResourceType == _fieldResource;
            if (count == 0)
            {
                _relayIndex = 0;
                _fleetTitle.text = "Niciun releu în acest inel";
                _fleetDetail.text = "";
                if (localSite) _fleetDetail.text = relays.ConstructionSummary;
                else if (relays && !relays.IsBuilding && relays.MaxRelayCount > 0)
                {
                    string key = _fieldResource is ResourceType.Copper or ResourceType.Gold or ResourceType.Crystal
                        ? "Shift+G" : "G";
                    string action = relays.ActiveRelayCount >= relays.MaxRelayCount ? "Mută cel mai vechi releu" : "Montează un releu de câmp";
                    _fleetDetail.text = $"{action} cu {key}." + (_fieldResource == ResourceType.Wood ? " La cel puțin 16 m de bază." : "");
                }
                _fleetFootnote.text = "";
                return;
            }
            _relayIndex = Mathf.Clamp(_relayIndex, 0, count - 1);
            int relay = _localRelayIndices[_relayIndex];
            MachineStatus status = relays.GetRelayStatus(relay, out Transform machine);
            MachineStatusSign.SetHudRelay(machine);
            _fleetTitle.text = count == 1 ? status.Name : $"{_relayIndex + 1}/{count}   {status.Name}";
            _fleetTitle.color = status.Accent;
            _fleetDetail.text = status.State;
            if (count > 1 && PlayerSuck.LocalInstance)
            {
                var from = PlayerSuck.LocalInstance.transform.position;
                var position = relays.RelayPositions[relay];
                float distance = new Vector2(from.x - position.x, from.z - position.z).magnitude;
                _fleetDetail.text += $"   ·   {BiomeRingCatalog.FormatDistanceRO(distance)} {BiomeRingCatalog.GetCardinalDirectionRO(from, position)}";
            }
            _fleetFootnote.text = status.Detail;
            if (localSite) _fleetFootnote.text += "\n" + relays.ConstructionSummary;
        }
    }
}
