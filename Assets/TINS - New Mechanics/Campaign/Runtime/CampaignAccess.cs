using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    internal static class CampaignAccess
    {
        private const string Prefix = "TINS.access.";
        internal static bool AutoAim { get; private set; }
        internal static bool PadLaser { get; private set; } = true;
        private static int shake, contrast, reduce, larger;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Load()
        {
            AutoAim = PlayerPrefs.GetInt(Prefix + "autoAim") != 0;
            PadLaser = PlayerPrefs.GetInt(Prefix + "laser", 1) != 0;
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
            var view = CampaignPanel.Open(CampaignText.Get("access.title"), height: 642);
            if (!view) return;
            TMP_Text vibration = null, light = null, colors = null, letters = null, laser = null, aim = null;
            aim = view.Choice("", 158, () => { AutoAim = !AutoAim; Refresh(true); });
            vibration = view.Choice("", 97, () => { shake = (shake + 4) % 5; Refresh(true); });
            light = view.Choice("", 36, () => { reduce = 1 - reduce; Refresh(true); });
            colors = view.Choice("", -25, () => { contrast = 1 - contrast; Refresh(true); });
            letters = view.Choice("", -86, () => { larger = 1 - larger; Refresh(true); });

            laser = view.Choice("", -147, () => { PadLaser = !PadLaser; Refresh(true); });
            view.Choice(CampaignText.Get("options.back"), -215, view.Close, primary: true);
            Refresh(false);

            void Set(TMP_Text label, string key, string value)
            {
                label.text = CampaignText.Get("access." + key) + "   ·   " + value;
                UIChrome.Type(label, 23, true);
            }
            string Switch(int bit) => CampaignText.Get(bit != 0 ? "options.on" : "options.off");
            void Refresh(bool save)
            {
                Set(aim, "autoAim", Switch(AutoAim ? 1 : 0));
                Set(vibration, "shake", (shake * 25) + "%");
                Set(light, "reduce", Switch(reduce));
                Set(colors, "contrast", Switch(contrast));
                Set(letters, "larger", Switch(larger));
                laser.text = "Laser · " + Switch(PadLaser ? 1 : 0);
                if (!save) return;
                PlayerPrefs.SetInt(Prefix + "autoAim", AutoAim ? 1 : 0);
                PlayerPrefs.SetInt(Prefix + "laser", PadLaser ? 1 : 0);
                PlayerPrefs.SetInt(Prefix + "shake", shake);
                PlayerPrefs.SetInt(Prefix + "reduce", reduce);
                PlayerPrefs.SetInt(Prefix + "contrast", contrast);
                PlayerPrefs.SetInt(Prefix + "larger", larger);
                PlayerPrefs.Save();
            }
        }
    }
}
