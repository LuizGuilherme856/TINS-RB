using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TINS.Campaign
{
    // The tower and scenery in Velaria are stationary. Bake at sprite resolution once,
    // independently of the expanding playable radius and the flash's live shadow casters.
    public sealed class VelariaLighting : IDisposable
    {
        private const int PixelsPerUnit = 16;
        private const float ShadowLengthScale = 1.25f;
        private const float ShadowStrengthScale = 1.20f;
        private static readonly int StrengthId = Shader.PropertyToID("_VelariaShadowStrength");
        private static readonly int BoundsId = Shader.PropertyToID("_VelariaBounds");
        private static readonly int ShadowsId = Shader.PropertyToID("_VelariaShadows");
        private static readonly int SurfaceId = Shader.PropertyToID("_VelariaSurface");
        private static readonly int ProfileId = Shader.PropertyToID("_VelariaProfile");
        private static readonly int RectId = Shader.PropertyToID("_VelariaRect");
        private readonly Texture2D shadows, car, bin;
        private readonly Dictionary<Vector3Int, Texture2D> facades = new();
        private readonly Vector4 mapBounds;
        private readonly Receiver[] receivers;
        private readonly VelariaActorShadows actorShadows;

        // Each channel holds one caster height class. A receiver ignores its own
        // class and everything shorter, even where multiple silhouettes overlap.
        private readonly struct Profile
        {
            public readonly int tier;
            public readonly float length, strength, contact;
            public Profile(int tier, float length, float strength)
            {
                this.tier = tier;
                // Contact follows the footprint, independent of the projected length.
                contact = length >= 1f ? .31f : .19f;
                this.length = length * ShadowLengthScale;
                this.strength = Mathf.Clamp01(strength * ShadowStrengthScale);
            }
        }

        private static Profile Classify(string name)
        {
            if (name.StartsWith("Fachada_", StringComparison.Ordinal)) return new Profile(4, 4f, .55f);
            if (name.StartsWith("Arvore_", StringComparison.Ordinal)) return new Profile(3, 2.5f, .40f);
            if (name.StartsWith("Carro_", StringComparison.Ordinal)) return new Profile(2, 1.8f, .35f);
            if (name.StartsWith("Semaforo_", StringComparison.Ordinal)) return new Profile(2, 1.5f, .30f);
            if (name.StartsWith("Cacamba_", StringComparison.Ordinal)) return new Profile(1, 1f, .30f);
            if (name.StartsWith("Placa_", StringComparison.Ordinal)) return new Profile(1, .8f, .25f);
            return new Profile(1, .4f, .20f);
        }

        private struct Receiver
        {
            public SpriteRenderer sprite;
            public Vector4 profile, rect;
            public Texture2D surface;
        }

        public VelariaLighting(Transform scenery, Vector2 center, float radius, Material material)
        {
            int extent = Mathf.CeilToInt(radius + 1f);
            int size = extent * 2 * PixelsPerUnit;
            var origin = center - Vector2.one * extent;
            mapBounds = new Vector4(origin.x, origin.y, 1f / (2 * extent), 1f / (2 * extent));
            shadows = CreateMap(size, size, "Velária - sombras por altura");
            car = CreateSurface(true);
            bin = CreateSurface(false);
            var pixels = shadows.GetPixelData<Color32>(0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = default;
            var sprites = scenery.GetComponentsInChildren<SpriteRenderer>(true);
            receivers = new Receiver[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                var sr = sprites[i];
                if (!sr.sprite) continue;
                string name = sr.sprite.name;
                Profile p = Classify(name);
                bool isCar = name.StartsWith("Carro_", StringComparison.Ordinal);
                bool isBin = name.StartsWith("Cacamba_", StringComparison.Ordinal);
                bool mirror = isCar ? name.EndsWith("D", StringComparison.Ordinal) :
                    name is "Cacamba_4" or "Cacamba_6" or "Cacamba_8" or "Cacamba_10" or "Cacamba_12";
                Bounds bounds = sr.bounds;
                // City sprites have foot pivots. The authored order only sorts the map within Default.
                if (Application.isPlaying)
                {
                    sr.sortingLayerName = "Player";
                    sr.sortingOrder = SpriteLayerByYValue.OrderAt(sr.transform.position.y);
                }
                Texture2D surface = isCar ? car : isBin ? bin : null;
                float height = isCar ? 2.35f : isBin ? 1.36f : 0f;
                if (p.tier == 4) surface = FacadeSurface(sr.sprite, out height);
                receivers[i] = new Receiver
                {
                    sprite = sr,
                    surface = surface,
                    rect = new Vector4(bounds.min.x, bounds.min.y, 1f / bounds.size.x, 1f / bounds.size.y),
                    profile = new Vector4(p.tier, surface ? (mirror ? -1 : 1) : 0,
                        sr.transform.position.y, height)
                };

                // The map ends beyond the largest playable penumbra.
                if (!bounds.Intersects(new Bounds(center, Vector3.one * (2 * (extent + p.length + .5f))))) continue;
                var caster = sr.GetComponentInChildren<ShadowCaster2D>();
                if (!caster || !caster.isActiveAndEnabled || !caster.castsShadows) continue;
                var path = caster.shapePath;
                if (path == null || path.Length < 3) continue;
                var vertices = new Vector2[path.Length];
                for (int j = 0; j < path.Length; j++)
                    vertices[j] = caster.transform.TransformPoint(path[j]);
                if (isBin)
                {
                    // The painted bin has a sloping base. Its rectangular flash
                    // occluder is deliberately left untouched.
                    Vector2 foot = sr.transform.position;
                    float sign = mirror ? -1f : 1f;
                    vertices = new[]
                    {
                        foot + new Vector2(-1.26f * sign, .40f), foot + new Vector2(0, 1.04f),
                        foot + new Vector2(1.26f * sign, .72f), foot + new Vector2(0, .04f)
                    };
                }
                Project(pixels, size, origin, center, vertices, p);
            }
            shadows.Apply(false, true);
            actorShadows = new VelariaActorShadows(scenery.gameObject.scene, material, mapBounds, size);
        }

        private static Texture2D CreateMap(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                name = name, hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };

        // Sweep a convex ground footprint away from the tower. Clip the reverse
        // ray against its edge planes to find distance from the *back* edge.
        private static void Project(Unity.Collections.NativeArray<Color32> pixels, int size,
            Vector2 origin, Vector2 center, Vector2[] polygon, Profile p)
        {
            Vector2 mid = Vector2.zero;
            foreach (Vector2 v in polygon) mid += v;
            mid /= polygon.Length;
            Vector2 direction = (mid - center).normalized;
            Vector2 min = mid, max = mid;
            var planes = new Vector4[polygon.Length];
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
                Vector2 normal = Vector2.Perpendicular(b - a).normalized;
                if (Vector2.Dot(normal, mid - a) > 0) normal = -normal;
                planes[i] = new Vector4(normal.x, normal.y, Vector2.Dot(normal, a), Vector2.Dot(normal, direction));
                min = Vector2.Min(min, Vector2.Min(a, a + direction * p.length));
                max = Vector2.Max(max, Vector2.Max(a, a + direction * p.length));
            }

            float contact = p.contact;
            int left = Mathf.Max(0, Mathf.FloorToInt((min.x - origin.x - contact) * PixelsPerUnit));
            int right = Mathf.Min(size - 1, Mathf.FloorToInt((max.x - origin.x + contact) * PixelsPerUnit));
            int bottom = Mathf.Max(0, Mathf.FloorToInt((min.y - origin.y - contact) * PixelsPerUnit));
            int top = Mathf.Min(size - 1, Mathf.FloorToInt((max.y - origin.y + contact) * PixelsPerUnit));
            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                float wx = origin.x + (x + .5f) / PixelsPerUnit;
                float wy = origin.y + (y + .5f) / PixelsPerUnit;
                float near = 0, far = p.length, outside = float.NegativeInfinity;
                foreach (Vector4 plane in planes)
                {
                    float d = wx * plane.x + wy * plane.y - plane.z;
                    outside = Mathf.Max(outside, d);
                    if (plane.w > .0001f) near = Mathf.Max(near, d / plane.w);
                    else if (plane.w < -.0001f) far = Mathf.Min(far, d / plane.w);
                    else if (d > 0) far = -1;
                }

                int index = y * size + x;
                Color32 pixel = pixels[index];
                // Max instead of multiply keeps adjacent bins from stacking shadows.
                if (outside < contact)
                    pixel.r = (byte)Mathf.Max(pixel.r, outside < .06f ? 140 : outside < contact * .64f ? 90 : 46);
                if (near <= far && outside > 0)
                {
                    float t = near / p.length;
                    // Solid core, then two pixel-art steps in the final quarter.
                    float fade = t < .75f ? 1f : t < .875f ? .65f : .3f;
                    int channel = p.tier - 1;
                    pixel[channel] = (byte)Mathf.Max(pixel[channel], Mathf.RoundToInt(255 * p.strength * fade));
                }
                pixels[index] = pixel;
            }
        }

        // Facade pixels are measured from the front wall's baseline. The source
        // atlas includes transparent padding, painted shadows and rooftop antennas.
        private Texture2D FacadeSurface(Sprite sprite, out float height)
        {
            bool wide = sprite.rect.width >= 170;
            bool apartments = sprite.name is "Fachada_5" or "Fachada_6" or "Fachada_7" or "Fachada_8";
            int wall = wide ? 188 : apartments ? 139 : 113;
            height = wall / sprite.pixelsPerUnit;
            int w = Mathf.RoundToInt(sprite.rect.width), h = Mathf.RoundToInt(sprite.rect.height);
            int foot = Mathf.RoundToInt(sprite.pivot.y);
            // Identical silhouettes with different paint share the same relief.
            var layout = new Vector3Int(w, h, wall + foot);
            if (facades.TryGetValue(layout, out var cached)) return cached;
            int left = wide ? 2 : w == 144 ? 3 : 4;
            int right = wide ? 156 : w == 144 ? 126 : 124;
            var map = CreateMap(w, h, "Velária - " + sprite.name + " N+H");
            var data = map.GetPixelData<Color32>(0);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int aboveBase = y - foot;
                int row = wall - aboveBase;
                int edge = Mathf.Min(x - left, right - x);
                float side = x - left < right - x ? -1f : 1f;
                Vector3 normal = Vector3.down;
                float relief = 0;
                if (row < 0)
                {
                    // Horizontal roof above the sphere. Only the vertical coping
                    // at the street edge can catch a thin strip of direct light.
                    normal = Vector3.forward;
                    if (edge == 1 && row >= (wide ? -55 : -43))
                        normal = new Vector3(.97f * side, 0, .24f);
                }
                else if (edge is 1 or 2)
                {
                    normal = new Vector3(side, 0, 0);
                }
                else if (wide && edge is >= 3 and <= 15)
                {
                    // Chamfered pillars beside the recessed front wall.
                    normal = new Vector3(.91f * side, -.42f, 0);
                    relief = 1f;
                }
                else if (wide)
                {
                    int opening = x < 79 ? x - 36 : x - 96;
                    int sill = row < 85 ? row - 34 : row - 127;
                    if (row is 9 or 10 or 98 or 99)
                        normal = new Vector3(0, -.5f, -.866f);
                    else if (row is 85 or 86 or 176 or 177)
                        normal = Vector3.forward;
                    else if (opening is >= 0 and < 27 && sill is >= 0 and < 41)
                    {
                        WindowSurface(opening, sill, 27, 41, out normal, out relief);
                    }
                }
                else if (apartments && row >= 17 && row < 77)
                {
                    int frame = x - left - 16;
                    int pane = (row - 17) % 35;
                    if (frame >= 0 && frame < 3 * 36 && frame % 36 < 20 && pane < 25)
                        WindowSurface(frame % 36, pane, 20, 25, out normal, out relief);
                }
                else if (!apartments && row >= 81 && row < 109 && x >= 14 && x < 49)
                {
                    WindowSurface(x - 14, row - 81, 35, 28, out normal, out relief);
                }
                else if (row == (apartments ? 96 : 70))
                    normal = new Vector3(0, -.5f, -.866f);

                Vector3 encoded = normal * .5f + Vector3.one * .5f;
                float elevation = Mathf.Clamp01((aboveBase + relief) / wall);
                data[y * w + x] = new Color(encoded.x, encoded.y, encoded.z, elevation);
            }
            map.Apply(false, true);
            facades.Add(layout, map);
            return map;
        }

        private static void WindowSurface(int x, int y, int w, int h, out Vector3 normal, out float relief)
        {
            // The two jambs face inward. The pane sits behind the wall.
            relief = -1.5f;
            if (x == 0 || x == w - 1) normal = new Vector3(x == 0 ? .93f : -.93f, -.36f, 0);
            else if (y == 0) normal = new Vector3(0, -.6f, -.8f);
            else if (y == h - 1) normal = Vector3.forward;
            else normal = Vector3.down;
        }

        // Linear normal RGB + relative surface height A. The four car colours
        // and bin variants share their face layout, mirrored for right-facing art.
        private static Texture2D CreateSurface(bool vehicle)
        {
            int w = vehicle ? 98 : 50, h = vehicle ? 76 : 48;
            var map = CreateMap(w, h, vehicle ? "Velária - carro N+H" : "Velária - caçamba N+H");
            var data = map.GetPixelData<Color32>(0);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector3 n;
                float height;
                if (vehicle)
                {
                    // Art coordinates start at the top left of Carro_1E.
                    float seam = y < 23 ? 53f : 53f - (y - 23) * .57f;
                    float glass = 14f + .40f * (x - 26);
                    float hood = 28f + .43f * (x - 21);
                    float bumper = 44f + .41f * x;
                    if (y < Mathf.Min(glass, 51f - x * .54f))
                    {
                        n = new Vector3((x - 49) * .009f, .05f, 1f);
                        height = 1f;
                    }
                    else if (x > seam || (x > 30 && y > 63 - (x - 30) * .78f))
                    {
                        n = new Vector3(.62f, -.78f, .17f);
                        height = Mathf.Clamp01((82 - y - .47f * x) / 36f);
                    }
                    else if (y < hood && x > 18)
                    {
                        n = new Vector3(-.68f, -.52f, .55f);
                        height = .8f;
                    }
                    else if (y < bumper)
                    {
                        n = new Vector3(-.32f, -.28f, .91f);
                        height = .58f;
                    }
                    else
                    {
                        n = new Vector3(-.77f, -.62f, .12f);
                        height = Mathf.Clamp01((55 + x * .46f - y) / 22f);
                    }
                }
                else
                {
                    float edge = x < 22 ? 17f + (x - 22) * .24f : 17f - (x - 22) * .48f;
                    bool lid = y < edge;
                    n = lid ? new Vector3(0, -.09f, 1f) :
                        x < 22 ? new Vector3(-.74f, -.66f, .12f) : new Vector3(.58f, -.81f, .12f);
                    height = lid ? 1f : Mathf.Clamp01(1f - (y - edge) / 22f);
                }
                n = n.normalized * .5f + Vector3.one * .5f;
                data[(h - 1 - y) * w + x] = new Color(n.x, n.y, n.z, height);
            }
            map.Apply(false, true);
            return map;
        }

        public void Apply(MaterialPropertyBlock block, SpriteRenderer floor, Transform player,
            Vector2 center, float radius, float penumbra, float shadowStrength = 1f)
        {
            Vector2 focus = player ? (Vector2)player.position : center;
            block.SetFloat(StrengthId, shadowStrength);
            if (shadowStrength > 0f) actorShadows.Render(block, player, center, radius, penumbra);
            block.SetVector(BoundsId, mapBounds);
            block.SetTexture(ShadowsId, shadows);
            block.SetVector(ProfileId, Vector4.zero);
            block.SetVector("_FloorMapParams", new Vector4(focus.x, focus.y, 1, 0));
            floor.SetPropertyBlock(block);
            block.SetVector("_FloorMapParams", new Vector4(focus.x, focus.y, 1, 1));
            foreach (var receiver in receivers)
            {
                if (!receiver.sprite) continue;
                block.SetVector(ProfileId, receiver.profile);
                block.SetVector(RectId, receiver.rect);
                if (receiver.surface) block.SetTexture(SurfaceId, receiver.surface);
                receiver.sprite.SetPropertyBlock(block);
            }
            block.SetVector(BoundsId, Vector4.zero);
        }

        public void Dispose()
        {
            actorShadows.Dispose();
            Release(shadows);
            Release(car);
            Release(bin);
            foreach (var surface in facades.Values) Release(surface);
            facades.Clear();
        }

        private static void Release(Texture2D texture)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
