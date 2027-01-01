#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using UnityEngine;

namespace TINS.Campaign
{
    // Only the manager owns the lifecycle. Gameplay observes a trial profile even between loads.
    internal static class PlaytestSession
    {
        internal static CampaignProfile Profile { get; private set; }
        internal static bool Active => Profile != null;
        internal static readonly bool CommandLine = Array.IndexOf(Environment.GetCommandLineArgs(), "-autoPlaytest") >= 0;
        internal static bool Isolated => Active || CommandLine;
        internal static bool? Result { get; private set; }
        internal static string Reason { get; private set; }
        internal static bool Extracted;
        internal static void Begin(CampaignProfile profile)
        {
            CampaignDev.DisableCheats();
            Profile = profile.SandboxCopy();
            Result = null;
            Reason = null;
            Extracted = false;
        }
        internal static void Resolve(bool won, string reason)
        {
            if (Result.HasValue) return;
            SimulationRecorder.Live?.Resolved(won);
            Result = won;
            Reason = reason;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Profile = null;
            Result = null;
            Reason = null;
            Extracted = false;
        }
    }

    public sealed partial class CampaignMissionRuntime
    {
        internal void RetirePlaytest()
        {
            if (spawner) { spawner.StopAutomaticSpawning(); spawner.StopAllCoroutines(); }
        }
        internal CampaignMissionBonus PlaytestBonus => bonuses;
        internal GraveyardShift.Gameplay.SkillCheckBar TimingBar => cacheTiming;
        internal Vector2? NearbyLoot(Vector2 here)
        {
            if (rescueCat != null && !rescueCat.Befriended && float.IsFinite(rescueCat.FoundAt) &&
                Vector2.Distance(here,rescueCat.Position)<3f)return rescueCat.Position;
            return resourceCaches?.VisibleCache(here);
        }
        internal float LitBoundary => darkness ? darkness.BreuRadius : EnemySpawnBoundary;
        internal float LightProgress => Mathf.InverseLerp(Planet.initialLightRadius, Planet.missionTargetRadius, EnemyPressureRadius);
        internal float ObjectiveProgress => Heart ? 1 - Heart.Life :
            Field?.Trail != null ? Field.Trail.Delivered / (float)(TorchTrail.Count * TorchTrail.Cost) :
            IsIntroMission ? SoulsDelivered / (float)CampaignBalance.Current.tutorial.Goal :
            Task?.Kind == Contract.Escort ? Field.TravelFraction : LightProgress;
    }
}
#endif
