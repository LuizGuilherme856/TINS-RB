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
            Label(key.transform,glyph,0,0,32,30);
            Slice(key,T.key,Color.white);
            return key;
        }

        internal static void FitKey(RectTransform key, float unit)
        {
            var label = key.GetComponentInChildren<TMP_Text>();
            if (!label) return;
            // The bottom eight source pixels are the side of the key, below the printable face.
            float depth = Mathf.Min(8f * unit, key.rect.height * 2f / 3f);
            float size = Mathf.Min(24f, (key.rect.height - depth) * 1.35f);
            label.fontSizeMin = Mathf.Min(size, 14f);
            label.fontSizeMax = size;
            label.rectTransform.anchoredPosition = Vector2.up * (depth * .5f);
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
            else Key(card.transform,"E",-112,0);
            Enter(card.gameObject);
            return card;
        }

        internal static void Cache(TMP_Text prompt)
        {
            prompt.text = CampaignText.Pick("ABRIR DEPÓSITO", "OPEN CACHE");
            prompt.margin = new Vector4(38,0,0,0);
            Type(prompt,23,true);
            Key(prompt.transform,"E",-100,0);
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