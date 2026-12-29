using System;
using System.Linq;
using UnityEngine;
using static TINS.Campaign.CampaignText;

namespace TINS.Campaign
{
    internal enum FlightMode { Campaign, Survival, Weapon }

    public sealed partial class CampaignBaseController
    {
        private int arena;
        private void OpenModes()
        {
            if (CampaignEdition.Demo || !profile.logbook.Finished || launchingMission) return;
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            var view = CampaignPanel.Open(Get("ship.modes"), ReleaseRecords, true, 854, 640);
            var data = profile.logbook;
            var open = catalog.planets.Where(p => p != null && profile.IsUnlocked(catalog, catalog.IndexOf(p.id))).ToArray();
            if (open.Length == 0) { view.Close(); return; }
            arena %= open.Length;
            var heading = view.Label("", 174, 26, 56, UIChrome.T.light, strong: true);
            void Shift(int n) { arena = (arena + open.Length + n) % open.Length; heading.text = open[arena].displayName; }
            Shift(0);
            view.Choice("‹", 174, () => Shift(-1), -275, 98);
            view.Choice("›", 174, () => Shift(1), 275, 98);
            void StartChallenge(FlightMode mode)
            {
                view.Close();
                requestedMode = mode;
                LaunchMission(catalog.IndexOf(open[arena].id));
                requestedMode = FlightMode.Campaign;
            }
            view.Choice(Get("mode.survival") + "  ·  " + CampaignJournal.Clock(data.bestEndless), 101, () => StartChallenge(FlightMode.Survival));
            var gun = Array.Find(catalog.skills, s => s && s.id == profile.SelectedWeaponSkillId);
            string name = gun ? gun.DisplayName : Get("weapon.starting.name");
            var mark = data.weaponVictories.Contains(profile.SelectedWeaponSkillId ?? "") ? $"  [{ExpeditionTask.WeaponGoal}/{ExpeditionTask.WeaponGoal}]" : "";
            view.Choice(Get("mode.weapon") + "  ·  " + name + mark, 36, () => StartChallenge(FlightMode.Weapon));
            view.Choice("Eclipse    " + (data.eclipse ? "[ + ]" : "[ – ]"), -29, () =>
            {
                data.eclipse = !data.eclipse;
                if (!profile.Save()) data.eclipse = !data.eclipse;
                view.Close(); OpenModes();
            });
            view.Label(Get("mode.dark"), -79, 18, 40);
            if (data.epilogue) view.Choice(Get("mode.ng"), -139, () =>
            {
                view.Close();
                SetPlayerPaused(true);
                playerInput?.SetPauseInputBlocked(true);
                var confirm = CampaignPanel.Open(Get("mode.ng"), ReleaseRecords, true, 810, 456);
                confirm.Label(Get("mode.confirm"), 25, 23, 172);
                confirm.Choice(Get("ship.back"), -83, confirm.Close, primary: true);
                var proceed = confirm.Choice(Get("mode.ng"), -147, () => { });
                proceed.GetComponentInParent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    if (!profile.Ascend()) { proceed.text = Get("save.error"); return; }
                    confirm.Close();
                    CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene);
                });
            });
            view.Choice(Get("ship.back"), -233, view.Close, primary: true);
        }
        private FlightMode requestedMode;
    }

    public sealed partial class CampaignMissionRuntime
    {
        internal FlightMode Mode { get; private set; }
        private int endlessWave;
        private void Endless(float time)
        {
            if (time < endlessWave * 30 || !spawner || !tower) return;
            int count = Mathf.Min(10, 2 + endlessWave / 2);
            endlessWave++;
            for (int i = 0; i < count; i++)
            {
                float angle = 2 * Mathf.PI * (i / (float)count) + endlessWave;
                Vector2 p = (Vector2)tower.transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (EnemySpawnBoundary + 6);
                var obj = spawner.SpawnCampaignInvader(p);
                if (obj && obj.TryGetComponent<EnemyHealth>(out var health))
                {
                    health.AddToMaxHealth(health.maxHealth * .08f * endlessWave);
                    if (i == 0 && endlessWave % 3 == 0) SetVariant(health, Foe.Champion);
                }
            }
            if (endlessWave % 2 == 1 && time > profile.logbook.bestEndless)
            {
                profile.logbook.bestEndless = Mathf.FloorToInt(time);
                profile.Save();
            }
        }
    }
}
