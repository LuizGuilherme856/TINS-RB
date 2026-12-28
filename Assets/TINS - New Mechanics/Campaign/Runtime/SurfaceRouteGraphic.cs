using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Continuous antialiased curves with short, evenly spaced dashes for unopened routes.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SurfaceRouteGraphic : MaskableGraphic
    {
        private readonly List<(Vector2 start, Vector2 end, bool open)> routes = new();

        internal void Add(Vector2 start, Vector2 end, bool open)
        {
            routes.Add((start, end, open));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float pixel = canvas ? 1f / Mathf.Max(.01f, canvas.rootCanvas.scaleFactor *
                canvas.rootCanvas.transform.InverseTransformVector(rectTransform.TransformVector(Vector3.right)).magnitude) : 1f;
            foreach (var route in routes)
            {
                Vector2 direction = route.end - route.start;
                Vector2 middle = (route.start + route.end) * .5f + Vector2.Perpendicular(direction).normalized * 12f;
                Vector2 Point(float t) => Vector2.Lerp(Vector2.Lerp(route.start, middle, t), Vector2.Lerp(middle, route.end, t), t);
                int segments = Mathf.Max(8, Mathf.CeilToInt(direction.magnitude / 4f));
                var points = new Vector2[segments + 1];
                for (int i = 0; i <= segments; i++) points[i] = Point(i / (float)segments);
                if (route.open)
                {
                    Stroke(mesh, points, 0, segments, 4.2f, new Color32(9, 10, 24, 215), pixel);
                    Stroke(mesh, points, 0, segments, 1.8f, new Color32(250, 230, 197, 255), pixel);
                }
                else
                {
                    for (int i = 0; i < segments; i += 3)
                    {
                        int end = Mathf.Min(i + 2, segments);
                        Stroke(mesh, points, i, end, 3.5f, new Color32(9, 10, 24, 180), pixel);
                        Stroke(mesh, points, i, end, 1.5f, new Color32(179, 174, 200, 210), pixel);
                    }
                }
            }
        }

        private static void Stroke(VertexHelper mesh, Vector2[] points, int start, int end, float width, Color tint, float pixel)
        {
            Color transparent = new Color(tint.r, tint.g, tint.b, 0);
            float outer = (width + pixel) * .5f, inner = Mathf.Max(0, (width - pixel) * .5f);
            for (int i = start; i <= end; i++)
            {
                Vector2 direction = points[Mathf.Min(i + 1, end)] - points[Mathf.Max(i - 1, start)];
                Vector2 normal = Vector2.Perpendicular(direction.normalized);
                Vector2 p = points[i];
                int index = mesh.currentVertCount;
                mesh.AddVert(p - normal * outer, transparent, Vector2.zero);
                mesh.AddVert(p - normal * inner, tint, Vector2.zero);
                mesh.AddVert(p + normal * inner, tint, Vector2.zero);
                mesh.AddVert(p + normal * outer, transparent, Vector2.zero);
                if (i == start) continue;
                for (int j = 0; j < 3; j++)
                {
                    int a = index - 4 + j, b = index + j;
                    mesh.AddTriangle(a, a + 1, b + 1);
                    mesh.AddTriangle(a, b + 1, b);
                }
            }
        }
    }
}
