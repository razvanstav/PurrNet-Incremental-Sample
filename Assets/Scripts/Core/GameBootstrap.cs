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
            Application.quitting -= FinishNetworkReceives;
            Application.quitting += FinishNetworkReceives;
            BootstrapCurrentScene();
        }

        private static void FinishNetworkReceives()
        {
            var network = NetworkManager.main;
            if (!network) return;

            // PurrNet defers spawn messages until its next tick. Finish that work while the
            // host still owns its objects and the scene accepts spawns. OnDestroy closes the transport.
            network.GetConnectionBroadcaster(asServer: true)?.Disable(asServer: true);
            network.GetConnectionBroadcaster(asServer: false)?.Disable(asServer: false);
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
                host.AddComponent<ForestExpedition>();
                host.AddComponent<ForestLoggingCamp>();
                host.AddComponent<CopperExpedition>();
                host.AddComponent<GoldExpedition>();
                host.AddComponent<CrystalExpedition>();
                host.AddComponent<CoreExpedition>();
                host.AddComponent<WorldEventManager>();
                host.AddComponent<DroneFleetManager>();
                host.AddComponent<FieldRelayManager>();
                host.AddComponent<RuntimeHUDBuilder>();
                host.AddComponent<TacticalRadarUI>();
                host.AddComponent<MissionMapUI>();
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
    /// Supplies the Romanian letters and HUD symbols missing from the game's display font.
    /// </summary>
    public class RomanianFontFallbackInstaller : MonoBehaviour
    {
        private readonly List<TMP_FontAsset> _ownedFonts = new();
        private List<TMP_FontAsset> _globalFallbacks;

        private void Awake()
        {
            InstallFallback();
        }

        private void OnDestroy()
        {
            foreach (var font in _ownedFonts)
            {
                _globalFallbacks.Remove(font);
                Destroy(font);
            }
        }

        private void InstallFallback()
        {
            try
            {
                _globalFallbacks = TMP_Settings.fallbackFontAssets ??= new List<TMP_FontAsset>();
                string missing = "ăâîșțĂÂÎȘȚ→•★✓⚡";
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
                (string family, string style)[] candidates =
                {
                    ("Arial", "Regular"), ("Segoe UI Symbol", "Regular"),
                    ("DejaVu Sans", "Book"), ("Helvetica Neue", "Regular"),
                    ("Apple Symbols", "Regular"), ("Noto Sans", "Regular"),
                    ("Noto Sans Symbols 2", "Regular"), ("Liberation Sans", "Regular")
                };

                foreach (var (family, style) in candidates)
                {
                    if (!installed.Contains(family)) continue;
                    var font = TMP_FontAsset.CreateFontAsset(family, style, 64);
                    if (font == null) continue;
                    font.name = family + " Runtime SDF";
                    font.hideFlags = HideFlags.DontSave;
                    font.TryAddCharacters(missing, out string remaining);
                    if (remaining.Length == missing.Length)
                    {
                        Destroy(font);
                        continue;
                    }
                    _globalFallbacks.Add(font);
                    _ownedFonts.Add(font);
                    missing = remaining;
                    if (missing.Length == 0) break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RomanianFontFallbackInstaller] Fallback indisponibil: {ex.Message}");
            }
        }
    }
}
