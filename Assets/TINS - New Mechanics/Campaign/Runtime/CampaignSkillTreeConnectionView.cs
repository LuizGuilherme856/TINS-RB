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
            // Route in graph coordinates. Panning and zooming scale the entire graph together.
            Vector2 Local(Vector3 world) => rectTransform.InverseTransformPoint(world);
            Vector2 delta = Local(to.transform.position) - Local(from.transform.position);
            Vector2 side = delta.x < 0f ? Vector2.left : Vector2.right;
            float dx = Mathf.Abs(delta.x);
            float dy = Mathf.Abs(delta.y);
            Vector2 start, end, first, second;

            if (dy < 40f)
            {
                start = Local(from.DiamondPoint(side));
                end = Local(to.DiamondPoint(-side));
                Vector2 tangent = side * (Mathf.Abs(end.x - start.x) * .48f);
                first = start + tangent;
                second = end - tangent;
            }
            else if (delta.y > 0)
            {
                // Enter upward branches below their captions. Keep parallel branches on separate tracks.
                start = Local(from.DiamondPoint(dx < 50f ? Vector2.up : side + Vector2.up * .8f));
                end = Local(to.BelowCaption());
                Vector2 span = end - start;
                first = start + new Vector2(span.x * .32f, span.y * .54f);
                second = end - Vector2.up * span.y * .42f;
            }
            else
            {
                bool branch = dx > 100f;
                bool rootBranch = from.SkillId == CampaignProfile.FlashSkillId && branch;
                start = Local(rootBranch ? from.DiamondPoint(side + Vector2.down * .7f) : from.BelowCaption());
                end = Local(to.DiamondPoint(Vector2.up));
                Vector2 span = end - start;
                first = start + new Vector2(span.x * .62f, span.y * (branch ? .08f : .45f));
                second = end - Vector2.up * span.y * .5f;
            }

            float halfWidth = thickness * .5f;
            AddCurve(vertexHelper, start, first, second, end, halfWidth * 1.65f, new Color32(42, 22, 48, 255));
            AddCurve(vertexHelper, start, first, second, end, halfWidth, color);
        }

        private void AddCurve(VertexHelper mesh, Vector2 start, Vector2 control1, Vector2 control2, Vector2 end,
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
                float t = progress * (tile + u) / tiles;
                Vector2 middle = Vector2.Lerp(control1, control2, t);
                Vector2 first = Vector2.Lerp(Vector2.Lerp(start, control1, t), middle, t);
                Vector2 second = Vector2.Lerp(middle, Vector2.Lerp(control2, end, t), t);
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
