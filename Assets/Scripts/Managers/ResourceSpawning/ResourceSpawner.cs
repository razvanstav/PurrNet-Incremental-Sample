using System.Collections.Generic;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    public class ResourceSpawner : NetworkIdentity
    {
        [Header("Layers")]
        public SpawnLayer[] layers;

        [Header("Spawn Settings")]
        public float spawnRadius = 50f;
        public float despawnRadius = 100f;
        public int maxSpawnsPerFrame = 5;
        public float spawnInterval = 0.5f;

        [Header("Density")]
        public float noiseScale = 0.05f;
        public float densityThreshold = 0.4f;
        public float minSpacing = 3f;

        [Header("Respawn Settings")]
        public float respawnDelay = 30f;

        [Header("Validation")]
        public LayerMask overlapMask;
        public int maxPlacementAttempts = 10;

        private readonly List<Transform> _players = new();
        private readonly List<Transform> _pendingBurst = new();
        private readonly List<SpawnExclusionZone> _exclusionZones = new();

        private readonly HashSet<Vector2Int> _occupiedCells = new();
        private readonly HashSet<Vector2Int> _attemptedCells = new();
        private readonly List<Vector2Int> _attemptedCellsList = new();

        private readonly Dictionary<Vector2Int, GameObject> _spawnedResources = new();
        private readonly List<Vector2Int> _spawnedResourceKeys = new();
        // A displaced deposit still belongs to its original cell and keeps its damage, yield and respawn.
        private readonly Dictionary<Vector2Int, (Vector3 Home, Vector2Int? Slot)> _workshopMoves = new();
        private readonly HashSet<Vector2Int> _workshopSlots = new();

        private readonly Dictionary<Vector2Int, float> _respawnCells = new();
        private readonly List<Vector2Int> _respawnCellKeys = new();

        private readonly List<float> _layerWeights = new();
        private readonly List<Vector2Int> _toRemoveCells = new();
        private readonly List<Vector2Int> _toCleanupCells = new();

        private Collider[] _overlapBuffer = new Collider[16];
        private float _spawnTimer;
        private float _noiseOffsetX;
        private float _noiseOffsetZ;
        private bool _initialized;

        private SpawnContext _spawnContext;
        private Vector3 _worldCenter;
        private Loot _defaultLootPrefab;
        private int _resourceLayer = 6;
        private ForestVegetationArt _forestArt;

        private void Awake()
        {
            InstanceHandler.RegisterInstance(this);
            CacheRingSpawnTemplates();
            if (ForestArtStyle.Detailed) _forestArt = new ForestVegetationArt(transform);
        }

        private void Start()
        {
            var baseObj = FindFirstObjectByType<Base>();
            _worldCenter = baseObj != null
                ? new Vector3(baseObj.transform.position.x, 0f, baseObj.transform.position.z)
                : Vector3.zero;
            if (_forestArt != null) StartCoroutine(_forestArt.BuildUnderstory(_worldCenter));
        }

        private void CacheRingSpawnTemplates()
        {
            if (layers == null) return;
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                if (layer == null || layer.prefabs == null) continue;
                for (int p = 0; p < layer.prefabs.Length; p++)
                {
                    var prefab = layer.prefabs[p];
                    if (prefab == null) continue;
                    _resourceLayer = ProceduralNodeFactory.ResolveResourceLayer(prefab);
                    if (prefab.TryGetComponent<BaseMineable>(out var mineable) && mineable.dropPrefab != null)
                    {
                        _defaultLootPrefab = mineable.dropPrefab;
                        BaseMineable.RegisterDefaultTemplates(mineable.dropPrefab, mineable.hitSounds);
                        return;
                    }
                }
            }
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (isServer)
                InitSeed(Random.Range(-10000, 10000));
        }

        [ObserversRpc(bufferLast: true)]
        private void InitSeed(int seed)
        {
            Random.InitState(seed);
            _noiseOffsetX = Random.Range(0f, 10000f);
            _noiseOffsetZ = Random.Range(0f, 10000f);
            _initialized = true;

            for (int i = 0; i < _pendingBurst.Count; i++)
                BurstSpawnAroundPlayer(_pendingBurst[i]);
            _pendingBurst.Clear();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _forestArt?.Dispose();
            InstanceHandler.UnregisterInstance<ResourceSpawner>();
        }

        public void RegisterPlayer(Transform player)
        {
            if (_players.Contains(player)) return;
            _players.Add(player);
            if (_initialized)
                BurstSpawnAroundPlayer(player);
            else
                _pendingBurst.Add(player);
        }

        public void UnregisterPlayer(Transform player)
        {
            _players.Remove(player);
            _pendingBurst.Remove(player);
        }

        public void RegisterExclusionZone(SpawnExclusionZone zone)
        {
            if (!_exclusionZones.Contains(zone))
                _exclusionZones.Add(zone);
        }

        public void UnregisterExclusionZone(SpawnExclusionZone zone)
        {
            _exclusionZones.Remove(zone);
        }

        public void OnResourceHarvested(GameObject resource)
        {
            Vector2Int foundCell = default;
            bool found = false;

            for (int i = 0; i < _spawnedResourceKeys.Count; i++)
            {
                if (_spawnedResources[_spawnedResourceKeys[i]] == resource)
                {
                    foundCell = _spawnedResourceKeys[i];
                    found = true;
                    break;
                }
            }

            if (!found) return;

            if (_forestArt != null && resource.TryGetComponent<BaseMineable>(out var node) &&
                node.resourceType == ResourceType.Wood && node.currentHealth <= 0)
            {
                var radius = BiomeRingCatalog.GetByResource(ResourceType.Wood).OuterRadius;
                if ((resource.transform.position - _worldCenter).sqrMagnitude < radius * radius)
                    _forestArt.LeaveStump(resource.transform, respawnDelay);
            }
            RemoveSpawnedResource(foundCell);
            _occupiedCells.Remove(foundCell);

            if (!_attemptedCells.Contains(foundCell))
            {
                _attemptedCells.Add(foundCell);
                _attemptedCellsList.Add(foundCell);
            }

            _respawnCells[foundCell] = Time.time + respawnDelay;
            if (!_respawnCellKeys.Contains(foundCell))
                _respawnCellKeys.Add(foundCell);
        }

        private static float WorkshopRadius(ResourceType type, float scale) =>
            .20f + (type == ResourceType.Wood ? 1.8f : 1.2f) * scale;

        private static bool WorkshopBlocksSpawn(Vector3 position, ResourceType type, float scale) =>
            ForestArtStyle.Detailed && FieldRelayManager.Instance != null &&
            FieldRelayManager.Instance.CoversOre(position, WorkshopRadius(type, scale));

        internal void UpdateWorkshopClearance(FieldRelayManager workshops)
        {
            foreach (var cell in _spawnedResourceKeys)
            {
                var obj = _spawnedResources[cell];
                if (!obj || !obj.TryGetComponent<BaseMineable>(out var node)) continue;
                bool moved = _workshopMoves.TryGetValue(cell, out var previous);
                Vector3 home = moved ? previous.Home : obj.transform.position;
                float radius = WorkshopRadius(node.resourceType, obj.transform.localScale.x);
                if (!workshops.CoversOre(home, radius))
                {
                    if (!moved) continue;
                    ReleaseWorkshopSlot(cell);
                    obj.transform.position = home;
                    obj.SetActive(true);
                    continue;
                }
                if (moved && previous.Slot.HasValue && !workshops.CoversOre(obj.transform.position, radius)) continue;

                ReleaseWorkshopSlot(cell);
                if (FindWorkshopSlot(cell, home, radius, workshops, out var slot))
                {
                    _workshopMoves[cell] = (home, slot);
                    _workshopSlots.Add(slot);
                    obj.transform.position = CellToWorld(slot);
                    obj.SetActive(true);
                }
                else
                {
                    // A completely packed border has no legal survey slot. Keep the live node in
                    // reserve until moving a workshop releases its home or another position.
                    _workshopMoves[cell] = (home, null);
                    obj.SetActive(false);
                }
            }
        }

        private bool FindWorkshopSlot(Vector2Int cell, Vector3 home, float radius, FieldRelayManager workshops, out Vector2Int slot)
        {
            var homeRing = BiomeRingCatalog.GetAtDistance((home - _worldCenter).magnitude);
            for (int step = 1; step <= 14; step++)
                for (int z = -step; z <= step; z++)
                    for (int x = -step; x <= step; x++)
                    {
                        if (Mathf.Abs(x) != step && Mathf.Abs(z) != step) continue;
                        var candidate = cell + new Vector2Int(x, z);
                        if (_occupiedCells.Contains(candidate) || _workshopSlots.Contains(candidate) || _respawnCells.ContainsKey(candidate)) continue;
                        Vector3 point = CellToWorld(candidate);
                        Vector3 local = point - _worldCenter;
                        float distance = local.magnitude;
                        if (distance < homeRing.InnerRadius || distance >= homeRing.OuterRadius ||
                            workshops.CoversOre(point, radius) || MineralTerrainArt.IsPassage(local, radius) ||
                            IsInExclusionZone(point)) continue;
                        if (homeRing.ResourceType == ResourceType.Wood && ForestFloorArt.IsTrail(new Vector2(local.x, local.z))) continue;
                        if ((ForestExpedition.Instance != null && ForestExpedition.Instance.IsLandmarkArea(point, radius)) ||
                            (CopperExpedition.Instance != null && CopperExpedition.Instance.IsLandmarkArea(point, radius)) ||
                            (GoldExpedition.Instance != null && GoldExpedition.Instance.IsLandmarkArea(point, radius)) ||
                            (CrystalExpedition.Instance != null && CrystalExpedition.Instance.IsLandmarkArea(point)) ||
                            (CoreExpedition.Instance != null && CoreExpedition.Instance.IsLandmarkArea(point, radius))) continue;
                        if (Physics.CheckSphere(point + Vector3.up * .55f, radius, 1 << _resourceLayer, QueryTriggerInteraction.Ignore)) continue;
                        slot = candidate;
                        return true;
                    }
            slot = default;
            return false;
        }

        private void ReleaseWorkshopSlot(Vector2Int cell)
        {
            if (!_workshopMoves.TryGetValue(cell, out var move)) return;
            if (move.Slot.HasValue) _workshopSlots.Remove(move.Slot.Value);
            _workshopMoves.Remove(cell);
        }

        private void BurstSpawnAroundPlayer(Transform player)
        {
            Vector3 playerPos = player.position;
            // Instant burst fills the immediate viewport; ProcessSpawning smoothly streams the outer ring
            float burstRadius = Mathf.Min(spawnRadius, 52f);
            int cellRadius = Mathf.CeilToInt(burstRadius / minSpacing);
            Vector2Int playerCell = WorldToCell(playerPos);
            float burstRadiusSqr = burstRadius * burstRadius;

            for (int x = -cellRadius; x <= cellRadius; x++)
            {
                for (int z = -cellRadius; z <= cellRadius; z++)
                {
                    Vector2Int cell = new Vector2Int(playerCell.x + x, playerCell.y + z);
                    if ((CellToWorld(cell) - playerPos).sqrMagnitude > burstRadiusSqr)
                        continue;
                    TrySpawnAtCell(cell);
                }
            }
        }

        private void Update()
        {
            if (!_initialized) return;
            if (_players.Count == 0) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = spawnInterval;
                ProcessSpawning();
                CleanupDistantResources();
            }
        }

        private void ProcessSpawning()
        {
            float now = Time.time;
            _toRemoveCells.Clear();

            for (int i = 0; i < _respawnCellKeys.Count; i++)
            {
                var cell = _respawnCellKeys[i];
                if (_respawnCells[cell] <= now)
                    _toRemoveCells.Add(cell);
            }

            for (int i = 0; i < _toRemoveCells.Count; i++)
            {
                var cell = _toRemoveCells[i];
                _respawnCells.Remove(cell);
                _respawnCellKeys.Remove(cell);

                if (_attemptedCells.Remove(cell))
                    _attemptedCellsList.Remove(cell);
            }

            int spawned = 0;
            float spawnRadiusSqr = spawnRadius * spawnRadius;

            for (int p = 0; p < _players.Count && spawned < maxSpawnsPerFrame; p++)
            {
                Vector3 playerPos = _players[p].position;
                int cellRadius = Mathf.CeilToInt(spawnRadius / minSpacing);
                Vector2Int playerCell = WorldToCell(playerPos);

                for (int x = -cellRadius; x <= cellRadius && spawned < maxSpawnsPerFrame; x++)
                {
                    for (int z = -cellRadius; z <= cellRadius && spawned < maxSpawnsPerFrame; z++)
                    {
                        Vector2Int cell = new Vector2Int(playerCell.x + x, playerCell.y + z);
                        if ((CellToWorld(cell) - playerPos).sqrMagnitude > spawnRadiusSqr) continue;
                        if (_occupiedCells.Contains(cell)) continue;
                        if (_attemptedCells.Contains(cell)) continue;
                        if (TrySpawnAtCell(cell)) spawned++;
                    }
                }
            }
        }

        private bool TrySpawnAtCell(Vector2Int cell)
        {
            if (_occupiedCells.Contains(cell) || _workshopSlots.Contains(cell)) return false;
            if (_attemptedCells.Contains(cell)) return false;

            _attemptedCells.Add(cell);
            _attemptedCellsList.Add(cell);

            Vector3 position = CellToWorld(cell);

            float noise = Mathf.PerlinNoise(
                position.x * noiseScale + _noiseOffsetX,
                position.z * noiseScale + _noiseOffsetZ);

            if (noise < densityThreshold && (_forestArt == null ||
                !ForestVegetationArt.IsRimTreeCell(cell, position, _worldCenter, minSpacing))) return false;
            if (IsInExclusionZone(position)) return false;
            if (ForestExpedition.Instance != null && ForestExpedition.Instance.IsLandmarkArea(position)) return false;
            if (CopperExpedition.Instance != null && CopperExpedition.Instance.IsLandmarkArea(position)) return false;
            if (GoldExpedition.Instance != null && GoldExpedition.Instance.IsLandmarkArea(position)) return false;
            if (CrystalExpedition.Instance != null && CrystalExpedition.Instance.IsLandmarkArea(position)) return false;
            if (CoreExpedition.Instance != null && CoreExpedition.Instance.IsLandmarkArea(position, 1.8f)) return false;

            float distFromCenter = new Vector2(position.x - _worldCenter.x, position.z - _worldCenter.z).magnitude;
            if (distFromCenter > BiomeRingCatalog.WorldOuterRadius - 4f)
                return false;

            BiomeRingInfo ring = BiomeRingCatalog.SampleSpawnRing(distFromCenter, Random.value);

            float depth = BiomeRingCatalog.GetDepthProgress(ring, distFromCenter);
            bool isMega = depth >= 0.28f && Random.value < Mathf.Lerp(0.05f, 0.14f, depth);
            float depthScale = BiomeRingCatalog.GetDepthScaleMultiplier(ring, distFromCenter) * (isMega ? 1.42f : 1f);
            int finalHp = Mathf.Max(1, Mathf.RoundToInt(
                ring.NodeMaxHealth *
                BiomeRingCatalog.GetDepthHealthMultiplier(ring, distFromCenter) *
                (isMega ? 2.2f : 1f)));
            double finalYield = ring.YieldMultiplier *
                BiomeRingCatalog.GetDepthYieldMultiplier(ring, distFromCenter) *
                (isMega ? 3.0 : 1.0);

            Vector3 jitter = new Vector3(
                Random.Range(-minSpacing * 0.4f, minSpacing * 0.4f),
                0f,
                Random.Range(-minSpacing * 0.4f, minSpacing * 0.4f));

            Vector3 finalPos = position + jitter;
            if (ForestArtStyle.Detailed && MineralTerrainArt.IsPassage(finalPos - _worldCenter, .7f)) return false;
            GameObject instance;

            if (ring.ResourceType == ResourceType.Wood)
            {
                Vector3 local = finalPos - _worldCenter;
                bool detailedForest = _forestArt != null && local.sqrMagnitude < ring.OuterRadius * ring.OuterRadius;
                if (detailedForest && ForestFloorArt.IsTrail(new Vector2(local.x, local.z))) return false;
                SpawnLayer layer = SelectLayer(position);
                if (layer == null) return false;
                if (!IsPositionClear(position, layer.minDistanceBetween)) return false;

                GameObject prefab = layer.GetPrefab();
                if (prefab == null) return false;

                Quaternion rotation = layer.GetRotation(finalPos);
                Vector3 treeScale = layer.GetScale(finalPos) * depthScale;
                if (WorkshopBlocksSpawn(finalPos, ResourceType.Wood, treeScale.x)) return false;
                instance = Instantiate(prefab, finalPos, rotation);
                instance.transform.localScale = treeScale;
                if (detailedForest) _forestArt.StyleTree(instance, cell);

                if (isMega)
                    ProceduralNodeFactory.AttachMegaHalo(instance.transform, ring.FrontierGlowColor, _resourceLayer);

                if (instance.TryGetComponent<BaseMineable>(out var treeMineable))
                    treeMineable.ConfigureNode(ResourceType.Wood, finalHp, ring.RequiredPiercingTier, finalYield);
            }
            else
            {
                if (!IsPositionClear(position, ring.MinSpacing)) return false;
                Loot lootTemplate = _defaultLootPrefab != null ? _defaultLootPrefab : BaseMineable.DefaultLootPrefab;
                float nodeScale = Random.Range(0.88f, 1.18f) * depthScale;
                if (WorkshopBlocksSpawn(finalPos, ring.ResourceType, nodeScale)) return false;
                Quaternion nodeRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                instance = ProceduralNodeFactory.SpawnRingNode(
                    ring, finalPos, nodeRot, nodeScale, lootTemplate, _resourceLayer,
                    finalHp, finalYield, isMega);
            }

            _occupiedCells.Add(cell);
            _spawnedResources[cell] = instance;
            _spawnedResourceKeys.Add(cell);

            return true;
        }

        private void CleanupDistantResources()
        {
            float despawnRadiusSqr = despawnRadius * despawnRadius;

            _toCleanupCells.Clear();
            for (int i = 0; i < _spawnedResourceKeys.Count; i++)
            {
                var cell = _spawnedResourceKeys[i];
                var instance = _spawnedResources[cell];

                if (!instance)
                {
                    _toCleanupCells.Add(cell);
                    continue;
                }

                Vector3 resourcePos = instance.transform.position;
                bool nearAnyPlayer = false;

                for (int p = 0; p < _players.Count; p++)
                {
                    if ((_players[p].position - resourcePos).sqrMagnitude <= despawnRadiusSqr)
                    {
                        nearAnyPlayer = true;
                        break;
                    }
                }

                if (!nearAnyPlayer)
                    _toCleanupCells.Add(cell);
            }

            for (int i = 0; i < _toCleanupCells.Count; i++)
            {
                var cell = _toCleanupCells[i];
                if (_spawnedResources.TryGetValue(cell, out var instance) && instance)
                    Destroy(instance);

                RemoveSpawnedResource(cell);
                _occupiedCells.Remove(cell);

                if (_attemptedCells.Remove(cell))
                    _attemptedCellsList.Remove(cell);
            }

            _toCleanupCells.Clear();
            for (int i = 0; i < _attemptedCellsList.Count; i++)
            {
                var cell = _attemptedCellsList[i];
                if (_respawnCells.ContainsKey(cell)) continue;

                Vector3 cellWorld = CellToWorld(cell);
                bool nearAny = false;

                for (int p = 0; p < _players.Count; p++)
                {
                    if ((_players[p].position - cellWorld).sqrMagnitude <= despawnRadiusSqr)
                    {
                        nearAny = true;
                        break;
                    }
                }

                if (!nearAny)
                    _toCleanupCells.Add(cell);
            }

            for (int i = 0; i < _toCleanupCells.Count; i++)
            {
                var cell = _toCleanupCells[i];
                if (_attemptedCells.Remove(cell))
                    _attemptedCellsList.Remove(cell);
            }
        }

        private void RemoveSpawnedResource(Vector2Int cell)
        {
            ReleaseWorkshopSlot(cell);
            _spawnedResources.Remove(cell);
            _spawnedResourceKeys.Remove(cell);
        }

        private SpawnLayer SelectLayer(Vector3 position)
        {
            float distanceFromCenter = new Vector2(position.x, position.z).magnitude;
            _spawnContext.Position = position;
            _spawnContext.DistanceFromCenter = distanceFromCenter;
            _spawnContext.GameTime = Time.time;

            _layerWeights.Clear();
            float totalWeight = 0f;

            for (int i = 0; i < layers.Length; i++)
            {
                float weight = layers[i].GetWeight(_spawnContext);
                _layerWeights.Add(weight);
                totalWeight += weight;
            }

            if (totalWeight <= 0f) return null;

            float random = Random.value * totalWeight;
            float cumulative = 0f;

            for (int i = 0; i < layers.Length; i++)
            {
                cumulative += _layerWeights[i];
                if (random <= cumulative)
                    return layers[i];
            }

            return layers[^1];
        }

        private bool IsInExclusionZone(Vector3 position)
        {
            for (int i = 0; i < _exclusionZones.Count; i++)
            {
                var zone = _exclusionZones[i];
                if (!zone) continue;
                if ((zone.transform.position - position).sqrMagnitude <= zone.radius * zone.radius)
                    return true;
            }
            return false;
        }

        private bool IsPositionClear(Vector3 position, float minDistance)
        {
            return Physics.OverlapSphereNonAlloc(position, minDistance, _overlapBuffer, overlapMask) == 0;
        }

        private Vector2Int WorldToCell(Vector3 position)
        {
            return new Vector2Int(
                Mathf.FloorToInt(position.x / minSpacing),
                Mathf.FloorToInt(position.z / minSpacing));
        }

        private Vector3 CellToWorld(Vector2Int cell)
        {
            return new Vector3(
                (cell.x + 0.5f) * minSpacing,
                0f,
                (cell.y + 0.5f) * minSpacing);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, spawnRadius);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, despawnRadius);
        }
    }
}
