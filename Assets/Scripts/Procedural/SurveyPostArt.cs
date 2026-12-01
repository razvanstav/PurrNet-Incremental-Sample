using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    internal sealed partial class OreDepositArt
    {
        private static readonly Mesh[] SurveyBodies = new Mesh[7];
        private static readonly Mesh[] SurveyLamps = new Mesh[7];

        private static void ResetSurveyPosts()
        {
            foreach (var mesh in SurveyBodies) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in SurveyLamps) if (mesh) Object.Destroy(mesh);
            Array.Clear(SurveyBodies, 0, SurveyBodies.Length);
            Array.Clear(SurveyLamps, 0, SurveyLamps.Length);
        }

        internal static void AttachSurveyPost(Transform parent, ResourceType type, Material signal, bool oldGrowth = false)
        {
            if (!_surface) MakeSurface();
            int kind = oldGrowth ? 6 : (int)type;
            if (!SurveyBodies[kind])
            {
                var frame = new OreDepositArt(6700 + kind);
                var lens = new OreDepositArt(8300 + kind);
                if (type == ResourceType.Wood) frame.BuildTrailPost(lens, oldGrowth);
                else frame.BuildFrontierInstrument(lens, type);
                SurveyBodies[kind] = frame.Bake("Bornă · " + ResourceCatalog.Get(type).ShortNameRO);
                SurveyLamps[kind] = lens.Bake("Geamuri semnal · " + kind);
            }
            // Both pieces share one heading; the large lens faces the approach from the inner ring.
            Vector3 outward = parent.localPosition;
            outward.y = 0;
            var rotation = Quaternion.LookRotation(outward.normalized);
            var body = Render(parent, SurveyBodies[kind], parent.gameObject.layer);
            var lights = Render(parent, SurveyLamps[kind], parent.gameObject.layer);
            body.localRotation = rotation;
            lights.localRotation = rotation;
            body.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var renderer = lights.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = signal;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildTrailPost(OreDepositArt lens, bool oldGrowth)
        {
            // A banded, fork-topped timber stake with an enamel trail arrow and a brass lantern.
            float top = oldGrowth ? 1.83f : 1.59f;
            MarkerStock(new(0,.02f,0), new(.05f,top,0), .25f,.28f, Bark, 7);
            MarkerBox(new(0,.21f,0), .54f,.24f,.53f, Alloy);
            MarkerBox(new(.02f,.72f,0), .47f,.09f,.47f, Copper);
            MarkerBox(new(0,top-.24f,-.19f), 1.09f,.32f,.15f, Heartwood);
            MarkerStock(new(-.39f,top-.24f,-.28f), new(.25f,top-.24f,-.28f), .045f,.055f, Patina, 4);
            MarkerStock(new(.16f,top-.13f,-.28f), new(.32f,top-.24f,-.28f), .043f,.054f, Patina, 4);
            MarkerStock(new(.32f,top-.24f,-.28f), new(.16f,top-.35f,-.28f), .043f,.054f, Patina, 4);
            MarkerBox(new(.08f,top+.02f,0), .49f,.11f,.48f, Gold);
            lens.MarkerStock(new(.08f,top+.075f,0), new(.08f,top+.35f,0), .16f,.16f, Quartz, 8);
            MarkerBox(new(.08f,top+.38f,0), .43f,.09f,.43f, Alloy);
            if (oldGrowth)
                MarkerStock(new(-.34f,.51f,.11f), new(-.07f,1.37f,.09f), .11f,.11f, Heartwood, 5);
        }

        private void BuildFrontierInstrument(OreDepositArt lens, ResourceType type)
        {
            // The broad-footed field tripod and raised, hooded lens read head-on and from above.
            int paint = type switch
            {
                ResourceType.Copper => Patina, ResourceType.Gold => Gold, ResourceType.Crystal => Violet,
                ResourceType.Meteorite => Copper, _ => Plasma
            };
            for (int i = 0; i < 3; i++)
            {
                var angle = Quaternion.Euler(0, 60f + i*120f, 0);
                Vector3 foot = angle * new Vector3(0,.14f,.77f);
                MarkerStock(foot, new(0,1.58f,0), .13f,.13f, Alloy, 5);
                MarkerBox(foot, .40f,.17f,.40f, Limestone);
                MarkerStock(Vector3.Lerp(foot, Vector3.up*1.58f,.39f),
                    Vector3.Lerp(foot, Vector3.up*1.58f,.56f), .15f,.15f, paint, 5);
            }
            MarkerStock(new(0,1.41f,0), new(0,1.71f,0), .38f,.38f, Alloy, 10);
            MarkerStock(new(0,1.65f,0), new(0,2.34f,0), .14f,.14f, Quartz, 8);
            MarkerBox(new(0,1.91f,0), 1.12f,.15f,.37f, paint);
            for (int side = -1; side <= 1; side += 2)
            {
                MarkerBox(new(side*.47f,2.23f,0), .15f,.7f,.28f, Quartz);
                MarkerStock(new(side*.45f,2.45f,0), new(side*.63f,2.45f,0), .15f,.15f, Gold, 8);
            }
            MarkerStock(new(0,2.56f,-.25f), new(0,2.35f,.37f), .44f,.44f, Alloy, 10);
            MarkerStock(new(0,2.58f,-.31f), new(0,2.52f,-.15f), .39f,.39f, paint, 10);
            lens.MarkerStock(new(0,2.59f,-.35f), new(0,2.54f,-.21f), .29f,.29f, Quartz, 10);
            // A second rear-facing lens keeps the open / locked state visible from the outer approach.
            lens.MarkerStock(new(0,2.36f,.34f), new(0,2.34f,.41f), .21f,.21f, Quartz, 10);
            // Each station carries a physical ore sample in the shallow tray beside its tripod.
            MarkerBox(new(.56f,1.30f,.02f), .70f,.12f,.48f, Alloy);
            var tray = new Vector3(.57f,1.49f,.02f);
            switch (type)
            {
                case ResourceType.Copper: Chip(tray, new(.26f,.18f,.22f), 17, Copper, Patina); break;
                case ResourceType.Gold: Chip(tray, new(.25f,.21f,.18f), -26, Quartz, Gold); break;
                case ResourceType.Crystal: Prism(tray, new(-.07f,.46f,.11f), .16f, Violet, Ice, Violet, 5); break;
                case ResourceType.Meteorite: Chip(tray, new(.28f,.22f,.24f), 36f, Obsidian, Ember); break;
                case ResourceType.CoreMatter: Diamond(tray + Vector3.up*.07f, .20f,.28f); break;
            }
        }

        private void MarkerBox(Vector3 center, float width, float height, float depth, int swatch)
        {
            Vector3 halfHeight = Vector3.up * (height * .5f);
            MarkerStock(center-halfHeight, center+halfHeight, width*.707107f, depth*.707107f, swatch, 4);
        }

        private void MarkerStock(Vector3 start, Vector3 end, float radiusX, float radiusZ, int swatch, int sides)
        {
            var turn = Quaternion.FromToRotation(Vector3.up, (end-start).normalized);
            Vector3 Offset(int index)
            {
                float a = (index+.5f) * 2f*Mathf.PI/sides;
                return turn * new Vector3(Mathf.Sin(a)*radiusX, 0, Mathf.Cos(a)*radiusZ);
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Offset(i), b = Offset(i+1);
                Quad(start+a, start+b, end+b, end+a, swatch + i%3);
                Face(start+b, start+a, start, swatch);
                Face(end+a, end+b, end, swatch+2);
            }
        }
    }
}
