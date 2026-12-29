using System.Collections.Generic;
using MoreMountains.Feedbacks;
using Unity.Cinemachine;
using UnityEngine;

namespace TINS.Campaign
{
    [System.Serializable]
    internal sealed class CampaignBossCameraSettings
    {
        [Min(1f), InspectorName("Zoom (×)"), Tooltip("Multiplicador do zoom normal. Use 1 para apenas centralizar o boss.")]
        public float zoom = 1.85f;

        [Range(.05f, 1f), InspectorName("Velocidade do jogo"), Tooltip("Fração da velocidade normal durante a sequência. 0,2 equivale a 20%. Use 1 para desativar a câmera lenta.")]
        public float slowMotion = .2f;

        [Min(.01f), InspectorName("Aproximação (s)"), Tooltip("Segundos reais para chegar ao primeiro boss ou passar de um boss ao próximo.")]
        public float panSeconds = .32f;
        [Min(0f)] public float easeInSeconds = .28f;

        [Min(0f), InspectorName("Foco por boss (s)"), Tooltip("Segundos reais que a câmera permanece em cada boss após a aproximação.")]
        public float holdSeconds = .38f;

        [Min(.01f), InspectorName("Retorno (s)"), Tooltip("Segundos reais para voltar ao jogador depois do último boss.")]
        public float returnSeconds = .34f;
    }

    internal sealed class CampaignBossIntroduction
    {
        private readonly List<SpriteRenderer> waiting = new();
        private readonly List<SpriteRenderer> ready = new();
        private Camera view;
        private MMTimeManager time;
        private SpriteRenderer subject;
        private Vector3 followPosition, fromPosition, shotPosition;
        private float followSize, fromSize, shotSize, elapsed;
        private bool returning, introduced;

        private readonly List<SpriteRenderer> horde = new();
        private float eliteStarted = -10f;
        private bool eliteShown;
        internal bool WaitingForElite => horde.Count > 0 && !eliteShown;
        internal event System.Action EliteVisible;

        internal void TrackElite(SpriteRenderer sprite)
        {
            if (sprite && !eliteShown) horde.Add(sprite);
        }

        // Frame the first visible part of the group once. Keep the player in view
        // and leave the boss sequence in sole control of MMTimeManager.
        private void TickElite(CampaignDarknessBands darkness, PurificationReveal light)
        {
            if (horde.Count == 0 && !view) return;
            var camera = Camera.main;
            if (!camera || !camera.orthographic || !camera.TryGetComponent(out CinemachineBrain brain) ||
                !brain.isActiveAndEnabled || brain.ActiveVirtualCamera == null) return;
            if (Time.timeScale <= 0 || CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen)
            {
                if (view) ApplyShot();
                return;
            }
            followPosition = camera.transform.position;
            followSize = camera.orthographicSize;
            if (!view)
            {
                horde.RemoveAll(s => !Active(s) || !s.TryGetComponent<EnemyHealth>(out var hp) ||
                    !hp.IsCampaignElite || hp.currentHealth <= 0);
                var first = horde.Find(s => Visible(camera, s, darkness, light));
                if (!first) return;
                subject = first;
                eliteShown = true;
                eliteStarted = Time.time;
                EliteVisible?.Invoke();
                view = camera;
                horde.Clear();
            }
            float t = (Time.time - eliteStarted) / .68f;
            if (t >= 1 || !Active(subject)) { EndSequence(); return; }
            float weight = Mathf.Sin(Mathf.PI * t);
            weight *= weight;
            Vector3 offset = subject.bounds.center - followPosition;
            offset.z = 0;
            shotSize = followSize / (1f + .14f * weight);
            shotPosition = followPosition + offset * (.28f * weight);
            ApplyShot();
        }

        internal void Track(SpriteRenderer sprite)
        {
            if (eliteShown && view && !time) EndSequence();
            horde.Clear();
            if (sprite && !introduced) waiting.Add(sprite);
        }

        internal void Forget(SpriteRenderer sprite)
        {
            waiting.Remove(sprite);
            ready.Remove(sprite);
            if (subject == sprite) subject = null;
        }

