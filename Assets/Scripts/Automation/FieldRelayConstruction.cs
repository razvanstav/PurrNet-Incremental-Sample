using System;
using UnityEngine;

namespace ProgressiveSample
{
    // The three industrial kinds use their campaign ring numbers, including in the save.
    public enum RelayBuildKind { None = 0, Field = 1, Quarry = 2, Gold = 3, Crystal = 4 }

    [Serializable]
    public sealed class RelayConstructionState
    {
        public RelayBuildKind kind;
        public Vector3 position;
        public float elapsed;
        public bool relocating;
    }

    public partial class FieldRelayManager
    {
        public const float BuildSeconds = 8f;
        public const float RelocationSeconds = 4f;
        private RelayConstructionState _construction;
        private Transform _site, _deck, _mast, _head, _weldingRing, _workshopFrame;
        private RelayIntakeArt _assembly;

        public bool IsBuilding => _construction != null;
        internal string ConstructionSummary => !IsBuilding ? "" :
            $"{BuildName} · {(_construction.relocating ? "mutare" : "montaj")} {Mathf.CeilToInt(BuildDuration - _construction.elapsed)} s";
        private float BuildDuration => _construction.relocating ? RelocationSeconds : BuildSeconds;
        private float BuildFraction => Mathf.Clamp01(_construction.elapsed / BuildDuration);
        private string BuildStatusText => $"Șantier · {Mathf.CeilToInt(BuildDuration - _construction.elapsed)} s";
        private string BuildName => _construction.kind switch
        {
            RelayBuildKind.Quarry => "Releu de carieră",
            RelayBuildKind.Gold => "Releu aurifer",
            RelayBuildKind.Crystal => "Releu fotonic",
            _ => "Releu de câmp"
        };

        public bool TryDeployFieldRelay(Vector3 position)
        {
            Vector3 center = ProceduralWorldRings.Instance ? ProceduralWorldRings.Instance.WorldCenter : Vector3.zero;
            Vector3 offset = position - center;
            if (IsBuilding || MaxRelayCount <= 0 || offset.x * offset.x + offset.z * offset.z < 16f * 16f) return false;
            return BeginConstruction(RelayBuildKind.Field, position, ActiveRelayCount >= MaxRelayCount);
        }

        public bool TryDeployQuarryRelay(Vector3 position)
        {
            if (IsBuilding || !ForestExpedition.Instance || !ForestExpedition.Instance.CopperUnlocked || !InQuarry(position)) return false;
            bool moving = QuarryRelayBuilt;
            if (!moving && EconomyManager.Instance?.TrySpendCopperCoils(QuarryRelayCost) != true) return false;
            return BeginConstruction(RelayBuildKind.Quarry, position, moving);
        }

        public bool TryDeployGoldRelay(Vector3 position)
        {
            var economy = EconomyManager.Instance;
            if (IsBuilding || !economy || !CopperExpedition.Instance || !CopperExpedition.Instance.GoldUnlocked || !InGold(position)) return false;
            bool moving = economy.CopperExtractorBuilt;
            if (!moving && (!EconomyManager.RoutesToGoldMint(ResourceType.Gold) ||
                !economy.TrySpendGoldMaterials(EconomyManager.ExtractorIngotCost, 0))) return false;
            return BeginConstruction(RelayBuildKind.Gold, position, moving);
        }

        public bool TryDeployCrystalRelay(Vector3 position)
        {
            var economy = EconomyManager.Instance;
            if (IsBuilding || !economy || !GoldExpedition.Instance || !GoldExpedition.Instance.CrystalUnlocked ||
                !InRing(position, ResourceType.Crystal)) return false;
            bool moving = economy.GoldDrillBuilt;
            if (!moving && (!EconomyManager.RoutesToCapacitorPress(ResourceType.Crystal) ||
                !economy.TrySpendCrystalMaterials(1, 0))) return false;
            return BeginConstruction(RelayBuildKind.Crystal, position, moving);
        }

