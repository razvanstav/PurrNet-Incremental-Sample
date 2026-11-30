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

        public void Refresh(int installed, bool broken, float remaining)
        {
            for (int i = 0; i < _windings.Length; i++)
            {
                bool online = i < installed;
                _windings[i].SetActive(online);
                _connections[i].SetActive(online);
                _shields[i].SetActive(!online);
            }
            _core.SetActive(!broken);
            _crystalVein.SetActive(broken);
            _crown.localPosition = Vector3.up * (5.5f + 2.5f * remaining);
        }
    }
}
