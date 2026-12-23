using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal sealed class CampaignOptions : MonoBehaviour
    {
        // A session switch. Never fill the save with artificial currency.
        internal static bool InfiniteResources { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCheat() => InfiniteResources = false;

        private Button language;
        private TMP_Text heading, languageText, resources, settings, controls, back;

        internal static CampaignOptions Create(Transform parent, UnityEngine.Events.UnityAction close,
            UnityEngine.Events.UnityAction openSettings)
        {
            var panel = Layer(parent, "Campaign Options", T.surface);
            Panel(panel);
            var view = panel.gameObject.AddComponent<CampaignOptions>();
            view.heading = Label(panel.transform, 38, T.gold);
            Place(view.heading.rectTransform, Center, 0, 164, 320, 44);
            var rule = Layer(panel.transform, "Divider", T.muted);
            Place(rule.rectTransform, Center, 0, 133, 306, 8);
            Rule(rule);
            view.language = view.Row("Language", 96, view.ChangeLanguage, out view.languageText);
            view.Row("Infinite Resources", 34, view.ToggleResources, out view.resources);
            view.Row("Controls", -28, CampaignControlMenu.Open, out view.controls);
            view.Row("Game Settings", -90, openSettings, out view.settings);
            view.Row("Back", -152, close, out view.back, true);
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
        private void OnDisable() => UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
        private void LocaleChanged(UnityEngine.Localization.Locale locale) => Refresh();

        private void ChangeLanguage()
        {
            CampaignText.ChangeLanguage();
        }

        private void ToggleResources()
        {
            InfiniteResources = !InfiniteResources;
            Refresh();
        }

        private void Refresh()
        {
            heading.text = CampaignText.Get("options.title");
            languageText.text = CampaignText.Get("options.language");
            resources.text = CampaignText.Get("options.infinite.resources") + "  ·  " +
                (InfiniteResources ? CampaignText.Get("options.on") : CampaignText.Get("options.off"));

            controls.text = CampaignText.Get("controls.title");
            Type(controls, 24, true);
            settings.text = CampaignText.Get("options.audio.and.video");
            back.text = CampaignText.Get("options.back");
            Type(heading, heading.fontSizeMax, true, heading.color);
            Type(languageText, 24, true);
            Type(resources, 24, true, InfiniteResources ? T.light : T.ink);
            Type(settings, 24, true);
            Type(back, 24, true);
        }
    }
}
