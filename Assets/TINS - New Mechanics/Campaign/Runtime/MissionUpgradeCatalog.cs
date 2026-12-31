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
        internal string Description => CampaignText.Get(id + ".info");
    }

    // Definitions only. The mission owns the draw pile, acquired effects and cooldowns.
    [CreateAssetMenu(menuName = "TINS/Campaign/Mission upgrades", fileName = "MissionUpgrades")]
    public sealed class MissionUpgradeCatalog : ScriptableObject
    {
        public MissionUpgrade[] entries;
    }
}
