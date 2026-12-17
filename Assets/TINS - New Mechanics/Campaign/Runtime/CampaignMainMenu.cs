using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace TINS.Campaign
{
    public sealed class CampaignMainMenu : MonoBehaviour
    {
        [SerializeField] private CanvasGroup overlay;
        [SerializeField] private Button explore;
        [SerializeField] private Button missions;
        [SerializeField] private Button skills;
        [SerializeField] private Button quit;
        [SerializeField] private Button titleSettingsButton;

        private bool loadingScene;
        private bool confirmingReset;
        private Button resetProgress;
        private CampaignOptions options;
        private TMP_Text creditsTitle, musicCredit;
        private bool ShowingOptions => options && options.gameObject.activeSelf;
        private Button creditsButton, creditsBack;
        private GameObject creditsPanel;
        private bool ShowingCredits => creditsPanel && creditsPanel.activeSelf;
        private TMP_Text resetNotice;
        private static bool focusSettingsOnReturn;
        public const string TitleScene = "CampaignTitle";
        internal const string SettingsScene = "Settings Menu";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTitleFocus() => focusSettingsOnReturn = false;

        private void Start()
        {
            if (gameObject.scene.name != TitleScene) return;
            if (focusSettingsOnReturn) CampaignText.Initialize();
            PixelVoidMusic.PlayTitle(transform);
            StartCoroutine(AnimateTitleIfPaused());
            var settingsRect = (RectTransform)titleSettingsButton.transform;
            resetProgress = Instantiate(titleSettingsButton, settingsRect.parent, false);
            resetProgress.name = "Reset Campaign";
            resetProgress.onClick.AddListener(OnResetSelected);
            var resetLabel = resetProgress.GetComponentInChildren<TMP_Text>(true);
            resetLabel.enableAutoSizing = true;
            resetLabel.fontSizeMin = 16;
            resetLabel.fontSizeMax = 24;
            resetNotice = Instantiate(resetLabel, settingsRect.parent, false);
            resetNotice.name = "Reset Confirmation";
            resetNotice.raycastTarget = false;
            resetNotice.rectTransform.anchorMin = resetNotice.rectTransform.anchorMax = settingsRect.anchorMin;
            resetNotice.rectTransform.sizeDelta = new Vector2(480f, 48f);
            resetNotice.rectTransform.anchoredPosition = ((RectTransform)quit.transform).anchoredPosition;
            Bind(() =>
            {
                if (confirmingReset) ShowTitleOptions(false);
                else LoadMenuScene(CampaignTravel.BaseScene);
            }, null);
            CreateCredits(settingsRect.parent);
            options = CampaignOptions.Create(settingsRect.parent.parent, () => ShowOptions(false), () => LoadMenuScene(SettingsScene));
            titleSettingsButton.onClick.AddListener(() => ShowOptions(true));
            CampaignMenuStyle.Apply(explore, true);
            ShowTitleOptions(false);
            if (focusSettingsOnReturn) CampaignAudio.Play(CampaignSound.ReturnTitle, .26f);
            var firstButton = focusSettingsOnReturn ? titleSettingsButton : explore;
            focusSettingsOnReturn = false;
            EventSystem.current?.SetSelectedGameObject(firstButton.gameObject);
        }

        private void ShowOptions(bool show)
        {
            explore.transform.parent.gameObject.SetActive(!show);
            options.gameObject.SetActive(show);
            if (show) options.Focus();
            else
            {
                ShowTitleOptions(false);
                EventSystem.current?.SetSelectedGameObject(titleSettingsButton.gameObject);
            }
        }

        private void CreateCredits(Transform menu)
        {
            creditsButton = Instantiate(titleSettingsButton, menu, false);
            creditsButton.name = "Credits";
            creditsButton.GetComponentInChildren<TMP_Text>(true).text = "Créditos";
            creditsButton.onClick.AddListener(() => ShowCredits(true));

            var card = UIChrome.Layer(menu.parent, "Créditos", UIChrome.T.surface);
            UIChrome.Panel(card);
            creditsPanel = card.gameObject;
            TMP_Text Line(string value, float y, float size, Color tint, bool heading = false)
            {
                var label = new GameObject(value, typeof(RectTransform), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(card.transform, false);
                UIChrome.Place(label.rectTransform, UIChrome.Center, 0, y, 334, heading ? 58 : 35);
                label.text = value;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.raycastTarget = false;
                UIChrome.Type(label, size, heading, tint);
                return label;
            }

            var theme = UIChrome.T;
            creditsTitle = Line("Créditos", 142, 40, theme.gold, true);
            var rule = UIChrome.Layer(card.transform, "Divisor", theme.muted);
            UIChrome.Place(rule.rectTransform, UIChrome.Center, 0, 102, 300, 8);
            UIChrome.Rule(rule);
            Line("Luiz Guilherme Aquino", 62, 25, theme.ink);
            Line("Gustavo Aquino", 22, 25, theme.ink);
            Line("Douglas Ardenghi Schlatter", -18, 25, theme.ink);
            musicCredit = Line("Música composta por Mr Pepê", -76, 22, theme.secondary);

            creditsBack = Instantiate(titleSettingsButton, card.transform, false);
            creditsBack.name = "Back from Credits";
            var backLabel = creditsBack.GetComponentInChildren<TMP_Text>(true);
            backLabel.text = "Voltar";
            UIChrome.Place((RectTransform)creditsBack.transform, UIChrome.Center, 0, -140, 232, 48);
            UIChrome.Stretch(backLabel.rectTransform, 4);
            UIChrome.Action(creditsBack, true);
            creditsBack.onClick.AddListener(() => ShowCredits(false));
            creditsPanel.SetActive(false);
        }

        private void ShowCredits(bool open)
        {
            if (!open) CampaignAudio.Request(CampaignCue.Back);
            explore.transform.parent.gameObject.SetActive(!open);
            creditsPanel.SetActive(open);
            EventSystem.current?.SetSelectedGameObject(open ? creditsBack.gameObject : creditsButton.gameObject);
        }

        // Some decoders prepare frame zero but stay paused despite Play On Awake.
        private IEnumerator AnimateTitleIfPaused()
        {
            var video = transform.root.GetComponentInChildren<VideoPlayer>();
            if (!video || !video.playOnAwake || !video.isLooping) yield break;

            while (video && video.isActiveAndEnabled && !video.isPrepared) yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            if (!video || !video.isPaused || video.frame > 0 || !video.canSetTime ||
                video.frameCount == 0 || video.frameRate <= 0) yield break;

            double start = Time.unscaledTimeAsDouble;
            long lastFrame = 0;
            while (video && video.isActiveAndEnabled && video.isPrepared && !video.isPlaying)
            {
                long frame = (long)((Time.unscaledTimeAsDouble - start) * video.frameRate) % (long)video.frameCount;
                if (frame != lastFrame)
                {
                    video.frame = frame;
                    lastFrame = frame;
                }
                yield return null;
            }
        }

        private void ShowTitleOptions(bool confirm)
        {
            if (confirm) CampaignAudio.Play(CampaignSound.Reset, .31f, replacesClick: true);
            else if (confirmingReset) CampaignAudio.Request(CampaignCue.Back);
            confirmingReset = confirm;
            bool hasSave = CampaignProfile.HasSavedProfile;
            Prepare(true, hasSave);
            titleSettingsButton.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Opções", "Options");
            creditsTitle.text = creditsButton.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Créditos", "Credits");
            musicCredit.text = CampaignText.Pick("Música composta por Mr Pepê", "Music by Mr Pepê");
            creditsBack.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Voltar", "Back");
            titleSettingsButton.gameObject.SetActive(!confirm);
            creditsButton.gameObject.SetActive(!confirm);
            resetProgress.gameObject.SetActive(hasSave || confirm);
            resetProgress.GetComponentInChildren<TMP_Text>(true).text = confirm ? CampaignText.Pick("Sim, apagar tudo", "Yes, delete all") : CampaignText.Pick("Apagar progresso", "Delete save");
            resetNotice.gameObject.SetActive(confirm);
            if (confirm)
            {
                explore.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Cancelar", "Cancel");
                resetNotice.text = CampaignText.Pick("Todo o progresso da campanha será perdido.", "All campaign progress will be lost.");
            }
#if !UNITY_WEBGL || UNITY_EDITOR
            quit.gameObject.SetActive(!confirm);
#endif
            var exit = quit.gameObject.activeSelf ? quit : null;
            CampaignMenuStyle.TitleOptions(titleSettingsButton, resetProgress, creditsButton, exit, resetNotice, confirm, hasSave);
            CampaignMenuStyle.NavigationGrid(explore, confirm ? resetProgress : titleSettingsButton,
                hasSave && !confirm ? resetProgress : null, confirm ? null : creditsButton, exit);
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void OnResetSelected()
        {
            if (!confirmingReset) ShowTitleOptions(true);
            else if (CampaignProfile.DeleteSavedProfile()) ShowTitleOptions(false);
            else
            {
                CampaignAudio.Request(CampaignCue.Error);
                resetNotice.text = CampaignText.Pick("Falha ao apagar o progresso. Tente novamente.", "Could not delete progress. Try again.");
            }
        }

        private void LoadMenuScene(string scene)
        {
            if (loadingScene || CampaignInterface.Switching || CampaignMissionVignette.IsLoading) return;
            loadingScene = true;
            overlay.interactable = false;
            focusSettingsOnReturn = scene == SettingsScene;
            CampaignMissionVignette.LoadScene(scene);
        }

        internal void Bind(Action leave, Action openMissions)
        {
            explore.onClick.AddListener(() => leave());
            if (openMissions != null) missions.onClick.AddListener(() => openMissions());
            skills.gameObject.SetActive(false);
            if (gameObject.scene.name == CampaignTravel.BaseScene)
            {
                AddReturnToTitleButton();
                CampaignMenuStyle.Apply(explore, false);
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            quit.gameObject.SetActive(false);
#else
            quit.onClick.AddListener(Application.Quit);
#endif
        }

        private void AddReturnToTitleButton()
        {
            var quitRect = (RectTransform)quit.transform;
            var button = Instantiate(quit, quitRect.parent, false);
            button.name = "Return to Title";
            button.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Menu principal", "Main menu");
            button.onClick.AddListener(() => LoadMenuScene(TitleScene));

            var rect = (RectTransform)button.transform;
            var leftColumn = (RectTransform)missions.transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, leftColumn.rect.width);
#if !UNITY_WEBGL || UNITY_EDITOR
            var rightColumn = (RectTransform)skills.transform;
            rect.anchoredPosition = new Vector2(leftColumn.anchoredPosition.x, quitRect.anchoredPosition.y);
            quitRect.anchoredPosition = new Vector2(rightColumn.anchoredPosition.x, quitRect.anchoredPosition.y);
#endif
            button.gameObject.SetActive(true);
            CampaignMenuStyle.NavigationGrid(explore,missions,null,button,quit.gameObject.activeSelf ? quit : null);
        }

        internal void Prepare(bool titleScreen, bool hasSave)
        {
            TMP_Text label = explore.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = titleScreen && !hasSave ? CampaignText.Pick("Jogar", "Play") : CampaignText.Pick("Continuar", "Continue");
            quit.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Sair", "Quit");
            if (!titleScreen) missions.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Pick("Missões", "Missions");
            missions.gameObject.SetActive(!titleScreen || missions == titleSettingsButton);
        }

        private void OnEnable()
        {
            overlay.alpha = 1f;
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void Update()
        {
            var events = EventSystem.current;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                if (ShowingOptions) ShowOptions(false);
                else if (ShowingCredits) ShowCredits(false);
                else if (confirmingReset) ShowTitleOptions(false);
            }
            if (events && !events.currentSelectedGameObject && (pad?.dpad.ReadValue().sqrMagnitude > 0f ||
                pad?.leftStick.ReadValue().sqrMagnitude > .25f || keyboard?.upArrowKey.wasPressedThisFrame == true ||
                keyboard?.downArrowKey.wasPressedThisFrame == true || keyboard?.tabKey.wasPressedThisFrame == true))
            {
                if (ShowingOptions) options.Focus();
                else events.SetSelectedGameObject(ShowingCredits ? creditsBack.gameObject : explore.gameObject);
            }
        }
    }
}
