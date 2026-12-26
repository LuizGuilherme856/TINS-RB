using UnityEngine;

namespace TINS.Campaign
{
    // Temporary epilogue art. Only this 96 px frame changes, no generated textures accumulate.
    internal sealed class EarthWindow
    {
        private const int Side = 96;
        private readonly Texture2D texture;
        private readonly Color32[] pixels = new Color32[Side * Side];
        private int last = -1;
        internal Sprite Globe { get; }

        internal EarthWindow()
        {
            texture = new Texture2D(Side, Side, TextureFormat.RGBA32, false)
            { name = "Earth • draft", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Tick(0);
            Globe = Sprite.Create(texture, new Rect(0, 0, Side, Side), Vector2.one * .5f, 16, 0, SpriteMeshType.FullRect);
        }

        private static bool Continent(float lon, float lat, float cx, float cy, float rx, float ry)
        {
            float u = (Mathf.Repeat(lon - cx + 180, 360) - 180) / rx;
            float v = (lat - cy) / ry;
            return u * u + v * v < 1;
        }

        internal void Tick(float time)
        {
            int frame = Mathf.FloorToInt(time * 5);
            if (frame == last) return;
            last = frame;
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    float u = (x - 47.5f) / 46, v = (y - 47.5f) / 46;
                    float r = u * u + v * v;
                    if (r > 1) continue;
                    float z = Mathf.Sqrt(1 - r);
                    float lon = Mathf.Atan2(u, z) * Mathf.Rad2Deg + frame * .72f - 34;
                    float lat = Mathf.Asin(v) * Mathf.Rad2Deg;
                    float edge = 8 * Mathf.Sin(lon * .28f + lat * .17f) * Mathf.Cos(lat * .36f + lon * .19f);
                    float l = lon + edge, b = lat + edge * .54f;
                    bool land = Continent(l, b, -104, 49, 46, 26) || Continent(l, b, -90, 23, 11, 11) ||
                        Continent(l, b, -58, -10, 23, 19) || Continent(l, b, -67, -28, 10, 25) ||
                        Continent(l, b, 12, 13, 25, 22) || Continent(l, b, 24, -5, 15, 28) ||
                        Continent(l, b, 64, 51, 79, 20) || Continent(l, b, 81, 29, 35, 16) ||
                        Continent(l, b, 135, -25, 19, 13);
                    bool cloud = Mathf.Sin(lon * .119f + lat * .18f + frame * .025f) + Mathf.Sin(lat * .62f + .9f * Mathf.Cos(lon * .16f)) > 1.48f;
                    float light = z * .68f + u * .52f + v * .47f;
                    Color32 color = land ? new Color32(81, 179, 115, 255) : new Color32(54, 129, 191, 255);
                    if (Mathf.Abs(b) > 65 || cloud) color = new Color32(211, 237, 237, 255);
                    if (light < .5f) color = Color32.Lerp(color, new Color32(27, 34, 96, 255), light < .14f ? .83f : .38f);
                    if (r > .9f && light > 0) color = new Color32(112, 224, 235, 255);
                    pixels[y * Side + x] = color;
                }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        internal void Release()
        {
            Object.Destroy(Globe);
            Object.Destroy(texture);
        }
    }
}