        private bool BeginConstruction(RelayBuildKind kind, Vector3 position, bool moving)
        {
            position.y = 0f;
            _construction = new RelayConstructionState { kind = kind, position = position, relocating = moving };
            CreateSite();
            SaveManager.Instance?.SaveGame();
            FloatingTextManager.Spawn(position + Vector3.up * 2.4f,
                $"{BuildName} · {(moving ? "mutare" : "montaj")} {BuildDuration:0} s", WorkshopUI.Honey);
            return true;
        }

        internal RelayConstructionState CaptureConstruction() => _construction;

        internal void RestoreConstruction(RelayConstructionState saved)
        {
            ClearConstruction();
            if (saved == null || saved.kind < RelayBuildKind.Field || saved.kind > RelayBuildKind.Crystal ||
                !float.IsFinite(saved.position.x) || !float.IsFinite(saved.position.z) ||
                saved.kind == RelayBuildKind.Field && MaxRelayCount <= 0) return;
            _construction = saved;
            saved.position.y = 0f;
            saved.elapsed = float.IsFinite(saved.elapsed) ? Mathf.Clamp(saved.elapsed, 0f, BuildDuration) : 0f;
            CreateSite();
        }

        internal void ClearConstruction()
        {
            _construction = null;
            if (!_site) return;
            _site.gameObject.SetActive(false);
            Destroy(_site.gameObject);
            _site = null;
            _workshopFrame = null;
            _assembly = null;
        }

        internal bool TryGetBuildMission(int ring, out MissionObjective mission)
        {
            mission = default;
            if (!IsBuilding || _construction.kind == RelayBuildKind.Field || (int)_construction.kind != ring) return false;
            mission = new MissionObjective(ring, BuildName, "Atelierul montează releul pe amplasamentul ales.",
                "Poți continua să strângi material cât timp se montează releul.", "Șantierul releului",
                _construction.position, BuildStatusText);
            return true;
        }

        private void AdvanceConstruction(float seconds)
        {
            if (!IsBuilding || seconds <= 0f) return;
            _construction.elapsed += seconds;
            if (_construction.elapsed < BuildDuration) { AnimateSite(); return; }
            var job = _construction;
            var economy = EconomyManager.Instance;
            if (!economy) return;
            string name = BuildName;
            ClearConstruction();
            switch (job.kind)
            {
                case RelayBuildKind.Quarry:
                    RestoreQuarryRelay(true, job.position);
                    break;
                case RelayBuildKind.Gold:
                    if (!job.relocating) economy.CommissionCopperExtractor();
                    if (!QuarryRelayBuilt) RestoreQuarryRelay(true, CopperExpedition.Instance.MonolithPosition - Vector3.forward * 50f);
                    RestoreGoldRelay(job.position);
                    break;
                case RelayBuildKind.Crystal:
                    if (!job.relocating) economy.CommissionGoldDrill();
                    if (_goldRelay == null) RestoreGoldRelay(GoldExpedition.Instance.GoldEntryPosition);
                    RestoreCrystalRelay(job.position);
                    break;
                case RelayBuildKind.Field:
                    if (MaxRelayCount <= 0) return;
                    if (ActiveRelayCount >= MaxRelayCount) DestroyRelayAt(_relays.FindIndex(IsOrdinaryRelay));
                    SpawnRelayAt(job.position);
                    break;
            }
            SaveManager.Instance?.SaveGame();
            ProceduralAudioBank.PlayBuySuccess();
            FloatingTextManager.Spawn(job.position + Vector3.up * 3f, $"{name} · conectat", WorkshopUI.Mint);
            OnRelayDeployed?.Invoke(job.position, job.relocating);
        }

