using System;
using UnityEngine;

namespace TINS.Campaign
{
    // Shared definitions only. A flight never writes back to this asset.
    [CreateAssetMenu(menuName = "TINS/Campaign/Balance")]
    public sealed class CampaignBalance : ScriptableObject
    {
        [Serializable] public sealed class Economy
        {
            [Min(0)] public int introVictoryBonus = 7;
            [Range(0, 100)] public int refundFeePercent = 5;
            [Min(1)] public int defeatMinimumGoal = 52;
            [Range(0f, 1f)] public float defeatRecovery = .8f;
            [Min(1)] public int soulsPerDrop = 1;
        }

        [Serializable] public sealed class Tutorial
        {
            [Min(1)] public int stages = 3;
            [Min(1)] public int soulsPerStage = 6;
            [Min(1f)] public float secondsBetweenInvaders = 22.5f;
            [Min(0f), Tooltip("Pausa máxima depois da entrega de uma leva.")] public float deliveryPause = .4f;
            [Min(.1f)] public float lightGrowthPerSoul = .85f;
            [Range(.1f, 1f)] public float enemySpeedMultiplier = .45f;
            [Min(.01f)] public float enemyHealthMultiplier = .5f;
            public int Goal => stages * soulsPerStage;
        }

        [Serializable] public sealed class Furnace
        {
            [Min(1)] public int baseLife = 5;
            [Min(1), Tooltip("No primeiro nível de Reparo. Cada nível adicional desconta uma alma.")]
            public int soulsPerHeal = 10;
        }

        [Serializable] public sealed class Difficulty
        {
            [Min(0)] public int landingEnemyLimit = 1;
            [Min(0f)] public float landingDelay = 3.5f;
            [Min(1f)] public float landingIntervalMultiplier = 2.3f;
            [Min(.01f)] public float landingRecoverySeconds = 24f;
            [Min(0f)] public float landingReinforcementDelay = 18f;
            [Min(0f)] public float bonusPerCycle = .25f;
            [Min(0f)] public float maxCycleBonus = 2f;
            [Min(0f)] public float eclipseBonus = .45f;
            [Min(.01f)] public float eclipseSpeed = 1.16f;
            [Min(1)] public int eliteGroupMultiplier = 2;
            public float IntervalFactor(float seconds) =>
                Mathf.Lerp(landingIntervalMultiplier, 1f, seconds / Mathf.Max(.01f, landingRecoverySeconds));
        }

        public Economy economy = new();
        public Tutorial tutorial = new();
        public Furnace furnace = new();
        public Difficulty difficulty = new();
        [Header("Multiplicadores de dano das especializações")]
        [Min(0f)] public float scatterDamage = .6f;
        [Min(0f)] public float railDamage = .85f;

        private static CampaignBalance shared;
        public static CampaignBalance Current
        {
            get
            {
                if (shared) return shared;
                shared = Resources.Load<CampaignBalance>(nameof(CampaignBalance));
                if (!shared)
                {
                    Debug.LogError("CampaignBalance ausente em Resources. Usando os valores de fábrica.");
                    shared = CreateInstance<CampaignBalance>();
                    shared.hideFlags = HideFlags.HideAndDontSave;
                }
                return shared;
            }
        }
    }
}
