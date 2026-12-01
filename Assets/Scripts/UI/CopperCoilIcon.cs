using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    // A small end view of the pay-off spindle on the quarry's winding bench.
    public sealed class CopperCoilIcon : MaskableGraphic
    {
        private static readonly Color32 Outline = new(70, 42, 34, 255);
        private static readonly Color32 Brass = new(217, 168, 102, 255);
        private static readonly Color32 Copper = new(231, 130, 73, 255);
        private static readonly Color32 Glint = new(255, 222, 169, 255);
        private static readonly Color32 Iron = new(75, 89, 84, 255);

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float scale = Mathf.Min(rect.width, rect.height) / 40f;
            if (scale <= 0f) return;
            var tint = color;

            void Vertex(Vector2 p, Color shade)
            {
                // Tilt the axle as one object. Keep the hub circular in its own plane.
                Vector2 tilted = new(.9763f * p.x + .2164f * p.y, -.2164f * p.x + .9763f * p.y + 1.7f);
                mesh.AddVert(rect.center + scale * tilted, shade * tint, Vector2.zero);
            }

            // A strip on the visible half of the cylindrical barrel, with a bright shoulder.
            void Sleeve(float start, float end, float depth, float radius, Color metal, Color shadow)
            {
                const int segments = 16;
                int first = mesh.currentVertCount;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = Mathf.Lerp(-.5f * Mathf.PI, .5f * Mathf.PI, i / (float)segments);
                    Vector2 arc = new(depth * Mathf.Cos(angle), radius * Mathf.Sin(angle));
                    float light = Mathf.Clamp01(.49f + .46f * Mathf.Sin(angle) + .27f * Mathf.Cos(angle));
                    var shade = Color.Lerp(shadow, metal, light);
                    shade = Color.Lerp(shade, Glint, .54f * Mathf.Exp(-21f * (angle - .48f) * (angle - .48f)));
                    Vertex(arc + Vector2.right * start, shade);
                    Vertex(arc + Vector2.right * end, Color.Lerp(shade, shadow, .25f));
                    if (i == 0) continue;
                    int row = first + i * 2;
                    mesh.AddTriangle(row - 2, row, row + 1);
                    mesh.AddTriangle(row - 2, row + 1, row - 1);
                }
            }

            void Disc(float x, float depth, float radius, Color top, Color bottom)
            {
                const int segments = 24;
                int center = mesh.currentVertCount;
                Vertex(new Vector2(x, 0), Color.Lerp(bottom, top, .58f));
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * (2f * Mathf.PI / segments);
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    Vertex(new Vector2(x + depth * cos, radius * sin), Color.Lerp(bottom, top, .5f + .4f * sin - .1f * cos));
                    if (i > 0) mesh.AddTriangle(center, center + i + 1, center + i);
                }
            }

            // A loose end curves out from behind the lower winding.
            void Wire(float width, Color shade)
            {
                Vector2 a = new(2f, -6.5f), b = new(.7f, -16.8f);
                Vector2 c = new(11f, -17.5f), d = new(15f, -10.2f);
                int first = mesh.currentVertCount;
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f, u = 1f - t;
                    Vector2 point = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
                    Vector2 tangent = u * u * (b - a) + 2f * u * t * (c - b) + t * t * (d - c);
                    Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized * (width * .5f);
                    Vertex(point - normal, shade);
                    Vertex(point + normal, shade);
                    if (i == 0) continue;
                    int row = first + i * 2;
                    mesh.AddTriangle(row - 2, row - 1, row);
                    mesh.AddTriangle(row - 1, row + 1, row);
                }
            }

            Wire(2.45f, Outline);
            Wire(1.35f, Copper);
            Disc(-11.4f, 4.7f, 11.5f, Brass, Outline);
            Sleeve(-11.4f, -9.9f, 4.7f, 11.5f, Brass, Outline);
            Disc(-9.9f, 4.7f, 11.5f, Glint, Iron);

            Sleeve(-10f, 9.5f, 3.8f, 8.6f, Copper, Outline);
            for (int turn = 0; turn < 6; turn++)
            {
                float x = -9.7f + turn * 3.2f;
                Sleeve(x, x + 2.45f, 4.05f, 9.1f, Copper, Outline);
            }

            Sleeve(8.7f, 10.5f, 4.8f, 11.5f, Brass, Outline);
            Disc(10.5f, 4.8f, 11.5f, Glint, Outline);
            Disc(10.85f, 3.75f, 9.7f, Brass, Iron);
            Disc(10.9f, 1.8f, 4.3f, Outline, Iron);
            Disc(10.8f, .9f, 2.7f, Iron, Outline);
        }
    }
}
