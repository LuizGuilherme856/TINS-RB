using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    internal enum DevPoint { Surface, Orbit, Sun, Reunion, Postgame }

    // The flags live for a play session. A jump also substitutes a non-saving profile until exit.
    internal static class CampaignDev
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static bool Available => true;
#else
        internal static bool Available => false;
#endif
        internal static bool ResourcesFree, UnlimitedAmmo, UnlimitedFlash, ProtectFurnace, ProtectHull;
        internal static CampaignProfile TestProfile { get; private set; }
        internal static string Caption => TestProfile == null ? "Dev Menu" : "Dev Menu  ·  Teste";
        private static string pendingOrbit;

        internal static void DisableCheats() =>
            ResourcesFree = UnlimitedAmmo = UnlimitedFlash = ProtectFurnace = ProtectHull = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            DisableCheats();
            pendingOrbit = null;
            TestProfile = null;
        }

        internal static string TakeOrbit()
        {
            var id = pendingOrbit;
            pendingOrbit = null;
            return id;
        }

        internal static bool Jump(CampaignCatalog catalog, CampaignPlanet planet, DevPoint point, int node)
        {
            if (!Available || !catalog || !planet.AvailableInEdition || CampaignMissionVignette.IsLoading) return false;
            if (point == DevPoint.Surface && (node < 0 || node >= (planet.id == "velaria"
                    ? planet.missionsToPurify : SurfaceNode.Map.Length))) return false;
            if (point == DevPoint.Orbit && (planet.id != "nivora" ||
                !Resources.Load<KeplerDefenseData>("KeplerDefense"))) return false;
            if (CampaignEdition.Demo && point != DevPoint.Surface && point != DevPoint.Orbit) return false;

            var mission = CampaignMissionRuntime.Active;
            var source = mission ? mission.Profile : CampaignBaseController.Active.Profile;
            var destination = point switch
            {
                DevPoint.Surface => CampaignTravel.ChooseMissionScene(planet.id, source.lastVelariaScene),
                DevPoint.Sun => CampaignTravel.MissionScene,
                _ => CampaignTravel.BaseScene
            };
            if (!Application.CanStreamedLevelBeLoaded(destination)) return false;

            TestProfile = source.ForDevTest(catalog, planet, point, node);
            pendingOrbit = point == DevPoint.Orbit ? planet.id : null;
            Travel(destination, point == DevPoint.Surface ? planet.id : point == DevPoint.Sun ? "sun" : null, node);
            return true;
        }

        internal static void EndTest()
        {
            if (TestProfile == null || CampaignMissionVignette.IsLoading) return;
            Reset();
            Travel(CampaignProfile.HasSavedProfile ? CampaignTravel.BaseScene : CampaignMainMenu.TitleScene, null, -1);
        }

        private static void Travel(string destination, string planet, int node)
        {
            if (CampaignMissionRuntime.Active) CampaignMissionRuntime.Active.SuspendForTravel();
            ShipCrew.Clear();
            AvenueCoop.ConsumeLaunch(null);
            CampaignTravel.ReturnResult = null;
            CampaignTravel.ConsumeMission();
            if (planet != null) CampaignTravel.QueueMission(planet, FlightMode.Campaign, node);
            CampaignMissionVignette.LoadScene(destination);
        }
    }

    public sealed partial class CampaignProfile
    {
        // Keep the player's equipment and skill purchases. Never run victory or reward code
        // to manufacture progression, and never modify a planet record owned by the real save.
        internal CampaignProfile ForDevTest(CampaignCatalog catalog, CampaignPlanet target, DevPoint point, int node)
        {
            if (point == DevPoint.Surface && target.id == "velaria" && node == 0)
                return new CampaignProfile { trial = true };

            var copy = JsonUtility.FromJson<CampaignProfile>(JsonUtility.ToJson(this));
            copy.trial = true;
            copy.introVictoryClaimed = copy.firstExpeditionSettled = true;
            copy.logbook.sunFreed = point == DevPoint.Reunion || point == DevPoint.Postgame;
            copy.logbook.epilogue = point == DevPoint.Postgame;
            copy.logbook.cycles = 0;
            copy.logbook.eclipse = false;
            if (!copy.HasFlash) copy.GrantSkillRanks(FlashSkillId, 1);
            copy.MarkJourneyHint("flash-practiced");
            copy.MarkJourneyHint("ship-board-after-flash");
            copy.MarkJourneyHint("ship-board-visited");
            copy.MarkJourneyHint(CampaignJourneyPopup.RechargeHint);

            // Only the requested route and its prerequisites have been reached.
            var cleared = new HashSet<string>();
            void Complete(CampaignPlanet world)
            {
                if (world == null || !cleared.Add(world.id)) return;
                if (world.prerequisitePlanetIds != null)
                    foreach (string id in world.prerequisitePlanetIds) Complete(catalog.GetPlanet(id));
                var progress = copy.FindPlanet(world.id, true);
                progress.missionsCompleted = world.missionsToPurify;
                progress.orbitClear = true;
                progress.surfaceNodes = (1 << SurfaceNode.Map.Length) - 1;
            }

            foreach (var progress in copy.planetProgress)
            {
                if (progress == null) continue;
                progress.nodoaRecoilPending = progress.orbitClear = false;
                progress.missionsCompleted = progress.surfaceNodes = 0;
            }
            if (point == DevPoint.Surface || point == DevPoint.Orbit)
            {
                if (target.prerequisitePlanetIds != null)
                    foreach (string id in target.prerequisitePlanetIds) Complete(catalog.GetPlanet(id));
                var record = copy.FindPlanet(target.id, true);
                record.orbitClear = point == DevPoint.Surface;
                record.rescued = record.away = record.accompany = false;
                if (point == DevPoint.Surface)
                {
                    record.missionsCompleted = Mathf.Min(node, target.missionsToPurify - 1);
                    if (SurfaceNode.UsesMap(target.id))
                    {
                        record.surfaceNodes = (1 << node) - 1;
                        if (SurfaceNode.Map[node].Kind == Contract.Sacrifice)
                        {
                            record.surfaceNodes = SurfaceNode.Map[node].Requirement;
                            record.missionsCompleted = 1;
                        }
                        if (SurfaceNode.Map[node].Kind == Contract.Expedition && copy.TrailCat() == null)
                        {
                            bool changed = false;
                            copy.PrepareCat(target, ref changed, true);
                            copy.RescueCat(target.id);
                            record.post = 0;
                            record.recovery = 0;
                        }
                    }
                }
            }
            else foreach (var world in catalog.planets) Complete(world);
            copy.lastVisitedPlanetId = target.id;
            return copy;
        }
    }
}
