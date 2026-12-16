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
        private Button retryButton;
        private CampaignMissionRuntime mission;
        private Action returnToBase;

        private void Awake()
        {
            screenCanvas = GetComponent<Canvas>();
            retryButton = Instantiate(returnButton, summary.transform, false);
            retryButton.name = "Tentar de novo";
            retryButton.GetComponentInChildren<TMP_Text>(true).text = retryButton.name;
            CampaignButtonFeedback.Attach(retryButton);
            CampaignButtonFeedback.Attach(returnButton);
            retryButton.onClick.AddListener(() => Continue(true));
            returnButton.onClick.AddListener(() => Continue(false));
            UIChrome.Action(retryButton, true);
            UIChrome.Action(returnButton);
            if (unlockHint) unlockHint.gameObject.SetActive(false);
            foreach (var image in summary.GetComponentsInChildren<Image>(true))
                if (image.name == "Result Rule") image.enabled = false;
        }

        internal void Present(CampaignMissionRuntime current, bool towerDestroyed, float seconds, int souls,
            string materials, CampaignSkill upgrade, Action onReturn)
        {
            mission = current;
            returnToBase = onReturn;
            EventSystem.current?.SetSelectedGameObject(null);
            summary.interactable = summary.blocksRaycasts = false;
            summary.alpha = 0f;
            summary.transform.SetAsLastSibling();
            Place((RectTransform)summary.transform, Center, 0, 0, 548, 372);
            var panel = Layer(summary.transform, "Resultado", T.surface);
            panel.transform.SetAsFirstSibling();
            Panel(panel);
            var shade = Layer(transform, "Penumbra", new Color(.025f, .016f, .06f, .65f));
            shade.transform.SetSiblingIndex(summary.transform.GetSiblingIndex());
            shade.gameObject.SetActive(false);

            TMP_Text Label(string title, int x, int y, int width, int size, Color color)
            {
                var label = Instantiate(reason, summary.transform, false);
                label.name = label.text = title;
                Place(label.rectTransform, Center, x, y, width, size + 9);
                Type(label, size, true, color);
                return label;
            }

            reason.text = towerDestroyed ? "ÁRVORE DESTRUÍDA" : "VOCÊ FOI DERROTADO";
            Place(reason.rectTransform, Center, 0, 116, 504, 44);
            Type(reason, 34, true, T.danger);
            Label(mission.Planet.displayName, 0, 153, 465, 21, T.gold);
            var stats = Layer(summary.transform, "Estatísticas", T.surface);
            Place(stats.rectTransform, Center, 0, 42, 482, 86);
            Slice(stats, T.inset, Color.white);
            var divider = Layer(stats.transform, "Divisor", T.muted);
            Place(divider.rectTransform, Center, 0, 0, 2, 52);
            Label("Tempo de defesa", -120, 59, 220, 20, T.secondary);
            Label("Inimigos abatidos", 120, 59, 220, 20, T.secondary);
            var clock = Label("00:00", -120, 26, 220, 29, T.ink);
            var kills = Label("0", 120, 26, 220, 29, T.ink);

            int collected = mission.SoulsCollected;
            Label($"Coleta  {collected:N0}     ·     Bônus  +{souls - collected:N0}", 0, -23, 490, 21, T.ink);
            Label($"Almas entregues já incluídas   {mission.SoulsDelivered:N0}", 0, -51, 490, 18, T.secondary);
            reward.text = "Ganho total   " + CampaignCatalog.ResourceIcon("almas") + $"+{souls:N0}";
            if (!string.IsNullOrEmpty(materials)) reward.text += $"   {materials}";
            Place(reward.rectTransform, Center, 0, -87, 490, 37);
            Type(reward, 26, true, T.light);
            Place((RectTransform)retryButton.transform, Center, -125, -139, 232, 44);
            Place((RectTransform)returnButton.transform, Center, 125, -139, 232, 44);

            StartCoroutine(Sequence());

            IEnumerator Sequence()
            {
                CampaignTowerBurst burst = null;
                if (towerDestroyed)
                {
                    foreach (var image in GetComponentsInChildren<RawImage>()) image.enabled = false;
                    burst = new GameObject("Colapso", typeof(RectTransform), typeof(CanvasRenderer), typeof(CampaignTowerBurst))
                        .GetComponent<CampaignTowerBurst>();
                    burst.transform.SetParent(transform, false);
                    burst.transform.SetAsFirstSibling();
                    Stretch(burst.rectTransform);
                    burst.raycastTarget = false;
                    burst.Begin(mission);
                    float start = Time.unscaledTime;
                    for (float t = 0; t < 1.23f; t = Time.unscaledTime - start)
                    {
                        burst.Sample(t);
                        yield return null;
                    }
                    burst.Sample(1.23f);
                    CampaignAudio.Defeat();
                    Time.timeScale = 0f;
                }
                else
                {
                    SetFrame(0);
                    FitArtwork();
                    yield return PlayAnimation();
                }

                shade.gameObject.SetActive(true);
                float elapsed = 0f;
                int total = Mathf.FloorToInt(seconds);
                while (true)
                {
                    if (burst) burst.Sample(1.23f + elapsed);
                    summary.alpha = Mathf.SmoothStep(0f, 1f, elapsed / .22f);
                    float progress = Mathf.Clamp01(elapsed / .55f);
                    int value = Mathf.RoundToInt(total * progress);
                    clock.text = $"{value / 60:00}:{value % 60:00}";
                    kills.text = Mathf.RoundToInt(mission.EnemiesDefeated * progress).ToString("N0");
                    if (progress >= 1f) break;
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }
                if (upgrade) CampaignAudio.Play(CampaignSound.UpgradeReady, .32f);
                summary.interactable = summary.blocksRaycasts = true;
                EventSystem.current?.SetSelectedGameObject(retryButton.gameObject);
                if (burst)
                {
                    while (elapsed < 1.3f)
                    {
                        yield return null;
                        elapsed += Time.unscaledDeltaTime;
                        burst.Sample(1.23f + elapsed);
                    }
                    Destroy(burst.gameObject);
                }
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

        private IEnumerator PlayAnimation()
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
        }

        private void Continue(bool retry)
        {
            if (!summary.interactable || CampaignMissionVignette.IsLoading) return;
            summary.interactable = false;
            CampaignAudio.Request(retry ? CampaignCue.Forward : CampaignCue.Back);
            if (retry) mission.RetryMission();
            else returnToBase?.Invoke();
        }
    }
}
