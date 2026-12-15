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

        internal static CampaignMissionPause Create(Transform parent, PlayerInputHandler player, TMP_Text style)
        {
            var screen = new GameObject("Pausa da expedição", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            screen.transform.SetParent(parent, false);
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
            Place(panel.rectTransform, screen.transform, Vector2.zero, new Vector2(420f, 190f));
            panel.color = new Color32(31, 21, 41, 255);
            var title = MakeLabel(panel.transform, style, "Expedição pausada", 34f);
            Place(title.rectTransform, panel.transform, new Vector2(0, 44), new Vector2(380, 58));

            var button = new GameObject("Continuar", typeof(RectTransform), typeof(Image), typeof(Button));
            var art = button.GetComponent<Image>();
            art.color = new Color32(120, 68, 108, 255);
            Place(art.rectTransform, panel.transform, new Vector2(0, -40), new Vector2(260, 60));
            var label = MakeLabel(button.transform, style, "Continuar", 27f);
            Place(label.rectTransform, button.transform, Vector2.zero, new Vector2(250, 56));
            menu.resume = button.GetComponent<Button>();
            menu.resume.onClick.AddListener(menu.Toggle);
            CampaignButtonFeedback.Attach(menu.resume);
            UIChrome.Panel(panel);
            UIChrome.Type(title,36,true);
            UIChrome.Action(menu.resume,true);
            screen.SetActive(false);
            return menu;
        }

        internal void Toggle()
        {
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
