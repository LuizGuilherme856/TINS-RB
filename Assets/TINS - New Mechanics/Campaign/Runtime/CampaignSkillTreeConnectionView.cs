using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    [ExecuteAlways]
    public sealed class CampaignSkillTreeConnectionView : MaskableGraphic
    {
        [SerializeField] private CampaignSkillTreeNodeView from;
        [SerializeField] private CampaignSkillTreeNodeView to;
        // One texel of the tree's 16 x 16 artwork, in the same local space as the nodes.
        private const float Pixel = CampaignSkillTreeNodeView.IconSize / 16f;
        [SerializeField, Min(1f), Tooltip("Espessura em unidades da árvore, arredondada para pixels inteiros.")]
        private float thickness = Pixel;
        private float progress = 1f;
        internal CampaignSkillTreeNodeView Source => from;
        internal CampaignSkillTreeNodeView Destination => to;

        internal void DrawUntil(float fraction)
        {
            if (progress == fraction) return;
            progress = fraction;
            SetVerticesDirty();
        }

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

            if (dy < 40f || (dx > 100f && dy < 100f))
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
                if (rootBranch)
                {
                    // Descend between the Flash caption and the neighbouring skill labels.
                    first = start + new Vector2(span.x * .42f, span.y * .24f);
                    second = start + new Vector2(span.x * .86f, span.y * .64f);
                }
                else
                {
                    first = start + new Vector2(span.x * .62f, span.y * (branch ? .08f : .45f));
                    second = end - Vector2.up * span.y * .5f;
                }
            }

            AddPixelCurve(vertexHelper, start, first, second, end);
        }

        private void AddPixelCurve(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            // Work in icon pixels. Snapping the endpoints keeps the same curve at every zoom.
            a = Cell(a);
            b /= Pixel;
            c /= Pixel;
            d = Cell(d);
            float longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (d - c).magnitude));
            int steps = Mathf.Max(1, Mathf.CeilToInt(3f * longest));
            int last = Mathf.FloorToInt(Mathf.Clamp01(progress) * steps);
            float radius = Mathf.Max(1, Mathf.RoundToInt(thickness / Pixel)) * Pixel * .5f;
            Vector2Int run = Vector2Int.RoundToInt(a), previous = run;
            Vector2 sample = a;
            Color32 tint = color;
            for (int i = 1; i <= last; i++)
            {
                float t = (float)i / steps;
                float u = 1f - t;
                Vector2 point = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;

                // Advance one whole pixel on the leading axis. Sample the other at
                // that crossing so diagonals meet at corners without a second pixel.
                Vector2 offset = point - (Vector2)previous;
                if (Mathf.Abs(offset.x) >= 1f || Mathf.Abs(offset.y) >= 1f)
                {
                    float tx = Crossing(sample.x, point.x, previous.x);
                    float ty = Crossing(sample.y, point.y, previous.y);
                    var next = Vector2Int.RoundToInt(Vector2.Lerp(sample, point, Mathf.Min(tx, ty)));
                    if (next.x != run.x && next.y != run.y)
                    {
                        AddRun(mesh, run, previous, radius, tint);
                        run = next;
                    }
                    previous = next;
                }
                sample = point;
            }
            AddRun(mesh, run, previous, radius, tint);
        }

        private static float Crossing(float start, float end, int cell)
        {
            float delta = end - cell;
            if (Mathf.Abs(delta) < 1f) return 1f;
            return (cell + Mathf.Sign(delta) - start) / (end - start);
        }
        private static Vector2Int Cell(Vector2 point) => Vector2Int.RoundToInt(point / Pixel);

        private static void AddRun(VertexHelper mesh, Vector2Int start, Vector2Int end, float radius, Color32 tint)
        {
            Vector2 low = (Vector2)Vector2Int.Min(start, end) * Pixel - Vector2.one * radius;
            Vector2 high = (Vector2)Vector2Int.Max(start, end) * Pixel + Vector2.one * radius;
            int i = mesh.currentVertCount;
            mesh.AddVert(low, tint, Vector2.zero);
            mesh.AddVert(new Vector2(low.x, high.y), tint, Vector2.zero);
            mesh.AddVert(high, tint, Vector2.zero);
            mesh.AddVert(new Vector2(high.x, low.y), tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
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
