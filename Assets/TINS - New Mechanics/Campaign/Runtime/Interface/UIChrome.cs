using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;

namespace TINS.Campaign
{
    // Decorations never intercept input. Keep the original GameObjects, masks and Selectables.
    internal static class UIChrome
    {
        internal static CampaignUITheme T => CampaignUITheme.Current;
        internal static readonly Vector2 Center = new(.5f, .5f);

        internal static Image Layer(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            return image;
        }

        internal static void Stretch(RectTransform rect, float padding = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * padding;
            rect.offsetMax = Vector2.one * -padding;
        }

        internal static void Place(RectTransform r, Vector2 anchor, float x, float y, float w, float h)
        {
            r.pivot = Center;
            r.anchorMin = r.anchorMax = anchor;
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x,y);
        }

        internal static void SolidFill(Image image, Color color)
        {
            image.sprite = image.overrideSprite = null;
            image.type = Image.Type.Simple;
            image.color = color;
            image.preserveAspect = false;
            image.raycastTarget = false;
        }

        internal static void Slice(Image image, Sprite sprite, Color tint)
        {
            image.sprite = sprite;
            image.overrideSprite = null;
            image.color = tint;
            image.preserveAspect = false;
            image.type = Image.Type.Sliced;
            Metric(image).Bind(image, false);
        }

        internal static void Icon(Image image, Sprite sprite, Color tint, int pixelScale = 1)
        {
            image.sprite = sprite;
            image.overrideSprite = null;
            image.color = tint;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            Metric(image).Bind(image, true, pixelScale);
        }

        private static UIPixelMetric Metric(Image image) => image.TryGetComponent<UIPixelMetric>(out var m)
            ? m : image.gameObject.AddComponent<UIPixelMetric>();

        internal static Image Panel(Image background, Sprite border = null, bool animate = false)
        {
            background.sprite = null;
            background.color = T.surface;
            var rim = Layer(background.transform, "Moldura", Color.white);
            rim.transform.SetAsFirstSibling();
            Slice(rim, border != null ? border : T.frame, Color.white);
            if (animate) Enter(background.gameObject);
            return rim;
        }

        internal static void Enter(GameObject panel)
        {
            if (!panel.TryGetComponent<UIPanelFade>(out _)) panel.AddComponent<UIPanelFade>();
        }

