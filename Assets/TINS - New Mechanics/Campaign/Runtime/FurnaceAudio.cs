using UnityEngine;

namespace TINS.Campaign
{
    [DisallowMultipleComponent]
    public sealed class FurnaceAudio : MonoBehaviour
    {
        [System.Serializable]
        private class Cue
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
            public Cue(float gain) => volume = gain;
        }

        [Header("Pouso")]
        [SerializeField] private Cue descent = new(.31f);
        [SerializeField] private Cue impact = new(.60f);
        [SerializeField] private Cue anchor = new(.38f);
        [SerializeField] private Cue power = new(.17f);
        [SerializeField] private Cue hatch = new(.21f);
        [SerializeField] private Cue ignition = new(.37f);

        [Header("Chama e repulsão")]
        [SerializeField] private Cue fire = new(.075f);
        [SerializeField, Min(3f)] private float audibleRadius = 12f;
        [SerializeField] private Cue growth = new(.29f);
        [SerializeField] private Cue charge = new(.16f);
        [SerializeField] private Cue release = new(.27f);
        [SerializeField, Min(0f)] private float pulseInterval = .86f;

        [Header("Destruição • explosão principal no CampaignCatalog")]
        [SerializeField] private Cue extinguish = new(.32f);
        [SerializeField] private Cue buckle = new(.38f);
        [SerializeField] private Cue shards = new(.55f);
        [SerializeField] private Cue settle = new(.42f);

        private AudioSource bed, effects;
        private float stage, nextPulse;
        private bool paused, destroyed;

        private void Awake()
        {
            bed = CreateSource();
            effects = CreateSource();
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = CampaignAudio.EffectsMixer;
            source.spatialBlend = 0f;
            return source;
        }

        private void Play(Cue cue)
        {
            if (cue.clip && cue.volume > 0f) effects.PlayOneShot(cue.clip, cue.volume);
        }

        internal void Descend(float secondsToImpact)
        {
            if (!descent.clip) return;
            bed.clip = descent.clip;
            bed.volume = descent.volume;
            bed.pitch = Mathf.Clamp(descent.clip.length / secondsToImpact, .5f, 3f);
            bed.Play();
        }

        internal void Impact()
        {
            bed.Stop();
            Play(impact);
        }

        internal void Anchor() => Play(anchor);
        internal void Approach()
        {
            if (descent.clip && descent.volume > 0f) effects.PlayOneShot(descent.clip, descent.volume * .8f);
        }
        internal void PowerOn() => Play(power);
        internal void OpenHatch() => Play(hatch);
        internal void Ignite() => Play(ignition);

        internal void Extinguish()
        {
            bed.Stop();
            bed.loop = false;
        }

        internal void SetFire(int level)
        {
            stage = Mathf.InverseLerp(1, 4, level);
            if (bed.loop) return;
            bed.Stop();
            if (!fire.clip) return;
            bed.clip = fire.clip;
            bed.volume = 0f;
            bed.pitch = Mathf.Lerp(.94f, 1.08f, stage);
            bed.loop = true;
            bed.Play();
        }

        internal void Grow()
        {
            if (CampaignMissionRuntime.Active?.IsResolved != true) Play(growth);
        }

        // Pair each audible charge with its own release even when several waves overlap.
        internal bool Charge()
        {
            if (Time.time < nextPulse) return false;
            nextPulse = Time.time + pulseInterval;
            Play(charge);
            return true;
        }

        internal void Release() => Play(release);

        private void Update()
        {
            if (destroyed) return;
            bool pause = Time.timeScale <= 0f;
            if (pause != paused)
            {
                paused = pause;
                if (pause) { bed.Pause(); effects.Pause(); }
                else { bed.UnPause(); effects.UnPause(); }
            }
            if (paused || !bed.loop) return;

            // The 2D camera sits far behind the world. Attenuate by player distance in XY.
            var mission = CampaignMissionRuntime.Active;
            float gain = 0f;
            if (mission && !mission.IsResolved && mission.SpawnPlayer)
            {
                float distance = Vector2.Distance(transform.position, mission.SpawnPlayer.position);
                gain = fire.volume * Mathf.Lerp(.6f, 1f, stage) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, audibleRadius, distance)));
            }
            bed.volume = Mathf.MoveTowards(bed.volume, gain, Time.deltaTime * .42f);
            bed.pitch = Mathf.MoveTowards(bed.pitch, Mathf.Lerp(.94f, 1.08f, stage), Time.deltaTime * .25f);
        }

        internal void CollapseFrame(int frame)
        {
            switch (frame)
            {
                case 0:
                    destroyed = true;
                    bed.Stop();
                    effects.Stop();
                    Play(extinguish);
                    break;
                case 5: Play(buckle); break;
                case 14: Play(shards); break;
                case 24: Play(settle); break;
            }
        }
    }
}
