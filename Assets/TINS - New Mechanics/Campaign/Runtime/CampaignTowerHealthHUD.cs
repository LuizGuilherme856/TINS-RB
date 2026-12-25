using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignTowerHealthHUD : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image[] healthSlots;
        private TMPro.TMP_Text treeLabel;
        private float lastUnit;

        private readonly List<UnityEngine.UI.Image> slots = new();
        internal Transform HintTarget => visibleSlots > 0 ? slots[visibleSlots / 2].transform : transform;
        private readonly List<float> lostAt = new();
        private readonly List<float> healedAt = new();
        private TowerController tower;
        private int visibleSlots;
        private int previousLife;

        private void Awake()
        {
            foreach (UnityEngine.UI.Image slot in healthSlots) AddSlot(slot);
            treeLabel = new GameObject("Vida da Fornalha Cósmica", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI))
                .GetComponent<TMPro.TMP_Text>();
            treeLabel.rectTransform.SetParent(transform, false);
            treeLabel.text = CampaignText.Get("tower.health.hud.cosmic.furnace");
            treeLabel.raycastTarget = false;
            treeLabel.alignment = TMPro.TextAlignmentOptions.Center;
            UIChrome.Type(treeLabel, 21, true, UIChrome.T.gold);
            UIChrome.Shadow(treeLabel);
        }

        public void Bind(TowerController source)
        {
            tower = source;
            if (tower == null)
            {
                gameObject.SetActive(false);
                return;
            }
            Resize(tower.maxLife);
            previousLife = Mathf.Clamp(tower.currentLife, 0, visibleSlots);
            Draw(previousLife, Time.time);
        }

        private void LateUpdate()
        {
            if (tower == null) return;
            treeLabel.enabled = !CampaignJourneyPopup.ShowingHearts;

            int capacity = Mathf.Max(0, tower.maxLife);
            bool capacityChanged = visibleSlots != capacity;
            if (capacityChanged) Resize(capacity);
            int life = Mathf.Clamp(tower.currentLife, 0, visibleSlots);
            float now = Time.time;
            if (!capacityChanged)
            {
                for (int i = life; i < previousLife; i++) lostAt[i] = now;
                for (int i = previousLife; i < life; i++) healedAt[i] = now;
            }

            previousLife = life;
            Draw(life, now);
        }

        private void AddSlot(UnityEngine.UI.Image slot)
        {
            slots.Add(slot);
            lostAt.Add(float.NegativeInfinity);
            healedAt.Add(float.NegativeInfinity);
            slot.sprite = UIChrome.T.heart;
            slot.type = UnityEngine.UI.Image.Type.Simple;
            slot.preserveAspect = true;
            slot.color = Color.white;
            slot.raycastTarget = false;
        }

        private void Resize(int maximum)
        {
            while (slots.Count < maximum)
            {
                int index = slots.Count;
                UnityEngine.UI.Image template = healthSlots[healthSlots.Length - 1];
                UnityEngine.UI.Image slot = Instantiate(template, template.transform.parent, false);
                slot.name = $"HP {index + 1:00}";
                AddSlot(slot);
            }

            visibleSlots = Mathf.Max(0, maximum);
            lastUnit = 0f;
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].gameObject.SetActive(i < visibleSlots);
                lostAt[i] = float.NegativeInfinity;
            }
        }

        private void LayoutHearts()
        {
            // Keep each sprite pixel on an integer screen scale, including after resizing.
            var root = (RectTransform)transform;
            float scale = UIPixelMetric.Unit(root) / UIChrome.T.Pixel;
            float unit = scale * Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(Screen.height, Screen.width * .5625f) / 270f));
            if (Mathf.Approximately(lastUnit, unit)) return;
            lastUnit = unit;
            var size = UIChrome.T.heart.rect.size * unit;
            float stride = size.x + unit;
            for (int i = 0; i < visibleSlots; i++)
            {
                var r = slots[i].rectTransform;
                r.pivot = r.anchorMin = r.anchorMax = Vector2.up;
                r.sizeDelta = size;
                r.anchoredPosition = new Vector2(stride * i, -8f);
            }
            float middle = (visibleSlots * stride - unit) * .5f;
            UIChrome.Place(treeLabel.rectTransform, Vector2.up, middle, -size.y - 30f, 230, 32);
        }

        private void Draw(int life, float now)
        {
            LayoutHearts();
            var theme = UIChrome.T;
            for (int i = 0; i < visibleSlots; i++)
            {
                bool alive = i < life;
                var sequence = alive ? theme.healFrames : theme.damageFrames;
                float elapsed = now - (alive ? healedAt[i] : lostAt[i]);
                Sprite sprite = sequence is { Length: > 0 } && theme.frameDuration > 0 && elapsed >= 0 && elapsed < sequence.Length * theme.frameDuration
                    ? sequence[Mathf.Min(sequence.Length - 1, Mathf.FloorToInt(elapsed / theme.frameDuration))]
                    : alive ? theme.heart : theme.heartEmpty;
                if (slots[i].sprite != sprite) slots[i].sprite = sprite;
            }
        }
    }
}
