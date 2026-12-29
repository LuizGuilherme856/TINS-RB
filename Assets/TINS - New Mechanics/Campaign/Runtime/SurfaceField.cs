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
        private const float RescueSeconds = 105f;
        private static string InteractKey => CampaignControls.Prompt("Interact", CampaignControls.DeviceType);
        private readonly CampaignMissionRuntime run;
        private readonly Contract type;
        private readonly TowerController core;
        private readonly BlueCrystalInventory bag;
        private readonly EnemySpawnManager spawn;
        private readonly Vector2 origin;
        private readonly TMP_Text status;
        private readonly List<TowerController> units = new();
        private readonly List<SpriteRenderer> signs = new();
        private readonly List<Vector2> zones = new();
        private readonly int[] amounts = new int[5], partialHeal = new int[5];
        private readonly bool[] offline = new bool[5];
        private readonly float[] attackAt = new float[5];
        private readonly Vector2[] outposts = new Vector2[2];
        private readonly bool[] restored = new bool[2];
        private readonly int quota;
        private int repairing = -1, pins, threat, previous, delivered;
        private float clock, nextTarget, redirect, signal, flashUntil, pinTime, travel, fuel = 6, updateAt;
        private Vector2 reserve;
        private RectTransform dial, cursor;
        private readonly UnityEngine.UI.Image[] locks = new UnityEngine.UI.Image[3];
        private readonly List<TMP_Text> indicators = new();
        private float reinforcement = 12, progress;
        private SpriteRenderer trail;
        internal float? Pressure => type switch
        {
            Contract.Network => Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, progress),
            Contract.LastLight => Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, clock / RescueSeconds),
            _ => null
        };
        private SpriteRenderer secretIcon;
        private bool returned, finished;
        internal bool Complete, Lost, Saved, Linked, Scared, Cleared, Secret;
        internal int Posts, Delivered;
        internal bool Surviving => type == Contract.Network && units.Any(u => u.currentLife > 0);
        internal bool HoldDelivery => type == Contract.Network && (offline[0] || amounts[0] >= quota && core.currentLife >= core.maxLife);
        internal bool Repairing => repairing >= 0;
        internal bool Revealed => clock < flashUntil || run.Profile.Station(2);
        internal readonly Vector4[] Lights = new Vector4[8];
        internal int LightCount;
        internal float? Reach => type switch
        {
            Contract.Network => 23,
            Contract.Expedition => Mathf.Max(25, run.Planet.finalPenumbraRadius),
            Contract.Rescue or Contract.Purify => 20,
            Contract.Escort => 13,
            _ => null
        };
        internal float? Preview
        {
            get
            {
                if (type != Contract.Network)
                    return Pressure;
                int best = 0;
                for (int i = 0; i < units.Count; i++)
                    if (!offline[i])
                        best = Mathf.Max(best, quota - amounts[i]);
                float portion = (float)Mathf.Min(bag.Count, best) / (units.Count * quota);
                return Mathf.Lerp(run.Planet.initialLightRadius, run.Planet.missionTargetRadius, progress + portion);
            }
        }
        private Vector2 Hero => run.SpawnPlayer.position;
        private float Range(Vector2 point) => Vector2.Distance(Hero, point);

        internal SurfaceField(CampaignMissionRuntime owner, Contract contract, TMP_Text hud, TowerController main, BlueCrystalInventory inv, EnemySpawnManager spawner)
        {
            run = owner;
            type = contract;
            core = main;
            bag = inv;
            spawn = spawner;
            origin = core.transform.position;
            if (!Reach.HasValue && type != Contract.LastLight)
                return;
            status = SideGoals.Hud(hud, "Campo", new Vector2(.5f, 0), 0, 95, 810, 85, 19);
            status.spriteAsset = CampaignControls.Icons;
            if (type == Contract.Network)
            {
                units.Add(core);
                int count = SurfaceNode.Count(run.Planet.id);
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
                    other.transform.position = origin + d;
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
                var rail = UIChrome.Layer(status.transform, "Reconstrução", new Color32(30, 20, 51, 255));
                rail.raycastTarget = false;
                dial = rail.rectTransform;
                UIChrome.Place(dial, UIChrome.Center, 0, -18, 324, 20);
                RectTransform Bar(string title, int x, int y, int w, int h, Color c)
                {
                    var child = UIChrome.Layer(dial, title, c);
                    child.raycastTarget = false;
                    UIChrome.Place(child.rectTransform, UIChrome.Center, x, y, w, h);
                    return child.rectTransform;
                }
                Bar("Acerto", 0, 0, 82, 14, UIChrome.T.light);
                cursor = Bar("Pino", 0, 0, 6, 28, UIChrome.T.gold);
                for (int i = 0; i < 3; i++)
                    locks[i] = Bar("Trava", 185 + i * 20, 0, 14, 14, UIChrome.T.muted).GetComponent<UnityEngine.UI.Image>();
                dial.gameObject.SetActive(false);
            }
            if (type == Contract.Expedition)
            {
                for (int i = 0; i < 2; i++)
                {
                    outposts[i] = FindGround(origin + new Vector2(i == 0 ? -7 : 7, 3));
                    signs.Add(Draw(WorldSignal.Mark.Core, outposts[i], 1.2f));
                }
                reserve = FindGround(origin + Vector2.down * 10);
                secretIcon = Draw(WorldSignal.Mark.Star, reserve, 1.2f);
                secretIcon.enabled = false;
                trail = Draw(WorldSignal.Mark.Star, origin, .26f);
            }
            if (type == Contract.Escort)
                signs.Add(Draw(WorldSignal.Mark.Arrow, origin, .7f));
            if (type == Contract.LastLight)
                run.TowerLight.Radius = run.Planet.missionTargetRadius;
        }
        private SpriteRenderer Draw(WorldSignal.Mark m, Vector2 p, float width) => run.Signals.Draw(m, UIChrome.T.gold, width, p);
        private Vector2 FindGround(Vector2 p)
        {
            for (int i = 0; i < 40; i++)
            {
                var v = Vector2.Lerp(p, origin, i / 40f);
                if (run.CityRoutes == null || run.CityRoutes.CanSpawn(v))
                    return v;
            }
            return origin;
        }
        internal void Shape(ref float radius, ref float width)
        {
            if (finished)
                return;
            if (type == Contract.Rescue)
            {
                radius = Mathf.Min(radius, 2f);
                width = Mathf.Min(width, 3f);
            }
            if (type == Contract.Escort)
            {
                radius = 1.8f;
                width = 11.2f;
            }
            if (type == Contract.Network)
            {
                radius = 0;
                width = 0;
            }
        }
        private void AddLight(Vector2 p, float r, float w) => Lights[LightCount++] = new Vector4(p.x, p.y, r, w);
        internal void Scan(Vector2 p, Vector2 direction, float range, float half)
        {
            if (type != Contract.Expedition)
                return;
            bool InCone(Vector2 d) => d.magnitude <= range && Vector2.Angle(direction, d) <= half;
            if (InCone(reserve - p) || run.Caches?.Closest(p) is Vector2 goal && InCone(goal - p))
                flashUntil = clock + 4;
        }
        internal void Purified(Vector2 p)
        {
            zones.Add(p);
        }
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
                case Contract.LastLight:
                    var light = run.TowerLight;
                    int delta = run.SoulsDelivered - delivered;
                    delivered = run.SoulsDelivered;
                    if (!core.GetComponent<TowerCrystalDeposit>().IsDepositing)
                        light.Radius = Mathf.Max(.2f, light.Radius - run.Planet.missionTargetRadius * Time.deltaTime / 90);
                    if (delta > 0)
                        light.Radius = Mathf.Min(run.Planet.missionTargetRadius, light.Radius + delta * .2f);
                    if (light.Radius <= .21f)
                        core.TryTakeDamageFromEnemy(core.maxLife);
                    Complete = clock >= RescueSeconds && core.currentLife > 0;
                    if (clock >= updateAt)
                        status.text = $"Resgate em {Mathf.Max(0, Mathf.CeilToInt(RescueSeconds - clock))} s   •   Luz {100 * light.Radius / run.Planet.missionTargetRadius:0}%";
                    break;
                case Contract.Purify:
                    foreach (var z in zones)
                        AddLight(z, 4, 2);
                    break;
                case Contract.Rescue:
                    if (run.Rescue == null)
                        break;
                    if (!run.Rescue.Befriended)
                    {
                        if (clock >= signal)
                        {
                            signal = clock + Mathf.Clamp(Range(run.Rescue.Position) * .24f, 1, 4);
                            CampaignAudio.Play(CampaignSound.CatMeow, .15f, .12f);
                        }
                        break;
                    }
                    if (!returned && spawn)
                    {
                        var away = (Hero - origin).normalized;
                        for (int j = -2; j <= 2; j++)
                            spawn.SpawnCampaignInvader(Hero + away * 5 + new Vector2(-away.y, away.x) * j, true);
                    }
                    if (!returned || clock >= updateAt)
                    {
                        bool clear = !Physics2D.OverlapCircle(run.Rescue.Position, 2.6f, LayerMask.GetMask("Enemy/DefaultEnemy", "GhostEnemy", "Enemy/CantTouchEnemies"));
                        Cleared |= clear;
                        if (returned && !clear)
                            Scared = true;
                        returned = true;
                        status.text = Scared ? "O gato se assustou • volte à Fornalha" : "Volte à Fornalha • mantenha os inimigos longe do gato";
                    }
                    break;
                case Contract.Expedition:
                    for (int i = 0; i < 2; i++)
                    {
                        if (restored[i])
                            AddLight(outposts[i], 3.4f, 2);
                        signs[i].enabled = restored[i] || Range(outposts[i]) < 5 || Revealed;
                    }
                    secretIcon.enabled = !Secret && (run.Profile.foundSignal || Revealed || Range(reserve) < 2);
                    var target = run.Caches?.Closest(Hero);
                    float distance = target.HasValue ? Range(target.Value) : 0;
                    trail.enabled = distance > 2;
                    if (trail.enabled)
                        trail.transform.position = Hero + (target.Value - Hero).normalized * (.6f + Mathf.Repeat(clock, 1.5f));
                    if (clock >= reinforcement && spawn)
                    {
                        reinforcement = clock + Mathf.Max(4, 16 - clock / 12);
                        var site = target ?? reserve;
                        spawn.SpawnCampaignInvader(site + Vector2.right * 1.8f, true);
                    }
                    if (target.HasValue && Revealed)
                        AddLight(target.Value, 1.3f, 1);
                    if (!Secret && (Revealed || run.Profile.foundSignal))
                        AddLight(reserve, 1.2f, 1);
                    if (clock >= signal && target.HasValue)
                    {
                        signal = clock + Mathf.Clamp(distance * .13f, .24f, 2);
                        CampaignAudio.Play(CampaignSound.Timing, .12f, interval: .2f);
                    }
                    if (clock >= updateAt)
                        status.text = NearPost() >= 0 ? (bag.Count > 0 ? $"{InteractKey} Reativar apoio • gasta 1 alma" : "Colete 1 alma para reativar o apoio") : !Secret && Range(reserve) < 1.7f ?  $"{InteractKey} Coletar reserva" :
                            clock < 9 && Posts == 0 ? $"Use {InteractKey} junto a um apoio para gastar 1 alma e iluminar o caminho." :
                            run.Caches?.Opened >= 2 ? $"{run.Caches.Collected} materiais • volte para extrair ou continue explorando" :
                            $"Detector    {distance:0.0} m    •    use o Flash para localizar";
                    break;
            }
            if (clock >= updateAt)
                updateAt = clock + .16f;
        }
        int NearPost()
        {
            for (int i = 0; i < 2; i++)
            if (!restored[i] && Range(outposts[i]) < 1.7f)
                return i;
            return -1;
        }

        float Pin => Mathf.PingPong((clock - pinTime) / 1.58f + pins % 2, 1);
        internal bool Interact()
        {
            if (type == Contract.Expedition)
            {
                if (!Secret && Range(reserve) < 1.7f)
                {
                    Secret = true;
                    run.Caches?.ClaimReserve();
                    return true;
                }
                int i = NearPost();
                if (i < 0 || bag.Count == 0)
                    return false;
                if (bag.TryAbsorbOneAt(outposts[i], .18f, out var transfer))
                {
                    run.StartCoroutine(transfer);
                    restored[i] = true;
                    Posts++;
                    signs[i].color = UIChrome.T.light;
                }
                return true;
            }
            if (type != Contract.Network)
                return false;
            if (Repairing)
            {
                if (Mathf.Abs(Pin - .5f) > .13f)
                {
                    repairing = -1;
                    CampaignAudio.Request(CampaignCue.Error);
                    return true;
                }
                if (++pins >= 3)
                {
                    var unit = units[repairing];
                    if (bag.TryAbsorbOneAt(unit.transform.position, .18f, out var transfer))
                    {
                        run.StartCoroutine(transfer);
                        unit.currentLife = unit.maxLife;
                        offline[repairing] = false;
                        var art = unit.GetComponentInChildren<FurnaceVisual>(true);
                        if (art)
                            art.Restore(1 + 3 * amounts[repairing] / quota, repairing == 0 && run.FurnaceRank > 0);
                        CampaignAudio.TowerHealed();
                    }
                    repairing = -1;
                }
                pinTime = clock;
                return true;
            }
            for (int i = 0; i < units.Count; i++)
                if (offline[i] && Range(units[i].transform.position) < 1.7f && bag.Count > 0)
                {
                    repairing = i;
                    pins = 0;
                    pinTime = clock;
                    return true;
                }
            return false;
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
                    Lost = offline[i] = true;
                    Fallen = unit;
                    var art = unit.GetComponentInChildren<FurnaceVisual>();
                    if (art && Surviving) art.LeaveWreck();
                    CampaignAudio.Play(CampaignSound.FurnaceHit, .6f);
                }
                if (i > 0 && !offline[i] && (amounts[i] < quota || unit.currentLife < unit.maxLife) && Range(pos) < 1.5f && bag.Count > 0 && !Repairing &&
                    bag.TryAbsorbOneAt(pos, .14f, out var travelSoul))
                {
                    run.StartCoroutine(travelSoul);
                    amounts[i]++;
                    Delivered++;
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
                    AddLight(pos, radius, 3.6f);
                secured += Mathf.Min(quota, amounts[i]);
                Complete &= !offline[i] && f >= 1;
                if (camera)
                {
                    var uv = (Vector2)camera.WorldToViewportPoint(pos);
                    var indicator = indicators[i];
                    indicator.enabled = uv.x < .07f || uv.x > .93f || uv.y < .12f || uv.y > .88f;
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
                marker.transform.position = Hero + Vector2.ClampMagnitude(v, 3.5f) + Vector2.up * .62f;
                marker.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
                marker.color = offline[i] ? Color.gray : i == threat ? UIChrome.T.danger : UIChrome.T.light;
                if (refresh)
                    list.Add(offline[i] ? $"{i + 1} • {InteractKey} Reparar" : $"{i + 1}  {unit.currentLife} PV  {Mathf.Min(amounts[i], quota)}/{quota}");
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
            progress = (float)secured / (units.Count * quota);
            if (Repairing && (Range(units[repairing].transform.position) > 1.8f || bag.Count == 0))
                repairing = -1;
            dial.gameObject.SetActive(Repairing);
            if (Repairing)
            {
                status.text = $"Trave os 3 pinos no centro    {InteractKey}\n ";
                cursor.anchoredPosition = new Vector2((Pin - .5f) * 316, 0);
                for (int i = 0; i < 3; i++)
                    locks[i].color = i < pins ? UIChrome.T.light : UIChrome.T.muted;
            }
            else if (refresh)
                status.text = string.Join("     ", list) + "\n" + (Lost && units.Any(u => u.currentLife == 0) ?
                $"Reconstrução • aproxime-se com uma alma e use {InteractKey}" : (alternate == threat ? "" : $"F{alternate + 1} sob ataque    •    ") + $"Alvo {threat + 1}   •   {Range(units[threat].transform.position):0} m   " +
                (clock < attackAt[threat] ? $"em {Mathf.CeilToInt(attackAt[threat] - clock)} s" : "sob ataque"));
        }
        internal void Close()
        {
            finished = true;
            LightCount = 0;
            if (status)
                status.gameObject.SetActive(false);
            foreach (var sign in signs)
            if (sign)
                sign.enabled = false;
            if (secretIcon)
                secretIcon.enabled = false;
            if (trail)
                trail.enabled = false;
            foreach (var indicator in indicators)
                indicator.enabled = false;
        }
    }
}