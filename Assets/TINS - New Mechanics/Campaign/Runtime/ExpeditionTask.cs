using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    public enum Contract { Defense, Siege, Expedition, Confrontation, Survival, Weapon, Sun, Network, Escort, Sacrifice }

    // All goals run on the simulation clock. Pauses, hints and the choice of a blessing cost no energy.
    internal sealed class ExpeditionTask
    {
        internal static Contract Resolve(CampaignPlanet planet, FlightMode mode, int surfaceNode, int victories)
        {
            if (planet.id == "sun") return Contract.Sun;
            if (mode == FlightMode.Survival) return Contract.Survival;
            if (mode == FlightMode.Weapon) return Contract.Weapon;
            if (surfaceNode < 0) return For(planet.id, victories);
            return planet.route ? planet.route.points[surfaceNode].kind : Contract.Defense;
        }

        internal static bool ObjectiveComplete(ExpeditionTask task, bool intro, int delivered, bool full,
            EnemySpawnManager spawner)
        {
            if (intro) return delivered >= CampaignMissionTutorial.SoulGoal;
            return task != null ? task.Tick(full) : full && spawner?.CanFinishCampaign != false;
        }

        internal const int WeaponGoal = 40;
        internal static Contract For(string planet,int index) => planet=="velaria" ? Contract.Defense :
            index>=4 ? Contract.Confrontation : Contract.Defense;

        internal static string Description(Contract kind) => CampaignText.Get("task." + kind.ToString().ToLowerInvariant());
        private readonly CampaignMissionRuntime mission;
        private readonly EnemySpawnManager spawner;
        private readonly TMP_Text label;
        private readonly UnityEngine.UI.Image backing;
        private readonly float duration;
        private readonly string caption;
        private float time, nextSpawn;
        private int cached = -2;
        internal bool Failed { get; private set; }
        internal Contract Kind { get; }
        internal SolarFinale Sun { get; }
        internal float SiegeProgress => Kind == Contract.Siege ? Mathf.Clamp01(time / duration) : 0;

        internal ExpeditionTask(CampaignMissionRuntime owner, Contract kind, EnemySpawnManager director, TMP_Text hud)
        {
            mission = owner;
            spawner = director;
            Kind = kind;
            duration = owner.Planet.id switch { "velaria" => 155, "nivora" => 222, "varkora" => 360, _ => 275 };
            caption = Kind is Contract.Escort or Contract.Network or Contract.Expedition or Contract.Sacrifice ? SurfaceNode.Goal(Kind) : Description(Kind);
            if (Kind == Contract.Sun) Sun = new SolarFinale(mission, hud);
            if (!hud || Kind == Contract.Sacrifice) return;
            backing = UIChrome.Layer(hud.transform.parent, "Expedition", new Color32(15, 11, 33, 220));
            backing.raycastTarget = false;
            UIChrome.Place(backing.rectTransform, new Vector2(.5f, 1), 0, -91, 536, 45);
            backing.enabled = false;
            label = new GameObject("Expedition goal", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(backing.transform, false);
            UIChrome.Stretch(label.rectTransform, 4);
            UIChrome.Type(label, 22, true, new Color32(255, 232, 171, 255));
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 15; label.fontSizeMax = CampaignAccess.Larger ? 26 : 22;
            label.raycastTarget = false;
            UIChrome.Shadow(label);
        }

        internal void SetGoalVisible(bool visible)
        {
            if (backing) backing.gameObject.SetActive(visible);
        }

        private void ShowGoal(string value)
        {
            if (!label || value == label.text) return;
            label.text = value;
            backing.enabled = true;
            float width = Mathf.Clamp(label.GetPreferredValues(value, 800, 60).x + 36, 220, 536);
            float height = label.GetPreferredValues(value, width - 12, 80).y;
            backing.rectTransform.sizeDelta = new Vector2(width, Mathf.Clamp(height + 14, 36, 64));
        }

        internal void Flash(Vector2 p, Vector2 forward, float radius, float angle) =>
            Sun?.Reveal(p, forward, radius, angle);

        internal bool Interact(Vector2 point) => Sun != null && Sun.Touch(point);

        internal bool Tick(bool full)
        {
            if (!mission.FurnaceReady || Time.timeScale <= 0f) return false;
            time += Time.deltaTime;
            int value = -1, goal = 0;
            bool win = full && spawner?.CanFinishCampaign != false;
            switch (Kind)
            {
                case Contract.Sacrifice:
                    mission.Heart.Tick();
                    Failed = mission.Heart.Born;
                    return mission.Heart.Destroyed;
                case Contract.Network:
                    return mission.Field?.Complete==true && spawner?.CanFinishCampaign!=false;
                case Contract.Escort:
                    return mission.Field?.Complete == true;
                case Contract.Expedition:
                    Failed = mission.Field?.Trail?.Failed == true;
                    return mission.Field?.Complete==true;
                case Contract.Sun:
                    win = Sun.Tick(full);
                    Failed = Sun.Lost;
                    if (time > 3.75f) ShowGoal(Sun.Hint);
                    return win;
                case Contract.Weapon:
                    goal = WeaponGoal; value = Mathf.Min(goal, mission.EnemiesDefeated);
                    // The regular spawner stops at full light. Keep the weapon challenge winnable.
                    if (win && value < goal && time >= nextSpawn && spawner)
                    {
                        nextSpawn = time + 4;
                        for (int i = 0; i < Mathf.Min(goal - value, 3); i++)
                        {
                            float a = time + i * 2.0944f;
                            var offset = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * (mission.EnemySpawnBoundary + 3);
                            spawner.SpawnCampaignInvader(mission.DefenseCore.position + offset);
                        }
                    }
                    win &= value >= goal;
                    break;
                case Contract.Survival:
                    value = Mathf.FloorToInt(time);
                    win = false;
                    break;
                case Contract.Siege:
                    value = Mathf.Max(0, Mathf.CeilToInt(duration - time));
                    win = value == 0;
                    break;
            }
            if (label && time > 3.75f && cached != value)
            {
                cached = value;
                ShowGoal(caption + (goal > 0 ? "  " + value + "/" + goal : value >= 0 ? "  " + (value / 60) + ":" + (value % 60).ToString("00") : ""));
                label.color = Kind != Contract.Survival && value >= 0 && goal == 0 && value < 16 ? new Color(1, .42f, .42f) : UIChrome.T.light;
            }
            return win;
        }

#if TINS_AUTOMATED
        internal void VerifyStage()
        {
            if(Kind==Contract.Siege)time=duration;
            if(Sun!=null)Sun.VerifyWeakPoint();
        }
#endif
        internal void Close()
        {
            Sun?.End();
            if (backing) Object.Destroy(backing.gameObject);
        }
    }
}
