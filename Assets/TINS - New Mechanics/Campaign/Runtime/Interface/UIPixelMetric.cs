using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    [DisallowMultipleComponent]
    internal sealed class UIPixelMetric : MonoBehaviour
    {
        private Image image;
        private bool native;
        private int iconScale = 1;
        private int w, h;
        private bool dirty;
        private Canvas root;
        private float lastScale;
        private int lastPixel;

        internal static float Unit(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>(true);
            if (!canvas) return 2f;
            var root = canvas.rootCanvas;
            // Camera-space canvases have an additional world transform. Cancel it out.
            float scale = root.scaleFactor * Mathf.Abs(rect.lossyScale.x / root.transform.lossyScale.x);
            return scale > 0f ? CampaignUITheme.Current.Pixel / scale : 2f;
        }

        internal void Bind(Image target, bool fixedSize, int multiplier = 1)
        {
            image = target;
            native = fixedSize;
            iconScale = Mathf.Max(1, multiplier);
            Refresh();
        }

        private void OnEnable() => dirty = true;
        private void OnRectTransformDimensionsChange() => dirty = true;

        private void LateUpdate()
        {
            // CanvasScaler can settle a frame after the Game View changes size.
            if (dirty || !root || w != Screen.width || h != Screen.height ||
                !Mathf.Approximately(root.scaleFactor,lastScale) || lastPixel != CampaignUITheme.Current.Pixel)
                Refresh();
        }

        private void Refresh()
        {
            if (!image || !image.sprite || !isActiveAndEnabled) return;
            if (!image.canvas) return;
            root = image.canvas.rootCanvas;
            lastScale = root.scaleFactor;
            lastPixel = CampaignUITheme.Current.Pixel;
            float unit = Unit(image.rectTransform);
            if (native)
            {
                var size = image.sprite.rect.size * unit * iconScale;
                var r = image.rectTransform;
                if (!Mathf.Approximately(r.rect.width, size.x)) r.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
                if (!Mathf.Approximately(r.rect.height, size.y)) r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
            }
            else
            {
                if (image.sprite == CampaignUITheme.Current.divider)
                {
                    var rect = image.rectTransform;
                    float height = image.sprite.rect.height * unit;
                    if (!Mathf.Approximately(rect.rect.height,height))
                        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
                }
                if (image.sprite == CampaignUITheme.Current.key)
                    CampaignPrompt.FitKey(image.rectTransform, unit);
                if (TryGetComponent<UIActionSkin>(out var action)) action.AlignLabel(unit);
                float multiplier = image.canvas.referencePixelsPerUnit / (unit * image.sprite.pixelsPerUnit);
                if (!Mathf.Approximately(image.pixelsPerUnitMultiplier, multiplier))
                    image.pixelsPerUnitMultiplier = multiplier;
            }
            w = Screen.width;
            h = Screen.height;
            dirty = false;
        }
    }
}
