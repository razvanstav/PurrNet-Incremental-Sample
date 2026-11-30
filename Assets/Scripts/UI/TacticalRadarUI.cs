using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    /// <summary>
    /// Counter-Strike 2 inspired live Tactical Radar Minimap ([M] to cycle scale / hide):
    /// Renders all 6 concentric planetary biome rings via a hardware UV-scrolled procedural map,
    /// plotting Base, Player heading, live Harvest Drones, Field Relays, and Golden Meteors at zero GC.
    /// </summary>
    public class TacticalRadarUI : MonoBehaviour
    {
        public static TacticalRadarUI Instance { get; private set; }

        private const int MapTexSize = 512;
        private const float MapHalfExtentMeters = 2600f; // covers 5.2 km diameter cleanly
        private const float RadarPixelSize = 186f;

        private static readonly float[] RangePresets = { 240f, 750f, 2600f };
        private static readonly string[] RangeLabels = { "240m", "750m", "PLANETĂ" };

        private GameObject _rootPanel;
        private RawImage _mapImage;
        private Texture2D _mapTexture;
        private TMP_Text _headerText;
        private TMP_FontAsset _font;

        private RectTransform _baseBlip;
        private RectTransform _playerBlip;
        private RectTransform _meteorBlip;
        private RectTransform _forestObjectiveBlip;
        private Image _meteorImg;
        private readonly List<RectTransform> _droneBlips = new();
        private readonly List<RectTransform> _relayBlips = new();
        private readonly List<Vector3> _dronePosScratch = new();

        private int _scaleIndex; // 0 = 240m, 1 = 750m, 2 = Planet
        private bool _visible = true;
        private int _lastPaintedPiercingTier = -1;
        private float _refreshTimer;

        public bool IsRadarVisible => _visible;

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

        private void Start()
        {
            _visible = PlayerPrefs.GetInt("Setting_RadarVisible", 1) != 0;
            BuildRadarUI();
            RebuildBiomeTexture(PlayerUpgrades.PiercingTier);
            ApplyVisibility();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (_mapTexture != null)
            {
                Destroy(_mapTexture);
                _mapTexture = null;
            }
            if (_rootPanel != null)
                Destroy(_rootPanel);
        }

        public void SetRadarVisible(bool visible)
        {
            _visible = visible;
            PlayerPrefs.SetInt("Setting_RadarVisible", visible ? 1 : 0);
            ApplyVisibility();
        }

        public void CycleScale()
        {
            if (!_visible)
            {
                _visible = true;
                _scaleIndex = 0;
            }
            else if (_scaleIndex < RangePresets.Length - 1)
            {
                _scaleIndex++;
            }
            else
            {
                _visible = false;
            }

            PlayerPrefs.SetInt("Setting_RadarVisible", _visible ? 1 : 0);
            ApplyVisibility();
            UpdateHeaderLabel();
        }

        private void ApplyVisibility()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(_visible);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                bool menuOpen = (ResearchAndPrestigeUI.Instance != null && ResearchAndPrestigeUI.Instance.IsOpen) ||
                                (SettingsModalUI.Instance != null && SettingsModalUI.Instance.IsOpen) ||
                                (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.IsOpen);
                if (!menuOpen)
                    CycleScale();
            }

            if (!_visible || _rootPanel == null) return;

            if (PlayerUpgrades.PiercingTier != _lastPaintedPiercingTier)
                RebuildBiomeTexture(PlayerUpgrades.PiercingTier);

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 0.05f; // smooth 20 Hz tactical sweep

            RefreshRadarBlips();
        }

        private void BuildRadarUI()
        {
            Canvas targetCanvas = null;
            if (InstanceHandler.TryGetInstance(out HUDView hudView))
                targetCanvas = hudView.GetComponentInParent<Canvas>();
            if (targetCanvas == null)
                targetCanvas = FindFirstObjectByType<Canvas>();
            if (targetCanvas == null) return;

            var anyTmp = targetCanvas.GetComponentInChildren<TMP_Text>(true);
            if (anyTmp != null) _font = anyTmp.font;

            // Container anchored bottom-left cleanly above CurrentWoodCounter
            _rootPanel = new GameObject("CS_TacticalRadar", typeof(RectTransform), typeof(Image));
            _rootPanel.transform.SetParent(targetCanvas.transform, false);
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shopView) && shopView.transform.parent == targetCanvas.transform)
                _rootPanel.transform.SetSiblingIndex(shopView.transform.GetSiblingIndex());

            var rootRt = _rootPanel.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(0f, 0f);
            rootRt.pivot = new Vector2(0f, 0f);
            rootRt.anchoredPosition = new Vector2(20f, 122f);
            rootRt.sizeDelta = new Vector2(RadarPixelSize + 8f, RadarPixelSize + 28f);

            var frameImg = _rootPanel.GetComponent<Image>();
            frameImg.color = new Color(0.055f, 0.072f, 0.105f, 0.90f);
            frameImg.raycastTarget = false;

            // 2px Cyan top strip
            var accent = new GameObject("AccentT", typeof(RectTransform), typeof(Image));
            accent.transform.SetParent(_rootPanel.transform, false);
            var aRt = accent.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0f, 1f);
            aRt.anchorMax = new Vector2(1f, 1f);
            aRt.pivot = new Vector2(0.5f, 1f);
            aRt.anchoredPosition = Vector2.zero;
            aRt.sizeDelta = new Vector2(0f, 2f);
            var aImg = accent.GetComponent<Image>();
            aImg.color = new Color(0.22f, 0.74f, 0.97f, 1f);
            aImg.raycastTarget = false;

            // Header bar (22px)
            var headerGo = new GameObject("HeaderText", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerGo.transform.SetParent(_rootPanel.transform, false);
            var hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -3f);
            hRt.sizeDelta = new Vector2(-12f, 20f);
            _headerText = headerGo.GetComponent<TextMeshProUGUI>();
            if (_font != null) _headerText.font = _font;
            _headerText.fontSize = 11.5f;
            _headerText.fontStyle = FontStyles.Bold;
            _headerText.alignment = TextAlignmentOptions.Left;
            _headerText.color = new Color(0.76f, 0.88f, 0.98f);
            _headerText.raycastTarget = false;
            UpdateHeaderLabel();

            // Masked radar viewport (186 x 186)
            var viewport = new GameObject("RadarViewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(_rootPanel.transform, false);
            var vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(0.5f, 0f);
            vpRt.anchorMax = new Vector2(0.5f, 0f);
            vpRt.pivot = new Vector2(0.5f, 0f);
            vpRt.anchoredPosition = new Vector2(0f, 4f);
            vpRt.sizeDelta = new Vector2(RadarPixelSize, RadarPixelSize);

            // UV-scrolled procedural biome ring map
            var mapGo = new GameObject("BiomeMap", typeof(RectTransform), typeof(RawImage));
            mapGo.transform.SetParent(viewport.transform, false);
            var mapRt = mapGo.GetComponent<RectTransform>();
            mapRt.anchorMin = Vector2.zero;
            mapRt.anchorMax = Vector2.one;
            mapRt.offsetMin = Vector2.zero;
            mapRt.offsetMax = Vector2.zero;
            _mapImage = mapGo.GetComponent<RawImage>();
            _mapImage.raycastTarget = false;

            // Subtle N indicator at top center of viewport
            var northGo = new GameObject("NorthTag", typeof(RectTransform), typeof(TextMeshProUGUI));
            northGo.transform.SetParent(viewport.transform, false);
            var nRt = northGo.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 1f);
            nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.pivot = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(0f, -2f);
            nRt.sizeDelta = new Vector2(20f, 14f);
            var nTmp = northGo.GetComponent<TextMeshProUGUI>();
            if (_font != null) nTmp.font = _font;
            nTmp.text = "N";
            nTmp.fontSize = 10.5f;
            nTmp.fontStyle = FontStyles.Bold;
            nTmp.alignment = TextAlignmentOptions.Center;
            nTmp.color = new Color(0.85f, 0.92f, 1f, 0.72f);
            nTmp.raycastTarget = false;

            // Pooled blips (zero runtime allocations)
            _baseBlip = CreateBlip(viewport.transform, "BaseBlip", 10f, new Color(0.98f, 0.70f, 0.16f, 1f), 45f);

            _relayBlips.Clear();
            for (int i = 0; i < 6; i++)
            {
                var rBlip = CreateBlip(viewport.transform, $"RelayBlip_{i}", 7.5f, new Color(0.20f, 0.92f, 1.00f, 1f), 45f);
                rBlip.gameObject.SetActive(false);
                _relayBlips.Add(rBlip);
            }

            _droneBlips.Clear();
            for (int i = 0; i < 12; i++)
            {
                var dBlip = CreateBlip(viewport.transform, $"DroneBlip_{i}", 5.5f, new Color(0.32f, 0.96f, 0.62f, 0.95f), 0f);
                dBlip.gameObject.SetActive(false);
                _droneBlips.Add(dBlip);
            }

            _meteorBlip = CreateBlip(viewport.transform, "MeteorBlip", 10f, new Color(1.00f, 0.88f, 0.22f, 1f), 45f);
            _meteorImg = _meteorBlip.GetComponent<Image>();
            _meteorBlip.gameObject.SetActive(false);

            _forestObjectiveBlip = CreateBlip(viewport.transform, "ForestObjective", 9f, new Color(0.68f, 0.90f, 1f), 45f);
            _forestObjectiveBlip.gameObject.SetActive(false);

            // Player directional marker (bright white square + forward cyan nose)
            _playerBlip = CreateBlip(viewport.transform, "PlayerBlip", 8.5f, Color.white, 0f);
            var nose = CreateBlip(_playerBlip, "PlayerNose", 5f, new Color(0.28f, 0.92f, 1.00f, 1f), 45f);
            nose.anchoredPosition = new Vector2(0f, 4.5f);
        }

        private void UpdateHeaderLabel()
        {
            if (_headerText == null) return;
            string scaleName = RangeLabels[Mathf.Clamp(_scaleIndex, 0, RangeLabels.Length - 1)];
            _headerText.text = $"RADAR  •  <color=#38BDF8>{scaleName}</color>   <color=#94A3B8>[M]</color>";
        }

        private void RebuildBiomeTexture(int piercingTier)
        {
            _lastPaintedPiercingTier = piercingTier;

            if (_mapTexture == null)
            {
                _mapTexture = new Texture2D(MapTexSize, MapTexSize, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                if (_mapImage != null)
                    _mapImage.texture = _mapTexture;
            }

            Color32[] pixels = new Color32[MapTexSize * MapTexSize];
            float half = MapTexSize * 0.5f;
            float metersPerPixel = (MapHalfExtentMeters * 2f) / MapTexSize;

            Color bgVoid = new(0.04f, 0.055f, 0.085f, 1f);
            Color lockedTint = new(0.38f, 0.20f, 0.22f, 1f);

            for (int y = 0; y < MapTexSize; y++)
            {
                float dz = (y - half + 0.5f) * metersPerPixel;
                for (int x = 0; x < MapTexSize; x++)
                {
                    float dx = (x - half + 0.5f) * metersPerPixel;
                    float r = Mathf.Sqrt(dx * dx + dz * dz);

                    Color c = bgVoid;
                    if (r <= BiomeRingCatalog.WorldOuterRadius + 16f)
                    {
                        var ring = BiomeRingCatalog.GetAtDistance(r);
                        bool unlocked = piercingTier >= ring.RequiredPiercingTier;
                        c = ring.GroundTint * (unlocked ? 0.85f : 0.42f);
                        if (!unlocked)
                            c = Color.Lerp(c, lockedTint, 0.28f);

                        // Subtle forest depth bands at 55m & 110m
                        if (ring.RingNumber == 1 && (Mathf.Abs(r - 55f) < 5f || Mathf.Abs(r - 110f) < 5f))
                            c = Color.Lerp(c, ring.FrontierGlowColor, 0.28f);

                        // Crisp glowing frontier ring borders
                        if (ring.RingNumber > 1 && Mathf.Abs(r - ring.InnerRadius) < 11f)
                        {
                            Color edge = unlocked ? ring.FrontierGlowColor : new Color(0.92f, 0.26f, 0.22f);
                            c = Color.Lerp(c, edge, 0.82f);
                        }

                        // Outer planetary rim
                        if (Mathf.Abs(r - BiomeRingCatalog.WorldOuterRadius) < 14f)
                            c = Color.Lerp(c, new Color(0.88f, 0.34f, 1.00f), 0.85f);

                        // Subtle tactical crosshair axes
                        if (Mathf.Abs(dx) < 5.5f || Mathf.Abs(dz) < 5.5f)
                            c = Color.Lerp(c, new Color(0.55f, 0.72f, 0.88f), 0.10f);
                    }

                    c.a = 1f;
                    pixels[y * MapTexSize + x] = c;
                }
            }

            _mapTexture.SetPixels32(pixels);
            _mapTexture.Apply(false, false);
        }

        private void RefreshRadarBlips()
        {
            Vector3 center = ProceduralWorldRings.Instance != null
                ? ProceduralWorldRings.Instance.WorldCenter
                : Vector3.zero;

            bool hasPlayer = PlayerSuck.LocalInstance != null;
            Vector3 playerPos = hasPlayer ? PlayerSuck.LocalInstance.transform.position : center;
            float playerYaw = hasPlayer ? PlayerSuck.LocalInstance.transform.eulerAngles.y : 0f;

            float viewRange = RangePresets[Mathf.Clamp(_scaleIndex, 0, RangePresets.Length - 1)];
            bool planetOverview = (_scaleIndex == RangePresets.Length - 1);
            Vector3 radarOrigin = planetOverview ? center : playerPos;

            // Update hardware UV window on the procedural biome texture
            if (_mapImage != null)
            {
                float fullDiameter = MapHalfExtentMeters * 2f;
                float uvHalf = Mathf.Clamp(viewRange / fullDiameter, 0.02f, 0.5f);
                float relX = (radarOrigin.x - center.x) / fullDiameter + 0.5f;
                float relZ = (radarOrigin.z - center.z) / fullDiameter + 0.5f;
                _mapImage.uvRect = new Rect(relX - uvHalf, relZ - uvHalf, uvHalf * 2f, uvHalf * 2f);
            }

            float halfPx = RadarPixelSize * 0.5f;

            // Base blip (clamped to rim so you always know which direction Base is!)
            PlaceBlip(_baseBlip, center, radarOrigin, viewRange, halfPx, clampToRim: true);

            Vector3 destination = default;
            var expedition = ForestExpedition.Instance;
            bool showObjective = expedition != null && expedition.TryGetObjectivePosition(out destination);
            if (!showObjective && CopperExpedition.Instance != null)
                showObjective = CopperExpedition.Instance.TryGetObjectivePosition(out destination);
            if (!showObjective && GoldExpedition.Instance != null)
                showObjective = GoldExpedition.Instance.TryGetObjectivePosition(out destination);
            if (!showObjective && CrystalExpedition.Instance != null)
                showObjective = CrystalExpedition.Instance.TryGetObjectivePosition(out destination);
            if (!showObjective && CoreExpedition.Instance != null)
                showObjective = CoreExpedition.Instance.TryGetObjectivePosition(out destination);
            if (_forestObjectiveBlip.gameObject.activeSelf != showObjective)
                _forestObjectiveBlip.gameObject.SetActive(showObjective);
            if (showObjective)
                PlaceBlip(_forestObjectiveBlip, destination, radarOrigin, viewRange, halfPx, clampToRim: true);

            // Player blip + heading arrow
            PlaceBlip(_playerBlip, playerPos, radarOrigin, viewRange, halfPx, clampToRim: true);
            if (_playerBlip != null)
                _playerBlip.localRotation = Quaternion.Euler(0f, 0f, -playerYaw);

            // Live Harvest Drones
            _dronePosScratch.Clear();
            if (DroneFleetManager.Instance != null)
                DroneFleetManager.Instance.FillActivePositions(_dronePosScratch);

            for (int i = 0; i < _droneBlips.Count; i++)
            {
                bool active = i < _dronePosScratch.Count;
                if (_droneBlips[i].gameObject.activeSelf != active)
                    _droneBlips[i].gameObject.SetActive(active);
                if (active)
                    PlaceBlip(_droneBlips[i], _dronePosScratch[i], radarOrigin, viewRange, halfPx, clampToRim: false);
            }

            // Deployed Field Relays
            IReadOnlyList<Vector3> relays = FieldRelayManager.Instance != null ? FieldRelayManager.Instance.RelayPositions : null;
            int relayCount = relays != null ? relays.Count : 0;
            for (int i = 0; i < _relayBlips.Count; i++)
            {
                bool active = i < relayCount;
                if (_relayBlips[i].gameObject.activeSelf != active)
                    _relayBlips[i].gameObject.SetActive(active);
                if (active)
                    PlaceBlip(_relayBlips[i], relays[i], radarOrigin, viewRange, halfPx, clampToRim: true);
            }

            // Golden Supply Meteor (pulsing gold star, clamped to edge when out of local range)
            var events = WorldEventManager.Instance;
            bool hasMeteor = events != null && events.HasActiveMeteor;
            if (_meteorBlip != null)
            {
                if (_meteorBlip.gameObject.activeSelf != hasMeteor)
                    _meteorBlip.gameObject.SetActive(hasMeteor);
                if (hasMeteor)
                {
                    PlaceBlip(_meteorBlip, events.ActiveMeteorPosition, radarOrigin, viewRange, halfPx, clampToRim: true);
                    float pulse = 0.85f + 0.35f * Mathf.Sin(Time.unscaledTime * 7f);
                    _meteorBlip.localScale = Vector3.one * pulse;
                    if (_meteorImg != null)
                        _meteorImg.color = Color.Lerp(new Color(1f, 0.72f, 0.12f), new Color(1f, 0.96f, 0.55f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f));
                }
            }
        }

        private static void PlaceBlip(RectTransform rt, Vector3 worldPos, Vector3 radarOrigin, float rangeMeters, float halfPx, bool clampToRim)
        {
            if (rt == null) return;
            float nx = (worldPos.x - radarOrigin.x) / rangeMeters;
            float nz = (worldPos.z - radarOrigin.z) / rangeMeters;

            if (clampToRim)
            {
                float maxAxis = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(nz));
                if (maxAxis > 0.92f)
                {
                    nx = (nx / maxAxis) * 0.92f;
                    nz = (nz / maxAxis) * 0.92f;
                }
            }
            else
            {
                bool inBounds = Mathf.Abs(nx) <= 1.02f && Mathf.Abs(nz) <= 1.02f;
                if (rt.gameObject.activeSelf != inBounds)
                    rt.gameObject.SetActive(inBounds);
                if (!inBounds) return;
            }

            rt.anchoredPosition = new Vector2(nx * halfPx, nz * halfPx);
        }

        private static RectTransform CreateBlip(Transform parent, string name, float size, Color color, float rotZ)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }
    }
}
