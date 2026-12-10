using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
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

        private bool entering;
        private bool loadingScene;
        private bool confirmingReset;
        private Button resetProgress;
        private TMP_Text resetNotice;
        private Vector2 settingsPosition;
        private static bool focusSettingsOnReturn;
        public const string TitleScene = "CampaignTitle";
        private const string SettingsScene = "Settings Menu";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTitleFocus() => focusSettingsOnReturn = false;

        private void Start()
        {
            if (gameObject.scene.name != TitleScene) return;
            var settingsRect = (RectTransform)titleSettingsButton.transform;
            settingsPosition = settingsRect.anchoredPosition;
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
            }, null, null);
            titleSettingsButton.onClick.AddListener(() => LoadMenuScene(SettingsScene));
            ShowTitleOptions(false);
            var firstButton = focusSettingsOnReturn ? titleSettingsButton : explore;
            focusSettingsOnReturn = false;
            EventSystem.current?.SetSelectedGameObject(firstButton.gameObject);
        }

        private void ShowTitleOptions(bool confirm)
        {
            confirmingReset = confirm;
            bool hasSave = CampaignProfile.HasSavedProfile;
            Prepare(true, hasSave);
            var settingsRect = (RectTransform)titleSettingsButton.transform;
            var resetRect = (RectTransform)resetProgress.transform;
            Vector2 offset = Vector2.right * (settingsRect.rect.width * .5f + 8f);
            settingsRect.anchoredPosition = hasSave ? settingsPosition - offset : settingsPosition;
            resetRect.anchoredPosition = confirm ? settingsPosition : settingsPosition + offset;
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
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void OnResetSelected()
        {
            if (!confirmingReset) ShowTitleOptions(true);
            else if (CampaignProfile.DeleteSavedProfile()) ShowTitleOptions(false);
            else resetNotice.text = "Falha ao apagar o progresso. Tente novamente.";
        }

        private void LoadMenuScene(string scene)
        {
            if (loadingScene) return;
            loadingScene = true;
            overlay.interactable = false;
            focusSettingsOnReturn = scene == SettingsScene;
            SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
        }

        internal void Bind(Action leave, Action openMissions, Action openSkills)
        {
            explore.onClick.AddListener(() => leave());
            if (openMissions != null) missions.onClick.AddListener(() => openMissions());
            if (openSkills != null) skills.onClick.AddListener(() => openSkills());
            if (gameObject.scene.name == CampaignTravel.BaseScene) AddReturnToTitleButton();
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
        }

        internal void Prepare(bool titleScreen, bool hasSave)
        {
            TMP_Text label = explore.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = titleScreen && !hasSave ? "Jogar" : "Continuar";
            missions.gameObject.SetActive(!titleScreen || missions == titleSettingsButton);
            skills.gameObject.SetActive(!titleScreen);
        }

        private void OnEnable()
        {
            overlay.alpha = 0f;
            entering = true;
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void Update()
        {
            if (!entering) return;
            overlay.alpha = Mathf.MoveTowards(overlay.alpha, 1f, Time.unscaledDeltaTime / .26f);
            entering = overlay.alpha < 1f;
        }
    }
}
