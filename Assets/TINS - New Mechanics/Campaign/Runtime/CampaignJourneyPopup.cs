using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TINS.Campaign
{
    /// <summary>Hosts Raining Blood's tutorial art, prompt glyphs and tutorial data above the campaign panels.</summary>
    [DefaultExecutionOrder(11000)]
    public sealed class CampaignJourneyPopup : MonoBehaviour, IPointerClickHandler
    {
        private static CampaignJourneyPopup active;
        private static int closedFrame = -1;
        public static bool IsOpen => active != null || Time.frameCount == closedFrame;

        private CampaignProfile profile;
        private string hintKey;
        private Action onClosed;
        private PlayerInputHandler player;
        private PopupTutorialManager template;
        private PopupTutorialData hint;
        private TMP_Text body;
        private Button skip;
        private GameObject previousSelection;
        private float previousTimeScale;
        private bool couldMove;
        private bool pauseWasBlocked;
        private int openedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            active = null;
            closedFrame = -1;
        }

        public static bool Show(CampaignProfile profile, string key, Action onClosed = null)
        {
            if (profile == null || profile.HasJourneyHint(key) || IsOpen || CampaignMissionVignette.IsLoading)
                return false;

            var template = FindFirstObjectByType<PopupTutorialManager>(FindObjectsInactive.Include);
            var data = Resources.Load<PopupTutorialData>("Journey/" + key);
            if (template == null || data == null)
            {
                Debug.LogError("Dica de campanha indisponível: " + key);
                return false;
            }

            var root = new GameObject("Dica da jornada", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            var modal = root.AddComponent<CampaignJourneyPopup>();
            active = modal;
            modal.profile = profile;
            modal.hintKey = key;
            modal.onClosed = onClosed;
            modal.template = template;
            modal.hint = data;
            modal.openedFrame = Time.frameCount;
            modal.previousTimeScale = Time.timeScale;
            modal.previousSelection = EventSystem.current?.currentSelectedGameObject;
            modal.player = FindFirstObjectByType<PlayerInputHandler>();
            if (modal.player != null)
            {
                modal.couldMove = modal.player.MovementInputEnabled;
                modal.pauseWasBlocked = modal.player.PauseInputBlocked;
                modal.player.SetCanMove(false);
                modal.player.SetPauseInputBlocked(true);
                modal.player.OnControllerChange += modal.RefreshPrompt;
            }
            Time.timeScale = 0f;
            modal.Build();
            modal.RefreshPrompt();
            return true;
        }

        private void Build()
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32500;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            GetComponent<Image>().color = new Color(.035f, .02f, .055f, .25f);

            var panel = new GameObject("Caixa", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Place(panel.rectTransform, transform, Vector2.zero, new Vector2(558f, 156f));
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(.5f, 0f);
            panel.rectTransform.anchoredPosition = new Vector2(0f, 94f);
            var frame = template.JourneyPanelSprite;
            panel.sprite = frame;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 2f;
            panel.color = frame != null ? Color.white : new Color32(23, 13, 22, 255);
            panel.raycastTarget = false;

            body = Label("Instrução", panel.transform, template.BodyStyle, new Vector2(0, 21), new Vector2(510, 90), 29f);
            var action = new GameObject("Pular dica", typeof(RectTransform), typeof(Image), typeof(Button));
            var hit = action.GetComponent<Image>();
            Place(hit.rectTransform, panel.transform, new Vector2(0, -47), new Vector2(144, 40));
            hit.sprite = frame;
            hit.type = Image.Type.Sliced;
            hit.pixelsPerUnitMultiplier = 2.5f;
            hit.color = frame != null ? Color.white : new Color32(65, 61, 88, 255);
            skip = action.GetComponent<Button>();
            skip.targetGraphic = hit;
            CampaignButtonFeedback.Attach(skip);
            var colors = skip.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color32(192, 177, 209, 255);
            colors.fadeDuration = .08f;
            skip.colors = colors;
            var navigation = skip.navigation;
            navigation.mode = Navigation.Mode.None;
            skip.navigation = navigation;
            skip.onClick.AddListener(Dismiss);
            var text = Label("Rótulo", action.transform, template.BodyStyle, Vector2.zero, hit.rectTransform.sizeDelta, 22f);
            text.color = new Color32(191, 183, 204, 255);
            text.text = "Pular dica";
        }

        private static TMP_Text Label(string name, Transform parent, TMP_Text style, Vector2 at, Vector2 size, float fontSize)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            Place(text.rectTransform, parent, at, size);
            text.font = style.font;
            text.spriteAsset = style.spriteAsset;
            text.color = style.color;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private void RefreshPrompt()
        {
            var device = player != null ? player.CurrentPromptDevice : InputPromptDeviceType.KeyboardMouse;
            body.text = template.ReplaceButtonPlaceholders(hint.GetDescription(Language.portuguese), device, frameTextPrompts: true);
            // Keep submit inside the modal even while the pointer has no button focused.
            EventSystem.current?.SetSelectedGameObject(device == InputPromptDeviceType.KeyboardMouse ? gameObject : skip.gameObject);
        }

        private void LateUpdate()
        {
            if (active != this) return;
            Time.timeScale = 0f;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard?.tabKey.wasPressedThisFrame == true)
                EventSystem.current?.SetSelectedGameObject(skip.gameObject);
            else if ((player == null || player.CurrentPromptDevice == InputPromptDeviceType.KeyboardMouse) &&
                     Mouse.current != null && Mouse.current.delta.ReadValue() != Vector2.zero &&
                     EventSystem.current?.currentSelectedGameObject == skip.gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);
            if (keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.enterKey.wasPressedThisFrame == true ||
                pad?.buttonEast.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true)
                Dismiss();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Dismiss();
        }

        private void Dismiss()
        {
            if (active != this || Time.frameCount == openedFrame) return;
            profile.MarkJourneyHint(hintKey);
            profile.Save();
            Restore();
            Destroy(gameObject);
            onClosed?.Invoke();
        }

        private void Restore()
        {
            active = null;
            closedFrame = Time.frameCount;
            if (player != null)
            {
                player.OnControllerChange -= RefreshPrompt;
                player.SetCanMove(couldMove);
                player.SetPauseInputBlocked(pauseWasBlocked);
            }
            Time.timeScale = previousTimeScale;
            var selection = previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null;
            EventSystem.current?.SetSelectedGameObject(selection);
        }

        private void OnDestroy()
        {
            if (active == this) Restore();
        }
    }
}
