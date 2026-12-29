using TMPro;
using UnityEngine;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Only the carried balance is needed while fighting.
    internal sealed class CampaignVitals : MonoBehaviour
    {
        private CampaignResourceCaches caches;
        private string resource;
        private TMP_Text wallet;
        private System.Action<string> setBalance;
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
            Place(wallet.rectTransform,Vector2.one,-150,-58,238,48);
            Type(wallet,28);
            wallet.raycastTarget = false;
            wallet.alignment = TextAlignmentOptions.MidlineRight;
            var display = PixelText(wallet);
            var v = wallet.gameObject.AddComponent<CampaignVitals>();
            v.wallet = wallet;
            v.caches = loot;
            v.resource = material;
            v.setBalance = display;
        }

        private void LateUpdate()
        {
            int count = caches?.Collected ?? 0;
            var mission = CampaignMissionRuntime.Active;
            if (!mission) return;
            int amount = mission.CarriedSouls;
            if (amount == souls && count == collected) return;
            if (souls >= 0 && (amount > souls || count > collected)) Burst(wallet.rectTransform,true);
            souls = amount;
            collected = count;
            setBalance((count > 0 ? CampaignCatalog.ResourceIcon(resource) + count + "    " : "") +
                CampaignCatalog.ResourceIcon("almas") + amount);
        }
    }
}
