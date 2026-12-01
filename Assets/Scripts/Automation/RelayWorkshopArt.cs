using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    // The deployable relay carries the entire workshop, including its stock rack, when relocated.
    internal sealed partial class RelayWorkshopArt
    {
        private readonly Dictionary<Material, List<CombineInstance>> _parts = new();
        private readonly Mesh _box = ProceduralMeshKit.BuildTaperedPrism(4, .707107f, .707107f, 1);
        private readonly Mesh _round = ProceduralMeshKit.BuildTaperedPrism(12, 1f, 1f, 1);
        private readonly Mesh _ring = ProceduralMeshKit.BuildHollowHopper(12, 1f, 1f, 1f, .20f);
        private readonly Material _iron = MaterialPalette.Get(new Color(.15f,.19f,.22f), .38f, .28f);
        private readonly Material _deck = MaterialPalette.Get(new Color(.29f,.33f,.34f), .38f, .22f);
        private readonly Material _steel = MaterialPalette.Get(new Color(.55f,.61f,.61f), .54f, .39f);
        private readonly Material _cream = MaterialPalette.Get(new Color(.85f,.82f,.66f), .34f, .1f);
        private readonly Material _accent;
        private static readonly Dictionary<(string, ResourceType), (Mesh Mesh, Material[] Materials)> Cache = new();
        private static Mesh _ingotBlank;
        private static int DeckColumns(ResourceType type) => type == ResourceType.Crystal ? 6 : 8;

        internal static Rect Footprint(Vector3 position, ResourceType type)
        {
            // The quarry's bucket wheel extends beyond the rear edge of its deck.
            return Rect.MinMaxRect(position.x - 3.40f, position.z - 2.12f,
                position.x + DeckColumns(type) - 3.30f, position.z + (type == ResourceType.Copper ? 3.85f : 2.13f));
        }

        private RelayWorkshopArt(ResourceType type)
        {
            Color enamel = type switch
            {
                ResourceType.Copper => new Color(.92f,.48f,.19f),
                ResourceType.Gold => new Color(.94f,.65f,.17f),
                ResourceType.Wood => new Color(.98f,.58f,.10f),
                _ => new Color(.45f,.73f,.78f)
            };
            _accent = MaterialPalette.Get(enamel, .44f, .25f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            foreach (var kit in Cache.Values) if (kit.Mesh) Object.Destroy(kit.Mesh);
            Cache.Clear();
            if (_ingotBlank) Object.Destroy(_ingotBlank);
            _ingotBlank = null;
        }

        internal static void Build(Transform relay, ResourceType type)
        {
            Cast(relay, "Atelier de extracție", type, Vector3.zero, art =>
            {
                art.ServiceDeck(type);
                switch (type)
                {
                    case ResourceType.Copper: art.WindingBench(); break;
                    case ResourceType.Gold: art.AssayBench(); break;
                    case ResourceType.Crystal: art.OpticalBench(); break;
                }
            });
        }

        private static Transform Cast(Transform relay, string name, ResourceType type, Vector3 position,
            System.Action<RelayWorkshopArt> draw)
        {
            var key = (name, type);
            if (!Cache.TryGetValue(key, out var kit) || !kit.Mesh)
            {
                var art = new RelayWorkshopArt(type);
                draw(art);
                kit = art.Bake();
                kit.Mesh.name = name;
                Cache[key] = kit;
            }
            var station = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            station.transform.SetParent(relay, false);
            station.transform.localPosition = position;
            station.GetComponent<MeshFilter>().sharedMesh = kit.Mesh;
            station.GetComponent<MeshRenderer>().sharedMaterials = kit.Materials;
            return station.transform;
        }

        private (Mesh, Material[]) Bake()
        {
            var groups = new List<CombineInstance>();
            var materials = new List<Material>();
            foreach (var pair in _parts)
            {
                var group = new Mesh();
                group.CombineMeshes(pair.Value.ToArray(), true);
                groups.Add(new CombineInstance { mesh = group, transform = Matrix4x4.identity });
                materials.Add(pair.Key);
            }
            var finished = new Mesh { name = "Atelier de extracție" };
            finished.CombineMeshes(groups.ToArray(), false, false);
            finished.UploadMeshData(true);
            foreach (var part in groups) Object.Destroy(part.mesh);
            Object.Destroy(_box); Object.Destroy(_round); Object.Destroy(_ring);
            return (finished, materials.ToArray());
        }

        private void Add(Material mat, Mesh shape, Matrix4x4 matrix)
        {
            if (!_parts.TryGetValue(mat, out var group)) _parts.Add(mat, group = new List<CombineInstance>());
            group.Add(new CombineInstance { mesh = shape, transform = matrix });
        }

        private void Box(Material mat, Vector3 center, Vector3 size, float yaw = 0)
        {
            var local = Matrix4x4.TRS(Vector3.down * .5f, Quaternion.Euler(0, 45, 0), Vector3.one);
            Add(mat, _box, Matrix4x4.TRS(center, Quaternion.Euler(0, yaw, 0), size) * local);
        }

        private void Cylinder(Material mat, Vector3 start, Vector3 end, float radius, bool hollow = false)
        {
            Vector3 axis = end - start;
            Add(mat, hollow ? _ring : _round, Matrix4x4.TRS(start, Quaternion.FromToRotation(Vector3.up, axis),
                new Vector3(radius, axis.magnitude, radius)));
        }

        private void ServiceDeck(ResourceType type)
        {
            // An open lane runs along the near edge. The working rig and relay keep their original origins.
            int columns = DeckColumns(type);
            for (int col = 0; col < columns; col++)
            {
                float x = col - 2.85f;
                for (int row = 0; row < 4; row++)
                    Box(_deck, new(x, .065f, row - 1.53f), new(.975f,.10f,.98f));
                Box(_iron, new(x, .03f, -.03f), new(1f, .045f, 4.12f));
                Box(_accent, new(x, .123f, -1.96f), new(.91f, .012f, .07f));
            }
            foreach (float x in new[] { -3.30f, columns - 3.40f })
                Box(_iron, new(x, .12f, -.03f), new(.09f,.08f,4.07f));
            for (int i = 0; i < 4; i++)
                Box(_cream, new(-2.95f + i*.27f, .123f, -1.72f), new(.11f,.014f,.28f), -28);
            Box(_iron, new(-2.03f, .25f, .14f), new(2.36f,.25f,2.38f));
            Box(_deck, new(-2.03f, .416f, .14f), new(2.22f,.13f,2.22f));
        }

        private void WindingBench()
        {
            var copper = MaterialPalette.Get(new Color(.96f,.55f,.28f), .52f,.45f);
            var patina = MaterialPalette.Get(new Color(.25f,.54f,.49f), .40f,.25f);
            foreach (float x in new[] { -2.72f, -1.33f })
            {
                Box(patina, new(x,.70f,-.21f), new(.22f,.45f,.80f));
                Cylinder(_iron, new(x-.10f,.99f,-.21f), new(x+.10f,.99f,-.21f), .39f);
            }
            Cylinder(_steel, new(-2.87f,1.04f,-.21f), new(-1.16f,1.04f,-.21f), .13f);
            // The pay-off spindle feeds an insulated entry in the relay cabinet.
            Cylinder(copper, new(-1.53f,.78f,-.53f), new(-.61f,.54f,-.57f), .06f);
            Cylinder(patina, new(-.71f,.55f,-.57f), new(-.54f,.52f,-.57f), .14f);
            Box(_iron, new(-2.06f,.55f,.98f), new(1.82f,.21f,.54f));
            Box(_accent, new(-2.05f,.69f,1.18f), new(1.89f,.30f,.09f));
            for (int i = 0; i < 5; i++)
                Cylinder(i % 2 == 0 ? patina : copper, new(-2.76f + i*.32f,.63f,.94f),
                    new(-2.72f + i*.32f,.84f,.94f), .17f);
        }

        internal static void CompactWindingBench(Transform parent) =>
            Cast(parent, "Banc de bobinaj", ResourceType.Copper, Vector3.zero, art =>
            {
                art.Box(art._iron, new(-2.03f, .22f, .14f), new(1.95f, .44f, 1.65f));
                art.WindingBench();
            });

        internal static void CompactAssayBench(Transform parent) =>
            Cast(parent, "Banc de turnare", ResourceType.Gold, Vector3.zero, art =>
            {
                art.Box(art._iron, new(-2.10f, .22f, .10f), new(2.45f, .44f, 1.75f));
                art.AssayBench();
            });

        internal static Transform GoldIngot(Transform parent, Vector3 position) =>
            Cast(parent, "Lingou ștanțat", ResourceType.Gold, position, art =>
            {
                var gold = MaterialPalette.Get(new Color32(246, 190, 74, 255), .56f, .59f);
                var stamp = MaterialPalette.Get(new Color32(156, 100, 39, 255), .33f, .35f);
                if (!_ingotBlank) _ingotBlank = ProceduralMeshKit.BuildTaperedPrism(4, .7071f, .57f, 1f);
                art.Add(gold, _ingotBlank, Matrix4x4.Scale(new Vector3(.64f, .16f, .34f)) * Matrix4x4.Rotate(Quaternion.Euler(0, 45f, 0)));
                art.Box(stamp, Vector3.up * .161f, new(.093f, .006f, .075f), 45);
            });

        private void AssayBench()
        {
            var heat = MaterialPalette.Get(new Color(.97f,.46f,.15f), .3f,.14f, new Color(.40f,.14f,.02f));
            Vector3 furnace = new(-2.34f,.45f,.45f);
            Cylinder(_iron, furnace, furnace+Vector3.up*.62f, .71f);
            Cylinder(_accent, furnace+Vector3.up*.56f, furnace+Vector3.up*.92f, .65f, true);
            Cylinder(_iron, furnace+Vector3.up*.74f, furnace+Vector3.up*.99f, .54f, true);
            Cylinder(heat, furnace+Vector3.up*.60f, furnace+Vector3.up*.69f, .45f);
            Cylinder(_steel, new(-2.93f,.52f,.95f), new(-2.93f,1.60f,.95f), .15f);
            Cylinder(_iron, new(-2.93f,1.49f,.95f), new(-2.93f,1.63f,.95f), .20f, true);
            // Casting bed and two open ingot dies: the cutouts remain visible from above.
            Box(_iron, new(-1.92f,.60f,-.61f), new(1.93f,.23f,.65f));
            for (int i = 0; i < 2; i++)
            {
                float x = -2.37f + i*.92f;
                foreach (float z in new[] { -.86f, -.36f })
                    Box(_steel, new(x,.79f,z), new(.83f,.19f,.09f));
                foreach (float side in new[] { -.37f, .37f })
                    Box(_steel, new(x+side,.79f,-.61f), new(.09f,.19f,.48f));
            }
        }

        private void OpticalBench()
        {
            var dielectric = MaterialPalette.Get(new Color(.79f,.84f,.84f), .54f,.1f);
            var glass = MaterialPalette.Get(new Color(.39f,.81f,.94f), .64f,.18f, new Color(.12f,.29f,.39f));
            Box(_iron, new(-2.03f,.59f,.04f), new(1.92f,.26f,1.75f));
            for (int i = 0; i < 2; i++)
            {
                float x = -2.52f + i*.99f;
                Cylinder(_steel, new(x,.69f,.44f), new(x,1.42f,.44f), .18f);
                for (int j = 0; j < 4; j++)
                {
                    float y = .73f+j*.14f;
                    Cylinder(dielectric, new(x,y,.44f), new(x,y+.08f,.44f), .30f);
                }
                Cylinder(_accent, new(x,1.31f,.44f), new(x,1.49f,.44f), .18f);
            }
            Cylinder(_accent, new(-2.54f,1.39f,.44f), new(-1.51f,1.39f,.44f), .075f);
            Vector3 lens = new(-2.03f,.87f,-.36f), normal = new Vector3(0,1,-.38f).normalized;
            Cylinder(_steel, lens, lens+normal*.19f,.53f,true);
            Cylinder(glass, lens+normal*.05f, lens+normal*.12f,.46f);
            Cylinder(_iron,new(-1.48f,.67f,.60f),new(-.60f,.33f,.76f),.10f);
            Cylinder(_iron,new(-.60f,.33f,.76f),new(.99f,.26f,.57f),.10f);
        }
    }
}
