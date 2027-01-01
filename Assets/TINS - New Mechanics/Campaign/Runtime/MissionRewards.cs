using UnityEngine;

namespace TINS.Campaign
{
    internal static class MissionRewards
    {
        // Called once per flight, before the save retry loop. Planet victory loot is
        // credited by CompleteRoute; only cache contents and bonuses are deposited here.
        internal static (int souls, int materials, int bonusSouls, int bonusMaterials, CampaignSkill suggestion)
            Settle(CampaignProfile profile, CampaignPlanet planet, CampaignSkill[] skills,
                bool success, bool tutorial, bool duo, int soulsCollected, int soulsBeforeDefense,
                int collectedMaterials, int extra)
        {
            int returnedSouls = tutorial ? soulsCollected : planet.ExpeditionSouls(soulsCollected, success);
            // On repeat defenses the final assault pays on top of the normal minimum.
            // Split at the start of the fight so picked-up souls are never counted twice.
            if (success && soulsBeforeDefense >= 0)
                returnedSouls = planet.ExpeditionSouls(soulsBeforeDefense, true) + Mathf.Max(0, soulsCollected - soulsBeforeDefense);
            profile.firstExpeditionSettled = true;
            int bonusSouls = Mathf.RoundToInt(returnedSouls * extra / 100f);
            returnedSouls += bonusSouls;
            int returnedMaterials = collectedMaterials;
            int bonusMaterials = Mathf.RoundToInt((returnedMaterials + planet.rewardPerMission) * extra / 100f);
            returnedMaterials += bonusMaterials;
            profile.AddResource(planet.rewardResourceId, returnedMaterials);
            CampaignSkill availableUpgrade = !success && planet.id == "nivora"
                ? profile.SettleFirstNivoraDefeat(skills, ref returnedSouls)
                : null;
            profile.souls = Mathf.Max(0, profile.souls + returnedSouls);
            if (!duo && !success && availableUpgrade == null)
                availableUpgrade = profile.AffordableUpgrade(skills);
            return (returnedSouls, returnedMaterials, bonusSouls, bonusMaterials, availableUpgrade);
        }

        internal static void Record(CampaignProfile profile, CampaignPlanet planet, FlightMode mode,
            bool success, float elapsed, int delivered)
        {
            string key = mode == FlightMode.Campaign ? planet.id : planet.id + "-" + mode;
            profile.logbook.Finish(key, Mathf.Min(planet.missionsToPurify - 1, profile.MissionsOn(planet.id)),
                success, elapsed, delivered);
            if (mode == FlightMode.Survival)
                profile.logbook.bestEndless = Mathf.Max(profile.logbook.bestEndless, Mathf.FloorToInt(elapsed));
            string weapon = profile.SelectedWeaponSkillId ?? "";
            if (success && mode == FlightMode.Weapon && !profile.logbook.weaponVictories.Contains(weapon))
                profile.logbook.weaponVictories.Add(weapon);
        }
    }
}
