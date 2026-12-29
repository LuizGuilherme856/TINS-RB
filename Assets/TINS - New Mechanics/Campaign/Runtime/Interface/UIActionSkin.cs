using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    [DisallowMultipleComponent]
    internal sealed class UIActionSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISubmitHandler, ISelectHandler, IDeselectHandler
    {
        private Button button;
        private Image face, focus;
        private TMP_Text submitGlyph;
        private int inputRevision = -1;
        private TMP_Text label;
        private bool primary, hover, held, selected;
        internal bool ShowSubmitGlyph { get; set; } = true;
        private float pressUntil;
        private int state = -1;
        private Color? hint;

        internal void Bind(Button owner, Image background, bool important)
        {
            button = owner;
            primary = important;
            face = background;
            button.transition = Selectable.Transition.None;
            if (button.targetGraphic) button.targetGraphic.canvasRenderer.SetColor(Color.white);
            face.CrossFadeColor(Color.white,0,true,true);
            face.canvasRenderer.SetColor(Color.white);
            label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                // Scale the type with the control height, including nested canvases such as the planet card.
                float size = Mathf.Round(face.rectTransform.rect.height * T.buttonSize / 18f);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.alignment = TextAlignmentOptions.Center;
                label.margin = Vector4.zero;
                Type(label, Mathf.Max(16, size), true);
                label.fontSizeMin = Mathf.Min(14f,label.fontSizeMin);
            }
            Slice(face, primary ? T.primary : T.button, Color.white);
            focus = Layer(face.transform, "Foco", T.gold);
            Stretch(focus.rectTransform, -UIPixelMetric.Unit(face.rectTransform) * 2);
            Slice(focus, T.focusFrames[0], T.gold);
            selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            Redraw();
        }

        internal void AlignLabel(float unit)
        {
            if (!label || label.rectTransform == face.rectTransform) return;
            // Center over the printable surface. The primary sprite has a deep lower bevel.
            float lift = face.sprite == T.primaryDown ? 1.5f :
                         face.sprite == T.primary || face.sprite == T.primaryHover ? 2.5f : .5f;
            label.rectTransform.anchoredPosition = Vector2.up * (lift * unit);
        }

        internal void Accent(Color? color)
        {
            hint = color;
            state = -1;
        }

        private void OnEnable()
        {
            state = -1;
            selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
        }

        private void OnDisable()
        {
            hover = held = selected = false;
            pressUntil = 0;
        }

        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = false;
        public void OnPointerEnter(PointerEventData e) => hover = true;
        public void OnPointerExit(PointerEventData e) => hover = false;
        public void OnPointerDown(PointerEventData e) => held = e.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData e) => held = false;
        public void OnSubmit(BaseEventData e) => pressUntil = Time.unscaledTime + T.transition;
        private void LateUpdate() => Redraw();

        private void RefreshSubmitGlyph()
        {
            bool show = ShowSubmitGlyph && selected && CampaignControls.UsingPad && !CampaignControlMenu.Blocking &&
                button.IsInteractable() && label && !label.text.Contains(CampaignControls.SubmitIcon) && face.rectTransform.rect.width >= 1.4f * face.rectTransform.rect.height;
            if (!show)
            {
                if (submitGlyph) submitGlyph.enabled = false;
                return;
            }
            if (!submitGlyph)
            {
                submitGlyph = new GameObject("Submit glyph", typeof(RectTransform), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>();
                submitGlyph.transform.SetParent(transform, false);
                submitGlyph.spriteAsset = CampaignControls.Icons;
                submitGlyph.alignment = TextAlignmentOptions.Center;
                submitGlyph.raycastTarget = false;
                float side = face.rectTransform.rect.height * .65f;
                // Put prompts beneath horizontal mission choices, beside stacked menu entries.
                if (button.name is "Launch Mission" or "Launch surface mission" or "Back button - Mission")
                    Place(submitGlyph.rectTransform, new Vector2(.5f, 0f), 0f, -side * .55f, side, side);
                else
                    Place(submitGlyph.rectTransform, new Vector2(0f, .5f), -side * .68f, 0f, side, side);
                Type(submitGlyph, side * .85f);
            }
            submitGlyph.enabled = true;
            if (inputRevision != CampaignControls.Revision)
            {
                inputRevision = CampaignControls.Revision;
                submitGlyph.text = CampaignControls.SubmitIcon;
            }
        }

        private void Redraw()
        {
            if (!button) return;
            RefreshSubmitGlyph();
            int next = !button.IsInteractable() ? 4 : held || Time.unscaledTime < pressUntil ? 3 :
                hover ? 2 : selected ? 1 : 0;
            if (next != state)
            {
                state = next;
                bool active = next == 1 || next == 2;
                bool down = next == 3;
                bool disabled = next == 4;
                bool bright = primary && !disabled && !hint.HasValue;
                face.sprite = bright ? down ? T.primaryDown : active ? T.primaryHover : T.primary :
                    down ? T.buttonDown : active ? T.buttonHover : T.button;
                face.color = disabled ? new Color(.72f,.68f,.85f) : Color.white;
                AlignLabel(UIPixelMetric.Unit(face.rectTransform));
                if (label) label.color = disabled ? T.muted : hint ?? (active && !primary ? T.gold : T.ink);
                focus.enabled = active;
                focus.color = next == 2 ? T.light : T.gold;
            }
            if (focus.enabled)
            {
                var frames = T.focusFrames;
                focus.sprite = frames[(int)(Time.unscaledTime / (3 * T.frameDuration)) % frames.Length];
            }
        }
    }
}
