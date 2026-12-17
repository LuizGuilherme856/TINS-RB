using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CampaignResourceTooltip : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private TMP_Text source;
        private CampaignCatalog catalog;
        private TMP_Text tooltip;
        private RectTransform box;

        internal static void Attach(TMP_Text label, CampaignCatalog data)
        {
            if (label == null || label.TryGetComponent<CampaignResourceTooltip>(out _)) return;
            var component = label.gameObject.AddComponent<CampaignResourceTooltip>();
            component.source = label;
            component.catalog = data;
            label.raycastTarget = true;
        }

        public void OnPointerEnter(PointerEventData data) => OnPointerMove(data);

        public void OnPointerExit(PointerEventData data) => Hide();

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (box != null) Destroy(box.gameObject);
        }

        public void OnPointerMove(PointerEventData data)
        {
            if (!source.isActiveAndEnabled)
            {
                Hide();
                return;
            }
            Vector2 cursor = data.position;
            Camera eventCamera = data.enterEventCamera;
            int index = TMP_TextUtilities.FindIntersectingLink(source, cursor, eventCamera);
            if (index < 0)
            {
                if (box != null) box.gameObject.SetActive(false);
                return;
            }

            string id = source.textInfo.linkInfo[index].GetLinkID();
            string name = id == "almas" ? "Almas" :
                Array.Find(catalog?.planets ?? Array.Empty<CampaignPlanet>(), planet => planet != null && planet.rewardResourceId == id)?.rewardResourceName ?? id;
            if (box == null) Build();
            tooltip.text = !CampaignText.English ? name : id switch
            {
                "almas" => "Souls", "ether" => "Ether", "cristal-frio" => "Cold Crystal",
                "poeira-solar" => "Stardust", "nucleo-rubro" => "Crimson Core",
                "fragmento-umbral" => "Umbral Shard", _ => name
            };
            RectTransform root = (RectTransform)box.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, cursor, eventCamera, out Vector2 position);
            float gap = UIChrome.T.margin;
            position += new Vector2(12f, 18f);
            if (position.y + box.rect.height > root.rect.yMax - gap)
                position.y -= box.rect.height + 36f;
            box.localPosition = new Vector2(Mathf.Clamp(position.x, root.rect.xMin + gap, root.rect.xMax - box.rect.width - gap),
                Mathf.Clamp(position.y, root.rect.yMin + gap, root.rect.yMax - box.rect.height - gap));
            box.gameObject.SetActive(true);
        }

        private void Hide()
        {
            if (box != null) box.gameObject.SetActive(false);
        }

        private void Build()
        {
            var background = new GameObject("Nome do recurso", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            background.color = new Color32(24, 17, 36, 246);
            background.raycastTarget = false;
            box = background.rectTransform;
            box.SetParent(source.canvas.rootCanvas.transform, false);
            box.pivot = Vector2.zero;
            box.sizeDelta = new Vector2(162f, 34f);
            tooltip = new GameObject("Nome", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            tooltip.rectTransform.SetParent(box, false);
            tooltip.rectTransform.anchorMin = Vector2.zero;
            tooltip.rectTransform.anchorMax = Vector2.one;
            tooltip.rectTransform.offsetMin = Vector2.zero;
            tooltip.rectTransform.offsetMax = Vector2.zero;
            tooltip.font = source.font;
            tooltip.fontSize = 19f;
            tooltip.alignment = TextAlignmentOptions.Center;
            tooltip.raycastTarget = false;
            UIChrome.Slice(background,UIChrome.T.inset,Color.white);
            UIChrome.Type(tooltip,20,true);
            UIChrome.Enter(box.gameObject);
        }
    }
}
