using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        private Button resetProgress, achievements;
        private CampaignOptions options;
        private TMP_Text creditsTitle;
        private bool ShowingOptions => options && options.gameObject.activeSelf;
        private Button creditsButton, creditsBack;
        private GameObject creditsPanel;
        private bool ShowingCredits => creditsPanel && creditsPanel.activeSelf;
        private TMP_Text resetNotice;
        private static bool focusSettingsOnReturn;
        public const string TitleScene = "CampaignTitle";
        internal const string SettingsScene = "Settings Menu";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTitleFocus() { focusSettingsOnReturn=false; EndingCredits=false; }
        internal static bool EndingCredits;

        private System.Collections.IEnumerator Start()
        {
            if (gameObject.scene.name != TitleScene) yield break;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.CommandLine)
            {
                yield return CampaignText.Load();
                SimulationManager.Command();
                yield break;
            }
#endif
            CampaignDev.Reset();
            ShipCrew.Clear();
            CampaignOptions.ApplyDisplay();
            overlay.alpha = 0f;
            overlay.interactable = false;
            yield return CampaignText.Load();
            if (AvenueLink.Enabled)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
                AvenueCoop.QueueCrew(false);
                UnityEngine.SceneManagement.SceneManager.LoadScene(AvenueCoop.Scene);
                yield break;
            }
            overlay.alpha = 1f;
            overlay.interactable = true;
            PixelVoidMusic.PlayTitle(transform);
            var settingsRect = (RectTransform)titleSettingsButton.transform;
            achievements = Instantiate(titleSettingsButton, settingsRect.parent, false);
            achievements.name = "Achievements link";
            achievements.onClick = new Button.ButtonClickedEvent();
            achievements.onClick.AddListener(AchievementMenu.Open);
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            AutoPlayMenu.Attach(titleSettingsButton, overlay);
#endif
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
            options = CampaignOptions.Create(settingsRect.parent.parent, () => ShowOptions(false));
            titleSettingsButton.onClick.AddListener(() => ShowOptions(true));
            CampaignMenuStyle.Apply(explore, true);
            ShowTitleOptions(false);
            if (focusSettingsOnReturn) CampaignAudio.Play(CampaignSound.ReturnTitle, .26f);
            var firstButton = focusSettingsOnReturn ? titleSettingsButton : explore;
            focusSettingsOnReturn = false;
            EventSystem.current?.SetSelectedGameObject(firstButton.gameObject);
            if(EndingCredits){EndingCredits=false;ShowCredits(true);}
        }

        private void LocaleChanged(UnityEngine.Localization.Locale locale)
        {
            if (!ShowingOptions) ShowTitleOptions(confirmingReset);
        }

        private void OnDestroy()
        {
            if (gameObject.scene.name == TitleScene)
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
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
            var caption = new GameObject("Credits link", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            caption.transform.SetParent(menu, false);
            UIChrome.Place(caption.rectTransform, UIChrome.Center, 0, 0, 310, 36);
            UIChrome.Type(caption, 21, true);
            caption.alignment = TextAlignmentOptions.MidlineRight;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            creditsButton = caption.gameObject.AddComponent<Button>();
            creditsButton.targetGraphic = caption;
            var colors = creditsButton.colors;
            colors.selectedColor = colors.highlightedColor = UIChrome.T.gold;
            creditsButton.colors = colors;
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
                if (heading) UIChrome.Title(label, size, tint);
                else UIChrome.Type(label, size, false, tint);
                return label;
            }

            var theme = UIChrome.T;
            creditsTitle = Line(CampaignText.Get("main.menu.credits"), 142, 40, theme.gold, true);
            var rule = UIChrome.Layer(card.transform, "Divisor", theme.muted);
            UIChrome.Place(rule.rectTransform, UIChrome.Center, 0, 102, 300, 8);
            UIChrome.Rule(rule);
            Line("Luiz Guilherme Aquino", 62, 25, theme.ink);
            Line("Gustavo Aquino", 22, 25, theme.ink);
            Line("Douglas Ardenghi Schlatter", -18, 25, theme.ink);

            creditsBack = Instantiate(titleSettingsButton, card.transform, false);
            creditsBack.name = "Back from Credits";
            var backLabel = creditsBack.GetComponentInChildren<TMP_Text>(true);
            backLabel.text = CampaignText.Get("main.menu.back");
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

        private void ShowTitleOptions(bool confirm)
        {
            if (confirm) CampaignAudio.Play(CampaignSound.Reset, .31f, replacesClick: true);
            else if (confirmingReset) CampaignAudio.Request(CampaignCue.Back);
            confirmingReset = confirm;
            bool hasSave = CampaignProfile.HasSavedProfile;
            Prepare(true, hasSave);
            titleSettingsButton.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Get("main.menu.settings");
            creditsButton.GetComponent<TMP_Text>().text = creditsTitle.text = CampaignText.Get("main.menu.credits");
            var backLabel = creditsBack.GetComponentInChildren<TMP_Text>(true);
            backLabel.text = CampaignText.Get("main.menu.back");
            UIChrome.Type(creditsButton.GetComponent<TMP_Text>(), 21, true);
            UIChrome.Title(creditsTitle, 40, UIChrome.T.gold);
            UIChrome.Type(backLabel, 25, true);
            titleSettingsButton.gameObject.SetActive(!confirm);
            achievements.gameObject.SetActive(!confirm);
            achievements.GetComponentInChildren<TMP_Text>(true).text = AchievementMenu.Caption("title");
            creditsButton.gameObject.SetActive(!confirm);
            resetProgress.gameObject.SetActive(hasSave || confirm);
            resetProgress.GetComponentInChildren<TMP_Text>(true).text = confirm ? CampaignText.Get("main.menu.yes.delete.all") : CampaignText.Get("main.menu.delete.save");
            resetNotice.gameObject.SetActive(confirm);
            if (confirm)
            {
                explore.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Get("main.menu.cancel");
                resetNotice.text = CampaignText.Get("main.menu.all.campaign.progress.will.be.lost");
            }
#if !UNITY_WEBGL || UNITY_EDITOR
            quit.gameObject.SetActive(!confirm);
#endif
            var exit = quit.gameObject.activeSelf ? quit : null;
            CampaignMenuStyle.TitleOptions(explore, achievements, titleSettingsButton, resetProgress, creditsButton, exit, resetNotice);
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void OnResetSelected()
        {
            if (!confirmingReset) ShowTitleOptions(true);
            else if (CampaignProfile.DeleteSavedProfile())
            {
                AchievementToast.Clear();
                ShowTitleOptions(false);
            }
            else
            {
                CampaignAudio.Request(CampaignCue.Error);
                resetNotice.text = CampaignText.Get("main.menu.could.not.delete.progress.try.again");
            }
        }

        private void LoadMenuScene(string scene)
        {
            if (loadingScene || CampaignInterface.Switching || CampaignMissionVignette.IsLoading) return;
            if (scene == CampaignTravel.BaseScene && CampaignProfile.HasSavedProfile && CampaignProfile.Load().saveLocked)
            {
                if (CampaignPanel.Blocking) return;
                overlay.interactable = false;
                var warning = CampaignPanel.Open(CampaignText.Get("save.locked"), () => overlay.interactable = true, false, 810, 430);
                warning.Label(CampaignText.Get("save.unavailable"), 12, 23, 168);
                warning.Choice(CampaignText.Get("options.back"), -137, warning.Close, primary: true);
                return;
            }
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
                skills.name = "Ship achievements";
                skills.onClick = new Button.ButtonClickedEvent();
                skills.onClick.AddListener(AchievementMenu.Open);
                skills.GetComponentInChildren<TMP_Text>(true).text = AchievementMenu.Caption("title");
                skills.gameObject.SetActive(true);
                AddReturnToTitleButton();
                CampaignMenuStyle.Apply(explore, false);
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            quit.gameObject.SetActive(false);
#else
            quit.onClick.AddListener(Application.Quit);
#endif
        }

        internal bool ShipSettingsActive { get; private set; }
        internal int ClosedSettingsFrame { get; private set; } = -1;

        private void AddReturnToTitleButton()
        {
            var settings = Instantiate(skills, skills.transform.parent, false);
            settings.name = "Ship settings";
            settings.onClick = new Button.ButtonClickedEvent();
            var text = settings.GetComponentInChildren<TMP_Text>(true);
            text.text = CampaignText.Get("mission.pause.settings");
            settings.onClick.AddListener(() =>
            {
                if (ShipSettingsActive) return;
                ShipSettingsActive = true;
                overlay.interactable = false;
                CampaignMissionPause.ShowShipSettings(text, () =>
                {
                    ShipSettingsActive = false;
                    ClosedSettingsFrame = Time.frameCount;
                    overlay.interactable = true;
                    EventSystem.current?.SetSelectedGameObject(settings.gameObject);
                });
            });
            var quitRect = (RectTransform)quit.transform;
            var button = Instantiate(quit, quitRect.parent, false);
            button.name = "Return to Title";
            button.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Get("main.menu.main.menu");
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
            Button dev = null;
            if (CampaignDev.Available)
            {
                dev = Instantiate(settings, settings.transform.parent, false);
                dev.name = "Dev Menu";
                dev.GetComponentInChildren<TMP_Text>(true).text = CampaignDev.Caption;
                dev.onClick = new Button.ButtonClickedEvent();
                dev.onClick.AddListener(CampaignDevMenu.Open);
            }
            CampaignMenuStyle.NavigationGrid(explore,settings,missions,skills,button,
#if UNITY_WEBGL && !UNITY_EDITOR
                null, dev);
#else
                quit.gameObject.activeSelf ? quit : null, dev);
#endif
        }

        internal void Prepare(bool titleScreen, bool hasSave)
        {
            TMP_Text label = explore.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = titleScreen && !hasSave ? CampaignText.Get("main.menu.play") : CampaignText.Get("main.menu.continue");
            quit.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Get("main.menu.quit");
            if (!titleScreen) missions.GetComponentInChildren<TMP_Text>(true).text = CampaignText.Get("main.menu.missions");
            missions.gameObject.SetActive(!titleScreen || missions == titleSettingsButton);
        }

        private void OnEnable()
        {
            overlay.alpha = gameObject.scene.name == TitleScene && !options ? 0f : 1f;
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void Update()
        {
            if (ShipSettingsActive || CampaignPanel.Blocking || CampaignControlMenu.Blocking || AchievementMenu.Blocking) return;
            var events = EventSystem.current;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (!loadingScene && !ShowingOptions && !ShowingCredits && !confirmingReset && gameObject.scene.name == TitleScene && AvenueCoop.TryLaunch())
            {
                loadingScene = true;
                return;
            }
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
