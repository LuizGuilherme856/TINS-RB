using System;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TINS.Campaign
{
    public sealed class CampaignPlanetMarker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private string planetId;
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image planetArt;
        [SerializeField] private Sprite detailImage;
        [SerializeField] private MMF_Player hoverEnter;
        [SerializeField] private MMF_Player hoverExit;
        [SerializeField] private TMP_Text statusLabel;

        private Vector3 restScale;
        private TMP_Text caption;
        private float captionSize;
        // The label stack stays put while the planet itself pulses on unlock or hover.
        internal float MeterOffset => statusLabel && statusLabel.enabled
            ? statusLabel.rectTransform.anchoredPosition.y - 16f
            : caption ? caption.rectTransform.anchoredPosition.y - 23f
            : -planetArt.rectTransform.rect.height * .5f - 47f;

        public string PlanetId => planetId;
        public UnityEngine.UI.Button Button => button;
        public UnityEngine.UI.Image PlanetArt => planetArt;
        public bool UsesPlanetArtInDetails => detailImage == null;
        public Sprite DetailImage => UsesPlanetArtInDetails ? planetArt.sprite : detailImage;
        internal CampaignDestinationState State { get; private set; }
        internal int Completed { get; private set; }
        internal int Goal { get; private set; }
        internal bool IsHovered { get; private set; }
        internal bool IsFocused { get; private set; }
        internal event Action<CampaignPlanetMarker> DirectionalFocus;

        private void Awake()
        {
            restScale = planetArt.rectTransform.localScale;
            caption = button.targetGraphic as TMP_Text;
            if (caption != null)
            {
                UIChrome.Type(caption, 21, true, Color.white);
                UIChrome.Shadow(caption);
                var colors = button.colors;
                colors.normalColor = new Color32(234, 233, 250, 255);
                colors.highlightedColor = colors.selectedColor = new Color32(255, 236, 179, 255);
                colors.pressedColor = Color.white;
                button.colors = colors;
                float y = planetArt.rectTransform.anchoredPosition.y - planetArt.rectTransform.rect.height * .5f - 38f;
                UIChrome.Place(caption.rectTransform, UIChrome.Center, 0, y, 186f, 30f);
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                if (statusLabel) UIChrome.Place(statusLabel.rectTransform, UIChrome.Center, 0, y - 23f, 166f, 20f);
                caption.enableAutoSizing = false;
                captionSize = caption.fontSize;
            }
            UIChrome.Type(statusLabel,16,true);
            var focus = UIChrome.Layer(planetArt.transform, "Destino",Color.white);
            UIChrome.Stretch(focus.rectTransform,-6);
            UIChrome.Slice(focus,UIChrome.T.focusFrames[0],UIChrome.T.gold);
            selector = focus;
            selector.enabled = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            IsHovered = true;
            hoverExit.StopFeedbacks();
            hoverEnter.PlayFeedbacks();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            IsHovered = false;
            if (!isActiveAndEnabled) return;
            hoverEnter.StopFeedbacks();
            hoverExit.PlayFeedbacks();
        }

        public void OnSelect(BaseEventData eventData)
        {
            IsFocused = true;
            if (eventData is AxisEventData) DirectionalFocus?.Invoke(this);
        }

        public void OnDeselect(BaseEventData eventData) => IsFocused = false;

        internal void UpdateMapLabels(float zoom)
        {
            if (caption != null) caption.fontSize = Mathf.Clamp(15f / zoom, captionSize, 27f);
            if (statusLabel != null)
            {
                bool hiddenRoute = !CampaignPlanet.IsDemoDestination(planetId);
                statusLabel.enabled = hiddenRoute || zoom >= .7f;
                if (hiddenRoute) statusLabel.fontSizeMax = Mathf.Clamp(13f / zoom, 16f, 22f);
            }
        }

        internal void ShowProgress(string displayName, CampaignDestinationState state, Color tint, int completed, int goal)
        {
            if (caption != null) caption.text = displayName;
            State = state;
            Goal = Mathf.Max(1, goal);
            Completed = Mathf.Clamp(completed, 0, Goal);
            planetArt.color = state == CampaignDestinationState.Locked ? new Color32(203, 206, 227, 255) : Color.white;
            if (statusLabel == null) return;

            statusLabel.color = CampaignPlanet.IsDemoDestination(planetId) ? tint : UIChrome.T.secondary;
            statusLabel.text = !CampaignPlanet.IsDemoDestination(planetId)
                ? CampaignText.Pick("Fora da demo", "Not in demo") : state switch
            {
                CampaignDestinationState.Locked => CampaignText.Pick("Bloqueado", "Locked"),
                CampaignDestinationState.Purified => CampaignText.Pick("Purificado", "Purified"),
                _ => (CampaignText.English ? $"Available  {Completed}/{Goal}" : $"Disponível  {Completed}/{Goal}")
            };
        }

        private UnityEngine.UI.Image selector;

        private void LateUpdate()
        {
            selector.enabled = IsHovered || IsFocused;
            if (!selector.enabled) return;
            var theme = UIChrome.T;
            selector.color = State == CampaignDestinationState.Locked ? theme.muted :
                State == CampaignDestinationState.Purified ? theme.light : theme.gold;
            selector.sprite = theme.focusFrames[(int)(Time.unscaledTime / .18f) % theme.focusFrames.Length];
        }

        private void OnDisable()
        {
            IsHovered = false;
            IsFocused = false;
            planetArt.rectTransform.localScale = restScale;
        }
    }
}
