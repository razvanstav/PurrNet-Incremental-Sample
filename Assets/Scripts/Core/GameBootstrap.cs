using PurrNet;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProgressiveSample
{
    /// <summary>
    /// Zero-configuration runtime bootstrapper: automatically spawns Solo managers
    /// (EconomyManager, SaveManager, FloatingTextManager, RuntimeHUDBuilder) whenever GameScene loads.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BootstrapCurrentScene();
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
                host.AddComponent<EconomyManager>();
                host.AddComponent<SaveManager>();
                host.AddComponent<FloatingTextManager>();
                host.AddComponent<RuntimeHUDBuilder>();
            }

            // Ensure MegaShredderController is attached to Base
            if (baseObj != null && !baseObj.TryGetComponent<MegaShredderController>(out _))
            {
                baseObj.gameObject.AddComponent<MegaShredderController>();
            }

            // Load persisted progress if PlayerUpgrades is already present
            var upgrades = Object.FindFirstObjectByType<PlayerUpgrades>();
            if (upgrades != null && SaveManager.Instance != null)
            {
                SaveManager.Instance.LoadIfAvailable(upgrades);
            }

            if (InstanceHandler.TryGetInstance(out HUDView hud) && EconomyManager.Instance != null)
            {
                hud.UpdateBaseCredits(EconomyManager.Instance.Credits);
            }
        }
    }
}
