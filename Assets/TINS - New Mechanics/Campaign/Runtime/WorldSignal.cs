using UnityEngine;

namespace TINS.Campaign
{
    // Temporary pixel art, shared for the lifetime of the mission. See Docs/Arte-pendente.md.
    internal sealed class WorldSignal : MonoBehaviour
    {
        internal enum Mark { Core, Target, Warning, Star, Arrow, Blade, Ripple, Tooth, Fangs, Eye, Mist, Shield, Guard, Charge, Lantern, Torch, Ember, Flame }
        private readonly Sprite[] atlas = new Sprite[(int)Mark.Flame + 1];
        internal SpriteRenderer Draw(Mark mark, Color color, float width, Vector2 point, int order = 31000)
        {
            var go = new GameObject(mark.ToString());
            go.transform.SetParent(transform, false);
            go.transform.position = point;
            go.transform.localScale = new Vector3(width, width, 1);
            var s = go.AddComponent<SpriteRenderer>();
            s.sortingLayerName = "Player";
            s.sortingOrder = order;
            s.color = color;
            if (!atlas[(int)mark]) atlas[(int)mark] = Icon(mark);
            s.sprite = atlas[(int)mark];
            return s;
        }

        private Sprite Icon(Mark mark)
        {
            if (mark == Mark.Lantern) return Pixels(new[]
            {
                "..###..", ".#aba#.", "#baaaab", "#bcccba", "#bcdcb#", "#bcccb#", ".#aaa#.", "..###.."
            });
            if (mark == Mark.Torch) return Pixels(new[]
            {
                "#.......#", "#b#####b#", "#abbbbba#", ".#accca#.", "..#aba#..", "...#b#...", "...#a#...",
                "...#b#...", "...#a#...", "..#aba#..", ".#abbba#.", "#aaaaaaa#", ".#######."
            });
            if (mark == Mark.Ember) return Pixels(new[] { "..c..", ".cdc.", ".ccc." });
            if (mark == Mark.Flame) return Pixels(new[]
            {
                "....e..", "...ee..", "..efe..", "e.efe.e", "eefffee", "efdfdfe", ".fdddf.", "..fff.."
            });
            const int n = 33;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = mark.ToString()
            };
            var pixels = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int x = i - 16, y = j - 16, u = Mathf.Abs(x), v = Mathf.Abs(y), r = x * x + y * y;
                    bool on = mark switch
                    {
                        Mark.Mist => r <= 256,
                        Mark.Core => u * 2 + v <= 14 || u + v is >= 14 and <= 16 || (v <= 1 && u > 8),
                        Mark.Target => (r is > 130 and < 191 && u > 2 && v > 2) || (u < 2 && v > 7) || (v < 2 && u > 7),
                        Mark.Shield => y <= 12 - u / 3 && y >= u - 14 && u < 12 &&
                            (y >= 9 - u / 3 || y <= u - 11 || u >= 9 || (u <= 2 && v < 6) || (v <= 1 && u < 6)),
                        Mark.Guard => r is >= 197 and <= 256 && (u > 2 && v > 2) ||
                            (r is >= 104 and < 196 && (u <= 1 || v <= 1)),
                        Mark.Charge => r < 256,
                        Mark.Warning => r is > 192 and <= 256 || (Mathf.Abs(u-v) < 2 && u < 8 && v < 8),
                        Mark.Star => u + v <= 7 || (u <= 2 && v <= 15 - u * 3) || (v <= 2 && u <= 15 - v * 3),
                        Mark.Arrow => x + v * 2 <= 14 && x >= -9 + v,
                        Mark.Blade => u + v <= 15 && (x + 6 >= y && y + 6 >= x),
                        Mark.Ripple => r is >= 190 and <= 256,
                        Mark.Tooth => v <= 8 && y + 9 >= u || (y <= 4 && u >= 10 && u <= 15 && u >= v),
                        Mark.Fangs => (u <= 13 && y >= 6 && y <= 10) || (y < 6 && y >= -12 && Mathf.Abs(u - 8) * 4 <= y + 13),
                        _ => (u + 2 * v is >= 12 and <= 16) || r <= 13
                    };
                    if (on) pixels[j * n + i] = new Color32(255, 255, 255, (byte)(mark == Mark.Mist ? Mathf.Clamp(512 - 2 * r, 0, 255) : 255));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f, n, 0, SpriteMeshType.FullRect);
        }

        // One source pixel per game pixel at 16 PPU, with a shared point-filtered sprite per mark.
        private static Sprite Pixels(string[] rows)
        {
            int w = rows[0].Length, h = rows.Length;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Color32[] colors = { new(0,0,0,0), new(21,15,37,255), new(66,56,91,255),
                new(168,142,174,255), new(94,231,230,255), new(255,255,213,255),
                new(255,102,43,255), new(255,202,67,255) };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    texture.SetPixel(x, h-y-1, colors[".#abcdef".IndexOf(rows[y][x])]);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, 0), 16, 0, SpriteMeshType.FullRect);
        }

        private void OnDestroy()
        {
            foreach (var item in atlas)
                if (item) { Destroy(item.texture); Destroy(item); }
        }
    }
}
