using System;
using System.Globalization;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    internal sealed class GuideLevelLookup : MonoBehaviour
    {
        private static UpgradeShopView.CategorySpec[] Groups => UpgradeShopView.Categories;
        private (UpgradeType Type, string ShortTitle)[] CurrentPieces => Groups[_group].Items;
        private static readonly CultureInfo Romanian = CultureInfo.GetCultureInfo("ro-RO");
        private static readonly Vector2 TopLeft = new(0, 1);
        private readonly Button[] _groups = new Button[Groups.Length];
        private readonly Button[] _pieces = new Button[6];
        private readonly TMP_Text[] _pieceLabels = new TMP_Text[6];
        private TMP_Text _title, _owned, _level, _stepLabel, _effect, _price, _condition;
        private Button _down, _up, _stepButton;
        private int _group, _piece, _selectedLevel, _step = 1;
        private PlayerUpgrades _upgrades;
        private float _nextRefresh;

        internal static GuideLevelLookup Create(Transform parent)
        {
            var root = CreateBox(parent, "GuideLevelLookup", Vector2.zero, Vector2.one, TopLeft,
                Vector2.zero, Vector2.zero, WorkshopUI.Ink);
            Stretch((RectTransform)root.transform, 0, 0, 0, 0);
            root.SetActive(false);
            var lookup = root.AddComponent<GuideLevelLookup>();
            lookup.Build();
            return lookup;
        }

        internal void Open()
        {
            if (!InstanceHandler.TryGetInstance(out _upgrades))
                _upgrades = FindAnyObjectByType<PlayerUpgrades>();
            gameObject.SetActive(true);
            SelectPiece(_piece);
        }

        private void Build()
        {
            for (int i = 0; i < _groups.Length; i++)
            {
                int group = i;
                _groups[i] = MakeButton("Group" + i, Groups[i].Title, 4 + 201 * i, 3, 195, 40,
                    () => { _group = group; SelectPiece(0); }, out _);
            }
            for (int i = 0; i < _pieces.Length; i++)
            {
                int piece = i;
                _pieces[i] = MakeButton("Piece" + i, "", 4 + i * 134, 51, 128, 40,
                    () => SelectPiece(piece), out _pieceLabels[i]);
            }

            var card = CreateBox(transform, "LevelCard", TopLeft, TopLeft, TopLeft,
                new Vector2(4, -105), new Vector2(798, 304), WorkshopUI.Panel);
            WorkshopUI.Round(card.GetComponent<Image>());
            _title = Label(card.transform, "Selection", "", 16, 10, 440, 34, 24, WorkshopUI.Cream);
            _owned = Label(card.transform, "Owned", "", 474, 10, 304, 34, 18, WorkshopUI.Muted);
            _owned.alignment = TextAlignmentOptions.Right;

            _down = MakeButton("LevelDown", "−", 22, 163, 53, 42,
                () => MoveLevel(-_step), out _);
            _level = Label(transform, "Level", "", 83, 163, 220, 42, 22, WorkshopUI.Honey);
            _level.alignment = TextAlignmentOptions.Center;
            _up = MakeButton("LevelUp", "+", 312, 163, 53, 42, () => MoveLevel(_step), out _);
            _stepButton = MakeButton("LevelStep", "", 383, 163, 190, 42, CycleStep, out _stepLabel);
            MakeButton("OwnedLevel", "Nivelul meu", 589, 163, 193, 42,
                () => { _selectedLevel = OwnedLevel; Refresh(); }, out _);

            Label(card.transform, "EffectLabel", "Efect la nivelul ales", 16, 119, 367, 26, 16, WorkshopUI.Muted);
            Label(card.transform, "PriceLabel", "Costul acestei trepte", 413, 119, 365, 26, 16, WorkshopUI.Muted);
            _effect = Label(card.transform, "Effect", "", 16, 148, 367, 53, 23, WorkshopUI.Mint);
            _price = Label(card.transform, "Price", "", 413, 148, 365, 53, 22, WorkshopUI.Honey);
            _condition = Label(card.transform, "Condition", "", 16, 211, 762, 82, 18, WorkshopUI.Cream);
        }

        private Button MakeButton(string id, string label, float x, float y, float width, float height,
            Action activate, out TMP_Text text)
        {
            var button = CreateButton(transform, id, label, TopLeft, TopLeft, TopLeft,
                new Vector2(x, -y), new Vector2(width, height), WorkshopUI.Raised, out text);
            button.onClick.AddListener(() => activate());
            return button;
        }

        private static TMP_Text Label(Transform parent, string id, string content, float x, float y,
            float width, float height, float fontSize, Color color)
        {
            var text = CreateText(parent, id, content, fontSize, TextAlignmentOptions.MidlineLeft);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = TopLeft;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            text.color = color;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = 14f;
            return text;
        }

        private UpgradeType Type => CurrentPieces[_piece].Type;
        private UpgradeDefinition Definition => _upgrades ? _upgrades.GetDefinition(Type) : null;
        private int OwnedLevel => _upgrades ? _upgrades.GetLevel(Type) : 0;
        private int Maximum => Definition && Definition.maxLevel > 0 ? Definition.maxLevel : int.MaxValue;

        private void SelectPiece(int piece)
        {
            _piece = piece;
            _step = 1;
            _selectedLevel = (int)Math.Min((long)OwnedLevel + 1, Maximum);
            for (int i = 0; i < _groups.Length; i++)
                Highlight(_groups[i], _groups[i].GetComponentInChildren<TMP_Text>(), i == _group);
            for (int i = 0; i < _pieces.Length; i++)
            {
                bool exists = i < CurrentPieces.Length;
                _pieces[i].gameObject.SetActive(exists);
                if (!exists) continue;
                _pieceLabels[i].text = CurrentPieces[i].ShortTitle;
                Highlight(_pieces[i], _pieceLabels[i], i == _piece);
            }
            Refresh();
        }

        private static void Highlight(Button button, TMP_Text label, bool active)
        {
            button.image.color = active ? WorkshopUI.Honey : WorkshopUI.Raised;
            label.color = active ? WorkshopUI.Ink : WorkshopUI.Cream;
        }

        private void MoveLevel(int offset)
        {
            _selectedLevel = (int)Math.Clamp((long)_selectedLevel + offset, 0L, Maximum);
            Refresh();
        }

        private void CycleStep()
        {
            _step = (long)_step * 10 > Maximum ? 1 : _step * 10;
            Refresh();
        }

        private void Update()
        {
            // Production and mission conditions can change behind the open field guide.
            if (Time.unscaledTime >= _nextRefresh) Refresh();
        }

        private string Rank(int level) => Type == UpgradeType.PiercingTier ?
            $"T{level + 1}" : "Nivel " + level.ToString("N0", Romanian);

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + 1f;
            _title.text = CurrentPieces[_piece].ShortTitle;
            _owned.text = $"Deținut · {Rank(OwnedLevel)}";
            _level.text = Rank(_selectedLevel);
            _stepLabel.text = $"Pas ×{_step.ToString("N0", Romanian)}";
            _down.interactable = _selectedLevel > 0;
            _up.interactable = _selectedLevel < Maximum;
            _stepButton.interactable = Maximum >= 10;
            var def = Definition;
            if (!def)
            {
                _price.text = _effect.text = "—";
                _condition.text = "Fișa folosește atelierul robotului din partida deschisă.";
                return;
            }
            _effect.text = Effect(def);
            if (_selectedLevel == 0)
            {
                _price.text = "Din start";
                _condition.text = "Aceasta este configurația de început.";
                return;
            }
            int previous = _selectedLevel - 1;
            bool storyAward = Type == UpgradeType.PiercingTier && _selectedLevel <= 4;
            _price.text = storyAward ? "Recompensă de misiune" :
                ExpeditionJournal.CreditAmount(def.GetCostBig(previous)) + " Cr";
            string requirement = storyAward ? StoryRequirement(_selectedLevel) :
                _upgrades.GetExpeditionLock(Type, previous);
            var core = CoreExpedition.Instance;
            if (Type == UpgradeType.PiercingTier && _selectedLevel == 5 && core && !core.DrillMaterialsReady)
                requirement = "După Hidră · " + core.MeteoriteProgress;
            string status = requirement ?? (_selectedLevel <= OwnedLevel ? "Treaptă deținută în această rundă." :
                "Poți cumpăra această treaptă după cea precedentă.");
            if (!storyAward && PlayerUpgrades.CopperPriceMultiplier(Type, previous) > BigDouble.One)
                status += " Prețul include majorarea de după Cupru.";
            _condition.text = status + CurrentModifiers(def);
        }

        private string CurrentModifiers(UpgradeDefinition def)
        {
            float value = def.GetStatValue(_selectedLevel);
            return Type switch
            {
                UpgradeType.InventorySpace => $" Locuri incluse din silozul tău · {PlayerUpgrades.SiloBagSlots}.",
                UpgradeType.DroneRingReach => $" Cu perforarea ta actuală, dronele ajung până în inelul {Math.Min(PlayerUpgrades.PiercingTier, _selectedLevel + 1)}.",
                UpgradeType.ShockwaveRadius when ResearchManager.ShockwaveRadiusMultiplier > 1f =>
                    $" Cu Rezonanță, unda ajunge la {(value * ResearchManager.ShockwaveRadiusMultiplier).ToString("0.#", Romanian)} m în minereu și cel mult {PlayerDash.MaxWoodShockRadius:0} m în lemn.",
                UpgradeType.DroneSpeed when ResearchManager.DroneResearchMultiplier > 1f =>
                    $" Cu AI Neural Drone, propulsia ajunge la ×{(value * ResearchManager.DroneResearchMultiplier).ToString("0.##", Romanian)}.",
                _ => ""
            };
        }

        private static string StoryRequirement(int level) => level switch
        {
            1 => "Dobori Arborele-Colos la marginea pădurii.",
            2 => "Deschizi Monolitul de cupru, la capătul carierei.",
            3 => "Montezi doi conductori și spargi Obeliscul aurifer.",
            _ => "Montezi trei turnuri și învingi Hidra prismatică."
        };

        private string Effect(UpgradeDefinition def)
        {
            float value = def.GetStatValue(_selectedLevel);
            if (!float.IsFinite(value)) return "Peste limita numerică a piesei";
            string n = value < 1000000f ? value.ToString("#,0.##", Romanian) : new BigDouble(value).Format();
            return Type switch
            {
                UpgradeType.Damage => value >= int.MaxValue ? "Peste limita loviturii" : $"{Mathf.RoundToInt(value)} daune",
                UpgradeType.InventorySpace => $"{Math.Min(int.MaxValue, Math.Round((double)value)).ToString("N0", Romanian)} locuri",
                UpgradeType.DashDistance or UpgradeType.MoveSpeed => n + " m/s",
                UpgradeType.VacuumRange => n + " m",
                UpgradeType.ShockwaveRadius => _selectedLevel == 0 ? "O singură țintă" :
                    $"{PlayerUpgrades.NodesAtShockwaveLevel(_selectedLevel)} ținte · {Mathf.Min(value, PlayerDash.MaxWoodShockRadius).ToString("0.#", Romanian)} m în lemn · {n} m în minereu",
                UpgradeType.ShredderRpm => n + " rpm",
                UpgradeType.SiloCapacity => n + " unități în siloz",
                UpgradeType.ShredderBlades => n + " lame",
                UpgradeType.DroneCount => n + " drone",
                UpgradeType.FieldRelayCount => n + " relee",
                UpgradeType.PiercingTier or UpgradeType.DroneRingReach => $"Inel {Mathf.RoundToInt(value)}",
                UpgradeType.ShredValue => $"×{n} valoare · {Math.Min(55d, 5d + 1.5d * _selectedLevel).ToString("0.#", Romanian)}% crit.",
                UpgradeType.VacuumForce => "×" + n + " tracțiune",
                UpgradeType.DroneSpeed => "×" + n + " propulsie",
                _ => n + " randament de bază"
            };
        }
    }
}
