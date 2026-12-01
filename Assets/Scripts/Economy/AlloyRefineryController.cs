using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    public readonly struct AlloyRecipeInfo
    {
        public readonly AlloyType AlloyType;
        public readonly string NameRO;
        public readonly ResourceType PrimaryInput;
        public readonly double InputUnits;
        public readonly double ValueMultiplierOverRaw;

        public AlloyRecipeInfo(AlloyType alloyType, string nameRO, ResourceType primaryInput, double inputUnits, double valueMultiplierOverRaw)
        {
            AlloyType = alloyType;
            NameRO = nameRO;
            PrimaryInput = primaryInput;
            InputUnits = inputUnits;
            ValueMultiplierOverRaw = valueMultiplierOverRaw;
        }
    }

    /// <summary>
    /// Automatic Alloy Refinery unlocked via Research (Cuptor Industrial de Aliaje).
    /// Periodically smelts raw Silo resources into high-value industrial Alloys (8 AlloyType tiers),
    /// renders a glowing procedural furnace next to the Mega-Shredder, and pays premium Credits.
    /// </summary>
    public class AlloyRefineryController : MonoBehaviour
    {
        public static AlloyRefineryController Instance { get; private set; }
        public const int CopperPerCoil = 8;

        private static readonly AlloyRecipeInfo[] Recipes =
        {
            new(AlloyType.DenseBriquette,       "Brichetă Biomasă",        ResourceType.Wood,       10.0, 1.65),
            new(AlloyType.CopperCoil,           "Bobină de Cupru",         ResourceType.Copper,     CopperPerCoil, 1.85),
            new(AlloyType.PureBronzeCoin,       "Monedă Bronz Pur",        ResourceType.Copper,     14.0, 2.05),
            new(AlloyType.ImperialBullion,      "Lingou Imperial",         ResourceType.Gold,       EconomyManager.GoldPerIngot, 2.25),
            new(AlloyType.PhotonicCapacitor,    "Condensator Fotonic",     ResourceType.Crystal,    EconomyManager.CrystalPerCapacitor, 2.55),
            new(AlloyType.OverchargedCell,      "Celulă Supraîncărcată",   ResourceType.Crystal,    9.0,  2.80),
            new(AlloyType.OrbitalTitaniumPlate, "Placă Titan Orbital",     ResourceType.Meteorite,  4.0,  3.10),
            new(AlloyType.SingularityCore,      "Nucleu Singularitate",    ResourceType.CoreMatter, 3.0,  3.60)
        };

        private float _smeltTimer;
        private float _deliveryBoostSeconds;
        private long _totalAlloysCrafted;
        private GameObject _furnaceRoot;
        private Material _furnaceGlowMat;
        private Transform _furnaceCoreVisual;
        private Transform _draftFan;
        private CopperCoilRack _coilRack;
        private AlloyRecipeInfo? _activeRecipe;

        public static IReadOnlyList<AlloyRecipeInfo> AllRecipes => Recipes;
        public Vector3 BaseForgePosition => _furnaceRoot ? _furnaceRoot.transform.position :
            (MegaShredderController.Instance ? MegaShredderController.Instance.transform.position : Vector3.zero)
                + new Vector3(2.45f, 0f, -1.65f);
        public long TotalAlloysCrafted => _totalAlloysCrafted;
        internal void RecordWorkshopAlloys(long amount) =>
            _totalAlloysCrafted += Math.Min(amount, long.MaxValue - _totalAlloysCrafted);
        public string ActiveRecipeNameRO
        {
            get
            {
                if (_activeRecipe is AlloyRecipeInfo recipe)
                    return recipe.AlloyType == AlloyType.CopperCoil && EconomyManager.RoutesToCopperForge(ResourceType.Copper)
                        ? recipe.NameRO : $"{recipe.NameRO} (×{recipe.ValueMultiplierOverRaw:0.##})";
                return EconomyManager.RoutesToCopperForge(ResourceType.Copper)
                    ? $"Cupru brut {EconomyManager.Instance?.CopperOre:0.#}/{CopperPerCoil}"
                    : "Așteaptă resurse în siloz";
            }
        }
        internal bool IsSmelting => _activeRecipe.HasValue;
        internal bool IsForgingCoils => _activeRecipe?.AlloyType == AlloyType.CopperCoil;
        public float SmeltProgressNormalized => Mathf.Clamp01(_smeltTimer / SmeltIntervalSeconds);

        internal static int FurnaceLevel => Mathf.Max(ResearchManager.AlloyRefineryLevel,
            EconomyManager.RoutesToCopperForge(ResourceType.Copper) ? 1 : 0);

        public int CopperCoilsPerCycle => Mathf.Clamp(FurnaceLevel, 1, 5) + (EconomyManager.Instance?.CopperForgeTier ?? 0);

        private static bool CopperWorkshopOpen => ForestExpedition.Instance && ForestExpedition.Instance.CopperUnlocked;

        internal static bool WithinForgeRange(Vector3 player, Vector3 station)
        {
            var delta = new Vector2(player.x - station.x, player.z - station.z);
            return delta.sqrMagnitude <= FieldRelayManager.ForgeUpgradeRange * FieldRelayManager.ForgeUpgradeRange;
        }

        public bool TryForgeCopperWedge(Vector3 playerPosition)
        {
            var economy = EconomyManager.Instance;
            if (!economy || !CopperWorkshopOpen || WorkshopUI.MenuOpen) return false;
            Vector3 station;
            var relays = FieldRelayManager.Instance;
            if (relays && relays.QuarryRelayBuilt && WithinForgeRange(playerPosition, relays.QuarryRelayPosition))
                station = relays.QuarryRelayPosition;
            else if (_furnaceRoot && _furnaceRoot.activeSelf && WithinForgeRange(playerPosition, _furnaceRoot.transform.position))
                station = _furnaceRoot.transform.position;
            else return false;

            if (!economy.TryEquipCopperWedge())
            {
                string hint = economy.HasCopperWedge ? "Ai deja o pană de minerit." : "Pentru o pană îți trebuie o bobină.";
                FloatingTextManager.Spawn(station + Vector3.up * 2.2f, hint, WorkshopUI.Honey);
                return false;
            }

            SaveManager.Instance?.SaveGame();
            ProceduralAudioBank.PlayAlloyCrafted();
            WorldVfxManager.SpawnFurnaceEmbers(station + Vector3.up * 1.35f);
            FloatingTextManager.Spawn(station + Vector3.up * 2.2f, "Pană echipată · țintește fisura", WorkshopUI.Mint);
            return true;
        }

        public void NotifyConnectedCopperDelivery(double acceptedOre)
        {
            if (!double.IsFinite(acceptedOre) || acceptedOre <= 0) return;
            _deliveryBoostSeconds = (float)Math.Min(SmeltIntervalSeconds, _deliveryBoostSeconds + acceptedOre * .3 / CopperPerCoil);
        }

        public float SmeltIntervalSeconds
        {
            get
            {
                int lvl = FurnaceLevel;
                if (lvl <= 0) return 999f;
                return Mathf.Clamp(4.8f - (lvl - 1) * 0.72f, 1.6f, 4.8f);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (_furnaceGlowMat != null)
            {
                Destroy(_furnaceGlowMat);
                _furnaceGlowMat = null;
            }
            if (_furnaceRoot != null)
                Destroy(_furnaceRoot);
        }

        private void Update()
        {
            int level = FurnaceLevel;
            bool copperWorkshop = CopperWorkshopOpen;
            if (level <= 0 && !copperWorkshop)
            {
                _activeRecipe = null;
                if (_furnaceRoot != null && _furnaceRoot.activeSelf)
                    _furnaceRoot.SetActive(false);
                return;
            }

            EnsureFurnaceVisualBuilt();
            if (_furnaceRoot != null && !_furnaceRoot.activeSelf)
                _furnaceRoot.SetActive(true);
            if (copperWorkshop && _coilRack == null)
                _coilRack = new CopperCoilRack(_furnaceRoot.transform);
            _coilRack?.Tick(copperWorkshop && EconomyManager.Instance && EconomyManager.Instance.CopperCoils > 0);

            if (copperWorkshop && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame &&
                PlayerSuck.LocalInstance && !WorkshopUI.MenuOpen && InputManager.Instance &&
                InputManager.Instance.GameControls.Attack.enabled)
            {
                var from = PlayerSuck.LocalInstance.transform.position;
                if (BiomeRingCatalog.GetAtPosition(from).ResourceType != ResourceType.Gold) TryForgeCopperWedge(from);
            }

            if (level <= 0) _activeRecipe = null;
            AnimateFurnace();
            if (level <= 0) return;

            if (!TryPeekNextAvailableRecipe(out var nextRecipe))
            {
                _activeRecipe = null;
                _smeltTimer = Mathf.MoveTowards(_smeltTimer, 0f, Time.deltaTime * 2f);
                return;
            }

            bool storeCoil = nextRecipe.AlloyType == AlloyType.CopperCoil && EconomyManager.RoutesToCopperForge(ResourceType.Copper);
            _activeRecipe = nextRecipe;
            _smeltTimer += Time.deltaTime;
            if (storeCoil && _deliveryBoostSeconds > 0f)
            {
                float bonus = Mathf.Min(_deliveryBoostSeconds, Time.deltaTime * .4f);
                _deliveryBoostSeconds -= bonus;
                _smeltTimer += bonus;
            }
            float interval = SmeltIntervalSeconds;
            if (_smeltTimer < interval) return;
            _smeltTimer -= interval;

            Smelt(nextRecipe, level, storeCoil);
        }

        private static bool TryPeekNextAvailableRecipe(out AlloyRecipeInfo found)
        {
            found = default;
            var econ = EconomyManager.Instance;
            if (econ == null) return false;
            if (EconomyManager.RoutesToCopperForge(ResourceType.Copper) && econ.CopperOre >= CopperPerCoil &&
                econ.CopperCoils < int.MaxValue)
            {
                found = Recipes[(int)AlloyType.CopperCoil];
                return true;
            }
            if (ResearchManager.AlloyRefineryLevel <= 0 || econ.TotalSiloStored < 3.0) return false;

            for (int i = Recipes.Length - 1; i >= 0; i--)
            {
                if (econ.GetSiloAmount(Recipes[i].PrimaryInput) >= Recipes[i].InputUnits)
                {
                    found = Recipes[i];
                    return true;
                }
            }
            return false;
        }

        private void Smelt(AlloyRecipeInfo recipe, int refineryLevel, bool storeCoil)
        {
            var econ = EconomyManager.Instance;
            int batchCount = Mathf.Clamp(refineryLevel, 1, 5);
            string result;
            if (storeCoil)
            {
                int crafted = econ.ForgeCopperCoils(CopperCoilsPerCycle);
                if (crafted == 0) return;
                _totalAlloysCrafted += crafted;
                _coilRack?.ReceiveBatch();
                result = $"+{crafted} bobine · Stoc {econ.CopperCoils}";
            }
            else
            {
                int crafted = (int)Math.Min(batchCount, Math.Floor(econ.GetSiloAmount(recipe.PrimaryInput) / recipe.InputUnits));
                if (crafted <= 0) return;

                double unitsUsed = crafted * recipe.InputUnits;
                double taken = econ.TryConsumeResourceFromSilo(recipe.PrimaryInput, unitsUsed);
                if (taken <= 0.001) return;

                var resInfo = ResourceCatalog.Get(recipe.PrimaryInput);
                double levelBonus = 1.0 + (refineryLevel - 1) * 0.20;
                BigDouble unitVal = new BigDouble(
                                        resInfo.BaseValueCr
                                        * recipe.ValueMultiplierOverRaw
                                        * levelBonus
                                        * PlayerUpgrades.ShredValueMultiplier
                                        * econ.GetMarketMultiplier(recipe.PrimaryInput))
                                    * econ.PrestigeGlobalMultiplierBig;

                BigDouble payout = new BigDouble(taken) * unitVal;
                econ.AddCredits(payout, countAsIncome: true);
                _totalAlloysCrafted += crafted;
                result = $"ALIAJ: {recipe.NameRO} +{payout.Format()} Cr";
            }

            if (_furnaceRoot == null) return;
            _furnaceRoot.transform.TweenComplete();
            _furnaceRoot.transform.TweenPunchScale(new Vector3(0.08f, 0.10f, 0.08f), 0.16f);
            WorldVfxManager.SpawnFurnaceEmbers(_furnaceRoot.transform.position + Vector3.up * 1.35f);
            ProceduralAudioBank.PlayAlloyCrafted();
            FloatingTextManager.Spawn(_furnaceRoot.transform.position + Vector3.up * 1.95f, result,
                new Color(1.00f, 0.72f, 0.25f), 1.05f, 1.20f);
        }

        public void ProcessOfflineCopper(double elapsed)
        {
            if (!EconomyManager.RoutesToCopperForge(ResourceType.Copper) || elapsed <= 0 || EconomyManager.Instance == null)
                return;
            double cycles = Math.Floor(elapsed / SmeltIntervalSeconds);
            int maxCoils = (int)Math.Min(int.MaxValue, cycles * CopperCoilsPerCycle);
            _totalAlloysCrafted += EconomyManager.Instance.ForgeCopperCoils(maxCoils);
        }

        private void EnsureFurnaceVisualBuilt()
        {
            if (_furnaceRoot != null) return;

            Vector3 forgePosition = BaseForgePosition;
            _furnaceRoot = new GameObject("AlloyRefinery_Furnace");
            _furnaceRoot.transform.position = forgePosition;

            var steelMat = MaterialPalette.Get(new Color(0.20f, 0.22f, 0.27f), 0.55f, 0.65f);
            var copperTrim = MaterialPalette.Get(new Color(0.84f, 0.44f, 0.20f), 0.60f, 0.70f);
            _furnaceGlowMat = MaterialPalette.CreateDynamic(
                new Color(1.00f, 0.48f, 0.10f),
                0.75f,
                0.20f,
                new Color(1.40f, 0.52f, 0.08f));

            AddMesh("FurnaceBase", _furnaceRoot.transform, ProceduralMeshKit.GetChassisMesh(), steelMat,
                Vector3.zero, new Vector3(0.62f, 0.95f, 0.62f));

            AddMesh("SmelterRing", _furnaceRoot.transform, ProceduralMeshKit.GetPylonHaloMesh(), copperTrim,
                new Vector3(0f, 0.76f, 0f), new Vector3(0.75f, 1.2f, 0.75f));

            _furnaceCoreVisual = AddMesh("MoltenCore", _furnaceRoot.transform, ProceduralMeshKit.GetCrystalMesh(), _furnaceGlowMat,
                new Vector3(0f, 0.85f, 0f), new Vector3(0.95f, 1.15f, 0.95f));
            if (ForestArtStyle.Detailed) _draftFan = RelayWorkshopArt.FurnaceBody(_furnaceRoot.transform);

            MachineStatusSign.Register(_furnaceRoot.transform, new Vector3(.65f, 1.65f, 0f), ReadStatus);
        }

        private MachineStatus ReadStatus()
        {
            var econ = EconomyManager.Instance;
            var player = PlayerSuck.LocalInstance;
            bool atForge = CopperWorkshopOpen && econ && player && _furnaceRoot && WithinForgeRange(player.transform.position, _furnaceRoot.transform.position);
            string title = atForge || FurnaceLevel == 0 ? "Forjă de cupru" : $"Cuptor de aliaje · {FurnaceLevel}";
            string action = atForge ? (econ.HasCopperWedge ? "Pană echipată" : "V · Pană (1 bobină)") :
                MegaShredderController.Instance && MegaShredderController.Instance.CanOpenShopHere ? "E · Magazin" : "";
            if (IsSmelting)
                return new MachineStatus(title, action, $"Topește · {SmeltProgressNormalized:P0}", ActiveRecipeNameRO,
                    WorkshopUI.Honey, SmeltProgressNormalized);
            if (econ && FurnaceLevel == 0)
                return new MachineStatus(title, action, "Banc de lucru", $"Bobine în stoc · {MachineStatus.Quantity(econ.CopperCoils)}", WorkshopUI.Muted);
            if (econ && EconomyManager.RoutesToCopperForge(ResourceType.Copper) && econ.CopperCoils == int.MaxValue)
                return new MachineStatus(title, action, "Stoc de bobine plin", "Cheltuie bobine la carieră", MachineStatus.Warning);
            return new MachineStatus(title, action, "Așteaptă material", ActiveRecipeNameRO, WorkshopUI.Muted);
        }

        private void AnimateFurnace()
        {
            if (_furnaceCoreVisual != null && IsSmelting)
                _furnaceCoreVisual.Rotate(0f, 70f * Time.deltaTime, 0f, Space.Self);
            if (_draftFan && IsSmelting)
                _draftFan.Rotate(Vector3.right, Time.deltaTime * (WorkshopUI.ReducedMotion ? 55f : 260f), Space.Self);

            if (_furnaceGlowMat != null)
            {
                float pulse = IsSmelting
                    ? .95f + .20f * Mathf.Sin(SmeltProgressNormalized * Mathf.PI * 2f)
                    : .24f;
                MaterialPalette.SetEmission(_furnaceGlowMat, new Color(1.35f, 0.48f, 0.08f) * pulse);
            }
        }

        private static Transform AddMesh(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        public void LoadStats(long totalCrafted)
        {
            _totalAlloysCrafted = Math.Max(0L, totalCrafted);
            _deliveryBoostSeconds = 0f;
            _smeltTimer = 0f;
            _coilRack?.FinishMotion();
        }

        public void ResetStats()
        {
            LoadStats(0);
        }
    }
}
