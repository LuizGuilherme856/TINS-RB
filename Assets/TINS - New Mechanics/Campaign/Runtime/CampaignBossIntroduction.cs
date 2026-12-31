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
        private const float EliteApproach = .78f, EliteHold = .18f, EliteReturn = .94f;
        private float eliteStarted;
        private Vector3 eliteOffset;
        private bool eliteShown;
        internal bool WaitingForBoss => !introduced && waiting.Count != 0;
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
                eliteOffset = first.bounds.center - followPosition;
                EliteVisible?.Invoke();
                view = camera;
                horde.Clear();
            }
            float age = Time.time - eliteStarted;
            if (age >= EliteApproach + EliteHold + EliteReturn) { EndSequence(); return; }
            float weight = age < EliteApproach
                ? Mathf.SmoothStep(0f, 1f, age / EliteApproach)
                : Mathf.SmoothStep(1f, 0f, (age - EliteApproach - EliteHold) / EliteReturn);

            // Damp abrupt knockback. If the elite dies, ease out from its last offset.
            if (Active(subject))
                eliteOffset = Vector3.Lerp(eliteOffset, subject.bounds.center - followPosition,
                    1f - Mathf.Exp(-6f * Time.deltaTime));
            else
                subject = null;
            eliteOffset.z = 0f;
            shotSize = followSize / (1f + .10f * weight);
            shotPosition = followPosition + eliteOffset * (.16f * weight);
            ApplyShot();
        }

        private CrawlerIntroduction crawler;
        private SpriteRenderer crawlerTarget;
        private Canvas hud;
        private bool presenting, revealed, scheduled;
        private float frozenAt;
        internal bool Frozen { get; private set; }
        internal bool HidingHud => presenting;

        internal void Track(SpriteRenderer sprite, string id, Canvas screen)
        {
            if (eliteShown && view && !time) EndSequence();
            horde.Clear();
            if (!sprite || introduced) return;
            waiting.Add(sprite);
            if (id != CrawlerIntroduction.EnemyId || scheduled || !screen) return;
            scheduled = true;
            crawlerTarget = sprite;
            hud = screen;
            crawler = new CrawlerIntroduction();
        }

        internal void Forget(SpriteRenderer sprite)
        {
            waiting.Remove(sprite);
            ready.Remove(sprite);
            if (subject == sprite) subject = null;
        }

        // Runs after Cinemachine's follow pass and before the darkness overlay fits the camera.
        internal void Tick(CampaignDarknessBands darkness, PurificationReveal light, CampaignCatalog catalog)
        {
            // The portrait owns a second MMTimeManager entry above the approach slow motion.
            // Process it before the usual zero-time guard so the animation can release itself.
            if (Frozen)
            {
                if (!time || !view || !time.isActiveAndEnabled || !Active(subject))
                {
                    EndSequence();
                    return;
                }
                float progress = (Time.unscaledTime - frozenAt) / CrawlerIntroduction.Duration;
                if (progress < 1f)
                {
                    var shake = crawler.Draw(progress);
                    ApplyShot();
                    view.transform.position -= (Vector3)shake * (shotSize / 180f);
                    return;
                }
                ResumeSlowMotion();
                ApplyShot();
                return;
            }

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
                NextShot();
                time.SetTimeScaleTo((presenting ? catalog.crawlerCamera : catalog.bossCamera).slowMotion);
            }

            elapsed += Time.unscaledDeltaTime;
            var settings = presenting ? catalog.crawlerCamera : catalog.bossCamera;
            float pauseAt = settings.panSeconds + settings.easeInSeconds + settings.holdSeconds * .5f;
            if (presenting && !returning && !revealed && Active(subject) && elapsed >= pauseAt - .095f)
            {
                if (crawler.Ready) crawler.Cue();
                if (elapsed >= pauseAt && crawler.Ready)
                {
                    revealed = true;
                    Frozen = true;
                    frozenAt = Time.unscaledTime;
                    time.SetTimeScaleTo(0f);
                    crawler.Draw(0f);
                    ApplyShot();
                    return;
                }
            }
            bool advance = returning
                ? ready.Count > 0
                : !Active(subject) || elapsed >= settings.panSeconds + settings.easeInSeconds + settings.holdSeconds;
            if (advance)
            {
                NextShot();
                settings = presenting ? catalog.crawlerCamera : catalog.bossCamera;
            }

            if (returning && elapsed >= settings.returnSeconds)
            {
                EndSequence(true);
                return;
            }

            Vector3 target = returning ? followPosition : subject.bounds.center;
            if (presenting && !returning)
                target -= new Vector3(.35f, 1.04f, 0) * (followSize / settings.zoom / 4.673f);
            target.z = followPosition.z;
            float duration = returning ? settings.returnSeconds : settings.panSeconds + settings.easeInSeconds;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Pow(Mathf.Clamp01(elapsed / duration), returning ? 1f : 1.45f));
            if (presenting) crawler.FadeHud(returning ? 1f - t : t);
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
            if (returning) return;
            if (presenting) FinishPresentation(true);
            presenting = crawler != null && subject == crawlerTarget;
            if (presenting) crawler.Begin(hud);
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

        private void ResumeSlowMotion()
        {
            if (!Frozen) return;
            Frozen = false;
            if (time) time.Unfreeze();
            crawler.Hide();
        }

        private void FinishPresentation(bool completed)
        {
            ResumeSlowMotion();
            crawler.Finish(completed);
            if (completed && revealed) CampaignAudio.Play(CampaignSound.CrawlerBreath, .24f, pitch: 1.04f);
            crawler = null;
            presenting = false;
        }

        private void EndSequence(bool completed = false)
        {
            if (presenting || (!completed && crawler != null)) FinishPresentation(completed);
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
