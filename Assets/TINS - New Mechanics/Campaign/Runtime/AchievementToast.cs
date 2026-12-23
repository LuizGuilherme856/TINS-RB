using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;
using Goal = TINS.Campaign.CampaignAchievements.Goal;

namespace TINS.Campaign
{
    // One queue across extraction and scene loads. No raycaster or selectable steals focus.
    internal sealed class AchievementToast : MonoBehaviour
    {
        private static AchievementToast current;
        private readonly Queue<Goal> queue = new();
        private CanvasGroup visibility;
        private RectTransform card;
        private Image icon;
        private TMP_Text title, caption;
        private const float Duration = 3.2f;
        private float remaining;

        internal static void Enqueue(Goal goal)
        {
            if (!current)
            {
                var canvas = AchievementMenu.ScreenCanvas("Achievement notifications", 32500);
                DontDestroyOnLoad(canvas.gameObject);
                current = canvas.gameObject.AddComponent<AchievementToast>();
                current.Build();
            }
            current.queue.Enqueue(goal);
        }

        internal static void Clear()
        {
            if (!current) return;
            Destroy(current.gameObject);
            current = null;
        }

        private void Build()
        {
            var panel = Layer(transform, "Award", T.surface);
            card = panel.rectTransform;
            Place(card, Vector2.one, -202, -164, 368, 88);
            Panel(panel);
            visibility = card.gameObject.AddComponent<CanvasGroup>();
            visibility.alpha = 0;
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            icon = Layer(card, "Badge", Color.white);
            Place(icon.rectTransform, Center, -134, 0, 48, 48);
            caption = AchievementMenu.Label(card, "", 30, 15, 250, 28, 18, T.light, false, TextAlignmentOptions.MidlineLeft);
            title = AchievementMenu.Label(card, "", 30, -12, 250, 32, 25, T.gold, true, TextAlignmentOptions.MidlineLeft);
        }

        private void Update()
        {
            if (CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen || AchievementMenu.Blocking ||
                Time.timeScale <= 0f || CampaignControlMenu.Blocking)
            {
                visibility.alpha = 0;
                return;
            }
            if (remaining <= 0)
            {
                if (queue.Count == 0) { Clear(); return; }
                var goal = queue.Dequeue();
                Icon(icon, AchievementMenu.Badge(goal), Color.white);
                caption.text = AchievementMenu.Caption("unlocked");
                title.text = AchievementMenu.Caption(goal.id);
                remaining = Duration;
                CampaignAudio.Request(CampaignCue.Popup);
            }
            remaining -= Time.unscaledDeltaTime;
            float fade = Mathf.SmoothStep(0, 1, Mathf.Min(Duration - remaining, remaining) / .22f);
            visibility.alpha = fade;
            card.anchoredPosition = new Vector2(-202 + 38 * (1 - fade), -164);
        }
    }
}