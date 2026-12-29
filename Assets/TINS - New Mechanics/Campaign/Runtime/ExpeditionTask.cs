using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    internal enum Contract { Defense, Siege, Purify, Rescue, Overload, Expedition, Hunt, Confrontation, Survival, Weapon, Sun, Network, LastLight, Escort }

    // All goals run on the simulation clock. Pauses, hints and the choice of a blessing cost no energy.
    internal sealed class ExpeditionTask
    {
        internal const int WeaponGoal = 40;
        internal static Contract For(string planet,int index) => planet=="velaria" ? Contract.Defense :
            index>=4 ? Contract.Confrontation : Contract.Defense;

        internal static string Description(Contract kind) => CampaignText.Get("task." + kind.ToString().ToLowerInvariant());
        private readonly CampaignMissionRuntime mission;
        private readonly CampaignResourceCaches supplies;
        private readonly CampaignCatRescue cat;
        private readonly EnemySpawnManager spawner;
        private readonly TMP_Text label;
        private readonly UnityEngine.UI.Image backing;
        private readonly SpriteRenderer[] cores = new SpriteRenderer[3];
        private readonly SpriteRenderer direction;
        private readonly float duration;
        private readonly int needed;
        private readonly string caption;
        private EnemyHealth quarry;
        private SpriteRenderer reticle;
        private float time, trial, nextSpawn;
        private int delivered, completed, cached = -2;
        internal bool Failed { get; private set; }
        internal Contract Kind { get; }
        internal SolarFinale Sun { get; }
        internal float SiegeProgress => Kind == Contract.Siege ? Mathf.Clamp01(time / duration) : 0;

        internal ExpeditionTask(CampaignMissionRuntime owner, Contract kind, CampaignResourceCaches loot,
            CampaignCatRescue rescue, EnemySpawnManager director, TMP_Text hud)
        {
            mission = owner;
            cat = rescue;
            spawner = director;
            supplies = loot;
            needed = Mathf.Min(2, loot?.Count ?? 0);
            Kind = kind == Contract.Rescue && cat == null || kind == Contract.Expedition && needed == 0 ? Contract.Defense : kind;
            duration = owner.Planet.id switch { "velaria" => 155, "nivora" => 222, "varkora" => 360, _ => 275 };
            trial = 85;
            caption = Kind is Contract.Escort or Contract.LastLight or Contract.Network or Contract.Rescue or Contract.Expedition or Contract.Purify ? SurfaceNode.Goal(Kind) : Description(Kind);
            if (Kind == Contract.Sun) Sun = new SolarFinale(mission, hud);
            if (Kind == Contract.Purify) PlaceCores();
            if (Kind is Contract.Purify or Contract.Expedition or Contract.Rescue or Contract.Hunt)
            {
                direction = mission.Signals.Draw(WorldSignal.Mark.Arrow, new Color(1f, .83f, .31f), .56f, Vector2.zero);
                direction.enabled = false;
            }
            if (!hud) return;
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

        private void PlaceCores()
        {
            Vector2 origin = mission.DefenseCore.position;
            for (int i = 0; i < cores.Length; i++)
            {
                float offset = .6f + 2.0944f * i;
                Vector2 p = origin;
                for (int n = 0; n < 48; n++)
                {
                    float a = offset + .16f * (n % 12 - 6);
                    p = origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (6f + i * 4 - n / 12);
                    if (mission.CityRoutes == null || mission.CityRoutes.CanSpawn(p)) break;
                }
                cores[i] = mission.Signals.Draw(WorldSignal.Mark.Core, new Color(1, .19f, .64f), 1.7f, p);
            }
        }

        internal void Flash(Vector2 p, Vector2 forward, float radius, float angle)
        {
            Sun?.Reveal(p, forward, radius, angle);
            mission.Field?.Scan(p,forward,radius,angle);
            if (Kind != Contract.Purify) return;
            for (int i = 0; i < cores.Length; i++)
            {
                if (!cores[i]) continue;
                Vector2 d = (Vector2)cores[i].transform.position - p;
                if (d.sqrMagnitude <= radius * radius && Vector2.Angle(forward, d) <= angle) Break(i);
            }
        }

        // Keeping direct contact as a fallback allows a no-Flash save to finish.
        internal bool Interact(Vector2 point)
        {
            if (Sun != null) return Sun.Touch(point);
            for (int i = 0; i < cores.Length; i++)
                if (cores[i] && Vector2.Distance(cores[i].transform.position, point) < 1.7f)
                {
                    Break(i);
                    return true;
                }
            return false;
        }

        private void Break(int index)
        {
            mission.Field?.Purified(cores[index].transform.position);
            Object.Destroy(cores[index].gameObject);
            cores[index] = null;
            completed++;
            CampaignAudio.Play(CampaignSound.FurnaceHit, .45f, .08f);
        }

        private void Hunt()
        {
            if (quarry && (!quarry.gameObject.activeInHierarchy || quarry.currentHealth <= 0)) ClearTarget();
            if (!quarry && completed < 3 && time > nextSpawn && spawner)
            {
                nextSpawn = time + 5;
                Vector2 origin = mission.DefenseCore.position;
                var obj = spawner.SpawnCampaignInvader(origin + Vector2.up * 16);
                if (!obj || !obj.TryGetComponent(out quarry)) return;
                quarry.AddToMaxHealth(quarry.currentHealth * 2);
                quarry.OnZeroHealth += Hit;
                reticle = mission.Signals.Draw(WorldSignal.Mark.Target, new Color(1, .42f, .16f), 2.3f, quarry.transform.position);
            }
            if (quarry && reticle) reticle.transform.position = quarry.transform.position;
        }
        private void Hit()
        {
            completed++;
            ClearTarget();
            nextSpawn = time + 14;
        }
        private void ClearTarget()
        {
            if (quarry) quarry.OnZeroHealth -= Hit;
            if (reticle) Object.Destroy(reticle.gameObject);
            quarry = null;
        }

        internal bool Tick(bool full)
        {
            if (!mission.FurnaceReady || Time.timeScale <= 0f) return false;
            time += Time.deltaTime;
            int value = -1, goal = 0;
            bool win = full && spawner?.CanFinishCampaign != false;
            Vector2 player = mission.SpawnPlayer.position;
            Vector2? waypoint = null;
            switch (Kind)
            {
                case Contract.Network:
                    return mission.Field?.Complete==true && spawner?.CanFinishCampaign!=false;
                case Contract.Escort:
                case Contract.LastLight:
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
                case Contract.Overload:
                    trial = Mathf.Min(90, trial - Time.deltaTime + 5f * (mission.SoulsDelivered - delivered));
                    delivered = mission.SoulsDelivered;
                    value = Mathf.Max(0, Mathf.CeilToInt(trial));
                    Failed = !full && trial <= 0;
                    break;
                case Contract.Rescue:
                    win = cat.Befriended && (player-(Vector2)mission.DefenseCore.position).sqrMagnitude<3f;
                    if(cat.Befriended)waypoint=mission.DefenseCore.position;
                    if (!cat.Befriended) waypoint = cat.Position;
                    value = cat.Befriended ? 1 : 0; goal = 1;
                    break;
                case Contract.Expedition:
                    goal = needed; value = supplies.Opened;
                    if(value<goal && mission.Field?.Revealed==true)waypoint=supplies.Closest(player);
                    if(value>=goal)waypoint=mission.DefenseCore.position;
                    win=value>=goal && (player-(Vector2)mission.DefenseCore.position).sqrMagnitude<3f;
                    break;
                case Contract.Hunt:
                    Hunt();
                    if (quarry) waypoint = quarry.transform.position;
                    value = completed; goal = 3;
                    win &= value >= goal;
                    break;
                case Contract.Purify:
                    if(time>nextSpawn && spawner && mission.FurnaceReady)
                    {
                        nextSpawn=time+10f;
                        foreach(var nest in cores)if(nest)spawner.SpawnCampaignInvader(nest.transform.position,true);
                    }
                    foreach (var s in cores)
                    {
                        if (!s) continue;
                        Vector2 p = s.transform.position;
                        s.enabled = Vector2.Distance(p,player)<7 || Vector2.Distance(p, mission.DefenseCore.position)<mission.EnemySpawnBoundary;
                        if (!waypoint.HasValue || (p - player).sqrMagnitude < (waypoint.Value - player).sqrMagnitude) waypoint = p;
                    }
                    value = completed; goal = 3;
                    win = value >= goal;
                    break;
            }
            if (direction)
            {
                Vector2 d = (waypoint ?? player) - player;
                direction.enabled = d.sqrMagnitude > 3;
                direction.transform.position = player + d.normalized * 1.38f;
                direction.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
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
            if(Kind==Contract.Hunt)nextSpawn=0;
            if(Kind==Contract.Purify)Flash(mission.SpawnPlayer.position,Vector2.up,99,180);
            if(Sun!=null)Sun.VerifyWeakPoint();
        }
#endif
        internal void Close()
        {
            Sun?.End();
            ClearTarget();
            if (backing) Object.Destroy(backing.gameObject);
            if (direction) Object.Destroy(direction.gameObject);
            foreach (var s in cores) if (s) Object.Destroy(s.gameObject);
        }
    }
}
