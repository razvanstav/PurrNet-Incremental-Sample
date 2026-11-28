using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public class UpgradeEntryView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshProUGUI _statText;
        [SerializeField] private TextMeshProUGUI _costText;
        [SerializeField] private Button _buyButton;

        private UpgradeDefinition _definition;
        private PlayerUpgrades _upgrades;

        public void Initialize(UpgradeDefinition definition, PlayerUpgrades upgrades)
        {
            _definition = definition;
            _upgrades = upgrades;
            _titleText.text = definition.title;
            _buyButton.onClick.RemoveAllListeners();
            _buyButton.onClick.AddListener(OnBuyClicked);
        }

        public void Refresh(int legacyWoodUnused)
        {
            RefreshBig(_upgrades != null ? _upgrades.currentCredits : BigDouble.Zero);
        }

        public void RefreshBig(BigDouble currentCredits)
        {
            if (_definition == null || _upgrades == null) return;

            int level = _upgrades.GetLevel(_definition.upgradeType);
            bool maxed = _upgrades.IsMaxed(_definition);

            string lvlBadge = _definition.maxLevel > 0
                ? $" <size=75%><color=#94A3B8>[Niv. {level}/{_definition.maxLevel}]</color></size>"
                : $" <size=75%><color=#94A3B8>[Niv. {level}]</color></size>";

            _titleText.text = _definition.title + lvlBadge;

            if (_definition.upgradeType == UpgradeType.WinGame)
            {
                if (level > 0)
                {
                    _statText.text = "Franciză deblocată!";
                    _costText.text = "COMPLET";
                    _buyButton.interactable = false;
                    return;
                }

                _statText.text = "Atinge primul Milion măcinat!";
                BigDouble winCost = _definition.GetCostBig(0);
                _costText.text = $"{winCost.Format()} Cr";
                _buyButton.interactable = currentCredits >= winCost;
                return;
            }

            float current = _definition.GetStatValue(level);
            if (maxed)
            {
                _statText.text = $"{FormatStat(current)} (MAX)";
                _costText.text = "MAX";
                _buyButton.interactable = false;
                return;
            }

            int targetCount = UpgradeShopView.CurrentBuyMultiplier;
            int maxLvl = _definition.maxLevel > 0 ? _definition.maxLevel : level + targetCount;
            int remainingCap = Mathf.Max(1, maxLvl - level);
            int maxDesired = Mathf.Min(targetCount, remainingCap);

            // Calculate how many levels (1..maxDesired) player can afford right now
            int previewLevels = 1;
            BigDouble previewTotalCost = _definition.GetCostBig(level);

            if (maxDesired > 1 && currentCredits >= previewTotalCost)
            {
                BigDouble runningCost = previewTotalCost;
                for (int step = 1; step < maxDesired; step++)
                {
                    BigDouble stepCost = _definition.GetCostBig(level + step);
                    if (currentCredits < runningCost + stepCost)
                        break;
                    runningCost += stepCost;
                    previewLevels++;
                }
                previewTotalCost = runningCost;
            }

            float next = _definition.GetStatValue(level + previewLevels);
            string countBadge = previewLevels > 1 ? $" <color=#7DD3FC>(+{previewLevels})</color>" : "";
            string milestoneHint = (_definition.grantMilestoneEvery10 && (((level / 10) < ((level + previewLevels) / 10))))
                ? " <color=#FFD166>★ x1.35!</color>"
                : "";

            _statText.text = $"{FormatStat(current)}  \u2192  {FormatStat(next)}{countBadge}{milestoneHint}";
            _costText.text = $"{previewTotalCost.Format()} Cr";
            _buyButton.interactable = currentCredits >= _definition.GetCostBig(level);
        }

        private string FormatStat(float value)
        {
            if (_definition != null && _definition.upgradeType == UpgradeType.PiercingTier)
            {
                int tier = Mathf.Clamp(Mathf.RoundToInt(value), 1, BiomeRingCatalog.RingCount);
                var ring = BiomeRingCatalog.GetByIndex(tier - 1);
                var res = ResourceCatalog.Get(ring.ResourceType);
                return $"Tier {tier} ({res.ShortNameRO})";
            }
            if (_definition != null && _definition.upgradeType == UpgradeType.DroneRingReach)
            {
                int reach = Mathf.Clamp(Mathf.RoundToInt(value), 1, BiomeRingCatalog.RingCount);
                var ring = BiomeRingCatalog.GetByIndex(reach - 1);
                var res = ResourceCatalog.Get(ring.ResourceType);
                return $"Inel {reach} ({res.ShortNameRO})";
            }
            if (_definition != null && _definition.upgradeType == UpgradeType.DroneCount)
            {
                int n = Mathf.RoundToInt(value);
                return n == 1 ? "1 dronă" : $"{n} drone";
            }
            if (_definition != null && (_definition.upgradeType == UpgradeType.ShredValue || _definition.upgradeType == UpgradeType.DroneSpeed))
                return $"x{value:F2}";
            if (_definition != null && _definition.upgradeType == UpgradeType.ShredderRpm)
                return $"{Mathf.RoundToInt(value)} RPM";
            if (_definition != null && _definition.upgradeType == UpgradeType.VacuumRange)
                return $"{value:F1}m";

            if (value >= 1000f)
                return new BigDouble(value).Format();

            return Mathf.Abs(value - Mathf.Round(value)) < 0.05f
                ? Mathf.RoundToInt(value).ToString()
                : value.ToString("F1");
        }

        private void OnBuyClicked()
        {
            if (_upgrades == null || _definition == null) return;
            _upgrades.TryPurchaseUpgrade(_definition.upgradeType, UpgradeShopView.CurrentBuyMultiplier);
        }
    }
}
