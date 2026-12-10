using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    [ExecuteAlways]
    public sealed class CampaignSkillTreeConnectionView : MaskableGraphic
    {
        [SerializeField] private CampaignSkillTreeNodeView from;
        [SerializeField] private CampaignSkillTreeNodeView to;
        [SerializeField, Min(1f)] private float thickness = 4f;

        public void RefreshVisibility()
        {
            if (from == null || to == null) return;
            gameObject.SetActive(from.gameObject.activeSelf && to.gameObject.activeSelf);
            color = to.IsPurchased ? new Color32(104, 193, 171, 255) : new Color32(119, 70, 103, 255);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (from == null || to == null) return;
            Vector2 start = rectTransform.InverseTransformPoint(from.ConnectionPointToward(to.transform.position));
            Vector2 end = rectTransform.InverseTransformPoint(to.ConnectionPointToward(from.transform.position));
            Vector2 control = start + Vector2.Scale(end - start, new Vector2(.3f, .7f));
            float halfWidth = thickness * .5f;
            AddCurve(vertexHelper, start, control, end, halfWidth * 1.65f, new Color32(42, 22, 48, 255));
            AddCurve(vertexHelper, start, control, end, halfWidth, color);
        }

        private static void AddCurve(VertexHelper mesh, Vector2 start, Vector2 control, Vector2 end,
            float halfWidth, Color tint)
        {
            const int segments = 8;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector2 first = Vector2.Lerp(start, control, t);
                Vector2 second = Vector2.Lerp(control, end, t);
                Vector2 point = Vector2.Lerp(first, second, t);
                Vector2 tangent = (second - first).normalized;
                Vector2 normal = new Vector2(-tangent.y, tangent.x) * halfWidth;

                int index = mesh.currentVertCount;
                mesh.AddVert(point - normal, tint, Vector2.zero);
                mesh.AddVert(point + normal, tint, Vector2.zero);
                if (i == 0) continue;
                mesh.AddTriangle(index - 2, index - 1, index);
                mesh.AddTriangle(index, index - 1, index + 1);
            }
        }

        public void Configure(CampaignSkillTreeNodeView start, CampaignSkillTreeNodeView end)
        {
            from = start;
            to = end;
            raycastTarget = false;
            color = new Color(.50f, .06f, .20f, .75f);
            SetVerticesDirty();
        }

        private void Update()
        {
            if (!Application.isPlaying) SetVerticesDirty();
        }
    }
}
