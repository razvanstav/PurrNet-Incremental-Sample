using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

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

        private static readonly AlloyRecipeInfo[] Recipes =
        {
            new(AlloyType.DenseBriquette,       "Brichetă Biomasă",        ResourceType.Wood,       10.0, 1.65),
            new(AlloyType.CopperCoil,           "Bobină de Cupru",         ResourceType.Copper,     8.0,  1.85),
            new(AlloyType.PureBronzeCoin,       "Monedă Bronz Pur",        ResourceType.Copper,     14.0, 2.05),
            new(AlloyType.ImperialBullion,      "Lingou Imperial",         ResourceType.Gold,       6.0,  2.25),
            new(AlloyType.PhotonicCapacitor,    "Condensator Fotonic",     ResourceType.Crystal,    5.0,  2.55),
            new(AlloyType.OverchargedCell,      "Celulă Supraîncărcată",   ResourceType.Crystal,    9.0,  2.80),
            new(AlloyType.OrbitalTitaniumPlate, "Placă Titan Orbital",     ResourceType.Meteorite,  4.0,  3.10),
            new(AlloyType.SingularityCore,      "Nucleu Singularitate",    ResourceType.CoreMatter, 3.0,  3.60)
        };

        private float _smeltTimer;
        private long _totalAlloysCrafted;
        private GameObject _furnaceRoot;
        private Material _furnaceGlowMat;
        private Transform _furnaceCoreVisual;
        private TextMeshPro _furnaceBillboard;
        private Camera _mainCam;
        private string _activeRecipeNameRO = "În așteptare...";

        public static IReadOnlyList<AlloyRecipeInfo> AllRecipes => Recipes;
        public long TotalAlloysCrafted => _totalAlloysCrafted;
        public string ActiveRecipeNameRO => _activeRecipeNameRO;
        public float SmeltProgressNormalized =>
            ResearchManager.AlloyRefineryLevel <= 0 ? 0f : Mathf.Clamp01(_smeltTimer / Mathf.Max(0.1f, SmeltIntervalSeconds));

        public float SmeltIntervalSeconds
        {
            get
            {
                int lvl = ResearchManager.AlloyRefineryLevel;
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
            int level = ResearchManager.AlloyRefineryLevel;
            if (level <= 0)
            {
                if (_furnaceRoot != null && _furnaceRoot.activeSelf)
                    _furnaceRoot.SetActive(false);
                return;
            }

            EnsureFurnaceVisualBuilt();
            if (_furnaceRoot != null && !_furnaceRoot.activeSelf)
                _furnaceRoot.SetActive(true);

            AnimateFurnace();

            if (!TryPeekNextAvailableRecipe(out var nextRecipe))
            {
                _activeRecipeNameRO = "Așteaptă resurse în Siloz";
                _smeltTimer = Mathf.MoveTowards(_smeltTimer, 0f, Time.deltaTime * 2f);
                UpdateFurnaceBillboard(level, hasWork: false);
                return;
            }

            _activeRecipeNameRO = $"{nextRecipe.NameRO} (x{nextRecipe.ValueMultiplierOverRaw:F2})";
            _smeltTimer += Time.deltaTime;
            float interval = SmeltIntervalSeconds;
            UpdateFurnaceBillboard(level, hasWork: true);
            if (_smeltTimer < interval) return;
            _smeltTimer -= interval;

            TrySmeltHighestAvailableAlloy(level);
        }

        private static bool TryPeekNextAvailableRecipe(out AlloyRecipeInfo found)
        {
            found = default;
            var econ = EconomyManager.Instance;
            if (econ == null || econ.TotalSiloStored < 3.0) return false;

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

        private void TrySmeltHighestAvailableAlloy(int refineryLevel)
        {
            var econ = EconomyManager.Instance;
            if (econ == null || econ.TotalSiloStored < 3.0) return;

            // Highest-tier alloy first so valuable resources produce premium payouts
            for (int i = Recipes.Length - 1; i >= 0; i--)
            {
                var recipe = Recipes[i];
                double available = econ.GetSiloAmount(recipe.PrimaryInput);
                if (available < recipe.InputUnits) continue;

                // Batch multiple alloys at higher refinery levels without draining everything instantly
                int batchCount = Mathf.Clamp(1 + (refineryLevel - 1), 1, 5);
                double rawAffordable = Math.Floor(available / recipe.InputUnits);
                int crafted = (int)Math.Min(batchCount, Math.Max(0.0, rawAffordable));
                if (crafted <= 0) continue;

                double unitsUsed = crafted * recipe.InputUnits;
                double taken = econ.TryConsumeResourceFromSilo(recipe.PrimaryInput, unitsUsed);
                if (taken <= 0.001) continue;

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

                if (_furnaceRoot != null)
                {
                    _furnaceRoot.transform.TweenComplete();
                    _furnaceRoot.transform.TweenPunchScale(new Vector3(0.08f, 0.10f, 0.08f), 0.16f);

                    WorldVfxManager.SpawnFurnaceEmbers(_furnaceRoot.transform.position + Vector3.up * 1.35f);
                    ProceduralAudioBank.PlayAlloyCrafted();

                    FloatingTextManager.Spawn(
                        _furnaceRoot.transform.position + Vector3.up * 1.95f,
                        $"ALIAJ: {recipe.NameRO} +{payout.Format()} Cr",
                        new Color(1.00f, 0.72f, 0.25f),
                        1.05f,
                        1.20f);
                }
                return;
            }
        }

        private void EnsureFurnaceVisualBuilt()
        {
            if (_furnaceRoot != null) return;

            Vector3 basePos = MegaShredderController.Instance != null
                ? MegaShredderController.Instance.transform.position
                : Vector3.zero;

            _furnaceRoot = new GameObject("AlloyRefinery_Furnace");
            _furnaceRoot.transform.position = basePos + new Vector3(2.45f, 0f, -1.65f);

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

            var signGo = new GameObject("FurnaceStatusSign");
            signGo.transform.SetParent(_furnaceRoot.transform, false);
            signGo.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            _furnaceBillboard = signGo.AddComponent<TextMeshPro>();
            var anyTmp = FindFirstObjectByType<TMP_Text>();
            if (anyTmp != null && anyTmp.font != null) _furnaceBillboard.font = anyTmp.font;
            _furnaceBillboard.alignment = TextAlignmentOptions.Center;
            _furnaceBillboard.fontSize = 2.35f;
            _furnaceBillboard.fontStyle = FontStyles.Bold;
            _furnaceBillboard.textWrappingMode = TextWrappingModes.NoWrap;
            _furnaceBillboard.text = "CUPTOR ALIAJE";
        }

        private void UpdateFurnaceBillboard(int level, bool hasWork)
        {
            if (_furnaceBillboard == null) return;
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam != null)
                _furnaceBillboard.transform.rotation = _mainCam.transform.rotation;

            if (hasWork)
            {
                int pct = Mathf.RoundToInt(SmeltProgressNormalized * 100f);
                _furnaceBillboard.text =
                    $"<size=80%><color=#FB923C>RAFINĂRIE LV {level}</color></size>\n" +
                    $"{_activeRecipeNameRO}  <color=#FFD166>[{pct}%]</color>";
            }
            else
            {
                _furnaceBillboard.text =
                    $"<size=80%><color=#FB923C>RAFINĂRIE LV {level}</color></size>\n" +
                    "<color=#94A3B8>Așteaptă resurse...</color>";
            }
        }

        private void AnimateFurnace()
        {
            if (_furnaceCoreVisual != null)
                _furnaceCoreVisual.Rotate(0f, 70f * Time.deltaTime, 0f, Space.Self);

            if (_furnaceGlowMat != null)
            {
                float pulse = 0.85f + 0.35f * Mathf.Sin(Time.time * 5.5f);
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
        }

        public void ResetStats()
        {
            _totalAlloysCrafted = 0;
            _smeltTimer = 0f;
        }
    }
}
