using System.Collections.Generic;
using PurrNet;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public class TacticalRadarUI : MonoBehaviour
    {
        public static TacticalRadarUI Instance { get; private set; }
        internal static readonly Color ObjectiveColor = new Color32(193, 221, 255, 255);

        private enum Symbol { Map, Player, Base, Objective, Relay, Drone, Meteor, Bearing }

        private const float Diameter = 224f;
        private const float FaceRadius = 0.83f;
        private const float MapRadius = Diameter * 0.5f * FaceRadius;
        private static readonly float[] Ranges = { 240f, 750f, 2600f };
        private static readonly string[] Labels = { "240 m", "750 m", "2,6 km" };
        private static readonly int ViewId = Shader.PropertyToID("_RadarView");
        private static readonly int SweepId = Shader.PropertyToID("_Sweep");
        private static readonly int BandsId = Shader.PropertyToID("_Bands");
        private static readonly int BordersId = Shader.PropertyToID("_Borders");

        private readonly Vector4[] _bands = new Vector4[BiomeRingCatalog.RingCount];
        private readonly Vector4[] _borders = new Vector4[BiomeRingCatalog.RingCount];
        private readonly RectTransform[] _drones = new RectTransform[12];
        private readonly RectTransform[] _relays = new RectTransform[9]; // Six field relays plus the three industry stations.
        private readonly List<Vector3> _dronePositions = new(12);

        private Material _material;
        private GameObject _rootPanel;
        private TMP_Text _rangeLabel;
        private RectTransform _baseBlip;
        private RectTransform _baseBearing;
        private RectTransform _playerBlip;
        private RectTransform _forestObjectiveBlip;
        private RectTransform _objectiveBearing;
        private RectTransform _meteorBlip;
        private RectTransform _meteorBearing;
        private bool _visible;
        private int _scaleIndex;
        private int _paintedTier = -1;
        private Vector2 _origin;
        private Vector2 _lastPlayerPosition;
        private float _range;
        private float _rangeVelocity;
        private bool _snapView = true;
        private float _nextObjectiveUpdate;
        private bool _hasObjective;
        private Vector3 _destination;
        private float _meteorAcquiredAt = float.NegativeInfinity;

        public bool IsRadarVisible => _visible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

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
            ApplyVisibility();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_rootPanel) Destroy(_rootPanel);
            if (_material) Destroy(_material);
        }

        public void SetRadarVisible(bool visible)
        {
            _visible = visible;
            PlayerPrefs.SetInt("Setting_RadarVisible", visible ? 1 : 0);
            ApplyVisibility();
        }

        public void CycleScale()
        {
            if (!_visible) _scaleIndex = 0;
            else if (_scaleIndex + 1 < Ranges.Length) _scaleIndex++;
            else
            {
                SetRadarVisible(false);
                return;
            }
            SetRadarVisible(true);
            if (_rangeLabel) _rangeLabel.text = Labels[_scaleIndex];
        }

        private void ApplyVisibility()
        {
            if (!_rootPanel) return;
            bool show = _visible && !WorkshopUI.MenuOpen;
            if (_rootPanel.activeSelf == show) return;
            _rootPanel.SetActive(show);
            _snapView = true;
            _nextObjectiveUpdate = 0f;
        }

        private void LateUpdate()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame && !WorkshopUI.MenuOpen)
                CycleScale();

            ApplyVisibility();
            if (!_rootPanel || !_rootPanel.activeSelf) return;

            if (Time.unscaledTime >= _nextObjectiveUpdate)
            {
                _nextObjectiveUpdate = Time.unscaledTime + 0.12f;
                RefreshObjective();
            }
            DrawRadar();
        }

        private void BuildRadarUI()
        {
            Canvas canvas = InstanceHandler.TryGetInstance(out HUDView hud) ? hud.GetComponentInParent<Canvas>() : null;
            if (!canvas) canvas = FindAnyObjectByType<Canvas>();
            if (!canvas) return;
            var shader = Resources.Load<Shader>("WorkshopRadar");
            if (!shader)
            {
                Debug.LogError("Radarul nu a găsit shaderul WorkshopRadar.", this);
                return;
            }
            _material = new Material(shader) { name = "Workshop radar", hideFlags = HideFlags.DontSave };

            // A nested canvas keeps the moving markers from rebatching the rest of the HUD.
            _rootPanel = new GameObject("Radar", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_rootPanel.transform;
            root.SetParent(canvas.transform, false);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
            root.anchoredPosition = new Vector2(18f, 16f);
            root.sizeDelta = new Vector2(Diameter, Diameter + 24f);
            if (InstanceHandler.TryGetInstance(out UpgradeShopView shop) && shop.transform.parent == canvas.transform)
                root.SetSiblingIndex(shop.transform.GetSiblingIndex());

            var map = CreateSymbol(root, "Cadran", Symbol.Map, Diameter, Color.white);
            map.anchorMin = map.anchorMax = new Vector2(0.5f, 1f);
            map.pivot = new Vector2(0.5f, 1f);
            map.anchoredPosition = Vector2.zero;

            _baseBlip = CreateSymbol(map, "Bază", Symbol.Base, 21f, WorkshopUI.Honey);
            _baseBearing = CreateSymbol(map, "Direcție bază", Symbol.Bearing, 11f, WorkshopUI.Honey);
            Color relayColor = new Color32(143, 213, 230, 255);
            for (int i = 0; i < _relays.Length; i++)
                _relays[i] = CreateSymbol(map, $"Releu {i + 1}", Symbol.Relay, 16f, relayColor);
            for (int i = 0; i < _drones.Length; i++)
                _drones[i] = CreateSymbol(map, $"Dronă {i + 1}", Symbol.Drone, 13f, WorkshopUI.Mint);

            Color eventColor = new Color32(255, 167, 107, 255);
            _meteorBlip = CreateSymbol(map, "Meteorit", Symbol.Meteor, 22f, eventColor);
            _meteorBearing = CreateSymbol(map, "Direcție meteorit", Symbol.Bearing, 11f, eventColor);
            _forestObjectiveBlip = CreateSymbol(map, "Obiectiv", Symbol.Objective, 24f, ObjectiveColor);
            _objectiveBearing = CreateSymbol(map, "Direcție obiectiv", Symbol.Bearing, 11f, ObjectiveColor);
            _playerBlip = CreateSymbol(map, "Jucător", Symbol.Player, 22f, WorkshopUI.Cream);

            MakeLabel(map, "Nord", "N", new Vector2(0.5f, 0.95f), new Vector2(25f, 20f), 16f, WorkshopUI.Cream);
            var legend = new GameObject("Scară", typeof(RectTransform), typeof(Image));
            var legendRect = (RectTransform)legend.transform;
            legendRect.SetParent(root, false);
            legendRect.anchorMin = legendRect.anchorMax = new Vector2(0.5f, 0f);
            legendRect.pivot = new Vector2(0.5f, 0f);
            legendRect.sizeDelta = new Vector2(124f, 26f);
            var surface = legend.GetComponent<Image>();
            surface.color = WorkshopUI.Panel;
            surface.raycastTarget = false;
            WorkshopUI.Round(surface);
            _rangeLabel = MakeLabel(legendRect, "Rază", Labels[_scaleIndex], new Vector2(0.63f, 0.5f), new Vector2(75f, 26f), 18f, WorkshopUI.Cream);
            MakeLabel(legendRect, "Unitate", "Rază", new Vector2(0.22f, 0.5f), new Vector2(48f, 26f), 15f, WorkshopUI.Muted);

            RefreshRadarBlips();
        }

        private RectTransform CreateSymbol(Transform parent, string label, Symbol symbol, float size, Color tint)
        {
            var obj = new GameObject(label, typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.sizeDelta = Vector2.one * size;
            var graphic = obj.GetComponent<RawImage>();
            graphic.material = _material;
            graphic.color = tint;
            graphic.maskable = false;
            graphic.raycastTarget = false;
            // Each offset selects a different analytic silhouette on the same batched material.
            graphic.uvRect = new Rect(2f * (int)symbol, 0f, 1f, 1f);
            return rect;
        }

        private static TMP_Text MakeLabel(Transform parent, string name, string text, Vector2 anchor, Vector2 size, float fontSize, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            var label = obj.GetComponent<TextMeshProUGUI>();
            label.font = WorkshopUI.BodyFont;
            label.fontSize = fontSize;
            label.color = color;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            return label;
        }

        private void RefreshRadarBlips()
        {
            RefreshObjective();
            DrawRadar();
        }

        private void RefreshObjective()
        {
            _hasObjective = ExpeditionJournal.TryGetFieldObjective(out var mission) && mission.HasTarget;
            if (_hasObjective) _destination = mission.Position;
        }

        private void DrawRadar()
        {
            if (!_material) return;
            var player = PlayerSuck.LocalInstance;
            Vector3 center = ProceduralWorldRings.Instance != null ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero;
            Vector3 playerPos = player ? player.transform.position : center;
            bool overview = _scaleIndex == Ranges.Length - 1;
            Vector2 originGoal = overview ? Plane(center) : Plane(playerPos);
            Vector2 playerPlane = Plane(playerPos);
            bool fastTravel = !overview && (playerPlane - _lastPlayerPosition).sqrMagnitude > 100f * 100f;
            _lastPlayerPosition = playerPlane;
            bool reducedMotion = WorkshopUI.ReducedMotion;
            float delta = Time.unscaledDeltaTime;

            if (_snapView || reducedMotion)
            {
                _range = Ranges[_scaleIndex];
                _origin = originGoal;
                _rangeVelocity = 0f;
                _snapView = false;
            }
            else
            {
                _range = Mathf.SmoothDamp(_range, Ranges[_scaleIndex], ref _rangeVelocity, 0.085f, Mathf.Infinity, delta);
                _origin = fastTravel ? originGoal : Vector2.Lerp(_origin, originGoal, 1f - Mathf.Exp(-18f * delta));
            }

            Vector2 localCenter = _origin - Plane(center);
            _material.SetVector(ViewId, new Vector4(localCenter.x, localCenter.y, _range, FaceRadius));
            UpdateBands();

            Place(_baseBlip, center, true, _baseBearing);
            SetShown(_forestObjectiveBlip, _hasObjective);
            if (_hasObjective) Place(_forestObjectiveBlip, _destination, true, _objectiveBearing);
            else SetShown(_objectiveBearing, false);

            var events = WorldEventManager.Instance;
            bool meteor = events != null && events.HasActiveMeteor;
            if (meteor && !_meteorBlip.gameObject.activeSelf) _meteorAcquiredAt = Time.unscaledTime;
            SetShown(_meteorBlip, meteor);
            if (meteor) Place(_meteorBlip, events.ActiveMeteorPosition, true, _meteorBearing);
            else SetShown(_meteorBearing, false);
            float phase = Time.unscaledTime * (Mathf.PI * 2f / 6f);
            float acquisition = Mathf.Clamp01((Time.unscaledTime - _meteorAcquiredAt) / 0.3f);
            _material.SetVector(SweepId, reducedMotion ? Vector4.zero :
                new Vector4(Mathf.Sin(phase), Mathf.Cos(phase), 1f, acquisition));

            _dronePositions.Clear();
            if (DroneFleetManager.Instance != null) DroneFleetManager.Instance.FillActivePositions(_dronePositions);
            for (int i = 0; i < _drones.Length; i++)
            {
                if (i < _dronePositions.Count) Place(_drones[i], _dronePositions[i], false);
                else SetShown(_drones[i], false);
            }
            var relays = FieldRelayManager.Instance != null ? FieldRelayManager.Instance.RelayPositions : null;
            for (int i = 0; i < _relays.Length; i++)
            {
                if (relays != null && i < relays.Count) Place(_relays[i], relays[i], false);
                else SetShown(_relays[i], false);
            }

            SetShown(_playerBlip, player);
            if (player)
            {
                Place(_playerBlip, playerPos, true);
                _playerBlip.localRotation = Quaternion.Euler(0f, 0f, -player.transform.eulerAngles.y);
            }
        }

        private void UpdateBands()
        {
            int tier = PlayerUpgrades.PiercingTier;
            if (tier == _paintedTier) return;
            _paintedTier = tier;
            for (int i = 0; i < _bands.Length; i++)
            {
                var biome = BiomeRingCatalog.GetByIndex(i);
                bool unlocked = tier >= biome.RequiredPiercingTier;
                var fill = Color.Lerp(WorkshopUI.Ink, biome.GroundTint, unlocked ? 0.66f : 0.26f);
                var edge = Color.Lerp(WorkshopUI.Muted, biome.FrontierGlowColor, unlocked ? 0.47f : 0.21f);
                _bands[i] = new Vector4(fill.r, fill.g, fill.b, biome.OuterRadius);
                _borders[i] = new Vector4(edge.r, edge.g, edge.b, unlocked ? 0.8f : 0.38f);
            }
            _material.SetVectorArray(BandsId, _bands);
            _material.SetVectorArray(BordersId, _borders);
        }

        private static Vector2 Plane(Vector3 position) => new Vector2(position.x, position.z);

        private void Place(RectTransform marker, Vector3 position, bool keepAtEdge, RectTransform bearing = null)
        {
            Vector2 offset = (Plane(position) - _origin) * (MapRadius / _range);
            float limit = MapRadius - marker.sizeDelta.x * 0.36f;
            bool onEdge = offset.sqrMagnitude > limit * limit;
            SetShown(marker, !onEdge || keepAtEdge);
            if (bearing) SetShown(bearing, onEdge);
            if (onEdge)
            {
                if (!keepAtEdge) return;
                Vector2 direction = offset.normalized;
                offset = direction * limit;
                if (bearing)
                {
                    bearing.anchoredPosition = direction * (MapRadius + 1f);
                    bearing.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);
                }
            }
            marker.anchoredPosition = offset;
        }

        private static void SetShown(RectTransform rect, bool show)
        {
            if (rect.gameObject.activeSelf != show) rect.gameObject.SetActive(show);
        }
    }
}
