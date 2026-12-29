using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal sealed class CampaignOptions : MonoBehaviour
    {
        // Developer-only and disabled by default, including on development builds.
#if UNITY_EDITOR && TINS_SANDBOX
        internal static bool InfiniteResources => true;
#else
        internal static bool InfiniteResources => false;
#endif

        private Button language;
        private TMP_Text heading, languageText, resources, controls, back, music, effects, fullscreen, sync;
        private bool full, vsync, dirty;

        internal static void ApplyDisplay()
        {
            if (PlayerPrefs.HasKey("isVsyncOn")) QualitySettings.vSyncCount = PlayerPrefs.GetInt("isVsyncOn");
            if (PlayerPrefs.HasKey("isFullScreen")) Screen.fullScreen = PlayerPrefs.GetInt("isFullScreen") != 0;
        }

        private void BuildSettings()
        {
            full = PlayerPrefs.GetInt("isFullScreen", Screen.fullScreen ? 1 : 0) != 0;
            vsync = QualitySettings.vSyncCount > 0;
            var data = FindFirstObjectByType<GameDataAndSettings>();
            var mixer = data && data.audioMixer ? data.audioMixer : CampaignAudio.EffectsMixer?.audioMixer;
            if (mixer)
            {
                void Volume(out TMP_Text label, string key, int y, System.Action<float> store)
                {
                    CampaignMissionPause.VolumeControl((RectTransform)transform, heading, mixer, () => dirty = true,
                        out label, key, y, key, PlayerPrefs.GetFloat(key, -20f), v => { if (data) store(v); });
                }
                Volume(out music, "MusicVolume", 136, v => data.musicVolume = v);
                Volume(out effects, "SfxVolume", 87, v => data.sfxVolume = v);
                Volume(out var ui, "UiVolume", 38, v => data.uiVolume = v);
                ui.text = "Interface";
            }
            Row("Display", -20, () =>
            {
                full = !full;
                PlayerPrefs.SetInt("isFullScreen", full ? 1 : 0);
                Screen.fullScreen = full;
                dirty = true;
                Refresh();
            }, out fullscreen);
            Row("VSync", -82, () =>
            {
                vsync = !vsync;
                QualitySettings.vSyncCount = vsync ? 1 : 0;
                PlayerPrefs.SetInt("isVsyncOn", QualitySettings.vSyncCount);
                dirty = true;
                Refresh();
            }, out sync);
        }

        internal static CampaignOptions Create(Transform parent, UnityEngine.Events.UnityAction close)
        {
            var panel = Layer(parent, "Campaign Options", T.surface);
            Place(panel.rectTransform, Center, 0, 0, 448, 658);
            Panel(panel);
            var view = panel.gameObject.AddComponent<CampaignOptions>();
            view.heading = Label(panel.transform, 38, T.gold);
            Place(view.heading.rectTransform, Center, 0, 284, 380, 44);
            var rule = Layer(panel.transform, "Divider", T.muted);
            Place(rule.rectTransform, Center, 0, 252, 326, 8);
            Rule(rule);
            view.language = view.Row("Language", 201, view.ChangeLanguage, out view.languageText);
            view.BuildSettings();
            view.Row("Accessibility", -144, CampaignAccess.Open, out view.resources);
            view.Row("Controls", -206, CampaignControlMenu.Open, out view.controls);
            view.Row("Back", -268, close, out view.back, true);
            var rows = panel.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < rows.Length; i++)
                rows[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i + rows.Length - 1) % rows.Length],
                    selectOnDown = rows[(i + 1) % rows.Length]
                };
            panel.gameObject.SetActive(false);
            return view;
        }

        private static TMP_Text Label(Transform parent, int size, Color color)
        {
            var text = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            Type(text, size, true, color);
            return text;
        }

        private Button Row(string id, int y, UnityEngine.Events.UnityAction clicked, out TMP_Text caption, bool primary = false)
        {
            var art = Layer(transform, id, Color.white);
            Place(art.rectTransform, Center, 0, y, 326, 54);
            art.raycastTarget = true;
            var button = art.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.onClick.AddListener(clicked);
            caption = Label(art.transform, 24, T.ink);
            Stretch(caption.rectTransform, 9);
            CampaignButtonFeedback.Attach(button);
            UIChrome.Action(button, primary);
            return button;
        }

        internal void Focus()
        {
            Refresh();
            EventSystem.current?.SetSelectedGameObject(language.gameObject);
        }

        private void OnEnable() => UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
        private void OnDisable()
        {
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
            if (dirty) PlayerPrefs.Save();
            dirty = false;
        }
        private void LocaleChanged(UnityEngine.Localization.Locale locale) => Refresh();

        private void ChangeLanguage()
        {
            CampaignText.ChangeLanguage();
        }

        private void Refresh()
        {
            heading.text = CampaignText.Get("options.title");
            languageText.text = CampaignText.Get("options.language");
            resources.text = CampaignText.Get("access.title");

            controls.text = CampaignText.Get("controls.title");
            Type(controls, 24, true);
            if (music) music.text = CampaignText.Get("mission.pause.music");
            if (effects) effects.text = CampaignText.Get("mission.pause.effects");
            fullscreen.text = CampaignText.Get(full ? "options.fullscreen" : "options.window");
            sync.text = "VSync   " + CampaignText.Get(vsync ? "options.on" : "options.off");
            back.text = CampaignText.Get("options.back");
            Title(heading, heading.fontSizeMax, heading.color);
            Type(languageText, 24, true);
            Type(resources, 24, true, T.ink);
            Type(fullscreen, 24, true);
            Type(back, 24, true);
        }
    }
}
