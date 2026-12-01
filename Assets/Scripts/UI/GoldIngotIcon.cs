using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    // The bevel and the little die stamp match the finished bar on the casting bench.
    public sealed class GoldIngotIcon : MaskableGraphic
    {
        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float scale = Mathf.Min(rect.width, rect.height) / 42f;
            Vector2 a = new(-17, 0), b = new(7, 9), c = new(18, 5), d = new(-6, -5);
            Vector2 footA = new(-19, -6), footD = new(-6, -12), footC = new(20, -1);
            Color gold = new Color32(239, 177, 69, 255), honey = new Color32(190, 119, 41, 255);
            Color shadow = new Color32(140, 80, 31, 255), light = new Color32(255, 224, 141, 255);
            void Facet(Vector2 p, Vector2 q, Vector2 r, Vector2 s, Color high, Color low)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(rect.center + scale * p, high * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * q, high * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * r, low * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * s, low * color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
            Facet(a, d, footD, footA, gold, honey);
            Facet(d, c, footC, footD, honey, shadow);
            Facet(a, b, c, d, light, gold);
            Facet(a, b, new(7, 8.4f), new(-15.7f, -.1f), light, light);
            Facet(new(-2, 1.4f), new(.6f, 4), new(4.5f, 3.15f), new(2, .5f), honey, shadow);
            Facet(new(0, 1.8f), new(1, 2.8f), new(2.6f, 2.5f), new(1.6f, 1.45f), gold, gold);
        }
    }
}
