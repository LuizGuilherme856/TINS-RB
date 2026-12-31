using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class FurnaceVisual : MonoBehaviour
    {
        [Header("Camadas")]
        [SerializeField] private SpriteRenderer wave, body, reflection, flame, pulse;
        [SerializeField] private Sprite plainBase, ringBase;
        [Header("FireA • idle e crescimento intercalados")]
        [SerializeField] private Sprite[] fireFrames, reflectionFrames, pulseFrames;
        [SerializeField] private Sprite[] activationFrames, waveFrames;

        [Header("FireA • Destruição")]
        [SerializeField] private Sprite[] shutdownFrames, explosionFrames;
        private FurnaceAudio sounds;
        private bool collapsed;

        private FurnaceRepulsion kit;
        private bool animating;
        private int[] Durations => kit.Durations;
        private int ImpactFrame => kit.ImpactFrame;
        private int row, frame, targetRow;
        private double elapsed;
        private bool hasRing => kit != null;

        // Deposits can arrive faster than one animation. Reuse one wave renderer per concurrent soul.
        private sealed class Wave
        {
            public SpriteRenderer renderer;
            public double started;
            public int index, endMs;
            public bool audible;
        }
        private readonly List<Wave> waves = new();
        public event Action Impact;
        // FireA's pivot is at the feet. The opening sits 15 source pixels above it.
        [SerializeField] private Vector2 upgradeMouthPixels = new(0, 15);
        internal Vector3 Mouth => transform.TransformPoint((Vector3)upgradeMouthPixels /
            (plainBase ? plainBase.pixelsPerUnit : 16f));

        private void Awake()
        {
            sounds = GetComponent<FurnaceAudio>();
            if (CampaignTravel.IsVelariaScene(gameObject.scene.name))
            {
                var group = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                group.sortingLayerName = "Player";
                group.sortingOrder = SpriteLayerByYValue.OrderAt(transform.position.y - .8f);
            }
        }

        private void OnDestroy() => kit?.Dispose();

        internal void HideForLanding()
        {
            CancelWaves();
            enabled = false;
            body.enabled = flame.enabled = reflection.enabled = pulse.enabled = false;
        }

        internal void Dormant()
        {
            HideForLanding();
            body.sprite = plainBase;
            body.enabled = true;
        }

        public void Restore(int stage, bool repulsion)
        {
            if (collapsed) return;
            enabled = true;
            body.enabled = flame.enabled = reflection.enabled = true;
            CancelWaves();
            row = targetRow = (Mathf.Clamp(stage, 1, 4) - 1) * 2;
            frame = 0;
            elapsed = 0;
            SetRepulsion(repulsion ? (CampaignMissionRuntime.Active?.FurnaceRank ?? 1) : 0);
            sounds?.SetFire(row / 2 + 1);
            DrawFire();
            DrawBase(-1);
        }

        public void RequestStage(int stage)
        {
            int next = (Mathf.Clamp(stage, 1, 4) - 1) * 2;
            if (next == targetRow) return;
            if (next < row) Restore(stage, hasRing);
            else targetRow = next;
        }

        public void SetRepulsion(int rank)
        {
            if (collapsed || rank == (kit?.Rank ?? 0)) return;
            CancelWaves();
            kit?.Dispose();
            kit = rank > 0 ? new FurnaceRepulsion(rank) : null;
            DrawBase(-1);
        }

        private void DrawFire()
        {
            int index = row * 10 + frame;
            flame.sprite = fireFrames[index];
            reflection.sprite = reflectionFrames[index];
            pulse.sprite = pulseFrames[index];
        }

        private void DrawBase(int activation)
        {
            animating = activation >= 0;
            body.sprite = animating ? kit.Body[activation] : hasRing ? kit.Idle : plainBase;
            // The old pulse is sized for a single ring and would cover the new satellite arms.
            pulse.enabled = false;
        }

        private float highlightUntil;
        private Vector3 flameScale;
        private Color flameTint;

        internal void SignalUpgrade()
        {
            if (!flame || !flame.enabled) return;
            if (highlightUntil <= 0f)
            {
                flameScale = flame.transform.localScale;
                flameTint = flame.color;
            }
            highlightUntil = Time.time + .36f;
        }

        private void LateUpdate()
        {
            if (highlightUntil <= 0f || !flame || !flame.enabled) return;
            float pulse = Mathf.Sin(Mathf.Clamp01((highlightUntil - Time.time) / .36f) * Mathf.PI);
            if (Time.time >= highlightUntil) highlightUntil = 0f;
            flame.transform.localScale = flameScale * (1f + .55f * pulse);
            flame.color = flameTint * new Color(1f + pulse, 1f + pulse, 1f + pulse, 1f);
        }

        public void Activate()
        {
            if (!hasRing || !isActiveAndEnabled) return;
            Wave slot = null;
            foreach (var item in waves)
                if (!item.renderer.enabled) { slot = item; break; }
            if (slot == null)
            {
                slot = new Wave { renderer = waves.Count == 0 ? wave : Instantiate(wave, wave.transform.parent, false) };
                waves.Add(slot);
            }
            slot.audible = sounds && sounds.Charge();
            slot.started = Time.timeAsDouble;
            slot.index = 0;
            slot.endMs = Durations[0];
            slot.renderer.sprite = kit.Wave[0];
            slot.renderer.enabled = true;
            if (!animating) DrawBase(0);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            bool changed = false;
            while (elapsed >= ((row & 1) == 0 ? .1 : .06))
            {
                elapsed -= (row & 1) == 0 ? .1 : .06;
                changed = true;
                if (++frame < 10) continue;
                frame = 0;
                if (row >= targetRow) continue;
                row++;
                if ((row & 1) == 1) sounds?.Grow();
                else sounds?.SetFire(row / 2 + 1);
            }
            if (changed) DrawFire();
            if (animating) AdvanceWaves(Time.timeAsDouble);
        }

        private void AdvanceWaves(double now)
        {
            int baseFrame = -1;
            double newestImpact = double.NegativeInfinity;
            foreach (var slot in waves)
            {
                if (!slot.renderer.enabled) continue;
                double ageMs = (now - slot.started) * 1000;
                while (ageMs >= slot.endMs)
                {
                    if (++slot.index == Durations.Length)
                    {
                        slot.renderer.enabled = false;
                        break;
                    }
                    slot.endMs += Durations[slot.index];
                    slot.renderer.sprite = kit.Wave[slot.index];
                    if (slot.index == ImpactFrame)
                    {
                        if (slot.audible) sounds.Release();
                        Impact?.Invoke();
                    }
                }
                if (!slot.renderer.enabled) continue;

                // Keep the first wind-up visible, then give the shared base to the most recent impact.
                if (slot.index >= ImpactFrame && slot.started > newestImpact)
                {
                    newestImpact = slot.started;
                    baseFrame = slot.index;
                }
                else if (newestImpact == double.NegativeInfinity) baseFrame = Mathf.Max(baseFrame, slot.index);
            }
            DrawBase(baseFrame);
        }

        private void CancelWaves()
        {
            animating = false;
            wave.enabled = false;
            foreach (var slot in waves) slot.renderer.enabled = false;
        }

        // The defeat cinematic takes over the camera only when the last unit falls.
        internal void LeaveWreck()
        {
            HideForLanding();
            sounds?.Extinguish();
            body.sprite = explosionFrames[explosionFrames.Length - 1];
            body.enabled = true;
        }

        internal IEnumerator Collapse()
        {
            if (collapsed) yield break;
            collapsed = true;
            // Odd rows grow toward the next stage. Use the last fully lit stage.
            int variant = row / 2 + (hasRing ? 4 : 0);
            enabled = false;
            CancelWaves();
            flame.enabled = reflection.enabled = pulse.enabled = false;
            body.enabled = true;
            yield return CampaignTowerBurst.Play(body, variant, shutdownFrames, explosionFrames, sounds);
        }
    }
}
