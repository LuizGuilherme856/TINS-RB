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
        private Selectable firstSettings;
        private float previousTimeScale;
        private bool couldMove, volumeChanged;
        private GameObject previousSelection;
        private int toggledFrame = -1;

        private System.Action leaveShipSettings;

        internal static void ShowShipSettings(TMP_Text style, System.Action onClose)
        {
            var menu = Create(null, null, style);
            if (!menu.audioPage)
            {
                Destroy(menu.gameObject);
                onClose();
                CampaignControlMenu.Open();
                return;
            }
            menu.leaveShipSettings = onClose;
            menu.gameObject.SetActive(true);
            menu.ShowSettings(true);
        }

        internal static CampaignMissionPause Create(CampaignMissionRuntime mission, PlayerInputHandler player, TMP_Text style)
        {
            var screen = new GameObject("Pausa da expedição", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            if (mission) screen.transform.SetParent(mission.transform, false);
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
            bool dev = mission && CampaignDev.Available;
            Place(panel.rectTransform, screen.transform, Vector2.zero, new Vector2(480f, dev ? 552f : 490f));
            panel.color = new Color32(31, 21, 41, 255);
            UIChrome.Panel(panel);
            var captions = new System.Collections.Generic.Dictionary<string, string>();
            var fonts = new System.Collections.Generic.Dictionary<TMP_Text, TMP_FontAsset>();
            string Translate(string key)
            {
                string caption = CampaignText.Get(key);
                captions[caption] = key;
                return caption;
            }
            void ChangeLanguage()
            {
                var previous = captions;
                captions = new System.Collections.Generic.Dictionary<string, string>();
                CampaignText.ChangeLanguage();
                foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (!previous.TryGetValue(label.text, out string key)) continue;
                    if (!fonts.TryGetValue(label, out var font)) fonts[label] = font = TinsTextStyle.Original(label);
                    label.font = CampaignText.Face(font);
                    TinsTextStyle.Bind(label);
                    label.text = Translate(key);
                }
            }
            menu.actions = Page(Translate("mission.pause.expedition.paused"));
            menu.resume = AddButton(menu.actions, Translate("mission.pause.resume"), 123, menu.Toggle, true);
            menu.openSettings = AddButton(menu.actions, Translate("mission.pause.settings"), 61,
                () => menu.ShowSettings(true));
            AddButton(menu.actions, Translate("mission.pause.restart.mission"), -1, () => mission.ExitPause(CampaignMissionRuntime.PauseExit.Restart));
            AddButton(menu.actions, AchievementMenu.Caption("title"), -59, AchievementMenu.Open);
            string baseCaption = Translate("mission.pause.go.to.base");
            menu.goToBase = AddButton(menu.actions, baseCaption, -125, () =>
            {
                if (mission.AwaitingExtraction) mission.ExitPause(CampaignMissionRuntime.PauseExit.Base);
                else menu.ConfirmBase(true);
            });
            AddButton(menu.actions, Translate("mission.pause.main.menu"), -187, () => mission.ExitPause(CampaignMissionRuntime.PauseExit.Title));
            if (dev)
            {
                AddButton(menu.actions, CampaignDev.Caption, -249, CampaignDevMenu.Open);
                menu.actions.anchoredPosition = Vector2.up * 31;
            }

            menu.confirmExit = Page(Translate("mission.pause.confirm.base"));
            var warning = MakeLabel(menu.confirmExit, style, Translate("mission.pause.you.will.lose.the.rewards.from"), 25f);
            UIChrome.Place(warning.rectTransform, UIChrome.Center, 0, 62, 370, 108);
            menu.cancelExit = AddButton(menu.confirmExit, Translate("mission.pause.cancel"), -57, () => menu.ConfirmBase(false), true);
            AddButton(menu.confirmExit, baseCaption, -133, () => mission.ExitPause(CampaignMissionRuntime.PauseExit.Base));
            menu.confirmExit.gameObject.SetActive(false);

            var settings = FindFirstObjectByType<GameDataAndSettings>();
            menu.audioPage = Page(Translate("mission.pause.settings"));
            if (settings && settings.audioMixer)
            {
                menu.firstVolume = AddVolume(Translate("mission.pause.music"), 135, settings.MUSIC_VOLUME_NAME,
                    settings.musicVolume, value => settings.musicVolume = value);
                AddVolume(Translate("mission.pause.effects"), 87, settings.SFX_VOLUME_NAME,
                    settings.sfxVolume, value => settings.sfxVolume = value);
                AddVolume("Interface", 39, settings.UI_VOLUME_NAME,
                    settings.uiVolume, value => settings.uiVolume = value);
            }
            var language = AddButton(menu.audioPage, Translate("options.language"), -12, ChangeLanguage);
            menu.firstSettings = menu.firstVolume ? menu.firstVolume : language;
            AddButton(menu.audioPage, Translate("controls.title"), -66, CampaignControlMenu.Open);
            AddButton(menu.audioPage, Translate("access.title"), -120, CampaignAccess.Open);
            AddButton(menu.audioPage, Translate("mission.pause.back"), -174, () => menu.ShowSettings(false), true);
            LinkRows(menu.audioPage);
            menu.audioPage.gameObject.SetActive(false);

            LinkRows(menu.actions);
            LinkRows(menu.confirmExit);

            // Keep navigation on this page. Automatic navigation can pick a hidden legacy menu.
            static void LinkRows(RectTransform page)
            {
                var rows = page.GetComponentsInChildren<Selectable>(true);
                for (int i = 0; i < rows.Length; i++)
                    rows[i].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = i > 0 ? rows[i - 1] : null,
                        selectOnDown = i + 1 < rows.Length ? rows[i + 1] : null
                    };
            }

            RectTransform Page(string caption)
            {
                var page = new GameObject(caption, typeof(RectTransform)).GetComponent<RectTransform>();
                page.SetParent(panel.transform, false);
                UIChrome.Stretch(page);
                var title = MakeLabel(page, style, caption, 34f);
                UIChrome.Place(title.rectTransform, UIChrome.Center, 0, 193, 410, 58);
                UIChrome.Title(title, 36);
                return page;
            }

            Slider AddVolume(string caption, float y, string key, float initial, System.Action<float> update) =>
                VolumeControl(menu.audioPage, style, settings.audioMixer, () => menu.volumeChanged = true,
                    out _, caption, y, key, initial, update);

            Button AddButton(Transform page, string caption, float y, UnityEngine.Events.UnityAction click, bool primary = false)
            {
                var art = UIChrome.Layer(page, caption, Color.white);
                art.raycastTarget = true;
                UIChrome.Place(art.rectTransform, UIChrome.Center, 0, y, 338, page == menu.audioPage ? 50 : 58);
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
            if (!open && leaveShipSettings != null)
            {
                gameObject.SetActive(false);
                leaveShipSettings();
                Destroy(gameObject);
                return;
            }
            actions.gameObject.SetActive(!open);
            audioPage.gameObject.SetActive(open);
            EventSystem.current?.SetSelectedGameObject(open ? firstSettings.gameObject : openSettings.gameObject);
        }

        internal void Toggle()
        {
            if (CampaignMissionVignette.IsLoading || CampaignInterface.Switching ||
                CampaignPanel.Blocking || CampaignControlMenu.Blocking || AchievementMenu.Blocking || toggledFrame == Time.frameCount) return;
            toggledFrame = Time.frameCount;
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

        private void Update()
        {
            if (CampaignPanel.Blocking || CampaignControlMenu.Blocking || AchievementMenu.Blocking) return;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (EventSystem.current && !EventSystem.current.currentSelectedGameObject && pad != null &&
                (pad.leftStick.ReadValue().sqrMagnitude > .25f || pad.dpad.ReadValue() != Vector2.zero))
                EventSystem.current.SetSelectedGameObject(confirmExit.gameObject.activeSelf ? cancelExit.gameObject :
                    audioPage && audioPage.gameObject.activeSelf ? firstVolume.gameObject : resume.gameObject);
            if (CampaignControls.Back) Toggle();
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

        internal static Slider VolumeControl(RectTransform parent, TMP_Text style, UnityEngine.Audio.AudioMixer mixer,
            System.Action changed, out TMP_Text label, string caption, float y, string key, float initial, System.Action<float> update)
        {
            label = MakeLabel(parent, style, caption, 22);
            UIChrome.Type(label, 22, true);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            UIChrome.Place(label.rectTransform, UIChrome.Center, -115, y, 123, 40);
            var area = UIChrome.Layer(parent, caption, Color.clear);
            UIChrome.Place(area.rectTransform, UIChrome.Center, 63, y, 232, 44);
            area.raycastTarget = true;
            var track = UIChrome.Layer(area.transform, "Track", Color.white);
            UIChrome.Place(track.rectTransform, UIChrome.Center, 0, 0, 210, 16);
            UIChrome.Slice(track, UIChrome.T.slider, Color.white);
            var fill = UIChrome.Layer(track.transform, "Fill", Color.white);
            UIChrome.Slice(fill, UIChrome.T.sliderFill, Color.white);
            var handle = UIChrome.Layer(track.transform, "Handle", Color.white);
            UIChrome.Icon(handle, UIChrome.T.sliderDiamondHandle, Color.white, 3);
            handle.rectTransform.sizeDelta = new Vector2(38, 22);
            handle.rectTransform.anchoredPosition = Vector2.zero;
            var slider = area.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.handleRect = handle.rectTransform;
            slider.fillRect = fill.rectTransform;
            slider.minValue = -34;
            slider.maxValue = 0;
            slider.wholeNumbers = true;
            if (mixer.GetFloat(key, out float live)) initial = live;
            slider.SetValueWithoutNotify(initial);
            slider.onValueChanged.AddListener(position =>
            {
                float db = position < -33 ? -85 : position;
                mixer.SetFloat(key, db);
                update(db);
                PlayerPrefs.SetFloat(key, db);
                changed();
            });
            return slider;
        }

        private static TMP_Text MakeLabel(Transform parent, TMP_Text style, string text, float size)
        {
            var label = new GameObject(text, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.font = CampaignText.Face(UIChrome.T.body);
            label.text = text;
            TinsTextStyle.Bind(label);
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
