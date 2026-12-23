using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Played inside the title-to-mission transition. Its black bars cover the loading UI.
    internal sealed class CampaignOpening : MonoBehaviour
    {
        [Serializable]
        private sealed class Timeline
        {
            public int fps;
            public int[] frames;
        }

        private const int CellWidth = 256, CellHeight = 64;
        private bool cursorWasVisible;

        internal static CampaignOpening Create(Transform parent)
        {
            var background = UIChrome.Layer(parent, "Abertura", new Color32(1, 4, 20, 255));
            return background.gameObject.AddComponent<CampaignOpening>();
        }

        private void OnEnable()
        {
            cursorWasVisible = Cursor.visible;
            Cursor.visible = false;
        }

        private void OnDisable() => Cursor.visible = cursorWasVisible;

        internal IEnumerator Play()
        {
            var sheet = Resources.Load<Texture2D>("Abertura/Quadros");
            var timing = Resources.Load<TextAsset>("Abertura/Tempos");
            var music = Resources.Load<AudioClip>("Abertura/Musica");
            var sfx = Resources.Load<AudioClip>("Abertura/Efeitos");
            var timeline = timing ? JsonUtility.FromJson<Timeline>(timing.text) : null;
            if (!sheet || !music || !sfx || timeline?.frames == null || timeline.fps <= 0 ||
                timeline.frames.Length == 0 || sheet.width < CellWidth || sheet.height < CellHeight)
            {
                Debug.LogWarning("Abertura incompleta. Seguindo para a nave.", this);
                yield break;
            }

            var picture = new GameObject("Cena", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(transform, false);
            picture.raycastTarget = false;
            picture.texture = sheet;
            // The 16:9 master has a centered 256 x 64 strip. The travel canvas expands on wider/taller screens.
            float width = GetComponentInParent<CanvasScaler>().referenceResolution.x;
            UIChrome.Place(picture.rectTransform, UIChrome.Center, 0, 0, width, width * CellHeight / CellWidth);
            int columns = sheet.width / CellWidth;
            int rows = sheet.height / CellHeight;
            var hint = SkipHint();
            Gamepad shownPad = null;
            int hintRevision = -1;

            var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            var effectsGroup = catalog ? catalog.missionMixer : null;
            var groups = effectsGroup ? effectsGroup.audioMixer.FindMatchingGroups("Music") : null;
            var score = Channel(music, groups?.Length > 0 ? groups[0] : null, "MusicVolume");
            var effects = Channel(sfx, effectsGroup, "SfxVolume");

            // Both tracks and the 24 fps exposure sheet share one clock, even on a slow render frame.
            const double lead = .15;
            double start = AudioSettings.dspTime + lead;
            double fallback = Time.unscaledTimeAsDouble + lead;
            score.PlayScheduled(start);
            effects.PlayScheduled(start);
            int displayed = -1;
            double duration = (double)timeline.frames.Length / timeline.fps;
            while (true)
            {
                double elapsed = AudioSettings.dspTime - start;
                // With no audio device the DSP clock may be stopped.
                double wallTime = Time.unscaledTimeAsDouble - fallback;
                if (wallTime - elapsed > .5) elapsed = wallTime;
                if (elapsed >= duration) break;

                int cell = timeline.frames[(int)(Math.Max(0, elapsed) * timeline.fps)];
                if (cell != displayed)
                {
                    picture.uvRect = new Rect((cell % columns) / (float)columns,
                        (rows - 1 - cell / columns) / (float)rows, 1f / columns, 1f / rows);
                    displayed = cell;
                }

                if (hintRevision != CampaignControls.Revision || shownPad != Gamepad.current)
                {
                    shownPad = Gamepad.current;
                    hintRevision = CampaignControls.Revision;
                    hint.text = shownPad == null ? CampaignText.Get("opening.press.space.to.skip")
                        : CampaignText.Format("opening.space.or.to.skip",
                            CampaignControls.Display("<Gamepad>/buttonSouth", CampaignControls.Detect(shownPad)));
                }
                hint.alpha = Mathf.Clamp01((float)(3.8 - elapsed) * 2f) * .68f;
                if (elapsed > .25 && (Keyboard.current?.spaceKey.wasPressedThisFrame == true ||
                    Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
                {
                    hint.alpha = 0;
                    for (float t = 0; t < .15f; t += Time.unscaledDeltaTime)
                    {
                        float gain = 1f - t / .15f;
                        picture.color = new Color(1f, 1f, 1f, gain);
                        score.volume = effects.volume = gain;
                        yield return null;
                    }
                    break;
                }
                yield return null;
            }
            score.Stop();
            effects.Stop();
        }

        private AudioSource Channel(AudioClip clip, AudioMixerGroup group, string key)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 32;
            source.clip = clip;
            source.outputAudioMixerGroup = group;
            // The first visit to the ship hasn't initialized the session's mixer settings yet.
            if (group && PlayerPrefs.HasKey(key)) group.audioMixer.SetFloat(key, PlayerPrefs.GetFloat(key));
            return source;
        }

        private TMP_Text SkipHint()
        {
            var label = new GameObject("Pular", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(transform, false);
            UIChrome.Place(label.rectTransform, Vector2.right, -208, 38, 360, 36);
            label.spriteAsset = CampaignControls.Icons;
            UIChrome.Type(label, 20, false, UIChrome.T.secondary);
            label.alignment = TextAlignmentOptions.MidlineRight;
            label.raycastTarget = false;
            return label;
        }
    }
}
