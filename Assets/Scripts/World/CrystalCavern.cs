using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class CrystalCavern
    {
        private readonly Transform[] _lasers = new Transform[CrystalExpedition.TowerCount];
        private readonly Transform[] _rotors = new Transform[CrystalExpedition.TowerCount];
        private readonly MeshRenderer[] _beams = new MeshRenderer[CrystalExpedition.TowerCount];
        private readonly MeshRenderer[] _lenses = new MeshRenderer[CrystalExpedition.TowerCount];
        private readonly MeshRenderer[,] _receivers = new MeshRenderer[CrystalExpedition.TowerCount, 3];
        private float _lastPulse;
        private int _face;
        private readonly GameObject[] _powerLines = new GameObject[CrystalExpedition.TowerCount];
        private readonly GameObject[] _halos = new GameObject[CrystalExpedition.TowerCount];
        private readonly MeshRenderer[] _foreheads = new MeshRenderer[CrystalExpedition.TowerCount];
        private readonly Transform[] _skulls = new Transform[CrystalExpedition.TowerCount];
        private readonly Quaternion[] _restPose = new Quaternion[CrystalExpedition.TowerCount];
        private readonly float[] _attention = new float[CrystalExpedition.TowerCount];
        private readonly GameObject _hydra;
        private readonly GameObject _rubble;
        private readonly Material _slate = MaterialPalette.Get(new Color(.12f, .20f, .27f), .38f, .45f);
        private readonly Material _steel = MaterialPalette.Get(new Color(.30f, .43f, .53f), .62f, .5f);
        private readonly Material _amethyst = MaterialPalette.Get(new Color(.54f, .29f, .79f), .65f, .26f, new Color(.15f,.03f,.25f));
        private readonly Material _ice = MaterialPalette.Get(new Color(.28f, .83f, .98f), .64f, .34f, new Color(.08f,.30f,.39f));
        private readonly Material _live = MaterialPalette.Get(new Color(.70f, 1f, 1f), .8f, .44f, new Color(.38f,1.05f,1.15f));
        private readonly Mesh _pylon = ProceduralMeshKit.GetPylonMesh();
        private readonly Mesh _crystal = ProceduralMeshKit.GetCrystalMesh();
        private readonly Mesh _rock = ProceduralMeshKit.GetSiloMoundMesh();
        private readonly Mesh _chassis = ProceduralMeshKit.GetChassisMesh();
        private readonly Mesh _halo = ProceduralMeshKit.GetPylonHaloMesh();

        public CrystalCavern(Transform owner, CrystalExpedition act)
        {
            for (int i = 0; i < _lasers.Length; i++)
            {
                var site = Root($"Soclu prismatic {i + 1}", owner, act.TowerPosition(i));
                AttachTarget(site, act, i, false);
                var turret = Root("Turn laser", site, site.position);
                _lasers[i] = turret;
                if (ForestArtStyle.Detailed)
                {
                    OreDepositArt.ExtractionPart(site, 0);
                    OreDepositArt.ExtractionPart(turret, 1);
                }
                else
                {
                    Part("Fundație", site, _chassis, _slate, Vector3.zero, new(1.7f,.56f,1.7f));
                    Part("Contact prismatic", site, _halo, _ice, Vector3.up * .45f, new(1.55f,.83f,1.55f));
                    Part("Piedestal", turret, _pylon, _steel, Vector3.up * .2f, new(1.8f,1.05f,1.8f));
                    for (int ring = 0; ring < 3; ring++)
                        Part("Disipator", turret, _halo, _steel, Vector3.up * (1.45f + .25f * ring), new(.86f,1.0f,.86f));
                }
                for (int vein = 0; vein < 3; vein++)
                {
                    Vector3 pos = VeinPosition(vein);
                    if (ForestArtStyle.Detailed)
                    {
                        var face = OreDepositArt.ExtractionPart(site, vein + 2);
                        face.localPosition = pos;
                        face.localRotation = Quaternion.Euler(0,vein*120,0);
                        face.localScale = new(1.08f,.56f,1.08f);
                        var pad = Part("Contactul filonului", site, _crystal, _ice,
                            pos.normalized * 2.92f + Vector3.up * .61f, new(.64f,.62f,.60f));
                        _receivers[i,vein] = pad.GetComponent<MeshRenderer>();
                        continue;
                    }
                    Part("Filon", site, _rock, _slate, pos, new(.96f,.55f,1.25f));
                    var shard = Part("Veină de cristal", site, _crystal, _ice, pos + Vector3.up * .45f, new(1.6f,1.8f,1.4f));
                    shard.localRotation = Quaternion.Euler(12, vein * 45, 28);
                }
                var rotor = Root("Turelă rotativă", turret, turret.position + Vector3.up * 2.7f);
                _rotors[i] = rotor;
                if (ForestArtStyle.Detailed)
                    MineralLandmarkArt.Model(rotor, "PrismTelescope", "Carcasă optică cu aripioare de cristal");
                else
                    Part("Cap optic", rotor, _chassis, _ice, new(0,-.2f,.15f), new(.6f,.68f,.9f));
                var emitter = Part("Lentilă", rotor, _crystal, _live, new(0,.02f,.72f), new(.9f,.8f,.9f));
                emitter.localRotation = Quaternion.Euler(90, 0, 0);
                _lenses[i] = emitter.GetComponent<MeshRenderer>();
                Vector3 beamTip = ForestArtStyle.Detailed ? new(0,-2.09f,2.92f) : new(0,-2.16f,3.35f);
                var beam = Strut("Fascicul de extracție", rotor, new(0,.02f,.72f), beamTip, .09f, _live);
                _beams[i] = beam.GetComponent<MeshRenderer>();
                _beams[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vector3 end = act.HeadPosition(i) - site.position;
                _powerLines[i] = Strut("Fibră optică", site, Vector3.up * .17f, end + Vector3.up * .17f, .13f, _ice).gameObject;
            }

            var lair = Root("Hidra Prismatică", owner, act.HydraPosition);
            _hydra = Root("Hidră", lair, lair.position).gameObject;
            var body = _hydra.transform;
            if (ForestArtStyle.Detailed)
            {
                MineralLandmarkArt.Model(body, "HydraBack", "Carapace și coadă prismatică");
            }
            else
            {
                Part("Trunchi", body, _rock, _slate, new(0,1.8f,1), new(5.5f,3.3f,4.0f));
                for (int i = 0; i < 4; i++)
                {
                    Part("Creastă", body, _crystal, _amethyst, new(0,3.7f - i*.48f,1.5f + i*.86f), new(2f-i*.3f,2.1f-i*.3f,1.85f));
                    Part("Coada", body, _rock, _slate, new(.3f*i,.85f,3 + i*.87f), Vector3.one * (2.1f-i*.43f));
                }
            }
            for (int i = 0; i < _halos.Length; i++)
            {
                Vector3 floor = act.HeadPosition(i) - lair.position;
                Vector3 crown = floor + Vector3.up * (i == 1 ? 6.4f : 4.7f);
                _foreheads[i] = ForestArtStyle.Detailed ? BuildPrismaticHead(body, floor, crown) :
                    BuildClassicHead(body, floor, crown);
                if (ForestArtStyle.Detailed)
                {
                    _skulls[i] = _foreheads[i].transform.parent;
                    _restPose[i] = _skulls[i].localRotation;
                }
                var target = Root($"Capul {i + 1}", body, act.HeadPosition(i));
                AttachTarget(target, act, i, true);
                _halos[i] = Part("Reflexie pe sol", target, _halo, _live, Vector3.up*.12f, new(2.3f,1,2.3f)).gameObject;
            }
            _rubble = Root("Fațetele Hidrei", lair, lair.position).gameObject;
            if (ForestArtStyle.Detailed)
            {
                MineralLandmarkArt.Model(_rubble.transform, "HydraRemains", "Pietre și solzi fracturați");
                return;
            }
            for (int i = 0; i < 8; i++)
            {
                var ray = Quaternion.Euler(0, i * 137f, 0) * Vector3.forward;
                var shard = Part("Așchie prismatică", _rubble.transform, _crystal, (i%2 == 0 ? _ice : _amethyst),
                    ray * (1.2f + i*.44f) + Vector3.up*.62f, new(2.6f,2.3f,2.8f));
                shard.localRotation = Quaternion.Euler(72,i*137,17);
            }
        }

        private MeshRenderer BuildPrismaticHead(Transform body, Vector3 floor, Vector3 crown)
        {
            Vector3 shoulder = new(floor.x * .19f, 2.45f, 1.8f);
            Vector3 firstBend = new(floor.x * .47f, crown.y * .54f, floor.z * .16f + 2.5f);
            Vector3 secondBend = new(floor.x * .82f, crown.y * .85f, floor.z + 1.42f);
            MineralLandmarkArt.NeckSegment(body, shoulder, firstBend, 1.03f);
            MineralLandmarkArt.NeckSegment(body, firstBend, secondBend, .84f);
            MineralLandmarkArt.NeckSegment(body, secondBend, crown, .66f);
            var skull = MineralLandmarkArt.Model(body, "HydraSkull", "Cap cu coroană și colți");
            skull.localPosition = crown;
            skull.localRotation = Quaternion.Euler(0, -floor.x * 2f, 0);
            return Part("Fațetă conductoare", skull, _crystal, _amethyst, new(0,.71f,-.21f),
                new(2.0f,.84f,1.74f)).GetComponent<MeshRenderer>();
        }

        private MeshRenderer BuildClassicHead(Transform body, Vector3 floor, Vector3 crown)
        {
            Vector3 elbow = new(floor.x * .60f, crown.y * .67f, floor.z + 1.85f);
            Strut("Gât", body, new(floor.x*.16f,2.1f,1), elbow, 1.64f, _amethyst);
            Strut("Grumaz", body, elbow, crown, 1.32f, _ice);
            Part("Încheietură", body, _rock, _amethyst, elbow, Vector3.one * 1.49f);
            Part("Craniu", body, _rock, _steel, crown, new(2.35f,1.55f,2.35f));
            Part("Bot", body, _rock, _slate, crown + new Vector3(0,-.20f,-.95f), new(1.75f,.89f,1.8f));
            Part("Mandibulă", body, _rock, _steel, crown + new Vector3(0,-.88f,-.98f), new(1.56f,.40f,1.62f));
            for (int side = -1; side <= 1; side+=2)
            {
                var horn = Part("Corn", body, _crystal, _amethyst, crown + new Vector3(side*.71f, .71f, .32f), new(1.8f,2.45f,1.9f));
                horn.localRotation = Quaternion.Euler(26,0,side * -29);
                Part("Ochi", body, _rock, _live, crown + new Vector3(side*.88f, .36f, -1.16f), new(.68f,.53f,.53f));
                Part("Pupilă", body, _rock, _slate, crown + new Vector3(side*.91f, .40f, -1.46f), new(.21f,.31f,.16f));
                var fang = Part("Colț", body, _crystal, _ice, crown + new Vector3(side*.49f,-.55f,-1.34f), new(.78f,1.0f,.73f));
                fang.localRotation = Quaternion.Euler(166,0,side*9);
            }
            return Part("Fațetă", body, _crystal, _amethyst, crown + new Vector3(0,.33f,-.90f),
                new(1.45f,1.18f,1.45f)).GetComponent<MeshRenderer>();
        }

        private static Vector3 VeinPosition(int index) => Quaternion.Euler(0, index*120, 0) * (Vector3.forward * 3.35f);

        public void Refresh(int installed, int activeHead, bool cleared)
        {
            _hydra.SetActive(!cleared);
            _rubble.SetActive(cleared);
            for (int i = 0; i < _lasers.Length; i++)
            {
                _lasers[i].gameObject.SetActive(i < installed);
                _powerLines[i].SetActive(i < installed && !cleared);
                _foreheads[i].sharedMaterial = i == activeHead ? _live : _amethyst;
                _halos[i].SetActive(i == activeHead);
            }
        }

        public void Animate(Vector3 player, int installed, int activeHead)
        {
            bool still = WorkshopUI.ReducedMotion;
            var economy = EconomyManager.Instance;
            bool running = economy && economy.GoldDrillBuilt && installed > 0;
            float delivery = running ? (float)(economy.CaptureCrystalIndustry().towerSeconds / EconomyManager.TowerPulseSeconds) : 0f;
            if (running && delivery + .01f < _lastPulse) _face = (_face + 1) % 3;
            _lastPulse = delivery;
            for (int i = 0; i < installed; i++)
            {
                if ((_rotors[i].position - player).sqrMagnitude > 10000) continue;
                if (_receivers[i,0])
                {
                    AimExtractor(i, delivery, running, still);
                    continue;
                }
                float phase = Time.time / (float)EconomyManager.TowerPulseSeconds + i / 3f;
                float sweep = still ? 0f : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.80f, 1, Mathf.Repeat(phase,1)));
                _rotors[i].localRotation = Quaternion.Euler(0, (Mathf.Floor(phase) + sweep) * 120f, 0);
            }
            if (activeHead < 0 || (_halos[activeHead].transform.position - player).sqrMagnitude > 10000) return;
            float pulse = still ? 2.34f : 2.34f + .22f * Mathf.Sin(Time.time*5);
            _halos[activeHead].transform.localScale = new(pulse,1,pulse);
            if (!_skulls[0]) return;
            for (int i = 0; i < _skulls.Length; i++)
            {
                float target = i == activeHead ? 1f : 0f;
                _attention[i] = still ? target : Mathf.MoveTowards(_attention[i], target, Time.deltaTime * 2.4f);
                Vector3 toward = _hydra.transform.InverseTransformDirection(player - _skulls[i].position);
                float yaw = Mathf.Clamp(Mathf.Atan2(-toward.x, -toward.z) * Mathf.Rad2Deg, -18f, 18f);
                float breath = still ? 0f : Mathf.Sin(Time.time * 1.21f + i * 2.1f) * 2.2f;
                _skulls[i].localRotation = _restPose[i] * Quaternion.Euler(breath - 12f * _attention[i],
                    yaw * _attention[i], breath * .55f);
            }
        }

        private void AimExtractor(int tower, float progress, bool running, bool still)
        {
            int face = (_face + tower) % 3;
            float settle = still ? 1f : Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.18f,progress));
            _rotors[tower].localRotation = Quaternion.Euler(0f,(face - 1 + settle) * 120f,0f);
            bool engaged = running && progress >= .18f;
            bool hot = engaged && progress >= .76f;
            _beams[tower].enabled = engaged;
            _beams[tower].sharedMaterial = hot ? _live : _ice;
            var beam = _beams[tower].transform;
            var size = beam.localScale;
            float width = hot ? .20f : .07f + .065f * progress;
            beam.localScale = new(width, size.y, width);
            _lenses[tower].sharedMaterial = hot ? _live : engaged ? _ice : _amethyst;
            for (int i = 0; i < 3; i++)
                _receivers[tower,i].sharedMaterial = engaged && i == face ? (hot ? _live : _ice) : _amethyst;
        }

        private Transform Strut(string name, Transform parent, Vector3 start, Vector3 end, float width, Material material)
        {
            Vector3 delta = end - start;
            var part = Part(name, parent, _pylon, material, start, new(width, delta.magnitude/2.35f, width));
            part.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
            return part;
        }
        private static Transform Root(string name, Transform parent, Vector3 world)
        {
            var obj = new GameObject(name).transform;
            obj.SetParent(parent,false);
            obj.position = world;
            return obj;
        }
        private static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent,false);
            part.localPosition = position;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }
        private static void AttachTarget(Transform part, CrystalExpedition act, int index, bool head)
        {
            part.gameObject.layer = ProceduralNodeFactory.ResolveResourceLayer();
            var collider = part.gameObject.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.center = Vector3.up * .85f;
            collider.radius = 1.8f;
            var target = part.gameObject.AddComponent<CrystalCavernTarget>();
            target.Expedition = act;
            target.Index = index;
            target.IsHead = head;
        }
    }
}
