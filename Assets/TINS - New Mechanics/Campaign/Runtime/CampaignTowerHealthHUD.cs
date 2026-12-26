using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    public sealed class CampaignTowerHealthHUD : MonoBehaviour
    {
        [SerializeField] private Image[] healthSlots;
        private TowerController tower;
        private FurnaceArrival arrival;
        private Image rail, fill;
        private Camera sceneCamera;
        private int previous;
        private Color flash;
        private float changedAt;
        internal Transform HintTarget => rail ? rail.transform : transform;

        public void Bind(TowerController source)
        {
            tower = source;
            foreach (var image in healthSlots) if (image) image.enabled = false;
            if (!tower) return;
            previous = tower.currentLife;
            arrival = tower.GetComponentInChildren<FurnaceArrival>(true);
            sceneCamera = Camera.main;
            if (!rail)
            {
                rail = UIChrome.Layer(transform, "Vida da Fornalha", new Color32(22,13,38,245));
                UIChrome.Place(rail.rectTransform, UIChrome.Center, 0, 0, 94, 12);
                rail.raycastTarget = false;
                fill = UIChrome.Layer(rail.transform, "PV", UIChrome.T.light);
                UIChrome.Place(fill.rectTransform, new Vector2(0, .5f), 2, 0, 90, 8);
                fill.rectTransform.pivot = new Vector2(0, .5f);
                fill.raycastTarget = false;
            }
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (!rail) return;
            if (!sceneCamera) sceneCamera = Camera.main;
            bool show = tower && sceneCamera && tower.currentLife > 0 && (!arrival || arrival.Ready);
            rail.gameObject.SetActive(show);
            if (!show) return;
            Vector3 point = sceneCamera.WorldToScreenPoint(tower.transform.position + Vector3.up * 2.15f);
            RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)transform, point, null, out var position);
            rail.transform.position = position;
            float fraction = Mathf.Clamp01((float)tower.currentLife / Mathf.Max(1, tower.maxLife));
            fill.rectTransform.sizeDelta = new Vector2(90 * fraction, 8);
            if (tower.currentLife != previous)
            {
                flash = tower.currentLife < previous ? new Color(1,.35f,.35f) : Color.white;
                previous = tower.currentLife;
                changedAt = Time.time;
            }
            Color normal = fraction <= .34f ? new Color(1,.32f,.38f) : UIChrome.T.light;
            fill.color = Color.Lerp(flash, normal, (Time.time - changedAt) * 3);
        }
    }
}
