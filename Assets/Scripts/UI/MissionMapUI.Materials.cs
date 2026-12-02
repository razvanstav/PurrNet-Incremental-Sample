using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public sealed partial class MissionMapUI
    {
        private sealed class MaterialPage
        {
            public ResourceType Material;
            public GameObject Root;
            public Button[] Stops;
            public TMP_Text Recipe, Stock, Destination, Action, Progress, Bearing;
        }

        private MaterialPage _coilPage, _ingotPage, _capacitorPage, _platePage, _openPage;
        private Button _journalCoilLink, _journalIngotLink, _journalCapacitorLink, _journalPlateLink;
        private bool _returnToOpenJournal, _returnAtlas, _returnSide;
        private int _returnRing, _materialStop;

        public void ShowCopperCoil() => ShowMaterial(ResourceType.Copper);
        public void ShowGoldIngot() => ShowMaterial(ResourceType.Gold);
        public void ShowPhotonicCapacitor() => ShowMaterial(ResourceType.Crystal);
        public void ShowTitaniumPlate() => ShowMaterial(ResourceType.Meteorite);

        private static bool MaterialUnlocked(ResourceType material) => material switch
        {
            ResourceType.Copper => ForestExpedition.Instance && ForestExpedition.Instance.CopperUnlocked,
            ResourceType.Gold => GoldExpedition.Instance && CopperExpedition.Instance && CopperExpedition.Instance.GoldUnlocked,
            ResourceType.Crystal => CrystalExpedition.Instance && GoldExpedition.Instance && GoldExpedition.Instance.CrystalUnlocked,
            ResourceType.Meteorite => CoreExpedition.Instance && CoreExpedition.Instance.Open,
            _ => false
        };

        private void ShowMaterial(ResourceType material)
        {
            if (!MaterialUnlocked(material)) return;
            _returnToOpenJournal = IsOpen && _openPage == null;
            _returnRing = _selectedRing;
            _returnAtlas = _atlas;
            _returnSide = _side;
            _materialStop = 1; // Open at the working machine.
            Open(false, material);
        }

        internal static Button CreateMaterialLink(Transform parent, float top, ResourceType material)
        {
            var (name, caption, width) = material switch
            {
                ResourceType.Meteorite => ("Fișa plăcii de titan", "Placă de titan ›", 153f),
                ResourceType.Crystal => ("Fișa condensatorului", "Condensator ›", 146f),
                ResourceType.Gold => ("Fișa lingoului", "Lingou ›", 102f),
                _ => ("Fișa bobinei", "Bobină ›", 102f)
            };
            var link = CreateButton(parent, name, caption, Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-10f, -top), new Vector2(width, 30f), WorkshopUI.Raised, out var label);
            Stretch(label.rectTransform, 33, 0, -4, 0);
            label.fontSize = 17;
            label.color = WorkshopUI.Cream;
            var icon = AddMaterialIcon(link.transform, material);
            SetRect(icon, Vector2.up, Vector2.up, new Vector2(4, -29), new Vector2(34, 0));
            link.onClick.AddListener(() => Instance?.ShowMaterial(material));
            return link;
        }

        private static RectTransform AddMaterialIcon(Transform parent, ResourceType material)
        {
            var (name, icon) = material switch
            {
                ResourceType.Meteorite => ("Placă laminată", typeof(TitaniumPlateIcon)),
                ResourceType.Crystal => ("Celulă fotonică", typeof(PhotonicCapacitorIcon)),
                ResourceType.Gold => ("Lingou ștanțat", typeof(GoldIngotIcon)),
                _ => ("Bobină de sârmă", typeof(CopperCoilIcon))
            };
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), icon);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private MaterialPage BuildMaterialPage(Transform window, ResourceType material)
        {
            var page = new MaterialPage { Material = material };
            var (name, workshop, part, labels) = material switch
            {
                ResourceType.Meteorite => ("Fișa plăcii de titan", "Atelierul craterului", "Placă de titan orbital", new[] { "Blocuri", "Laminor", "Troliu", "Cuptor" }),
                ResourceType.Crystal => ("Fișa condensatorului fotonic", "Atelierul fotonic", "Condensator fotonic", new[] { "Fațete", "Încărcare", "Turn" }),
                ResourceType.Gold => ("Fișa lingoului de aur", "Atelierul aurifer", "Lingou de aur", new[] { "Zăcământ", "Turnătorie", "Conductor" }),
                _ => ("Fișa bobinei de cupru", "Atelierul de cupru", "Bobină de cupru", new[] { "Filon", "Producție", "Circuit", "Pană" })
            };
            page.Root = Panel(window, name, 748, 70, 456, 564, WorkshopUI.Panel);
            var parent = page.Root.transform;
            Label(parent, "Categorie", workshop, 24, 19, 400, 26, 17, WorkshopUI.Mint, true);
            var title = Label(parent, "Titlu", part, 24, 47, 408, 48, 34, WorkshopUI.Cream);
            title.font = WorkshopUI.JournalFont;
            var specimen = Panel(parent, "Piesă și stoc", 16, 104, 424, 104, WorkshopUI.Ink);
            SetRect(AddMaterialIcon(specimen.transform, material), TopLeft, TopLeft, new Vector2(15, -98), new Vector2(115, -6));
            page.Recipe = Label(specimen.transform, "Producție", "", 136, 22, 275, 31, 22, WorkshopUI.Cream, true);
            page.Stock = Label(specimen.transform, "Stoc", "", 136, 57, 275, 29, 18, WorkshopUI.Mint);

            page.Stops = new Button[labels.Length];
            float width = 428f / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                int stop = i;
                var button = ButtonAt(parent, labels[i], 16 + i * width, 225, width - 5, 43, () =>
                {
                    _materialStop = stop;
                    _atlas = false;
                    Refresh();
                });
                button.GetComponentInChildren<TMP_Text>().fontSize = 18;
                page.Stops[i] = button;
            }
            page.Destination = Label(parent, "Loc", "", 24, 293, 408, 39, 27, WorkshopUI.Cream, true);
            page.Action = Label(parent, "Acțiune", "", 24, 341, 408, 65, 20, WorkshopUI.Cream);
            page.Progress = Label(parent, "Materiale", "", 24, 413, 408, 32, 18, WorkshopUI.Mint);
            page.Bearing = Label(parent, "Reper", "", 24, 453, 408, 40, 18, Pin, true);
            ButtonAt(parent, "Înapoi la jurnal", 20, 504, 416, 40, ReturnFromMaterialPage);
            page.Root.SetActive(false);
            return page;
        }

        private void ReturnFromMaterialPage()
        {
            if (!_returnToOpenJournal) { SelectRoute(); return; }
            _returnToOpenJournal = false;
            SetMaterialView(null);
            _selectedRing = _returnRing;
            _atlas = _returnAtlas;
            _side = _returnSide;
            Refresh();
        }

        private void SetMaterialView(MaterialPage page)
        {
            _openPage = page;
            _coilPage.Root.SetActive(page == _coilPage);
            _ingotPage.Root.SetActive(page == _ingotPage);
            _capacitorPage.Root.SetActive(page == _capacitorPage);
            _platePage.Root.SetActive(page == _platePage);
            _journalPanel.SetActive(page == null);
            _mapKeyLabel.text = page == null ? "Misiune" : "Reper";
        }

        private void RefreshMaterialPage(PlayerSuck player)
        {
            var page = _openPage;
            var econ = EconomyManager.Instance;
            MissionObjective mission;
            if (page == _platePage)
            {
                bool trade = ResearchManager.AlloyRefineryLevel > 0;
                var furnace = page.Stops[(int)TitaniumStop.Furnace];
                if (furnace.gameObject.activeSelf != trade)
                {
                    furnace.gameObject.SetActive(trade);
                    int count = trade ? 4 : 3;
                    float width = 428f / count;
                    for (int i = 0; i < count; i++)
                    {
                        var rect = (RectTransform)page.Stops[i].transform;
                        rect.anchoredPosition = new Vector2(16f + i * width, -225f);
                        rect.sizeDelta = new Vector2(width - 5f, 43f);
                    }
                }
                if (!trade && _materialStop == (int)TitaniumStop.Furnace) _materialStop = (int)TitaniumStop.Mill;
                mission = TitaniumPlateRoute.Read((TitaniumStop)_materialStop, player.transform.position);
                var yard = CoreExpedition.Instance.Salvage;
                page.Recipe.text = $"{AlloyRefineryController.MeteoritePerPlate} meteorit / placă";
                page.Stock.text = $"În stoc · {ImpactSalvage.PlateCount(yard.Plates)}";
                page.Stops[(int)TitaniumStop.Winch].GetComponentInChildren<TMP_Text>().text = yard.Equipped ? "Expediere" : "Troliu";
            }
            else if (page == _capacitorPage)
            {
                mission = CrystalCapacitorRoute.Read((CapacitorStop)_materialStop, player);
                page.Recipe.text = $"{EconomyManager.CrystalPerCapacitor} cristale / piesă";
                page.Stock.text = $"În stoc · {MachineStatus.Quantity(econ.PhotonicCapacitors)} " +
                    (econ.PhotonicCapacitors == 1 ? "condensator" : "condensatoare");
                page.Stops[(int)CapacitorStop.Tower].GetComponentInChildren<TMP_Text>().text =
                    CrystalCapacitorRoute.TowerLabel(CrystalExpedition.Instance);
            }
            else if (page == _ingotPage)
            {
                mission = GoldIngotRoute.Read((GoldIngotStop)_materialStop, player);
                page.Recipe.text = econ.GoldDrillBuilt ? $"1 lingou / {EconomyManager.GoldDrillSecondsPerIngot:0} s" :
                    EconomyManager.RoutesToGoldMint(ResourceType.Gold) ? $"{EconomyManager.GoldPerIngot} Au → 1 lingou" : "Sondă în așteptare";
                page.Stock.text = $"În stoc · {MachineStatus.Quantity(econ.GoldIngots)} " + (econ.GoldIngots == 1 ? "lingou" : "lingouri");
                var chapter = GoldExpedition.Instance;
                page.Stops[(int)GoldIngotStop.Conductor].GetComponentInChildren<TMP_Text>().text =
                    chapter.InstalledConductors switch { 0 => "Conductor I", 1 => "Conductor II", _ => "Circuit închis" };
                page.Stops[(int)GoldIngotStop.Mint].GetComponentInChildren<TMP_Text>().text =
                    EconomyManager.RoutesToGoldMint(ResourceType.Gold) ? "Turnătorie" : "Sondă";
            }
            else
            {
                mission = CopperCoilRoute.Read((CopperCoilStop)_materialStop, player);
                page.Recipe.text = econ.CopperExtractorBuilt
                    ? $"1 bobină / {AlloyRefineryController.CopperPerCoil / EconomyManager.ExtractorCopperPerSecond:0} s"
                    : EconomyManager.RoutesToCopperForge(ResourceType.Copper) ? $"{AlloyRefineryController.CopperPerCoil} Cu → 1 bobină" : "Excavator în așteptare";
                page.Stock.text = $"În stoc · {MachineStatus.Quantity(econ.CopperCoils)} " + (econ.CopperCoils == 1 ? "bobină" : "bobine");
            }
            page.Destination.text = mission.Title;
            page.Action.text = mission.Action;
            page.Progress.text = mission.Progress;
            Vector3 from = player.transform.position;
            float distance = Vector2.Distance(Plane(from), Plane(mission.Position));
            page.Bearing.text = !mission.HasTarget ? "" : distance < 3f ? $"{mission.Landmark} · Ai ajuns" :
                $"{mission.Landmark} · {BiomeRingCatalog.FormatDistanceRO(distance)} {BiomeRingCatalog.GetCardinalDirectionRO(from, mission.Position)}";
            _expedition.text = $"Inelul {BiomeRingCatalog.GetAtPosition(from).RingNumber}   ·   Perforare T{PlayerUpgrades.PiercingTier}";
            _frontier.text = mission.Story;
            _legendPin.color = _pinText.color = Pin;
            _plot.gameObject.SetActive(true);
            int unlocked = ExpeditionJournal.UnlockedRing;
            for (int i = 0; i < _rings.Length; i++) Style(_rings[i], i + 1 == mission.Ring, i < unlocked);
            for (int i = 0; i < page.Stops.Length; i++) Style(page.Stops[i], i == _materialStop);
            Style(_route, !_atlas);
            Style(_planet, _atlas);
            Vector2 origin = Plane(ProceduralWorldRings.Instance ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero);
            bool pair = page == _capacitorPage && _materialStop != (int)CapacitorStop.Facets &&
                CrystalExpedition.Instance.InstalledTowers < CrystalExpedition.TowerCount;
            var other = pair ? CrystalCapacitorRoute.Read(_materialStop == (int)CapacitorStop.Charge ? CapacitorStop.Tower : CapacitorStop.Charge, player) : default;
            if (page == _platePage && (_materialStop == (int)TitaniumStop.Mill || _materialStop == (int)TitaniumStop.Winch))
            {
                pair = true;
                other = TitaniumPlateRoute.Read(_materialStop == (int)TitaniumStop.Mill ? TitaniumStop.Winch : TitaniumStop.Mill, from);
            }
            Draw(player.transform, origin, Plane(from) - origin, Plane(mission.Position) - origin, mission, other, pair, mission.Ring, frameBoth: pair);
        }
    }
}
