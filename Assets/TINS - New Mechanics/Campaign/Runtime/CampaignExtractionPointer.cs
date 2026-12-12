using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(1100)]
    public sealed class CampaignExtractionPointer : MonoBehaviour
    {
        private Image arrow;
        private RectTransform hud;
        private CampaignExtractionBeam beacon;
        private Camera gameplayCamera;

        internal static CampaignExtractionPointer Create(Canvas canvas, Sprite sprite, CampaignExtractionBeam target)
        {
            var obj = new GameObject("Direção da extração", typeof(RectTransform), typeof(Image));
            var pointer = obj.AddComponent<CampaignExtractionPointer>();
            pointer.beacon = target;
            pointer.hud = (RectTransform)canvas.rootCanvas.transform;
            pointer.arrow = obj.GetComponent<Image>();
            pointer.arrow.enabled = false;
            pointer.arrow.sprite = sprite;
            pointer.arrow.color = new Color32(140, 245, 231, 255);
            pointer.arrow.preserveAspect = true;
            pointer.arrow.raycastTarget = false;
            var rect = pointer.arrow.rectTransform;
            rect.SetParent(pointer.hud, false);
            UIChrome.Icon(pointer.arrow,UIChrome.T.arrowFrames[0],UIChrome.T.light);
            pointer.LateUpdate();
            return pointer;
        }

        private void LateUpdate()
        {
            if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled) gameplayCamera = Camera.main;
            if (gameplayCamera == null || beacon == null)
            {
                arrow.enabled = false;
                return;
            }

            Vector3 viewport = gameplayCamera.WorldToViewportPoint(beacon.transform.position);
            arrow.enabled = !FootprintInView(viewport);
            if (!arrow.enabled) return;

            // Use the rendered camera rect inside the overlay, including letterboxing.
            Rect view = gameplayCamera.rect;
            Rect canvas = hud.rect;
            Vector2 size = Vector2.Scale(view.size, canvas.size);
            Vector2 center = canvas.min + Vector2.Scale(view.center, canvas.size);
            Vector2 direction = Vector2.Scale((Vector2)viewport - new Vector2(.5f, .5f), size);
            if (viewport.z < 0f) direction = -direction;
            if (direction.sqrMagnitude < .001f) direction = Vector2.up;
            Vector2 half = Vector2.Max(size * .5f - Vector2.one * 28f, Vector2.one);
            float distance = Mathf.Max(Mathf.Abs(direction.x) / half.x, Mathf.Abs(direction.y) / half.y);
            var rect = arrow.rectTransform;
            rect.localPosition = center + direction / distance;
            var frames = UIChrome.T.arrowFrames;
            arrow.sprite = frames[(int)(Time.unscaledTime / .12f) % frames.Length];
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        private bool FootprintInView(Vector3 viewport)
        {
            if (viewport.z < gameplayCamera.nearClipPlane || viewport.z > gameplayCamera.farClipPlane) return false;
            if (viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f) return true;

            // In the ring's XY plane, scale its ellipse to a unit circle. Only the camera
            // edges on the target's side can intersect it, even at a rotated screen corner.
            Vector2 radii = beacon.FootprintRadii;
            Vector2 Corner(float x, float y)
            {
                Vector2 delta = gameplayCamera.ViewportToWorldPoint(new Vector3(x, y, viewport.z)) - beacon.transform.position;
                return new Vector2(delta.x / radii.x, delta.y / radii.y);
            }
            if (viewport.x < 0f || viewport.x > 1f)
            {
                float side = Mathf.Clamp01(viewport.x);
                if (TouchesCircle(Corner(side, 0f), Corner(side, 1f))) return true;
            }
            if (viewport.y < 0f || viewport.y > 1f)
            {
                float side = Mathf.Clamp01(viewport.y);
                if (TouchesCircle(Corner(0f, side), Corner(1f, side))) return true;
            }
            return false;
        }

        private static bool TouchesCircle(Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = Mathf.Clamp01(-Vector2.Dot(a, edge) / Mathf.Max(.000001f, edge.sqrMagnitude));
            return (a + edge * t).sqrMagnitude <= 1f;
        }
    }
}
