using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class MissionCompleteBanner
    {
        // 600 x 226 frames with two transparent rows for block compression.
        private const int Columns = 6, Rows = 15, FramesPerSheet = Columns * Rows;
        private const float Fps = 60f;
        // Fit the full wing animation between the purification burst and the beam touching down.
        private const float PlaybackSpeed = 1.85f;
        private readonly ResourceRequest[] sheets = new ResourceRequest[3];

        internal MissionCompleteBanner()
        {
            for (int i = 0; i < sheets.Length; i++)
                sheets[i] = Resources.LoadAsync<Texture2D>("MissionComplete/Ignition" + i);
        }

        internal void Release()
        {
            foreach (var sheet in sheets)
                if (sheet.isDone && sheet.asset is Texture2D atlas)
                    Resources.UnloadAsset(atlas);
        }

        internal IEnumerator Play(TMP_Text hud)
        {
            foreach (var sheet in sheets)
                if (!sheet.isDone) yield return sheet;

            CampaignAudio.Play(CampaignSound.MissionVictory, .5f);
            if (!hud || !hud.canvas) yield break;
            var parent = (RectTransform)hud.canvas.rootCanvas.transform;
            var root = new GameObject("Mission complete", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            UIChrome.Place(root, UIChrome.Center, 0, 0, 600, 228);
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            var art = new GameObject("Ignition", typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(root, false);
            UIChrome.Place(art.rectTransform, UIChrome.Center, 0, -16, 600, 228);
            art.raycastTarget = false;

            string message = CampaignText.Get("mission.runtime.mission.complete");
            if (message.Length > 1) message = message[0] + message.Substring(1).ToLowerInvariant();
            var title = new GameObject("Title", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            title.SetParent(root, false);
            UIChrome.Place(title, UIChrome.Center, 0, 0, 250, 54);
            var fade = title.GetComponent<CanvasGroup>();
            Label(title, message, -3, new Color32(84, 34, 58, 255));
            Label(title, message, -1.5f, new Color32(175, 81, 43, 255));
            var text = Label(title, message, 0, Color.white);
            var ivory = new Color32(255, 253, 247, 255);
            var gold = new Color32(255, 186, 84, 255);
            text.enableVertexGradient = true;
            text.colorGradient = new VertexGradient(ivory, ivory, gold, gold);

            float sweep = -180;
            text.OnPreRenderText += info =>
            {
                // Move a narrow highlight across the glyphs without a second mask or material.
                foreach (var mesh in info.meshInfo)
                    for (int i = 0; i < mesh.vertexCount; i++)
                    {
                        var point = mesh.vertices[i];
                        float glow = 1f - Mathf.Abs(point.x + .35f * point.y - sweep) / 34f;
                        if (glow > 0) mesh.colors32[i] = Color32.Lerp(mesh.colors32[i], Color.white, glow);
                    }
            };
            double start = Time.unscaledTimeAsDouble;
            while (root)
            {
                float t = (float)(Time.unscaledTimeAsDouble - start) * PlaybackSpeed;
                int frame = Mathf.FloorToInt(t * Fps);
                if (frame >= sheets.Length * FramesPerSheet) break;
                root.localScale = Vector3.one * (.85f * Mathf.Min(parent.rect.width / 640f, parent.rect.height / 360f));
                art.texture = sheets[frame / FramesPerSheet].asset as Texture2D;
                art.enabled = art.texture;
                art.uvRect = new Rect((frame % Columns) / (float)Columns, 1f - (frame / Columns % Rows + 1f) / Rows,
                    1f / Columns, 1f / Rows);

                // Keep the lettering inside the opening and closing wings.
                float enter = Mathf.InverseLerp(.92f, 1.17f, t);
                float rise = EaseOut(enter);
                float leave = Smooth(3.4f, 3.76f, t);
                fade.alpha = Smooth(.92f, 1.065f, t) * (1f - leave);
                float open = EaseOut(Mathf.InverseLerp(.85f, 1.24f, t)) * (1f - Smooth(3.45f, 4.04f, t));
                float size = (.77f + .23f * rise + .042f * Mathf.Sin(Mathf.PI * enter)) * (1f - .175f * leave);
                title.localScale = Vector3.one * Mathf.Clamp((314f * open - 51f) / 256f, 0f, size);
                float highlight = Mathf.Lerp(-180f, 180f, Mathf.InverseLerp(1.23f, 1.9f, t));
                if (sweep != highlight)
                {
                    sweep = highlight;
                    text.SetVerticesDirty();
                }
                title.anchoredPosition = Vector2.up * (2.5f - 6.5f * (1f - rise) + 1.5f * leave);
                yield return null;
            }
            if (root) Object.Destroy(root.gameObject);
        }

        private static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        private static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 3f);

        private static TMP_Text Label(RectTransform parent, string message, float y, Color color)
        {
            var label = new GameObject("Result", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            UIChrome.Place(label.rectTransform, UIChrome.Center, 0, y, parent.rect.width, parent.rect.height);
            UIChrome.Title(label, 32, color);
            label.fontSizeMin = 12;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = message;
            return label;
        }
    }
}
