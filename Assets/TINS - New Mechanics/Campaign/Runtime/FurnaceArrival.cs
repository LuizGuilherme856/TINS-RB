using System;
using UnityEngine;

namespace TINS.Campaign
{
    [DisallowMultipleComponent, RequireComponent(typeof(FurnaceVisual))]
    [DefaultExecutionOrder(950)]
    public sealed class FurnaceArrival : MonoBehaviour
    {
        public enum Phase { Falling, Impact, Anchoring, PoweringUp, Opening, Ignition, Active }
        public Phase State { get; private set; } = Phase.Active;
        public bool Ready => State == Phase.Active;
        internal bool WaitingForDrop => waiting && !Ready;
        internal Vector3 DropOffset => State == Phase.Falling && mechanism
            ? mechanism.transform.position - transform.position : Vector3.zero;
        public event Action OnFurnaceArrivalStarted;
        public event Action OnFurnaceImpact;
        public event Action OnFurnaceAnchored;
        public event Action OnFurnaceIgnition;
        public event Action OnFurnaceReady;

        [Header("Queda")]
        [SerializeField] private bool playArrival = true;
        [SerializeField, Min(6f), Tooltip("Altura mínima em unidades. A câmera pode exigir uma altura maior.")]
        private float initialHeight = 11f;
        [SerializeField, Min(.01f)] private float extraFallSeconds = .85f;
        [Header("Impacto")]
        [SerializeField, Min(0)] private float impactShake = .58f;
        [SerializeField, Min(0)] private float impactSeconds = .14f;
        [Header("Fixação")]
        [SerializeField, Min(0)] private float anchorShake = .26f;
        [SerializeField, Min(0)] private float anchorSeconds = .095f;
        [Header("FireA • Pouso")]
        [SerializeField] private SpriteRenderer background, mechanism, foreground;
        [SerializeField] private Sprite closed;
        [SerializeField] private Sprite[] rearFrames, mechanismFrames, frontFrames;

        // pouso.json, zero-based. All layers share the same clock and ground pivot.
        private static readonly int[] Milliseconds = {
            50,40,40,40,40,40,40,40, 50,50,60,50,50,50,50,60,
            90,80,90,90,60,60,50,50, 70,60,60,60,60,60,70,100
        };
        private static readonly int[] HeightPixels = { 96,90,82,72,60,46,31,16 };

        private FurnaceVisual visual;
        private CameraController rig;
        private FurnaceAudio sounds;
        private Collider2D trigger;
        private Sprite shadow, streaks;
        private bool launched, waiting;
        private double start;
        private float height;
        private int frame, endMs, foregroundOrder;

        internal void Launch()
        {
            if (launched || !playArrival) return;
            launched = true;
            visual = GetComponent<FurnaceVisual>();
            visual.HideForLanding();
            var collider = GetComponentInParent<TowerController>().GetComponent<CircleCollider2D>();
            if (collider && collider.enabled && collider.isTrigger)
            {
                trigger = collider;
                trigger.enabled = false;
            }
            State = Phase.Falling;
            waiting = true;
        }

        private void StartFall()
        {
            waiting = false;
            start = Time.timeAsDouble;
            var view = Camera.main;
            height = initialHeight;
            if (view)
            {
                rig = view.GetComponentInParent<CameraController>();
                float depth = view.WorldToViewportPoint(transform.position).z;
                float top = view.ViewportToWorldPoint(new Vector3(.5f, 1f, depth)).y;
                // Include the transparent bottom margin and one extra pixel above the viewport.
                float clearance = (closed.pivot.y + 1f) / closed.pixelsPerUnit;
                height = Mathf.Max(height, (top - transform.position.y) / transform.lossyScale.y + clearance);
            }
            sounds = GetComponent<FurnaceAudio>();
            sounds?.Descend(extraFallSeconds + .33f);

            // Split just the first rear frame for the extra descent. Its bottom 32 px
            // contain the shadow, the remaining pixels contain the falling streaks.
            var source = rearFrames[0];
            var rect = source.rect;
            shadow = Sprite.Create(source.texture, new Rect(rect.x, rect.y, 96, 32),
                new Vector2(.5f, 26f / 32f), 16, 0, SpriteMeshType.FullRect);
            streaks = Sprite.Create(source.texture, new Rect(rect.x, rect.y + 32, 96, 128),
                new Vector2(.5f, 90f / 128f), 16, 0, SpriteMeshType.FullRect);
            mechanism.sprite = closed;
            background.sprite = shadow;
            // Both approach sprites belong behind the capsule until the first authored frame.
            foregroundOrder = foreground.sortingOrder;
            foreground.sortingOrder = background.sortingOrder;
            foreground.sprite = streaks;
            mechanism.enabled = background.enabled = foreground.enabled = true;
            frame = -1;
            SetApproach(0f);
            OnFurnaceArrivalStarted?.Invoke();
        }

