using System;
using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    /// <summary>
    /// Zero-configuration runtime bootstrapper: automatically spawns Solo managers
    /// (EconomyManager, SaveManager, FloatingTextManager, RuntimeHUDBuilder) whenever GameScene loads,
    /// and registers a dynamic OS font fallback so Romanian diacritics and symbols render crisply.
    /// </summary>
    public static class GameBootstrap
    {
        private static bool _displayConfigured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _displayConfigured = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            ApplyHighResDisplayDefaults();
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BootstrapCurrentScene();
        }

        private static void ApplyHighResDisplayDefaults()
        {
            if (_displayConfigured) return;
            _displayConfigured = true;

            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
#if !UNITY_EDITOR
            if (Display.main != null && Display.main.systemWidth > 0 && Display.main.systemHeight > 0)
            {
                int nativeW = Display.main.systemWidth;
                int nativeH = Display.main.systemHeight;
                if (Screen.width < nativeW || Screen.height < nativeH)
                    Screen.SetResolution(nativeW, nativeH, FullScreenMode.FullScreenWindow);
            }
#endif
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BootstrapCurrentScene();
        }

        private static void BootstrapCurrentScene()
        {
            // Only bootstrap in gameplay scenes containing Base or ResourceSpawner
            var baseObj = Object.FindFirstObjectByType<Base>();
            var spawner = Object.FindFirstObjectByType<ResourceSpawner>();
            if (baseObj == null && spawner == null)
                return;

            if (EconomyManager.Instance == null)
            {
                var host = new GameObject("[SoloIncrementalSystems]");
                host.AddComponent<RomanianFontFallbackInstaller>();
                host.AddComponent<ProceduralAudioBank>();
                host.AddComponent<WorldVfxManager>();
                host.AddComponent<EconomyManager>();
                host.AddComponent<ResearchManager>();
                host.AddComponent<MarketManager>();
                host.AddComponent<AlloyRefineryController>();
                host.AddComponent<PrestigeManager>();
                host.AddComponent<ContractManager>();
                host.AddComponent<SaveManager>();
                host.AddComponent<FloatingTextManager>();
                host.AddComponent<ProceduralWorldRings>();
                host.AddComponent<WorldEventManager>();
                host.AddComponent<DroneFleetManager>();
                host.AddComponent<FieldRelayManager>();
                host.AddComponent<RuntimeHUDBuilder>();
                host.AddComponent<TacticalRadarUI>();
                host.AddComponent<ResearchAndPrestigeUI>();
                host.AddComponent<SettingsModalUI>();
            }

            // Ensure MegaShredderController is attached to Base and economy bindings are wired
            if (baseObj != null)
            {
                if (!baseObj.TryGetComponent<MegaShredderController>(out _))
                    baseObj.gameObject.AddComponent<MegaShredderController>();
                baseObj.EnsureEconomySubscription();
            }

            // Load persisted progress if PlayerUpgrades is already present
            var upgrades = Object.FindFirstObjectByType<PlayerUpgrades>();
            if (upgrades != null)
            {
                upgrades.EnsureEconomySubscription();
                if (SaveManager.Instance != null)
                    SaveManager.Instance.LoadIfAvailable(upgrades);
            }

            if (InstanceHandler.TryGetInstance(out HUDView hud) && EconomyManager.Instance != null)
            {
                hud.UpdateBaseCredits(EconomyManager.Instance.Credits);
            }
        }
    }

    /// <summary>
    /// Installs a dynamic runtime OS fallback TMP_FontAsset so static SDF fonts (like Scribble Show)
    /// render Romanian diacritics (ă â î ș ț Ă Â Î Ș Ț) and Unicode UI icons (→ • ★) cleanly,
    /// and removes the runtime reference on destroy so Editor font assets are never dirtied.
    /// </summary>
    public class RomanianFontFallbackInstaller : MonoBehaviour
    {
        private TMP_FontAsset _dynamicFallback;
        private readonly List<TMP_FontAsset> _patchedFonts = new();
        private bool _addedToGlobalSettings;

        private void Awake()
        {
            InstallFallback();
        }

        private void OnDestroy()
        {
            if (_dynamicFallback == null) return;

            if (_addedToGlobalSettings && TMP_Settings.fallbackFontAssets != null)
                TMP_Settings.fallbackFontAssets.Remove(_dynamicFallback);

            for (int i = 0; i < _patchedFonts.Count; i++)
            {
                var font = _patchedFonts[i];
                if (font != null && font.fallbackFontAssetTable != null)
                    font.fallbackFontAssetTable.Remove(_dynamicFallback);
            }
            _patchedFonts.Clear();

            Destroy(_dynamicFallback);
            _dynamicFallback = null;
        }

        private void InstallFallback()
        {
            try
            {
                string[] preferredOsFonts =
                {
                    "Arial",
                    "Helvetica Neue",
                    "Helvetica",
                    "Segoe UI",
                    "DejaVu Sans",
                    "Liberation Sans"
                };

                Font osFont = Font.CreateDynamicFontFromOSFont(preferredOsFonts, 64);
                if (osFont == null)
                {
                    string[] installed = Font.GetOSInstalledFontNames();
                    if (installed != null && installed.Length > 0)
                        osFont = Font.CreateDynamicFontFromOSFont(installed[0], 64);
                }

                if (osFont == null)
                    return;

                _dynamicFallback = TMP_FontAsset.CreateFontAsset(osFont);
                if (_dynamicFallback == null)
                    return;

                _dynamicFallback.name = "RuntimeRomanianFallback_SDF";
                _dynamicFallback.hideFlags = HideFlags.DontSave;

                if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(_dynamicFallback))
                {
                    TMP_Settings.fallbackFontAssets.Add(_dynamicFallback);
                    _addedToGlobalSettings = true;
                }

                var loadedFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                for (int i = 0; i < loadedFonts.Length; i++)
                {
                    var font = loadedFonts[i];
                    if (font == null || font == _dynamicFallback) continue;
                    font.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                    if (!font.fallbackFontAssetTable.Contains(_dynamicFallback))
                    {
                        font.fallbackFontAssetTable.Add(_dynamicFallback);
                        _patchedFonts.Add(font);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RomanianFontFallbackInstaller] Fallback indisponibil: {ex.Message}");
            }
        }
    }
}
