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

        private float _lastCreditsPunchTime = -10f;

        private void Awake()
        {
            InstanceHandler.RegisterInstance(this);
            if (_currentWoodFill)
                _currentWoodFill.localScale = new Vector3(0, 1, 1);
            if (_baseWoodCountText)
                _baseWoodCountText.text = "0 Cr";
        }

        private void OnDestroy()
        {
            if (InstanceHandler.TryGetInstance(out HUDView otherView) && otherView == this)
                InstanceHandler.UnregisterInstance<HUDView>();
        }

        public void UpdateProgressBar(float maxCapacityStep)
        {
            if (!_currentWoodFill || !_currentWoodParent) return;
            _currentWoodFill.TweenScale(new Vector3(Mathf.Clamp01(maxCapacityStep), 1, 1), 0.25f);
            _currentWoodParent.TweenComplete();
            _currentWoodParent.TweenPunchScale(Vector3.one * 0.05f, 0.1f);
        }

        public void UpdateBaseWoodCount(int count)
        {
            UpdateBaseCredits(new BigDouble(count));
        }

        public void UpdateBaseCredits(BigDouble credits)
        {
            if (!_baseWoodCountText) return;
            _baseWoodCountText.text = $"{credits.Format()} Cr";
            if (Time.unscaledTime - _lastCreditsPunchTime >= 0.22f)
            {
                _lastCreditsPunchTime = Time.unscaledTime;
                _baseWoodCountText.transform.TweenComplete();
                _baseWoodCountText.transform.TweenPunchScale(Vector3.one * 0.08f, 0.16f);
            }
        }
    }
}
