using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    public sealed class TitaniumPlateIcon : MaskableGraphic
    {
        protected override void Awake() { base.Awake(); raycastTarget = false; }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            float scale = Mathf.Min(rect.width, rect.height) / 42f;
            Color silver = new Color32(210,223,227,255), blue = new Color32(132,157,175,255);
            Color steel = new Color32(81,103,123,255), edge = new Color32(182,201,211,255);
            Color brass = new Color32(239,185,105,255);
            void Plane(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color high, Color low)
            {
                int n = mesh.currentVertCount;
                mesh.AddVert(rect.center + scale * a, high * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * b, high * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * c, low * color, Vector2.zero);
                mesh.AddVert(rect.center + scale * d, low * color, Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n,n+2,n+3);
            }
            Vector2 a = new(-18,1), b = new(3,12), c = new(18,3), d = new(-3,-8);
            var lip = Vector2.down * 3.4f;
            Plane(a,d,d+lip,a+lip,edge,steel);
            Plane(d,c,c+lip,d+lip,blue,steel);
            Plane(a,b,c,d,silver,blue);
            Plane(new(-14,3),new(-11,4.6f),new(4,-4.4f),new(1,-6),steel,steel);
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector2(.5f+2.9f*i,4.3f+1.5f*i);
                Plane(p,p+new Vector2(1.7f,.9f),p+new Vector2(3.4f,-2.5f),p+new Vector2(1.7f,-3.4f),brass,brass);
            }
        }
    }
}
