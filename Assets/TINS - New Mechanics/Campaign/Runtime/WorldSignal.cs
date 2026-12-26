using UnityEngine;

namespace TINS.Campaign
{
    // Temporary pixel art, shared for the lifetime of the mission. See Docs/Arte-pendente.md.
    internal sealed class WorldSignal : MonoBehaviour
    {
        internal enum Mark { Core, Target, Warning, Star, Arrow, Blade, Ripple, Tooth, Drop, Eye, Mist }
        private readonly Sprite[] atlas = new Sprite[11];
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
                        Mark.Warning => r is > 192 and <= 256 || (u < 2 && y >= 0 && y < 9) || (u < 2 && y is < -2 and > -7),
                        Mark.Star => u + v <= 7 || (u <= 2 && v <= 15 - u * 3) || (v <= 2 && u <= 15 - v * 3),
                        Mark.Arrow => x + v * 2 <= 14 && x >= -9 + v,
                        Mark.Blade => u + v <= 15 && (x + 6 >= y && y + 6 >= x),
                        Mark.Ripple => r is >= 190 and <= 256,
                        Mark.Tooth => v <= 8 && y + 9 >= u || (y <= 4 && u >= 10 && u <= 15 && u >= v),
                        Mark.Drop => (x * x + (y + 5) * (y + 5) <= 82 || (y + u * 2 <= 15 && y >= -2)) && (u > 3 || v > 4),
                        _ => (u + 2 * v is >= 12 and <= 16) || r <= 13
                    };
                    if (on) pixels[j * n + i] = new Color32(255, 255, 255, (byte)(mark == Mark.Mist ? Mathf.Clamp(512 - 2 * r, 0, 255) : 255));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f, n, 0, SpriteMeshType.FullRect);
        }

        private void OnDestroy()
        {
            foreach (var item in atlas)
                if (item) { Destroy(item.texture); Destroy(item); }
        }
    }
}
