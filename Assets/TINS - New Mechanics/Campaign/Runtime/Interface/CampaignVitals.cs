using TMPro;
using UnityEngine;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Show resources and the next tree heal without a second health gauge.
    internal sealed class CampaignVitals : MonoBehaviour
    {
        private CampaignResourceCaches caches;
        private string resource;
        private TMP_Text wallet;
        private UnityEngine.UI.Image plate;
        private int delivered = -1, earned = -1;
        private bool resolved;
        private int souls = -1, collected = -1;

        internal static void Create(TMP_Text title, TMP_Text objective,
            CampaignResourceCaches loot, string material)
        {
            if (!title) return;
            Type(title,29,true,T.light);
            Type(objective,23,true);
            Readout(objective);
            if (objective)
            {
                // Victory can contain the planet, result and two independent reward lines.
                var r = objective.rectTransform;
                float top = r.rect.yMax;
                r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,112);
                r.anchoredPosition += Vector2.up * (top - r.rect.yMax);
                objective.verticalAlignment = VerticalAlignmentOptions.Top;
            }
            Shadow(title);
            Shadow(objective);
            var parent = title.transform.parent;
            var wallet = new GameObject("Recursos em campo", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            wallet.rectTransform.SetParent(parent, false);
            var v = wallet.gameObject.AddComponent<CampaignVitals>();
            v.wallet = wallet;
            v.caches = loot;
            v.resource = material;
            Place(v.wallet.rectTransform,Vector2.one,-207,-83,358,98);
            Type(v.wallet,21,true);
            Readout(v.wallet);
            Shadow(v.wallet);
            v.wallet.raycastTarget = false;
            v.wallet.alignment = TextAlignmentOptions.MidlineRight;
        }

        private void LateUpdate()
        {
            int count = caches?.Collected ?? 0;
            var mission = CampaignMissionRuntime.Active;
            if (!mission) return;
            int amount = mission.CarriedSouls;
            int total = mission.SoulsCollected;
            if (amount == souls && count == collected && delivered == mission.SoulsDelivered &&
                earned == total && resolved == mission.IsResolved) return;
            resolved = mission.IsResolved;
            delivered = mission.SoulsDelivered;
            earned = total;
            if (souls >= 0 && (amount > souls || count > collected)) Burst(wallet.rectTransform,true);
            souls = amount;
            collected = count;
            wallet.text = (count > 0 ? CampaignCatalog.ResourceIcon(resource) + count + "    " : "") +
                CampaignCatalog.ResourceIcon("almas") + CampaignText.Format("hud.souls", earned, amount, delivered) +
                (resolved || mission.SoulsPerHeal <= 0 ? "" : "\n" + CampaignText.Format("hud.heal", mission.SoulsPerHeal - mission.UntilNextHeal, mission.SoulsPerHeal));
            plate = Backplate(wallet, plate);
        }
    }
}
