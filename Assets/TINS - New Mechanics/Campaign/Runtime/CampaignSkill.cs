using System;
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
        PlayerHealth,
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
        GunDamage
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
        [SerializeField] private string englishName;
        [SerializeField, TextArea] private string englishDescription;
        public string DisplayName => CampaignText.English && !string.IsNullOrEmpty(englishName) ? englishName : displayName;
        [TextArea] public string description;
        public Sprite icon;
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

        public string ResourceIdForRank(int currentRank) =>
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
                if (CampaignText.English && !string.IsNullOrEmpty(englishDescription)) return englishDescription;
                Vector2 bonus = EffectPerRank;
                return effectType switch
                {
                    CampaignSkillEffectType.FlashDuration =>
                        (CampaignText.English ? $"Flash stuns enemies in a cone. Stunned enemies take double damage. +{bonus.x * 100f:0.#}% duration per level." : $"O Flash atordoa em cone. Inimigos atordoados recebem dano em dobro. +{bonus.x * 100f:0.#}% de duração por nível."),
                    CampaignSkillEffectType.FlashArea =>
                        (CampaignText.English ? $"+{bonus.x:0.#}° cone width and +{bonus.y * 100f:0.#}% base range per level." : $"+{bonus.x:0.#}° de abertura e +{bonus.y * 100f:0.#}% do alcance base por nível."),
                    CampaignSkillEffectType.FlashCapacity =>
                        (CampaignText.English ? $"+{bonus.x:0.#} Flash charge per level." : $"+{bonus.x:0.#} carga(s) do Flash por nível."),
                    CampaignSkillEffectType.FlashRecharge =>
                        (CampaignText.English ? $"−{bonus.x * 100f:0.#}% base recharge time per level." : $"−{bonus.x * 100f:0.#}% do tempo base de recarga por nível."),
                    CampaignSkillEffectType.EliteFlashRecovery =>
                        (CampaignText.English ? $"Defeat an elite or boss to restore {bonus.x:0.#} Flash charge(s), up to capacity." : $"Derrotar um elite ou chefe devolve {bonus.x:0.#} carga(s) de Flash, até o limite."),
                    CampaignSkillEffectType.BladeTurret =>
                        (CampaignText.English ? $"Flash deploys a spinning trap for 11 s. Cooldown {bonus.x:0.#} s." : $"{description} Intervalo de {bonus.x:0.#} s."),
                    CampaignSkillEffectType.TowerHealth =>
                        (CampaignText.English ? $"+{bonus.x:0.#} maximum Cosmic Furnace health per level." : $"+{bonus.x:0.#} de vida máxima da Fornalha Cósmica por nível."),
                    CampaignSkillEffectType.FlashRepulsion =>
                    CampaignText.Pick("Cada alma entregue dispara uma onda da Fornalha Cósmica que afasta os invasores próximos.", "Each soul delivered releases a wave from the Cosmic Furnace that pushes nearby invaders back."),
                CampaignSkillEffectType.LightGrowth =>
                    CampaignText.Pick("Cada alma expande mais a luz. Purifique a área mais rápido com menos entregas.", "Each soul expands the light farther. Purify the area with fewer deliveries."),
                CampaignSkillEffectType.GunDamage =>
                    (CampaignText.English ? $"All projectiles deal +{bonus.x * 100f:0.#}% damage per level." : $"Todos os seus projéteis causam +{bonus.x * 100f:0.#}% de dano por nível."),
                _ => description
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