        private void CreateSite()
        {
            _site = new GameObject("Șantier · " + BuildName).transform;
            _site.SetParent(transform, false);
            _site.position = _construction.position;
            // At an existing terminal assemble on its apron so the working receiver stays visible.
            bool onTerminal = _relays.Exists(node => (node.Position - _site.position).sqrMagnitude < 4f);
            if (onTerminal) _site.position += Vector3.back * 3.5f;
            else if (ForestArtStyle.Detailed && _construction.kind != RelayBuildKind.Field)
            {
                _workshopFrame = new GameObject("Montajul platformei").transform;
                _workshopFrame.SetParent(_site, false);
                var resource = _construction.kind == RelayBuildKind.Quarry ? ResourceType.Copper :
                    _construction.kind == RelayBuildKind.Gold ? ResourceType.Gold : ResourceType.Crystal;
                RelayWorkshopArt.Build(_workshopFrame, resource);
            }
            var steel = MaterialPalette.Get(new Color(.25f, .32f, .34f), .4f, .55f);
            var enamel = MaterialPalette.Get(new Color(.94f, .59f, .18f), .43f, .20f);
            var light = MaterialPalette.Get(new Color(1f, .80f, .39f), .25f, .08f, new Color(.90f, .46f, .09f));
            var foot = ProceduralMeshKit.GetChassisMesh();
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                AddPart("Baliză de montaj", _site, foot, enamel, new Vector3(x * 1.65f, .02f, z * 1.25f), new Vector3(.26f,.58f,.26f));
            if (ForestArtStyle.Detailed)
            {
                var type = _construction.kind switch
                {
                    RelayBuildKind.Quarry => ResourceType.Copper, RelayBuildKind.Gold => ResourceType.Gold,
                    RelayBuildKind.Crystal => ResourceType.Crystal, _ => ResourceType.Wood
                };
                _assembly = new RelayIntakeArt(_site, type);
            }
            else
            {
                _deck = AddPart("Soclu", _site, foot, steel, Vector3.zero, Vector3.one);
                _mast = AddPart("Catarg telescopic", _site, ProceduralMeshKit.GetPylonMesh(), enamel, Vector3.up * .25f, Vector3.one);
                _head = AddPart("Lentilă în montaj", _site, ProceduralMeshKit.GetCrystalMesh(), light, Vector3.zero, Vector3.one);
            }
            _weldingRing = AddPart("Inel de sudură", _site, ProceduralMeshKit.GetPylonHaloMesh(), light,
                Vector3.zero, new Vector3(1.05f, .6f, 1.05f));
            MachineStatusSign.Register(_site, new Vector3(.8f, 2.6f, .4f), () =>
                new MachineStatus(BuildName, "", BuildStatusText, BuildFraction < .3f ? "Fixează soclul" :
                    BuildFraction < .75f ? "Montează mecanismul" : "Conectează admisia", WorkshopUI.Honey, BuildFraction));
            AnimateSite();
        }

        private void AnimateSite()
        {
            float t = BuildFraction;
            float baseT = Mathf.SmoothStep(0f, 1f, t / .3f);
            float mastT = Mathf.SmoothStep(0f, 1f, (t - .2f) / .55f);
            float headT = Mathf.SmoothStep(0f, 1f, (t - .68f) / .32f);
            if (_workshopFrame) _workshopFrame.localScale = new Vector3(1f, .03f + .97f * mastT, 1f);
            if (_assembly != null) _assembly.Mount(t);
            else
            {
                _deck.localScale = new Vector3(1.7f, .04f + .46f * baseT, 1.35f);
                _mast.localScale = new Vector3(.85f, .04f + .92f * mastT, .85f);
                _head.localPosition = Vector3.up * (2.7f + .65f * (1f - headT));
                _head.localScale = Vector3.one * (.82f * headT);
            }
            _weldingRing.localPosition = Vector3.up * (.15f + 2.55f * t);
            _weldingRing.localRotation = Quaternion.Euler(0f, t * 360f, 0f);
        }
    }
}
