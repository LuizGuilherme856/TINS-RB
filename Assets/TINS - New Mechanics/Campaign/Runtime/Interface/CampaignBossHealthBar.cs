using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // One screen-space bar per final-wave boss. Keep the width stable through camera zoom.
    internal sealed class CampaignBossHealthBar : MonoBehaviour
    {
        private EnemyHealth enemy;
        private SpriteRenderer sprite;
        private CampaignDarknessBands darkness;
        private PurificationReveal lightReveal;
        private RectTransform root, bar, fill;
        private Image frame;
        private RectTransform recent;
        private float trailing, holdUntil, previousFraction;
        private Camera uiCamera;

        internal static void Create(Canvas canvas, EnemyHealth enemy, SpriteRenderer sprite,
            CampaignDarknessBands darkness, PurificationReveal light)
        {
            var frame = UIChrome.Layer(canvas.transform, "Boss HP", new Color32(26, 14, 31, 255));
            UIChrome.Place(frame.rectTransform, UIChrome.Center, 0, 0, 108, 12);
            var damage = UIChrome.Layer(frame.transform, "Recent damage", new Color32(255, 229, 159, 255));
            UIChrome.Stretch(damage.rectTransform, 2);
            var life = UIChrome.Layer(frame.transform, "HP", new Color32(255, 78, 101, 255));
            UIChrome.Stretch(life.rectTransform, 2);
            var hud = frame.gameObject.AddComponent<CampaignBossHealthBar>();
            hud.root = (RectTransform)canvas.transform;
            hud.uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            hud.frame = frame;
            hud.recent = damage.rectTransform;
            hud.bar = frame.rectTransform;
            hud.fill = life.rectTransform;
            hud.enemy = enemy;
            hud.sprite = sprite;
            hud.darkness = darkness;
            hud.lightReveal = light;
            enemy.OnZeroHealth += hud.Retire;
            hud.LateUpdate();
        }

        private void LateUpdate()
        {
            if (!enemy || !enemy.isActiveAndEnabled || enemy.currentHealth <= 0f ||
                CampaignMissionRuntime.Active?.IsResolved != false)
            {
                Retire();
                return;
            }
            var camera = Camera.main;
            bool visible = camera && CampaignBossIntroduction.Visible(camera, sprite, darkness, lightReveal);
            frame.enabled = visible;
            fill.gameObject.SetActive(visible);
            recent.gameObject.SetActive(visible);
            if (!visible) return;
            Bounds bounds = sprite.bounds;
            Vector3 above = new Vector3(bounds.center.x, bounds.max.y - bounds.size.y * .13f, bounds.center.z);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, camera.WorldToScreenPoint(above),
                uiCamera, out var point))
            {
                point.y = Mathf.Min(point.y + 9f, root.rect.yMax - 12f);
                point.x = Mathf.Clamp(point.x, root.rect.xMin + 56f, root.rect.xMax - 56f);
                bar.localPosition = point;
            }
            float fraction = Mathf.Clamp01(enemy.currentHealth / Mathf.Max(1f, enemy.maxHealth));
            if (fraction < previousFraction) holdUntil = Time.time + .16f;
            previousFraction = fraction;
            trailing = Mathf.Max(fraction, Time.time < holdUntil ? trailing : Mathf.MoveTowards(trailing, fraction, Time.deltaTime * 1.6f));
            recent.offsetMax = new Vector2(-2f - (bar.rect.width - 4f) * (1f - trailing), -2f);
            fill.offsetMax = new Vector2(-2f - (bar.rect.width - 4f) * (1f - fraction), -2f);
        }

        private void Retire()
        {
            if (enemy) enemy.OnZeroHealth -= Retire;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (enemy) enemy.OnZeroHealth -= Retire;
        }
    }
}
