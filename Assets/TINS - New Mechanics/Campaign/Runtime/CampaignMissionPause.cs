using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CampaignMissionPause : MonoBehaviour
    {
        private PlayerInputHandler player;
        private Button resume, openSettings, goToBase, cancelExit;
        private RectTransform actions, audioPage, confirmExit;
        private Slider firstVolume;
        private float previousTimeScale;
        private bool couldMove, volumeChanged;
        private GameObject previousSelection;

        internal static CampaignMissionPause Create(CampaignMissionRuntime mission, PlayerInputHandler player, TMP_Text style)
        {
            var screen = new GameObject("Pausa da expedição", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            screen.transform.SetParent(mission.transform, false);
            var menu = screen.AddComponent<CampaignMissionPause>();
            menu.player = player;
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32400;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            screen.GetComponent<Image>().color = new Color(0.04f, 0.025f, 0.065f, .78f);

            var panel = new GameObject("Painel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Place(panel.rectTransform, screen.transform, Vector2.zero, new Vector2(480f, 490f));
            panel.color = new Color32(31, 21, 41, 255);
            UIChrome.Panel(panel);
            menu.actions = Page(CampaignText.Pick("Expedição pausada", "Expedition paused"));
            menu.resume = AddButton(menu.actions, CampaignText.Pick("Continuar", "Resume"), 108, menu.Toggle, true);
            menu.openSettings = AddButton(menu.actions, CampaignText.Pick("Configurações", "Settings"), 37,
                () => menu.ShowSettings(true));
            AddButton(menu.actions, CampaignText.Pick("Reiniciar missão", "Restart mission"), -34, () => mission.ExitPause(CampaignMissionRuntime.PauseExit.Restart));
            string baseCaption = CampaignText.Pick("Voltar à base", "Go to base");
            menu.goToBase = AddButton(menu.actions, baseCaption, -105, () =>
            {
                if (mission.AwaitingExtraction) mission.ExitPause(CampaignMissionRuntime.PauseExit.Base);
                else menu.ConfirmBase(true);
            });
            AddButton(menu.actions, CampaignText.Pick("Menu principal", "Main menu"), -176, () => mission.ExitPause(CampaignMissionRuntime.PauseExit.Title));

            menu.confirmExit = Page(CampaignText.Pick("Voltar à base?", "Go to base?"));
            var warning = MakeLabel(menu.confirmExit, style, CampaignText.Pick(
                "Você perderá as recompensas desta tentativa.",
                "You will lose the rewards from this attempt."), 25f);
            UIChrome.Place(warning.rectTransform, UIChrome.Center, 0, 62, 370, 108);
            menu.cancelExit = AddButton(menu.confirmExit, CampaignText.Pick("Cancelar", "Cancel"), -57, () => menu.ConfirmBase(false), true);
            AddButton(menu.confirmExit, baseCaption, -133, () => mission.ExitPause(CampaignMissionRuntime.PauseExit.Base));
            menu.confirmExit.gameObject.SetActive(false);

            var settings = FindFirstObjectByType<GameDataAndSettings>();
            menu.openSettings.interactable = settings && settings.audioMixer;
            if (menu.openSettings.interactable)
            {
                menu.audioPage = Page(CampaignText.Pick("Configurações", "Settings"));
                menu.firstVolume = AddVolume(CampaignText.Pick("Música", "Music"), 78, settings.MUSIC_VOLUME_NAME,
                    settings.musicVolume, value => settings.musicVolume = value);
                AddVolume(CampaignText.Pick("Efeitos", "Effects"), 10, settings.SFX_VOLUME_NAME,
                    settings.sfxVolume, value => settings.sfxVolume = value);
                AddVolume("Interface", -58, settings.UI_VOLUME_NAME,
                    settings.uiVolume, value => settings.uiVolume = value);
                AddButton(menu.audioPage, CampaignText.Pick("Voltar", "Back"), -141, () => menu.ShowSettings(false), true);
                menu.audioPage.gameObject.SetActive(false);
            }

            RectTransform Page(string caption)
            {
                var page = new GameObject(caption, typeof(RectTransform)).GetComponent<RectTransform>();
                page.SetParent(panel.transform, false);
                UIChrome.Stretch(page);
                var title = MakeLabel(page, style, caption, 34f);
                UIChrome.Place(title.rectTransform, UIChrome.Center, 0, 183, 410, 58);
                UIChrome.Type(title, 36, true);
                return page;
            }

            Slider AddVolume(string caption, float y, string key, float initial, System.Action<float> update)
            {
                var label = MakeLabel(menu.audioPage, style, caption, 22);
                UIChrome.Type(label, 22, true);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                UIChrome.Place(label.rectTransform, UIChrome.Center, -115, y, 123, 40);
                var area = UIChrome.Layer(menu.audioPage, caption, Color.clear);
                UIChrome.Place(area.rectTransform, UIChrome.Center, 63, y, 232, 44);
                area.raycastTarget = true;
                var track = UIChrome.Layer(area.transform, "Track", Color.white);
                UIChrome.Place(track.rectTransform, UIChrome.Center, 0, 0, 210, 16);
                UIChrome.Slice(track, UIChrome.T.slider, Color.white);
                var fill = UIChrome.Layer(track.transform, "Fill", Color.white);
                UIChrome.Slice(fill, UIChrome.T.sliderFill, Color.white);
                var handle = UIChrome.Layer(track.transform, "Handle", Color.white);
                UIChrome.Icon(handle, UIChrome.T.sliderDiamondHandle, Color.white);
                handle.rectTransform.sizeDelta = new Vector2(32, 16);
                var slider = area.gameObject.AddComponent<Slider>();
                slider.targetGraphic = handle;
                slider.handleRect = handle.rectTransform;
                slider.fillRect = fill.rectTransform;
                slider.minValue = -34;
                slider.maxValue = 0;
                slider.wholeNumbers = true;
                if (settings.audioMixer.GetFloat(key, out float live)) initial = live;
                slider.SetValueWithoutNotify(initial);
                slider.onValueChanged.AddListener(position =>
                {
                    float db = position < -33 ? -85 : position;
                    settings.audioMixer.SetFloat(key, db);
                    update(db);
                    PlayerPrefs.SetFloat(key, db);
                    menu.volumeChanged = true;
                });
                return slider;
            }

            Button AddButton(Transform page, string caption, float y, UnityEngine.Events.UnityAction click, bool primary = false)
            {
                var art = UIChrome.Layer(page, caption, Color.white);
                art.raycastTarget = true;
                UIChrome.Place(art.rectTransform, UIChrome.Center, 0, y, 338, 58);
                var button = art.gameObject.AddComponent<Button>();
                button.targetGraphic = art;
                var label = MakeLabel(art.transform, style, caption, 27f);
                Place(label.rectTransform, art.transform, Vector2.zero, new Vector2(318, 54));
                button.onClick.AddListener(click);
                CampaignButtonFeedback.Attach(button);
                UIChrome.Action(button, primary);
                return button;
            }
            screen.SetActive(false);
            return menu;
        }

        private void ConfirmBase(bool open)
        {
            actions.gameObject.SetActive(!open);
            confirmExit.gameObject.SetActive(open);
            EventSystem.current?.SetSelectedGameObject(open ? cancelExit.gameObject : goToBase.gameObject);
        }

        private void ShowSettings(bool open)
        {
            actions.gameObject.SetActive(!open);
            audioPage.gameObject.SetActive(open);
            EventSystem.current?.SetSelectedGameObject(open ? firstVolume.gameObject : openSettings.gameObject);
        }

        internal void Toggle()
        {
            if (CampaignMissionVignette.IsLoading || CampaignInterface.Switching) return;
            if (gameObject.activeSelf)
            {
                if (confirmExit.gameObject.activeSelf)
                {
                    ConfirmBase(false);
                    return;
                }
                if (audioPage && audioPage.gameObject.activeSelf)
                {
                    ShowSettings(false);
                    return;
                }
                CampaignAudio.Play(CampaignSound.Resume, .3f, replacesClick: true);
                CampaignInterface.SwitchPanel(() => gameObject.SetActive(false));
                return;
            }
            if (Time.timeScale <= 0f) return;
            CampaignAudio.Play(CampaignSound.Pause, .3f, replacesClick: true);
            previousTimeScale = Time.timeScale;
            couldMove = player.MovementInputEnabled;
            previousSelection = EventSystem.current?.currentSelectedGameObject;
            player.SetCanMove(false);
            Time.timeScale = 0f;
            gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(resume.gameObject);
        }

        private void OnDisable()
        {
            if (volumeChanged)
            {
                PlayerPrefs.Save();
                volumeChanged = false;
            }
            if (previousTimeScale <= 0f) return;
            Time.timeScale = previousTimeScale;
            previousTimeScale = 0f;
            if (player != null) player.SetCanMove(couldMove);
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        }

        private static TMP_Text MakeLabel(Transform parent, TMP_Text style, string text, float size)
        {
            var label = new GameObject(text, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            if (style != null) label.font = style.font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
