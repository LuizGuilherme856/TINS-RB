using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    internal static class CampaignAccess
    {
        private const string Prefix = "TINS.access.";
        private static int shake, contrast, reduce, larger;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Load()
        {
            shake = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "shake", 4), 0, 4);
            contrast = PlayerPrefs.GetInt(Prefix + "contrast");
            reduce = PlayerPrefs.GetInt(Prefix + "reduce");
            larger = PlayerPrefs.GetInt(Prefix + "larger");
        }

        internal static float Shake => shake * .25f;
        internal static float Flash => reduce != 0 ? .28f : 1f;
        internal static bool Contrast => contrast != 0;
        internal static bool Larger => larger != 0;

        internal static void Open()
        {
            var view = CampaignPanel.Open(CampaignText.Get("access.title"));
            if (!view) return;
            TMP_Text vibration = null, light = null, colors = null, letters = null;
            vibration = view.Choice("", 97, () => { shake = (shake + 4) % 5; Refresh(true); });
            light = view.Choice("", 36, () => { reduce = 1 - reduce; Refresh(true); });
            colors = view.Choice("", -25, () => { contrast = 1 - contrast; Refresh(true); });
            letters = view.Choice("", -86, () => { larger = 1 - larger; Refresh(true); });
            view.Choice(CampaignText.Get("options.back"), -171, view.Close, primary: true);
            Refresh(false);

            void Set(TMP_Text label, string key, string value)
            {
                label.text = CampaignText.Get("access." + key) + "   ·   " + value;
                UIChrome.Type(label, 23, true);
            }
            string Switch(int bit) => CampaignText.Get(bit != 0 ? "options.on" : "options.off");
            void Refresh(bool save)
            {
                Set(vibration, "shake", (shake * 25) + "%");
                Set(light, "reduce", Switch(reduce));
                Set(colors, "contrast", Switch(contrast));
                Set(letters, "larger", Switch(larger));
                if (!save) return;
                PlayerPrefs.SetInt(Prefix + "shake", shake);
                PlayerPrefs.SetInt(Prefix + "reduce", reduce);
                PlayerPrefs.SetInt(Prefix + "contrast", contrast);
                PlayerPrefs.SetInt(Prefix + "larger", larger);
                PlayerPrefs.Save();
            }
        }
    }
}
