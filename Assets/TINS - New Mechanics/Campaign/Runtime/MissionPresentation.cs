using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace TINS.Campaign
{
    internal static class MissionPresentation
    {
        internal static IEnumerator Purification(GameObject owner, PurificationReveal lightReveal,
            CampaignDarknessBands darkness, List<GameObject> corpses, Vector2 origin, float arenaRadius,
            float corpseThrowDistance, AudioClip purificationBurstSound, float purificationBurstDuration)
        {
            var throws = new List<(Transform body, Vector3 start, Vector2 direction, float distance, float angle)>();
            foreach (GameObject corpse in corpses)
            {
                if (corpse == null || !corpse.activeInHierarchy) continue;
                Vector2 offset = (Vector2)corpse.transform.position - origin;
                Vector2 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector2.right;
                float distance = corpseThrowDistance * Random.Range(0.85f, 1.3f);
                foreach (Rigidbody2D body in corpse.GetComponentsInChildren<Rigidbody2D>())
                    body.simulated = false;
                arenaRadius = Mathf.Max(arenaRadius, offset.magnitude + distance);
                // Fixed perspective corpses such as the Rastejante must stay upright during the burst.
                bool upright = corpse.TryGetComponent<Rigidbody2D>(out var rigid) && rigid.freezeRotation &&
                    !corpse.TryGetComponent<AnimatedEnemyCorpse>(out _);
                throws.Add((corpse.transform, corpse.transform.position, direction, distance, upright ? 0f : Random.Range(-160f, 160f)));
            }

            if (purificationBurstSound != null)
            {
                AudioSource audio = owner.AddComponent<AudioSource>();
                audio.outputAudioMixerGroup = CampaignAudio.EffectsMixer;
                audio.PlayOneShot(purificationBurstSound, 0.22f);
            }
            Object.FindFirstObjectByType<ControlCameraShake>()?.TriggerCameraShake(75f, 2.4f);
            float initialRadius = lightReveal.Radius;
            arenaRadius += 2f; // Keep the final shockwave beyond the visible arena.
            float elapsed = 0f;
            while (true)
            {
                float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, purificationBurstDuration));
                float travel = 1f - Mathf.Pow(1f - progress, 2f);
                float radius = Mathf.Lerp(initialRadius, arenaRadius, travel);
                if (darkness) darkness.PurificationProgress = Mathf.SmoothStep(0f, 1f, progress);
                lightReveal.Radius = radius;
                darkness?.SetPurificationWave(radius, 1.35f, 0.9f * (1f - progress));
                foreach (var launched in throws)
                    if (launched.body != null)
                        launched.body.SetPositionAndRotation(launched.start + (Vector3)(launched.direction * launched.distance * travel),
                            Quaternion.Euler(0f, 0f, launched.angle * travel));
                if (progress >= 1f) break;
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            darkness?.SetPurificationWave(0f, 0f, 0f);
        }

    }
}
