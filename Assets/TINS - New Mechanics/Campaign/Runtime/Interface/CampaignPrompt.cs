using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal static class CampaignPrompt
    {
        internal static Image Key(Transform parent, string glyph, float x, float y)
        {
            var key = Layer(parent,"Tecla " + glyph,Color.white);
            Place(key.rectTransform,Center,x,y,38,36);
            Slice(key,T.key,Color.white);
            Label(key.transform,glyph,0,2,32,30);
            return key;
        }

        internal static Image Station(TMP_Text owner, string station, Sprite device)
        {
            var card = Layer(owner.canvas.rootCanvas.transform,"Estação",Color.white);
            Place(card.rectTransform,new Vector2(.5f,0),0,64,302,62);
            Slice(card,T.inset,Color.white);
            Label(card.transform,station,24,0,230,48);
            if (device != null)
            {
                var glyph = Layer(card.transform,"Controle",Color.white);
                Place(glyph.rectTransform,Center,-112,0,38,38);
                glyph.preserveAspect = true;
                glyph.sprite = device;
            }
            else Key(card.transform,"F",-112,0);
            Enter(card.gameObject);
            return card;
        }

        internal static void Cache(TMP_Text prompt)
        {
            prompt.text = "ABRIR CACHE";
            prompt.margin = new Vector4(38,0,0,0);
            Type(prompt,23,true);
            Key(prompt.transform,"F",-78,0);
            Shadow(prompt);
            Enter(prompt.gameObject);
        }

        private static void Label(Transform parent,string text,float x,float y,float w,float h)
        {
            var label = new GameObject("Identificação",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent,false);
            Place(label.rectTransform,Center,x,y,w,h);
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            Type(label,24,true);
            label.text = text;
        }
    }
}