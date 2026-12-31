using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // All coordinates here are texels, with Y down and the Sun at the grid origin.
    internal static class CampaignPlanetGrid
    {
        internal static readonly Vector2Int Sun = new(519, 215);
        internal static readonly Vector2Int[] Orbits = ReadMask("ell");
        private static readonly Vector2Int[] Dots = ReadMask("dots");
        private static readonly Dictionary<int, Vector2Int[]> Rings = new();

        // Frame side and registration points measured on the authored masks, independent of catalog order.
        internal static (int side, Vector2 center) Reference(string id) => id switch
        {
            "velaria"  => (88, new Vector2(118.3f, 216.3f)),
            "nivora"   => (68, new Vector2(287.7f, 228.9f)),
            "asterim"  => (60, new Vector2(437.5f, 323.4f)),
            "varkora"  => (96, new Vector2(667.1f, 356.3f)),
            "dorsalia" => (76, new Vector2(856.1f, 200.9f)),
            "marevia"  => (112, new Vector2(604.1f, 88.9f)),
            _ => default
        };

        private static Vector2Int[] ReadMask(string name)
        {
            var texture = Resources.Load<Texture2D>("PlanetMap/PixelGrid/" + name);
            var pixels = texture.GetPixelData<Color32>(0);
            var cells = new List<Vector2Int>();
            for (int y = 0; y < texture.height; y++)
            {
                int row = (texture.height - 1 - y) * texture.width;
                for (int x = 0; x < texture.width; x++)
                    if (pixels[row + x].a != 0) cells.Add(new Vector2Int(x, y) - Sun);
            }
            return cells.ToArray();
        }

        // Reflect one octant around the intersection of four cells, never around a pixel center.
        internal static Vector2Int[] Ring(int diameter)
        {
            if (Rings.TryGetValue(diameter, out var cells)) return cells;
            int[] steps = diameter switch
            {
                68  => new[] {6,4,3,2,2,2,1,1,1,1,1},
                76  => new[] {6,4,3,3,2,2,2,1,1,1,1,1},
                84  => new[] {6,5,3,3,2,2,2,1,1,1,1,1,1},
                92  => new[] {7,5,3,2,2,2,2,2,2,1,1,1,1,1},
                96  => new[] {7,5,3,3,2,2,2,2,2,1,1,1,1,1,1},
                104 => new[] {7,5,4,3,2,2,2,2,2,1,1,1,1,1,1,1},
                112 => new[] {7,6,3,3,3,2,2,2,2,2,1,1,1,1,1,1,1},
                120 => new[] {8,5,4,3,3,2,2,2,2,2,2,1,1,1,1,1,1,1},
                128 => new[] {8,6,4,3,3,2,2,2,2,2,2,1,1,1,1,1,1,1,1,1},
                _ => null
            };
            var result = new List<Vector2Int>(diameter * 3);
            int radius = diameter / 2;
            if (steps != null)
            {
                int x = 0;
                for (int j = 0; j < steps.Length; j++)
                    for (int i = 0; i < steps[j]; i++) Octant(x++, radius - 1 - j);
            }
            else
            {
                // Intermediate discrete arrival radii have no authored step table.
                for (int x = 0; x < radius; x++)
                {
                    float u = x + .5f;
                    int y = Mathf.FloorToInt(Mathf.Sqrt(radius * radius - u * u));
                    if (x > y) break;
                    Octant(x, y);
                }
            }
            return Rings[diameter] = result.ToArray();

            void Octant(int x, int y)
            {
                Reflect(x, y);
                if (x != y) Reflect(y, x);
            }
            void Reflect(int x, int y)
            {
                result.Add(new Vector2Int(x, y));
                result.Add(new Vector2Int(-1 - x, y));
                result.Add(new Vector2Int(x, -1 - y));
                result.Add(new Vector2Int(-1 - x, -1 - y));
            }
        }

        internal sealed class Route
        {
            internal readonly CampaignPlanetMarker From, To;
            internal readonly List<Vector2Int> Points = new();
            internal readonly List<Vector2Int> Line = new();
            private Vector2 start, end;
            private int startRadius, endRadius;

            internal Route(CampaignPlanetMarker from, CampaignPlanetMarker to)
            {
                From = from;
                To = to;
            }

            internal void Update(Vector2 a, Vector2 b, int ra, int rb)
            {
                if (startRadius == ra && endRadius == rb && (a - start).sqrMagnitude < .000001f &&
                    (b - end).sqrMagnitude < .000001f) return;
                start = a;
                end = b;
                startRadius = ra;
                endRadius = rb;
                Points.Clear();
                Line.Clear();
                float length = Vector2.Distance(a, b);
                float first = ra + 4, last = length - rb - 4;
                if (last < first) return;
                Vector2 u = (b - a) / length;
                Rasterize(Vector2Int.FloorToInt(a + u * first), Vector2Int.FloorToInt(a + u * last));
                if (UseTemplate(u)) return;

                float pitch = 4f / Mathf.Max(Mathf.Abs(u.x), Mathf.Abs(u.y));
                int count = Mathf.FloorToInt((last - first) / pitch);
                float offset = (first + last - count * pitch) * .5f;
                for (int i = 0; i <= count; i++)
                    Points.Add(Vector2Int.FloorToInt(a + u * (offset + i * pitch)));
            }

            private bool UseTemplate(Vector2 u)
            {
                var a = Reference(From.PlanetId);
                var b = Reference(To.PlanetId);
                if (a.side == 0 || b.side == 0 || startRadius != a.side / 2 + (From.PlanetId == "velaria" ? 8 : 4)
                    || endRadius != b.side / 2 + (To.PlanetId == "velaria" ? 8 : 4)) return false;

                Vector2 shiftA = start + Sun - a.center, shiftB = end + Sun - b.center;
                // The preview's fractional projection differs by up to four cells at the chart edges.
                if (shiftA.sqrMagnitude > 25 || shiftB.sqrMagnitude > 25) return false;
                Vector2Int shift = Vector2Int.RoundToInt((shiftA + shiftB) * .5f);
                Vector2 axis = b.center - a.center;
                bool horizontal = Mathf.Abs(u.x) >= Mathf.Abs(u.y);
                foreach (var dot in Dots)
                {
                    Vector2 delta = dot + Sun + Vector2.one * .5f - a.center;
                    float t = Mathf.Clamp01(Vector2.Dot(delta, axis) / axis.sqrMagnitude);
                    if ((delta - axis * t).sqrMagnitude > 4) continue;
                    var p = dot + shift;
                    // Keep the exact four-cell cadence. Correct only transverse drift from the real centers.
                    if (horizontal)
                    {
                        float y = start.y + (p.x + .5f - start.x) * u.y / u.x;
                        if (Mathf.Abs(p.y + .5f - y) >= 1) p.y = Mathf.FloorToInt(y);
                    }
                    else
                    {
                        float x = start.x + (p.y + .5f - start.y) * u.x / u.y;
                        if (Mathf.Abs(p.x + .5f - x) >= 1) p.x = Mathf.FloorToInt(x);
                    }
                    Points.Add(p);
                }
                if (Points.Count == 0) return false;
                Points.Sort((p, q) => Vector2.Dot(p, u).CompareTo(Vector2.Dot(q, u)));
                // A new catalog link can cross an authored segment. Never mistake that for its template.
                if ((Points[0] + Vector2.one * .5f - start).magnitude > startRadius + 10 ||
                    (Points[Points.Count - 1] + Vector2.one * .5f - end).magnitude > endRadius + 10)
                {
                    Points.Clear();
                    return false;
                }
                return true;
            }

            private void Rasterize(Vector2Int p, Vector2Int target)
            {
                int dx = Mathf.Abs(target.x - p.x), dy = -Mathf.Abs(target.y - p.y);
                int sx = p.x < target.x ? 1 : -1, sy = p.y < target.y ? 1 : -1;
                int error = dx + dy;
                while (true)
                {
                    Line.Add(p);
                    if (p == target) break;
                    int twice = 2 * error;
                    if (twice >= dy) { error += dy; p.x += sx; }
                    if (twice <= dx) { error += dx; p.y += sy; }
                }
            }
        }
    }
}
