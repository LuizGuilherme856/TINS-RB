using UnityEngine;

namespace TINS.Campaign
{
    [RequireComponent(typeof(CanvasGroup)), DisallowMultipleComponent]
    internal sealed class UIPanelFade : MonoBehaviour
    {
        private CanvasGroup group;
        private float t;

        private void OnEnable()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            t = 0f;
        }

        private void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Clamp01(t + Time.unscaledDeltaTime / CampaignUITheme.Current.transition);
            group.alpha = Mathf.SmoothStep(0f, 1f, t);
        }

        private void OnDisable()
        {
            if (group) group.alpha = 1f;
        }
    }
}