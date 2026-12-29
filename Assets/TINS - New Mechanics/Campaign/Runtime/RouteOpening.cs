using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Órbita: three row-major sheets, authored on a 640 × 360 canvas.
    internal sealed class RouteOpening : MonoBehaviour
    {
        private const int Columns = 6, Rows = 15, FramesPerSheet = Columns * Rows;
        private const int Fps = 60, FrameCount = 270;
        private const float Duration = (float)FrameCount / Fps;
        private const float TitleTime = 1.33f, DestinationTime = 1.56f;
        private readonly ResourceRequest[] sheets = new ResourceRequest[FrameCount / FramesPerSheet];
        private ResourceRequest sound;
        private RawImage effect;
        private TMP_Text title, destination;
        private Image shade;

        private void Awake()
        {
            // Stream while the approach is being played, not at the moment of victory.
            sound = Resources.LoadAsync<AudioClip>("RouteOpening/Comporta");
            for (int i = 0; i < sheets.Length; i++)
                sheets[i] = Resources.LoadAsync<Texture2D>("RouteOpening/Sheet-" + i);
        }

        internal IEnumerator Show(CampaignPanel panel, string planet)
        {
            foreach (var sheet in sheets)
                if (!sheet.isDone) yield return sheet;
            if (!sound.isDone) yield return sound;
            shade = Layer(panel.Card, "Rota liberada", Color.clear);
            effect = new GameObject("Órbita", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            effect.transform.SetParent(shade.transform, false);
            effect.raycastTarget = false;
            Place(effect.rectTransform, Center, 0, 0, 600, 226);
            title = panel.Label(CampaignText.Get("orbit.open").ToUpperInvariant(), 15, 36, 38, T.light,
                width: 248, title: true);
            destination = panel.Label(planet, -33, 17, 18, T.ink, width: 116, strong: true);
            foreach (var label in new[] { title, destination })
            {
                label.transform.SetParent(effect.transform, false);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.fontSizeMin = 8;
                label.enableAutoSizing = true;
            }
            // The cue belongs to this overlay so closing it also silences a skipped reveal.
            if (sound.asset is AudioClip clip)
            {
                var source = shade.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.ignoreListenerPause = true;
                source.spatialBlend = 0f;
                source.outputAudioMixerGroup = CampaignBaseController.Active.Catalog.buttonMixer;
                source.volume = .7f;
                source.clip = clip;
                source.Play();
            }
            double start = Time.unscaledTimeAsDouble;
            while (true)
            {
                float time = (float)(Time.unscaledTimeAsDouble - start);
                if (time >= Duration || (time >= 1.9f && CampaignControls.Submitting)) break;
                RenderAt(time);
                yield return null;
            }
            Destroy(shade.gameObject);
        }

        private void RenderAt(float time)
        {
            int frame = Mathf.Clamp(Mathf.FloorToInt(time * Fps), 0, FrameCount - 1);
            int cell = frame % FramesPerSheet;
            effect.texture = sheets[frame / FramesPerSheet].asset as Texture2D;
            effect.enabled = effect.texture != null;
            effect.uvRect = new Rect((float)(cell % Columns) / Columns, (Rows - 1 - cell / Columns) / (float)Rows,
                1f / Columns, 1f / Rows);
            float fit = Mathf.Min(shade.rectTransform.rect.width / 600, shade.rectTransform.rect.height / 226);
            float scale = Mathf.Min(UIPixelMetric.Unit(shade.rectTransform), fit);
            effect.rectTransform.localScale = new Vector3(scale, scale, 1);

            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.56f, 4.19f, time));
            shade.color = new Color(.025f, .02f, .07f, .76f * Mathf.SmoothStep(0, 1, time / .42f) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.56f, Duration, time))));
            title.alpha = Mathf.SmoothStep(0, 1, (time - TitleTime) / .25f) * fade;
            float reveal = 1 - Mathf.Pow(1 - Mathf.Clamp01((time - DestinationTime) / .32f), 3);
            destination.alpha = reveal * fade;
            destination.rectTransform.anchoredPosition = Vector2.down * (33 + Mathf.Round(6 * (1 - reveal)));
        }

        private void OnDestroy()
        {
            foreach (var sheet in sheets)
                if (sheet != null && sheet.isDone && sheet.asset is Texture2D texture)
                    Resources.UnloadAsset(texture);
        }
    }
}

