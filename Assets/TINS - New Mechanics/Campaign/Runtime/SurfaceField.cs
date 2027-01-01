using UnityEngine;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Object;
namespace TINS.Campaign
{
    // Owns map-specific interactions. The central furnace keeps its original deposit and wave systems.
    internal sealed class SurfaceField
    {
        private readonly CampaignMissionRuntime run;
        private readonly Contract type;
        private readonly TowerController core;
        private readonly BlueCrystalInventory bag;
        private readonly Vector2 origin;
        private readonly TMP_Text status;
        private readonly List<TowerController> units = new();
        private readonly List<SpriteRenderer> signs = new();
        private readonly int[] amounts = new int[5], partialHeal = new int[5];
        private readonly bool[] offline = new bool[5];
        private readonly float[] attackAt = new float[5];
        private readonly int quota;
        private int threat, previous, delivered;
        private float clock, nextTarget, redirect, travel, fuel = 6, updateAt;
        private readonly List<TMP_Text> indicators = new();
        private float progress;
        internal float? Pressure => type switch
        {
            Contract.Network => Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, progress),
            Contract.Expedition => Trail.Radius(0),
            Contract.Sacrifice => Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, run.Heart.Pressure),
            _ => null
        };
        private bool finished;
        internal bool Complete, Saved, Linked;
        internal TorchTrail Trail { get; }
        internal int Standing { get; private set; }
        private int Total => units.Count;
        internal bool Lost => Standing < Total;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        internal float TravelFraction => Mathf.Clamp01(travel / 48f);
