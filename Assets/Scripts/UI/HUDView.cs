using PurrNet;
using TMPro;
using UnityEngine;

namespace ProgressiveSample
{
    public class HUDView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _baseWoodCountText;
        [SerializeField] private Transform _currentWoodFill;
        [SerializeField] private Transform _currentWoodParent;

        private TMP_Text _compactCredits;
        private BigDouble _credits;

        private void Awake()
        {
            InstanceHandler.RegisterInstance(this);
            if (_currentWoodFill)
                _currentWoodFill.localScale = new Vector3(0, 1, 1);
            UpdateBaseCredits(BigDouble.Zero);
        }

        private void OnDestroy()
        {
            if (InstanceHandler.TryGetInstance(out HUDView otherView) && otherView == this)
                InstanceHandler.UnregisterInstance<HUDView>();
        }

        public void UpdateProgressBar(float maxCapacityStep)
        {
            if (_compactCredits || !_currentWoodFill || !_currentWoodParent) return;
            _currentWoodFill.TweenScale(new Vector3(Mathf.Clamp01(maxCapacityStep), 1, 1), 0.25f);
            _currentWoodParent.TweenComplete();
            _currentWoodParent.TweenPunchScale(Vector3.one * 0.05f, 0.1f);
        }

        public void UpdateBaseWoodCount(int count)
        {
            UpdateBaseCredits(new BigDouble(count));
        }

        public void UseCompactReadouts(TMP_Text credits)
        {
            if (!credits) return;
            _compactCredits = credits;
            if (_baseWoodCountText && _baseWoodCountText.transform.parent)
                _baseWoodCountText.transform.parent.gameObject.SetActive(false);
            if (_currentWoodParent)
                _currentWoodParent.gameObject.SetActive(false);
            UpdateBaseCredits(_credits);
        }

        public void UpdateBaseCredits(BigDouble credits)
        {
            _credits = credits;
            var readout = _compactCredits ? _compactCredits : _baseWoodCountText;
            if (readout) readout.text = $"{credits.Format()} Cr";
        }
    }
}
