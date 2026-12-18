using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class UITitleAnchor : MonoBehaviour
    {
        private RawImage logo;
        private RectTransform credit;
        private float elapsed;
        private int frame = -1;

        internal void Bind(RectTransform surface, RectTransform link)
        {
            credit = link;
            logo = new GameObject("There's No Sun", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            logo.rectTransform.SetParent(surface, false);
            UIChrome.Place(logo.rectTransform, UIChrome.Center, -6, 220, 552, 276);
            logo.raycastTarget = false;
            logo.texture = Resources.Load<Texture2D>("TitlePulse");
            OnRectTransformDimensionsChange();
            Update();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (transform.parent is not RectTransform root || !credit) return;
            // Fit to the same 16:9 area as Vigilia, including pillarboxing.
            var scale = Mathf.Min(root.rect.width / 1536f, root.rect.height / 864f);
            if (scale <= 0f) return;
            var rect = (RectTransform)transform;
            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = new Vector2(-484f * scale, 0);
            credit.anchoredPosition = new Vector2(root.rect.width / (2 * scale) + 484f - 176f,
                -root.rect.height / (2 * scale) + 34f);
        }

        private void Update()
        {
            if (!logo || !logo.isActiveAndEnabled) return;
            elapsed = (elapsed + Time.unscaledDeltaTime) % 1.6f;
            int next = Mathf.FloorToInt(elapsed / .08f);
            if (next == frame) return;
            frame = next;
            logo.uvRect = new Rect(frame % 5 * .2f, (3 - frame / 5) * .25f, .2f, .25f);
        }
    }
}
