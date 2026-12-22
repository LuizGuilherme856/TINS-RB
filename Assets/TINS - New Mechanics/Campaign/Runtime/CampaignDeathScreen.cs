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
            retryButton.name = CampaignText.Pick("Tentar de novo", "Try again");
            retryButton.GetComponentInChildren<TMP_Text>(true).text = retryButton.name;
            CampaignButtonFeedback.Attach(retryButton);
            returnButton.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Voltar à nave", "Return to ship");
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

            reason.text = towerDestroyed ? CampaignText.Pick("FORNALHA DESTRUÍDA", "FURNACE DESTROYED") : CampaignText.Pick("VOCÊ FOI DERROTADO", "DEFEAT");
            Place(reason.rectTransform, top, 0, -52, 860, 60);
            Type(reason, 44, true, T.danger);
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
                Type(label, size, true, color);
                return label;
            }

            var defense = Card("Defesa", -222);
            Label(defense, CampaignText.Pick("Tempo de defesa", "Defense time"), -102, 22, 190, 22, T.secondary);
            Label(defense, CampaignText.Pick("Inimigos abatidos", "Enemies slain"), 102, 22, 190, 22, T.secondary);
            var clock = Label(defense, "00:00", -102, -14, 190, 35, T.ink);
            var kills = Label(defense, "0", 102, -14, 190, 35, T.ink);
            var divider = Layer(defense, "Divisor", T.muted);
            Place(divider.rectTransform, Center, 0, 0, 2, 70);

            var expedition = Card("Expedição", 222);
            int collected = mission.SoulsCollected;
            Label(expedition, mission.Planet.displayName, 0, 30, 388, 25, T.gold);
            Label(expedition, (CampaignText.English ? $"Collected  {collected:N0}     ·     Bonus  +{souls - collected:N0}" : $"Coleta  {collected:N0}     ·     Bônus  +{souls - collected:N0}"), 0, 0, 388, 23, T.ink);
            Label(expedition, (CampaignText.English ? $"Includes delivered souls   {mission.SoulsDelivered:N0}" : $"Almas entregues já incluídas   {mission.SoulsDelivered:N0}"), 0, -29, 388, 19, T.secondary);

            reward.text = CampaignText.Pick("Ganho total   ", "Total earned   ") + CampaignCatalog.ResourceIcon("almas") + $"+{souls:N0}";
            if (!string.IsNullOrEmpty(materials)) reward.text += $"   {materials}";
            Place(reward.rectTransform, bottom, 0, 116, 844, 44);
            Type(reward, 31, true, T.light);
            Shadow(reward);
            Place((RectTransform)retryButton.transform, bottom, -154, 53, 284, 54);
            Place((RectTransform)returnButton.transform, bottom, 154, 53, 284, 54);

            StartCoroutine(Sequence());

            IEnumerator Sequence()
            {
                var abort = Label((RectTransform)transform, CampaignText.Pick("ABORTANDO MISSÃO...", "ABORTING MISSION..."),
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

            // The original settings menu also supports Spanish and Chinese.
            var language = CampaignText.Current;
            TMP_FontAsset chineseFont = null;
            int saved = PlayerPrefs.GetInt("language", 0);
            if (saved == 3) language = Language.spanish;
            if (saved == 1)
            {
                foreach (var source in Resources.FindObjectsOfTypeAll<LanguageData>())
                {
                    if (source.currentLanguage != Language.chinese || !source.GetFont()) continue;
                    chineseFont = source.GetFont();
                    language = Language.chinese;
                    break;
                }
            }

            var (title, message, ship, again) = language switch
            {
                Language.portuguese => ("Voltar à batalha?",
                    "Você já tem recursos para comprar uma melhoria. Que tal voltar à nave, ficar mais forte e tentar de novo?",
                    "Voltar à nave", "Tentar novamente"),
                Language.spanish => ("¿Volver a la batalla?",
                    "Ya tienes recursos para comprar una mejora. ¿Qué tal si vuelves a la nave para hacerte más fuerte antes de intentarlo de nuevo?",
                    "Volver a la nave", "Reintentar"),
                Language.chinese => ("重返战场？",
                    "你已有足够的资源购买升级。要不要先回飞船提升实力，再来挑战？",
                    "返回飞船", "再试一次"),
                _ => ("Back to battle?",
                    "You can afford an upgrade. Why not return to the ship and get stronger before your next attempt?",
                    "Return to ship", "Try again")
            };

            void SetText(TMP_Text label, string text)
            {
                label.text = text;
                if (!chineseFont) return;
                label.font = chineseFont;
                label.fontSharedMaterial = chineseFont.material;
            }

            void Caption(string text, int y, int height, bool heading)
            {
                var label = Instantiate(reason, card.transform, false);
                Place(label.rectTransform, Center, 0, y, 650, height);
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.raycastTarget = false;
                label.text = text;
                Type(label, heading ? 34 : 25, heading, heading ? T.gold : T.ink);
                SetText(label, text);
            }

            Caption(title, 102, 52, true);
            Caption(message, 14, 114, false);

            // Move the original actions so no background button can receive input.
            void MoveAction(Button button, string text, int x)
            {
                button.transform.SetParent(card.transform, false);
                Place((RectTransform)button.transform, Center, x, -95, 300, 56);
                SetText(button.GetComponentInChildren<TMP_Text>(true), text);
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
