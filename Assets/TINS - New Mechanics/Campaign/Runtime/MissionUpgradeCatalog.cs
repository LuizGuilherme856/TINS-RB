using System;
using UnityEngine;

namespace TINS.Campaign
{
    public enum UpgradeTarget { Player, Furnace }

    public enum MissionUpgradeEffect
    {
        Ricochet = 0, Overdrive = 1, Supernova = 2, FrostStep = 3,
        Backdraft = 4, Razor = 5, LastEmber = 6, Reforge = 7,
        SolarFlare = 8, Vortex = 9, Purge = 10, SoulShield = 11
    }

    [Serializable]
    public sealed class MissionUpgrade
    {
        [Tooltip("Chave de localização e nome da pasta em FurnaceCards/Icones.")]
        public string id;
        public MissionUpgradeEffect effect;
        [Tooltip("Destino do ícone ao confirmar a escolha.")]
        public UpgradeTarget target;
        public bool requiresFlash;

        internal string Title => CampaignText.Get(id);
        internal string Description(MissionUpgradeCatalog settings)
        {
            string key = id + ".info";
            return effect switch
            {
                MissionUpgradeEffect.Overdrive => CampaignText.Format(key, settings.fireRateBonusPercent),
                MissionUpgradeEffect.FrostStep => CampaignText.Format(key, settings.freezeSeconds),
                MissionUpgradeEffect.Backdraft => CampaignText.Format(key, settings.repulsionRadius),
                MissionUpgradeEffect.Razor => CampaignText.Format(key, settings.bladeInterval),
                MissionUpgradeEffect.Reforge => CampaignText.Format(key, settings.killsPerRepair),
                MissionUpgradeEffect.Purge => CampaignText.Format(key, settings.executePercent, settings.executeRadius),
                MissionUpgradeEffect.SoulShield => CampaignText.Format(key, settings.shieldSeconds),
                _ => CampaignText.Get(key)
            };
        }
    }

    // Definitions only. The mission owns the draw pile, acquired effects and cooldowns.
    [CreateAssetMenu(menuName = "TINS/Campaign/Mission upgrades", fileName = "MissionUpgrades")]
    public sealed class MissionUpgradeCatalog : ScriptableObject
    {
        [Header("Escolhas durante a missão")]
        [Range(1, 3), Tooltip("O layout de pixel art suporta até três opções.")] public int cardsPerOffer = 3;
        [Tooltip("Progresso da missão para cada escolha, em ordem crescente. Vazio desliga as cartas.")]
        [Range(.01f, .99f)] public float[] offerProgress = { .33f, .66f };
        [Min(0f)] public float minimumChoiceInterval = 1.5f;
        public MissionUpgrade[] entries;

        [Header("Jogador")]
        [Min(0f)] public float ricochetDamage = .55f;
        [Min(0f)] public float fireRateBonusPercent = 40f;
        [Min(.01f)] public float supernovaRadius = 2.8f;
        [Min(.01f)] public float freezeRadius = 3f;
        [Min(.01f)] public float freezeSeconds = 1.25f;
        [Header("Fornalha")]
        [Min(.01f)] public float repulsionRadius = 6f;
        [Min(0f)] public float repulsionForce = 12f;
        [Min(.01f)] public float bladeInterval = 4f;
        [Min(.01f)] public float bladeRadius = 6f;
        [Range(0f, 1f)] public float bladeHealthFraction = .5f;
        [Range(0f, 1f)] public float eliteBladeHealthFraction = .1f;
        [Min(1)] public int killsPerRepair = 12;
        [Min(.01f)] public float flareRadius = 8f;
        [Min(.01f)] public float vortexCooldown = 1f;
        [Min(.01f)] public float vortexTriggerRadius = 6f;
        [Min(.01f)] public float vortexPullRadius = 4f;
        [Min(0f)] public float vortexForce = 8f;
        [Min(.01f)] public float executeRadius = 5f;
        [Range(0, 100)] public int executePercent = 20;
        [Min(.01f)] public float shieldSeconds = 2f;
    }
}
