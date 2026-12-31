using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CacheRewardPopup
    {
        // Purple 24px/layout.json, top-left coordinates for the two animated layers.
        private static readonly int[] IconIn = { 25, 24, 23, 22, 21 };
        private static readonly int[] IconOut = { 19, 19, 18, 17 };
        private static readonly int[] AmountIn = { 30, 30, 29, 29, 28 };
        private static readonly int[] AmountOut = { 26, 26, 25 };
        private const int Columns = 10, Rows = 9, Fps = 60;

        private readonly Texture2D sheet = Resources.Load<Texture2D>("CacheRewardPurple");
        private readonly TMP_SpriteAsset icons = Resources.Load<TMP_SpriteAsset>("Sprite Assets/Campaign Resource Icons");
        private RawImage panel;

        public bool TryShow(RectTransform hud, string resource, int quantity)
        {
            var mission = CampaignMissionRuntime.Active;
            if (!mission || !hud || !sheet || !icons || string.IsNullOrEmpty(resource)) return false;
            int index = icons.GetSpriteIndexFromName(resource.ToLowerInvariant());
            if (index < 0) return false;
            var glyph = icons.spriteCharacterTable[index].glyph.glyphRect;
            var texture = icons.spriteSheet;
            var uv = new Rect((float)glyph.x / texture.width, (float)glyph.y / texture.height,
                (float)glyph.width / texture.width, (float)glyph.height / texture.height);
            if (panel) Object.Destroy(panel.gameObject);
            panel = ImageLayer(hud, "Cache reward", sheet);
            mission.StartCoroutine(Play(panel, hud, texture, uv, quantity));
            return true;
        }

        private static RawImage ImageLayer(RectTransform parent, string name, Texture texture)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(parent, false);
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static IEnumerator Play(RawImage art, RectTransform hud, Texture texture, Rect uv, int quantity)
        {
            var root = art.rectTransform;
            float unit = UIPixelMetric.Unit(hud);
            UIChrome.Place(root, Vector2.zero, 40 * unit, 54 * unit, 64, 64);
            root.localScale = new Vector3(unit, unit, 1);

            var icon = ImageLayer(root, "Resource", texture);
            icon.uvRect = uv;
            UIChrome.Place(icon.rectTransform, UIChrome.Center, -8, 0, 24, 24);
            var amount = new GameObject("Amount", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            amount.transform.SetParent(root, false);
            UIChrome.Place(amount.rectTransform, UIChrome.Center, 12, 0, 16, 14);
            UIChrome.Type(amount, 14, true, new Color32(246, 243, 255, 255));
            amount.text = $"<color=#B697EF>+</color>{quantity}";
            amount.fontSizeMin = 5;
            amount.textWrappingMode = TextWrappingModes.NoWrap;
            amount.alignment = TextAlignmentOptions.Midline;
            amount.raycastTarget = false;

            double start = Time.unscaledTimeAsDouble;
            while (art)
            {
                int frame = (int)((Time.unscaledTimeAsDouble - start) * Fps);
                if (frame >= Rows * Columns) break;
                art.uvRect = new Rect(frame % Columns / (float)Columns, (Rows - 1 - frame / Columns) / (float)Rows,
                    1f / Columns, 1f / Rows);
                icon.enabled = frame >= 17 && frame < 75;
                if (icon.enabled)
                {
                    int y = frame < 22 ? IconIn[frame - 17] : frame >= 71 ? IconOut[frame - 71] : 20;
                    icon.rectTransform.anchoredPosition = new Vector2(-8, 20 - y);
                }
                amount.enabled = frame >= 22 && frame < 73;
                if (amount.enabled)
                {
                    int y = frame < 27 ? AmountIn[frame - 22] : frame >= 70 ? AmountOut[frame - 70] : 27;
                    amount.rectTransform.anchoredPosition = new Vector2(12, 27 - y);
                }
                yield return null;
            }
            if (art) Object.Destroy(art.gameObject);
        }
    }
}
