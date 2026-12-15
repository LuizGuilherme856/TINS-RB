using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // The digital frame is transparent outside its upper-right and lower-left bevels.
    [AddComponentMenu("")]
    internal sealed class UISpeechBackground : Image
    {
        private float cut;

        private void LateUpdate()
        {
            float next = CampaignUITheme.Current.speechCornerPixels * UIPixelMetric.Unit(rectTransform);
            if (Mathf.Approximately(next, cut)) return;
            cut = next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            var r = GetPixelAdjustedRect();
            float d = Mathf.Clamp(cut, 0f, Mathf.Min(r.width, r.height));
            mesh.Clear();
            mesh.AddVert(new Vector3(r.xMin, r.yMin + d), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin, r.yMax), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax - d, r.yMax), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax, r.yMax - d), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMax, r.yMin), color, Vector2.zero);
            mesh.AddVert(new Vector3(r.xMin + d, r.yMin), color, Vector2.zero);
            for (int i = 1; i < 5; ++i) mesh.AddTriangle(0, i, i + 1);
        }
    }
}
