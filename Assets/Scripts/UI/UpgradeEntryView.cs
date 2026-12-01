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

            var offer = WorkshopOffer.Read(_upgrades, _definition, currentCredits);
            string title = _upgrades.IsDroneRepair(_definition.upgradeType) ? "Repară drona" : _definition.title;
            _titleText.text = $"{title} <size=75%>{offer.Level}</size>";
            _statText.text = offer.Effect;
            _costText.text = offer.Price;
            _buyButton.interactable = offer.CanBuy || offer.HasMission && MissionMapUI.Instance != null;
        }

        private void OnBuyClicked()
        {
            if (_upgrades == null || _definition == null) return;
            if (!_upgrades.IsMaxed(_definition) && _upgrades.GetExpeditionLock(_definition.upgradeType) != null)
            {
                MissionMapUI.Instance?.Show();
                return;
            }
            _upgrades.TryPurchaseUpgrade(_definition.upgradeType);
        }
    }
}
