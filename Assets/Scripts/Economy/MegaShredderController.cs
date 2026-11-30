using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProgressiveSample
{
    /// <summary>
    /// Builds and animates the 3D Mega-Shredder (Tocătorul Central) at the Base:
    /// counter-rotating toothed sawblades, octagonal funnel hopper, dynamic Silo mound,
    /// Overclock [F] heat/vent system, and continuous Silo-to-Credits processing.
    /// </summary>
    public class MegaShredderController : MonoBehaviour
    {
        public static MegaShredderController Instance { get; private set; }

        private Transform _visualRoot;
        private Transform _hopperRoot;
        private Transform _siloMoundTransform;
        private Material _siloMoundMaterial;
        private readonly List<Transform> _leftBlades = new();
        private readonly List<Transform> _rightBlades = new();
        private readonly List<Material> _ventMaterials = new();
        private TextMeshPro _statusBillboard;
        private GameObject _shopPrompt;
        private Camera _mainCam;

        // Overclock & Heat state
        private bool _overclockActive;
        private bool _overheated;
        private float _heatNormalized; // 0..1
        private const float ShredTickInterval = 0.125f; // 8 Hz fixed tick: frame-rate independent crits & JC
        private float _shredTickTimer;
        private double _shredUnitAccumulator;
        private float _popupBatchTimer;
        private BigDouble _batchedPopupCredits = BigDouble.Zero;
        private bool _batchedHadCrit;
        private int _batchedJc;

        public Vector3 HopperDropTarget => transform.position + new Vector3(0f, 1.42f, 0f);
        public bool IsOverclockActive => _overclockActive && !_overheated;
        public bool IsOverheated => _overheated;
        public float HeatNormalized => _heatNormalized;

        public float EffectiveRpm
        {
            get
            {
                float baseRpm = Mathf.Max(45f, PlayerUpgrades.ShredderRpm);
                if (_overheated) return baseRpm * 0.55f;
                if (_overclockActive) return baseRpm * 2.50f;
                return baseRpm;
            }
        }

        public float EffectiveBladeCount => Mathf.Max(1f, PlayerUpgrades.ShredderBlades);

        public double UnitsPerSecond => (EffectiveRpm / 60.0) * EffectiveBladeCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (_siloMoundMaterial != null)
            {
                Destroy(_siloMoundMaterial);
                _siloMoundMaterial = null;
            }

            for (int i = 0; i < _ventMaterials.Count; i++)
            {
                if (_ventMaterials[i] != null)
                    Destroy(_ventMaterials[i]);
            }
            _ventMaterials.Clear();
        }

        public void ResetRuntimeState()
        {
            _overclockActive = false;
            _overheated = false;
            _heatNormalized = 0f;
            _shredTickTimer = 0f;
            _shredUnitAccumulator = 0.0;
            _batchedPopupCredits = BigDouble.Zero;
            _batchedHadCrit = false;
            _batchedJc = 0;
        }

        private void Start()
        {
            BuildProceduralShredderVisuals();
        }

        private void BuildProceduralShredderVisuals()
        {
            // Hide legacy canvas tent mesh on Base while keeping _openShopCanvas & colliders intact
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.GetComponent<Canvas>() != null)
                {
                    var tmp = child.GetComponentInChildren<TMP_Text>(true);
                    if (ForestArtStyle.Detailed)
                    {
                        // Base owns this object's proximity state. Render its prompt on the shared apron sign.
                        _shopPrompt = child.gameObject;
                        if (tmp != null) tmp.enabled = false;
                    }
                    else
                    {
                        child.localPosition = new Vector3(0f, 2.75f, 0f);
                        if (tmp != null) tmp.text = "[E / B] MAGAZIN";
                    }
                    continue;
                }

                // Disable old tent visual renderers cleanly
                var renderers = child.GetComponentsInChildren<Renderer>(true);
                foreach (var r in renderers)
                    r.enabled = false;
            }

            // Expand physical collider & trigger slightly to fit the industrial shredder nicely
            if (TryGetComponent<BoxCollider>(out var box))
            {
                box.size = new Vector3(1.9f, 1.6f, 1.9f);
                box.center = new Vector3(0f, 0.8f, 0f);
            }
            if (TryGetComponent<SphereCollider>(out var sphere) && sphere.isTrigger)
            {
                sphere.radius = 4.2f;
            }

            _visualRoot = new GameObject("MegaShredder_Visuals").transform;
            _visualRoot.SetParent(transform, false);
            _visualRoot.localPosition = Vector3.zero;

            if (ForestArtStyle.Detailed)
            {
                _visualRoot.localScale = new Vector3(1.25f, 1f, 1.25f);
                var vent = MaterialPalette.CreateDynamic(new Color(.15f,.85f,1f), .55f,.17f);
                _ventMaterials.Add(vent);
                _siloMoundMaterial = MaterialPalette.CreateDynamic(ResourceCatalog.Get(ResourceType.Wood).PrimaryColor, .2f);
                _hopperRoot = ForestMachineArt.BuildShredder(_visualRoot, _leftBlades, _rightBlades, _siloMoundMaterial, vent, out _siloMoundTransform);
            }
            else BuildOriginalShredder();
            BuildStatusSign();
        }

        private void BuildOriginalShredder()
        {
            var darkSteelMat = MaterialPalette.Get(new Color(0.16f, 0.18f, 0.22f), 0.45f, 0.55f);
            var midSteelMat = MaterialPalette.Get(new Color(0.28f, 0.31f, 0.37f), 0.55f, 0.65f);
            var hazardYellowMat = MaterialPalette.Get(new Color(0.95f, 0.72f, 0.12f), 0.35f, 0.20f);
            var bladeSteelMat = MaterialPalette.Get(new Color(0.78f, 0.82f, 0.88f), 0.75f, 0.85f);

            // 1. Heavy Octagonal Pedestal Chassis
            var chassis = CreateMeshPart("Chassis", _visualRoot, ProceduralMeshKit.GetChassisMesh(), darkSteelMat);
            chassis.localPosition = Vector3.zero;
            chassis.localScale = new Vector3(1.12f, 1.0f, 1.12f);

            // 2. Hazard Bumper Trim Ring
            var trim = CreateMeshPart("HazardTrim", _visualRoot, ProceduralMeshKit.BuildTaperedPrism(8, 1.22f, 1.18f, 0.14f), hazardYellowMat);
            trim.localPosition = new Vector3(0f, 0.04f, 0f);

            // 3. Upper Funnel Hopper
            _hopperRoot = CreateMeshPart("FunnelHopper", _visualRoot, ProceduralMeshKit.GetHopperMesh(), midSteelMat);
            _hopperRoot.localPosition = new Vector3(0f, 0.76f, 0f);
            var intakeRim = CreateMeshPart("IntakeRim", _hopperRoot, ProceduralMeshKit.GetPylonHaloMesh(), hazardYellowMat);
            intakeRim.localPosition = new Vector3(0f, 0.60f, 0f);
            intakeRim.localScale = new Vector3(1.30f, 0.36f, 1.30f);

            // 4. Visible Silo Resource Mound inside Hopper (rises with Silo fill %)
            _siloMoundMaterial = MaterialPalette.CreateDynamic(ResourceCatalog.Get(ResourceType.Wood).PrimaryColor, 0.2f, 0f);
            _siloMoundTransform = CreateMeshPart("SiloResourceMound", _hopperRoot, ProceduralMeshKit.GetSiloMoundMesh(), _siloMoundMaterial);
            _siloMoundTransform.localPosition = new Vector3(0f, 0.15f, 0f);
            _siloMoundTransform.localScale = Vector3.zero;

            // 5. Counter-Rotating Sawblade Shafts inside the Hopper Throat
            BuildSawbladeArray(bladeSteelMat, darkSteelMat);

            // 6. Guarded heat indicators set into faceted service covers
            for (int i = 0; i < 4; i++)
            {
                float angle = 22.5f + i * 90f;
                var ventMat = MaterialPalette.CreateDynamic(
                    new Color(0.15f, 0.85f, 1.0f),
                    0.6f,
                    0.2f,
                    new Color(0.08f, 0.55f, 0.75f));
                _ventMaterials.Add(ventMat);

                var vent = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vent.name = $"CoreVent_{i}";
                Destroy(vent.GetComponent<Collider>());
                vent.transform.SetParent(_visualRoot, false);
                Quaternion rot = Quaternion.Euler(0f, angle, 0f);
                Vector3 mount = rot * new Vector3(0f, 0.44f, 1.08f);
                Quaternion face = rot * Quaternion.Euler(-14f, 0f, 0f);
                var cover = CreateMeshPart($"VentHousing_{i}", _visualRoot, ProceduralMeshKit.GetCoinMesh(), midSteelMat);
                cover.localPosition = mount;
                cover.localRotation = face * Quaternion.Euler(90f, 0f, 0f);
                cover.localScale = new Vector3(1.70f, 0.58f, 0.78f);

                vent.transform.localPosition = mount + face * new Vector3(0f, 0f, 0.049f);
                vent.transform.localRotation = face;
                vent.transform.localScale = new Vector3(0.53f, 0.13f, 0.022f);
                vent.GetComponent<MeshRenderer>().sharedMaterial = ventMat;

                var guard = CreateMeshPart($"VentGuard_{i}", _visualRoot, vent.GetComponent<MeshFilter>().sharedMesh, midSteelMat);
                guard.localPosition = mount + face * new Vector3(0f, 0f, 0.056f);
                guard.localRotation = face * Quaternion.Euler(0f, 0f, -22f);
                guard.localScale = new Vector3(0.085f, 0.23f, 0.048f);
            }

        }

        private void BuildStatusSign()
        {
            var signGo = new GameObject("ShredderStatusSign");
            signGo.transform.SetParent(transform, false);
            signGo.transform.localPosition = ForestArtStyle.Detailed ? new Vector3(4.72f, .65f, 1.38f) : new Vector3(0f, 2.22f, 0f);
            _statusBillboard = signGo.AddComponent<TextMeshPro>();
            var existingTmp = FindFirstObjectByType<TMP_Text>();
            if (ForestArtStyle.Detailed && TMP_Settings.defaultFontAsset != null)
                _statusBillboard.font = TMP_Settings.defaultFontAsset;
            else if (existingTmp != null && existingTmp.font != null)
                _statusBillboard.font = existingTmp.font;
            _statusBillboard.alignment = TextAlignmentOptions.Center;
            _statusBillboard.fontSize = ForestArtStyle.Detailed ? 3.6f : 2.65f;
            _statusBillboard.fontStyle = ForestArtStyle.Detailed ? FontStyles.Normal : FontStyles.Bold;
            _statusBillboard.textWrappingMode = TextWrappingModes.NoWrap;
            _statusBillboard.text = "TOCĂTOR CENTRAL";
            if (ForestArtStyle.Detailed)
            {
                signGo.transform.localRotation = Quaternion.Euler(63.5f, 0f, 0f);
                ForestMachineArt.BuildStatusPlate(signGo.transform);
            }
        }

        private void BuildSawbladeArray(Material bladeMat, Material shaftMat)
        {
            _leftBlades.Clear();
            _rightBlades.Clear();

            const float shaftX = 0.25f;
            const float shaftHeight = 0.30f;
            // Point both local spin axes down -Z so the top teeth feed inward.
            var axisRotation = Quaternion.Euler(-90f, 0f, 0f);
            var shaftMesh = ProceduralMeshKit.GetCoinMesh();
            for (int side = -1; side <= 1; side += 2)
            {
                var shaft = CreateMeshPart(side < 0 ? "LeftShaft" : "RightShaft", _hopperRoot, shaftMesh, shaftMat);
                // The prism starts at its end face on the near hopper wall.
                shaft.localPosition = new Vector3(side * shaftX, shaftHeight, 0.60f);
                shaft.localRotation = axisRotation;
                shaft.localScale = new Vector3(0.50f, 15f, 0.50f);
            }

            var bladeMesh = ProceduralMeshKit.GetSawbladeMesh();
            // The starter pair sits at the drop point. Upgrades add interleaved cutters along both shafts.
            float[] bladeStations = { -0.10f, 0.10f, -0.30f, 0.30f };
            for (int i = 0; i < bladeStations.Length; i++)
            {
                float zOffset = bladeStations[i];

                var left = CreateMeshPart($"SawLeft_{i}", _hopperRoot, bladeMesh, bladeMat);
                left.localPosition = new Vector3(-shaftX, shaftHeight, zOffset + 0.05f);
                left.localRotation = axisRotation;
                left.localScale = Vector3.one * 0.78f;
                _leftBlades.Add(left);

                var right = CreateMeshPart($"SawRight_{i}", _hopperRoot, bladeMesh, bladeMat);
                right.localPosition = new Vector3(shaftX, shaftHeight, zOffset - 0.05f);
                right.localRotation = axisRotation * Quaternion.Euler(0f, 15f, 0f);
                right.localScale = Vector3.one * 0.78f;
                _rightBlades.Add(right);
            }
        }

        private static Transform CreateMeshPart(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go.transform;
        }

        public void ToggleOverclock()
        {
            if (_overheated) return;
            _overclockActive = !_overclockActive;
        }

        private void Update()
        {
            HandleOverclockInputAndHeat();
            ProcessShredding();
            AnimateVisuals();
            FlushPopupBatch();
        }

        private void HandleOverclockInputAndHeat()
        {
            var kb = Keyboard.current;
            bool shopOpen = (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen) ||
                            (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                            (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen);
            if (!shopOpen && kb != null && kb.fKey.wasPressedThisFrame)
            {
                ToggleOverclock();
            }

            float dt = Time.deltaTime;
            float heatRateMult = ResearchManager.OverclockHeatRateMult;
            float coolRateMult = ResearchManager.OverclockCoolRateMult;

            if (_overheated)
            {
                _overclockActive = false;
                _heatNormalized = Mathf.MoveTowards(_heatNormalized, 0f, 0.22f * coolRateMult * dt);
                if (_heatNormalized <= 0.01f)
                {
                    _heatNormalized = 0f;
                    _overheated = false;
                }
            }
            else if (_overclockActive)
            {
                _heatNormalized = Mathf.MoveTowards(_heatNormalized, 1f, 0.135f * heatRateMult * dt);
                if (_heatNormalized >= 1f)
                {
                    _overheated = true;
                    _overclockActive = false;
                    FloatingTextManager.Spawn(
                        transform.position + (ForestArtStyle.Detailed ? new Vector3(4.2f, 1.1f, -2.8f) : Vector3.up * 2.1f),
                        "SUPRAÎNCĂLZIT! Răcire...",
                        new Color(1f, 0.35f, 0.2f),
                        1.15f,
                        1.4f);
                }
            }
            else if (_heatNormalized > 0f)
            {
                _heatNormalized = Mathf.MoveTowards(_heatNormalized, 0f, 0.14f * coolRateMult * dt);
            }
        }

        private void ProcessShredding()
        {
            var econ = EconomyManager.Instance;
            if (econ == null || econ.TotalSiloStored <= 0.0001)
            {
                _shredUnitAccumulator = 0.0;
                _shredTickTimer = 0f;
                return;
            }

            _shredUnitAccumulator += UnitsPerSecond * Time.deltaTime;
            _shredTickTimer += Time.deltaTime;
            if (_shredTickTimer < ShredTickInterval)
                return;

            _shredTickTimer -= ShredTickInterval;
            if (_shredUnitAccumulator < 0.01)
                return;

            double unitsToProcess = _shredUnitAccumulator;
            _shredUnitAccumulator = 0.0;

            float critChance = PlayerUpgrades.ShredCritChance + (IsOverclockActive ? 0.10f : 0f);
            double consumed = econ.ConsumeAndShredFromSilo(
                unitsToProcess,
                PlayerUpgrades.ShredValueMultiplier,
                critChance,
                ResearchManager.CritDamageMultiplier,
                out BigDouble earned,
                out bool isCrit,
                out int jcGained,
                out ResourceType dominantType,
                ResearchManager.JcDropChanceOnCrit);

            if (consumed <= 0.0) return;

            // Update Silo mound tint directly on our owned dynamic material (zero leak)
            if (_siloMoundMaterial != null)
            {
                MaterialPalette.SetAlbedo(_siloMoundMaterial, ResourceCatalog.Get(dominantType).PrimaryColor);
            }

            // Subtle mechanical vibration punch + sparks & audio on active shredding
            if (_hopperRoot != null)
            {
                _hopperRoot.TweenComplete();
                _hopperRoot.TweenPunchScale(new Vector3(0.04f, -0.03f, 0.04f), 0.10f);
            }

            WorldVfxManager.SpawnShredderSparks(HopperDropTarget, dominantType, isCrit, IsOverclockActive);
            ProceduralAudioBank.PlayShredderTick(isCrit);

            _batchedPopupCredits += earned;
            if (isCrit) _batchedHadCrit = true;
            _batchedJc += jcGained;
        }

        private void FlushPopupBatch()
        {
            _popupBatchTimer -= Time.deltaTime;
            if (_popupBatchTimer > 0f) return;
            _popupBatchTimer = 0.38f;

            if (_batchedPopupCredits <= BigDouble.Zero) return;

            Vector3 pos = transform.position + (ForestArtStyle.Detailed
                ? new Vector3(3.9f, .76f, -2.9f) : new Vector3(0f, 1.85f, 0f));
            if (_batchedHadCrit)
            {
                string msg = $"CRIT! +{_batchedPopupCredits.Format()} Cr";
                if (_batchedJc > 0) msg += $" (+{_batchedJc} JC)";
                FloatingTextManager.Spawn(pos, msg, new Color(1f, 0.85f, 0.18f), 1.28f, 1.25f);
            }
            else
            {
                string msg = $"+{_batchedPopupCredits.Format()} Cr";
                if (_batchedJc > 0) msg += $" (+{_batchedJc} JC)";
                FloatingTextManager.Spawn(pos, msg, new Color(0.45f, 1f, 0.58f), 0.95f, 0.95f);
            }

            _batchedPopupCredits = BigDouble.Zero;
            _batchedHadCrit = false;
            _batchedJc = 0;
        }

        private void AnimateVisuals()
        {
            var econ = EconomyManager.Instance;
            float fill = econ != null ? econ.SiloFillNormalized : 0f;
            bool activeGrind = econ != null && econ.TotalSiloStored > 0.01;

            // Spin sawblades faster when actively grinding or overclocked
            float visualRpm = EffectiveRpm * (activeGrind ? 1.45f : 0.45f);
            float degPerSec = Mathf.Clamp(visualRpm * 4.5f, 90f, 1800f);
            float deltaAngle = degPerSec * Time.deltaTime;

            int unlockedVisualPairs = Mathf.Clamp(Mathf.CeilToInt(EffectiveBladeCount) + (ForestArtStyle.Detailed ? 1 : 0), 1, _leftBlades.Count);
            for (int i = 0; i < _leftBlades.Count; i++)
            {
                bool activePair = i < unlockedVisualPairs;
                if (_leftBlades[i].gameObject.activeSelf != activePair)
                    _leftBlades[i].gameObject.SetActive(activePair);
                if (_rightBlades[i].gameObject.activeSelf != activePair)
                    _rightBlades[i].gameObject.SetActive(activePair);

                if (!activePair) continue;

                // Both discs spin around their local Y axis.
                _leftBlades[i].Rotate(0f, deltaAngle, 0f, Space.Self);
                _rightBlades[i].Rotate(0f, -deltaAngle, 0f, Space.Self);
            }

            // Animate rising Silo mound inside the hopper
            if (_siloMoundTransform != null)
            {
                Vector3 targetScale = fill <= 0.005f
                    ? Vector3.zero
                    : new Vector3(
                        Mathf.Lerp(0.45f, 1.05f, fill),
                        Mathf.Lerp(0.18f, 0.95f, fill),
                        Mathf.Lerp(0.45f, 1.05f, fill));
                if (ForestArtStyle.Detailed)
                {
                    targetScale = Vector3.Scale(targetScale, new Vector3(1f, .55f, .54f));
                    _siloMoundTransform.localPosition = new Vector3(0f, Mathf.Lerp(.29f,.74f,fill), 1.26f);
                }
                else _siloMoundTransform.localPosition = new Vector3(0f, Mathf.Lerp(0.12f, 0.46f, fill), 0f);
                _siloMoundTransform.localScale = Vector3.Lerp(_siloMoundTransform.localScale, targetScale, Time.deltaTime * 8f);
            }

            // Update Core Vent glow based on Overclock / Overheat
            Color ventAlbedo;
            Color ventEmission;
            if (_overheated)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
                ventAlbedo = Color.Lerp(new Color(0.5f, 0.1f, 0.1f), new Color(1f, 0.25f, 0.1f), pulse);
                ventEmission = ventAlbedo * 1.4f;
            }
            else if (_overclockActive)
            {
                ventAlbedo = new Color(1f, 0.52f, 0.10f);
                ventEmission = new Color(1.6f, 0.65f, 0.08f);
            }
            else
            {
                ventAlbedo = Color.Lerp(new Color(0.15f, 0.85f, 1f), new Color(1f, 0.6f, 0.15f), _heatNormalized);
                ventEmission = ventAlbedo * (activeGrind ? 0.95f : 0.45f);
            }

            for (int i = 0; i < _ventMaterials.Count; i++)
            {
                MaterialPalette.SetAlbedo(_ventMaterials[i], ventAlbedo);
                MaterialPalette.SetEmission(_ventMaterials[i], ventEmission);
            }

            // Update 3D floating status sign
            if (_statusBillboard != null)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null)
                    _statusBillboard.transform.rotation = _mainCam.transform.rotation;

                if (econ != null)
                {
                    if (ForestArtStyle.Detailed)
                    {
                        string title = _shopPrompt != null && _shopPrompt.activeInHierarchy ? "[E / B] MAGAZIN" : "TOCĂTOR";
                        string storage = econ.IsSiloFull ? "<color=#FF9D82>SILOZ PLIN</color>" :
                            $"Siloz {Mathf.CeilToInt((float)econ.TotalSiloStored)}/{Mathf.RoundToInt((float)econ.MaxSiloCapacity)}";
                        string mode = _overheated ? "\n<color=#FF9D82>RĂCIRE</color>" :
                            IsOverclockActive ? "\n<color=#FFCE73>OVERCLOCK ×2.5</color>" : "";
                        _statusBillboard.text = $"<b><color=#FFE4A0>{title}</color></b>\n" +
                            $"{EffectiveRpm:F0} RPM · {UnitsPerSecond:F1}/s\n{storage}{mode}";
                        return;
                    }
                    string siloState = econ.IsSiloFull
                        ? "<color=#FF5544>SILOZ PLIN!</color>"
                        : $"Siloz: {Mathf.CeilToInt((float)econ.TotalSiloStored)}/{Mathf.RoundToInt((float)econ.MaxSiloCapacity)}";

                    string ocTag = _overheated
                        ? " <color=#FF4433>[RĂCIRE]</color>"
                        : (IsOverclockActive ? " <color=#FFAA22>[OVERCLOCK x2.5]</color>" : "");

                    _statusBillboard.text =
                        $"<size=82%><color=#FFD166>TOCĂTOR CENTRAL</color>{ocTag}</size>\n" +
                        $"{EffectiveRpm:F0} RPM ({UnitsPerSecond:F1}/s)  •  {siloState}";
                }
            }
        }
    }
}
