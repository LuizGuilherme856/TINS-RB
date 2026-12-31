using System;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public enum CampaignSkillEffectType
    {
        None,
        FlashDuration,
        FlashArea,
        FlashCapacity,
        FlashRecharge,
        MovementSpeed,
        ImpactResistance, // serialized value 6, keeps existing Solar Vigor purchases
        WeaponUnlock,
        LastShot,
        ExplosiveReload,
        FlashRepulsion,
        BladeTurret,
        GuardianBlades,
        CrystalMagnet,
        DoubleTap,
        ScatterShot,
        EliteFlashRecovery,
        ExtraDash,
        MonkeyDecoy,
        GunCritical,
        LightGrowth,
        SoulDropChance,
        TowerHealth,
        FlashConePush,
        GunDamage,
        FurnaceRepair,
        SuperCritical,
        ChainFlash, RailShot, SoulBurst, SolarWake, Sanctuary,
        // 32–34 were temporary effects. Keep serialized skill IDs stable.
        CatCourier = 35, DeliverySpeed = 36
    }

    [Serializable]
    public sealed class CampaignSkillPrerequisite
    {
        public CampaignSkill skill;
        [Min(1)] public int minimumRank = 1;
    }

    [CreateAssetMenu(menuName = "TINS/Campaign/Skill", fileName = "New Campaign Skill")]
    public sealed class CampaignSkill : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string displayName;
        [SerializeField, HideInInspector] private string englishName;
        [SerializeField, HideInInspector] private string englishDescription;
        public string DisplayName => CampaignText.Find("skill." + id + ".name") ?? displayName;
        [TextArea] public string description;
        public Sprite icon;

        // The tree has its own compact artwork. The armory still uses icon.
        private static Dictionary<string, Sprite> treeIcons;
        public Sprite TreeIcon
        {
            get
            {
                if (treeIcons == null)
                {
                    treeIcons = new Dictionary<string, Sprite>(StringComparer.Ordinal);
                    foreach (var sprite in Resources.LoadAll<Sprite>("SkillTreeIcons"))
                        treeIcons[sprite.name] = sprite;
                }
                return !string.IsNullOrEmpty(id) && treeIcons.TryGetValue(id, out var art) && art ? art : icon;
            }
        }

        [Min(1)] public int maximumRank = 1;

        [Header("Progression and cost")]
        [Min(0)] public int soulCost = 10;
        [Min(0)] public int unlockCost;
        [Min(1f)] public float soulCostGrowth = 1.75f;
        [Tooltip("Optional exact soul prices by purchased rank, after any unlock rank. Empty entries use the growth multiplier.")]
        public int[] soulCostsByRank = Array.Empty<int>();
        public bool requiresFlash;
        public string requiredResourceId;
        [Min(0)] public int requiredResourceAmount;
        [Min(1), Tooltip("First purchased level that requires this material.")] public int resourceStartsAtRank = 1;
        [Min(1f)] public float resourceCostGrowth = 1.4f;
        [Tooltip("Optional exact material amounts by paid rank. Empty entries use the growth multiplier.")]
        public int[] resourceCostsByRank = Array.Empty<int>();
        [Tooltip("Optional replacement material starting at the specified purchased level.")]
        public string laterResourceId;
        [Min(1)] public int laterResourceStartsAtRank = 5;
        [Min(0)] public int laterResourceAmount;

        [Serializable]
        public struct RankMaterial
        {
            public string resourceId;
            [Min(0)] public int amount;
        }

        [Tooltip("One entry per level, including unlock. Leave the ID blank for souls only. Overrides growth for listed levels.")]
        public RankMaterial[] materialByRank = Array.Empty<RankMaterial>();

        private bool TryRankMaterial(int rank, out RankMaterial entry)
        {
            entry = default;
            if (rank < 0 || materialByRank == null || rank >= materialByRank.Length) return false;
            entry = materialByRank[rank];
            if (CampaignEdition.Demo && !string.IsNullOrEmpty(entry.resourceId) &&
                entry.resourceId != "ether" && entry.resourceId != "cristal-frio")
                entry.resourceId = "cristal-frio";
            return true;
        }

        public string ResourceIdForRank(int currentRank) =>
            TryRankMaterial(currentRank, out var material) ? material.resourceId :
            !string.IsNullOrWhiteSpace(laterResourceId) && currentRank + 1 >= laterResourceStartsAtRank
                ? laterResourceId : requiredResourceId;
        public GunData unlockedWeapon;
        [HideInInspector, SerializeField] private string unlockedWeaponResourcePath;

        public GunData GetUnlockedWeapon() => unlockedWeapon != null || string.IsNullOrWhiteSpace(unlockedWeaponResourcePath)
            ? unlockedWeapon
            : Resources.Load<GunData>(unlockedWeaponResourcePath);

        [Header("Effect per level")]
        public CampaignSkillEffectType effectType;
        [Tooltip("Amount applied per level. Edit Flash skill values in the shared FlashData asset.")]
        public float effectPerRank;
        [Tooltip("Optional second value per level. Edit Flash range bonuses in FlashData.")]
        public float secondaryEffectPerRank;
        [Tooltip("Optional prefab deployed by this upgrade during a campaign mission.")]
        public GameObject effectPrefab;
        [Tooltip("Orbital weapon configuration used by Guardian Blades.")]
        public OrbitalUpgrade_ActiveEffect orbitalEffect;
        [Min(1)] public int effectStartsAtRank = 1;

        [Header("Progressive tree")]
        public bool visibleAtStart;
        public bool requireAllRevealPrerequisites = true;
        public bool requireAllPrerequisites = true;
        [Tooltip("Buying one of these skills reveals this node to the player.")]
        public CampaignSkillPrerequisite[] revealPrerequisites = Array.Empty<CampaignSkillPrerequisite>();
        [Tooltip("These skills must reach their minimum ranks before this node can be purchased.")]
        public CampaignSkillPrerequisite[] prerequisites = Array.Empty<CampaignSkillPrerequisite>();
        [Tooltip("Buying any of these skills blocks this specialization until the tree is reset.")]
        public CampaignSkill[] exclusiveWith = Array.Empty<CampaignSkill>();
        public Vector2 editorPosition;

        public Vector2 EffectPerRank
        {
            get
            {
                var original = new Vector2(effectPerRank, secondaryEffectPerRank);
                return FlashData.Shared?.EffectPerRank(effectType, original) ?? original;
            }
        }

        public string Description
        {
            get
            {
                string key = "skill." + id + ".description";
                Vector2 bonus = EffectPerRank;
                return effectType switch
                {
                    CampaignSkillEffectType.FlashDuration or CampaignSkillEffectType.FlashRecharge or
                        CampaignSkillEffectType.GunDamage or CampaignSkillEffectType.DeliverySpeed or CampaignSkillEffectType.ImpactResistance => CampaignText.Format(key, bonus.x * 100f),
                    CampaignSkillEffectType.FlashArea => CampaignText.Format(key, bonus.x, bonus.y * 100f),
                    CampaignSkillEffectType.FlashCapacity or CampaignSkillEffectType.EliteFlashRecovery or
                        CampaignSkillEffectType.BladeTurret or CampaignSkillEffectType.TowerHealth =>
                        CampaignText.Format(key, bonus.x),
                    _ => CampaignText.Find(key) ?? description
                };
            }
        }

        public Vector2 EffectAtRank(int rank)
        {
            int activeRanks = Mathf.Max(0, Mathf.Min(rank, maximumRank) - Mathf.Max(1, effectStartsAtRank) + 1);
            Vector2 step = EffectPerRank;
            Vector2 total = step * activeRanks;
            if (effectType == CampaignSkillEffectType.FlashRepulsion)
                total.y = FurnaceRepulsion.Radius(activeRanks);
            return total;
        }

        public int CostForRank(int currentRank)
        {
            if (unlockCost > 0 && currentRank == 0) return unlockCost;
            int upgradeRank = currentRank - (unlockCost > 0 ? 1 : 0);
            upgradeRank = Mathf.Max(0, upgradeRank);
            if (soulCostsByRank != null && upgradeRank < soulCostsByRank.Length)
                return Mathf.Max(0, soulCostsByRank[upgradeRank]);
            return Mathf.CeilToInt(Mathf.Max(0, soulCost) * Mathf.Pow(Mathf.Max(1f, soulCostGrowth), upgradeRank));
        }

        public int ResourceCostForRank(int currentRank)
        {
            if (TryRankMaterial(currentRank, out var material))
                return string.IsNullOrEmpty(material.resourceId) ? 0 : Mathf.Max(0, material.amount);
            if (!string.IsNullOrWhiteSpace(laterResourceId) && currentRank + 1 >= laterResourceStartsAtRank)
                return Mathf.CeilToInt(Mathf.Max(0, laterResourceAmount) * Mathf.Pow(Mathf.Max(1f, resourceCostGrowth), currentRank + 1 - laterResourceStartsAtRank));
            int paidMaterialRank = currentRank + 1 - Mathf.Max(1, resourceStartsAtRank);
            if (paidMaterialRank < 0) return 0;
            if (resourceCostsByRank != null && paidMaterialRank < resourceCostsByRank.Length)
                return Mathf.Max(0, resourceCostsByRank[paidMaterialRank]);
            return Mathf.CeilToInt(Mathf.Max(0, requiredResourceAmount) * Mathf.Pow(Mathf.Max(1f, resourceCostGrowth), paidMaterialRank));
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            maximumRank = Mathf.Max(1, maximumRank);
            soulCost = Mathf.Max(0, soulCost);
            unlockCost = Mathf.Max(0, unlockCost);
            soulCostGrowth = Mathf.Max(1f, soulCostGrowth);
            resourceCostGrowth = Mathf.Max(1f, resourceCostGrowth);
            resourceStartsAtRank = Mathf.Max(1, resourceStartsAtRank);
            if (string.IsNullOrWhiteSpace(id)) Debug.LogError($"Campaign skill asset '{name}' requires a permanent ID.", this);
        }
#endif
    }
}
