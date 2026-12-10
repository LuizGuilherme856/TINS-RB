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
        private static bool focusSettingsOnReturn;
        public const string TitleScene = "CampaignTitle";
        private const string SettingsScene = "Settings Menu";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTitleFocus() => focusSettingsOnReturn = false;

        private void Start()
        {
            if (gameObject.scene.name != TitleScene) return;
            Bind(() => LoadFromTitle(CampaignTravel.BaseScene), null, null);
            titleSettingsButton.onClick.AddListener(() => LoadFromTitle(SettingsScene));
            Prepare(true, CampaignProfile.HasSavedProfile);
            var firstButton = focusSettingsOnReturn ? titleSettingsButton : explore;
            focusSettingsOnReturn = false;
            EventSystem.current?.SetSelectedGameObject(firstButton.gameObject);
        }

        private void LoadFromTitle(string scene)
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
#if UNITY_WEBGL && !UNITY_EDITOR
            quit.gameObject.SetActive(false);
#else
            quit.onClick.AddListener(Application.Quit);
#endif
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
