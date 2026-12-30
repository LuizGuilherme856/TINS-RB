using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;

namespace TINS.Campaign
{
    internal enum CampaignSound
    {
        LowHealth, Wave, Surround, FlashEmpty, FlashPerfect, UpgradeReady,
        Deposit, Repulsion, FlashPush, Material, Timing, Critical, SuperCritical, LastShot,
        ProphetStrike, ColossusStrike, Prophet, Colossus, Purified, MissionVictory, Beacon,
        Dash, Turret, Blade, Boundary, ShipStep1, ShipStep2, ShipStep3, ShipStep4,
        SoilStep1, SoilStep2, SoilStep3, SoilStep4, FurnaceHit,
        CatHiss, CatMeow, CatMeow2, CatMeow3, CatMeow4, CatPurr, Blizzard, CatRescued, EliteWave, CrawlerBreath, CrawlerReveal,
        // UI sounds use the same mixer as the existing campaign buttons.
        Branches, Route, SoulsTick, SoulsTotal, MaterialsTick, MaterialsTotal,
        Expeditions, Rack, Console, Pause, Resume, ReturnTitle, Reset, Refund, RefundAll
    }

    internal sealed partial class CampaignAudio
    {
        private sealed class Voice
        {
            public MMF_Player player;
            public MMF_Sound sound;
            public AudioSource source;
            public float readyAt;
        }

        private readonly Dictionary<CampaignSound, Voice> voices = new();
        private static readonly CampaignSound[] Meows =
            { CampaignSound.CatMeow, CampaignSound.CatMeow2, CampaignSound.CatMeow3, CampaignSound.CatMeow4 };
        private int lastMeow = -1;
        private float nextMeow;

        internal static void Meow(float volume, float interval = 0f)
        {
            var audio = Instance;
            if (!audio || Time.unscaledTime < audio.nextMeow) return;
            int index = Random.Range(0, audio.lastMeow < 0 ? Meows.Length : Meows.Length - 1);
            if (audio.lastMeow >= 0 && index >= audio.lastMeow) index++;
            audio.lastMeow = index;
            audio.nextMeow = Time.unscaledTime + interval;
            Play(Meows[index], volume, .035f);
        }

        private float nextCritical;
        private int uiResultFrame = -1;
        internal static UnityEngine.Audio.AudioMixerGroup EffectsMixer =>
            Instance ? instance.catalog.missionMixer : null;

        // A cached MMF source per cue keeps repeated hits and steps bounded during large waves.
        private Voice CreateVoice(CampaignSound cue)
        {
            var clip = Resources.Load<AudioClip>("CampaignSfx/" + cue);
            if (!clip) return null;
            var host = new GameObject("MMF - " + cue);
            host.transform.SetParent(transform, false);
            var player = host.AddComponent<MMF_Player>();
            player.CanPlayWhileAlreadyPlaying = true;
            bool menu = cue >= CampaignSound.Branches;
            var sound = new MMF_Sound
            {
                Sfx = clip, PlayMethod = MMF_Sound.PlayMethods.Cached,
                SpatialBlend = 0f, SfxAudioMixerGroup = menu ? catalog.buttonMixer : catalog.missionMixer
            };
            player.FeedbacksList = new List<MMF_Feedback> { sound };
            player.Initialization();
            var source = host.GetComponentInChildren<AudioSource>();
            if (source) source.ignoreListenerPause = true;
            return new Voice { player = player, sound = sound, source = source };
        }

        internal static void Play(CampaignSound cue, float volume, float variation = 0f,
            float interval = 0f, float pan = 0f, float pitch = 1f, bool replacesClick = false)
        {
            var audio = Instance;
            if (!audio) return;
            if (!audio.voices.TryGetValue(cue, out var voice))
            {
                voice = audio.CreateVoice(cue);
                if (voice == null) return;
                audio.voices.Add(cue, voice);
            }
            if (Time.unscaledTime < voice.readyAt) return;
            if (replacesClick) audio.uiResultFrame = Time.frameCount;
            voice.readyAt = Time.unscaledTime + interval;
            if (cue is CampaignSound.SoulsTick or CampaignSound.MaterialsTick) volume *= 2f;
            else if (cue is CampaignSound.SoulsTotal or CampaignSound.MaterialsTotal) volume *= 1.7f;
            else if (cue >= CampaignSound.Branches || cue is CampaignSound.MissionVictory or CampaignSound.Purified)
                volume *= 1.2f;
            voice.sound.MinVolume = voice.sound.MaxVolume = Mathf.Clamp01(volume);
            voice.sound.MinPitch = pitch - variation;
            voice.sound.MaxPitch = pitch + variation;
            voice.sound.PanStereo = pan;
            voice.player.PlayFeedbacks();
        }

        internal static void Stop(CampaignSound cue)
        {
            if (!instance || !instance.voices.TryGetValue(cue, out var voice)) return;
            if (voice.source) voice.source.Stop();
            voice.readyAt = 0f;
        }

        internal static void StopCombat()
        {
            if (!instance) return;
            foreach (var cue in instance.voices.Keys)
                if (cue < CampaignSound.Branches && cue != CampaignSound.Purified &&
                    cue != CampaignSound.MissionVictory && cue != CampaignSound.UpgradeReady)
                    Stop(cue);
            instance.nextCritical = 0f;
        }

        internal static void Critical(CriticalDamage type)
        {
            if (type != CriticalDamage.critical && type != CriticalDamage.superCritical) return;
            if (!Instance || Time.unscaledTime < instance.nextCritical) return;
            instance.nextCritical = Time.unscaledTime + .1f;
            Play(type == CriticalDamage.superCritical ? CampaignSound.SuperCritical : CampaignSound.Critical,
                .23f, .033f);
        }

        internal static void HeavyEnemy(string enemyName, bool entering)
        {
            if (enemyName == "Profeta da Brasa")
                Play(entering ? CampaignSound.Prophet : CampaignSound.ProphetStrike,
                    entering ? .42f : .28f, .03f, entering ? 2f : .45f);
            else if (enemyName == "Colosso de Monitores")
                Play(entering ? CampaignSound.Colossus : CampaignSound.ColossusStrike,
                    entering ? .43f : .3f, .03f, entering ? 2f : .45f);
        }
    }
}
