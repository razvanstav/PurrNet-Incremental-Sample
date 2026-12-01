using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    internal static class WorkshopUI
    {
        internal static readonly Color Ink = new Color32(27, 34, 32, 255);
        internal static readonly Color Panel = new Color32(39, 49, 45, 250);
        internal static readonly Color Raised = new Color32(55, 69, 61, 255);
        internal static readonly Color Cream = new Color32(255, 246, 222, 255);
        internal static readonly Color Muted = new Color32(202, 209, 193, 255);
        internal static readonly Color Honey = new Color32(255, 202, 112, 255);
        internal static readonly Color Mint = new Color32(161, 225, 180, 255);

        private static TMP_FontAsset _bodyFont;
        private static TMP_FontAsset _journalFont;
        private static Sprite _roundedPanel;
        private static Texture2D _specimens;
        private const string ReducedMotionKey = "Setting_ReducedMotion";
        internal static bool ReducedMotion { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LoadMotionPreference() =>
            ReducedMotion = PlayerPrefs.GetInt(ReducedMotionKey, 0) != 0;

        internal static void SetReducedMotion(bool reduced)
        {
            ReducedMotion = reduced;
            PlayerPrefs.SetInt(ReducedMotionKey, reduced ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal static bool MenuOpen => CoreVictoryUI.BlocksGameInput || MissionMapUI.IsOpen ||
            (ResearchAndPrestigeUI.Instance && ResearchAndPrestigeUI.Instance.IsOpen) ||
            (SettingsModalUI.Instance && SettingsModalUI.Instance.IsOpen) ||
            (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen);

        internal static TMP_FontAsset BodyFont => _bodyFont ? _bodyFont :
            (_bodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF"));

        internal static TMP_FontAsset JournalFont => _journalFont ? _journalFont :
            (_journalFont = Resources.Load<TMP_FontAsset>("Spectral-SemiBold SDF"));

        internal static void Round(Image image)
        {
            if (!_roundedPanel) _roundedPanel = Resources.Load<Sprite>("WorkshopPanel");
            image.sprite = _roundedPanel;
            image.type = Image.Type.Sliced;
        }

        internal static RawImage ResourcePortrait(Transform parent, ResourceType type)
        {
            if (!_specimens) _specimens = Resources.Load<Texture2D>("ExpeditionMaterials");
            var go = new GameObject("Material", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<RawImage>();
            image.texture = _specimens;
            image.raycastTarget = false;
            image.uvRect = SpecimenTile(type);
            return image;
        }

        internal static Rect SpecimenTile(ResourceType type)
        {
            int i = (int)type;
            return new Rect(i % 3 / 3f, (1 - i / 3) * .5f, 1f / 3f, .5f);
        }
    }
}
