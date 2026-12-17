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
        private TMP_Text resetNotice;
        private static bool focusSettingsOnReturn;
        public const string TitleScene = "CampaignTitle";
        private const string SettingsScene = "Settings Menu";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTitleFocus() => focusSettingsOnReturn = false;

        private void Start()
        {
            if (gameObject.scene.name != TitleScene) return;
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
            titleSettingsButton.onClick.AddListener(() => LoadMenuScene(SettingsScene));
            CampaignMenuStyle.Apply(explore, true);
            var credit = new GameObject("Créditos musicais", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            credit.rectTransform.SetParent(explore.GetComponentInParent<Canvas>().rootCanvas.transform, false);
            UIChrome.Place(credit.rectTransform, Vector2.right, -184f, 27f, 328f, 32f);
            credit.alignment = TextAlignmentOptions.Right;
            credit.raycastTarget = false;
            credit.text = "Música composta por Mr Pepê";
            UIChrome.Type(credit, 21f, false, UIChrome.T.secondary);
            UIChrome.Shadow(credit);
            ShowTitleOptions(false);
            if (focusSettingsOnReturn) CampaignAudio.Play(CampaignSound.ReturnTitle, .26f);
            var firstButton = focusSettingsOnReturn ? titleSettingsButton : explore;
            focusSettingsOnReturn = false;
            EventSystem.current?.SetSelectedGameObject(firstButton.gameObject);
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
            titleSettingsButton.gameObject.SetActive(!confirm);
            resetProgress.gameObject.SetActive(hasSave || confirm);
            resetProgress.GetComponentInChildren<TMP_Text>(true).text = confirm ? "Sim, apagar tudo" : "Apagar progresso";
            resetNotice.gameObject.SetActive(confirm);
            if (confirm)
            {
                explore.GetComponentInChildren<TMP_Text>(true).text = "Cancelar";
                resetNotice.text = "Todo o progresso da campanha será perdido.";
            }
#if !UNITY_WEBGL || UNITY_EDITOR
            quit.gameObject.SetActive(!confirm);
#endif
            CampaignMenuStyle.TitleOptions(titleSettingsButton, resetProgress, resetNotice, confirm, hasSave);
            CampaignMenuStyle.NavigationGrid(explore, confirm ? resetProgress : titleSettingsButton,
                hasSave && !confirm ? resetProgress : null, quit.gameObject.activeSelf ? quit : null, null);
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void OnResetSelected()
        {
            if (!confirmingReset) ShowTitleOptions(true);
            else if (CampaignProfile.DeleteSavedProfile()) ShowTitleOptions(false);
            else
            {
                CampaignAudio.Request(CampaignCue.Error);
                resetNotice.text = "Falha ao apagar o progresso. Tente novamente.";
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
            button.GetComponentInChildren<TMP_Text>(true).text = "Menu principal";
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
            if (label != null) label.text = titleScreen && !hasSave ? "Jogar" : "Continuar";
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
            if (confirmingReset && (keyboard?.escapeKey.wasPressedThisFrame == true ||
                pad?.buttonEast.wasPressedThisFrame == true)) ShowTitleOptions(false);
            if (events && !events.currentSelectedGameObject && (pad?.dpad.ReadValue().sqrMagnitude > 0f ||
                pad?.leftStick.ReadValue().sqrMagnitude > .25f || keyboard?.upArrowKey.wasPressedThisFrame == true ||
                keyboard?.downArrowKey.wasPressedThisFrame == true || keyboard?.tabKey.wasPressedThisFrame == true))
                events.SetSelectedGameObject(explore.gameObject);
        }
    }
}
