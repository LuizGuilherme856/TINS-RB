using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace TINS.Campaign
{
    // Scene-owned: leaving the title or a mission also releases every scheduled voice.
    internal sealed class PixelVoidMusic : MonoBehaviour
    {
        private float Beat { get; set; }
        private string folder;
        private const float MissionGain = .32f;
        private float backgroundGain = .32f;
        private readonly List<EnemyHealth> enemies = new(32);
        private readonly List<AudioLowPassFilter> filters = new(5);
        private AudioMixerGroup output;
        private AudioSource title, atmosphere, bass, drums, guitar, boss, pulse, ending;
        private CampaignMissionRuntime mission;
        private EnemySpawnManager spawner;
        private Health player;
        private float maxHp, nextScan, pressure, intensity, eliteMix, bossMix, danger, gain;
        private bool elite, finalWave, critical, finished;

        internal static void PlayTitle(Transform owner)
        {
            var music = Create(owner, "PixelVoid");
            if (!music) return;
            // On a cold start the title precedes the Game Session that applies saved volumes.
            const string key = "MusicVolume";
            if (PlayerPrefs.HasKey(key)) music.output.audioMixer.SetFloat(key, PlayerPrefs.GetFloat(key));
            music.title = music.Channel("Pixel Void");
            music.title.Play();
        }

        internal static void PlayShip(Transform owner)
        {
            if (!Resources.Load<AudioClip>("QuietlyHopeful/Quietly Hopeful")) return;
            var music = Create(owner, "QuietlyHopeful");
            if (!music) return;
            music.backgroundGain = .20f;
            const string key = "MusicVolume";
            if (PlayerPrefs.HasKey(key)) music.output.audioMixer.SetFloat(key, PlayerPrefs.GetFloat(key));
            music.title = music.Channel("Quietly Hopeful");
            music.title.Play();
        }

        // Called before separating the host simulation from the guest presentation.
        // Both load the same autoplay sources, but only the host starts the new stems.
        internal static void StopLegacyTrack(CampaignMissionRuntime runtime, CampaignCatalog catalog)
        {
            if (!catalog || !catalog.missionMixer || !CampaignEdition.Includes(runtime.Planet.id)) return;
            var groups = catalog.missionMixer.audioMixer.FindMatchingGroups("Music");
            if (groups.Length == 0) return;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (source.gameObject.scene == runtime.gameObject.scene && source.playOnAwake &&
                    source.loop && source.outputAudioMixerGroup == groups[0])
                {
                    source.Stop();
                    source.playOnAwake = false;
                }
        }

        internal static PixelVoidMusic PlayMission(CampaignMissionRuntime runtime, Health health, EnemySpawnManager enemies)
        {
            string soundtrack = runtime.Planet.id switch
            {
                "velaria" or "asterim" or "dorsalia" => "PixelVoid",
                "nivora" or "marevia" or "varkora" or "sun" => "VoidCircuit",
                _ => null
            };
            if (soundtrack == null) return null;
            var music = Create(runtime.transform, soundtrack);
            if (!music) return null;
            music.mission = runtime;
            music.player = health;
            music.maxHp = Mathf.Max(1f, health.GetCurrentHealth());
            music.spawner = enemies;

            music.atmosphere = music.Channel("Atmosphere", true);
            music.bass = music.Channel("Bass", true);
            music.drums = music.Channel("Drums", true);
            music.guitar = music.Channel("Guitar", true);
            music.boss = music.Channel("FinalWave", true);
            music.pulse = music.Channel("Pulse");
            music.ending = music.Channel("Purification");
            music.ending.loop = false;

            // All loops share the same downbeat. 32 bars of stems, 16 of boss, 1 of pulse.
            music.Beat = music.pulse.clip.length / 4f;
            double downbeat = AudioSettings.dspTime + .15;
            music.atmosphere.PlayScheduled(downbeat);
            music.bass.PlayScheduled(downbeat);
            music.drums.PlayScheduled(downbeat);
            music.guitar.PlayScheduled(downbeat);
            music.boss.PlayScheduled(downbeat);
            music.pulse.PlayScheduled(downbeat);
            return music;
        }

        private static PixelVoidMusic Create(Transform owner, string soundtrack)
        {
            var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            if (!catalog || !catalog.missionMixer) return null;
            var groups = catalog.missionMixer.audioMixer.FindMatchingGroups("Music");
            if (groups.Length == 0) return null;
            var host = new GameObject(soundtrack switch
            {
                "VoidCircuit" => "Void Circuit",
                "QuietlyHopeful" => "Quietly Hopeful",
                _ => "Pixel Void"
            });
            host.transform.SetParent(owner, false);
            var music = host.AddComponent<PixelVoidMusic>();
            music.output = groups[0];
            music.folder = soundtrack + "/";
            return music;
        }

        private AudioSource Channel(string track, bool muffle = false)
        {
            var channel = new GameObject(track);
            channel.transform.SetParent(transform, false);
            var source = channel.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = output;
            source.spatialBlend = 0f;
            source.priority = 32;
            source.volume = 0f;
            source.loop = true;
            source.clip = Resources.Load<AudioClip>(folder + track);
            if (muffle)
            {
                var filter = channel.AddComponent<AudioLowPassFilter>();
                filter.enabled = false;
                filters.Add(filter);
            }
            return source;
        }

        private void ScanEncounter()
        {
            int nearby = 0;
            elite = false;
            if (spawner)
            {
                // Active enemies are parented to the spawner; pooled ones have an inactive parent.
                spawner.GetComponentsInChildren(false, enemies);
                Vector2 center = player.transform.position;
                foreach (var enemy in enemies)
                {
                    if (!enemy || enemy.currentHealth <= 0f) continue;
                    if (enemy.IsCampaignElite) elite = true;
                    if (((Vector2)enemy.transform.position - center).sqrMagnitude <= 49f) nearby++;
                }
                finalWave = spawner.IsBossWaveAnnounced || !string.IsNullOrEmpty(spawner.ActiveBossName);
            }
            float light = Mathf.InverseLerp(mission.Planet.initialLightRadius,
                mission.Planet.missionTargetRadius, mission.EnemyPressureRadius);
            pressure = Mathf.Clamp01((nearby > 0 ? .3f : 0f) + nearby * .12f + light * .22f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool loading = CampaignMissionVignette.IsLoading;
            if (title)
            {
                title.volume = Mathf.MoveTowards(title.volume, loading ? 0f : backgroundGain, dt * (loading ? 1.6f : .6f));
                return;
            }

            bool paused = AvenueLink.SeparateAudio && mission.Duo
                ? mission.Duo.WaitingForHost
                : Time.timeScale <= 0f || CampaignJourneyPopup.IsOpen;
            if (!finished && !paused && !loading)
            {
                if (Time.unscaledTime >= nextScan)
                {
                    nextScan = Time.unscaledTime + .2f;
                    ScanEncounter();
                }
                float hp = player.GetCurrentHealth();
                maxHp = Mathf.Max(maxHp, hp);
                critical = hp > 0f && hp <= maxHp * (critical ? .4f : .25f);
            }

            float target = loading || finished ? 0f : paused ? .4f : 1f;
            gain = Mathf.MoveTowards(gain, target, dt / (loading ? .22f : Beat));
            intensity = Mathf.MoveTowards(intensity, pressure, dt / (pressure > intensity ? 2 * Beat : 4 * Beat));
            eliteMix = Mathf.MoveTowards(eliteMix, elite ? 1f : 0f, dt / (2 * Beat));
            bossMix = Mathf.MoveTowards(bossMix, finalWave ? 1f : 0f, dt / (2 * Beat));
            danger = Mathf.MoveTowards(danger, critical && !paused && !finished ? 1f : 0f, dt / Beat);
            foreach (var filter in filters)
            {
                filter.enabled = danger > 0f;
                if (filter.enabled) filter.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Sqrt(danger));
            }

            float level = MissionGain * gain * (1f - .36f * danger);
            float mix = level * Mathf.Max(0f, Mathf.Cos(bossMix * Mathf.PI * .5f));
            float action = Mathf.Max(intensity, eliteMix);
            atmosphere.volume = mix * Mathf.Lerp(1.55f, 1f, action);
            bass.volume = mix * Mathf.Lerp(.44f, 1f, action);
            drums.volume = mix * (.12f + .78f * action + .12f * eliteMix);
            guitar.volume = mix * (.24f + .66f * action + .58f * eliteMix);
            boss.volume = level * Mathf.Sin(bossMix * Mathf.PI * .5f);
            pulse.volume = .24f * danger * gain;

            if (finished)
            {
                if (ending.isPlaying)
                    ending.volume = Mathf.MoveTowards(ending.volume, loading ? 0f : .32f, dt * (loading ? 1.6f : .4f));
                if (gain == 0f && drums.isPlaying)
                    foreach (var source in GetComponentsInChildren<AudioSource>())
                        if (source.loop) source.Stop();
                if (gain == 0f && !ending.isPlaying) enabled = false;
            }
        }

        internal void Resolve(bool victory)
        {
            finished = true;
            if (victory)
            {
                ending.Play();
                return;
            }

            // Stop even scheduled stems before the defeat cue. Ambience and UI use separate sources.
            foreach (var source in GetComponentsInChildren<AudioSource>(true)) source.Stop();
            enabled = false;
        }
    }
}
