using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CampaignUnlockGlint : MaskableGraphic
    {
        private float progress;
        private bool sparks;

        internal void Draw(float value, bool purchased)
        {
            progress = value;
            sparks = purchased;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (progress <= 0f || progress >= 1f) return;
            Rect area = rectTransform.rect;
            float width = area.width * (1f - Mathf.SmoothStep(0f, 1f, progress));
            // Two retreating corners leave the icon visible through a diagonal slit.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 corner = area.center + new Vector2(-side, side) * area.width * .5f;
                int index = mesh.currentVertCount;
                mesh.AddVert(corner, Color.white, Vector2.zero);
                mesh.AddVert(corner + Vector2.right * (side * width), Color.white, Vector2.zero);
                mesh.AddVert(corner - Vector2.up * (side * width), Color.white, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
            }
            if (!sparks) return;
            for (int i = 0; i < 22; i++)
            {
                float angle = i * 2.4f;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 center = area.center + direction * (area.width * (.42f + progress * (.32f + i % 4 * .09f)));
                float radius = (2f + i % 3) * (1f - progress);
                int index = mesh.currentVertCount;
                mesh.AddVert(center + Vector2.left * radius, Color.white, Vector2.zero);
                mesh.AddVert(center + Vector2.up * radius, Color.white, Vector2.zero);
                mesh.AddVert(center + Vector2.right * radius, Color.white, Vector2.zero);
                mesh.AddVert(center + Vector2.down * radius, Color.white, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index, index + 2, index + 3);
            }
        }
    }
}
