using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class GoldObelisk
    {
        private readonly GameObject[] _windings = new GameObject[GoldExpedition.ConductorCount];
        private readonly GameObject[] _connections = new GameObject[GoldExpedition.ConductorCount];
        private readonly GameObject[] _shields = new GameObject[GoldExpedition.ConductorCount];
        private readonly GameObject _core;
        private readonly GameObject _crystalVein;
        private readonly Transform _crown;
        private readonly Transform[,] _pulses = new Transform[GoldExpedition.ConductorCount, 3];
        private readonly Vector3[] _cableEnds = new Vector3[GoldExpedition.ConductorCount];
        private Transform _ram;

        public GoldObelisk(Transform owner, GoldExpedition expedition)
        {
            var stone = MaterialPalette.Get(new Color(.19f, .20f, .27f), .45f, .5f);
            var brass = MaterialPalette.Get(new Color(.64f, .39f, .13f), .55f, .65f);
            var live = MaterialPalette.Get(new Color(1f, .78f, .22f), .65f, .55f, new Color(.78f, .43f, .05f));
            var amethyst = MaterialPalette.Get(new Color(.65f, .40f, 1f), .58f, .38f, new Color(.35f, .09f, .63f));
            var pylon = ProceduralMeshKit.GetPylonMesh();
            var ring = ProceduralMeshKit.GetPylonHaloMesh();
            var block = ProceduralMeshKit.GetChassisMesh();

            for (int i = 0; i < _windings.Length; i++)
            {
                var site = Root(owner, $"Soclu conductor {i + 1}", expedition.RelaySitePosition(i));
                if (ForestArtStyle.Detailed)
                    MineralLandmarkArt.Model(site, "ConductorStation", "Postament din calcar cu fișe de bronz");
                else
                    Part(site, "Fundație", block, stone, Vector3.zero, new Vector3(2.2f, .65f, 2.2f));
                for (int side = -1; side <= 1; side += 2)
                    Part(site, "Contact", pylon, brass, new Vector3(side * 1.15f, .35f, 0), new Vector3(.9f, 1.25f, .9f));
                var winding = new GameObject("Bobină montată").transform;
                winding.SetParent(site, false);
                _windings[i] = winding.gameObject;
                for (int turn = 0; turn < 3; turn++)
                {
                    var coil = Part(winding, "Spiră", ring, live, new Vector3((turn - 1) * .55f, 2.35f, 0), Vector3.one * 1.2f);
                    coil.localRotation = Quaternion.Euler(0, 0, 90);
                }
                if (i == 0)
                {
                    // Powering this station brings a second casting press online.
                    Part(winding, "Banc de turnare", block, stone, new Vector3(1.7f, .22f, -1.05f), new Vector3(1.06f, .58f, .66f));
                    Part(winding, "Matriță de lingou", ring, brass, new Vector3(1.7f, .69f, -1.05f), new Vector3(.69f, .92f, .40f));
                    Part(winding, "Lingou turnat", block, live, new Vector3(1.7f, .72f, -1.05f), new Vector3(.44f, .18f, .23f));
                    if (ForestArtStyle.Detailed)
                    {
                        for (int side = -1; side <= 1; side += 2)
                            Part(winding, "Ghidajul presei", pylon, brass, new(1.7f + side * .62f, .50f, -1.05f), new(.21f,.58f,.21f));
                        Part(winding, "Traversa presei", block, stone, new(1.7f, 1.77f, -1.05f), new(.84f, .19f, .48f));
                        _ram = Part(winding, "Poanson de turnare", block, live, new(1.7f, 1.35f, -1.05f), new(.48f, .23f, .31f));
                    }
                }
                AttachTarget(site.gameObject, i, 2.1f, expedition);
                Vector3 end = i + 1 == _windings.Length ? expedition.ObeliskPosition : expedition.RelaySitePosition(i + 1);
                Vector3 offset = end - site.position;
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = "Cablu sub tensiune";
                line.transform.SetParent(site, false);
                line.transform.localPosition = offset * .5f + Vector3.up * .18f;
                line.transform.localRotation = Quaternion.LookRotation(offset);
                line.transform.localScale = new Vector3(.13f, .12f, offset.magnitude);
                var collider = line.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
                line.GetComponent<MeshRenderer>().sharedMaterial = live;
                _connections[i] = line;
                if (ForestArtStyle.Detailed)
                {
                    _cableEnds[i] = offset;
                    var pulseMaterial = MaterialPalette.Get(new(.98f, .88f, .54f), .38f, .48f, new(1.1f, .74f, .22f));
                    for (int j = 0; j < _pulses.GetLength(1); j++)
                    {
                        var pulse = Part(site, "Curent spre obelisc", block, pulseMaterial, offset * ((j + .5f) / 3f),
                            new(.23f, .15f, 1.28f));
                        pulse.localRotation = line.transform.localRotation;
                        _pulses[i, j] = pulse;
                    }
                }
            }

            var root = Root(owner, "Obeliscul Aurifer", expedition.ObeliskPosition);
            _core = new GameObject("Miez conductor");
            _core.transform.SetParent(root, false);
            if (ForestArtStyle.Detailed)
            {
                MineralLandmarkArt.Model(root, "GoldDais", "Cadran din calcar aurit");
                MineralLandmarkArt.Model(_core.transform, "GoldNeedle", "Ac de cuarț cu muchii aurite");
                _crown = MineralLandmarkArt.Model(_core.transform, "GoldSun", "Astrolab solar");
                _crown.localPosition = Vector3.up * 8f;
                for (int i = 0; i < _shields.Length; i++)
                {
                    var shield = MineralLandmarkArt.Model(_core.transform, "GoldShield", "Placare de ecranare");
                    shield.localRotation = Quaternion.Euler(0f, i * 180f, 0f);
                    _shields[i] = shield.gameObject;
                }
            }
            else
            {
                Part(root, "Plintă", block, stone, Vector3.zero, new Vector3(3.2f, 1.1f, 3.2f));
                Part(_core.transform, "Ac de aur", pylon, live, Vector3.up * .65f, new Vector3(2.9f, 2.8f, 2.9f));
                _crown = Part(_core.transform, "Coroană", ProceduralMeshKit.GetCrystalMesh(), live, Vector3.up * 8f,
                    new Vector3(3.7f, 5f, 3.7f));
                for (int i = 0; i < _shields.Length; i++)
                {
                    var shield = Part(_core.transform, "Blindaj", pylon, stone,
                        new Vector3((i * 2 - 1) * 1.2f, .55f, 0), new Vector3(2.1f, 3.25f, 2.1f));
                    shield.localRotation = Quaternion.Euler(0, 0, (i * 2 - 1) * -6f);
                    _shields[i] = shield.gameObject;
                }
            }
            AttachTarget(_core, GoldExpedition.ConductorCount, 2.7f, expedition);
            _crystalVein = new GameObject("Geodă de ametist");
            _crystalVein.transform.SetParent(root, false);
            if (ForestArtStyle.Detailed)
            {
                MineralLandmarkArt.Model(_crystalVein.transform, "AmethystFracture", "Geodă despicată");
                return;
            }
            for (int i = -1; i <= 1; i++)
            {
                var gate = Part(_crystalVein.transform, "Cristal", ProceduralMeshKit.GetCrystalMesh(), amethyst,
                    new Vector3(i * .83f, 1.3f, .32f * i), new Vector3(2.2f, 2.8f, 2.2f));
                gate.localRotation = Quaternion.Euler(0, i * 22, -i * 24);
            }
        }

        private static void AttachTarget(GameObject item, int site, float radius, GoldExpedition expedition)
        {
            item.layer = ProceduralNodeFactory.ResolveResourceLayer();
            var collider = item.AddComponent<SphereCollider>();
            collider.center = Vector3.up;
            collider.radius = radius;
            collider.isTrigger = true;
            var target = item.AddComponent<GoldObeliskTarget>();
            target.Expedition = expedition;
            target.Site = site;
        }

        private static Transform Root(Transform owner, string name, Vector3 position)
        {
            var root = new GameObject(name).transform;
            root.SetParent(owner, false);
            root.position = position;
            return root;
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 offset, Vector3 scale)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            part.localPosition = offset;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        public void Animate(Vector3 observer, int installed, bool broken)
        {
            if (!_ram) return;
            bool still = WorkshopUI.ReducedMotion;
            if ((_ram.position - observer).sqrMagnitude < 6400f)
            {
                var economy = EconomyManager.Instance;
                float phase = !still && economy && economy.GoldOre >= EconomyManager.GoldPerIngot
                    ? (float)(economy.CaptureGoldIndustry().mintSeconds / EconomyManager.IngotSeconds) : 0f;
                float stroke = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.46f, .76f, phase))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.82f, 1f, phase)));
                _ram.localPosition = new(1.7f, 1.35f - .43f * stroke, -1.05f);
            }
            if (broken) return;
            if (installed == _windings.Length && (_crown.position - observer).sqrMagnitude < 10000f)
                _crown.localRotation = Quaternion.Euler(0, still ? 0f : Time.time * 17f, 0);
            for (int i = 0; i < installed; i++)
            {
                var origin = _connections[i].transform.parent.position;
                Vector3 cable = _cableEnds[i];
                Vector3 nearest = origin + Mathf.Clamp01(Vector3.Dot(observer - origin, cable) / cable.sqrMagnitude) * cable;
                if ((nearest - observer).sqrMagnitude > 6400f) continue;
                for (int j = 0; j < _pulses.GetLength(1); j++)
                {
                    float progress = Mathf.Repeat((j + .5f) / 3f + (still ? 0f : Time.time * 5.2f / cable.magnitude), 1f);
                    _pulses[i, j].localPosition = cable * progress + Vector3.up * .32f;
                }
            }
        }

        public void Refresh(int installed, bool broken, float remaining)
        {
            for (int i = 0; i < _windings.Length; i++)
            {
                bool online = i < installed;
                _windings[i].SetActive(online);
                _connections[i].SetActive(online);
                for (int j = 0; j < _pulses.GetLength(1); j++)
                    if (_pulses[i, j]) _pulses[i, j].gameObject.SetActive(online && !broken);
                _shields[i].SetActive(!online);
            }
            _core.SetActive(!broken);
            _crystalVein.SetActive(broken);
            _crown.localPosition = Vector3.up * (5.5f + 2.5f * remaining);
        }
    }
}
