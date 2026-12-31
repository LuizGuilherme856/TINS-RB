using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace TINS.Campaign
{
    // One world-space beacon, also used by the edge pointer and both co-op seats.
    [DefaultExecutionOrder(1100)]
    public sealed class CampaignExtractionBeam : MonoBehaviour
    {
        private const float Arrival = 2f, Ascent = 1.65f;
        internal const float Departure = 2.55f;
        private CouracadaDock dock;
        private Camera view;
        private FurnaceAudio sounds;
        private bool remote;
        internal float Age { get; private set; }
        internal float LiftTime { get; private set; } = -1;
        internal bool IsReady => Age >= Arrival;
        internal Vector2 FootprintRadii => dock.Radii;

        internal bool Contains(Vector2 point)
        {
            Vector2 delta = point - (Vector2)transform.position;
            Vector2 radii = FootprintRadii;
            return new Vector2(delta.x / radii.x, delta.y / radii.y).sqrMagnitude <= 1;
        }

        internal static CampaignExtractionBeam Create(Vector3 point, float radius, bool remote = false)
        {
            var beacon = new GameObject("Ponto de extração").AddComponent<CampaignExtractionBeam>();
            beacon.transform.position = point;
            beacon.remote = remote;
            beacon.view = Camera.main;
            var mission = CampaignMissionRuntime.Active;
            beacon.dock = new CouracadaDock(beacon.transform, beacon.view, radius, mission?.Planet?.id);
            if (mission && mission.DefenseCore)
                beacon.sounds = mission.DefenseCore.GetComponentInChildren<FurnaceAudio>(true);
            beacon.sounds?.Approach();
            return beacon;
        }

        private void Update()
        {
            if (!remote && LiftTime < 0) Age += Time.deltaTime;
        }

        private void LateUpdate() => dock?.Draw(Age, LiftTime, LiftTime >= 0);

        // Keep the active seat components alive until scene unload (network snapshots still read them).
        private static void Prepare(Health actor)
        {
            actor.GetComponent<PlayerMovement>()?.StopImmediately();
            if (actor.TryGetComponent(out Rigidbody2D body)) body.simulated = false;
            foreach (var trail in actor.GetComponentsInChildren<TrailRenderer>())
            {
                trail.emitting = false;
                trail.Clear();
            }
            var gun = actor.GetComponentInChildren<GunManager>(true);
            if (gun && gun.TryGetComponent(out SpriteRenderer weapon)) weapon.enabled = false;
            var shadow = actor.transform.Find("Player Shadow & walk fx");
            if (shadow) shadow.gameObject.SetActive(false);
            SortPassenger(actor.transform);
        }

        private static void SortPassenger(Transform passenger)
        {
            if (!passenger.TryGetComponent(out SortingGroup group))
                group = passenger.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerName = "HUD";
            group.sortingOrder = 86;
        }

        private void BeginBoarding(Health passenger, Health partner)
        {
            Prepare(passenger);
            if (partner) Prepare(partner);
            foreach (var hud in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (hud.gameObject.scene == gameObject.scene && hud.isRootCanvas && hud.renderMode != RenderMode.WorldSpace)
                    hud.enabled = false;
            CampaignAudio.Stop(CampaignSound.Beacon);
            CampaignAudio.Extract();
            sounds?.Anchor();
        }

        private void SetLift(float time)
        {
            if (LiftTime < 1.75f && time >= 1.75f) sounds?.Release();
            LiftTime = time;
        }

        // The guest's world clock is paused. Drive visuals and sounds from the host's phase.
        internal void Sync(float age, float lift, Health passenger, Health partner)
        {
            Age = age;
            if (lift >= 0 && LiftTime < 0) BeginBoarding(passenger, partner);
            SetLift(lift);
        }

        private readonly struct Rider
        {
            private readonly Transform actor;
            private readonly Vector3 from, ground;
            private readonly float start, end;

            internal Rider(Transform actor, Vector3 center, float x, float y, float start, float end)
            {
                this.actor = actor;
                from = actor.position;
                ground = new Vector3(center.x + x, center.y + y, from.z);
                this.start = start;
                this.end = end;
            }

            internal void Move(float t, float lip, float above)
            {
                if (!actor) return;
                // Board behind the lip, then stay out of view when the doors close.
                if (t >= end)
                {
                    actor.position = ground + Vector3.up * above;
                    return;
                }
                float rise = Mathf.Pow(Mathf.InverseLerp(start, end, t), 1.9f);
                actor.position = Vector3.Lerp(from, ground, Mathf.SmoothStep(0, 1, t / start))
                    + Vector3.up * ((lip + .56f) * rise);
            }
        }

        internal IEnumerator Lift(Health passenger, CampaignCat cat = null, bool emergency = false, Health partner = null)
        {
            // Only the outgoing mission camera is taken over. A defeat may already have frozen the clock.
            Vector3 center = transform.position;
            Vector3 initial = view ? view.transform.position : center;
            float size = view ? view.orthographicSize : 5.625f;
            if (view)
            {
                view.GetComponentInParent<CameraController>()?.SetAutoUpdatePos(false);
                if (view.TryGetComponent<CinemachineBrain>(out var brain)) brain.enabled = false;
            }
            if (emergency)
            {
                for (float e = 0; e < .32f; e += Time.unscaledDeltaTime)
                {
                    Age = Arrival * e / .32f;
                    yield return null;
                }
                Age = Arrival;
            }
            BeginBoarding(passenger, partner);
            var companion = cat?.Transform;
            float left = partner ? (companion ? -1.18f : -.69f) : companion ? -.56f : 0;
            var isaac = new Rider(passenger.transform, center, left, .24f, .42f, 1.61f);
            Rider other = default, pet = default;
            if (partner) other = new Rider(partner.transform, center, companion ? .06f : .69f, .35f, .5f, Ascent);
            if (companion)
            {
                SortPassenger(companion);
                pet = new Rider(companion, center, partner ? 1.29f : .81f, -.24f, .34f, 1.56f);
                CampaignAudio.Meow(.38f, .6f);
            }
            float above = Mathf.Max(20f, 3 * size);
            float elapsed = 0;
            while (elapsed < Departure)
            {
                SetLift(elapsed);
                if (view)
                {
                    float pan = Mathf.SmoothStep(0, 1, elapsed / .67f);
                    float framing = Mathf.Max(5.625f, 5.6f / view.aspect);
                    var focus = new Vector3(center.x, center.y + framing * .48f, initial.z);
                    view.transform.position = Vector3.Lerp(initial, focus, pan);
                    view.orthographicSize = Mathf.Lerp(size, framing, pan);
                }
                float lip = dock.Lip;
                isaac.Move(elapsed, lip, above);
                other.Move(elapsed, lip, above);
                if (companion) cat.Embark(elapsed);
                pet.Move(elapsed, lip, above);
                yield return null;
                float step = emergency ? Time.unscaledDeltaTime * (Departure / .81f) : Time.deltaTime;
                Age += step;
                elapsed += step;
            }
            SetLift(Departure);
            isaac.Move(Departure, 0, above);
            other.Move(Departure, 0, above);
            pet.Move(Departure, 0, above);
        }

        private void OnDestroy() => dock?.Release();
    }
}