        // Runs after Cinemachine's follow pass and before the darkness overlay fits the camera.
        internal void Tick(CampaignDarknessBands darkness, PurificationReveal light, CampaignBossCameraSettings settings)
        {
            if (waiting.Count == 0 && ready.Count == 0 && !time)
            {
                TickElite(darkness, light);
                return;
            }
            if (Time.timeScale <= 0f || CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen)
            {
                if (view) ApplyShot();
                return;
            }

            var camera = Camera.main;
            if (!camera || !camera.orthographic || !camera.TryGetComponent(out CinemachineBrain brain) ||
                !brain.isActiveAndEnabled || brain.ActiveVirtualCamera == null)
            {
                EndSequence();
                return;
            }

            // Test against the player's full view, so zooming in can't hide the next arrival.
            followPosition = camera.transform.position;
            followSize = camera.orthographicSize;
            for (int i = 0; i < waiting.Count;)
            {
                var sprite = waiting[i];
                if (sprite && !Visible(camera, sprite, darkness, light))
                {
                    i++;
                    continue;
                }
                waiting.RemoveAt(i);
                if (sprite) ready.Add(sprite);
            }

            if (!view)
            {
                if (ready.Count == 0) return;
                var manager = Object.FindFirstObjectByType<MMTimeManager>();
                if (!manager || !manager.isActiveAndEnabled) return;
                // Only the first visible boss gets a close-up, even when several arrive together.
                if (CampaignMissionRuntime.Active?.Planet?.id == "nivora")
                {
                    introduced = true;
                    waiting.Clear();
                    if (ready.Count > 1) ready.RemoveRange(1, ready.Count - 1);
                }
                time = manager;
                view = camera;
                shotPosition = followPosition;
                shotSize = followSize;
                time.SetTimeScaleTo(settings.slowMotion);
                NextShot();
            }

            elapsed += Time.unscaledDeltaTime;
            bool advance = returning
                ? ready.Count > 0
                : !Active(subject) || elapsed >= settings.panSeconds + settings.easeInSeconds + settings.holdSeconds;
            if (advance) NextShot();

            if (returning && elapsed >= settings.returnSeconds)
            {
                EndSequence();
                return;
            }

            Vector3 target = returning ? followPosition : subject.bounds.center;
            target.z = followPosition.z;
            float duration = returning ? settings.returnSeconds : settings.panSeconds + settings.easeInSeconds;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Pow(Mathf.Clamp01(elapsed / duration), returning ? 1f : 1.45f));
            shotPosition = Vector3.Lerp(fromPosition, target, t);
            shotSize = Mathf.Lerp(fromSize, returning ? followSize : followSize / settings.zoom, t);
            ApplyShot();
        }

        private static bool Active(SpriteRenderer sprite) =>
            sprite && sprite.enabled && sprite.gameObject.activeInHierarchy && !sprite.forceRenderingOff;

        internal static bool Visible(Camera camera, SpriteRenderer sprite, CampaignDarknessBands darkness, PurificationReveal light)
        {
            if (!Active(sprite) || !sprite.sprite || sprite.color.a <= 0f ||
                (camera.cullingMask & (1 << sprite.gameObject.layer)) == 0) return false;
            Vector3 center = sprite.bounds.center;
            if (darkness && light && Vector2.Distance(center, light.transform.position) > Mathf.Lerp(light.Radius, darkness.BreuRadius, .28f)) return false;
            Vector3 point = camera.WorldToViewportPoint(center);
            return point.z >= camera.nearClipPlane && point.z <= camera.farClipPlane &&
                point.x >= .09f && point.x <= .91f && point.y >= .12f && point.y <= .88f;
        }

        private void NextShot()
        {
            elapsed = 0f;
            fromPosition = shotPosition;
            fromSize = shotSize;
            subject = null;
            while (ready.Count > 0)
            {
                var next = ready[0];
                ready.RemoveAt(0);
                if (!Active(next)) continue;
                subject = next;
                break;
            }
            returning = !subject;
        }

        private void ApplyShot()
        {
            view.transform.position = shotPosition;
            view.orthographicSize = shotSize;
        }

        internal void Stop()
        {
            horde.Clear();
            waiting.Clear();
            ready.Clear();
            EndSequence();
        }

        private void EndSequence()
        {
            if (view)
            {
                view.transform.position = followPosition;
                view.orthographicSize = followSize;
            }
            if (time) time.Unfreeze();
            view = null;
            time = null;
            subject = null;
        }
    }
}
