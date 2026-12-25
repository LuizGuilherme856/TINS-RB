using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;
using TINS.Campaign;
using GraveyardShift.Gameplay;

/// <summary>Triggers the scene-authored MMF audio players for tower events.</summary>
public sealed class TowerAudioFeedbacks : MonoBehaviour
{
    private static TowerAudioFeedbacks instance;
    public static TowerAudioFeedbacks Instance
    {
        get
        {
            if (instance == null)
                instance = FindFirstObjectByType<TowerAudioFeedbacks>();
            return instance;
        }
    }

    [Header("Scene MMF Players")]
    [SerializeField] private MMF_Player towerLightGrowthPlayer;
    [SerializeField] private MMF_Player beamRechargePlayer;
    [SerializeField] private MMF_Player beamAttackPlayer;

    [Header("Magic Chimes 05")]
    [SerializeField, Range(0f, 1f)] private float soulPickupVolume = 1f;

    private MMF_Player skillCheckErrorPlayer;
    private MMF_Player noChargesPlayer;
    private MMF_Player crystalPickupPlayer;
    private AudioSource crystalDeliverySource;
    private AudioClip crystalDeliveryClip;
    private SkillCheckBar observedSkillCheck;
    private float nextSkillCheckSearchTime;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }

        instance = this;
        skillCheckErrorPlayer = CreateAudioPlayer("MMF - Skill Check Error Audio", "skill check error sound");
        noChargesPlayer = CreateAudioPlayer("MMF - No Charges Audio", "no charges feedback");
        crystalPickupPlayer = CreateAudioPlayer("MMF - Crystal Pickup Audio", "Soul collect SFX", Mathf.Clamp01(soulPickupVolume * 1.2f));
        crystalDeliveryClip = Resources.Load<AudioClip>("Audio/FurnaceDelivery");
        crystalDeliverySource = gameObject.AddComponent<AudioSource>();
        crystalDeliverySource.playOnAwake = false;
        crystalDeliverySource.outputAudioMixerGroup = CampaignAudio.EffectsMixer;
        crystalDeliverySource.spatialBlend = 0f;
        crystalDeliverySource.volume = .65f;
    }

    private void OnEnable()
    {
        if (instance == null)
            instance = this;
        BindSkillCheck();
    }

    private void Update()
    {
        if (observedSkillCheck == null && Time.unscaledTime >= nextSkillCheckSearchTime)
        {
            nextSkillCheckSearchTime = Time.unscaledTime + 0.5f;
            BindSkillCheck();
        }
    }

    private void OnDisable()
    {
        if (observedSkillCheck != null)
            observedSkillCheck.ResultResolved -= HandleSkillCheckResult;
        observedSkillCheck = null;
    }

    public void PlayTowerLightGrowth() => Play(towerLightGrowthPlayer);
    public void StopBeamRecharge()
    {
        if (beamRechargePlayer) beamRechargePlayer.StopFeedbacks();
    }

    public void PlayBeamRecharge()
    {
        if (TINS.Campaign.CampaignMissionRuntime.Active?.IsResolved != true)
            Play(beamRechargePlayer);
    }
    public void PlayBeamAttack() => Play(beamAttackPlayer);
    public void PlayNoCharges() => Play(noChargesPlayer);
    public void PlaySkillCheckError() => Play(skillCheckErrorPlayer);
    public void PlayCrystalPickup() => Play(crystalPickupPlayer);
    public void PlayResourceCachePickup() => CampaignAudio.Play(CampaignSound.Material, .52f, .025f);
    public void PlayCrystalDeposit(int deliveredCount)
    {
        if (crystalDeliverySource == null || crystalDeliveryClip == null) return;
        // As transfers accelerate, keep the rising notes clear of the repulsion and heal cues.
        crystalDeliverySource.pitch = Mathf.Min(1.8f, .86f + deliveredCount * .06f);
        float gain = deliveredCount == 1 ? 1f : deliveredCount <= 7 ? .81f : .75f;
        crystalDeliverySource.PlayOneShot(crystalDeliveryClip, gain);
    }

    private void BindSkillCheck()
    {
        if (observedSkillCheck != null)
            observedSkillCheck.ResultResolved -= HandleSkillCheckResult;

        observedSkillCheck = null;
        SkillCheckBar[] skillChecks = FindObjectsByType<SkillCheckBar>(FindObjectsSortMode.None);
        if (skillChecks.Length > 0)
        {
            observedSkillCheck = skillChecks[0];
            observedSkillCheck.ResultResolved += HandleSkillCheckResult;
        }
    }

    private void HandleSkillCheckResult(SkillCheckBar.SkillCheckResult result)
    {
        if (!result.hitTarget)
            PlaySkillCheckError();
    }

    private MMF_Player CreateAudioPlayer(string playerName, string resourceName, float volume = 1f)
    {
        AudioClip clip = Resources.Load<AudioClip>("Audio/" + resourceName);
        if (clip == null)
        {
            Debug.LogError($"Audio clip not found at Assets/TINS - New Mechanics/Resources/Audio/{resourceName}.mp3", this);
            return null;
        }

        GameObject playerObject = new GameObject(playerName);
        playerObject.transform.SetParent(transform, false);
        MMF_Player player = playerObject.AddComponent<MMF_Player>();
        player.FeedbacksList = new List<MMF_Feedback>
        {
            new MMF_Sound
            {
                Sfx = clip,
                PlayMethod = MMF_Sound.PlayMethods.OnDemand,
                SfxAudioMixerGroup = CampaignAudio.EffectsMixer,
                MinVolume = volume,
                MaxVolume = volume,
                SpatialBlend = 0f
            }
        };
        player.Initialization();
        return player;
    }

    private static void Play(MMF_Player player)
    {
        if (player == null)
        {
            Debug.LogError("Tower audio MMF_Player reference is missing.");
            return;
        }

        if (!player.gameObject.activeInHierarchy)
            player.gameObject.SetActive(true);
        if (!player.enabled)
            player.enabled = true;

        player.PlayFeedbacks();
    }

    private void OnDestroy()
    {
        if (observedSkillCheck != null)
            observedSkillCheck.ResultResolved -= HandleSkillCheckResult;
        if (instance == this) instance = null;
    }
}
