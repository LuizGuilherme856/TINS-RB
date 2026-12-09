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

        private Vector2 quitPosition;
        private bool entering;
        private bool loadingShip;
        public const string TitleScene = "CampaignTitle";

        private void Start()
        {
            if (gameObject.scene.name != TitleScene) return;
            Bind(EnterShip, null, null);
            Prepare(true, CampaignProfile.HasSavedProfile);
            EventSystem.current?.SetSelectedGameObject(explore.gameObject);
        }

        private void EnterShip()
        {
            if (loadingShip) return;
            loadingShip = true;
            overlay.interactable = false;
            SceneManager.LoadSceneAsync(CampaignTravel.BaseScene, LoadSceneMode.Single);
        }

        internal void Bind(Action leave, Action openMissions, Action openSkills)
        {
            quitPosition = ((RectTransform)quit.transform).anchoredPosition;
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
            missions.gameObject.SetActive(!titleScreen);
            skills.gameObject.SetActive(!titleScreen);
            Vector2 position = quitPosition;
            if (titleScreen) position.y = ((RectTransform)missions.transform).anchoredPosition.y;
            ((RectTransform)quit.transform).anchoredPosition = position;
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
