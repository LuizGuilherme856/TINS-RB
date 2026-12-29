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
        private TMPro.TMP_Text recovery;
        private CanvasGroup recoveryGroup;
        private System.Action<string> setRecovery;
        private float recoveredAt = -10f;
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
                bool repaired = tower.currentLife > previous;
                flash = repaired ? new Color(.54f, 1f, .56f) : new Color(1,.35f,.35f);
                if (repaired)
                {
                    UIChrome.Burst(rail.rectTransform, true);
                    if (!recovery)
                    {
                        var group = new GameObject("Cura", typeof(RectTransform), typeof(CanvasGroup));
                        group.transform.SetParent(rail.transform, false);
                        recoveryGroup = group.GetComponent<CanvasGroup>();
                        UIChrome.Place((RectTransform)group.transform, UIChrome.Center, 0, 24, 144, 34);
                        recovery = new GameObject("Valor", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI))
                            .GetComponent<TMPro.TextMeshProUGUI>();
                        recovery.transform.SetParent(group.transform, false);
                        UIChrome.Stretch(recovery.rectTransform);
                        recovery.alignment = TMPro.TextAlignmentOptions.Center;
                        UIChrome.Type(recovery, 23, true, new Color32(165, 255, 203, 255));
                        recovery.raycastTarget = false;
                        setRecovery = UIChrome.PixelText(recovery);
                    }
                    recoveredAt = Time.time;
                    setRecovery($"+{tower.currentLife - previous} " + CampaignText.Get("furnace.heal"));
                }
                previous = tower.currentLife;
                changedAt = Time.time;
            }
            if (recoveryGroup)
            {
                float t = Time.time - recoveredAt;
                recoveryGroup.alpha = Mathf.Clamp01((.94f - t) / .28f);
                var rect = (RectTransform)recoveryGroup.transform;
                rect.localScale = Vector3.one * (t < .16f ? Mathf.SmoothStep(.18f, 1.16f, t / .16f) :
                    Mathf.SmoothStep(1.16f, 1f, (t - .16f) / .12f));
                rect.anchoredPosition = Vector2.up * (23f + 14f * Mathf.Clamp01(t));
            }
            Color normal = fraction <= .34f ? new Color(1,.32f,.38f) : UIChrome.T.light;
            fill.color = Color.Lerp(flash, normal, (Time.time - changedAt) * 3);
        }
    }
}
