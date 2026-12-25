using TMPro;
using UnityEngine;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    internal sealed class AvenueHud
    {
        private readonly TMP_Text p1, p2, prompt;
        private readonly RectTransform root;
        private readonly string hostStats, guestStats;
        private float welcome = 5f;
        private static readonly Color Aqua = new(.41f, 1f, .93f);
        private static readonly Vector2 Bottom = new(.5f, 0f);
        private static readonly Color Panel = new(.055f, .04f, .105f, .9f);

        internal static AvenueHud Create(TMP_Text style) => new(style.transform.parent);

        private AvenueHud(Transform parent)
        {
            root = Layer(parent, "Avenue duo", Color.clear).rectTransform;
            var numbers = "    " + CampaignText.Get("avenue.coop.hp") + " {0}    " +
                CampaignText.Get("avenue.coop.ammo") + " {1}    " + CampaignCatalog.ResourceIcon("almas") + " {2}";
            hostStats = "P1" + numbers;
            guestStats = "P2" + numbers;
            p1 = Label(-186, 42, 360, Color.white);
            p2 = Label(186, 42, 360, Aqua);
            prompt = Label(0, 100, 575, Color.white);
            prompt.transform.parent.gameObject.SetActive(false);
        }

        private TMP_Text Label(float x, float y, float width, Color tint)
        {
            var panel = Layer(root, "Seat", Panel);
            Place(panel.rectTransform, Bottom, x, y, width, 46);
            var line = Layer(panel.transform, "Accent", tint);
            Place(line.rectTransform, new Vector2(0,.5f), 2, 0, 4, 46);
            var label = new GameObject("Readout", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(panel.transform, false);
            Stretch(label.rectTransform, 5f);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.spriteAsset = CampaignControls.Icons;
            Type(label, 20, true, tint);
            return label;
        }

        internal void Hide() => root.gameObject.SetActive(false);

        internal void Show(Health a, Health b, GunManager gun1, GunManager gun2, int carried1, int carried2,
            bool close, float rescue, bool waiting, bool extracting)
        {
            root.gameObject.SetActive(true);
            p1.SetText(hostStats, a.GetCurrentHealth(), gun1.Ammo?.Rounds ?? 0, carried1);
            p2.SetText(guestStats, b.GetCurrentHealth(), gun2.Ammo?.Rounds ?? 0, carried2);
            bool down = !a.IsAlive() || !b.IsAlive();
            welcome -= AvenueLink.Viewer ? Time.unscaledDeltaTime : Time.deltaTime;
            prompt.transform.parent.gameObject.SetActive(waiting || extracting || down || welcome > 0f);
            if (waiting) prompt.text = CampaignText.Get(AvenueLink.Viewer ? "ship.duo.host" :
                AvenueLink.Enabled ? "ship.duo.waiting" : "avenue.coop.connect");
            else if (extracting) prompt.text = CampaignText.Get("avenue.coop.beam");
            else if (down)
            {
                var helper = a.IsAlive() ? a : b;
                string who = a.IsAlive() ? "P2" : "P1";
                string key = CampaignControls.Prompt("Interact", helper.GetComponent<PlayerInputHandler>().CurrentPromptDevice);
                prompt.text = close ? CampaignText.Format("avenue.coop.revive", key, who) + $"    {Mathf.RoundToInt(rescue * 100)}%" :
                    CampaignText.Format("avenue.coop.approach", who);
            }
            else if (welcome > 0f) prompt.text = CampaignText.Get(welcome > 3f ? (AvenueLink.Enabled ? "ship.duo.connected" : "avenue.coop.title") : "avenue.coop.trial");
        }
    }
}
