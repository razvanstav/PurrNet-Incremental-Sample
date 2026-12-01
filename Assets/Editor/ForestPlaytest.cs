using System;
using System.Collections.Generic;
using System.IO;
using ProgressiveSample;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ForestPlaytest
{
    private const string SaveKey = "ForestPlaytest.SavePath";
    private const string StartSceneKey = "ForestPlaytest.PreviousStartScene";
    private const string PreviewRingKey = "ForestPlaytest.PreviewRing";
    private const string CoreCheckpointKey = "ForestPlaytest.CoreCheckpoint";

    static ForestPlaytest()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        if (SessionState.GetInt(PreviewRingKey, 0) > 0) EditorApplication.update += PositionMiner;
    }

    [MenuItem("Tools/Playtests/Forest to Copper (Fresh Save)", true)]
    private static bool CanStart() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("Tools/Playtests/Copper Quarry (Fresh Checkpoint)", true)]
    private static bool CanStartQuarry() => CanStart();

    [MenuItem("Tools/Playtests/Gold Frontier (Fresh Checkpoint)", true)]
    private static bool CanStartGold() => CanStart();

    [MenuItem("Tools/Playtests/Crystal Caverns (Fresh Checkpoint)", true)]
    private static bool CanStartCrystal() => CanStart();

    [MenuItem("Tools/Playtests/Forest to Copper (Fresh Save)")]
    public static void Start() => StartWithSave(null);

    [MenuItem("Tools/Playtests/Forest Art/Detailed clearing", true)]
    [MenuItem("Tools/Playtests/Forest Art/Classic clearing", true)]
    private static bool CanPreviewForest() => CanStart();

    [MenuItem("Tools/Playtests/Forest Art/Detailed clearing")]
    public static void PreviewDetailed() => PreviewForest(true);

    [MenuItem("Tools/Playtests/Forest Art/Classic clearing")]
    public static void PreviewClassic() => PreviewForest(false);

    private static void PreviewForest(bool detailed)
    {
        if (!CanStart()) return;
        var checkpoint = new GameSaveData
        {
            forestExpedition = new ForestExpeditionState { stage = ForestStage.Repaired, severedRoots = 1, loggingCampBuilt = true },
            totalItemsShredded = new BigDouble(1500),
            upgradeLevels = new List<SavedNodeLevel> { new() { id = (int)UpgradeType.DroneCount, level = 2 } }
        };
        SessionState.SetInt(ForestArtStyle.PreviewKey, detailed ? 1 : 0);
        StartWithSave(checkpoint);
    }

    [MenuItem("Tools/Playtests/Planet Art/2 - Cupru", true)]
    [MenuItem("Tools/Playtests/Planet Art/3 - Aur", true)]
    [MenuItem("Tools/Playtests/Planet Art/4 - Cristal", true)]
    [MenuItem("Tools/Playtests/Planet Art/5 - Meteorit", true)]
    [MenuItem("Tools/Playtests/Planet Art/6 - Miez cuantic", true)]
    private static bool CanPreviewPlanet() => CanStart();

    [MenuItem("Tools/Playtests/Planet Art/2 - Cupru")]
    public static void PreviewCopper() => StartPlanetPreview(ResourceType.Copper);
    [MenuItem("Tools/Playtests/Planet Art/3 - Aur")]
    public static void PreviewGold() => StartPlanetPreview(ResourceType.Gold);
    [MenuItem("Tools/Playtests/Planet Art/4 - Cristal")]
    public static void PreviewCrystal() => StartPlanetPreview(ResourceType.Crystal);
    [MenuItem("Tools/Playtests/Planet Art/5 - Meteorit")]
    public static void PreviewMeteorite() => StartPlanetPreview(ResourceType.Meteorite);
    [MenuItem("Tools/Playtests/Planet Art/6 - Miez cuantic")]
    public static void PreviewCore() => StartPlanetPreview(ResourceType.CoreMatter);

    [MenuItem("Tools/Playtests/Core Finale (Fresh Checkpoint)", true)]
    private static bool CanPreviewFinale() => CanStart();

    [MenuItem("Tools/Playtests/Core Finale (Fresh Checkpoint)")]
    public static void PreviewFinale() => StartPlanetPreview(ResourceType.CoreMatter, finale: true);

    private static void StartPlanetPreview(ResourceType resource, bool finale = false)
    {
        if (!CanStart()) return;
        int ring = BiomeRingCatalog.GetByResource(resource).RingNumber;
        var checkpoint = QuarryCheckpoint(ring > 2);
        checkpoint.upgradeLevels.RemoveAll(node => node.id == (int)UpgradeType.PiercingTier);
        checkpoint.upgradeLevels.Add(new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = ring - 1 });
        checkpoint.quarryRelayBuilt = true;
        checkpoint.quarryRelayPosition = new SavedVector3 { x = -6f, z = 273f };
        checkpoint.copperForgeTier = 2;
        if (ring == 2) checkpoint.copperExpedition = new CopperExpeditionState { surveyStage = 2, powered = true };
        if (ring >= 3)
        {
            checkpoint.goldIndustry = new GoldIndustryState { extractorBuilt = true, ingots = 200 };
            checkpoint.goldRelayPosition = new SavedVector3 { x = 5f, z = 532f };
            checkpoint.goldExpedition = new GoldExpeditionState
            {
                installedConductors = GoldExpedition.ConductorCount,
                damage = ring > 3 ? GoldExpedition.ObeliskHealth : 0,
                crystalUnlocked = ring > 3
            };
        }
        if (ring >= 4)
        {
            checkpoint.crystalIndustry = new CrystalIndustryState { goldDrillBuilt = true, capacitors = 240 };
            checkpoint.crystalRelayPosition = new SavedVector3 { x = -5f, z = 877f };
            checkpoint.crystalExpedition = new CrystalExpeditionState
            {
                installedTowers = CrystalExpedition.TowerCount,
                fracturedSegments = ring > 4 ? CrystalExpedition.TotalSegments : 0,
                meteoriteUnlocked = ring > 4
            };
        }
        if (finale)
        {
            void Level(UpgradeType type, int value)
            {
                checkpoint.upgradeLevels.RemoveAll(node => node.id == (int)type);
                checkpoint.upgradeLevels.Add(new SavedNodeLevel { id = (int)type, level = value });
            }
            Level(UpgradeType.Damage, 60);
            Level(UpgradeType.WoodPerTree, 52);
            Level(UpgradeType.MoveSpeed, 18);
            Level(UpgradeType.FieldRelayCount, 3);
            Level(UpgradeType.InventorySpace, 12);
            checkpoint.copperCoils = 1230;
            checkpoint.goldIndustry.ingots = 345;
            checkpoint.crystalIndustry.capacitors = 415;
            SessionState.SetBool(CoreCheckpointKey, true);
        }
        SessionState.SetInt(PreviewRingKey, ring);
        EditorApplication.update -= PositionMiner;
        EditorApplication.update += PositionMiner;
        StartWithSave(checkpoint);
    }

    private static void PositionMiner()
    {
        if (!EditorApplication.isPlaying || !PlayerSuck.LocalInstance || !SaveManager.Instance ||
            SaveManager.Instance.SaveFilePath != SessionState.GetString(SaveKey, "")) return;
        var ring = BiomeRingCatalog.GetByIndex(SessionState.GetInt(PreviewRingKey, 0) - 1);
        float distance = (ring.InnerRadius + ring.OuterRadius) * .5f;
        if (!ProceduralWorldRings.Instance || BiomeRingCatalog.AccessibleRadius < distance) return;
        var body = PlayerSuck.LocalInstance.GetComponent<Rigidbody>();
        var center = ProceduralWorldRings.Instance.WorldCenter;
        Vector3 spawn = SessionState.GetBool(CoreCheckpointKey, false)
            ? CoreExpedition.Instance.EntryPosition : center + Vector3.forward * distance;
        body.position = new Vector3(spawn.x, body.position.y, spawn.z);
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
        SessionState.EraseInt(PreviewRingKey);
        SessionState.EraseBool(CoreCheckpointKey);
        EditorApplication.update -= PositionMiner;
    }

    [MenuItem("Tools/Playtests/Copper Quarry (Fresh Checkpoint)")]
    public static void StartQuarry() => StartWithSave(QuarryCheckpoint(false));

    [MenuItem("Tools/Playtests/Gold Frontier (Fresh Checkpoint)")]
    public static void StartGold() => StartWithSave(QuarryCheckpoint(true));

    [MenuItem("Tools/Playtests/Crystal Caverns (Fresh Checkpoint)")]
    public static void StartCrystal()
    {
        var checkpoint = QuarryCheckpoint(true);
        checkpoint.upgradeLevels.RemoveAll(node => node.id == (int)UpgradeType.PiercingTier);
        checkpoint.upgradeLevels.Add(new SavedNodeLevel { id = (int)UpgradeType.PiercingTier, level = 3 });
        checkpoint.goldExpedition = new GoldExpeditionState
        {
            installedConductors = GoldExpedition.ConductorCount,
            damage = GoldExpedition.ObeliskHealth,
            crystalUnlocked = true
        };
        // The extractor funded both conductors and has 50 unspent coils at crystal entry.
        checkpoint.goldIndustry = new GoldIndustryState { extractorBuilt = true, extractorLifetimeCoils = 320, ingots = 1 };
        checkpoint.goldRelayPosition = new SavedVector3 { x = -10, z = 613 };
        checkpoint.copperCoils = 50;
        checkpoint.totalItemsShredded = new BigDouble(Math.Max(25200, ForestExpedition.ColossusCharge));
        checkpoint.credits = checkpoint.totalCreditsRun = checkpoint.totalCreditsAllTime = new BigDouble(50000);
        StartWithSave(checkpoint);
    }

    private static GameSaveData QuarryCheckpoint(bool monolithDefeated)
    {
        var levels = new List<SavedNodeLevel>();
        void Set(UpgradeType type, int level) => levels.Add(new SavedNodeLevel { id = (int)type, level = level });
        Set(UpgradeType.DroneCount, 2);
        Set(UpgradeType.PiercingTier, monolithDefeated ? 2 : 1);
        Set(UpgradeType.Damage, monolithDefeated ? 14 : 8);
        Set(UpgradeType.MoveSpeed, 4);
        Set(UpgradeType.InventorySpace, 4);
        Set(UpgradeType.WoodPerTree, monolithDefeated ? 11 : 4);
        Set(UpgradeType.ShredderRpm, 5);
        Set(UpgradeType.SiloCapacity, 5);
        return new GameSaveData
        {
            forestExpedition = new ForestExpeditionState
            {
                stage = ForestStage.Copper,
                loggingCampBuilt = true,
                loggingLoads = ForestExpedition.LoggingLoadsRequired
            },
            copperExpedition = monolithDefeated ? new CopperExpeditionState
            {
                powered = true,
                goldUnlocked = true,
                surveyStage = 2,
                damage = CopperExpedition.MonolithHealth
            } : null,
            copperForgeTier = monolithDefeated ? 2 : 0,
            quarryRelayBuilt = monolithDefeated,
            quarryRelayPosition = monolithDefeated ? new SavedVector3 { z = 344 } : default,
            // These checkpoints have already opened the quarry.
            totalItemsShredded = new BigDouble(ForestExpedition.ColossusCharge),
            upgradeLevels = levels
        };
    }

    private static void StartWithSave(GameSaveData checkpoint)
    {
        if (!CanStart()) return;
        var gameScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/GameScene.unity");
        if (gameScene == null) throw new FileNotFoundException("GameScene.unity");
        string folder = Path.Combine(Application.dataPath, "..", "Library", "ForestPlaytest");
        Directory.CreateDirectory(folder);
        string path = Path.GetFullPath(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json"));
        if (checkpoint != null)
            File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
        SessionState.SetString(SaveKey, path);
        SessionState.SetString(StartSceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
        EditorSceneManager.playModeStartScene = gameScene;
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || string.IsNullOrEmpty(SessionState.GetString(SaveKey, "")))
            return;
        var previousPath = SessionState.GetString(StartSceneKey, "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previousPath)
            ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousPath);
        SessionState.EraseString(StartSceneKey);
        SessionState.EraseString(SaveKey);
        SessionState.EraseInt(ForestArtStyle.PreviewKey);
        SessionState.EraseInt(PreviewRingKey);
        SessionState.EraseBool(CoreCheckpointKey);
        EditorApplication.update -= PositionMiner;
    }
}
