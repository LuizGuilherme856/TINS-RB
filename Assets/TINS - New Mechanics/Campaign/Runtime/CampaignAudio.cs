using UnityEngine;
using UnityEngine.Audio;

namespace TINS.Campaign
{
    // One UI cue per frame. A specific result takes precedence over its button click.
    internal enum CampaignCue { None, Hover, Forward, Back, Popup, Purchase, Equip, MissionStart, Error }

    [DefaultExecutionOrder(12000)]
    internal sealed partial class CampaignAudio : MonoBehaviour
    {
        private static CampaignAudio instance;
        private CampaignCatalog catalog;
        private AudioSource ui, mission;
        private CampaignCue pending;
        private float nextHover;
        private GameObject settingsFocus;
        private float releaseFocusAt;

        // A settings row can receive both Select and PointerEnter, also from its child buttons.
        internal static bool TrySettingsHover(Component source)
        {
            if (source.gameObject.scene.name != CampaignMainMenu.SettingsScene &&
                !source.GetComponentInParent<CampaignOptions>()) return false;
            var audio = Instance;
            if (!audio) return true;
            var parent = source.GetComponentInParent<OnButtonSelectFeedbacks>();
            var row = parent ? parent.gameObject : source.gameObject;
            // Moving across a label, arrow or highlight can emit Exit and Enter for the same row.
            bool repeated = audio.settingsFocus == row && Time.unscaledTime < audio.releaseFocusAt;
            audio.releaseFocusAt = float.PositiveInfinity;
            if (repeated) return true;
            audio.settingsFocus = row;
            Request(CampaignCue.Hover);
            return true;
        }

        internal static void LeaveSettingsRow(GameObject row)
        {
            if (instance && instance.settingsFocus == row)
                instance.releaseFocusAt = Time.unscaledTime + .12f;
        }

        private static CampaignAudio Instance
        {
            get
            {
                if (instance) return instance;
                var data = Resources.Load<CampaignCatalog>("CampaignCatalog");
                if (!data) return null;
                var host = new GameObject("Áudio da campanha");
                DontDestroyOnLoad(host);
                instance = host.AddComponent<CampaignAudio>();
                instance.catalog = data;
                instance.ui = instance.CreateSource(data.buttonMixer);
                instance.mission = instance.CreateSource(data.missionMixer);
                return instance;
            }
        }

        private AudioSource CreateSource(AudioMixerGroup output)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.outputAudioMixerGroup = output;
            return source;
        }

        internal static void Request(CampaignCue cue)
        {
            var audio = Instance;
            if (!audio || cue <= audio.pending) return;
            if (cue == CampaignCue.Hover && Time.unscaledTime < audio.nextHover) return;
            audio.pending = cue;
        }

        private void LateUpdate()
        {
            if (settingsFocus && Time.unscaledTime >= releaseFocusAt) settingsFocus = null;
            if (pending == CampaignCue.None) return;
            if (uiResultFrame == Time.frameCount && pending <= CampaignCue.Popup)
            {
                pending = CampaignCue.None;
                return;
            }
            (AudioClip clip, float gain) = pending switch
            {
                CampaignCue.Hover => (catalog.buttonHover, .32f),
                CampaignCue.Forward => (catalog.buttonClick, .41f),
                CampaignCue.Back => (catalog.buttonBack, .55f),
                CampaignCue.Popup => (catalog.popupSound, .34f),
                CampaignCue.Purchase => (catalog.skillPurchase, .62f),
                CampaignCue.Equip => (catalog.equipSound, .45f),
                CampaignCue.MissionStart => (catalog.missionStartSound, .55f),
                CampaignCue.Error => (catalog.buttonError, .38f),
                _ => (null, 0f)
            };
            gain *= pending == CampaignCue.Error ? 1.30f : 1.20f;
            nextHover = Time.unscaledTime + (pending == CampaignCue.Hover && !settingsFocus ? .075f : .14f);
            pending = CampaignCue.None;
            if (clip) ui.PlayOneShot(clip, gain);
        }

        // Keep the long tails audible during defeat slow motion and the return to the ship.
        internal static void PlayFlight()
        {
            var audio = Instance;
            if (audio && audio.catalog.flightSound) audio.mission.PlayOneShot(audio.catalog.flightSound, .5f);
        }

        internal static void PlayHeart(AudioClip clip, float volume)
        {
            var audio = Instance;
            if (audio && clip) audio.mission.PlayOneShot(clip, volume);
        }

        internal static void TowerHealed()
        {
            var audio = Instance;
            if (audio && audio.catalog.towerHealSound)
                audio.mission.PlayOneShot(audio.catalog.towerHealSound, .46f);
        }

        internal static void TowerCollapsed()
        {
            var audio = Instance;
            if (audio && audio.catalog.towerExplosionSound)
                audio.mission.PlayOneShot(audio.catalog.towerExplosionSound, .72f);
        }

        internal static void Defeat()
        {
            var audio = Instance;
            if (audio && audio.catalog.defeatSound) audio.mission.PlayOneShot(audio.catalog.defeatSound, 1f);
        }

        internal static void Extract()
        {
            var audio = Instance;
            if (audio && audio.catalog.extractionSound) audio.mission.PlayOneShot(audio.catalog.extractionSound, .55f);
        }
    }
}
