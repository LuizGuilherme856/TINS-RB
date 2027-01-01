using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Only the carried balance is needed while fighting.
    internal sealed class CampaignVitals : MonoBehaviour
    {
        private CampaignResourceCaches caches;
        private RectTransform wallet;
        private Counter soulCount, materialCount;
        private float lastUnit;
        private int souls = -1, collected = -1;

        internal static void Create(TMP_Text title, TMP_Text objective,
            CampaignResourceCaches loot, string material)
        {
            if (!title) return;
            Type(title,29,true,T.light);
            Type(objective,23,true);
            Readout(objective);
            if (objective)
            {
                // Victory can contain the planet, result and two independent reward lines.
                var r = objective.rectTransform;
                float top = r.rect.yMax;
                r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,112);
                r.anchoredPosition += Vector2.up * (top - r.rect.yMax);
                objective.verticalAlignment = VerticalAlignmentOptions.Top;
            }
            Shadow(title);
            Shadow(objective);
            var wallet = new GameObject("Recursos em campo", typeof(RectTransform)).GetComponent<RectTransform>();
            wallet.SetParent(title.transform.parent, false);
            Place(wallet, Vector2.one, -150, -58, 238, 48);
            var v = wallet.gameObject.AddComponent<CampaignVitals>();
            v.wallet = wallet;
            v.caches = loot;
            v.soulCount = new Counter(wallet, "almas");
            v.materialCount = new Counter(wallet, material);
            v.materialCount.Hide();
        }

        // Measure the digits separately so larger text and extra digits never resize the artwork.
        private sealed class Counter
        {
            private readonly RectTransform group;
            private readonly TMP_Text label;
            private readonly System.Action<string> setValue;
            private readonly RawImage icon;
            private readonly Vector2 pixels;

            internal Counter(RectTransform parent, string id)
            {
                group = new GameObject(id ?? "Material", typeof(RectTransform)).GetComponent<RectTransform>();
                group.SetParent(parent, false);
                Place(group, new Vector2(1, .5f), 0, 0, 0, 48);
                label = new GameObject("Quantidade", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                label.rectTransform.SetParent(group, false);
                Place(label.rectTransform, Center, -60, 0, 120, 48);
                Type(label, 28, role: TextRole.Reward);
                label.raycastTarget = false;
                label.alignment = TextAlignmentOptions.MidlineRight;
                setValue = PixelText(label);

                if (string.IsNullOrWhiteSpace(id)) return;
                var atlas = Resources.Load<TMP_SpriteAsset>(id == "almas"
                    ? "Sprite Assets/Campaign Soul UI" : "Sprite Assets/Campaign Resource Icons");
                int index = atlas ? atlas.GetSpriteIndexFromName(id.ToLowerInvariant()) : -1;
                if (index < 0 || !atlas.spriteSheet) return;
                var glyph = atlas.spriteCharacterTable[index].glyph.glyphRect;
                var texture = atlas.spriteSheet;
                pixels = new Vector2(glyph.width, glyph.height);
                icon = new GameObject("Ícone", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(group, false);
                icon.texture = texture;
                icon.uvRect = new Rect((float)glyph.x / texture.width, (float)glyph.y / texture.height,
                    pixels.x / texture.width, pixels.y / texture.height);
                icon.raycastTarget = false;
            }

            internal void Hide() => group.gameObject.SetActive(false);

            internal float Show(int count, float right, float unit)
            {
                group.gameObject.SetActive(true);
                group.anchoredPosition = Vector2.left * right;
                string text = count.ToString();
                setValue(text);
                float width = Mathf.Ceil(label.GetPreferredValues(text).x);
                if (!icon) return width;
                var size = pixels * unit;
                Place(icon.rectTransform, Center, -width - 6 - size.x / 2, 0, size.x, size.y);
                return width + 6 + size.x;
            }
        }

        private void LateUpdate()
        {
            var mission = CampaignMissionRuntime.Active;
            if (!mission) return;
            Refresh(mission.CarriedSouls, caches?.Collected ?? 0, UIPixelMetric.Unit(wallet));
        }

        private void Refresh(int amount, int count, float unit)
        {
            if (amount == souls && count == collected && Mathf.Approximately(unit, lastUnit)) return;
            if (souls >= 0 && (amount > souls || count > collected)) Burst(wallet, true);
            souls = amount;
            collected = count;
            lastUnit = unit;
            float width = soulCount.Show(amount, 0, unit);
            if (count > 0) materialCount.Show(count, width + 18, unit);
            else materialCount.Hide();
        }
    }
}
