using System;
using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    public sealed class CampaignPlanet
    {
        public bool AvailableInEdition => !CampaignEdition.Demo || includeInDemo;
        public bool includeInDemo;
        [Tooltip("Sem rota, usa uma sequência linear de defesas, uma por etapa de purificação.")]
        public CampaignRoute route;
        [Range(2, 5)] public int networkFurnaces = 4;
        public int SectorCount => route ? route.points.Length : missionsToPurify;
        public string id;
        public string displayName;
        [TextArea] public string description;
        [Min(1)] public int missionsToPurify = 5;
        [Tooltip("IDs of the planets that must be purified to unlock this route.")]
        public string[] prerequisitePlanetIds = Array.Empty<string>();
        [Header("Light and Penumbra (world units from the tower)")]
        [Min(0.01f), Tooltip("Illuminated radius at the start of this planet's missions.")]
        public float initialLightRadius = 3.5f;
        [Min(1f), InspectorName("Final Light Radius"), Tooltip("Illuminated radius required to win the mission.")]
        public float missionTargetRadius = 12f;
        [Min(0.1f), Tooltip("Outer penumbra radius at mission start. The Breu and movement boundary begin here.")]
        public float initialPenumbraRadius = 6f;
        [Min(0.1f), Tooltip("Outer penumbra radius when the light reaches Final Light Radius. Interpolates during purification.")]
        public float finalPenumbraRadius = 14.5f;
        [Header("Mission terrain")]
        [Tooltip("Optional 16×16 floor atlas. Used only when the mission scene has no authored floor.")]
        public Texture2D floorTiles;
        [Range(0f, 1f), Tooltip("Fraction of the illuminated radius that displays the purified terrain.")]
        public float purifiedGrassRadiusRatio = .6f;
        [Min(0.01f), Tooltip("World units of light radius gained for each soul delivered.")]
        public float lightGrowthPerSoul = .15f;
        [Range(0f, 1f), Tooltip("Chance for a defeated enemy to drop a soul before skill bonuses.")]
        public float soulDropChance = .8f;
        [Min(0f)] public float enemySpeedMultiplier = 1f;
        public CampaignMissionEnemies enemySettings;
        public string rewardResourceId = "ether";
        public string rewardResourceName = "Éter";
        [Min(0)] public int rewardPerMission = 1;
        [Min(0), Tooltip("Minimum total souls on a normal victory, including souls collected.")]
        public int victorySouls;
        [Min(0), Tooltip("Base for defeat compensation. Zero uses the victory minimum.")]
        public int defeatSoulReference;

        public float SoulChance(float bonus) => Mathf.Clamp01(soulDropChance + bonus);

        // Deliveries count toward both purification and income. The early part of the
        // curve pays faster so a short attempt on a new route is worth playing.
        public int ExpeditionSouls(int collected, bool victory)
        {
            collected = Mathf.Max(0, collected);
            if (victory) return Mathf.Max(collected, victorySouls);
            float goal = Mathf.Max(1f, (missionTargetRadius - initialLightRadius) / Mathf.Max(.01f, lightGrowthPerSoul));
            // Velária's shorter missions should not pay more for the same collection.
            var economy = CampaignBalance.Current.economy;
            float progress = Mathf.Clamp01(collected / Mathf.Max(economy.defeatMinimumGoal, goal));
            int baseline = defeatSoulReference > 0 ? defeatSoulReference : victorySouls;
            int recovery = Mathf.RoundToInt(baseline * economy.defeatRecovery * Mathf.Sqrt(progress));
            return Mathf.Max(collected, recovery);
        }
        [Range(0f, 1f)] public float mapX = .5f;
        [Range(0f, 1f)] public float mapY = .5f;
        [Header("Resource caches")]
        [Tooltip("Sprite for a cache containing this planet's reward material.")]
        public Sprite resourceCacheSprite;
        [Min(0), Tooltip("Number of caches scattered per mission. Set to zero to disable.")]
        public int resourceCacheCount = 3;
        [Min(1), Tooltip("Amount of this planet's material collected per cache.")]
        public int resourcePerCache = 1;

        public void ValidateRadii()
        {
            initialLightRadius = Mathf.Max(0.01f, initialLightRadius);
            missionTargetRadius = Mathf.Max(1f, initialLightRadius + 0.1f, missionTargetRadius);
            initialPenumbraRadius = Mathf.Max(initialLightRadius + 0.1f, initialPenumbraRadius);
            finalPenumbraRadius = Mathf.Max(missionTargetRadius + 0.1f, initialPenumbraRadius, finalPenumbraRadius);
        }

        internal CampaignPlanet CopyForMission()
        {
            var mission = (CampaignPlanet)MemberwiseClone();
            mission.ValidateRadii();
            return mission;
        }

        public float PenumbraWidthAt(float lightRadius)
        {
            float progress = Mathf.InverseLerp(initialLightRadius, missionTargetRadius, lightRadius);
            return Mathf.Lerp(Mathf.Max(0.1f, initialPenumbraRadius - initialLightRadius),
                Mathf.Max(0.1f, finalPenumbraRadius - missionTargetRadius), progress);
        }
    }

    [CreateAssetMenu(menuName = "TINS/Campaign/Campaign Catalog")]
    public sealed class CampaignCatalog : ScriptableObject
    {
        [SerializeField, InspectorName("Câmera dos bosses")]
        internal CampaignBossCameraSettings bossCamera = new();
        [SerializeField, InspectorName("Câmera do Rastejante")]
        internal CampaignBossCameraSettings crawlerCamera = new()
        {
            zoom = 2.14f, panSeconds = .97f, easeInSeconds = .26f, holdSeconds = .24f, returnSeconds = 1.12f
        };
        [SerializeField] internal UnityEngine.InputSystem.InputActionAsset inputActions;
        [SerializeField] internal TMP_SpriteAsset inputIcons;

        public CampaignPlanet[] planets =
        {
            new CampaignPlanet { id="velaria", displayName="Dumont 14b", missionsToPurify=4, initialLightRadius=4f, initialPenumbraRadius=12.17f, missionTargetRadius=15.4f, finalPenumbraRadius=20.4f, enemySpeedMultiplier=1.65f, victorySouls=220, defeatSoulReference=110, rewardResourceId="ether", rewardResourceName="Éter", rewardPerMission=5, mapX=0.125f, mapY=0.515f },
            new CampaignPlanet { id="nivora", displayName="Kepler 33b", prerequisitePlanetIds=new[] { "velaria" }, missionTargetRadius=20f, finalPenumbraRadius=23.5f, lightGrowthPerSoul=.17f, soulDropChance=.82f, enemySpeedMultiplier=1.68f, victorySouls=400, defeatSoulReference=170, rewardResourceId="cristal-frio", rewardResourceName="Cristal Frio", rewardPerMission=4, mapX=0.295f, mapY=0.49f },
            new CampaignPlanet { id="asterim", displayName="Lutz 45", prerequisitePlanetIds=new[] { "nivora" }, missionTargetRadius=22f, finalPenumbraRadius=26f, lightGrowthPerSoul=.18f, soulDropChance=.85f, enemySpeedMultiplier=1.7f, victorySouls=255, rewardResourceId="poeira-solar", rewardResourceName="Poeira Estelar", rewardPerMission=2, mapX=0.445f, mapY=0.30f },
            new CampaignPlanet { id="dorsalia", displayName="Planck 21", prerequisitePlanetIds=new[] { "marevia" }, missionTargetRadius=24f, finalPenumbraRadius=28.5f, lightGrowthPerSoul=.19f, soulDropChance=.88f, enemySpeedMultiplier=1.72f, victorySouls=275, rewardResourceId="fragmento-umbral", rewardResourceName="Fragmento Umbral", rewardPerMission=3, mapX=0.865f, mapY=0.545f },
            new CampaignPlanet { id="varkora", displayName="Lattes 47", prerequisitePlanetIds=new[] { "asterim", "dorsalia" }, missionTargetRadius=26f, finalPenumbraRadius=31f, lightGrowthPerSoul=.2f, soulDropChance=.9f, enemySpeedMultiplier=1.74f, victorySouls=320, rewardResourceId="nucleo-rubro", rewardResourceName="Núcleo Rubro", rewardPerMission=1, mapX=0.675f, mapY=0.235f },
            new CampaignPlanet { id="marevia", displayName="Kartsch 94a", prerequisitePlanetIds=new[] { "nivora" }, missionTargetRadius=21f, finalPenumbraRadius=25f, lightGrowthPerSoul=.17f, soulDropChance=.83f, enemySpeedMultiplier=1.68f, victorySouls=210, rewardResourceId="sal-estelar", rewardResourceName="Granalita", rewardPerMission=6, mapX=0.612f, mapY=0.77f }
        };

        public const string FlashAreaSkillId = "flash-area";
        private static TMP_SpriteAsset resourceIcons;

        internal static string ResourceIcon(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return string.Empty;
            // The HUD glyph and the world pickup have independent artwork and pixel density.
            if (string.Equals(id, "almas", StringComparison.OrdinalIgnoreCase))
                return "<sprite=\"Campaign Soul UI\" name=\"almas\"> ";
            if (resourceIcons == null) resourceIcons = Resources.Load<TMP_SpriteAsset>("Sprite Assets/Campaign Resource Icons");
            string name = id.ToLowerInvariant();
            return resourceIcons != null && resourceIcons.GetSpriteIndexFromName(name) >= 0
                ? $"<sprite=\"Campaign Resource Icons\" name=\"{name}\"> "
                : string.Empty;
        }

        internal static string Amount(string id, int value, string color = null)
        {
            string number = value.ToString("N0");
            string amount = ResourceIcon(id) + (color == null ? number : $"<color={color}>{number}</color>");
            return string.IsNullOrWhiteSpace(id) ? amount : $"<link=\"{id}\">{amount}</link>";
        }

        internal static string SoulBalance(int souls, string color = null) =>
            CampaignOptions.InfiniteResources ? ResourceIcon("almas") + "MAX" : Amount("almas", souls, color);

        internal static string Price(string id, int cost, int balance) =>
            Amount(id, cost, CampaignOptions.InfiniteResources || balance >= cost ? "#88E6AD" : "#FF858D");

        internal static string MaterialBalances(CampaignProfile profile, string required = null, string flash = null)
        {
            if (CampaignOptions.InfiniteResources) return CampaignText.Get("catalog.unlimited.materials");
            var values = new System.Collections.Generic.List<string>();
            foreach (var item in profile.resources)
            {
                if (item == null || item.amount <= 0) continue;
                values.Add(Amount(item.resourceId, item.amount, item.resourceId == flash ? "#FF535F" : null));
            }
            if (!string.IsNullOrEmpty(required) && profile.Resource(required) == 0)
                values.Add(Amount(required, 0, required == flash ? "#FF535F" : null));
            return string.Join("    ", values);
        }

        [Tooltip("Sprite shared by all caches after they are collected.")]
        public Sprite depletedCacheSprite;
        public Material cacheOutlineMaterial;
        [Header("Interface audio")]
        public AudioClip buttonHover;
        public AudioClip buttonClick;
        public AudioClip buttonBack;
        public AudioClip buttonError;
        public AudioClip popupSound;
        public AudioClip equipSound;
        public AudioClip skillPurchase;
        public UnityEngine.Audio.AudioMixerGroup buttonMixer;
        [Header("Mission audio")]
        public AudioClip missionStartSound;
        public AudioClip flightSound;
        public AudioClip towerHealSound;
        public AudioClip towerExplosionSound;
        public AudioClip defeatSound;
        public AudioClip extractionSound;
        public UnityEngine.Audio.AudioMixerGroup missionMixer;
        public CampaignSkill[] skills = System.Array.Empty<CampaignSkill>();

        public CampaignSkill FlashSkill => Array.Find(skills ?? System.Array.Empty<CampaignSkill>(),
            skill => skill != null && skill.id == CampaignProfile.FlashSkillId);

        private void OnValidate()
        {
            if (planets != null)
                foreach (CampaignPlanet planet in planets) planet?.ValidateRadii();
            ValidateSkillDefinitions();
        }

        [ContextMenu("Validate Campaign Skill Tree")]
        private void ValidateSkillDefinitions()
        {
            if (skills == null) return;
            System.Collections.Generic.Dictionary<string, CampaignSkill> byId = new System.Collections.Generic.Dictionary<string, CampaignSkill>(StringComparer.OrdinalIgnoreCase);
            foreach (CampaignSkill skill in skills)
            {
                if (skill == null) continue;
                if (string.IsNullOrWhiteSpace(skill.id))
                {
                    Debug.LogError("A campaign skill has no permanent ID.", this);
                    continue;
                }
                if (byId.ContainsKey(skill.id)) Debug.LogError("Duplicate campaign skill ID: " + skill.id, skill);
                else byId.Add(skill.id, skill);
            }

            foreach (CampaignSkill skill in skills)
            {
                if (skill == null) continue;
                ValidateRequirements(skill, skill.prerequisites, byId, "purchase");
                ValidateRequirements(skill, skill.revealPrerequisites, byId, "reveal");
            }
            var visiting = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var visited = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CampaignSkill skill in skills)
                if (skill != null && HasPrerequisiteCycle(skill, byId, visiting, visited))
                {
                    Debug.LogError("Campaign skill prerequisites contain a cycle near: " + skill.id, skill);
                    break;
                }
        }

        private void ValidateRequirements(CampaignSkill owner, CampaignSkillPrerequisite[] requirements,
            System.Collections.Generic.Dictionary<string, CampaignSkill> byId, string kind)
        {
            if (requirements == null) return;
            foreach (CampaignSkillPrerequisite requirement in requirements)
            {
                if (requirement == null || requirement.skill == null)
                {
                    Debug.LogError($"Campaign skill '{owner.id}' has a missing {kind} prerequisite.", owner);
                    continue;
                }
                if (requirement.minimumRank < 1)
                    Debug.LogError($"Campaign skill '{owner.id}' has a {kind} prerequisite rank below 1.", owner);
                if (requirement.minimumRank > requirement.skill.maximumRank)
                    Debug.LogError($"Campaign skill '{owner.id}' requires rank {requirement.minimumRank} from '{requirement.skill.id}', whose maximum is {requirement.skill.maximumRank}.", owner);
                if (!byId.ContainsKey(requirement.skill.id))
                    Debug.LogError($"Campaign skill '{owner.id}' references '{requirement.skill.id}', which is not in this catalog.", owner);
                if (requirement.skill == owner)
                    Debug.LogError($"Campaign skill '{owner.id}' cannot depend on itself.", owner);
            }
        }

        private static bool HasPrerequisiteCycle(CampaignSkill skill,
            System.Collections.Generic.Dictionary<string, CampaignSkill> byId,
            System.Collections.Generic.HashSet<string> visiting,
            System.Collections.Generic.HashSet<string> visited)
        {
            if (visiting.Contains(skill.id)) return true;
            if (!visited.Add(skill.id)) return false;
            visiting.Add(skill.id);
            if (HasCycleIn(skill.prerequisites, byId, visiting, visited) ||
                HasCycleIn(skill.revealPrerequisites, byId, visiting, visited)) return true;
            visiting.Remove(skill.id);
            return false;
        }

        private static bool HasCycleIn(CampaignSkillPrerequisite[] requirements,
            System.Collections.Generic.Dictionary<string, CampaignSkill> byId,
            System.Collections.Generic.HashSet<string> visiting,
            System.Collections.Generic.HashSet<string> visited)
        {
            if (requirements == null) return false;
            foreach (CampaignSkillPrerequisite requirement in requirements)
                if (requirement != null && requirement.skill != null && byId.TryGetValue(requirement.skill.id, out CampaignSkill dependency) &&
                    HasPrerequisiteCycle(dependency, byId, visiting, visited)) return true;
            return false;
        }

        public CampaignPlanet GetPlanet(string id)
        {
            if (planets == null) return null;
            foreach (CampaignPlanet planet in planets)
                if (planet != null && string.Equals(planet.id, id, StringComparison.OrdinalIgnoreCase)) return planet;
            return null;
        }

        public int IndexOf(string id)
        {
            if (planets == null) return -1;
            for (int i = 0; i < planets.Length; i++)
                if (planets[i] != null && string.Equals(planets[i].id, id, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
