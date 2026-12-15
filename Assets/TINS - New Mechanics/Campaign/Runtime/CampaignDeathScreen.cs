using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    public sealed class CampaignDeathScreen : MonoBehaviour
    {
        private const int Columns = 5;
        private const int Rows = 3;
        private const int FrameCount = 13;

        [SerializeField] private UnityEngine.UI.RawImage artwork;
        [SerializeField] private CanvasGroup summary;
        [SerializeField] private TMP_Text reason;
        [SerializeField] private TMP_Text reward;
        [SerializeField] private TMP_Text unlockHint;
        [SerializeField] private UnityEngine.UI.Button returnButton;
        [SerializeField, Min(.01f)] private float secondsPerFrame = .115f;

        private Canvas screenCanvas;
        private Action returnToBase;

        private void Awake()
        {
            screenCanvas = GetComponent<Canvas>();
            CampaignButtonFeedback.Attach(returnButton);
            returnButton.onClick.AddListener(Continue);
            UIChrome.Action(returnButton,true);
            UIChrome.Type(reason,26,true);
            UIChrome.Type(reward,30,true,UIChrome.T.light);
            if (unlockHint) unlockHint.gameObject.SetActive(false);
            foreach (var image in summary.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (image.name == "Result Rule") UIChrome.Rule(image);
        }

        internal void Present(string destination, string failureReason, int souls, string materials, CampaignSkill availableUpgrade, Action onReturn)
        {
            returnToBase = onReturn;
            reason.text = $"{destination}  ·  {failureReason}";
            reward.text = "Ganho total   " + CampaignCatalog.ResourceIcon("almas") + $"+{souls:N0}";
            if (!string.IsNullOrEmpty(materials)) reward.text += $"  ·  {materials}";
            summary.alpha = 0f;
            summary.interactable = false;
            summary.blocksRaycasts = false;
            EventSystem.current?.SetSelectedGameObject(null);
            SetFrame(0);
            FitArtwork();
            StartCoroutine(Reveal(availableUpgrade));
        }

        internal void PresentTower(CampaignMissionRuntime mission, float seconds, int souls, string materials,
            CampaignSkill upgrade, Action onReturn)
        {
            returnToBase = onReturn;
            EventSystem.current?.SetSelectedGameObject(null);
            foreach (var image in GetComponentsInChildren<RawImage>()) image.enabled = false;
            summary.interactable = summary.blocksRaycasts = false;
            summary.alpha = 0f;
            var burst = new GameObject("Colapso", typeof(RectTransform), typeof(CanvasRenderer), typeof(CampaignTowerBurst))
                .GetComponent<CampaignTowerBurst>();
            burst.transform.SetParent(transform, false);
            burst.transform.SetAsFirstSibling();
            Stretch(burst.rectTransform);
            burst.raycastTarget = false;
            burst.Begin(mission);
            var shade = Layer(transform, "Penumbra", new Color(.025f, .016f, .06f, .63f));
            shade.transform.SetSiblingIndex(1);
            shade.gameObject.SetActive(false);
            summary.transform.SetAsLastSibling();
            foreach (var rule in summary.GetComponentsInChildren<Image>())
                if (rule.name == "Result Rule") rule.enabled = false;

            var top = new Vector2(.5f, 1f);
            Stretch((RectTransform)summary.transform);
            Place(reason.rectTransform, top, 0, -49, 850, 45);
            reason.text = "ÁRVORE DESTRUÍDA";
            Type(reason, 36, true, T.danger);
            foreach (int y in new[] { -20, -78 })
            {
                var rule = Layer(summary.transform, "Divisor", T.danger);
                Place(rule.rectTransform, top, 0, y, 840, 2);
            }
            CanvasGroup Card(string name, float x)
            {
                var panel = Layer(summary.transform, name, T.surface);
                Place(panel.rectTransform, top, x, -147, 340, 108);
                Panel(panel, T.inset);
                var group = panel.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                return group;
            }
            TMP_Text Row(CanvasGroup group, string value, int y, Color tint)
            {
                var label = Instantiate(reason, group.transform, false);
                label.name = value;
                label.text = value;
                Place(label.rectTransform, Center, 0, y, 310, 28);
                Type(label, 21, true, tint);
                return label;
            }
            var report = Card("Defesa", -177);
            Row(report, mission.Planet.displayName, 30, T.gold);
            var collected = Row(report, $"Coleta {mission.SoulsCollected}   ·   Bônus +{souls - mission.SoulsCollected}", 0, T.ink);
            var delivered = Row(report, $"Já entregues   {mission.SoulsDelivered}  ·  sem perda", -29, T.secondary);
            var results = Card("Expedição", 177);
            Row(results, "Tempo de defesa", 30, T.ink);
            var clock = Row(results, "0 s", 0, T.gold);
            reward.transform.SetParent(results.transform, false);
            Place(reward.rectTransform, Center, 0, -29, 308, 28);
            Type(reward, 23, true, T.light);
            reward.text = "Ganho total   " + CampaignCatalog.ResourceIcon("almas") + $"+{souls:N0}";
            if (!string.IsNullOrEmpty(materials)) reward.text += $"   {materials}";
            reward.enabled = false;
            Place((RectTransform)returnButton.transform, new Vector2(.5f, 0), 0, 54, 242, 42);
            returnButton.gameObject.SetActive(false);
            StartCoroutine(Sequence());

            IEnumerator Sequence()
            {
                float start = Time.unscaledTime;
                int last = -1;
                int total = Mathf.FloorToInt(seconds);
                while (true)
                {
                    float t = Time.unscaledTime - start;
                    burst.Sample(t);
                    if (t >= 1.23f && !shade.gameObject.activeSelf)
                    {
                        CampaignAudio.Defeat();
                        Time.timeScale = 0f;
                        shade.gameObject.SetActive(true);
                        summary.alpha = 1f;
                    }
                    report.alpha = Mathf.InverseLerp(1.60f, 1.77f, t);
                    collected.alpha = Mathf.InverseLerp(1.80f, 1.90f, t);
                    delivered.alpha = Mathf.InverseLerp(1.85f, 1.95f, t);
                    results.alpha = Mathf.InverseLerp(2.07f, 2.19f, t);
                    int value = Mathf.RoundToInt(total * Mathf.InverseLerp(2.07f, 2.57f, t));
                    if (value != last) clock.text = $"{value} s";
                    last = value;
                    if (t >= 2.57f) break;
                    yield return null;
                }
                Destroy(burst.gameObject);
                reward.enabled = true;
                if (upgrade) CampaignAudio.Play(CampaignSound.UpgradeReady, .32f);
                returnButton.gameObject.SetActive(true);
                summary.interactable = summary.blocksRaycasts = true;
                EventSystem.current?.SetSelectedGameObject(returnButton.gameObject);
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (screenCanvas != null) FitArtwork();
        }

        private void FitArtwork()
        {
            var image = artwork.rectTransform;
            Vector2 area = ((RectTransform)image.parent).rect.size * screenCanvas.scaleFactor;
            var frame = new Vector2(artwork.texture.width / Columns, artwork.texture.height / Rows);
            float fit = Mathf.Min(area.x / frame.x, area.y / frame.y);
            float scale = fit >= 1f ? Mathf.Floor(fit) : fit;
            Vector2 size = frame * scale;
            image.sizeDelta = size / screenCanvas.scaleFactor;
            Vector2 margins = (area - size) * .5f;
            image.anchoredPosition = new Vector2(Mathf.Floor(margins.x) - margins.x, Mathf.Floor(margins.y) - margins.y)
                / screenCanvas.scaleFactor;
        }

        private void SetFrame(int index)
        {
            int column = index % Columns;
            int row = index / Columns;
            artwork.uvRect = new Rect((float)column / Columns, (float)(Rows - 1 - row) / Rows,
                1f / Columns, 1f / Rows);
        }

        private IEnumerator Reveal(CampaignSkill availableUpgrade)
        {
            float elapsed = 0f;
            int last = 0;
            while (last < FrameCount - 1)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                int frame = Mathf.Min(FrameCount - 1, Mathf.FloorToInt(elapsed / secondsPerFrame));
                if (frame == last) continue;
                SetFrame(frame);
                last = frame;
            }

            const float revealDuration = .22f;
            for (elapsed = 0f; elapsed < revealDuration; elapsed += Time.unscaledDeltaTime)
            {
                summary.alpha = Mathf.SmoothStep(0f, 1f, elapsed / revealDuration);
                yield return null;
            }

            summary.alpha = 1f;
            if (availableUpgrade) CampaignAudio.Play(CampaignSound.UpgradeReady, .32f);
            summary.interactable = true;
            summary.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(returnButton.gameObject);
        }

        private void Continue()
        {
            if (!summary.interactable) return;
            CampaignAudio.Request(CampaignCue.Back);
            var action = returnToBase;
            returnToBase = null;
            summary.interactable = false;
            action?.Invoke();
        }
    }
}
