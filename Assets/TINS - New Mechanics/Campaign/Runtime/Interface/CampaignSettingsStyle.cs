using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(850)]
    internal sealed class CampaignSettingsStyle : MonoBehaviour
    {
        private readonly List<TMP_Text> labels = new();
        private readonly List<TMP_Text> headings = new();
        private LanguageData language;
        private TMP_Text controlsCaption;

        private void Start()
        {
            var root = transform;
            var bg = root.Find("BG");
            if (bg) foreach (var image in bg.GetComponentsInChildren<Image>(true)) image.enabled = false;
            var matte = Layer(root,"Espaço",T.space);
            matte.transform.SetAsFirstSibling();
            var plate = Layer(matte.transform,"Console",T.surface);
            Place(plate.rectTransform,Center,0,0,1550,1020);
            Panel(plate);
            var rule = Layer(plate.transform,"Linha",T.violet);
            Place(rule.rectTransform,Center,0,399,1320,12);
            Rule(rule);
            var crest = Layer(plate.transform,"Insígnia",Color.white);
            Place(crest.rectTransform,Center,0,399,80,33);
            Icon(crest,T.crest,Color.white);

            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                switch (img.name)
                {
                    case "Background" when img.transform.parent.name == "Slider":
                        Slice(img,T.slider,Color.white);
                        break;
                    case "Fill" when img.transform.parent.name == "Fill Area":
                        SolidFill(img, T.light);
                        break;
                    case "Bg" when img.transform.parent.name == "Handle":
                        Icon(img,T.sliderDiamondHandle,Color.white, 3);
                        Place(img.rectTransform, Center, 0, 0, 54, 54);
                        break;
                    case "Toggle":
                        Slice(img,T.inset,Color.white);
                        var outline = Layer(img.transform,"Opção",Color.white);
                        outline.transform.SetAsFirstSibling();
                        Place(outline.rectTransform,Center,0,0,42,42);
                        Icon(outline,T.checkboxOutline,T.violet);
                        break;
                    case "Checkmark":
                        Place(img.rectTransform,Center,0,0,42,42);
                        Icon(img,T.checkedBox,Color.white, 2);
                        break;
                    case "ValueBg":
                        Slice(img,T.inset,Color.white);
                        img.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,86);
                        break;
                    case "Arrow Left":
                    case "Arrow Right":
                        Icon(img, img.name == "Arrow Left" ? T.selectorPreviousHighlighted : T.selectorNextHighlighted, T.violet, 3);
                        img.rectTransform.localRotation = Quaternion.identity;
                        img.rectTransform.anchoredPosition = new Vector2(img.name == "Arrow Left" ? 26 : -26, 0);
                        img.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 46);
                        img.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 46);
                        break;
                    case "Selected": Slice(img,T.inset,new Color(.86f,.75f,1f,.8f)); break;
                    case "Line": case "Line_1": img.enabled = false; break;
                    case "Icon": case "Icon button Selected": case "Icon button selected":
                        if (img.sprite && img.sprite.name.StartsWith("new UI sliders"))
                            Icon(img,T.jewel,T.gold);
                        break;
                }
            }
            // A held slider emits multiple value changes per frame. Only rate-limit its sound.
            foreach (var slider in root.GetComponentsInChildren<Slider>(true))
                {
                if (slider.handleRect)
                {
                    slider.handleRect.pivot = Center;
                    slider.handleRect.anchoredPosition = Vector2.zero;
                }
                if (slider.TryGetComponent<MoreMountains.Feedbacks.MMF_Player>(out var feedback))
                    feedback.CooldownDuration = Mathf.Max(feedback.CooldownDuration, .16f);
            }
            foreach (var b in root.GetComponentsInChildren<Button>(true))
            {
                bool bindings = b.name == "key bindings button_1";
                if (bindings)
                {
                    // Reuse the dormant beta entry, replacing its old tab and selection callbacks.
                    b.onClick = new Button.ButtonClickedEvent();
                    b.onClick.AddListener(CampaignControlMenu.Open);
                    var nav = b.navigation;
                    if (nav.selectOnUp)
                    {
                        var above = nav.selectOnUp.navigation;
                        above.selectOnDown = b;
                        nav.selectOnUp.navigation = above;
                    }
                    if (nav.selectOnDown)
                    {
                        var below = nav.selectOnDown.navigation;
                        below.selectOnUp = b;
                        nav.selectOnDown.navigation = below;
                    }
                    controlsCaption = b.GetComponentInChildren<TMP_Text>(true);
                    if (controlsCaption.TryGetComponent<TranslateText>(out var legacy)) legacy.enabled = false;
                    controlsCaption.text = CampaignText.Get("controls.title");
                    b.gameObject.SetActive(true);
                }
                if (!bindings && !b.name.Contains("Settings button") && !b.name.StartsWith("Back button") &&
                    !b.name.StartsWith("Main menu button")) continue;
                if (bindings || b.name.Contains("Settings button") || b.name.StartsWith("Main menu button"))
                {
                    var r = (RectTransform)b.transform;
                    float y = b.name switch
                    {
                        "Video Settings button" => 220, "Game Settings button" => 102,
                        "Audio Settings button" => -16, "key bindings button_1" => -134, _ => -286
                    };
                    Place(r,Center,0,y,y < -200 ? 520 : 820,98);
                    var coord = (RectTransform)root;
                    r.position = coord.TransformPoint(coord.rect.center + new Vector2(0,y));
                }
                Action(b);
                var label = b.GetComponentInChildren<TMP_Text>(true);
                if (label)
                {
                    Stretch(label.rectTransform,6);
                    label.alignment = TextAlignmentOptions.Center;
                    Type(label,60,true);
                }
            }
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.name.Contains("name"))
                {
                    headings.Add(text);
                    text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,1200);
                    text.rectTransform.anchoredPosition += Vector2.down * 12;
                    Title(text, 64, T.ink);
                }
                else if (text.name == "TextTf" || text.name == "ValueTf" || text.GetComponentInParent<UIActionSkin>(true))
                {
                    if (text.name == "ValueTf")
                    {
                        text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,76f);
                        text.alignment = TextAlignmentOptions.Center;
                    }
                    labels.Add(text);
                }
            }
            var translated = root.GetComponentInChildren<TranslateText>(true);
            if (!translated || !translated.LanguageSource) return;
            language = translated.LanguageSource;
            language.OnLanguageChange += LocalizeHeadings;
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
            LocalizeHeadings();
        }

        private void LocaleChanged(UnityEngine.Localization.Locale locale) => LocalizeHeadings();

        private void OnDestroy()
        {
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
            if (language) language.OnLanguageChange -= LocalizeHeadings;
        }

        private void LocalizeHeadings()
        {
            if (controlsCaption) controlsCaption.text = CampaignText.Get("controls.title");
            foreach (var text in labels)
            {
                bool row = text.name == "TextTf" || text.name == "ValueTf";
                Type(text, row ? 50 : 60, !row);
            }
            foreach (var label in headings)
            {
                switch (label.transform.parent.name)
                {
                    case "main Settings Screen": label.text = CampaignText.Get("settings.heading.settings"); break;
                    case "Monitor Settings": label.text = CampaignText.Get("settings.heading.video"); break;
                    case "Game Settings": label.text = CampaignText.Get("settings.heading.visual-effects"); break;
                    case "Language & Audio Settings": label.text = CampaignText.Get("settings.heading.audio-and-language"); break;
                    default: continue;
                }
                Title(label, 64);
            }
        }

        // Localizers and the console settings controls refresh their own text and material.
        // Retain their localized fonts when the theme cannot render the current language.
        private void LateUpdate()
        {
            var body = CampaignText.Face(T.body);
            var heading = CampaignText.Face(T.heading);
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var text in labels)
            {
                if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text)) continue;
                bool row = text.name == "TextTf" || text.name == "ValueTf";
                var font = row ? body : heading;
                if (TinsTextStyle.Original(text) != font && (font == CampaignText.LocalizedFont || font.HasCharacters(text.text))) Type(text,row ? 50 : 60,!row);
                text.canvasRenderer.SetColor(Color.white);
                if (row)
                {
                    bool focused = selected && (text.transform.IsChildOf(selected.transform) ||
                        selected.transform.IsChildOf(text.transform.parent));
                    text.color = focused ? T.gold : text.name == "ValueTf" ? T.light : T.ink;
                }
                else
                {
                    text.alignment = TextAlignmentOptions.Center;
                    text.margin = Vector4.zero;
                    text.color = selected && text.transform.IsChildOf(selected.transform) ? T.gold : T.ink;
                }
            }
        }
    }
}