        internal static void Rule(Image rule)
        {
            var r = rule.rectTransform;
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,T.divider.rect.height * UIPixelMetric.Unit(r));
            Slice(rule, T.divider, T.muted);
        }

        internal static void Type(TMP_Text text, float size, bool strong = false, Color? color = null, TextRole role = TextRole.Auto)
            => ApplyType(text, size, strong ? T.heading : T.body, color, role);

        internal static void Title(TMP_Text text, float size, Color? color = null)
            => ApplyType(text, size, T.display, color, TextRole.Title);

        private static void ApplyType(TMP_Text text, float size, TMP_FontAsset face, Color? color, TextRole role)
        {
            if (!text) return;
            // TMP resolves missing glyphs individually, including inline icons and rich text.
            text.font = CampaignText.Face(face ? face : T.fallback);
            text.fontSharedMaterial = text.font.material;
            text.fontStyle = FontStyles.Normal;
            text.characterSpacing = 0;
            text.color = color ?? T.ink;
            if (Application.isPlaying && CampaignAccess.Larger && size < 35f) size *= 1.18f;
            if (Application.isPlaying && CampaignAccess.Contrast && text.color.grayscale > .42f)
                text.color = Color.Lerp(text.color, new Color(1,1,1,text.color.a), .65f);
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(size, Mathf.Max(12f,size * .72f));
            text.fontSize = size;
            TinsTextStyle.Bind(text, role);
        }

        // Keep the contrast layer behind the glyphs, including bitmap fonts and inline sprites.
        internal static Image Backplate(TMP_Text label, Image plate = null)
        {
            var r = label.rectTransform;
            if (!plate)
            {
                plate = Layer(r.parent, label.name + " · fundo", new Color32(16, 12, 35, 226));
                plate.raycastTarget = false;
                plate.transform.SetSiblingIndex(r.GetSiblingIndex());
            }
            bool show = !string.IsNullOrWhiteSpace(label.text) && label.isActiveAndEnabled;
            plate.gameObject.SetActive(show);
            if (!show) return plate;
            label.ForceMeshUpdate();
            var bounds = label.textBounds;
            var background = plate.rectTransform;
            background.anchorMin = r.anchorMin;
            background.anchorMax = r.anchorMin;
            background.pivot = Center;
            background.sizeDelta = new Vector2(bounds.size.x + 30, bounds.size.y + 18);
            background.localPosition = r.localPosition + bounds.center;
            return plate;
        }

        private static Sprite disc;
        internal static Sprite RoundPixel()
        {
            if (disc)
                return disc;
            const int n = 24;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - 11.5f, y - 11.5f).sqrMagnitude;
                tex.SetPixel(x, y, d > 144 ? Color.clear : Color.white * (d > 110 ? .55f : y > 17 ? 1 : .83f) + new Color(0, 0, 0, 1));
            }
            tex.Apply(false, true);
            disc = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f, 16);
            return disc;
        }
        internal static RectTransform Medallion(Transform parent, float x, float y, float size)
        {
            var rim = Layer(parent, "Medalhão", new Color32(245, 196, 255, 255));
            rim.sprite = RoundPixel();
            Place(rim.rectTransform, Center, x, y, size, size);
            var face = Layer(rim.transform, "Esmalte", new Color32(163, 135, 244, 255));
            face.sprite = RoundPixel();
            Place(face.rectTransform, Center, 0, 0, size * .9f, size * .9f);
            return face.rectTransform;
        }

        // Keep the outline behind rich text and inline sprites.
        internal static System.Action<string> PixelText(TMP_Text face)
        {
            var edges = new TMP_Text[4];
            var offsets = new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down };
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i] = Object.Instantiate(face, face.transform.parent);
                edge.name = face.name + " · Contorno";
                edge.transform.SetSiblingIndex(face.transform.GetSiblingIndex());
                edge.rectTransform.anchoredPosition += offsets[i] * 1.6f;
                edge.overrideColorTags = true;
                edge.color = T.space;
                edge.raycastTarget = false;
            }
            return value =>
            {
                face.text = value;
                foreach (var edge in edges) edge.text = value;
            };
        }

        internal static void Readout(TMP_Text text)
        {
            if (!text || !T.readout) return;
            text.font = CampaignText.Face(T.readout);
            text.fontSharedMaterial = text.font.material;
            TinsTextStyle.Bind(text, TextRole.Reward);
        }

        internal static void Shadow(TMP_Text label)
        {
            if (!label) return;
            var drop = label.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            drop.effectColor = T.space;
            drop.effectDistance = new Vector2(1,-2);
        }

        internal static void Action(Button button, bool primary = false)
        {
            if (button == null || button.TryGetComponent<UIActionSkin>(out _)) return;
            var target = button.GetComponent<Image>();
            if (!target) target = button.targetGraphic as Image;
            if (!target) return;
            foreach (string name in new[] {"Button Background","Button Fill"})
            {
                var back = button.transform.Find(name);
                if (back && back.TryGetComponent<Image>(out var child) && child != target)
                    child.color = Color.clear;
            }
            button.gameObject.AddComponent<UIActionSkin>().Bind(button,target,primary);
        }

        internal static void Burst(RectTransform parent, bool success)
        {
            var fx = Layer(parent, "Sinal", success ? Color.white : T.danger);
            Place(fx.rectTransform, Vector2.one, -4, -4, 32, 32);
            fx.gameObject.AddComponent<UISpritePulse>().Play(fx,success ? T.purchaseFrames : T.clickFrames);
        }
    }
}
