using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // One presentation per encounter, even if the wave contains several crawlers.
    internal sealed class CrawlerIntroduction
    {
        internal const string EnemyId = "Rastejante do Bosque";
        internal const float Duration = 2.4f;
        private readonly ResourceRequest portrait = Resources.LoadAsync<Texture2D>("BossReveal/Crawler");
        private readonly ResourceRequest[] lines =
        {
            Resources.LoadAsync<Texture2D>("BossReveal/Lines-0"),
            Resources.LoadAsync<Texture2D>("BossReveal/Lines-1")
        };

        private CanvasGroup hud, overlay;
        private float oldAlpha;
        private bool ownsGroup, sounded;
        private RectTransform layout, name;
        private RawImage motion, face;
        private Image flash;
        private Material titleMaterial;

        internal bool Ready => portrait.isDone && lines[0].isDone && lines[1].isDone &&
            portrait.asset && lines[0].asset && lines[1].asset;

        internal void Begin(Canvas screen)
        {
            if (!screen) return;
            if (!screen.TryGetComponent(out hud))
            {
                ownsGroup = true;
                hud = screen.gameObject.AddComponent<CanvasGroup>();
            }
            oldAlpha = hud.alpha;
            CampaignAudio.Play(CampaignSound.CrawlerBreath, .43f, pitch: .95f);
        }

        internal void FadeHud(float weight)
        {
            if (hud) hud.alpha = oldAlpha * (1f - Mathf.SmoothStep(0f, 1f, weight * 2.3f));
        }

        internal void Cue()
        {
            if (sounded) return;
            sounded = true;
            CampaignAudio.Stop(CampaignSound.CrawlerBreath);
            CampaignAudio.Play(CampaignSound.CrawlerReveal, .78f);
        }

        private RawImage Layer(string label, int width, int height)
        {
            var image = new GameObject(label, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(layout, false);
            UIChrome.Place(image.rectTransform, UIChrome.Center, 0, 0, width, height);
            image.raycastTarget = false;
            return image;
        }

        private void CreateTitle()
        {
            name = new GameObject("Boss name", typeof(RectTransform)).GetComponent<RectTransform>();
            name.SetParent(layout, false);
            UIChrome.Place(name, UIChrome.Center, 0, 0, 312, 90);
            name.localRotation = Quaternion.Euler(0, 0, 3.576f);
            string text = CampaignText.EnemyName(EnemyId).ToUpperInvariant();
            // Split only at a word boundary. Unspaced translations stay on a single line.
            int split = -1;
            for (int i = 1; i < text.Length - 1; i++)
                if (text[i] == ' ' && (split < 0 || Mathf.Abs(i - text.Length / 2) < Mathf.Abs(split - text.Length / 2)))
                    split = i;
            if (split < 0) Caption(text, 0, new Color32(140, 234, 196, 255));
            else
            {
                Caption(text.Substring(0, split), 21, new Color32(255, 241, 216, 255));
                Caption(text.Substring(split + 1), -21, new Color32(140, 234, 196, 255));
            }
        }

        private void Caption(string text, float y, Color ink)
        {
            var title = new GameObject("Name line", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            title.transform.SetParent(name, false);
            UIChrome.Place(title.rectTransform, UIChrome.Center, 0, y, 306, 62);
            UIChrome.Title(title, 46, ink);
            title.fontSizeMin = 12;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.alignment = TextAlignmentOptions.Midline;
            title.raycastTarget = false;
            title.text = text;
            if (!titleMaterial)
            {
                var shader = Resources.Load<Shader>("BossReveal/PixelTitle");
                if (shader && shader.isSupported)
                    titleMaterial = new Material(shader) { mainTexture = title.font.atlasTexture };
            }
            if (titleMaterial) title.fontSharedMaterial = titleMaterial;
        }

        private void Open()
        {
            var screen = new GameObject("Boss reveal", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            overlay = screen.GetComponent<CanvasGroup>();
            overlay.blocksRaycasts = false;
            layout = new GameObject("Pixel grid", typeof(RectTransform)).GetComponent<RectTransform>();
            layout.SetParent(screen.transform, false);
            UIChrome.Place(layout, UIChrome.Center, 0, 0, 640, 360);
            motion = Layer("Action lines", 640, 360);
            face = Layer("Portrait", 256, 256);
            face.texture = portrait.asset as Texture2D;
            CreateTitle();
            flash = UIChrome.Layer(layout, "Impact", Color.clear);
            // Cover only the area outside the 16:9 stage on taller and wider displays.
            foreach (var side in new[] { Vector2.left, Vector2.right, Vector2.down, Vector2.up })
            {
                var margin = UIChrome.Layer(layout, "Margin", new Color32(10, 8, 17, 255)).rectTransform;
                UIChrome.Place(margin, UIChrome.Center + side * .5f, 0, 0, 1280, 720);
                margin.pivot = UIChrome.Center - side * .5f;
            }
        }

        private static float Slide(float progress) => 1f - Mathf.Pow(1f - Mathf.Clamp01(progress), 4f);

        internal Vector2 Draw(float progress)
        {
            if (!overlay) Open();
            float t = Duration * progress;
            var screen = (RectTransform)overlay.transform;
            float scale = Mathf.Min(screen.rect.width / 640f, screen.rect.height / 360f);
            layout.localScale = new Vector3(scale, scale, 1f);
            overlay.alpha = Mathf.SmoothStep(0, 1, t / .16f) * Mathf.SmoothStep(0, 1, (Duration - t) / .32f);
            int frame = Mathf.Min(71, (int)(t * 30f));
            motion.texture = lines[frame / 36].asset as Texture2D;
            motion.uvRect = new Rect(frame % 6 / 6f, (5 - frame / 6 % 6) / 6f, 1f / 6f, 1f / 6f);
            float exit = Mathf.SmoothStep(0, 1, (t - 2.06f) / .32f);
            float enter = Slide((t - .015f) / .26f);
            float left = Mathf.Min(0, -280 * (1 - enter) + 7 * t - 276 * exit - 15);
            face.rectTransform.anchoredPosition = new Vector2(Mathf.Round(left) - 192, -52 - Mathf.Round(12 * (1 - enter) + 3 * exit));
            name.anchoredPosition = new Vector2(Mathf.Round(136 + 414 * (1 - Slide((t - .10f) / .28f)) + 400 * exit - 7 * t), -84);
            float hit = Mathf.Clamp01(1 - Mathf.Abs(t - .245f) / .12f);
            flash.color = new Color(1, .73f, .59f, .23f * hit * hit * CampaignAccess.Flash);
            float kick = t > .24f ? Mathf.Exp(-14 * (t - .24f)) * CampaignAccess.Shake : 0;
            Vector2 shake = new Vector2(Mathf.Round(4.5f * kick * Mathf.Cos(116*t)), -Mathf.Round(5.5f * kick * Mathf.Sin(138*t)));
            layout.anchoredPosition = shake * scale;
            return shake;
        }

        internal void Hide()
        {
            if (overlay) Object.Destroy(overlay.gameObject);
            if (titleMaterial) Object.Destroy(titleMaterial);
        }

        internal void Finish(bool completed)
        {
            Hide();
            if (hud)
            {
                hud.alpha = oldAlpha;
                if (ownsGroup) Object.Destroy(hud);
            }
            foreach (var sheet in lines)
                if (sheet.isDone && sheet.asset is Texture2D texture) Resources.UnloadAsset(texture);
            if (!completed)
            {
                CampaignAudio.Stop(CampaignSound.CrawlerBreath);
                CampaignAudio.Stop(CampaignSound.CrawlerReveal);
            }
        }
    }
}
