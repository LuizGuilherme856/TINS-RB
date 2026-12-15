using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // One screen-space mesh keeps the smoke moving after the arena freezes.
    internal sealed class CampaignTowerBurst : MaskableGraphic
    {
        private Camera view;
        private Vector3 focus, initialPosition;
        private float initialSize, elapsed;
        private Vector2 origin;
        private float scale;

        internal void Begin(CampaignMissionRuntime mission)
        {
            view = Camera.main;
            Transform core = mission.DefenseCore;
            focus = core.position + Vector3.up * .6f;
            if (view)
            {
                initialPosition = view.transform.position;
                initialSize = view.orthographicSize;
                focus.z = initialPosition.z;
                // This rig belongs to the outgoing mission scene.
                view.GetComponentInParent<CameraController>()?.SetAutoUpdatePos(false);
                if (view.TryGetComponent<CinemachineBrain>(out var brain)) brain.enabled = false;
            }
            Transform tree = core.Find("TowerVisual");
            if (!tree) return;
            if (tree.TryGetComponent<Animator>(out var animator)) animator.enabled = false;
            // Leave the scorched remains at the foot of the tree behind the cloud.
            tree.localScale = Vector3.Scale(tree.localScale, new Vector3(.72f, .23f, 1f));
            tree.localPosition = Vector3.Scale(tree.localPosition, new Vector3(.72f, .23f, 1f));
            if (tree.TryGetComponent<SpriteRenderer>(out var sprite))
                sprite.color = new Color(.36f, .26f, .38f);
        }

        internal void Sample(float time)
        {
            elapsed = time;
            float progress = Mathf.Clamp01(time / 1.23f);
            float zoom = 1f + 1.5f * progress * progress;
            Rect area = rectTransform.rect;
            origin = area.center;
            if (view)
            {
                Vector3 position = Vector3.Lerp(initialPosition, focus, Mathf.SmoothStep(0f, 1f, progress * 1.8f));
                float shake = .13f * Mathf.Clamp01(1f - time / .24f);
                position += new Vector3(Mathf.Sin(81f * time), Mathf.Cos(64f * time)) * shake;
                view.transform.position = position;
                if (view.orthographic) view.orthographicSize = initialSize / zoom;
                Vector3 point = view.WorldToViewportPoint(new Vector3(focus.x, focus.y, 0f));
                origin = area.min + Vector2.Scale(area.size, point);
            }
            scale = area.height / 540f * zoom;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float expansion = 1f - Mathf.Exp(-elapsed * 3.8f);
            float fade = Mathf.InverseLerp(2.52f, 1.04f, elapsed);
            for (int i = 0; i < 42; i++)
            {
                float angle = i * 2.4f;
                float distance = 1f - i / 42f;
                float drift = 1f + (i % 5) * .14f;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 center = direction * distance * (16f + 29f * expansion) * drift;
                center.y += elapsed * elapsed * (3f + i % 4);
                float radius = (11f + i % 8 + expansion * 5f) * Mathf.Sqrt(fade);
                Color tint = Color.Lerp(UIChrome.T.light, Color.white, .8f);
                tint = Color.Lerp(tint, new Color(.25f, .22f, .38f), .7f * distance + .33f * elapsed);
                tint.a = fade * (.64f - .28f * distance);
                // Five horizontal strips give each puff a stepped pixel silhouette.
                for (int row = -2; row <= 2; row++)
                {
                    float width = radius * (1f - .12f * row * row);
                    Block(mesh, center + Vector2.up * (row * radius * .4f), width, radius * .21f, tint);
                }
            }
            Color flash = Color.white;
            flash.a = Mathf.Clamp01(1f - elapsed / .32f);
            Block(mesh, Vector2.zero, 66f * flash.a, 2f, flash);
            Block(mesh, Vector2.zero, 2f, 42f * flash.a, flash);
            for (int i = 0; i < 18; i++)
            {
                float flight = elapsed / (.62f + i % 5 * .21f);
                if (flight >= 1f) continue;
                float angle = i * 2.4f;
                Vector2 center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (14f + flight * 55f);
                center.y += 90f * flight * (.66f - flight);
                Color tint = i % 3 == 0 ? UIChrome.T.gold : UIChrome.T.space;
                tint.a = 1f - flight * flight;
                Block(mesh, center, 1.7f + i % 3, 2f, tint);
            }
        }

        private void Block(VertexHelper mesh, Vector2 point, float x, float y, Color32 tint)
        {
            Vector2 center = origin + point * scale;
            int i = mesh.currentVertCount;
            mesh.AddVert(center + new Vector2(-x, -y) * scale, tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-x, y) * scale, tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(x, y) * scale, tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(x, -y) * scale, tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
