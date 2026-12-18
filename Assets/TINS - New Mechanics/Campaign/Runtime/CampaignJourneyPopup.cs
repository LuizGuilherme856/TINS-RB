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
    public sealed class CampaignJourneyPopup : MonoBehaviour
    {
        private static CampaignJourneyPopup active;
        private static int closedFrame = -1;
        public static bool IsOpen => active != null || Time.frameCount == closedFrame;

        internal const string RechargeHint = "flash-recharge-timing";

        // The tutorial pauses the actual yellow window. Use the normal Flash action
        // and charge check, including remapped buttons, without firing another beam.
        internal static void PracticeRecharge(PlayerInputHandler source)
        {
            if (!active || active.hintKey != RechargeHint || active.player != source ||
                active.openedFrame == Time.frameCount ||
                !source.TryGetComponent(out BeamMeleeUsesManager charges) || !charges.IsPerfectRechargeWindow) return;

            charges.TryConsumeUse();
            if (charges.LastNoChargeAttemptSucceeded) active.Dismiss();
        }

        private CampaignProfile profile;
        private string hintKey;
        private Action onClosed;
        private PlayerInputHandler player;
        private PopupTutorialManager template;
        private PopupTutorialData hint;
        private TMP_Text body;
        private TMP_Text advance;
        private GameObject previousSelection;
        private float previousTimeScale;
        private bool couldMove;
        private bool pauseWasBlocked;
        private int openedFrame;
        private Transform target;
        private RectTransform arrow;
        private RectTransform messageBox;
        private BaseStationInteractable station;
        private bool belowTarget;
        private Func<Vector3> targetPoint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            active = null;
            closedFrame = -1;
        }

        public static bool Show(CampaignProfile profile, string key, Action onClosed = null, Transform target = null, bool belowTarget = false, Func<Vector3> targetPoint = null)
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
            modal.target = target;
            modal.belowTarget = belowTarget;
            modal.targetPoint = targetPoint;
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
            CampaignAudio.Request(CampaignCue.Popup);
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
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            GetComponent<Image>().color = new Color(.035f, .02f, .055f, .25f);

            if (target != null)
            {
                station = target.GetComponent<BaseStationInteractable>();
                var marker = new GameObject("Seta da dica", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                marker.texture = Resources.Load<Texture2D>("Journey/arrow");
                marker.color = UIChrome.T.gold;
                marker.raycastTarget = false;
                arrow = marker.rectTransform;
                Place(arrow, transform, Vector2.zero, station ? new Vector2(75f, 85f) : new Vector2(60f, 68f));
            }

            var panel = new GameObject("Caixa", typeof(RectTransform), typeof(UISpeechBackground)).GetComponent<UISpeechBackground>();
            Place(panel.rectTransform, transform, Vector2.zero, new Vector2(558f, 156f));
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(.5f, 0f);
            messageBox = panel.rectTransform;
            messageBox.anchoredPosition = new Vector2(0f, 224f);
            panel.raycastTarget = false;

            body = Label("Instrução", panel.transform, template.BodyStyle, new Vector2(0, 21), new Vector2(510, 90), 29f);
            advance = Label("Continuar", panel.transform, template.BodyStyle, new Vector2(0, -49), new Vector2(430, 28), 20f);
            UIChrome.Panel(panel, UIChrome.T.speech, true);
            UIChrome.Type(body, 25);
            UIChrome.Type(advance, 19, true, UIChrome.T.gold);
            if (hintKey == "flash-purchased")
            {
                var demo = new GameObject("Demonstração do Flash", typeof(RectTransform), typeof(CanvasRenderer), typeof(CampaignFlashDemo))
                    .GetComponent<CampaignFlashDemo>();
                Place(demo.rectTransform, transform, Vector2.zero, new Vector2(326, 106));
                demo.rectTransform.anchorMin = demo.rectTransform.anchorMax = new Vector2(.5f, 0f);
                demo.rectTransform.anchoredPosition = new Vector2(0, 366);
                demo.raycastTarget = false;
            }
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

        private Image interactionKey;

        private void RefreshPrompt()
        {
            var device = player != null ? player.CurrentPromptDevice : InputPromptDeviceType.KeyboardMouse;
            string message = hint.GetDescription(CampaignText.Current);
            const string interact = "{INTERACTION_BUTTON}";
            string reload = device switch
            {
                InputPromptDeviceType.KeyboardMouse => "R",
                InputPromptDeviceType.PlayStation => CampaignText.Pick("Quadrado", "Square"),
                InputPromptDeviceType.NintendoSwitch => "Y",
                _ => "X"
            };
            message = message.Replace("{RELOAD_KEY}", reload)
                .Replace("{TIMING_KEY}", device == InputPromptDeviceType.KeyboardMouse
                    ? CampaignText.Pick("E ou Espaço", "E or Space") : interact);
            bool keyboard = device == InputPromptDeviceType.KeyboardMouse && message.Contains(interact);
            if (interactionKey) interactionKey.gameObject.SetActive(false);
            if (keyboard)
            {
                // Reserve a cell on the actual text line, including when the hint wraps.
                string key = template.ReplaceButtonPlaceholders(interact, device, useTMP: false);
                const string cell = "<link=key><mspace=46px><color=#FFFFFF00>M</color></mspace></link>";
                body.text = template.ReplaceButtonPlaceholders(message.Replace(interact, cell), device, frameTextPrompts: true);
                body.ForceMeshUpdate();
                if (body.textInfo.linkCount > 0)
                {
                    var letter = body.textInfo.characterInfo[body.textInfo.linkInfo[0].linkTextfirstCharacterIndex];
                    if (!interactionKey) interactionKey = CampaignPrompt.Key(body.transform, key, 0, 0);
                    interactionKey.rectTransform.anchoredPosition = new Vector2(
                        letter.xAdvance - 23f, (letter.ascender + letter.descender) * .5f);
                    interactionKey.gameObject.SetActive(true);
                }
            }
            else body.text = template.ReplaceButtonPlaceholders(message, device, frameTextPrompts: true);
            // Keep submit inside the modal even while the pointer has no button focused.
            advance.text = device == InputPromptDeviceType.KeyboardMouse
                ? CampaignText.Pick("ESPAÇO   ·   CONTINUAR", "SPACE   ·   CONTINUE")
                : template.ReplaceButtonPlaceholders("{INTERACTION_BUTTON}", device) + CampaignText.Pick("   CONTINUAR", "   CONTINUE");
            EventSystem.current?.SetSelectedGameObject(gameObject);
        }

        private void PositionArrow()
        {
            if (arrow == null) return;
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                arrow.gameObject.SetActive(false);
                return;
            }

            Camera camera = target is RectTransform rect ? rect.GetComponentInParent<Canvas>()?.worldCamera : Camera.main;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, targetPoint?.Invoke() ?? (station ? station.HintAnchor : target.position));
            RectTransform root = (RectTransform)transform;
            var canvas = GetComponent<Canvas>();
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out Vector2 local);
            float dir = belowTarget ? -1f : 1f;
            float offset = station ? 52f : 66f;
            local.y += dir * offset;
            float fromBottom = local.y - root.rect.yMin;
            local.y += dir * 6f * Mathf.Sin(Time.unscaledTime * 7f);
            arrow.anchoredPosition = new Vector2(Mathf.Clamp(local.x, root.rect.xMin + 34f, root.rect.xMax - 34f),
                Mathf.Clamp(local.y, root.rect.yMin + 40f, root.rect.yMax - 40f));
            // Keep low map markers and enemies visible above the message.
            if (!station && messageBox && Mathf.Abs(local.x) < 320f && fromBottom < 390f && hintKey != "flash-purchased")
                messageBox.anchoredPosition = new Vector2(0f, fromBottom < 310f ? root.rect.height - 130f : 150f);
            arrow.localRotation = Quaternion.Euler(0, 0, belowTarget ? 180f : 0f);
        }

        private void LateUpdate()
        {
            if (active != this) return;
            Time.timeScale = 0f;
            PositionArrow();
            if (Keyboard.current?.spaceKey.wasPressedThisFrame == true ||
                (player && player.CurrentPromptDevice != InputPromptDeviceType.KeyboardMouse &&
                 Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
                Dismiss();
        }

        private void Dismiss()
        {
            if (active != this || Time.frameCount == openedFrame) return;
            CampaignAudio.Request(CampaignCue.Back);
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
