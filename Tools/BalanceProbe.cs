using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using TINS.Campaign;

// Regression checks for the shipped tuning. Run via script eval, outside Play Mode.
if (EditorApplication.isPlayingOrWillChangePlaymode) return "Run in Edit Mode";
int checks = 0;
void Require(bool value, string name) { if (!value) throw new Exception(name); checks++; }
var catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
var cards = Resources.Load<MissionUpgradeCatalog>("MissionUpgrades");
var difficulty = CampaignBalance.Current.difficulty;
Require(CampaignMissionTutorial.SoulGoal == 18 && CampaignProfile.IntroVictoryBonus == 7, "tutorial");
Require(CampaignProfile.RefundFeePercent == 5, "refund");
Require(cards.cardsPerOffer == 3 && cards.offerProgress.SequenceEqual(new[] {.33f, .66f}), "offers");
Require(difficulty.IntervalFactor(0) == 2.3f && difficulty.IntervalFactor(24f) == 1f, "opening");
Require(FlashData.Shared.stunnedDamageMultiplier == 2f, "stun");
var planet = catalog.GetPlanet("velaria");
Require(planet.ExpeditionSouls(13, false) == 44 && planet.ExpeditionSouls(0, true) == 220, "rewards");
var roster = planet.enemySettings;
string before = JsonUtility.ToJson(roster);
for(int i = 0; i < 4; i++)
{
    var wave = roster.BuildEncounter(planet, i, i);
    try
    {
        Require(wave.eliteWave.Sum(g => g.count) == new[]{0,0,18,8}[i], "elites " + i);
        Require(wave.finalWave.Count == (i == 3 ? 1 : 0), "boss " + i);
        if (i == 2) Require(Mathf.Approximately(wave.eliteWaveRadius,
            Mathf.Lerp(planet.initialLightRadius, planet.missionTargetRadius, .57f)), "elite timing");
    }
    finally { UnityEngine.Object.DestroyImmediate(wave); }
}
var coop = roster.BuildEncounter(planet, 0, 0, duo:true);
var eclipse = roster.BuildEncounter(planet, 0, 0, cycles:20, eclipse:true);
var sacrifice = roster.BuildEncounter(planet, 0, 2, sacrifice:true);
try
{
    Require(coop.eliteWave.Sum(g => g.count) == 8 && coop.finalWave.Count > 0, "coop");
    Require(sacrifice.eliteWave.Count == 0, "sacrifice");
    Require(Mathf.Approximately(eclipse.healthMultiplier, roster.healthMultiplier * 3.45f), "cycle cap");
    Require(CampaignMissionEnemies.HealthStep(6f, coop) == 3, "health");
    coop.healthStepRadius = 4f;
    Require(CampaignMissionEnemies.HealthStep(6f, coop) == 2 && roster.waveRadii.SequenceEqual(coop.waveRadii), "decoupled");
    Require(before == JsonUtility.ToJson(roster), "modified source roster");
}
finally
{
    UnityEngine.Object.DestroyImmediate(coop);
    UnityEngine.Object.DestroyImmediate(eclipse);
    UnityEngine.Object.DestroyImmediate(sacrifice);
}
return new { checks, issues = CampaignAuthoringValidation.CollectIssues() };
