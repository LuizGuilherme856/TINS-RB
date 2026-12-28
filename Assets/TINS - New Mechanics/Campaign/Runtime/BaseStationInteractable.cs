using UnityEngine;

namespace TINS.Campaign
{
    public enum BaseStationType { MissionBoard, SkillTree, WeaponRack, Lab, Archive, Shelter, Cabin, Cannon }

    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class BaseStationInteractable : MonoBehaviour
    {
        private static readonly int OutlineFade = Shader.PropertyToID("_InnerOutlineFade");
        internal Vector3 HintAnchor
        {
            get
            {
                if (!outlinedSprite) return transform.position;
                var bounds = outlinedSprite.bounds;
                // The 71 x 88 console sprite has 30 transparent rows above the artwork.
                if (stationType == BaseStationType.SkillTree)
                    return new Vector3(bounds.min.x + bounds.size.x * (39f / 71f),
                        bounds.max.y - bounds.size.y * (30f / 88f), bounds.center.z);
                return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }
        }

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
        private SpriteRenderer[] layers;
        private float opacity = 1f;

        public BaseStationType StationType => stationType;
        internal Sprite PromptSprite => promptIcon != null ? promptIcon.sprite : null;

        public float InteractionRadiusSquared => interactionRadius * interactionRadius;

        private void Awake()
        {
            if (baseController == null) baseController = GetComponentInParent<CampaignBaseController>();
            if (baseController == null) baseController = FindFirstObjectByType<CampaignBaseController>();
            if (promptIcon != null) promptCenter = promptIcon.transform.localPosition;
            if (outlinedSprite) layers = outlinedSprite.GetComponentsInChildren<SpriteRenderer>();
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

        internal void ShowPlayerBehind(Vector2 player)
        {
            if (!outlinedSprite || layers == null) return;
            var area = outlinedSprite.bounds;
            bool obscured = player.y > transform.position.y &&
                player.y < area.max.y + .25f && Mathf.Abs(player.x - area.center.x) < area.extents.x;
            float target = obscured ? .42f : 1f;
            if (opacity == target) return;
            opacity = Mathf.MoveTowards(opacity, target, Time.unscaledDeltaTime * 5f);
            foreach (var layer in layers)
            {
                var tint = layer.color;
                tint.a = opacity;
                layer.color = tint;
            }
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

        internal void Setup(CampaignBaseController owner, BaseStationType kind, SpriteRenderer art)
        {
            stationType=kind;
            baseController=owner;
            outlinedSprite=art;
            interactionRadius=1.55f;
            GetComponent<CircleCollider2D>().isTrigger=true;
        }

        public void Open()
        {
            if (baseController == null) return;
            if (stationType == BaseStationType.MissionBoard) baseController.ShowMissionBoard();
            else if (stationType == BaseStationType.WeaponRack) baseController.ShowWeaponRack();
            else if(stationType==BaseStationType.SkillTree)baseController.ShowSkillTree();
            else baseController.Visit(stationType);
        }

        private void OnDisable()
        {
            journeyTarget = false;
            SetPromptVisible(false);
        }
    }
}
