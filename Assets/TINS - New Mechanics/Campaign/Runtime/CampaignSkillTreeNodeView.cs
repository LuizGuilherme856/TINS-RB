using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using MoreMountains.Feedbacks;

namespace TINS.Campaign
{
    public sealed class CampaignSkillTreeNodeView : MonoBehaviour, ISelectHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private CampaignSkill skill;
        [SerializeField] private string skillId;
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text rankLabel;
        [SerializeField] private UnityEngine.UI.Image icon;
        [SerializeField] private UnityEngine.UI.Image frame;
        [SerializeField] private UnityEngine.UI.Image selectionRing;
        [SerializeField] private Transform art;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private MMF_Player revealFeedback;

        private UnityEngine.UI.Image stateBadge;
        private bool selectedNode, locked;

        public string SkillId => skill != null ? skill.id : skillId;
        public CampaignSkill SkillAsset => skill;
        public UnityEngine.UI.Button NodeButton => button;
        public bool IsPurchased { get; private set; }

        private Action<CampaignSkillTreeNodeView> selectHandler;
        private Action<CampaignSkillTreeNodeView> purchaseHandler;
        private Action hoverHandler;
        private bool hasBeenRevealed;
        private bool hovered;
        private float reveal = 1f;
        private float pulse;
        private CampaignUnlockGlint glint;
        private bool playingUnlock;

        internal void ShowUnlock(float progress, bool root)
        {
            if (progress >= 1f && !playingUnlock) return;
            playingUnlock = progress < 1f;
            reveal = 1f;
            canvasGroup.interactable = !playingUnlock || root;
            canvasGroup.blocksRaycasts = !playingUnlock || root;
            canvasGroup.alpha = root ? 1f : Mathf.Clamp01(progress * 5f);
            if (!playingUnlock)
            {
                if (glint) Destroy(glint.gameObject);
                art.localScale = Vector3.one;
                return;
            }
            if (!glint)
            {
                glint = new GameObject("Clarão", typeof(RectTransform), typeof(CanvasRenderer), typeof(CampaignUnlockGlint))
                    .GetComponent<CampaignUnlockGlint>();
                glint.transform.SetParent(art, false);
                UIChrome.Place(glint.rectTransform, UIChrome.Center, 0f, 0f,
                    frame.rectTransform.rect.width, frame.rectTransform.rect.height);
                glint.raycastTarget = false;
            }
            float pop = progress < .32f ? Mathf.SmoothStep(root ? 1f : .25f, 1.22f, progress / .32f)
                : Mathf.SmoothStep(1.22f, 1f, (progress - .32f) / .68f);
            art.localScale = Vector3.one * pop;
            glint.Draw(progress, root);
        }

        private void Awake() => EnsureVisuals();

        private void EnsureVisuals()
        {
            if (stateBadge) return;
            if (button != null) button.onClick.AddListener(Click);
            var theme = UIChrome.T;
            UIChrome.Type(label,24,true);
            UIChrome.Type(rankLabel,20,true);
            frame.sprite = theme.skillSlotLarge;
            frame.type = UnityEngine.UI.Image.Type.Simple;
            frame.preserveAspect = true;
            selectionRing.sprite = theme.skillFrames[0];
            selectionRing.type = UnityEngine.UI.Image.Type.Simple;
            selectionRing.preserveAspect = true;
            if (art.TryGetComponent<UnityEngine.UI.Image>(out var square)) square.enabled = false;
            var plate = UIChrome.Layer(art,"Núcleo",theme.raised);
            UIChrome.Place(plate.rectTransform,UIChrome.Center,0,0,frame.rectTransform.rect.width * .58f,frame.rectTransform.rect.height * .58f);
            plate.transform.localRotation = Quaternion.Euler(0,0,45);
            plate.transform.SetAsFirstSibling();
            stateBadge = UIChrome.Layer(art,"Estado",theme.gold);
            UIChrome.Place(stateBadge.rectTransform,new Vector2(1,1),-5,-5,22,24);
            stateBadge.preserveAspect = true;
            // Match the diamond inside the frame and counter-rotate the artwork to keep it upright.
            var mask = UIChrome.Layer(art, "Recorte do ícone", Color.white);
            mask.transform.SetSiblingIndex(icon.transform.GetSiblingIndex());
            var side = plate.rectTransform.rect.width;
            UIChrome.Place(mask.rectTransform, UIChrome.Center, 0, 0, side, side);
            mask.rectTransform.localRotation = plate.rectTransform.localRotation;
            mask.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            icon.rectTransform.SetParent(mask.transform, false);
            icon.rectTransform.localRotation = Quaternion.Inverse(mask.rectTransform.localRotation);
            float diameter = side * Mathf.Sqrt(2f);
            UIChrome.Place(icon.rectTransform, UIChrome.Center, 0, 0, diameter, diameter);
            icon.type = UnityEngine.UI.Image.Type.Simple;
            icon.preserveAspect = true;
            icon.maskable = true;
            icon.raycastTarget = false;
        }

