using UnityEngine;

namespace TINS.Campaign
{
    public enum BaseStationType { MissionBoard, SkillTree }

    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class BaseStationInteractable : MonoBehaviour
    {
        private static readonly int OutlineFade = Shader.PropertyToID("_InnerOutlineFade");

        [SerializeField] private BaseStationType stationType;
        [SerializeField] private CampaignBaseController baseController;
        [SerializeField, Min(0.1f)] private float interactionRadius = 1.65f;
        [SerializeField] private SpriteRenderer outlinedSprite;
        [SerializeField] private SpriteRenderer promptIcon;
        [SerializeField] private Sprite keyboardIcon;
        [SerializeField] private Sprite xboxIcon;
        [SerializeField] private Sprite playStationIcon;
        [SerializeField] private Sprite switchIcon;

        private MaterialPropertyBlock outlineProperties;
        private Vector3 promptCenter;
        private bool promptVisible;
        private bool journeyTarget;
        private float pulseStart;

        public BaseStationType StationType => stationType;
        internal Sprite PromptSprite => promptIcon != null ? promptIcon.sprite : null;

        public float InteractionRadiusSquared => interactionRadius * interactionRadius;

        private void Awake()
        {
            if (baseController == null) baseController = GetComponentInParent<CampaignBaseController>();
            if (baseController == null) baseController = FindFirstObjectByType<CampaignBaseController>();
            if (promptIcon != null) promptCenter = promptIcon.transform.localPosition;
            SetPromptVisible(false);
        }

        public bool BelongsTo(CampaignBaseController controller) => baseController == controller;

        public float DistanceSquaredTo(Vector2 position) => (position - (Vector2)transform.position).sqrMagnitude;

        public void SetPromptVisible(bool visible)
        {
            promptVisible = visible;
            if (promptIcon != null) promptIcon.enabled = visible && baseController == null;
            ApplyOutline();
        }

        public void SetJourneyTarget(bool target)
        {
            if (journeyTarget == target) return;
            journeyTarget = target;
            if (target) pulseStart = Time.unscaledTime;
            ApplyOutline();
        }

        private void Update()
        {
            if (journeyTarget && (stationType == BaseStationType.SkillTree || Time.unscaledTime - pulseStart <= .85f))
                ApplyOutline();
        }

        private void ApplyOutline()
        {
            if (outlinedSprite == null) return;
            float fade = promptVisible ? 1f : 0f;
            if (journeyTarget)
            {
                float elapsed = Time.unscaledTime - pulseStart;
                if (stationType == BaseStationType.SkillTree)
                    fade = Mathf.Max(fade, .78f - .22f * Mathf.Cos(elapsed * 2f * Mathf.PI / 1.8f));
                else
                    fade = Mathf.Max(fade, .4f + .6f * Mathf.Sin(Mathf.Clamp01(elapsed / .8f) * Mathf.PI));
            }

            outlineProperties ??= new MaterialPropertyBlock();
            outlinedSprite.GetPropertyBlock(outlineProperties);
            outlineProperties.SetFloat(OutlineFade, fade);
            outlinedSprite.SetPropertyBlock(outlineProperties);
        }

        public void SetPromptDevice(InputPromptDeviceType device)
        {
            if (promptIcon == null) return;

            Sprite icon = device switch
            {
                InputPromptDeviceType.KeyboardMouse => keyboardIcon,
                InputPromptDeviceType.PlayStation => playStationIcon,
                InputPromptDeviceType.NintendoSwitch => switchIcon,
                _ => xboxIcon
            };
            promptIcon.sprite = icon;
            var anchor = promptIcon.transform;
            Vector3 offset = icon != null ? Vector3.Scale(icon.bounds.center, anchor.localScale) : Vector3.zero;
            anchor.localPosition = promptCenter - anchor.localRotation * offset;
        }

        public void Open()
        {
            if (baseController == null) return;
            if (stationType == BaseStationType.MissionBoard) baseController.ShowMissionBoard();
            else baseController.ShowSkillTree();
        }

        private void OnDisable()
        {
            journeyTarget = false;
            SetPromptVisible(false);
        }
    }
}
