using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal static class CampaignMenuStyle
    {
        internal static void Apply(Button play, bool title)
        {
            var surface = (RectTransform)play.transform.parent;
            var frame = (RectTransform)surface.parent;
            frame.GetComponent<Image>().color = Color.clear;
            var body = surface.GetComponent<Image>();
            // The title prefab previously scaled its entire menu down, including text.
            frame.localScale = Vector3.one;
            surface.Find("Game Title").gameObject.SetActive(false);
            if (title)
            {
                Place(frame, Center, 0, 0, 386, 410);
                Stretch(surface);
                body.enabled = false;
                surface.Find("Accent").gameObject.SetActive(false);
                frame.gameObject.AddComponent<UITitleAnchor>().Bind(surface, (RectTransform)surface.Find("Credits link"));
                return;
            }
            float shift = CampaignDev.Available ? 30 : 0;
            Place(frame, Center, 0, 0, 470, 328 + 2 * shift);
            Stretch(surface);
            Panel(body);
            var rule = surface.Find("Accent").GetComponent<Image>();
            Place(rule.rectTransform,Center,0,125 + shift,310,8);
            Rule(rule);
            var crest = Layer(surface, "Órbita", Color.white);
            Place(crest.rectTransform,Center,0,125 + shift,56,20);
            Icon(crest, T.crest, Color.white);

            foreach (var b in surface.GetComponentsInChildren<Button>(true))
            {
                float x = 0, y = 84, w = 382, h = 52;
                if (b != play)
                {
                    y = -38; h = 48; w = 184;
                    switch (b.name)
                    {
                        case "Ship settings": y = 22; w = 382; break;
                        case "Dev Menu": y = -157; w = 382; break;
                        case "Missions": x = -99; break;
                        case "Ship achievements": x = 99; break;
                        case "Return to Title": x = -99; y = -97; break;
                        case "Quit": x = 99; y = -97; break;
                    }
                }
                Place((RectTransform)b.transform,Center,x,y + shift,w,h);
                Stretch(b.GetComponentInChildren<TMP_Text>(true).rectTransform, 4);
                Action(b,b == play);
                // Keep the two columns at the same reading size, even for short labels like "Sair".
                if (b != play && w < 200)
                    b.GetComponentInChildren<TMP_Text>(true).fontSizeMax = T.buttonSize * 2;
            }
        }

        internal static void NavigationGrid(Button top, Button settings, Button left, Button right, Button lowerLeft, Button lowerRight, Button dev)
        {
            // A wide top row makes automatic navigation skip the two middle columns.
            static void Links(Button button, Button up, Button down, Button prev, Button next)
            {
                if (!button) return;
                button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                    selectOnLeft = prev, selectOnRight = next
                };
            }
            Links(top,null,settings,null,null);
            Links(settings,top,left ?? right,null,null);
            Links(left,settings,lowerLeft ?? lowerRight,null,right);
            Links(right,settings,lowerRight ?? lowerLeft,left,null);
            Links(lowerLeft,left ?? right,dev,null,lowerRight);
            Links(lowerRight,right ?? left,dev,lowerLeft,null);
            Links(dev,lowerLeft,top,null,null);
        }

        internal static void TitleOptions(Button play, Button achievements, Button settings, Button reset, Button credits, Button quit, TMP_Text warning)
        {
            var rows = new[] { play, achievements, settings, reset, quit, credits };
            Button previous = null;
            int index = 0;
            foreach (var button in rows)
            {
                if (!button || !button.gameObject.activeSelf) continue;
                if (button != credits)
                {
                    Place((RectTransform)button.transform, Center, 0, 23 - index * 83, 322, 64);
                    var label = button.GetComponentInChildren<TMP_Text>(true);
                    Stretch(label.rectTransform, 4);
                    Action(button, button == play);
                    Type(label, button == play ? 36 : 31, true);
                    TinsTextStyle.Fit(label, 14, button == play ? 36 : 28);
                    index++;
                }
                button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = previous };
                if (previous)
                {
                    var nav = previous.navigation;
                    nav.selectOnDown = button;
                    previous.navigation = nav;
                }
                previous = button;
            }
            Type(warning, 23, false, T.danger, TextRole.Action);
            warning.textWrappingMode = TextWrappingModes.Normal;
            Place(warning.rectTransform, Center, 0, -152, 400, 68);
            if (reset.TryGetComponent<UIActionSkin>(out var skin))
                skin.Accent(warning.gameObject.activeSelf ? T.danger : null);
        }
    }
}
