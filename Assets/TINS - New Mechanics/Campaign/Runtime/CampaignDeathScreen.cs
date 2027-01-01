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
        private bool suggestUpgrade;

        private void Awake()
        {
            screenCanvas = GetComponent<Canvas>();
            retryButton = Instantiate(returnButton, summary.transform, false);
            retryButton.name = CampaignText.Get("death.screen.try.again");
            retryButton.GetComponentInChildren<TMP_Text>(true).text = retryButton.name;
            CampaignButtonFeedback.Attach(retryButton);
            returnButton.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Get("defeat.upgrade.ship");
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
            // The mission checks affordability after crediting the defeat rewards.
            suggestUpgrade = upgrade != null;
            EventSystem.current?.SetSelectedGameObject(null);
            summary.interactable = summary.blocksRaycasts = false;
            summary.alpha = 0f;
            summary.transform.SetAsLastSibling();
            var area = (RectTransform)summary.transform;
            Stretch(area);
            var top = new Vector2(.5f, 1f);
            var bottom = new Vector2(.5f, 0f);
            var shade = Layer(transform, "Penumbra", new Color(.025f, .016f, .06f, .58f));
            shade.transform.SetSiblingIndex(summary.transform.GetSiblingIndex());
            shade.gameObject.SetActive(false);

            reason.text = current.Heart && current.Heart.Born ? "A criatura nasceu" :
                current.Field?.Trail?.Failed == true ? "Mochila de luz destruída" : towerDestroyed ? CampaignText.Get("death.screen.furnace.destroyed") : CampaignText.Get("death.screen.defeat");
            Place(reason.rectTransform, top, 0, -52, 860, 60);
            Title(reason, 44, T.danger);
            Shadow(reason);
            foreach (int y in new[] { -18, -86 })
            {
                var rule = Layer(area, "Divisor", T.danger);
                Place(rule.rectTransform, top, 0, y, 864, 2);
            }

            RectTransform Card(string title, float x)
            {
                var card = Layer(area, title, T.surface);
                Place(card.rectTransform, top, x, -156, 420, 112);
                Panel(card, T.inset);
                return card.rectTransform;
            }

            TMP_Text Label(RectTransform parent, string title, int x, int y, int width, int size, Color color)
            {
                var label = Instantiate(reason, parent, false);
                label.name = label.text = title;
                Place(label.rectTransform, Center, x, y, width, size + 8);
                Type(label, size, false, color);
                return label;
            }

            var defense = Card("Defesa", -222);
            Label(defense, mission.Heart ? "Tempo de missão" : CampaignText.Get("death.screen.defense.time"), -102, 22, 190, 22, T.secondary);
            Label(defense, CampaignText.Get("death.screen.enemies.slain"), 102, 22, 190, 22, T.secondary);
            var clock = Label(defense, "00:00", -102, -14, 190, 35, T.ink);
            var kills = Label(defense, "0", 102, -14, 190, 35, T.ink);
            TinsTextStyle.Bind(clock, TextRole.Reward);
            TinsTextStyle.Bind(kills, TextRole.Reward);
            var divider = Layer(defense, "Divisor", T.muted);
            Place(divider.rectTransform, Center, 0, 0, 2, 70);

            var expedition = Card("Expedição", 222);
            int collected = mission.SoulsCollected;
            Label(expedition, mission.Planet.displayName, 0, 30, 388, 25, T.gold);
            var soul = CampaignCatalog.ResourceIcon("almas");
            var breakdown = CampaignText.Get("death.screen.collected.bonus")
                .Replace("{0", soul + "{0").Replace("+{1", soul + "+{1");
            var amounts = Label(expedition, string.Format(breakdown, collected, souls - collected), 0, 0, 392, 22, T.ink);
            amounts.enableAutoSizing = true;
            amounts.fontSizeMin = 15;
            amounts.fontSizeMax = 22;
            TinsTextStyle.Bind(amounts, TextRole.Reward);
            string detail = mission.Heart ? $"Vida restante do coração  {Mathf.CeilToInt(mission.Heart.Life * 100)}%" :
                CampaignText.Format("death.screen.includes.delivered.souls", mission.SoulsDelivered);
            Label(expedition, detail, 0, -29, 388, 19, T.secondary);

            reward.text = CampaignText.Get("death.screen.total.earned") + CampaignCatalog.ResourceIcon("almas") + $"+{souls:N0}";
            if (!string.IsNullOrEmpty(materials)) reward.text += $"   {materials}";
            Place(reward.rectTransform, bottom, 0, 116, 844, 44);
            Type(reward, 31, true, T.light, TextRole.Reward);
            Shadow(reward);
            Place((RectTransform)retryButton.transform, bottom, -154, 53, 284, 54);
            Place((RectTransform)returnButton.transform, bottom, 154, 53, 284, 54);

            StartCoroutine(Sequence());

            IEnumerator Sequence()
            {
                var abort = Label((RectTransform)transform, CampaignText.Get("death.screen.aborting.mission"),
                    0, 0, 820, 32, T.danger);
                Place(abort.rectTransform, bottom, 0, 78, 820, 52);
                abort.raycastTarget = false;
                if (towerDestroyed)
                {
                    foreach (var image in GetComponentsInChildren<RawImage>()) image.enabled = false;
                    CampaignAudio.Defeat();
                    Time.timeScale = 0f;
                    yield return new WaitForSecondsRealtime(1f);
                }
                else
                {
                    SetFrame(0);
                    FitArtwork();
                    yield return PlayAnimation();
                }

                Destroy(abort.gameObject);
                shade.gameObject.SetActive(true);
                float elapsed = 0f;
                int total = Mathf.FloorToInt(seconds);
                while (true)
                {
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

        private void ShowUpgradePrompt()
        {
            var shade = Layer(summary.transform, "Upgrade reminder", new Color(.025f, .016f, .06f, .86f));
            shade.raycastTarget = true;
            var card = Layer(shade.transform, "Confirmation", T.surface);
            Place(card.rectTransform, Center, 0, 0, 740, 316);
            Panel(card);

            var title = CampaignText.Get("defeat.upgrade.title");
            var message = CampaignText.Get("defeat.upgrade.message");
            var ship = CampaignText.Get("defeat.upgrade.ship");
            var again = CampaignText.Get("defeat.upgrade.again");

            void Caption(string text, int y, int height, bool heading)
            {
                var label = Instantiate(reason, card.transform, false);
                Place(label.rectTransform, Center, 0, y, 650, height);
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.raycastTarget = false;
                label.text = text;
                Type(label, heading ? 34 : 25, heading, heading ? T.gold : T.ink);
            }

            Caption(title, 102, 52, true);
            Caption(message, 14, 114, false);

            // Move the original actions so no background button can receive input.
            void MoveAction(Button button, string text, int x)
            {
                button.transform.SetParent(card.transform, false);
                Place((RectTransform)button.transform, Center, x, -95, 300, 56);
                button.GetComponentInChildren<TMP_Text>(true).text = text;
            }

            MoveAction(returnButton, ship, -160);
            MoveAction(retryButton, again, 160);
            EventSystem.current?.SetSelectedGameObject(returnButton.gameObject);
        }

        private void Continue(bool retry)
        {
            if (!summary.interactable || CampaignMissionVignette.IsLoading) return;
            if (retry && suggestUpgrade)
            {
                suggestUpgrade = false;
                ShowUpgradePrompt();
                return;
            }
            summary.interactable = false;
            CampaignAudio.Request(retry ? CampaignCue.Forward : CampaignCue.Back);
            EventSystem.current?.SetSelectedGameObject(null);
            gameObject.SetActive(false);
            mission.ExtractAfterDefeat(retry, returnToBase);
        }
    }
}
