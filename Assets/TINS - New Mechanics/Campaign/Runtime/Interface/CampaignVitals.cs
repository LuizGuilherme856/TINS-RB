using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // The player and the core have independent health. The lower left gauge is read-only.
    internal sealed class CampaignVitals : MonoBehaviour
    {
        private Health player;
        private BlueCrystalInventory inventory;
        private CampaignResourceCaches caches;
        private string resource;
        private float maximum;
        private Image gauge, heart;
        private TMP_Text wallet;
        private int souls = -1, collected = -1;
        private float lastHp;

        internal static void Create(TMP_Text title, TMP_Text objective, Health health, BlueCrystalInventory bag,
            CampaignResourceCaches loot, string material)
        {
            if (!title || !health) return;
            Type(title,29,true,T.light);
            Type(objective,21,true);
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
            var card = Layer(parent,"Vitalidade",Color.white);
            Place(card.rectTransform,Vector2.zero,96,40,160,42);
            Slice(card,T.inset,Color.white);
            var v = card.gameObject.AddComponent<CampaignVitals>();
            v.player = health;
            v.inventory = bag;
            v.caches = loot;
            v.resource = material;
            v.lastHp = v.maximum = Mathf.Max(1,health.GetCurrentHealth());
            v.heart = Layer(card.transform,"Vida",Color.white);
            Place(v.heart.rectTransform,Center,-55,0,28,24);
            Icon(v.heart,T.heart,Color.white);
            var bar = Layer(card.transform,"Reserva",T.space);
            Place(bar.rectTransform,Center,15,0,104,12);
            v.gauge = Layer(bar.transform,"Energia",T.light);
            Slice(v.gauge,T.fill,T.light);
            v.wallet = new GameObject("Recursos em campo",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            v.wallet.rectTransform.SetParent(parent,false);
            Place(v.wallet.rectTransform,Vector2.one,-126,-49,216,32);
            Type(v.wallet,22,true);
            Shadow(v.wallet);
            v.wallet.raycastTarget = false;
            v.wallet.alignment = TextAlignmentOptions.MidlineRight;
        }

        private void LateUpdate()
        {
            if (!player) return;
            float hp = player.GetCurrentHealth();
            if (hp != lastHp)
            {
                maximum = Mathf.Max(hp,maximum);
                gauge.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(hp/maximum),1);
                gauge.color = hp < maximum*.3f ? T.danger : T.light;
                heart.sprite = hp <= 0f ? T.heartEmpty : T.heart;
                lastHp = hp;
            }
            int amount = inventory ? inventory.Count : 0;
            int count = caches?.Collected ?? 0;
            if (amount == souls && count == collected) return;
            if (souls >= 0 && (amount > souls || count > collected)) Burst(wallet.rectTransform,true);
            souls = amount;
            collected = count;
            wallet.text = (count > 0 ? CampaignCatalog.ResourceIcon(resource) + count + "   " : "") +
                          (amount > 0 ? CampaignCatalog.ResourceIcon("almas") + amount : "");
        }
    }
}
