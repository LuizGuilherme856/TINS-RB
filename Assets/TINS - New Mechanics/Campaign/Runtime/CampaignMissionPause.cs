using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal sealed class CampaignMissionPause : MonoBehaviour
    {
        private PlayerInputHandler player;
        private Button resume;
        private float previousTimeScale;
        private bool couldMove;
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
            Place(panel.rectTransform, screen.transform, Vector2.zero, new Vector2(450f, 354f));
            panel.color = new Color32(31, 21, 41, 255);
            var title = MakeLabel(panel.transform, style, CampaignText.Pick("Expedição pausada", "Expedition paused"), 34f);
            Place(title.rectTransform, panel.transform, new Vector2(0, 116), new Vector2(394, 58));

            UIChrome.Panel(panel);
            UIChrome.Type(title,36,true);
            menu.resume = AddButton(CampaignText.Pick("Continuar", "Resume"), 38, menu.Toggle, true);
            AddButton(CampaignText.Pick("Reiniciar missão", "Restart mission"), -35, () => mission.ExitPause(true));
            AddButton(CampaignText.Pick("Menu principal", "Main menu"), -108, () => mission.ExitPause(false));

            Button AddButton(string caption, float y, UnityEngine.Events.UnityAction click, bool primary = false)
            {
                var art = UIChrome.Layer(panel.transform, caption, Color.white);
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

        internal void Toggle()
        {
            if (CampaignMissionVignette.IsLoading || CampaignInterface.Switching) return;
            if (gameObject.activeSelf)
            {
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
