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
            if (title)
            {
                Place(frame, new Vector2(.165f,.304f),0,0,386,410);
                frame.gameObject.AddComponent<UITitleAnchor>();
            }
            else Place(frame, Center, 0, 0, 404, 416);
            Stretch(surface);
            Panel(body);
            var logo = surface.Find("Game Title").GetComponent<TMP_Text>();
            logo.font = T.display;
            logo.fontSharedMaterial = T.display.material;
            logo.color = T.ink;
            Place(logo.rectTransform,Center,0,107,338,138);
            logo.enableAutoSizing = true;
            logo.fontSizeMin = 45;
            logo.fontSizeMax = 61;
            var rule = surface.Find("Accent").GetComponent<Image>();
            Place(rule.rectTransform,Center,0,30,310,8);
            Rule(rule);
            var crest = Layer(surface, "Órbita", Color.white);
            Place(crest.rectTransform,Center,0,30,56,20);
            Icon(crest, T.crest, Color.white);

            foreach (var b in surface.GetComponentsInChildren<Button>(true))
            {
                float x = 0, y = -12, w = 316, h = 52;
                if (b != play)
                {
                    y = -75; h = 48; w = 152;
                    switch (b.name)
                    {
                        case "Missions": w = 316; break;
                        case "Return to Title": x = -82; y = -134; break;
                        case "Quit": x = title ? 0 : 82; y = -134; break;
                    }
                }
                Place((RectTransform)b.transform,Center,x,y,w,h);
                Stretch(b.GetComponentInChildren<TMP_Text>(true).rectTransform, 4);
                Action(b,b == play);
                // Keep the two columns at the same reading size, even for short labels like "Sair".
                if (b != play && w < 200)
                    b.GetComponentInChildren<TMP_Text>(true).fontSizeMax = T.buttonSize * 2;
            }
        }

        internal static void NavigationGrid(Button top, Button left, Button right, Button lowerLeft, Button lowerRight)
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
            Links(top,null,left ?? right,null,null);
            Links(left,top,lowerLeft ?? lowerRight,null,right);
            Links(right,top,lowerRight ?? lowerLeft,left,null);
            Links(lowerLeft,left ?? right,null,null,lowerRight);
            Links(lowerRight,right ?? left,null,lowerLeft,null);
        }

        internal static void TitleOptions(Button settings, Button reset, Button credits, Button quit, TMP_Text warning, bool confirm, bool saved)
        {
            Place((RectTransform)settings.transform,Center,saved ? -82 : 0,-75,saved ? 152 : 316,48);
            Place((RectTransform)reset.transform,Center,confirm ? 0 : 82,-75,confirm ? 316 : 152,48);
            Place((RectTransform)credits.transform,Center,quit ? -82 : 0,-134,quit ? 152 : 316,48);
            if (quit) Place((RectTransform)quit.transform,Center,82,-134,152,48);
            Type(warning,21,false,T.danger);
            warning.textWrappingMode = TextWrappingModes.Normal;
            Place(warning.rectTransform, Center,0,-139,316,58);
            reset.GetComponent<UIActionSkin>().Accent(confirm ? T.danger : T.secondary);
        }
    }
}
