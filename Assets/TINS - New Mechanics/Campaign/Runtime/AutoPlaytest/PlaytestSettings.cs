using System;
using UnityEngine;

namespace TINS.Campaign
{
    [Serializable]
    public class Experiment
    {
        public PlayerSkill skill = PlayerSkill.Medium;
        public BuildPolicy strategy = BuildPolicy.Heuristic;
        public PlayModeKind mode = PlayModeKind.Visual;
        public MetricGoal goal = MetricGoal.Balanced;
        public StartingPoint start = StartingPoint.Sector;
        public LabDifficulty difficulty;
        public string mission = "velaria:1", version = "local", fixedBuild = "", pair = "";
        public int runs = 3, seed, souls = 500, materials = 8, sequenceLength = 3, purchaseLimit = 24;
        public float maxDuration = 420, speed = 1;
        public bool autoSpeed, detail = true, debug, evolve;
        public string output = "";
    }

    [Serializable]
    public class SearchSettings
    {
        [Min(4)] public int population = 8;
        [Min(2)] public int repeats = 3, generations = 3, validation = 6;
        [Range(.01f,1)] public float mutation = .18f, exploration = .25f;
        [Min(0)] public float offense = 2, defense = 1, mobility = 1, economy = 1, utility = 1;
        [Min(1)] public float materialValue = 10;
        [Header("Pesos de Balanced e escalas de referência")]
        public float victory = 4, progress = 2, survival = .5f, damage = 1, income = .5f,
            score = .5f, tree = .5f, speed = 1, tank = .5f, efficiency = .5f;
        [Min(.01f)] public float dpsScale = 25, scoreScale = 500, incomeScale = 100, ranksPerMinute = 3, pressureSeconds = 35;
    }

    [Serializable]
    public class LabLimits
    {
        [Min(1)] public float peakWindow = 5, sampleInterval = 2;
        [Min(5)] public float stuckSeconds = 14, noProgress = 100, sceneTimeout = 60, extractionTimeout = 45;
        [Min(1)] public int minSample = 30;
        [Range(0,1)] public float winGap = .15f, requiredRate = .85f, competitiveGap = .1f, mortalitySpike = .15f;
        [Min(.01f)] public float synergy = .15f, minIncome = 5, highDamage = 100, lowRiskSeconds = 3;
        [Min(1)] public float flashPerMinute = 60, bossSeconds = 4, highIncome = 1500;
        [Range(0,1)] public float stationaryWin = .80f;
        [Range(1,12)] public int fastRenderInterval = 6;
        [Range(1,100)] public float autoCeiling = 40;
    }

    [CreateAssetMenu(menuName = "TINS/Playtest/Experimentos")]
    public sealed class PlaytestSettings : ScriptableObject
    {
        public PilotTuning[] pilots;
        public SearchSettings search = new();
        public LabLimits limits = new();
        public Experiment[] presets = {
            new(),
            new() { skill=PlayerSkill.Beginner, strategy=BuildPolicy.Random, runs=10, seed=41, mode=PlayModeKind.Fast, autoSpeed=true },
            new() { skill=PlayerSkill.Expert, strategy=BuildPolicy.Optimized, start=StartingPoint.Budget, mission="nivora:1",
                evolve=true, autoSpeed=true, mode=PlayModeKind.Fast, seed=41 },
            new() { start=StartingPoint.Sequence, runs=9, seed=123, mode=PlayModeKind.Fast, autoSpeed=true }
        };
    }
}
