using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    // Transport pieces and the seams they break out of use the same pigment atlas.
    // Each cached specimen (including its inserts, end caps and voids) costs one renderer.
    internal sealed partial class OreDepositArt
    {
        private static readonly Mesh[] Specimens = new Mesh[ResourceCatalog.ResourceCount];
        private static readonly Mesh[] Chips = new Mesh[ResourceCatalog.ResourceCount];
        private const int Heartwood = 52, Bark = 56;
        private static readonly Material[,] WrappedSurfaces = new Material[2, ResourceCatalog.CompressionTierScales.Length];
        private static Mesh _fallingStar, _starGimbal;

        private static void ResetCargo()
        {
            foreach (var mesh in Specimens) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in Chips) if (mesh) Object.Destroy(mesh);
            foreach (var mat in WrappedSurfaces) if (mat) Object.Destroy(mat);
            Array.Clear(Specimens, 0, Specimens.Length);
            Array.Clear(Chips, 0, Chips.Length);
            Array.Clear(WrappedSurfaces, 0, WrappedSurfaces.Length);
            if (_fallingStar) Object.Destroy(_fallingStar);
            if (_starGimbal) Object.Destroy(_starGimbal);
        }

        internal static Mesh CargoMesh(ResourceType type)
        {
            type = ResourceCatalog.Get(type).Type;
            if (type == ResourceType.Wood) return ForestMachineArt.TimberMesh;
            int index = (int)type;
            if (Specimens[index]) return Specimens[index];
            var art = new OreDepositArt(2481 + index);
            switch (type)
            {
                case ResourceType.Copper:
                    art.Chip(Vector3.zero, new(.39f,.30f,.65f), -21f, Copper, Patina);
                    break;
                case ResourceType.Gold:
                    art.Chip(Vector3.zero, new(.55f,.29f,.42f), 13f, Gold, Quartz);
                    art.Chip(new(.22f,.01f,-.15f), new(.27f,.20f,.22f), 38f, Quartz, Gold);
                    break;
                case ResourceType.Crystal:
                    art.Prism(new(-.05f,-.37f,0), new(.13f,.99f,.09f), .22f, Slate, Violet, Ice, 5);
                    art.Prism(new(.06f,-.31f,-.04f), new(.37f,.55f,-.22f), .17f, Violet, Ice, Violet, 5);
                    art.Prism(new(-.12f,-.28f,.02f), new(-.31f,.54f,.25f), .14f, Slate, Violet, Ice, 5);
                    art.Chip(new(0,-.32f,0), new(.32f,.14f,.22f), -25f, Slate, Violet);
                    break;
                case ResourceType.Meteorite:
                    art.IronStone(Vector3.zero, new(.46f,.40f,.61f), Ember);
                    break;
                case ResourceType.CoreMatter:
                    art.Diamond(Vector3.zero, .27f, .32f);
                    art.ShellArc(Vector3.zero, .53f, 27f, 149f, Alloy, Plasma);
                    art.ShellArc(Vector3.zero, .53f, 205f, 327f, Alloy, Plasma);
                    break;
            }
            return Specimens[index] = art.Bake("Încărcătură · " + ResourceCatalog.Get(type).ShortNameRO);
        }

        internal static Material CargoMaterial(ResourceType type, int compression = 0)
        {
            bool wood = ResourceCatalog.Get(type).Type == ResourceType.Wood;
            if (!wood && !_surface) MakeSurface();
            var natural = wood ? ForestMachineArt.TimberSurface : _surface;
            if (compression == 0) return natural;
            int family = wood ? 0 : 1;
            if (!WrappedSurfaces[family, compression])
            {
                var finish = new Material(natural) { name = natural.name + " · compresie " + compression };
                var rim = ResourceCatalog.CompressionTierRimColors[compression];
                // Preserve the internal colors and add the tier's spectral tint on all faces.
                if (!wood && finish.HasProperty("_EmissionMap")) finish.SetTexture("_EmissionMap", null);
                MaterialPalette.SetEmission(finish, rim * .55f + new Color(.035f,.035f,.035f));
                WrappedSurfaces[family, compression] = finish;
            }
            return WrappedSurfaces[family, compression];
        }

        // The airborne fragments have roughly 8–42 triangles and keep their broken interior visible.
        internal static (Mesh mesh, Material material) Fracture(ResourceType type)
        {
            if (!_surface) MakeSurface();
            int kind = (int)ResourceCatalog.Get(type).Type;
            if (!Chips[kind])
            {
                var art = new OreDepositArt(212 + kind);
                switch ((ResourceType)kind)
                {
                    case ResourceType.Wood:
                        art.Chip(Vector3.zero, new(.16f,.12f,.64f), -8, Heartwood, Bark);
                        break;
                    case ResourceType.Copper:
                        art.Chip(Vector3.zero, new(.33f,.13f,.46f), 25, Copper, Patina);
                        break;
                    case ResourceType.Gold:
                        art.Chip(Vector3.zero, new(.43f,.23f,.27f), 12, Quartz, Gold);
                        break;
                    case ResourceType.Crystal:
                        art.Prism(new(0,-.52f,0), new(.16f,1.02f,.06f), .18f, Violet, Ice, Violet, 4);
                        break;
                    case ResourceType.Meteorite:
                        art.Chip(Vector3.zero, new(.46f,.28f,.42f), -13, Obsidian, Ember);
                        break;
                    case ResourceType.CoreMatter:
                        art.Diamond(Vector3.zero, .27f, .52f);
                        break;
                }
                Chips[kind] = art.Bake("Așchie · " + ResourceCatalog.Get(type).ShortNameRO);
            }
            return (Chips[kind], _surface);
        }

        private void AddExposedMineral(ResourceType type, int variant)
        {
            var turn = Quaternion.Euler(0, variant * 77f, 0);
            Vector3 lip = turn * new Vector3(.32f, .18f, .49f);
            switch (type)
            {
                case ResourceType.Copper:
                    Chip(lip, new(.23f,.25f,.40f), 21f + variant * 77f, Copper, Patina);
                    Chip(lip + turn * new Vector3(.24f,-.03f,-.13f), new(.19f,.17f,.25f), -8f, Patina, Copper);
                    break;
                case ResourceType.Gold:
                    Chip(lip, new(.27f,.24f,.37f), variant * 51f, Gold, Quartz);
                    Chip(lip + turn * new Vector3(-.26f,-.06f,.12f), new(.20f,.17f,.24f), -35f, Quartz, Gold);
                    break;
                case ResourceType.Crystal:
                    // A broken geode rim reveals a deep violet interior around the lower needles.
                    ShellArc(new(0,.35f,0), .69f, 3f + variant * 19f, 126f + variant * 19f, Slate, Violet);
                    break;
                case ResourceType.Meteorite:
                    IronStone(lip + Vector3.up * .03f, new(.54f,.41f,.59f), Ember);
                    break;
                case ResourceType.CoreMatter:
                    ShellArc(new(0,.57f,0), .63f, 183f, 318f, Alloy, Plasma);
                    break;
            }
        }

        // A broad glancing plane runs down an asymmetric, freshly cleaved field sample.
        private void Chip(Vector3 center, Vector3 radii, float yaw, int baseTone, int inclusion)
        {
            Vector2[] outline = { new(-.34f,.97f), new(.57f,.72f), new(1f,.04f),
                new(.49f,-.89f), new(-.27f,-1f), new(-.91f,-.32f), new(-.79f,.43f) };
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            Vector3 At(Vector2 o, float r, float y) => center + turn * Vector3.Scale(radii, new Vector3(o.x*r, y, o.y*r));
            Vector3 crown = At(new(.12f,-.18f), 1f, 1f);
            Vector3 sole = At(Vector2.zero, 0f, -1f);
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % outline.Length];
                Vector3 floorA = At(a, .66f, -.72f), floorB = At(b, .66f, -.72f);
                Vector3 edgeA = At(a, 1f, -.18f + a.x*.15f), edgeB = At(b, 1f, -.18f + b.x*.15f);
                Vector3 roofA = At(a, .73f, .58f + .22f*a.y), roofB = At(b, .73f, .58f + .22f*b.y);
                Face(floorB, floorA, sole, baseTone);
                Quad(floorA, floorB, edgeB, edgeA, i % 4 == 2 ? inclusion : baseTone);
                Quad(edgeA, edgeB, roofB, roofA, i == 1 || i == 5 ? inclusion + 2 : baseTone + 1 + i % 2);
                Face(roofA, roofB, crown, i == 5 ? inclusion + 3 : baseTone + 2 + i % 2);
            }
        }

        // Concave regmaglypts carved into a sealed iron hull; the hot seams follow actual relief.
        private void IronStone(Vector3 center, Vector3 radii, int seam)
        {
            const int around = 18, rings = 10;
            Vector3[] hollows = { new(.76f,.55f,.35f), new(-.50f,.46f,.73f),
                new(-.26f,.96f,-.04f), new(.22f,.61f,-.76f), new(-.86f,-.16f,-.50f) };
            float Dent(Vector3 normal)
            {
                float nearest = -1;
                foreach (var h in hollows) nearest = Mathf.Max(nearest, Vector3.Dot(h.normalized, normal));
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.83f, .99f, nearest));
            }
            Vector3 Direction(int band, int lon)
            {
                if (band == 0) return Vector3.down;
                if (band == rings) return Vector3.up;
                float latitude = Mathf.PI * ((float)band/rings - .5f);
                float angle = 2f*Mathf.PI*(lon + .27f*(band%2))/around;
                return new Vector3(Mathf.Sin(angle)*Mathf.Cos(latitude), Mathf.Sin(latitude), Mathf.Cos(angle)*Mathf.Cos(latitude));
            }
            Vector3 Point(Vector3 n)
            {
                float rock = 1f - .35f*Dent(n) + .075f*Mathf.Sin(3.2f*n.x + 2*n.y - 5*n.z);
                return center + Vector3.Scale(n * rock, radii);
            }
            void Facet(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = (a+b+c).normalized;
                float pit = Dent(n);
                float crack = Mathf.Abs(n.x + .26f + .43f*n.z + .16f*Mathf.Sin(8*n.y));
                int shade = pit > .79f ? Obsidian : crack < .093f ? seam + 1 :
                    pit < .32f ? Obsidian + 2 : Obsidian + 1;
                Face(Point(a),Point(b),Point(c),shade);
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < around; j++)
            {
                Vector3 a=Direction(i,j), b=Direction(i,j+1), c=Direction(i+1,j+1), d=Direction(i+1,j);
                if (i > 0) Facet(a,b,c);
                if (i+1 < rings) Facet(a,c,d);
            }
        }

        private void ShellArc(Vector3 center, float radius, float from, float to, int plate, int light)
        {
            const int pieces = 8;
            Quaternion tilt = Quaternion.Euler(-33f, -20f, 11f);
            Vector3 Point(int i, float r, float y)
            {
                float angle = Mathf.Lerp(from, to, i/(float)pieces) * Mathf.Deg2Rad;
                return center + tilt * (radius * new Vector3(Mathf.Sin(angle)*r, y, Mathf.Cos(angle)*r));
            }
            for (int i = 0; i < pieces; i++)
            {
                int j = i+1;
                int swatch = plate == Alloy ? (i == 2 || i == 6 ? Copper + 2 : Quartz + 2) : plate + 2;
                Vector3 a=Point(i,1,.10f), b=Point(j,1,.10f), c=Point(j,.76f,.10f), d=Point(i,.76f,.10f);
                Vector3 aa=Point(i,1,-.10f), bb=Point(j,1,-.10f), cc=Point(j,.76f,-.10f), dd=Point(i,.76f,-.10f);
                Quad(a,b,c,d,swatch); Quad(dd,cc,bb,aa,plate);
                Quad(aa,bb,b,a,swatch); Quad(d,c,cc,dd,light+2);
                if (i==0) Quad(aa,a,d,dd,light+2);
                if (j==pieces) Quad(bb,cc,c,b,light+2);
            }
        }

        internal static Transform AttachSupplyMeteor(Transform parent, int layer)
        {
            if (!_surface) MakeSurface();
            if (!_fallingStar)
            {
                var sphere = new OreDepositArt(120);
                sphere.IronStone(new(0,.75f,0), new(.99f,.85f,.93f), Gold);
                sphere.Chip(new(.23f,1.34f,-.06f), new(.38f,.37f,.46f), 21f, Gold, Ember);
                for (int i = 0; i < 3; i++)
                {
                    var q = Quaternion.Euler(0,120*i+14,0);
                    sphere.Prism(q * new Vector3(0,.21f,.58f), q * new Vector3(.12f,.58f,.52f),
                        .20f, Obsidian, Gold, Ember, 5);
                }
                _fallingStar = sphere.Bake("Meteorit de aprovizionare · cruste și aur nativ");
                var gimbal = new OreDepositArt(303);
                for (int i=0;i<3;i++) gimbal.ShellArc(Vector3.zero,1.09f,120*i+5,120*i+90,Gold,Ember);
                _starGimbal = gimbal.Bake("Coroană orbitală · 3 sectoare");
            }
            Render(parent, _fallingStar, layer);
            return Render(parent, _starGimbal, layer);
        }
    }
}
