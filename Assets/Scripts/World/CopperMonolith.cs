using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class CopperMonolith
    {
        private readonly GameObject _spire;
        private readonly GameObject _exposedVein;
        private readonly Renderer _core;
        private readonly GameObject[] _windings = new GameObject[3];
        private readonly Material _coldCopper;
        private readonly Material _liveCopper;

        public CopperMonolith(Transform owner, Vector3 position, CopperExpedition expedition)
        {
            var root = new GameObject("Monolitul de Cupru").transform;
            root.SetParent(owner, false);
            root.position = position;
            var basalt = MaterialPalette.Get(new Color(.15f, .22f, .23f), .38f, .3f);
            var patina = MaterialPalette.Get(new Color(.18f, .45f, .39f), .40f, .5f);
            _coldCopper = MaterialPalette.Get(new Color(.76f, .35f, .16f), .60f, .60f);
            _liveCopper = MaterialPalette.Get(new Color(.96f, .59f, .19f), .54f, .48f, new Color(.86f, .37f, .08f));
            _spire = new GameObject("Miez și înfășurări");
            _spire.transform.SetParent(root, false);
            if (ForestArtStyle.Detailed)
            {
                MineralLandmarkArt.Model(root, "CopperFoot", "Fundație de bazalt și ancore");
                MineralLandmarkArt.Model(_spire.transform, "CopperFurnace", "Armătură cu cocleală");
                _core = Part(_spire.transform, "Miez conductor", ProceduralMeshKit.GetCrystalMesh(), _coldCopper,
                    Vector3.up * 6.49f, new Vector3(3.8f, 2.83f, 3.8f)).GetComponent<Renderer>();
                for (int i = 0; i < _windings.Length; i++)
                {
                    var coil = MineralLandmarkArt.Model(_spire.transform, "CopperWinding", "Înfășurare de cupru");
                    coil.localPosition = Vector3.up * (1.50f + i * 1.44f);
                    coil.localScale = Vector3.one * (1.13f - .10f * i);
                    coil.localRotation = Quaternion.Euler(0, i * 24f, 0);
                    _windings[i] = coil.gameObject;
                }
            }
            else
            {
                Part(root, "Soclu de bazalt", ProceduralMeshKit.GetChassisMesh(), basalt, Vector3.zero, new Vector3(3.2f, .85f, 3.2f));
                _core = Part(_spire.transform, "Miez conductor", ProceduralMeshKit.GetCrystalMesh(), _coldCopper,
                    Vector3.up * 3.8f, new Vector3(6f, 8.6f, 6f)).GetComponent<Renderer>();
                for (int i = 0; i < _windings.Length; i++)
                {
                    float height = 1.65f + i * 1.55f;
                    var winding = Part(_spire.transform, "Înfășurare", ProceduralMeshKit.GetPylonHaloMesh(), patina,
                        Vector3.up * height, new Vector3(2.6f - i * .2f, 2.7f, 2.6f - i * .2f));
                    winding.localRotation = Quaternion.Euler(i * 5f, i * 15f, -8f);
                    _windings[i] = winding.gameObject;
                }
            }
            _spire.layer = ProceduralNodeFactory.ResolveResourceLayer();
            var collider = _spire.AddComponent<SphereCollider>();
            collider.center = Vector3.up * 1.1f;
            collider.radius = 2.6f;
            collider.isTrigger = true;
            _spire.AddComponent<CopperMonolithTarget>().Expedition = expedition;

            _exposedVein = new GameObject("Filon de aur");
            _exposedVein.transform.SetParent(root, false);
            if (ForestArtStyle.Detailed)
            {
                MineralLandmarkArt.Model(_exposedVein.transform, "GoldFracture", "Filon de aur descoperit");
                return;
            }
            var gold = MaterialPalette.Get(new Color(.99f, .78f, .23f), .65f, .55f, new Color(.30f, .16f, .02f));
            for (int i = 0; i < 3; i++)
            {
                var splinter = Part(_exposedVein.transform, "Filon", ProceduralMeshKit.GetCrystalMesh(), gold,
                    new Vector3(i - 1f, 1.12f, .35f * (i % 2)), new Vector3(1.7f, 2.1f, 1.7f));
                splinter.localRotation = Quaternion.Euler(0, i * 40f, (1 - i) * 28f);
            }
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

        public void Refresh(bool powered, bool broken, float remaining)
        {
            _spire.SetActive(!broken);
            _exposedVein.SetActive(broken);
            _core.sharedMaterial = powered ? _liveCopper : _coldCopper;
            for (int i = 0; i < _windings.Length; i++)
                _windings[i].SetActive(remaining > (i + 1f) / (_windings.Length + 1f));
        }
    }
}
