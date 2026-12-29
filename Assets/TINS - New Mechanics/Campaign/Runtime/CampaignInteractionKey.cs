using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CampaignInteractionKey : MonoBehaviour
    {
        private int revision = -1;

        private void OnEnable() => LateUpdate();

        private void LateUpdate()
        {
            if (revision == CampaignControls.Revision) return;
            revision = CampaignControls.Revision;
            var label = GetComponentInChildren<TMP_Text>(true);
            label.spriteAsset = CampaignControls.Icons;
            string value = CampaignControls.Prompt("Interact", CampaignControls.DeviceType);
            bool icon = value.StartsWith("<sprite");
            GetComponent<Image>().color = icon ? Color.clear : Color.white;
            label.rectTransform.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x, icon ? -3f : 0f);
            label.text = icon ? "<size=135%>" + value + "</size>" : value;
            float width = icon || value.Length < 3 ? 38 : 70;
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 4);
        }
    }
}
