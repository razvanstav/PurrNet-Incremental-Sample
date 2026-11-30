using UnityEngine;

namespace ProgressiveSample
{
    public static class ForestArtStyle
    {
        private const string Preference = "Setting_DetailedForest";
        public static bool Preferred => PlayerPrefs.GetInt(Preference, 1) != 0;
        public static bool Detailed { get; private set; }
#if UNITY_EDITOR
        public const string PreviewKey = "ForestPlaytest.ArtStyle";
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SelectForSession()
        {
            Detailed = Preferred;
#if UNITY_EDITOR
            Detailed = UnityEditor.SessionState.GetInt(PreviewKey, Detailed ? 1 : 0) != 0;
#endif
        }

        public static void ChooseForNextSession(bool detailed)
        {
            PlayerPrefs.SetInt(Preference, detailed ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
