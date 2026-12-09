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
        private Sprite frame;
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
            EventSystem.current?.SetSelectedGameObject(modal.skip.gameObject);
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
            panel.color = new Color32(17, 12, 23, 251);
            panel.raycastTarget = false;

            // The original card bakes its illustration slot into the center. Reuse its outer frame for text-only hints.
            Sprite original = template.WindowSprite;
            if (original != null)
            {
                Rect source = original.rect;
                Rect border = new Rect(source.x + 17, source.y + 90, 260, 328);
                frame = Sprite.Create(original.texture, border, new Vector2(.5f, .5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
                var outline = new GameObject("Moldura", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                Place(outline.rectTransform, panel.transform, Vector2.zero, panel.rectTransform.sizeDelta);
                outline.sprite = frame;
                outline.type = Image.Type.Sliced;
                outline.fillCenter = false;
                outline.raycastTarget = false;
            }
            body = Label("Instrução", panel.transform, template.BodyStyle, new Vector2(0, 23), new Vector2(510, 88), 29f);
            var action = new GameObject("Pular dica", typeof(RectTransform), typeof(Image), typeof(Button));
            var hit = action.GetComponent<Image>();
            Place(hit.rectTransform, panel.transform, new Vector2(0, -46), new Vector2(190, 42));
            hit.color = new Color(.20f, .105f, .24f, .98f);
            skip = action.GetComponent<Button>();
            skip.targetGraphic = hit;
            var navigation = skip.navigation;
            navigation.mode = Navigation.Mode.None;
            skip.navigation = navigation;
            skip.onClick.AddListener(Dismiss);
            var text = Label("Rótulo", action.transform, template.ButtonStyle, Vector2.zero, new Vector2(204, 44), 28f);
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
        }

        private void LateUpdate()
        {
            if (active != this) return;
            Time.timeScale = 0f;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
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
            if (frame != null) Destroy(frame);
        }
    }
}