        private void SetApproach(float t)
        {
            // Ease into the speed of the first authored frames.
            float progress = t * t * (1.5f - .5f * t);
            float y = Mathf.Lerp(height, HeightPixels[0] / closed.pixelsPerUnit, progress);
            mechanism.transform.localPosition = foreground.transform.localPosition = Vector3.up * y;
            background.transform.localScale = Vector3.one * Mathf.Lerp(.4f, 1f, progress);
        }

        private void LateUpdate()
        {
            if (Ready || CampaignMissionVignette.IsLoading || Time.timeScale <= 0f) return;
            if (waiting)
            {
                StartFall();
                return;
            }
            double elapsed = Time.timeAsDouble - start;
            if (elapsed < extraFallSeconds)
            {
                SetApproach((float)elapsed / extraFallSeconds);
                return;
            }

            double ms = (elapsed - extraFallSeconds) * 1000;
            while (ms >= endMs)
            {
                if (++frame == Milliseconds.Length)
                {
                    Complete();
                    return;
                }
                endMs += Milliseconds[frame];
                ShowFrame(frame);
            }
        }

        private void ShowFrame(int index)
        {
            if (index == 0) foreground.sortingOrder = foregroundOrder;
            background.transform.localScale = Vector3.one;
            foreground.transform.localPosition = Vector3.zero;
            mechanism.transform.localPosition = Vector3.up * (index < HeightPixels.Length ? HeightPixels[index] / closed.pixelsPerUnit : 0f);
            background.sprite = rearFrames[index];
            mechanism.sprite = mechanismFrames[index];
            foreground.sprite = frontFrames[index];
            switch (index)
            {
                case 8:
                    State = Phase.Impact;
                    rig?.Shake(Vector3.down, impactShake, impactSeconds);
                    sounds?.Impact();
                    OnFurnaceImpact?.Invoke();
                    break;
                case 11: State = Phase.Anchoring; break;
                case 14:
                    if (trigger) trigger.enabled = true;
                    rig?.Shake(Vector3.down, anchorShake, anchorSeconds);
                    sounds?.Anchor();
                    OnFurnaceAnchored?.Invoke();
                    break;
                case 16:
                    State = Phase.PoweringUp;
                    sounds?.PowerOn();
                    break;
                case 20:
                    State = Phase.Opening;
                    sounds?.OpenHatch();
                    break;
                case 25:
                    State = Phase.Ignition;
                    sounds?.Ignite();
                    OnFurnaceIgnition?.Invoke();
                    break;
            }
        }

        internal void Restore(int stage, bool ring)
        {
            bool notify = !launched || !Ready;
            launched = true;
            if (!visual) visual = GetComponent<FurnaceVisual>();
            Complete(stage, ring, notify);
        }

        private void Complete(int stage = 1, bool ring = false, bool notify = true)
        {
            if (trigger) trigger.enabled = true;
            mechanism.enabled = background.enabled = foreground.enabled = false;
            visual.Restore(stage, ring);
            State = Phase.Active;
            if (notify) OnFurnaceReady?.Invoke();
        }

        private void OnDestroy()
        {
            if (shadow) Destroy(shadow);
            if (streaks) Destroy(streaks);
        }
    }
}
