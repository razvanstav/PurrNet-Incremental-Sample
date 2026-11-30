using System.Collections.Generic;
using UnityEngine;

namespace ProgressiveSample
{
    internal sealed class ForestSawmillArt : MonoBehaviour
    {
        private readonly List<Mesh> _meshes = new();

        internal void Build()
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var square = ProceduralMeshKit.BuildTaperedPrism(4, .707107f, .707107f, 1);
            var cylinder = ProceduralMeshKit.BuildTaperedPrism(12, 1, 1, 1);
            var flat = Matrix4x4.TRS(Vector3.down * .5f, Quaternion.Euler(0, 45, 0), Vector3.one);
            var centre = Matrix4x4.Translate(Vector3.down * .5f);
            var wood = MaterialPalette.Get(new Color(.54f, .35f, .19f), .20f);
            var oak = MaterialPalette.Get(new Color(.67f, .46f, .26f), .24f);
            var iron = MaterialPalette.Get(new Color(.17f, .22f, .24f), .39f, .22f);
            var enamel = MaterialPalette.Get(new Color(.94f, .59f, .13f), .32f, .20f);
            var steel = MaterialPalette.Get(new Color(.64f, .70f, .69f), .43f, .35f);
            var teal = MaterialPalette.Get(new Color(.20f, .74f, .72f), .36f, .11f);

            // Separate planks, end grain and dark iron shoes remain visible around the machinery.
            Box(iron, new(0, .058f, 0), new(5.18f, .10f, 3.13f));
            for (int plank = 0; plank < 13; plank++)
                Box(plank % 3 == 0 ? oak : wood, new((plank - 6) * .396f, .118f, 0),
                    new(.383f, .116f, 3.12f - .04f * (plank % 3)));
            foreach (float x in new[] { -2.40f, 2.40f })
                Box(iron, new(x, .155f, 0), new(.15f, .08f, 3.18f));

            // A long bed with cross rollers puts the moving log on a continuous, visible feed line.
            foreach (float z in new[] { -.38f, .48f })
            {
                foreach (float x in new[] { -1.90f, .03f, 1.90f })
                {
                    Box(iron, new(x, .43f, z), new(.18f, .51f, .19f));
                    Box(steel, new(x, .23f, z), new(.36f, .10f, .35f));
                }
                Box(iron, new(0, .71f, z), new(4.78f, .21f, .13f));
                Box(enamel, new(0, .782f, z), new(4.78f, .065f, .145f));
            }
            for (int roller = -3; roller <= 3; roller++)
            {
                float x = roller * .65f;
                Rod(steel, new(x, .792f, -.34f), new(x, .792f, .44f), .108f);
            }

            // Rear belt drive and ochre motor sit beside the blade, leaving its upper teeth exposed.
            Box(iron, new(-1.48f, .31f, 1.02f), new(1.40f, .25f, .88f));
            Rod(iron, new(-1.48f, .83f, .62f), new(-1.48f, .83f, 1.34f), .46f);
            Rod(enamel, new(-1.48f, .83f, .72f), new(-1.48f, .83f, 1.34f), .495f);
            for (int rib = 0; rib < 3; rib++)
            {
                float z = .82f + rib * .16f;
                Rod(iron, new(-1.48f, .83f, z), new(-1.48f, .83f, z + .055f), .505f);
            }
            Rod(iron, new(-.34f, 1.36f, .04f), new(-.34f, 1.36f, 1.16f), .15f);
            Box(iron, new(-.34f, .72f, .99f), new(.49f, 1.07f, .32f));
            Rod(enamel, new(-.34f, 1.36f, .65f), new(-.34f, 1.36f, .84f), .34f);
            Rod(iron, new(-1.48f, .83f, .56f), new(-1.48f, .83f, .70f), .26f);
            Beam(iron, new(-1.55f, 1.08f, .65f), new(-.45f, 1.67f, .65f), .080f);
            Beam(iron, new(-1.39f, .59f, .65f), new(-.20f, 1.05f, .65f), .080f);
            Rod(steel, new(-.34f, 1.36f, -.025f), new(-.34f, 1.36f, .11f), .26f);
            Rod(enamel, new(-.34f, 1.36f, -.065f), new(-.34f, 1.36f, -.025f), .125f);

            // The console faces the approach. The open rack surrounds only the real stock.
            Box(iron, new(-1.74f, .52f, -1.10f), new(.47f, .71f, .42f));
            Box(enamel, new(-1.74f, .91f, -1.10f), new(.65f, .20f, .52f));
            Box(iron, new(-1.74f, 1.025f, -1.10f), new(.53f, .045f, .40f));
            Box(teal, new(-1.84f, 1.054f, -1.10f), new(.236f, .016f, .24f));
            foreach (float x in new[] { .60f, 1.78f })
            {
                Box(iron, new(x, .238f, -.99f), new(.15f, .105f, 1.10f));
                foreach (float z in new[] { -1.53f, -.46f })
                    Box(steel, new(x, .425f, z), new(.14f, .40f, .09f));
            }

            // All static pieces sharing a finish use one renderer; blade, feed and inventory move separately.
            foreach (var group in groups)
            {
                var mesh = new Mesh { name = "Piese de gater" };
                mesh.CombineMeshes(group.Value.ToArray());
                _meshes.Add(mesh);
                ForestMachineArt.Part("Piese de gater", transform, mesh, group.Key,
                    Vector3.zero, Vector3.one, Quaternion.identity);
            }
            Destroy(square);
            Destroy(cylinder);

            void Box(Material material, Vector3 position, Vector3 size)
            {
                Add(material, square, Matrix4x4.TRS(position, Quaternion.identity, size) * flat);
            }

            void Beam(Material material, Vector3 start, Vector3 end, float width)
            {
                Vector3 delta = end - start;
                var turn = Quaternion.FromToRotation(Vector3.up, delta);
                Add(material, square, Matrix4x4.TRS((start + end) * .5f, turn,
                    new Vector3(width, delta.magnitude, width)) * flat);
            }

            void Rod(Material material, Vector3 start, Vector3 end, float radius)
            {
                Vector3 delta = end - start;
                var turn = Quaternion.FromToRotation(Vector3.up, delta);
                Add(material, cylinder, Matrix4x4.TRS((start + end) * .5f, turn,
                    new Vector3(radius, delta.magnitude, radius)) * centre);
            }

            void Add(Material material, Mesh source, Matrix4x4 matrix)
            {
                if (!groups.TryGetValue(material, out var parts))
                    groups.Add(material, parts = new List<CombineInstance>());
                parts.Add(new CombineInstance { mesh = source, transform = matrix });
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in _meshes)
                if (mesh != null) Destroy(mesh);
        }
    }
}
