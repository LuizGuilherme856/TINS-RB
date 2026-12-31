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
        private RawImage animationStrip;
        private ResourceRequest sheet;
        private Image icon;
        private TMP_Text title, caption;
        private const int Columns = 16, Rows = 12, Fps = 60;
        private const double Duration = Columns * Rows / (double)Fps;
        private double elapsed = Duration;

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
            sheet = Resources.LoadAsync<Texture2D>("Conquista-V2");
            card = new GameObject("Award", typeof(RectTransform)).GetComponent<RectTransform>();
            card.SetParent(transform, false);
            Place(card, Vector2.one, -202, -164, 368, 88);
            visibility = card.gameObject.AddComponent<CanvasGroup>();
            visibility.alpha = 0;
            visibility.blocksRaycasts = false;
            visibility.interactable = false;
            // The 200 x 60 cell includes space for sparks outside the original 368 x 88 panel.
            animationStrip = new GameObject("Conquista V2", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            animationStrip.transform.SetParent(card, false);
            Place(animationStrip.rectTransform, Center, 0, 0, 400, 120);
            animationStrip.raycastTarget = false;
            icon = Layer(card, "Badge", Color.white);
            // Badge center (33, 30) from the cell's top left at 2x.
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
            if (!sheet.isDone) return;
            // Charge the previous frame only to a toast that was already playing.
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= Duration)
            {
                if (queue.Count == 0) { Clear(); return; }
                var goal = queue.Dequeue();
                Icon(icon, AchievementMenu.Badge(goal), Color.white);
                caption.text = AchievementMenu.Caption("unlocked");
                title.text = AchievementMenu.Caption(goal.id);
                animationStrip.texture = sheet.asset as Texture2D;
                elapsed = 0;
                CampaignAudio.Request(CampaignCue.Popup);
            }

            // The sheet reads from the top left. Reveal cues use one-based frame numbers.
            int cell = (int)(elapsed * Fps);
            animationStrip.uvRect = new Rect(cell % Columns / (float)Columns,
                (Rows - 1 - cell / Columns) / (float)Rows, 1f / Columns, 1f / Rows);
            int frame = cell + 1;
            caption.enabled = title.enabled = frame >= 21;
            icon.enabled = frame >= 34;

            float fade = Mathf.SmoothStep(0, 1, (float)(Duration - elapsed) / .22f);
            visibility.alpha = fade;
            card.anchoredPosition = new Vector2(-202 + 38 * (1 - fade), -164);
        }
    }
}