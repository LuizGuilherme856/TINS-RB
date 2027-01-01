using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class EliteWaveBanner
    {
        private const string TitleKey = "mission.timeline.elite.wave";
        private const int Columns = 6, Rows = 15, FramesPerSheet = Columns * Rows;
        private const float Fps = 60f;
        private readonly ResourceRequest[] sheets = new ResourceRequest[2];
        private RawImage art;

        internal EliteWaveBanner()
        {
            for (int i = 0; i < sheets.Length; i++)
                sheets[i] = Resources.LoadAsync<Texture2D>("EliteWave/Sheet-" + i);
        }

        private sealed class Indicator
        {
            internal RawImage badge;
            internal Image near, far;
            internal Vector2 direction;
        }

        private Indicator[] indicators;
        private float warningStart;
        private bool bossWarning;

        internal void Warn(Canvas canvas, Vector2Int direction, bool surround, bool boss)
        {
            if (boss != bossWarning) HideIndicators();
            bossWarning = boss;
            if (indicators != null) return;
            warningStart = Time.time;
            var root = (RectTransform)canvas.rootCanvas.transform;
            indicators = new Indicator[surround ? 4 : 1];
            for (int i = 0; i < indicators.Length; i++)
            {
                Vector2 side = surround ? i switch
                {
                    0 => Vector2.right, 1 => Vector2.up, 2 => Vector2.left, _ => Vector2.down
                } : (Vector2)direction;
                var badge = new GameObject("Elite direction", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                badge.transform.SetParent(root, false);
                badge.raycastTarget = false;
                badge.enabled = false;
                UIChrome.Place(badge.rectTransform, UIChrome.Center + side * .5f, 0, 0, 22, 21);
                // Frame 15 shows the crowned skull on its own, before the wings open.
                const int left = 3 * 300 + 139, top = 2 * 113 + 33;
                badge.uvRect = new Rect(left / 1800f, 1f - (top + 21) / 1695f, 22 / 1800f, 21 / 1695f);

                Image Arrow(int distance)
                {
                    var image = UIChrome.Layer(badge.transform, "Chevron", Color.red);
                    image.sprite = UIChrome.T.arrowFrames[0];
                    UIChrome.Place(image.rectTransform, UIChrome.Center, side.x * distance, side.y * distance, 6, 9);
                    image.rectTransform.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, side));
                    var shadow = image.gameObject.AddComponent<Outline>();
                    shadow.effectColor = new Color32(40, 4, 24, 245);
                    shadow.effectDistance = new Vector2(1, -1);
                    return image;
                }
                indicators[i] = new Indicator { badge = badge, direction = side, near = Arrow(15), far = Arrow(22) };
            }
        }

        internal void Pulse(bool incoming)
        {
            if (indicators == null) return;
            if (!incoming)
            {
                HideIndicators();
                return;
            }
            float pulse = .5f + .5f * Mathf.Cos((Time.time - warningStart) * (2f * Mathf.PI / .72f));
            float unit = UIPixelMetric.Unit((RectTransform)indicators[0].badge.transform.parent);
            foreach (var marker in indicators)
            {
                var badge = marker.badge;
                if (!badge.enabled && sheets[0].isDone)
                {
                    badge.texture = sheets[0].asset as Texture2D;
                    badge.enabled = badge.texture != null;
                }
                float inset = marker.direction.y > 0 ? 41 : 33;
                var rect = badge.rectTransform;
                rect.localScale = new Vector3(unit, unit, 1);
                rect.anchoredPosition = -marker.direction * (inset - Mathf.Round(pulse * 3)) * unit;
                if (bossWarning)
                {
                    rect.localScale *= 1.25f;
                    badge.color = Color.Lerp(new Color32(176, 93, 255, 230), Color.white, pulse);
                    marker.near.color = marker.far.color = Color.Lerp(new Color32(148, 49, 246, 230), new Color32(244, 142, 255, 255), pulse);
                    continue;
                }
                badge.color = Color.Lerp(new Color(1, .15f, .2f, .72f), new Color(1, .85f, .76f), pulse);
                marker.near.color = Color.Lerp(new Color32(207, 17, 51, 210), new Color32(255, 61, 61, 255), pulse);
                marker.far.color = Color.Lerp(new Color32(255, 27, 52, 140), new Color32(255, 86, 72, 255), pulse);
            }
        }

        private void HideIndicators()
        {
            if (indicators == null) return;
            foreach (var marker in indicators)
                if (marker.badge) Object.Destroy(marker.badge.gameObject);
            indicators = null;
        }


        internal IEnumerator Show(CampaignMissionRuntime mission, Canvas canvas)
        {
            HideIndicators();
            foreach (var sheet in sheets)
                if (!sheet.isDone) yield return sheet;
            if (!mission || mission.IsResolved || !canvas) yield break;

            var root = (RectTransform)canvas.rootCanvas.transform;
            art = new GameObject("Elite wave", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(root, false);
            art.raycastTarget = false;
            var rect = art.rectTransform;
            UIChrome.Place(rect, new Vector2(.5f, 1), 0, 0, 300, 113);

            var title = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            title.transform.SetParent(rect, false);
            UIChrome.Place(title.rectTransform, UIChrome.Center, 0, 0, 132, 22);
            UIChrome.Type(title, 18, true, Color.white);
            var face = Resources.Load<TMP_FontAsset>("Telemetry/ChakraPetch-Bold");
            if (face) title.font = CampaignText.Face(face);
            TinsTextStyle.Bind(title, TextRole.Action);
            title.fontSizeMin = 8;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.alignment = TextAlignmentOptions.Midline;
            title.raycastTarget = false;
            title.text = CampaignText.Get(TitleKey);
            title.enableVertexGradient = true;
            Color top = new Color32(255, 246, 207, 255), bottom = new Color32(255, 184, 87, 255);
            title.colorGradient = new VertexGradient(top, top, bottom, bottom);

            // Sweep across the translated glyphs while the wings are fully open.
            float shine = -80f;
            title.OnPreRenderText += info =>
            {
                foreach (var mesh in info.meshInfo)
                    for (int v = 0; v < mesh.vertexCount; v++)
                    {
                        float glow = 1f - Mathf.Abs(mesh.vertices[v].x - shine) / 14f;
                        if (glow > 0) mesh.colors32[v] = Color32.Lerp(mesh.colors32[v], Color.white, glow);
                    }
            };

            // The objective uses the same space below the progress track.
            mission.Task?.SetGoalVisible(false);
            CampaignAudio.Play(CampaignSound.EliteWave, .60f);
            double start = Time.unscaledTimeAsDouble;
            while (mission && !mission.IsResolved && art)
            {
                int frame = (int)((Time.unscaledTimeAsDouble - start) * Fps);
                if (frame >= FramesPerSheet * sheets.Length) break;
                float unit = UIPixelMetric.Unit(root);
                rect.localScale = new Vector3(unit, unit, 1f);
                rect.anchoredPosition = Vector2.down * (48.5f * unit);
                int cell = frame % FramesPerSheet;
                art.texture = sheets[frame / FramesPerSheet].asset as Texture2D;
                art.enabled = art.texture != null;
                art.uvRect = new Rect((cell % Columns) / (float)Columns, (Rows - 1 - cell / Columns) / (float)Rows,
                    1f / Columns, 1f / Rows);
                float fadeIn = 1f - Mathf.Pow(1f - Mathf.InverseLerp(34, 42, frame), 3f);
                title.alpha = fadeIn * Mathf.InverseLerp(157, 147, frame);
                float next = Mathf.Lerp(-80, 80, Mathf.InverseLerp(48, 65, frame));
                if (next != shine)
                {
                    shine = next;
                    title.SetVerticesDirty();
                }
                yield return null;
            }
            if (mission) mission.Task?.SetGoalVisible(true);
            if (art) Object.Destroy(art.gameObject);
        }

        internal void Release()
        {
            if (art) Object.Destroy(art.gameObject);
            HideIndicators();
            foreach (var sheet in sheets)
                if (sheet.isDone && sheet.asset is Texture2D atlas)
                    Resources.UnloadAsset(atlas);
        }
    }
}
