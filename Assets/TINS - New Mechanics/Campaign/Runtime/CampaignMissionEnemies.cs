using System;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    public sealed class CampaignEnemyEntry
    {
        [Tooltip("Enemy prefab with EnemyHealth and PoolCreator on the root.")]
        public GameObject prefab;
        [Min(0f), Tooltip("Relative chance among the enemies available at the current light radius.")]
        public float weight = 1f;
        [Min(0f), Tooltip("Set to zero to make this enemy available from the start.")]
        public float minimumLightRadius;
    }

    [Serializable]
    public sealed class CampaignWaveGroup
    {
        public GameObject prefab;
        [Min(1)] public int count = 1;
        [Tooltip("Space this group evenly around the tree.")] public bool surround;
    }

    [Serializable]
    public sealed class CampaignExpeditionPressure
    {
        [Min(0)] public int extraStartingEnemies = 2;
        [Min(0)] public int extraInitialLimit = 3;
        [Min(0)] public int extraMaximum = 4;
        [Min(0f)] public float spawnRateIncrease = .25f;
        [Min(1)] public int firstReinforcementInterval = 6;
        [Min(1)] public int minimumReinforcementInterval = 3;
    }

    [Serializable]
    public sealed class CampaignExpeditionOverride
    {
        [Min(0), Tooltip("Vitórias anteriores necessárias. Zero desativa este ajuste.")] public int priorVictories;
        [Min(0)] public int extraStartingEnemies;
        [Min(0)] public int extraInitialLimit;
        [Min(0)] public int extraMaximum;
        [Range(.01f, 1f)] public float intervalMultiplier = 1f;
        [Min(1)] public int reinforcementInterval = 3;
        [Min(0)] public int extraEnemiesInGroup;
        [Min(1f)] public float soulsToPurifyMultiplier = 1f;
    }

    [CreateAssetMenu(fileName = "Mission Enemies", menuName = "TINS/Campaign/Mission Enemies")]
    public sealed class CampaignMissionEnemies : ScriptableObject
    {
        [Header("Initial enemies")]
        [Min(0), Tooltip("Enemies spawned immediately. This is capped by the initial active enemy limit.")]
        public int initialEnemyCount = 3;
        [Min(1)] public int initialActiveEnemyLimit = 7;
        [Min(0.1f), Tooltip("Seconds between spawns at the beginning of the mission.")]
        public float initialSpawnInterval = 1.65f;
        [Min(0.1f), Tooltip("1 keeps the movement speed defined by each enemy.")]
        public float movementSpeedMultiplier = 1.65f;
        [Range(0.1f, 1f), Tooltip("Fraction of normal movement speed at the initial light radius.")]
        public float openingSpeedFactor = 1f;
        [Min(0f), Tooltip("Light growth required for enemies to regain normal speed. Zero disables the ramp.")]
        public float openingSpeedRecoveryLightGrowth;
        [Min(0.01f), Tooltip("1 keeps the base health defined by each enemy at the start of the mission.")]
        public float healthMultiplier = 2.4f;

        [Header("Difficulty growth")]
        [Min(1), Tooltip("Absolute cap on simultaneous enemies. Never lower than the initial limit.")]
        public int maximumActiveEnemies = 15;
        [Min(0f)] public float extraActiveEnemiesPerLightUnit = 1.3f;
        [Min(0f)] public float secondsRemovedPerLightUnit = 0.085f;
        [Min(0.1f)] public float minimumSpawnInterval = 0.85f;
        [Min(0.1f), Tooltip("Prefer spawn points this many world units beyond the edge of the darkness.")]
        public float spawnBandWidth = 9f;
        [Min(0f), Tooltip("Health bonus per completed purification stage, and per light wave within a mission. 0.1 adds 10% per step on each scale.")]
        public float extraHealthPerWave = 0.10f;

        [Header("Purification waves")]
        [Tooltip("Light radii that unlock an announced group of regular enemies. The elite and final waves use their own groups.")]
        public List<float> waveRadii = new List<float>();
        [Min(0.01f), Tooltip("Light radius range an individual delivery must cross to skip an unannounced elite wave.")]
        public float eliteWaveSkipWidth = 1f;
        [Min(1), Tooltip("Enemies in an announced wave, including its elite when present.")]
        public int waveEnemyCount = 3;
        [Min(0.5f), Tooltip("Seconds of warning before the wave enters.")]
        public float waveWarningSeconds = 3f;
        [Min(0f), Tooltip("Seconds of slower regular spawns after each announced wave.")]
        public float waveRecoverySeconds = 6f;
        [Min(0f)] public float eliteWaveRadius;
        public List<CampaignWaveGroup> eliteWave = new();
        public List<CampaignWaveGroup> finalWave = new();

        [Header("Reinforcements")]
        [Min(0), Tooltip("After this many successful regular spawns, send a group. Zero disables groups.")]
        public int spawnsBetweenReinforcements;
        [Min(0)] public int extraEnemiesInGroup;
        [Min(0f)] public float minimumReinforcementRadius;

        [Header("Pressure between expeditions")]
        [Min(0f), Tooltip("Bônus fracionário de vida por vitória anterior no planeta, além do crescimento entre ondas.")] public float extraHealthPerVictory = .1f;
        [Min(0f), Tooltip("Multiplica a velocidade deste planeta, inclusive no tutorial.")] public float planetSpeedFactor = 1f;
        [Tooltip("Aumentos por vitória anterior.")] public CampaignExpeditionPressure expeditionPressure = new();
        [Tooltip("Substitui a pressão normal a partir do número de vitórias indicado.")] public CampaignExpeditionOverride expeditionOverride = new();

        [Header("Enemy roster")]
        public List<CampaignEnemyEntry> enemies = new List<CampaignEnemyEntry>();

        internal CampaignMissionEnemies ForExpedition(int victories, int goal)
        {
            var settings = Instantiate(this);
            int step = Mathf.Clamp(victories, 0, Mathf.Max(0, goal - 1));
            if (step == 0) return settings;

            settings.healthMultiplier *= 1f + step * Mathf.Max(0f, extraHealthPerVictory);

            float intervalFactor;
            int reinforcementInterval;
            int reinforcementSize;
            if (expeditionOverride.priorVictories > 0 && step >= expeditionOverride.priorVictories)
            {
                settings.initialEnemyCount += expeditionOverride.extraStartingEnemies;
                settings.initialActiveEnemyLimit += expeditionOverride.extraInitialLimit;
                settings.maximumActiveEnemies += expeditionOverride.extraMaximum;
                intervalFactor = expeditionOverride.intervalMultiplier;
                reinforcementInterval = expeditionOverride.reinforcementInterval;
                reinforcementSize = expeditionOverride.extraEnemiesInGroup;
            }
            else
            {
                settings.initialEnemyCount += step * expeditionPressure.extraStartingEnemies;
                settings.initialActiveEnemyLimit += step * expeditionPressure.extraInitialLimit;
                settings.maximumActiveEnemies += step * expeditionPressure.extraMaximum;
                intervalFactor = 1f / (1f + expeditionPressure.spawnRateIncrease * step);
                reinforcementInterval = Mathf.Max(expeditionPressure.minimumReinforcementInterval,
                    expeditionPressure.firstReinforcementInterval - (step - 1));
                reinforcementSize = step;
            }

            settings.initialSpawnInterval *= intervalFactor;
            settings.minimumSpawnInterval *= intervalFactor;
            settings.spawnsBetweenReinforcements = spawnsBetweenReinforcements > 0
                ? Mathf.Min(reinforcementInterval, spawnsBetweenReinforcements) : reinforcementInterval;
            settings.extraEnemiesInGroup = Mathf.Max(extraEnemiesInGroup, reinforcementSize);
            return settings;
        }

        public float SpeedFactorForLightGrowth(float lightGrowth)
        {
            if (openingSpeedRecoveryLightGrowth <= 0f) return 1f;
            return Mathf.Lerp(Mathf.Clamp(openingSpeedFactor, 0.1f, 1f), 1f,
                lightGrowth / openingSpeedRecoveryLightGrowth);
        }

        public int ActiveEnemyLimit(float lightGrowth)
        {
            int initial = Mathf.Max(1, initialActiveEnemyLimit);
            int maximum = Mathf.Max(initial, maximumActiveEnemies);
            return initial + Mathf.FloorToInt(Mathf.Min(maximum - initial,
                Mathf.Max(0f, lightGrowth) * Mathf.Max(0f, extraActiveEnemiesPerLightUnit)));
        }

        public float SpawnInterval(float lightGrowth)
        {
            float initial = Mathf.Max(0.1f, initialSpawnInterval);
            float minimum = Mathf.Clamp(minimumSpawnInterval, 0.1f, initial);
            return Mathf.Max(minimum, initial - Mathf.Max(0f, lightGrowth) * Mathf.Max(0f, secondsRemovedPerLightUnit));
        }
    }
}
