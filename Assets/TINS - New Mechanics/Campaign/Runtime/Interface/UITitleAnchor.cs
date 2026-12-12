using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class UITitleAnchor : MonoBehaviour
    {
        private void OnRectTransformDimensionsChange()
        {
            if (transform.parent is not RectTransform root || root.rect.width <= 0 || root.rect.height <= 0) return;
            var r = (RectTransform)transform;
            var margin = CampaignUITheme.Current.margin * UIPixelMetric.Unit(r);
            float dx = Mathf.Max(0f, (root.rect.width - root.rect.height * (16f/9f)) * .5f);
            r.anchoredPosition = new Vector2(dx * .48f, Mathf.Max(0,margin + r.rect.height / 2 - root.rect.height * r.anchorMin.y));
        }

        private void OnEnable() => OnRectTransformDimensionsChange();
    }
}