#endif
        internal bool Fortified => units.All(u => u.currentLife >= 3);
        internal string NetworkReport => $"Fornalhas salvas  {Standing}/{Total}   ·   " +
            (Lost ? $"Recompensa de vitória  {100 * Standing / Total}%" : "Rede completa  +25%");

        // Adjust the victory floor and the planet award, never the loot in the player's bag.
        internal void ScaleVictory(CampaignPlanet planet)
        {
            int Award(int amount) => Lost ? Mathf.RoundToInt((float)amount * Standing / Total) :
                amount + Mathf.CeilToInt(amount * .25f);
            planet.victorySouls = Award(planet.victorySouls);
            planet.rewardPerMission = Award(planet.rewardPerMission);
        }
        internal int Delivered;
        internal TowerController OnlineCore => core && core.currentLife > 0 ? core :
            units.Find(unit => unit && unit.currentLife > 0);
        internal bool Surviving => type == Contract.Network && units.Any(u => u.currentLife > 0);
        internal bool HoldDelivery => type is Contract.Expedition or Contract.Sacrifice || type == Contract.Network && (offline[0] || amounts[0] >= quota && core.currentLife >= core.maxLife);
        internal readonly Vector4[] Lights = new Vector4[8];
        internal int LightCount;
        internal float? Reach => type switch
        {
            Contract.Network => 23,
            Contract.Expedition => Mathf.Max(25, run.Planet.finalPenumbraRadius),
            Contract.Escort => 13,
            _ => null
        };
        internal float? Preview
        {
            get
            {
                if (Trail != null) return Trail.Radius(bag.Count);
                if (type != Contract.Network || Standing == 0) return Pressure;
                int best = 0;
                for (int i = 0; i < units.Count; i++)
                    if (!offline[i])
                        best = Mathf.Max(best, quota - amounts[i]);
                float portion = (float)Mathf.Min(bag.Count, best) / (Standing * quota);
                return Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, progress + portion);
            }
        }
        private Vector2 Hero => run.SpawnPlayer.position;
        private float Range(Vector2 point) => Vector2.Distance(Hero, point);

        internal SurfaceField(CampaignMissionRuntime owner, Contract contract, TMP_Text hud, TowerController main, BlueCrystalInventory inv, CampaignPlanetProgress companion)
        {
            run = owner;
            type = contract;
            core = main;
            bag = inv;
            origin = core.transform.position;
            if (!Reach.HasValue)
                return;
            status = SideGoals.Hud(hud, "Campo", new Vector2(.5f, 0), 0, 95, 810, 85, 19);
            status.spriteAsset = CampaignControls.Icons;
            if (type == Contract.Network)
            {
                units.Add(core);
                int count = Standing = Mathf.Clamp(run.Planet.networkFurnaces, 2, 5);
                quota = Mathf.Max(6, Mathf.CeilToInt((run.Planet.missionTargetRadius - run.Planet.initialLightRadius) /
                    (run.Planet.lightGrowthPerSoul * count)));
                Vector2[] grid = count switch
                {
                    2 => new Vector2[] { new(9, 0) },
                    3 => new Vector2[] { new(8, 0), new(4, 7) },
                    4 => new Vector2[] { new(8, 0), new(0, 8), new(8, 8) },
                    _ => new Vector2[] { new(-6, -6), new(6, -6), new(-6, 6), new(6, 6) }
                };
                foreach (var d in grid)
                {
                    var other = new GameObject("Fornalha " + (units.Count + 1)).AddComponent<TowerController>();
                    other.transform.position = NetworkSite(origin + d);
                    other.currentLife = other.maxLife = main.maxLife;
                    other.Damaged += owner.NetworkHit;
                    units.Add(other);
                    var visual = main.GetComponentInChildren<FurnaceVisual>(true);
                    if (visual && visual.gameObject != main.gameObject)
                    {
                        var copy = Instantiate(visual, other.transform);
                        copy.transform.position = other.transform.position + (visual.transform.position - main.transform.position);
                        copy.gameObject.SetActive(true);
                        copy.Restore(1, false);
                    }
                    else
                        Draw(WorldSignal.Mark.Core, other.transform.position, 1.7f).transform.SetParent(other.transform, true);
                }
                foreach (var u in units)
                    signs.Add(Draw(WorldSignal.Mark.Arrow, u.transform.position, .72f));
                attackAt[0] = 5;
                foreach (var unit in units)
                    indicators.Add(SideGoals.Hud(hud, "Estado da Fornalha", new Vector2(.5f, .5f), 0, 0, 184, 60, 16));
            }
            if (type == Contract.Expedition)
                Trail = new TorchTrail(run, companion, status, bag, core);
            if (type == Contract.Escort)
                signs.Add(Draw(WorldSignal.Mark.Arrow, origin, .7f));
        }
        private SpriteRenderer Draw(WorldSignal.Mark m, Vector2 p, float width) => run.Signals.Draw(m, UIChrome.T.gold, width, p);
        internal void Shape(ref float radius, ref float width)
        {
            if (finished)
                return;
            if (type == Contract.Escort)
            {
                radius = 1.8f;
                width = 11.2f;
            }
            if (type is Contract.Network or Contract.Expedition)
            {
                radius = 0;
                width = 0;
            }
        }
        private void AddLight(Vector2 p, float r, float w) => Lights[LightCount++] = new Vector4(p.x, p.y, r, w);
        internal void Tick()
        {
            if (finished || !status)
                return;
            clock += Time.deltaTime;
            LightCount = 0;
            switch (type)
            {
                case Contract.Network:
                    Network();
                    break;
                case Contract.Escort:
                    fuel += Mathf.Max(0, run.SoulsDelivered - delivered) * 1.4f;
                    delivered = run.SoulsDelivered;
                    float step = Mathf.Min(Time.deltaTime, fuel);
                    fuel -= step;
                    travel += step;
                    Vector2 pos = origin + new Vector2(8 * Mathf.Sin(travel * .18f), travel * .30f);
                    core.transform.position = pos;
                    run.TowerLight.transform.position = pos;
                    signs[0].transform.position = pos + Vector2.up * 2;
                    Complete = travel >= 48;
                    if (clock >= updateAt)
                        status.text = $"Travessia  {Mathf.FloorToInt(travel / 48 * 100)}%    ·    " + (fuel > 0 ? $"Combustível  {fuel:0.0} s" : "Parada • traga almas");
                    break;
                case Contract.Expedition:
                    Trail.Tick(clock >= updateAt);
                    LightCount = Trail.WriteLights(Lights);
                    Delivered = Trail.Delivered;
                    Complete = Trail.Ignited;
                    break;
            }
            if (clock >= updateAt) updateAt = clock + .16f;
        }

        internal bool Interact() => Trail?.IgniteFurnace() == true;

        // Some planet variants put a cliff or prop on a nominal grid point. Pick the
        // closest walkable position that can still link to a fully charged neighbour.
        private Vector2 NetworkSite(Vector2 desired)
        {
            if (run.CityRoutes == null) return desired;
            float best = float.PositiveInfinity;
            Vector2 result = desired;
            for (int y = -28; y <= 28; y++)
            for (int x = -28; x <= 28; x++)
            {
                Vector2 candidate = origin + new Vector2(x, y) * .5f;
                float score = (candidate - desired).sqrMagnitude;
                if (score >= best || !run.CityRoutes.CanSpawn(candidate)) continue;
                float nearest = float.PositiveInfinity;
                foreach (var unit in units)
                    nearest = Mathf.Min(nearest, Vector2.Distance(candidate, unit.transform.position));
                if (nearest < 3f || nearest > 9.65f) continue;
                score += 4f * Mathf.Pow(Mathf.Max(0, 6f - nearest), 2);
                if (score >= best) continue;
                best = score;
                result = candidate;
            }
            return result;
        }

        private int NextLive(int start)
        {
            for (int j = 1; j <= units.Count; j++)
            {
                int k = (start + j) % units.Count;
                if (units[k].currentLife > 0)
                    return k;
            }
            return start;
        }
        internal TowerController Fallen { get; private set; }
        internal bool PrimaryOffline => offline[0];
        private void Network()
        {
            bool refresh = clock >= updateAt;
            if (clock >= nextTarget)
            {
                previous = threat;
                threat = NextLive(threat);
                nextTarget = clock + 19;
                attackAt[threat] = clock + 5;
                CampaignAudio.Play(CampaignSound.Wave, .36f);
            }
            if (units[threat].currentLife <= 0)
                nextTarget = 0;
            int alternate = units.Count >= 3 && previous != threat && units[previous].currentLife > 0 ? previous : threat;
            if (clock >= redirect)
            {
                redirect = clock + .45f;
                // Keep the normal attack windup, collision and cooldown on each agent.
                var enemies = FindObjectsByType<EnemyTowerAttack>(FindObjectsSortMode.None);
                for (int j = 0; j < enemies.Length; j++)
                {
                    var strike = enemies[j];
                    int idx = clock < attackAt[threat] ? previous : j % 2 == 0 ? threat : alternate;
                    if (units[idx].currentLife <= 0)
                        idx = NextLive(idx);
                    var dest = units[idx];
                    strike.SetTargetTower(dest);
                    strike.GetComponent<EnemyAI>()?.SetTarget(dest.transform);
                    strike.GetComponent<MoveTowardsPlayer>()?.SetTarget(dest.transform);
                }
            }
            var list = refresh ? new List<string>() : null;
            Complete = true;
            int online = 0;
            int secured = 0;
            var camera = Camera.main;
            var viewport = (RectTransform)status.transform.parent;
            amounts[0] = run.SoulsDelivered - Delivered;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                Vector2 pos = unit.transform.position;
                if (unit.currentLife <= 0 && !offline[i])
                {
                    offline[i] = true;
                    Fallen = unit;
                    var art = unit.GetComponentInChildren<FurnaceVisual>();
                    if (art && Surviving) art.LeaveWreck();
                    if (i == 0)
                    {
                        var guard = unit.transform.Find("Fornalha • limite dos inimigos");
                        if (guard) guard.gameObject.SetActive(false);
                    }
                    CampaignAudio.Play(CampaignSound.FurnaceHit, .6f);
                }
                if (i > 0 && !offline[i] && (amounts[i] < quota || unit.currentLife < unit.maxLife) && Range(pos) < 1.5f && bag.Count > 0 &&
                    bag.TryAbsorbOneAt(pos, .14f, out var travelSoul))
                {
                    run.StartCoroutine(travelSoul);
                    amounts[i]++;
                    Delivered++;
                    run.ChargeSoulShield();
                    if (run.SoulsPerHeal > 0 && ++partialHeal[i] >= run.SoulsPerHeal)
                    {
                        partialHeal[i] = 0;
                        Saved |= unit.currentLife == 1;
                        unit.currentLife = Mathf.Min(unit.maxLife, unit.currentLife + 1);
                    }
                    unit.GetComponentInChildren<FurnaceVisual>()?.RequestStage(1 + 3 * amounts[i] / quota);
                }
                float f = Mathf.Clamp01((float)amounts[i] / quota);
                float radius = 1.85f + 3.1f * f;
                if (!offline[i])
                {
                    AddLight(pos, radius, 3.6f);
                    secured += Mathf.Min(quota, amounts[i]);
                    Complete &= f >= 1;
                }
                if (camera)
                {
                    var uv = (Vector2)camera.WorldToViewportPoint(pos);
                    var indicator = indicators[i];
                    indicator.enabled = !offline[i] && (uv.x < .07f || uv.x > .93f || uv.y < .12f || uv.y > .88f);
                    if (indicator.enabled)
                    {
                        var delta = uv - Vector2.one * .5f;
                        indicator.rectTransform.anchoredPosition = Vector2.Scale(viewport.rect.size, delta / Mathf.Max(Mathf.Abs(delta.x) / .42f, Mathf.Abs(delta.y) / .34f));
                        if (refresh)
                        {
                            indicator.color = offline[i] ? Color.gray : i == threat || i == alternate ? UIChrome.T.danger : UIChrome.T.light;
                            indicator.text = $"F{i + 1}   {unit.currentLife} PV   {Range(pos):0} m";
                        }
                    }
                }
                if (!offline[i])
                    online++;
                Vector2 v = pos - Hero;
                var marker = signs[i];
                marker.enabled = !offline[i];
                marker.transform.position = Hero + Vector2.ClampMagnitude(v, 3.5f) + Vector2.up * .62f;
                marker.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
                marker.color = offline[i] ? Color.gray : i == threat ? UIChrome.T.danger : UIChrome.T.light;
                if (refresh)
                    list.Add(offline[i] ? $"{i + 1}  Perdida" : $"{i + 1}  {unit.currentLife} PV  {Mathf.Min(amounts[i], quota)}/{quota}");
            }
            if (!Linked && online == units.Count)
            {
                int visited = 1;
                for (int pass = 0; pass < units.Count; pass++)
                    for (int i = 0; i < units.Count; i++)
                    {
                        if ((visited & (1 << i)) == 0)
                            continue;
                        for (int j = 0; j < units.Count; j++)
                            if (Vector2.Distance(Lights[i], Lights[j]) <= Lights[i].z + Lights[j].z)
                                visited |= 1 << j;
                    }
                Linked = visited == (1 << units.Count) - 1;
            }
            Standing = online;
            Complete &= online > 0;
            progress = online > 0 ? (float)secured / (online * quota) : 0;
            if (refresh)
                status.text = string.Join("     ", list) + "\n" + (Lost ? $"{online}/{Total} ativas   ·   " : "Rede completa +25%   ·   ") +
                    (alternate == threat ? "" : $"F{alternate + 1} sob ataque    •    ") + $"Alvo {threat + 1}   •   {Range(units[threat].transform.position):0} m   " +
                    (clock < attackAt[threat] ? $"em {Mathf.CeilToInt(attackAt[threat] - clock)} s" : "sob ataque");
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        // Objective markers and their displayed progress, never the next wave.
        internal Vector2 DeliveryMarker(Vector2 origin)
        {
            if (Trail != null) return Trail.Next;
            Vector2 best = core.transform.position;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < units.Count; i++)
            {
                if (!units[i] || offline[i] || amounts[i] >= quota || units[i].currentLife <= 0) continue;
                Vector2 point = units[i].transform.position;
                float score = (point - origin).sqrMagnitude;
                if (score < distance) { best = point; distance = score; }
            }
            return best;
        }
#endif
        internal void Close()
        {
            finished = true;
            LightCount = 0;
            if (status)
                status.gameObject.SetActive(false);
            foreach (var sign in signs)
            if (sign)
                sign.enabled = false;
            Trail?.Close();
            foreach (var indicator in indicators)
                indicator.enabled = false;
        }
    }
}