using UnityEngine;

namespace TINS.Campaign
{
    public enum PlayerSkill { Beginner, Medium, Expert }
    public enum BuildPolicy { Random, Weighted, Heuristic, Optimized, Experimental, Fixed }
    public enum PlayModeKind { Visual, Fast, Headless }
    public enum LabDifficulty { Normal, Cycle, Eclipse }
    public enum StartingPoint { Sector, Snapshot, Budget, Sequence }
    public enum MetricGoal { Survival, WinRate, Damage, Score, Economy, Progression, Speedrun, Tank, Efficiency, ExploitDiscovery, Balanced }

    [CreateAssetMenu(menuName = "TINS/Playtest/Perfil mecânico")]
    public sealed class PilotTuning : ScriptableObject
    {
        public PlayerSkill skill;
        public BuildPolicy defaultStrategy;
        [Header("Percepção e reação (tempo de jogo)")]
        [Min(.02f)] public float scanInterval = .09f;
        public Vector2 reactionSeconds = new(.2f,.4f);
        [Range(1,24)] public float decisionsPerSecond = 7;
        [Range(2,24)] public float sight = 12;
        [Range(1,48)] public int attention = 12;
        [Range(0,1)] public float anticipation = .6f;
        [Range(0,1)] public float peripheralAwareness = .7f;
        [Header("Execução")]
        public Vector2 errorDegrees = new(3,12);
        [Range(45,1800)] public float turnDegrees = 630;
        [Min(.06f)] public float triggerInterval = .19f;
        [Range(0,1)] public float stopToAim = .22f, hesitation = .14f, pressureError = .28f;
        [Min(0)] public float objectiveDelay = 1.6f;
        [Range(0,1)] public float flashDiscipline = .68f;
        [Header("Tática")]
        [Range(.1f,6)] public float spacing = 3.3f;
        [Range(1,20)] public int depositAt = 5;
        [Range(0,1)] public float greed = .46f;
        [Min(1)] public float optionalTimeLimit = 5f;
        [Min(1)] public float retryOptionalAfter = 12f;
        [Min(.02f)] public float commit = .28f;
        [Min(0)] public float hysteresis = .13f;
        [Range(4,24)] public int exits = 12;
        [Min(.35f)] public float lookAhead = 2.6f;
        [Min(.25f)] public float stuckSeconds = 1.2f;
        [Range(0,3)] public float safety = 1, offense = 1, objective = 1;
        public void Defaults(PlayerSkill level)
        {
            skill = level;
            bool novice = level == PlayerSkill.Beginner, expert = level == PlayerSkill.Expert;
            defaultStrategy = novice ? BuildPolicy.Random : expert ? BuildPolicy.Optimized : BuildPolicy.Heuristic;
            scanInterval = novice ? .15f : expert ? .05f : .09f;
            reactionSeconds = novice ? new Vector2(.4f,.8f) : expert ? new Vector2(.10f,.18f) : new Vector2(.2f,.4f);
            decisionsPerSecond = novice ? 3 : expert ? 15 : 7;
            sight = novice ? 8 : expert ? 18 : 12;
            attention = novice ? 4 : expert ? 32 : 12;
            anticipation = novice ? .08f : expert ? .95f : .6f;
            peripheralAwareness = novice ? .32f : expert ? .98f : .7f;
            errorDegrees = novice ? new Vector2(10,30) : expert ? new Vector2(0,3) : new Vector2(3,12);
            turnDegrees = novice ? 320 : expert ? 1150 : 630;
            triggerInterval = novice ? .36f : expert ? .105f : .19f;
            stopToAim = novice ? .48f : expert ? .02f : .27f;
            hesitation = novice ? .33f : expert ? .015f : .14f;
            pressureError = novice ? .64f : expert ? .06f : .28f;
            objectiveDelay = novice ? 3.8f : expert ? .45f : 1.6f;
            flashDiscipline = novice ? .32f : expert ? .96f : .68f;
            spacing = novice ? 2.1f : expert ? 3.8f : 3.3f;
            depositAt = novice ? 4 : expert ? 7 : 5;
            greed = novice ? .66f : expert ? .34f : .46f;
            commit = novice ? .44f : expert ? .14f : .30f;
            hysteresis = novice ? .24f : expert ? .08f : .13f;
            exits = novice ? 6 : expert ? 18 : 12;
            lookAhead = novice ? 1.5f : expert ? 3.8f : 2.6f;
            stuckSeconds = novice ? 2 : expert ? .65f : 1.2f;
        }
    }
}
