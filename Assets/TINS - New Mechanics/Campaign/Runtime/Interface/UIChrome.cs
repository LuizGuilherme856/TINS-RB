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

        internal static void Type(TMP_Text text, float size, bool strong = false, Color? color = null)
        {
            if (text == null) return;
            var face = strong ? T.heading : T.body;
            if (!string.IsNullOrEmpty(text.text) && !face.HasCharacters(text.text))
            {
                if (T.fallback && T.fallback.HasCharacters(text.text)) face = T.fallback;
                else if (text.font && text.font.HasCharacters(text.text)) face = text.font;
            }
            text.font = CampaignText.Face(face);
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

        internal static void Readout(TMP_Text text)
        {
            if (!text || !T.readout) return;
            text.font = CampaignText.Face(T.readout);
            text.fontSharedMaterial = text.font.material;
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
