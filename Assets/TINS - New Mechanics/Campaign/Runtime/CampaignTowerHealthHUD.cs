using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignTowerHealthHUD : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image[] healthSlots;
        [SerializeField, Min(1f)] private float extraSlotSpacing = 28f;

        private readonly List<UnityEngine.UI.Image> slots = new();
        private readonly List<float> lostAt = new();
        private readonly List<float> healedAt = new();
        private TowerController tower;
        private int visibleSlots;
        private int previousLife;

        private void Awake()
        {
            foreach (UnityEngine.UI.Image slot in healthSlots) AddSlot(slot);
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
            UIChrome.Icon(slot, UIChrome.T.heart, Color.white);
        }

        private void Resize(int maximum)
        {
            while (slots.Count < maximum)
            {
                int index = slots.Count;
                UnityEngine.UI.Image template = healthSlots[healthSlots.Length - 1];
                UnityEngine.UI.Image slot = Instantiate(template, template.transform.parent, false);
                slot.name = $"HP {index + 1:00}";
                slot.rectTransform.anchoredPosition += Vector2.right * ((index - healthSlots.Length + 1) * extraSlotSpacing);
                AddSlot(slot);
            }

            visibleSlots = Mathf.Max(0, maximum);
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].gameObject.SetActive(i < visibleSlots);
                lostAt[i] = float.NegativeInfinity;
            }
        }

        private void Draw(int life, float now)
        {
            var theme = UIChrome.T;
            for (int i = 0; i < visibleSlots; i++)
            {
                bool alive = i < life;
                var sequence = alive ? theme.healFrames : theme.damageFrames;
                float elapsed = now - (alive ? healedAt[i] : lostAt[i]);
                Sprite sprite = elapsed < sequence.Length * theme.frameDuration
                    ? sequence[Mathf.FloorToInt(elapsed / theme.frameDuration)]
                    : alive ? theme.heart : theme.heartEmpty;
                if (slots[i].sprite != sprite) slots[i].sprite = sprite;
            }
        }
    }
}
