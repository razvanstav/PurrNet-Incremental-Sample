using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public sealed partial class MissionMapUI
    {
        private bool _viewCoil;
        private bool _returnToOpenJournal, _returnAtlas, _returnSide;
        private int _returnRing;
        private CopperCoilStop _coilStop;
        private GameObject _coilPage;
        private Button _journalCoilLink;
        private readonly Button[] _coilStops = new Button[4];
        private TMP_Text _coilRecipe, _coilStock, _coilDestination, _coilAction, _coilProgress, _coilBearing;

        public void ShowCopperCoil()
        {
            if (!ForestExpedition.Instance || !ForestExpedition.Instance.CopperUnlocked) return;
            _returnToOpenJournal = IsOpen && !_viewCoil;
            _returnRing = _selectedRing;
            _returnAtlas = _atlas;
            _returnSide = _side;
            _coilStop = CopperCoilStop.Forge;
            Open(false, true);
        }

        internal static Button CreateCoilLink(Transform parent, float top)
        {
            var link = CreateButton(parent, "Fișa bobinei", "Bobină ›", Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-10f, -top), new Vector2(102f, 30f), WorkshopUI.Raised, out var label);
            Stretch(label.rectTransform, 33, 0, -4, 0);
            label.fontSize = 17;
            label.color = WorkshopUI.Cream;
            var icon = AddCoilIcon(link.transform);
            SetRect(icon.rectTransform, Vector2.up, Vector2.up, new Vector2(4, -29), new Vector2(34, 0));
            link.onClick.AddListener(() => Instance?.ShowCopperCoil());
            return link;
        }

        private static CopperCoilIcon AddCoilIcon(Transform parent)
        {
            var go = new GameObject("Bobină de sârmă", typeof(RectTransform), typeof(CanvasRenderer), typeof(CopperCoilIcon));
            go.transform.SetParent(parent, false);
            return go.GetComponent<CopperCoilIcon>();
        }

        private void BuildCoilPage(Transform window)
        {
            _coilPage = Panel(window, "Fișa bobinei de cupru", 748, 70, 456, 564, WorkshopUI.Panel);
            var page = _coilPage.transform;
            Label(page, "Categorie", "Atelierul de cupru", 24, 19, 400, 26, 17, WorkshopUI.Mint, true);
            var title = Label(page, "Titlu", "Bobină de cupru", 24, 47, 408, 48, 34, WorkshopUI.Cream);
            title.font = WorkshopUI.JournalFont;
            var specimen = Panel(page, "Piesă și stoc", 16, 104, 424, 104, WorkshopUI.Ink);
            var icon = AddCoilIcon(specimen.transform);
            SetRect(icon.rectTransform, TopLeft, TopLeft, new Vector2(15, -98), new Vector2(115, -6));
            _coilRecipe = Label(specimen.transform, "Producție", "", 136, 22, 275, 31, 22, WorkshopUI.Cream, true);
            _coilStock = Label(specimen.transform, "Stoc", "", 136, 57, 275, 29, 18, WorkshopUI.Mint);

            string[] labels = { "Filon", "Producție", "Circuit", "Pană" };
            for (int i = 0; i < _coilStops.Length; i++)
            {
                var stop = (CopperCoilStop)i;
                _coilStops[i] = ButtonAt(page, labels[i], 16 + i * 107, 225, 102, 43, () =>
                {
                    _coilStop = stop;
                    _atlas = false;
                    Refresh();
                });
                _coilStops[i].GetComponentInChildren<TMP_Text>().fontSize = 18;
            }
            _coilDestination = Label(page, "Loc", "", 24, 293, 408, 39, 27, WorkshopUI.Cream, true);
            _coilAction = Label(page, "Acțiune", "", 24, 341, 408, 65, 20, WorkshopUI.Cream);
            _coilProgress = Label(page, "Materiale", "", 24, 413, 408, 32, 18, WorkshopUI.Mint);
            _coilBearing = Label(page, "Reper", "", 24, 453, 408, 40, 18, Pin, true);
            ButtonAt(page, "Înapoi la jurnal", 20, 504, 416, 40, ReturnFromCoilPage);
            _coilPage.SetActive(false);
        }

        private void ReturnFromCoilPage()
        {
            if (!_returnToOpenJournal) { SelectRoute(); return; }
            _returnToOpenJournal = false;
            SetCoilView(false);
            _selectedRing = _returnRing;
            _atlas = _returnAtlas;
            _side = _returnSide;
            Refresh();
        }

        private void SetCoilView(bool show)
        {
            _viewCoil = show;
            _coilPage.SetActive(show);
            _journalPanel.SetActive(!show);
            _mapKeyLabel.text = show ? "Reper" : "Misiune";
        }

        private void RefreshCoilPage(PlayerSuck player)
        {
            var mission = CopperCoilRoute.Read(_coilStop, player);
            var econ = EconomyManager.Instance;
            _coilRecipe.text = econ.CopperExtractorBuilt
                ? $"1 bobină / {AlloyRefineryController.CopperPerCoil / EconomyManager.ExtractorCopperPerSecond:0} s"
                : EconomyManager.RoutesToCopperForge(ResourceType.Copper) ? $"{AlloyRefineryController.CopperPerCoil} Cu → 1 bobină"
                : "Excavator în așteptare";
            _coilStock.text = $"În stoc · {MachineStatus.Quantity(econ.CopperCoils)} " + (econ.CopperCoils == 1 ? "bobină" : "bobine");
            _coilDestination.text = mission.Title;
            _coilAction.text = mission.Action;
            _coilProgress.text = mission.Progress;
            Vector3 from = player.transform.position;
            float distance = Vector2.Distance(Plane(from), Plane(mission.Position));
            _coilBearing.text = !mission.HasTarget ? "" : distance < 3f ? $"{mission.Landmark} · Ai ajuns" :
                $"{mission.Landmark} · {BiomeRingCatalog.FormatDistanceRO(distance)} {BiomeRingCatalog.GetCardinalDirectionRO(from, mission.Position)}";
            _expedition.text = $"Inelul {BiomeRingCatalog.GetAtPosition(from).RingNumber}   ·   Perforare T{PlayerUpgrades.PiercingTier}";
            _frontier.text = mission.Story;
            _legendPin.color = _pinText.color = Pin;
            _plot.gameObject.SetActive(true);
            int unlocked = ExpeditionJournal.UnlockedRing;
            for (int i = 0; i < _rings.Length; i++) Style(_rings[i], i + 1 == mission.Ring, i < unlocked);
            for (int i = 0; i < _coilStops.Length; i++) Style(_coilStops[i], i == (int)_coilStop);
            Style(_route, !_atlas);
            Style(_planet, _atlas);
            Vector2 origin = Plane(ProceduralWorldRings.Instance ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero);
            Draw(player.transform, origin, Plane(from) - origin, Plane(mission.Position) - origin, mission, default, false, mission.Ring);
        }
    }
}
