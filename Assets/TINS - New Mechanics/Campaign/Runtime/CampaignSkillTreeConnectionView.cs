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
        private float progress = 1f;
        internal CampaignSkillTreeNodeView Source => from;
        internal CampaignSkillTreeNodeView Destination => to;

        internal void DrawUntil(float fraction)
        {
            if (progress == fraction) return;
            progress = fraction;
            SetVerticesDirty();
        }

        public override Texture mainTexture => Application.isPlaying && UIChrome.T && UIChrome.T.connectorHorizontal
            ? UIChrome.T.connectorHorizontal.texture : base.mainTexture;

        public void RefreshVisibility()
        {
            if (from == null || to == null) return;
            gameObject.SetActive(from.gameObject.activeSelf && to.gameObject.activeSelf);
            color = to.IsPurchased ? UIChrome.T.light : from.IsPurchased ? UIChrome.T.violet : UIChrome.T.muted;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (from == null || to == null || progress <= 0f) return;
            Vector2 start = rectTransform.InverseTransformPoint(from.ConnectionPointToward(to.transform.position));
            Vector2 end = rectTransform.InverseTransformPoint(to.ConnectionPointToward(from.transform.position));
            if (from.SkillId == CampaignProfile.FlashSkillId)
            {
                DrawBranch(vertexHelper, start, end, thickness * .825f, new Color32(42, 22, 48, 255));
                DrawBranch(vertexHelper, start, end, thickness * .5f, color);
                return;
            }
            Vector2 control = start + Vector2.Scale(end - start, new Vector2(.3f, .7f));
            if (from.SkillId == "speed" && (to.SkillId == "solar-vigor" || to.SkillId == "crystal-magnet"))
            {
                // Leave the feather itself, clear of its rank and the horizontal Flash trunk.
                var feather = (RectTransform)from.transform;
                bool outer = to.SkillId == "crystal-magnet";
                float port = outer ? .42f : .27f;
                start = rectTransform.InverseTransformPoint(feather.TransformPoint(
                    new Vector2(-port * feather.rect.width, (port - .5f) * feather.rect.height)));
                control = new Vector2(Mathf.Lerp(start.x, end.x, outer ? .74f : .54f),
                    Mathf.Lerp(start.y, end.y, outer ? .16f : .6f));
            }
            float halfWidth = thickness * .5f;
            AddCurve(vertexHelper, start, control, end, halfWidth * 1.65f, new Color32(42, 22, 48, 255));
            AddCurve(vertexHelper, start, control, end, halfWidth, color);
        }

        private void DrawBranch(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color tint)
        {
            float remaining;
            if (to.SkillId == "flash-capacity")
            {
                // Leave the lower edge of the Flash diamond and skirt its name and rank.
                var node = (RectTransform)from.transform;
                Vector2 port = rectTransform.InverseTransformPoint(node.TransformPoint(
                    new Vector2(-node.rect.width * .25f, -node.rect.height * .25f)));
                Vector2 outside = rectTransform.InverseTransformPoint(node.TransformPoint(new Vector2(-92f, 0f)));
                float bend = start.y;
                float length = Mathf.Abs(port.x - outside.x) + Mathf.Abs(outside.x - end.x) + Mathf.Abs(port.y - end.y);
                remaining = length * progress;
                Segment(port, new Vector2(outside.x, port.y));
                Segment(new Vector2(outside.x, port.y), new Vector2(outside.x, bend));
                Segment(new Vector2(outside.x, bend), new Vector2(end.x, bend));
                Segment(new Vector2(end.x, bend), end);
                return;
            }
            Vector2 delta = end - start;
            Vector2 half = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
                ? new Vector2(delta.x * .5f, 0f) : new Vector2(0f, delta.y * .5f);
            remaining = (Mathf.Abs(delta.x) + Mathf.Abs(delta.y)) * progress;
            Segment(start, start + half);
            Segment(start + half, end - half);
            Segment(end - half, end);

            void Segment(Vector2 a, Vector2 b)
            {
                if (remaining <= 0f || a == b) return;
                Vector2 tip = Vector2.MoveTowards(a, b, remaining);
                AddCurve(mesh, a, (a + tip) * .5f, tip, width, tint);
                remaining -= Vector2.Distance(a, b);
            }
        }

        private static void AddCurve(VertexHelper mesh, Vector2 start, Vector2 control, Vector2 end,
            float halfWidth, Color tint)
        {
            // The pack's connector is a two-pixel band in the middle of a 16px sheet.
            // Restart UVs at each tile boundary while keeping a smooth curve under zoom.
            int tiles = Mathf.Max(1,Mathf.RoundToInt(Vector2.Distance(start,end)/32f));
            const int divisions = 5;
            for (int tile = 0; tile < tiles; tile++)
            for (int i = 0; i <= divisions; i++)
            {
                float u = (float)i/divisions;
                float t = (tile + u)/tiles;
                Vector2 first = Vector2.Lerp(start, control, t);
                Vector2 second = Vector2.Lerp(control, end, t);
                Vector2 point = Vector2.Lerp(first, second, t);
                Vector2 tangent = (second - first).normalized;
                Vector2 normal = new Vector2(-tangent.y, tangent.x) * halfWidth;

                int index = mesh.currentVertCount;
                mesh.AddVert(point - normal, tint, new Vector2(u,7.05f/16f));
                mesh.AddVert(point + normal, tint, new Vector2(u,8.95f/16f));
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
