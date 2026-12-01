using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public sealed class PhotonicCapacitorIcon : MaskableGraphic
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
            Color plum = new Color32(109, 72, 152, 255), ice = new Color32(223, 215, 255, 255);
            Color violet = new Color32(178, 136, 239, 255), brass = new Color32(215, 162, 85, 255);
            Color rim = new Color32(255, 217, 153, 255), iron = new Color32(96, 93, 102, 255);
            void Plane(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color high, Color low)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(rect.center + scale * a, high * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * b, high * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * c, low * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * d, low * color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
            void Contact(float y)
            {
                Plane(new(-13,y), new(0,y+3), new(13,y), new(0,y-3), rim, brass);
                Plane(new(-13,y), new(0,y-3), new(0,y-6), new(-13,y-3), brass, iron);
                Plane(new(0,y-3), new(13,y), new(13,y-3), new(0,y-6), rim, brass);
            }
            Contact(-9);
            Plane(new(-10,9), new(-8,9), new(-8,-9), new(-10,-10), rim, iron);
            Plane(new(8,9), new(10,9), new(10,-10), new(8,-9), rim, iron);
            Plane(new(0,11), new(4,1), new(0,-10), new(-7,0), ice, violet);
            Plane(new(0,11), new(8,0), new(0,-10), new(4,1), violet, plum);
            Contact(12);
            Plane(new(-2,17), new(2,18), new(2,13), new(-2,12), rim, brass);
        }
    }
}
