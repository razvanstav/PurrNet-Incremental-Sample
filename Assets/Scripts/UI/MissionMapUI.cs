using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public sealed partial class MissionMapUI : MonoBehaviour
    {
        public static MissionMapUI Instance { get; private set; }
        public static bool IsOpen => Instance && Instance._overlay && Instance._overlay.activeSelf;

        private static readonly Color Pin = new Color32(193, 221, 255, 255);
        private static readonly string[] RingNames = { "Codru", "Cupru", "Aur", "Cristal", "Impact", "Miez" };
        private static readonly Vector2 TopLeft = Vector2.up;
        private readonly Button[] _rings = new Button[BiomeRingCatalog.RingCount];
        private readonly Vector4[] _bands = new Vector4[BiomeRingCatalog.RingCount];
        private GameObject _overlay, _actionPanel, _pinLabel;
        private Button _route, _planet, _sideButton;
        private TMP_Text _chapter, _title, _story, _actionHeading, _action, _progress, _landmark;
        private TMP_Text _expedition, _frontier, _scale, _pinText, _otherText, _linkedPinText;
        private TMP_Text _mapKeyLabel;
        private Material _ink;
        private Image _plot, _legendPin;
        private RawImage _materialPortrait;
        private MissionMapTerrain _terrain;
        private ExpeditionGuideView _guide;
        private GameObject _mapPanel, _journalPanel;
        private Button _guideButton;
        private int _selectedRing;
        private bool _atlas, _side;
        private float _nextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;
        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_overlay) Destroy(_overlay);
            if (_ink) Destroy(_ink);
        }

        private void Update()
        {
            if (CoreVictoryUI.BlocksGameInput) return;
            var keys = Keyboard.current;
            if (keys != null && keys.kKey.wasPressedThisFrame)
            {
                if (IsOpen) Hide();
                else Show();
                return;
            }
            if (!IsOpen) return;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                if (_guide && _guide.gameObject.activeSelf) CloseGuide();
                else if (_openPage != null && _returnToOpenJournal) ReturnFromMaterialPage();
                else Hide();
                return;
            }
            if (_guide && _guide.gameObject.activeSelf) return;
            if (Time.unscaledTime >= _nextRefresh) Refresh();
        }

        public void Show() => Open(false);
        public void ShowField() => Open(true);

        private void Open(bool followField, ResourceType? material = null)
        {
            if (CoreVictoryUI.BlocksGameInput || !PlayerSuck.LocalInstance) return;
            if (!_overlay) Build();
            if (!_overlay) return;
            SetMaterialView(material switch { ResourceType.Copper => _coilPage, ResourceType.Gold => _ingotPage,
                ResourceType.Crystal => _capacitorPage, ResourceType.Meteorite => _platePage, _ => null });
            _selectedRing = 0;
            _atlas = false;
            _side = followField && ExpeditionJournal.TryGetCurrent(out var main) && ExpeditionJournal.TryGetLocalAlternative(main, out _);
            if (_guide && _guide.gameObject.activeSelf) CloseGuide();
            _overlay.SetActive(true);
            _overlay.transform.SetAsLastSibling();
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen) shop.Hide();
            if (ResearchAndPrestigeUI.Instance && ResearchAndPrestigeUI.Instance.IsOpen) ResearchAndPrestigeUI.Instance.Hide();
            if (SettingsModalUI.Instance && SettingsModalUI.Instance.IsOpen) SettingsModalUI.Instance.Hide();
            PlayerSuck.LocalInstance.ForceCancelSuck();
            InputManager.Instance?.EnableMenuControls();
            _terrain.Survey();
            Refresh();
        }

        public void Hide()
        {
            if (!IsOpen) return;
            _overlay.SetActive(false);
            if (!WorkshopUI.MenuOpen) InputManager.Instance?.EnableGameControls();
        }

        private void Build()
        {
            var canvas = InstanceHandler.TryGetInstance(out HUDView hud) ? hud.GetComponentInParent<Canvas>() : null;
            if (!canvas) canvas = FindAnyObjectByType<Canvas>();
            if (!canvas) return;
            _overlay = CreateBox(canvas.transform, "Harta misiunilor", Vector2.zero, Vector2.one, Vector2.one * .5f,
                Vector2.zero, Vector2.zero, new Color(.055f, .075f, .065f, .76f));
            _overlay.SetActive(false);
            var win = CreateWindow(_overlay.transform, Page.Map, Hide, out var header);
            _expedition = Label(header.transform, "Progresul expediției", "", 555, 4, 578, 40, 18, WorkshopUI.Mint, true);
            _expedition.alignment = TextAlignmentOptions.MidlineRight;
            var left = Panel(win.transform, "Harta expediției", 16, 70, 720, 564, WorkshopUI.Panel);
            var right = Panel(win.transform, "Jurnal", 748, 70, 456, 564, WorkshopUI.Panel);
            _mapPanel = left;
            _journalPanel = right;
            Label(left.transform, "Titlu", "Harta expediției", 24, 12, 323, 40, 28, WorkshopUI.Cream, true);
            _guideButton = ButtonAt(left.transform, "Legendă", 352, 15, 123, 36, () =>
            {
                if (!_guide) _guide = ExpeditionGuideView.Create(win.transform, CloseGuide);
                _guide.Open();
                _mapPanel.SetActive(false);
                _journalPanel.SetActive(false);
                _openPage?.Root.SetActive(false);
            });
            _route = ButtonAt(left.transform, "Traseu", 481, 15, 103, 36, () =>
            {
                _atlas = false;
                _selectedRing = 0;
                Refresh();
            });
            _planet = ButtonAt(left.transform, "Planetă", 590, 15, 108, 36, () => { _atlas = true; Refresh(); });

            var chart = Panel(left.transform, "Plan topografic", 14, 64, 692, 371, WorkshopUI.Ink);
            _plot = chart.GetComponent<Image>();
            _plot.sprite = null;
            _plot.type = Image.Type.Simple;
            _plot.color = Color.white;
            var shader = Resources.Load<Shader>("MissionChart");
            if (shader) _plot.material = _ink = new Material(shader) { hideFlags = HideFlags.DontSave };
            for (int i = 0; i < _bands.Length; i++)
            {
                var area = BiomeRingCatalog.GetByIndex(i);
                var tint = Color.Lerp(new Color(.115f, .165f, .155f), area.GroundTint, .43f);
                _bands[i] = new Vector4(tint.r, tint.g, tint.b, area.OuterRadius);
            }
            if (_ink) _ink.SetVectorArray("_ChartBands", _bands);
            var trees = new GameObject("Resurse de pe teren", typeof(RectTransform), typeof(MissionMapTerrain));
            trees.transform.SetParent(chart.transform, false);
            Stretch((RectTransform)trees.transform, 0, 0, 0, 0);
            _terrain = trees.GetComponent<MissionMapTerrain>();
            Label(chart.transform, "Nord", "N", 14, 10, 28, 27, 16, WorkshopUI.Cream, true);
            _scale = Label(chart.transform, "Scară", "", 15, 333, 158, 30, 15, WorkshopUI.Cream);
            _pinText = ChartLabel(chart.transform, "Nume reper", Pin);
            _pinLabel = _pinText.transform.parent.gameObject;
            _linkedPinText = ChartLabel(chart.transform, "Reper asociat", WorkshopUI.Honey);
            _linkedPinText.transform.parent.gameObject.SetActive(false);

            Mark(left.transform, 28, WorkshopUI.Mint, 35, 3, 10);
            Mark(left.transform, 32, WorkshopUI.Mint, -35, 3, 10);
            Label(left.transform, "Robot", "Robot", 44, 443, 70, 27, 16, WorkshopUI.Muted);
            _legendPin = Mark(left.transform, 122, Pin, 45, 9, 9);
            Mark(left.transform, 122, WorkshopUI.Panel, 45, 4, 4);
            _mapKeyLabel = Label(left.transform, "Obiectiv", "Misiune", 136, 443, 86, 27, 16, WorkshopUI.Muted);
            Mark(left.transform, 230, WorkshopUI.Honey, 0, 9, 9);
            Label(left.transform, "Bază", "Atelier", 245, 443, 75, 27, 16, WorkshopUI.Muted);
            _frontier = Label(left.transform, "Capitole", "", 20, 471, 680, 40, 17, WorkshopUI.Cream);
            _frontier.alignment = TextAlignmentOptions.MidlineLeft;
            for (int i = 0; i < _rings.Length; i++)
            {
                int ring = i + 1;
                _rings[i] = ButtonAt(left.transform, RingNames[i], 18 + i * 115, 515, 109, 36, () =>
                {
                    SetMaterialView(null);
                    _selectedRing = ring;
                    _side = false;
                    _atlas = true;
                    Refresh();
                });
                _rings[i].GetComponentInChildren<TMP_Text>().text = $"{ring} · {RingNames[i]}";
            }

            _materialPortrait = WorkshopUI.ResourcePortrait(right.transform, ResourceType.Wood);
            SetRect(_materialPortrait.rectTransform, TopLeft, TopLeft, new Vector2(374, -75), new Vector2(432, -17));
            _chapter = Label(right.transform, "Capitol", "", 24, 18, 342, 29, 16, WorkshopUI.Mint, true);
            _title = Label(right.transform, "Titlul misiunii", "", 24, 49, 342, 66, 31, WorkshopUI.Cream);
            _title.font = WorkshopUI.JournalFont;
            _actionPanel = Panel(right.transform, "Următorul pas", 17, 120, 422, 173, WorkshopUI.Ink);
            _actionHeading = Label(_actionPanel.transform, "Indicație", "", 16, 11, 390, 26, 17, Pin, true);
            _action = Label(_actionPanel.transform, "Acțiune", "", 16, 42, 390, 63, 23, WorkshopUI.Cream, true);
            _progress = Label(_actionPanel.transform, "Progres", "", 16, 107, 390, 60, 18, WorkshopUI.Mint);
            _landmark = Label(right.transform, "Destinație și distanță", "", 24, 305, 409, 47, 19, Pin, true);
            _story = Label(right.transform, "Poveste", "", 24, 359, 409, 138, 20, WorkshopUI.Muted);
            _sideButton = ButtonAt(right.transform, "Vezi gaterul", 20, 504, 416, 40, () =>
            {
                if (_side || _selectedRing != 0) SelectRoute();
                else { _side = true; _atlas = false; Refresh(); }
            });
            _otherText = _sideButton.GetComponentInChildren<TMP_Text>();
            _coilPage = BuildMaterialPage(win.transform, ResourceType.Copper);
            _ingotPage = BuildMaterialPage(win.transform, ResourceType.Gold);
            _capacitorPage = BuildMaterialPage(win.transform, ResourceType.Crystal);
            _platePage = BuildMaterialPage(win.transform, ResourceType.Meteorite);
            _journalCoilLink = CreateMaterialLink(right.transform, 16, ResourceType.Copper);
            _journalIngotLink = CreateMaterialLink(right.transform, 16, ResourceType.Gold);
            _journalCapacitorLink = CreateMaterialLink(right.transform, 16, ResourceType.Crystal);
            _journalPlateLink = CreateMaterialLink(right.transform, 16, ResourceType.Meteorite);
        }

        private void CloseGuide()
        {
            _guide.gameObject.SetActive(false);
            _mapPanel.SetActive(true);
            SetMaterialView(_openPage);
            _guideButton.Select();
            if (IsOpen) Refresh();
        }

        private void SelectRoute()
        {
            SetMaterialView(null);
            _selectedRing = 0;
            _atlas = _side = false;
            Refresh();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + .3f;
            var player = PlayerSuck.LocalInstance;
            if (_openPage != null)
            {
                if (MaterialUnlocked(_openPage.Material) && player && EconomyManager.Instance)
                {
                    RefreshMaterialPage(player);
                    return;
                }
                SetMaterialView(null);
            }
            if (!player || !ExpeditionJournal.TryGetCurrent(out var main))
            {
                _chapter.text = "Jurnal de bord";
                _materialPortrait.enabled = false;
                _journalCoilLink.gameObject.SetActive(false);
                _journalIngotLink.gameObject.SetActive(false);
                _journalCapacitorLink.gameObject.SetActive(false);
                _journalPlateLink.gameObject.SetActive(false);
                _title.text = "Se caută semnalul atelierului…";
                _actionPanel.SetActive(false);
                _sideButton.gameObject.SetActive(false);
                _plot.gameObject.SetActive(false);
                _expedition.text = _frontier.text = _landmark.text = _story.text = "";
                return;
            }
            _plot.gameObject.SetActive(true);
            bool local = ExpeditionJournal.TryGetLocalAlternative(main, out var side);
            bool hasSide = local || (BiomeRingCatalog.GetAtPosition(player.transform.position).RingNumber == 1 &&
                ExpeditionJournal.TryGetSideMission(out side));
            _side &= hasSide;
            var mission = _side ? side : main;
            bool browsing = _selectedRing != 0;
            int ring = browsing ? _selectedRing : mission.Ring;
            bool showCoil = (ring == 2 || (!browsing && mission.UsesCopperCoils)) &&
                ForestExpedition.Instance && ForestExpedition.Instance.CopperUnlocked;
            _journalCoilLink.gameObject.SetActive(showCoil);
            bool showIngot = ring == 3 && CopperExpedition.Instance && CopperExpedition.Instance.GoldUnlocked;
            _journalIngotLink.gameObject.SetActive(showIngot);
            bool showCapacitor = ring == 4 && GoldExpedition.Instance && GoldExpedition.Instance.CrystalUnlocked;
            _journalCapacitorLink.gameObject.SetActive(showCapacitor);
            bool showPlate = ring == 5 && MaterialUnlocked(ResourceType.Meteorite);
            _journalPlateLink.gameObject.SetActive(showPlate);
            ((RectTransform)_journalCoilLink.transform).anchoredPosition = new Vector2(showIngot ? -118f : showCapacitor ? -162f : showPlate ? -169f : -10f, -16f);
            _chapter.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                showCoil && showIngot ? 205f : showCoil && (showCapacitor || showPlate) ? 157f : showCapacitor || showPlate ? 264f : 325f);
            _materialPortrait.enabled = !showCoil && !showIngot && !showCapacitor && !showPlate;
            _materialPortrait.uvRect = WorkshopUI.SpecimenTile(BiomeRingCatalog.GetByIndex(ring - 1).ResourceType);
            int unlocked = ExpeditionJournal.UnlockedRing;
            bool won = CoreExpedition.Instance && CoreExpedition.Instance.Won;
            _expedition.text = $"Inele deschise  {unlocked}/{_rings.Length}     ·     Perforare T{PlayerUpgrades.PiercingTier}/{_rings.Length}";
            _frontier.text = browsing ? "Capitolele expediției" : unlocked < _rings.Length
                ? $"Spre inelul {unlocked + 1} · {RingNames[unlocked]}\n{ExpeditionJournal.EntryRequirement(unlocked + 1)}"
                : won ? "Sămânța a încolțit în poiana atelierului." : "Ultimul obiectiv · Trezește sămânța din poiană.";
            _actionPanel.SetActive(true);
            if (browsing)
                ShowChapter(ring, unlocked, won);
            else
                ShowMission(mission, player.transform.position, won && !_side, local && _side);
            bool hasProgress = !string.IsNullOrEmpty(_progress.text);
            if (_progress.gameObject.activeSelf != hasProgress)
            {
                _progress.gameObject.SetActive(hasProgress);
                var panel = (RectTransform)_actionPanel.transform;
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, hasProgress ? 173 : 115);
                float landmarkTop = hasProgress ? 305 : 247;
                SetRect(_landmark.rectTransform, TopLeft, TopLeft, new Vector2(24, -landmarkTop - 47), new Vector2(433, -landmarkTop));
                SetRect(_story.rectTransform, TopLeft, TopLeft, new Vector2(24, -497), new Vector2(433, -landmarkTop - 54));
            }
            Vector2 origin = Plane(ProceduralWorldRings.Instance ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero);
            Vector2 position = Plane(player.transform.position) - origin;
            Vector2 target = Plane(mission.Position) - origin;
            _sideButton.gameObject.SetActive(browsing || hasSide);
            _otherText.text = browsing || _side ? $"Campanie · {main.Title}" :
                local ? $"În zonă · {side.Title}" : $"Opțional · {side.Title}";
            _legendPin.color = _pinText.color = _landmark.color = _side ? WorkshopUI.Honey : Pin;
            Style(_route, !_atlas);
            Style(_planet, _atlas);
            for (int i = 0; i < _rings.Length; i++) Style(_rings[i], i + 1 == ring, i < unlocked);
            Draw(player.transform, origin, position, target, mission, _side ? main : side, _side || hasSide, ring);
        }

        private void ShowMission(MissionObjective mission, Vector3 playerPosition, bool finished, bool local)
        {
            string state = local ? "Activitate locală" : _side ? "Misiune opțională" : finished ? "Expediție încheiată" : "Misiune principală";
            _chapter.text = $"{state}   ·   Inelul {mission.Ring}";
            _title.text = mission.Title;
            _actionHeading.text = finished ? "După expediție" : "Următorul pas";
            _action.text = mission.Action;
            _progress.text = mission.Progress;
            _story.text = mission.Story;
            _landmark.text = "";
            if (!mission.HasTarget) return;
            float distance = Vector2.Distance(Plane(playerPosition), Plane(mission.Position));
            string bearing = distance < 2f ? "Ai ajuns" :
                $"{distance:0} m {BiomeRingCatalog.GetCardinalDirectionRO(playerPosition, mission.Position)}";
            _landmark.text = $"{mission.Landmark}   ·   {bearing}";
        }

        private void ShowChapter(int ring, int unlocked, bool won)
        {
            var region = BiomeRingCatalog.GetByIndex(ring - 1);
            string state = ring > unlocked ? "Inel închis" : ring == unlocked && !won ? "În desfășurare" : "Capitol parcurs";
            _chapter.text = $"Inelul {ring}   ·   {state}";
            _title.text = ExpeditionJournal.ChapterTitle(ring);
            _story.text = ExpeditionJournal.ChapterStory(ring);
            _landmark.text = $"{region.BiomeNameRO}   ·   {region.InnerRadius:0}–{region.OuterRadius:0} m de atelier";
            _progress.text = "";
            if (ring > unlocked)
            {
                _actionHeading.text = "Cum deschizi acest inel";
                _action.text = ExpeditionJournal.EntryRequirement(ring);
                if (ring > unlocked + 1) _progress.text = $"Mai întâi, deschide inelul {ring - 1} · {RingNames[ring - 2]}.";
            }
            else if (ring < unlocked)
            {
                _actionHeading.text = "Frontieră deschisă";
                _action.text = $"Poți trece în inelul {ring + 1} · {RingNames[ring]}.";
            }
            else
            {
                _actionHeading.text = ring < _rings.Length ? $"Următorul inel · {RingNames[ring]}" : "Finalul expediției";
                _action.text = ring < _rings.Length ? ExpeditionJournal.EntryRequirement(ring + 1) :
                    won ? "Sămânța a încolțit în poiană." : "Trimite fragmentul din Miez acasă și trezește sămânța.";
            }
        }

        private void Draw(Transform player, Vector2 origin, Vector2 position, Vector2 target,
            MissionObjective mission, MissionObjective other, bool hasOther, int ring, bool frameBoth = false)
        {
            Vector2 size = _plot.rectTransform.rect.size;
            if (size.x <= 0 || size.y <= 0 || !_ink) return;
            float range = BiomeRingCatalog.WorldOuterRadius * 1.12f;
            Vector2 center = Vector2.zero;
            Vector2 otherTarget = Plane(other.Position) - origin;
            if (!_atlas)
            {
                var end = mission.HasTarget ? target : position;
                var focus = position;
                if (_openPage == _platePage && frameBoth && other.HasTarget)
                {
                    // The mill and winch are neighbours. Keep both legible when the journal opens far from the crater.
                    var yard = (end + otherTarget) * .5f;
                    focus = yard + Vector2.ClampMagnitude(position - yard, 32f);
                }
                var low = Vector2.Min(focus, end);
                var high = Vector2.Max(focus, end);
                if (frameBoth && other.HasTarget)
                {
                    low = Vector2.Min(low, otherTarget);
                    high = Vector2.Max(high, otherTarget);
                }
                center = (low + high) * .5f;
                var span = high - low;
                range = Mathf.Max(25f, span.y * .68f, span.x * .68f * size.y / size.x);
            }
            float units = range * 2f / size.y;
            Vector2 playerPoint = (position - center) / units;
            Vector2 targetPoint = (target - center) / units;
            Vector2 sparePoint = (otherTarget - center) / units;
            _ink.SetVector("_View", new Vector4(center.x, center.y, units, _atlas ? ring : 0));
            float grid = GridMeters(units * 60f);
            _ink.SetVector("_Chart", new Vector4(size.x, size.y, grid, BiomeRingCatalog.AccessibleRadius));
            _ink.SetVector("_Robot", new Vector4(playerPoint.x, playerPoint.y, player.forward.x, player.forward.z));
            _ink.SetVector("_Destination", new Vector4(targetPoint.x, targetPoint.y, mission.HasTarget ? 1f : 0f, _side ? 1f : 0f));
            _ink.SetVector("_Secondary", new Vector4(sparePoint.x, sparePoint.y, hasOther && other.HasTarget ? 1f : 0f, 0f));
            _terrain.Place(origin + center, units, !_atlas, playerPoint, targetPoint, frameBoth && other.HasTarget ? sparePoint : (Vector2?)null);
            _scale.text = $"Caroiaj   {grid:0} m";
            bool label = !_atlas && mission.HasTarget && !string.IsNullOrEmpty(mission.Landmark);
            _pinLabel.SetActive(label);
            Rect primary = label ? PlaceChartLabel(_pinText, mission.Landmark, size, targetPoint, true) : default;
            bool linked = !_atlas && frameBoth && other.HasTarget;
            _linkedPinText.transform.parent.gameObject.SetActive(linked);
            if (linked) PlaceChartLabel(_linkedPinText, other.Landmark, size, sparePoint, false, primary);
        }

        private static TMP_Text ChartLabel(Transform chart, string name, Color color)
        {
            var panel = Panel(chart, name, 0, 0, 150, 25, WorkshopUI.Ink);
            panel.GetComponent<Image>().raycastTarget = false;
            var text = CreateText(panel.transform, "Reper", "", 15, TextAlignmentOptions.Center);
            text.color = color;
            Stretch(text.rectTransform, 7, 0, -7, 0);
            return text;
        }

        private static Rect PlaceChartLabel(TMP_Text text, string name, Vector2 size, Vector2 point, bool above, Rect avoid = default)
        {
            text.text = name;
            var pin = (RectTransform)text.transform.parent;
            float width = Mathf.Clamp(text.preferredWidth + 18f, 80f, size.x - 20f);
            pin.sizeDelta = new Vector2(width, 25);
            float left = Mathf.Clamp(size.x * .5f + point.x - width * .5f, 6, size.x - width - 6);
            float top = Mathf.Clamp(size.y * .5f - point.y + (above ? -39f : 12f), 4f, size.y - 31f);
            if (avoid.Overlaps(new Rect(left, top, width, 25)))
                top = avoid.yMax + 28f < size.y ? avoid.yMax + 3f : avoid.yMin - 28f;
            pin.anchoredPosition = new Vector2(left, -top);
            return new Rect(left, top, width, 25);
        }

        private static float GridMeters(float distance)
        {
            float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(distance)));
            float step = distance / power;
            return (step < 1.5f ? 1 : step < 3.5f ? 2 : step < 7.5f ? 5 : 10) * power;
        }

        private static Vector2 Plane(Vector3 p) => new(p.x, p.z);

        private static Image Mark(Transform parent, float x, Color color, float angle, float w, float h)
        {
            var mark = CreateBox(parent, "Simbol", TopLeft, TopLeft, Vector2.one * .5f,
                new Vector2(x, -453), new Vector2(w, h), color);
            mark.transform.localRotation = Quaternion.Euler(0, 0, angle);
            var image = mark.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static void Style(Button b, bool selected, bool available = true)
        {
            b.image.color = selected ? WorkshopUI.Honey : WorkshopUI.Raised;
            var text = b.GetComponentInChildren<TMP_Text>();
            text.color = selected ? WorkshopUI.Ink : available ? WorkshopUI.Cream : WorkshopUI.Muted;
            text.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
        }

        private static GameObject Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var panel = CreateBox(parent, name, TopLeft, TopLeft, TopLeft, new Vector2(x, -y), new Vector2(w, h), color);
            WorkshopUI.Round(panel.GetComponent<Image>());
            return panel;
        }

        private static TMP_Text Label(Transform parent, string name, string text, float x, float y,
            float w, float h, float fontSize, Color color, bool bold = false)
        {
            var t = CreateText(parent, name, text, fontSize, TextAlignmentOptions.TopLeft);
            SetRect(t.rectTransform, TopLeft, TopLeft, new Vector2(x, -y - h), new Vector2(x + w, -y));
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.color = color;
            t.enableAutoSizing = true;
            t.fontSizeMax = fontSize;
            t.fontSizeMin = Mathf.Min(fontSize, 16);
            return t;
        }

        private static Button ButtonAt(Transform parent, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick)
        {
            var b = CreateButton(parent, label, label, TopLeft, TopLeft, TopLeft,
                new Vector2(x, -y), new Vector2(w, h), WorkshopUI.Raised, out _);
            b.onClick.AddListener(onClick);
            return b;
        }
    }
}
