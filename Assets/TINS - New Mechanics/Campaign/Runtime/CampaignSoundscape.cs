using UnityEngine;

namespace TINS.Campaign
{
    // Bound to the current scene so neither loop can follow the player back to the ship.
    internal sealed class CampaignSoundscape : MonoBehaviour
    {
        private const float PlanetGain = .065f;
        private const float HordeGain = .048f;
        private CampaignMissionRuntime mission;
        private EnemySpawnManager spawns;
        private PlayerInputHandler player;
        private AudioSource planet, crowd;
        private Vector2 previous;
        private float distance, nextStep;
        private int step;
        private bool aboard;

        internal static void Bind(PlayerInputHandler input, CampaignMissionRuntime runtime = null,
            EnemySpawnManager enemies = null)
        {
            if (!input || input.TryGetComponent<CampaignSoundscape>(out _)) return;
            var bed = input.gameObject.AddComponent<CampaignSoundscape>();
            bed.player = input;
            bed.previous = input.transform.position;
            bed.mission = runtime;
            bed.spawns = enemies;
            bed.aboard = runtime == null;
            if (bed.aboard) return;
            bed.planet = bed.Loop(runtime.Planet.id);
            bed.crowd = bed.Loop("Horde");
            // Replace only the old shared cave bed in this mission. Leave music and base alone.
            if (bed.planet)
                foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                    if (source.gameObject.scene == input.gameObject.scene && source.loop &&
                        source.clip && source.clip.name == "Cave 4 Loop")
                        source.Stop();
        }

        private AudioSource Loop(string clipName)
        {
            var clip = Resources.Load<AudioClip>("CampaignSfx/" + clipName);
            if (!clip) return null;
            var channel = new GameObject("Ambience - " + clipName);
            channel.transform.SetParent(transform, false);
            var source = channel.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = CampaignAudio.EffectsMixer;
            source.clip = clip;
            source.spatialBlend = 0;
            source.volume = 0;
            source.loop = true;
            source.Play();
            return source;
        }

        private void LateUpdate()
        {
            bool paused = Time.timeScale <= 0f || CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen;
            if (!aboard)
            {
                bool active = mission && !mission.IsResolved;
                float pressure = active && spawns ? Mathf.InverseLerp(6f, 24f, spawns.ActiveCampaignEnemies) : 0f;
                float gain = paused ? 0f : 1f;
                Fade(planet, gain * PlanetGain * (active ? 1f : .32f));
                Fade(crowd, gain * HordeGain * pressure);
            }
            Vector2 position = transform.position;
            float moved = (position - previous).magnitude;
            previous = position;
            if (paused || !player || !player.MovementInputEnabled || moved <= .0001f ||
                moved > Mathf.Max(.35f, 12f * Time.deltaTime))
            {
                if (paused || moved > .35f) distance = 0f;
                return;
            }
            distance += moved;
            if (distance < .95f || Time.time < nextStep) return;
            distance = 0f;
            nextStep = Time.time + .235f;
            var first = aboard ? CampaignSound.ShipStep1 : CampaignSound.SoilStep1;
            CampaignAudio.Play((CampaignSound)((int)first + step), aboard ? .16f : .085f, .036f);
            step = (step + 1) % 4;
        }

        private static void Fade(AudioSource source, float target)
        {
            if (source) source.volume = Mathf.MoveTowards(source.volume, target,
                Time.unscaledDeltaTime * (target < source.volume ? .16f : .055f));
        }

        private void OnDestroy()
        {
            if (!aboard) CampaignAudio.StopCombat();
        }
    }
}