        public void Bind(CampaignSkill data, CampaignProfile profile, Action<CampaignSkillTreeNodeView> select,
            Action<CampaignSkillTreeNodeView> purchase, Action hover, bool visible, bool canPurchase, bool isSelected)
        {
            bool newlyRevealed = data != null && visible && !hasBeenRevealed && !data.visibleAtStart;
            hasBeenRevealed = visible;
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (!visible || data == null) return;

            EnsureVisuals();
            skill = data;
            skillId = data.id;
            selectHandler = select;
            purchaseHandler = purchase;
            hoverHandler = hover;
            int rank = profile.Rank(skillId);
            IsPurchased = rank > 0;
            locked = !profile.MeetsSkillRequirements(skill);
            if (label != null) label.text = skill.DisplayName;
            if (rankLabel != null) rankLabel.text = rank + "/" + skill.maximumRank;
            if (icon != null)
            {
                // Keep both ends of the horizontal arsenal artwork inside the diamond.
                bool cat = skill.effectType == CampaignSkillEffectType.CatCourier;
                icon.rectTransform.localScale = Vector3.one * (cat ? 1.6f : skill.effectType == CampaignSkillEffectType.WeaponUnlock ? .8f : 1f);
                // The cat is seated in the bottom third of its animation cell.
                icon.rectTransform.anchoredPosition = cat ? (Vector2)(icon.rectTransform.localRotation * Vector3.up) *
                    (icon.rectTransform.rect.height * .42f) : Vector2.zero;
                icon.sprite = skill.icon;
                icon.enabled = skill.icon != null;
            }
            SetSelected(rank, canPurchase, isSelected);

            if (newlyRevealed)
            {
                if (revealFeedback != null) revealFeedback.PlayFeedbacks();
                else
                {
                    reveal = 0f;
                    if (canvasGroup != null) canvasGroup.alpha = 0f;
                }
            }
        }

        public void SetSelected(int rank, bool canPurchase, bool selected)
        {
            var t = UIChrome.T;
            bool maxed = rank >= skill.maximumRank;
            Color owned = new Color32(107, 255, 181, 255);
            Color accent = canPurchase && !maxed ? t.gold : rank > 0 ? owned : t.muted;
            selectedNode = selected;
            stateBadge.enabled = locked && rank == 0;
            stateBadge.sprite = t.locked;
            stateBadge.color = t.muted;
            stateBadge.rectTransform.sizeDelta = new Vector2(18, 22);
            if (maxed && rankLabel) rankLabel.text = string.Empty;
            if (frame != null) frame.color = accent;
            if (rankLabel != null) rankLabel.color = rank > 0 ? owned : accent;
            if (icon != null) icon.color = rank > 0 || canPurchase ? Color.white : new Color(.7f, .65f, .76f);
            if (selectionRing != null)
            {
                selectionRing.enabled = selected;
                selectionRing.color = Color.Lerp(accent, Color.white, .55f);
            }
        }

        // Use the fixed frame, not the animated child that grows on hover.
        internal Vector3 DiamondPoint(Vector2 direction)
        {
            var node = (RectTransform)transform;
            Vector2 radius = node.rect.size * .5f;
            Vector2 unit = direction / (Mathf.Abs(direction.x) + Mathf.Abs(direction.y));
            return node.TransformPoint(node.rect.center + Vector2.Scale(unit, radius));
        }

        internal Vector3 BelowCaption()
        {
            if (!rankLabel) return DiamondPoint(Vector2.down);
            var rank = rankLabel.rectTransform;
            return rank.TransformPoint(new Vector2(rank.rect.center.x, rank.rect.yMin - 12f));
        }

        public void Pulse(bool success)
        {
            pulse = success ? .22f : -.10f;
            if (success) UIChrome.Burst((RectTransform)art,true);
        }

        private void Update()
        {
            if (playingUnlock) return;
            float delta = Time.unscaledDeltaTime;
            reveal = Mathf.MoveTowards(reveal, 1f, delta * 4f);
            pulse = Mathf.MoveTowards(pulse, 0f, delta * .9f);
            if (canvasGroup != null && canvasGroup.alpha != reveal) canvasGroup.alpha = reveal;
            if (art == null) return;
            selectionRing.enabled = selectedNode || hovered;
            if (selectionRing.enabled)
            {
                var frames = UIChrome.T.skillFrames;
                // Only the outer rings loop. The solid frame belongs to the unlock flash.
                selectionRing.sprite = hovered && !selectedNode ? UIChrome.T.selectorLarge :
                    frames[(int)(Time.unscaledTime/.24f) % 2 == 0 ? 0 : frames.Length-1];
            }
            float target = Mathf.Lerp(.68f, hovered ? 1.12f : 1f, reveal) + pulse;
            float scale = Mathf.Lerp(art.localScale.x, target, 1f - Mathf.Exp(-22f * delta));
            if (!Mathf.Approximately(scale, art.localScale.x)) art.localScale = Vector3.one * scale;
        }

        private void OnDisable()
        {
            if (playingUnlock) ShowUnlock(1f, false);
            hovered = false;
            reveal = 1f;
            pulse = 0f;
            if (art != null) art.localScale = Vector3.one;
            if (canvasGroup != null) canvasGroup.alpha = 1f;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            hoverHandler?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && eventData.clickCount == 2 &&
                button != null && button.IsActive() && button.IsInteractable())
                purchaseHandler?.Invoke(this);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!(eventData is PointerEventData)) selectHandler?.Invoke(this);
        }

        private void Click()
        {
            pulse = .12f;
            if (CampaignControls.UsingPad && selectedNode) purchaseHandler?.Invoke(this);
            else selectHandler?.Invoke(this);
        }

        public void SetSkillId(string id) => skillId = id;
        public void SetSkill(CampaignSkill data)
        {
            EnsureVisuals();
            skill = data;
            skillId = data != null ? data.id : string.Empty;
        }
    }
}
