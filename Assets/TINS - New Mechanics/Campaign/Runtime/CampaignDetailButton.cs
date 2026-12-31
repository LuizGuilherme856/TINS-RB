using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Keeps the authored Button, navigation, feedback and onClick handlers.
    internal sealed class CampaignDetailButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISubmitHandler
    {
        private Button button;
        private Image face, padlock;
        private TMP_Text caption, refund;
        private RectTransform content;
        private Sprite normal, focus, down, fixedFace;
        private bool hover, held;
        private float pressedUntil;

        internal void Bind(Button owner, bool primary)
        {
            button = owner;
            face = owner.GetComponent<Image>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            face.color = Color.white;
            face.CrossFadeColor(Color.white,0,true,true);
            face.canvasRenderer.SetColor(Color.white);
            face.raycastTarget = true;
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            content = new GameObject("Content",typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(transform,false);
            Stretch(content);
            caption = CampaignSkillDetail.Label(content,"Action",19,true);
            caption.spriteAsset = CampaignControls.Icons;
            refund = CampaignSkillDetail.Label(content,"Refund value",14,false);
            padlock = Layer(content,"Lock",Color.white);
            padlock.sprite = CampaignSkillDetail.Art("ui/cadeado");
            Place(padlock.rectTransform,Vector2.up,19,-22,14,16);
            string path = primary ? "botoes/comprar" : "botoes/normal";
            normal = CampaignSkillDetail.Art(path);
            focus = CampaignSkillDetail.Art(primary ? path+"-foco" : "botoes/foco");
            down = CampaignSkillDetail.Art(primary ? path+"-pressionado" : "botoes/pressionado");
        }

        internal void Show(string title, string state, string value = "")
        {
            fixedFace = state == null ? null : CampaignSkillDetail.Art("botoes/"+state);
            bool locked = state == "bloqueado";
            padlock.enabled = locked;
            bool split = value.Length > 0;
            caption.text = title;
            Place(caption.rectTransform,Center,locked ? 10 : 0,split ? 11 : 3,locked ? 86 : 112,split ? 21 : 32);
            refund.text = value;
            Place(refund.rectTransform,Center,0,-7,112,17);
            Draw();
        }

        private void OnDisable() { hover = held = false; pressedUntil = 0; }
        public void OnPointerEnter(PointerEventData e) => hover = true;
        public void OnPointerExit(PointerEventData e) => hover = false;
        public void OnPointerDown(PointerEventData e) => held = e.button == PointerEventData.InputButton.Left;
        public void OnPointerUp(PointerEventData e) => held = false;
        public void OnSubmit(BaseEventData e) => pressedUntil = Time.unscaledTime + .12f;
        private void LateUpdate() => Draw();

        private void Draw()
        {
            bool selected = hover || (EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject);
            bool pressed = button.IsInteractable() && (held || Time.unscaledTime < pressedUntil);
            face.sprite = fixedFace ? fixedFace : pressed ? down : selected ? focus : normal;
            face.type = Image.Type.Sliced;
            if (face.canvas) face.pixelsPerUnitMultiplier = face.canvas.referencePixelsPerUnit / 32f;
            caption.color = fixedFace ? selected && button.interactable ? T.gold : T.secondary : T.ink;
            content.anchoredPosition = pressed ? Vector2.down * 4 : Vector2.zero;
        }
    }
}
