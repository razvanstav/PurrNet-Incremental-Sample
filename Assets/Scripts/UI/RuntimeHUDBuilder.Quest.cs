using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public partial class RuntimeHUDBuilder
    {
        private RectTransform _regionRect, _walletRect;
        private TMP_Text _walletCredits;
        private float _hudWidth, _trackerWidth, _walletHeight;

        private GameObject BuildRegionReadout(Transform root)
        {
            var top = new Vector2(.5f, 1f);
            var region = CreatePanel(root, "Zonă", top, new Vector2(0, -20), new Vector2(340, 63));
            _regionRect = (RectTransform)region.transform;
            _biomeHeaderText = CreateText(region.transform, "BiomeHeader", "", 22, TextAlignmentOptions.Center);
            _biomeHeaderText.fontStyle = FontStyles.Bold;
            _biomeHeaderText.enableAutoSizing = true;
            _biomeHeaderText.fontSizeMin = 17;
            _biomeHeaderText.fontSizeMax = 22;
            _biomeHeaderText.textWrappingMode = TextWrappingModes.NoWrap;
            PlaceLine(_biomeHeaderText.rectTransform, -5, 28);
            _playerLevelText = CreateText(region.transform, "Nivel robot", "", 16.5f, TextAlignmentOptions.Center);
            _playerLevelText.color = WorkshopUI.Muted;
            _playerLevelText.enableAutoSizing = true;
            _playerLevelText.fontSizeMin = 14;
            _playerLevelText.fontSizeMax = 16.5f;
            _playerLevelText.textWrappingMode = TextWrappingModes.NoWrap;
            PlaceLine(_playerLevelText.rectTransform, -33, 23);
            _eventPill = CreatePanel(root, "Eveniment", top, new Vector2(0, -87), new Vector2(360, 29));
            _eventPillText = CreateText(_eventPill.transform, "EventText", "", 16, TextAlignmentOptions.Center);
            Stretch(_eventPillText.rectTransform, 8, 0, -8, 0);
            _eventPill.SetActive(false);
            return region;
        }

        private GameObject BuildWallet(Transform root, HUDView hud)
        {
            var wallet = CreatePanel(root, "Finanțe", Vector2.one, new Vector2(-22, -20), new Vector2(320, 61));
            _walletRect = (RectTransform)wallet.transform;
            _walletCredits = CreateText(wallet.transform, "Credits", "0 Cr", 26, TextAlignmentOptions.Right);
            _walletCredits.fontStyle = FontStyles.Bold;
            _walletCredits.color = WorkshopUI.Honey;
            PlaceLine(_walletCredits.rectTransform, -3, 32);
            if (hud) hud.UseCompactReadouts(_walletCredits);
            _economyRateText = CreateText(wallet.transform, "Rate", "", 16, TextAlignmentOptions.Right);
            _economyRateText.enableAutoSizing = true;
            _economyRateText.fontSizeMin = 14;
            _economyRateText.fontSizeMax = 16;
            _economyRateText.textWrappingMode = TextWrappingModes.NoWrap;
            PlaceLine(_economyRateText.rectTransform, -32, 24);
            return wallet;
        }

        private void BuildQuestTracker(Transform root)
        {
            _missionCard = new GameObject("Expediție", typeof(RectTransform), typeof(CanvasRenderer), typeof(QuestTrackerSurface), typeof(Button));
            var card = (RectTransform)_missionCard.transform;
            card.SetParent(root, false);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one;
            card.anchoredPosition = new Vector2(-22, -87);
            card.sizeDelta = new Vector2(356, 110);
            var open = _missionCard.GetComponent<Button>();
            open.targetGraphic = _missionCard.GetComponent<QuestTrackerSurface>();
            open.onClick.AddListener(() => MissionMapUI.Instance?.ShowField());

            _missionTitle = CreateText(card, "Title", "", 20, TextAlignmentOptions.Left);
            _missionTitle.font = WorkshopUI.JournalFont;
            _missionTitle.color = WorkshopUI.Honey;
            _missionTitle.fontStyle = FontStyles.Normal;
            var journal = CreateText(card, "Hartă", "K · Jurnal", 14.5f, TextAlignmentOptions.Right);
            journal.color = WorkshopUI.Muted;
            SetRect(journal.rectTransform, Vector2.one, Vector2.one, new Vector2(-91, -32), new Vector2(-15, -8));
            _missionAction = CreateText(card, "NextStep", "", 20, TextAlignmentOptions.Left);
            _missionAction.lineSpacing = 3;
            _missionProgress = CreateText(card, "Progres", "", 16.5f, TextAlignmentOptions.Left);
            _missionProgress.color = WorkshopUI.Mint;
            _missionCard.SetActive(false);
        }

        private void BuildCommandHelp(Transform root)
        {
            var corner = new Vector2(1, 0);
            var control = CreatePanel(root, "Comenzi rapide", corner, new Vector2(-22, 20), new Vector2(108, 32));
            var key = CreateText(control.transform, "Shortcuts", "F1  Comenzi", 16, TextAlignmentOptions.Center);
            Stretch(key.rectTransform, 5, 0, -5, 0);
            var face = control.GetComponent<Image>();
            face.raycastTarget = true;
            var open = control.AddComponent<Button>();
            open.targetGraphic = face;
            open.onClick.AddListener(() => _controlsHelp.SetActive(!_controlsHelp.activeSelf));
            _controlsHelp = CreatePanel(root, "Comenzi și cotații", corner, new Vector2(-22, 58), new Vector2(536, 201));
            var keys = CreateText(_controlsHelp.transform, "Keys",
                "WASD  Mișcare     Spațiu  Lovitură     Clic dreapta  Aspiră\n" +
                "B  Magazin     R  Laborator     K  Jurnal     M  Radar     Alt ținut  Cursor\n" +
                "I  Rucsac     G  Releu     H  Bază     F  Turbo     O  Setări",
                16, TextAlignmentOptions.Left);
            PlaceLine(keys.rectTransform, -7, 63);
            _biomeSubText = CreateText(_controlsHelp.transform, "Din teren", "", 16, TextAlignmentOptions.Left);
            PlaceLine(_biomeSubText.rectTransform, -75, 23);
            _marketTickerText = CreateText(_controlsHelp.transform, "Market", "", 16, TextAlignmentOptions.Left);
            PlaceLine(_marketTickerText.rectTransform, -101, 23);
            _marketBoardText = CreateText(_controlsHelp.transform, "MarketBoard", "", 16, TextAlignmentOptions.Left);
            _marketBoardText.color = WorkshopUI.Muted;
            PlaceLine(_marketBoardText.rectTransform, -132, 60);
            _controlsHelp.SetActive(false);
        }

        private void RefreshHudWidths()
        {
            float width = ((RectTransform)_overlay.transform).rect.width;
            if (width <= 0 || Mathf.Approximately(_hudWidth, width)) return;
            _hudWidth = width;
            _trackerWidth = Mathf.Clamp(width * .29f, 248, 356);
            ((RectTransform)_missionCard.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _trackerWidth);
            float centerWidth = width - 2f * (Mathf.Max(_stationRect.rect.width, _trackerWidth) + 32f);
            // When three top columns cannot fit, keep the location above the bottom toolbar.
            bool narrow = centerWidth < 245;
            _regionRect.anchorMin = _regionRect.anchorMax = _regionRect.pivot = new Vector2(.5f, narrow ? 0f : 1f);
            _regionRect.anchoredPosition = new Vector2(0, narrow ? 66 : -20);
            _regionRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, narrow ? 290 : Mathf.Min(340, centerWidth));
            var events = (RectTransform)_eventPill.transform;
            events.anchorMin = events.anchorMax = events.pivot = _regionRect.pivot;
            events.anchoredPosition = new Vector2(0, narrow ? 133 : -87);
            events.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, narrow ? 320 : Mathf.Min(360, centerWidth));
            _trackerLayoutDirty = true;
        }

        private bool _trackerLayoutDirty = true;
        private void RefreshQuestTracker()
        {
            RefreshHudWidths();
            float walletHeight = string.IsNullOrEmpty(_economyRateText.text) ? 39 : 61;
            var card = (RectTransform)_missionCard.transform;
            float walletWidth = Mathf.Clamp(Mathf.Max(_walletCredits.preferredWidth, _economyRateText.preferredWidth) + 32, 132, _trackerWidth);
            if (!Mathf.Approximately(_walletRect.rect.width, walletWidth))
                _walletRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, walletWidth);
            if (_walletHeight != walletHeight)
            {
                _walletHeight = walletHeight;
                _walletRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, walletHeight);
                card.anchoredPosition = new Vector2(-22, -28 - walletHeight);
            }
            string progress = _currentMission.StepProgress ?? "";
            int newline = progress.IndexOf('\n');
            if (newline >= 0) progress = progress.Substring(0, newline);
            var player = PlayerSuck.LocalInstance;
            if (_currentMission.HasTarget && player)
            {
                string destination = _currentMission.Landmark;
                if (_landmarkName.text != destination)
                {
                    _landmarkName.text = destination;
                    _landmarkTag.sizeDelta = new Vector2(Mathf.Max(48, _landmarkName.preferredWidth + 18), 28);
                }
                if (progress.Length == 0)
                {
                    Vector3 from = player.transform.position, to = _currentMission.Position;
                    float distance = new Vector2(to.x - from.x, to.z - from.z).magnitude;
                    progress = distance < 3f ? destination : $"{destination} · {BiomeRingCatalog.FormatDistanceRO(distance)} {BiomeRingCatalog.GetCardinalDirectionRO(from, to)}";
                }
            }
            string title = _currentMission.Title, action = _currentMission.Action;
            if (!_trackerLayoutDirty && _missionTitle.text == title && _missionAction.text == action && _missionProgress.text == progress) return;
            _trackerLayoutDirty = false;
            float top = 9;
            PlaceQuestLine(_missionTitle, title, card.rect.width, 95, ref top, 5);
            PlaceQuestLine(_missionAction, action, card.rect.width, 15, ref top, progress.Length == 0 ? 0 : 7);
            PlaceQuestLine(_missionProgress, progress, card.rect.width, 15, ref top, 0);
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top + 12);
        }

        private static void PlaceQuestLine(TMP_Text label, string value, float width, float right, ref float top, float gap)
        {
            label.text = value;
            if (string.IsNullOrEmpty(value)) return;
            const float left = 32;
            float height = Mathf.Ceil(label.GetPreferredValues(value, width - left - right, Mathf.Infinity).y) + 3;
            SetRect(label.rectTransform, Vector2.up, Vector2.one, new Vector2(left, -top-height), new Vector2(-right, -top));
            top += height + gap;
        }
    }

    // The amber diamond mirrors the target on the mission map. The backing stays dark under text.
    internal sealed class QuestTrackerSurface : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds = rectTransform.rect;
            var dark = new Color32(27,36,32,243);
            var edge = new Color32(37,46,41,220);
            var gold = new Color32(229,190,117,255);
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color left, Color right)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(a, left * color, Vector2.zero);
                mesh.AddVert(b, left * color, Vector2.zero);
                mesh.AddVert(c, right * color, Vector2.zero);
                mesh.AddVert(d, right * color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
            void Band(float left, float right, float bottom, float top, Color start, Color end) =>
                Quad(new(left, bottom), new(left, top), new(right, top), new(right, bottom), start, end);

            Band(bounds.xMin, bounds.xMax, bounds.yMin, bounds.yMax, dark, edge);
            Band(bounds.xMin, bounds.xMax, bounds.yMax - 1.3f, bounds.yMax, gold, new Color32(177, 154, 107, 20));
            float x = bounds.xMin + 16, y = bounds.yMax - 20;
            var rail = new Color32(164, 147, 111, 135);
            Band(x - .6f, x + .6f, bounds.yMin + 11, y - 7, rail, rail);
            void Diamond(float radius, Color tint) =>
                Quad(new(x - radius, y), new(x, y + radius), new(x + radius, y), new(x, y - radius), tint, tint);
            Diamond(6, gold);
            Diamond(3.6f, dark);
            Diamond(1.6f, gold);
        }
    }
}
