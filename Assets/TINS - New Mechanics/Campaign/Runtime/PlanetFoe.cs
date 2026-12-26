using UnityEngine;

namespace TINS.Campaign
{
    // Behaviours are assigned to a spawn, never to its shared enemy asset.
    internal enum Foe { Common, Runner, Thief, Sentry, Bomber, Splitter, Parasite, Mimic, Leech, Stalker, Eclipse, Champion, Shard, Prowler }
    internal sealed class PlanetFoe : MonoBehaviour
    {
        private CampaignMissionRuntime run;
        private EnemyHealth health;
        private Rigidbody2D body;
        private SpriteRenderer bodyArt, crest, field, warning;
        private readonly SpriteRenderer[] charges = new SpriteRenderer[5];
        private SpriteRenderer mantle;
        private readonly SpriteRenderer[] shots = new SpriteRenderer[5];
        private int volley, cycle, stolen;
        private bool revealed, masked, originalHidden;
        private float next, strike, revealUntil, speed, fieldEnd;
        private Vector2 aim;
        private BlueCrystalPickup prey;
        internal Foe Kind { get; private set; }
        private bool Elite => health.IsCampaignElite;
        private Vector2 Hero => run.SpawnPlayer.position;
        private Vector2 Origin => run.DefenseCore.position;
        internal float Speed => enabled ? speed : 1;
        internal static Foe Resident(string id, bool second) => id switch
        {
            "velaria" => second ? Foe.Thief : Foe.Runner,
            "nivora" => second ? Foe.Bomber : Foe.Sentry,
            "marevia" => second ? Foe.Parasite : Foe.Splitter,
            "asterim" => second ? Foe.Mimic : Foe.Shard,
            "dorsalia" => second ? Foe.Stalker : Foe.Leech,
            _ => second ? Foe.Eclipse : Foe.Prowler
        };
        internal static string Guardian(string id) => id switch
        {
            "velaria" => "Argus",
            "nivora" => "Boreas",
            "marevia" => "Nereus",
            "asterim" => "Helion",
            "dorsalia" => "Sylva",
            "varkora" => "Umbra",
            _ => "Nódoa"
        };
        internal void Assign(CampaignMissionRuntime owner, EnemyHealth unit, Foe type)
        {
            if (enabled && health) ResetLook();
            run = owner;
            health = unit;
            body = GetComponent<Rigidbody2D>();
            bodyArt = GetComponent<SpriteRenderer>();
            originalHidden = bodyArt && bodyArt.forceRenderingOff;
            Kind = type;
            speed = 1;
            cycle = volley = stolen = 0;
            next = Time.time + 1.3f;
            strike = fieldEnd = revealUntil = 0;
            revealed = masked = false;
            prey = null;
            enabled = true;
            var shape = type switch
            {
                Foe.Runner => WorldSignal.Mark.Arrow,
                Foe.Thief or Foe.Leech => WorldSignal.Mark.Fangs,
                Foe.Sentry => WorldSignal.Mark.Shield,
                Foe.Bomber or Foe.Shard => WorldSignal.Mark.Target,
                Foe.Stalker or Foe.Prowler or Foe.Mimic => WorldSignal.Mark.Eye,
                Foe.Champion => WorldSignal.Mark.Star,
                Foe.Splitter or Foe.Parasite => WorldSignal.Mark.Tooth,
                _ => WorldSignal.Mark.Core
            };
            Color tint = type switch
            {
                Foe.Runner or Foe.Bomber => new Color(1, .48f, .18f),
                Foe.Thief or Foe.Sentry => new Color(.22f, .93f, 1),
                Foe.Splitter or Foe.Leech => new Color(.6f, 1, .36f),
                _ => new Color(1, .34f, .76f)
            };
            if (Elite || type == Foe.Champion) tint = new Color(1, .8f, .21f);
            crest = run.Signals.Draw(shape, tint, type == Foe.Champion ? 1.08f : .82f, transform.position);
            crest.enabled = false;
            if (type == Foe.Sentry || type == Foe.Bomber)
            {
                // A shield and a spiked fuse remain distinct even when the crowd overlaps the badges.
                mantle = run.Signals.Draw(type == Foe.Sentry ? WorldSignal.Mark.Guard : WorldSignal.Mark.Star,
                    tint, type == Foe.Sentry ? 1.85f : 1.62f, transform.position, -20000);
                mantle.enabled = false;
            }
        }

        internal void Died()
        {
            if (!enabled || !run || run.IsResolved) return;
            if (stolen > 0) BlueCrystalPickup.Spawn(transform.position, stolen);
            if (Kind == Foe.Splitter) run.SpawnSplit(transform.position);
            enabled = false;
        }

        internal static float Mitigate(EnemyHealth victim, float damage)
        {
            if (victim.IsCampaignFlashStunned) return damage;
            if (victim.Variant && victim.Variant.enabled) victim.Variant.revealed = true;
            var active = CampaignMissionRuntime.Active;
            if (!active || active.Planet?.id != "nivora") return damage;
            foreach (var guard in active.Sentries)
                if (guard && guard.enabled && guard.health != victim && guard.health.currentHealth > 0 &&
                    !guard.health.IsCampaignFlashStunned && (guard.transform.position - victim.transform.position).sqrMagnitude < 10.24f)
                    return damage * .55f;
            return damage;
        }

        internal Vector2 Steer(Vector2 desired)
        {
            if (!enabled || !body) return desired;
            if (Kind == Foe.Thief && prey && prey.Loose)
                return ((Vector2)prey.transform.position - body.position).normalized;
            if ((Kind is Foe.Stalker or Foe.Prowler or Foe.Runner || (Kind == Foe.Mimic && revealed)) &&
                (Hero - body.position).sqrMagnitude < 36)
                return (Hero - body.position).normalized;
            return desired;
        }

        private void Update()
        {
            if (!run || run.IsResolved || !health || health.currentHealth <= 0 || !run.SpawnPlayer)
            {
                enabled = false;
                return;
            }
            if (Time.timeScale <= 0 || !run.FurnaceReady) return;
            Vector2 p = transform.position;
            float dist = (Hero - p).magnitude, radius = (Origin - p).magnitude;
            bool lit = radius < run.TowerLight.Radius, visible = radius < run.EnemySpawnBoundary || dist < 3;
            speed = Elite && lit ? 1.23f : 1;
            crest.transform.position = p + Vector2.up * (Kind == Foe.Champion ? 2.1f : 1.27f);
            crest.enabled = visible;
            if (mantle)
            {
                mantle.enabled = visible && !health.IsCampaignFlashStunned;
                mantle.transform.position = p;
                mantle.transform.rotation = Quaternion.Euler(0, 0, Time.time * 50);
            }
            if (health.IsCampaignFlashStunned)
            {
                revealUntil = Time.time + 2f;
                revealed = true;
                Conceal(false);
                if (field) field.enabled = false;
                CancelAttack();
                next = Time.time + 1;
                return;
            }
            if (Time.time < strike)
            {
                speed = .04f;
                float progress = Mathf.Clamp01(1 - (strike - Time.time) / (warning ? .75f : 1.45f));
                crest.transform.localScale = Vector3.one * (.85f + progress * .43f);
                if (warning) warning.transform.position = p + aim * (1 + progress * 1.6f);
                for (int i = 0; i < volley; i++)
                {
                    charges[i].transform.localScale = Vector3.one * (progress * 2.8f);
                    charges[i].color = new Color(1, .08f, .05f, .15f + progress * .37f);
                }
                return;
            }
            if (strike > 0) Impact(p);
            switch (Kind)
            {
                case Foe.Sentry:
                    Field(p, 6.4f, new Color(.08f, .68f, 1, .73f), visible, WorldSignal.Mark.Guard);
                    break;
                case Foe.Stalker:
                    Conceal(!lit && dist > 2.25f && Time.time > revealUntil);
                    crest.enabled = visible && !masked;
                    break;
                case Foe.Prowler:
                    // The silhouette reappears and stays fixed before the lunge.
                    if (Time.time >= next && dist < 7.5f && visible)
                    {
                        Conceal(false);
                        crest.enabled = true;
                        Telegraph(p);
                        revealUntil = strike + 1.3f;
                    }
                    else
                    {
                        Conceal(!lit && dist > 2.5f && Time.time > revealUntil);
                        crest.enabled = visible && !masked;
                    }
                    break;
                case Foe.Mimic:
                    if (dist < 2.7f || radius < 3f) revealed = true;
                    if (!revealed && lit && run.Planet.resourceCacheSprite)
                    {
                        Conceal(true);
                        speed = 0;
                        crest.enabled = false;
                        Field(p, 1, Color.white, true);
                        field.sprite = run.Planet.resourceCacheSprite;
                    }
                    else
                    {
                        Conceal(false);
                        if (field) field.enabled = false;
                        if (revealed) speed *= 1.52f;
                    }
                    break;
                case Foe.Thief:
                    if (Time.time >= next)
                    {
                        next = Time.time + .7f;
                        prey = null;
                        float nearest = 20;
                        foreach (var drop in FindObjectsByType<BlueCrystalPickup>(FindObjectsSortMode.None))
                        {
                            if (!drop.Loose) continue;
                            float d = ((Vector2)drop.transform.position - p).sqrMagnitude;
                            if (d >= nearest) continue;
                            prey = drop; nearest = d;
                        }
                    }
                    if (prey && prey.Loose && ((Vector2)prey.transform.position - p).sqrMagnitude < .65f)
                    {
                        stolen += prey.Steal();
                        prey = null;
                    }
                    break;
                case Foe.Leech:
                case Foe.Parasite:
                    bool drain = Kind == Foe.Leech;
                    if (radius < (drain ? 4f : 1.65f))
                    {
                        speed = 0;
                        Field(p, 2, new Color(.78f, 1, .25f, .72f), true);
                        if (Time.time >= next)
                        {
                            if (drain)
                            {
                                var light = run.TowerLight;
                                if (light.Radius < run.Planet.missionTargetRadius)
                                    light.Radius = Mathf.Max(run.Planet.initialLightRadius, light.Radius - .28f);
                            }
                            else run.Infest();
                            next = Time.time + (drain ? 4 : 3);
                        }
                    }
                    else if (field) field.enabled = false;
                    break;
                case Foe.Eclipse:
                    if (lit && Time.time >= next)
                    {
                        fieldEnd = Time.time + 4.5f;
                        next = Time.time + 8;
                        Field(p, 5, new Color(.12f, .05f, .23f, .74f), true, WorldSignal.Mark.Mist);
                    }
                    if (field) field.enabled = Time.time < fieldEnd;
                    break;
                case Foe.Runner:
                case Foe.Shard:
                case Foe.Bomber:
                case Foe.Champion:
                    if (Time.time >= next && (dist < (Kind == Foe.Runner ? 6 : 12) || Kind == Foe.Champion && visible))
                        Telegraph(p);
                    break;
            }
        }

        private void Conceal(bool hide)
        {
            if (bodyArt) bodyArt.forceRenderingOff = originalHidden || hide;
            masked = hide;
        }

        private void Field(Vector2 p, float size, Color tint, bool show, WorldSignal.Mark shape = WorldSignal.Mark.Ripple)
        {
            if (!field) field = run.Signals.Draw(shape, tint, size, p);
            field.enabled = show;
            field.transform.position = p;
        }

        // Ground tells are fixed at the beginning of the wind-up. A dodge or a Flash is always possible.
        private void Telegraph(Vector2 p)
        {
            bool boss = Kind == Foe.Champion;
            bool rush = Kind is Foe.Runner or Foe.Prowler || boss && run.Planet.id == "velaria";
            aim = (Hero - p).normalized;
            strike = Time.time + (rush ? .75f : 1.45f);
            next = strike + (boss ? 3.5f : 5);
            cycle++;
            if (rush)
            {
                warning = run.Signals.Draw(WorldSignal.Mark.Arrow, new Color(1, .54f, .15f), 1.6f, p + aim);
                warning.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
                return;
            }
            int count = boss ? (health.currentHealth < health.maxHealth * .5f ? 5 : 3) : Kind == Foe.Shard ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                float along = (i % 2 == 0 ? -1 : 1) * ((i + 1) / 2) * 2.25f;
                Vector2 q = Kind == Foe.Shard ? Hero + aim * along : !boss ? Hero : run.Planet.id switch
                {
                    "nivora" => Hero + Vector2.Perpendicular(aim) * along,
                    "marevia" => Hero + aim * along,
                    "asterim" => Hero + (i == 0 ? Vector2.zero : new Vector2(Mathf.Cos(i * 2), Mathf.Sin(i * 2)) * 3.4f),
                    "dorsalia" => Hero + (i == 0 ? Vector2.zero : Vector2.Lerp(Origin - Hero, Vector2.zero, i / (float)count)),
                    _ => Hero + Vector2.Perpendicular(aim) * along + aim * (i % 2 == 1 ? 1.45f : 0)
                };
                charges[volley] = run.Signals.Draw(WorldSignal.Mark.Charge, Color.clear, .1f, q, 30999);
                shots[volley++] = run.Signals.Draw(WorldSignal.Mark.Warning, new Color(1, .18f, .17f), 2.8f, q);
            }
        }

        private void Impact(Vector2 p)
        {
            if (warning && body) health.ApplyCampaignKnockback(aim, Kind == Foe.Champion ? 24 : 18, .32f);
            for (int i = 0; i < volley; i++)
                if (shots[i] && (Hero - (Vector2)shots[i].transform.position).sqrMagnitude < 1.96f)
                {
                    run.RepelExplorer(shots[i].transform.position);
                    break;
                }
            if (Kind == Foe.Champion)
            {
                if (run.Planet.id == "marevia" && cycle % 2 == 0) run.SpawnSplit(p);
                if (run.Planet.id == "dorsalia" && health.CanHeal()) health.Heal(health.maxHealth * .025f);
                if (run.Planet.id == "varkora")
                {
                    Field(Hero, 6, new Color(.09f, .04f, .22f, .65f), true, WorldSignal.Mark.Mist);
                    if (field) Destroy(field.gameObject, 2.5f);
                }
            }
            CancelAttack();
        }
        private void CancelAttack()
        {
            if (warning) Destroy(warning.gameObject);
            if (crest) crest.transform.localScale = Vector3.one * (Kind == Foe.Champion ? 1.08f : .82f);
            for (int i = 0; i < volley; i++)
            {
                if (shots[i]) Destroy(shots[i].gameObject);
                if (charges[i]) Destroy(charges[i].gameObject);
            }
            volley = 0; strike = 0;
        }

        private void ResetLook()
        {
            CancelAttack();
            if (masked) Conceal(false);
            if (crest) Destroy(crest.gameObject);
            if (mantle) Destroy(mantle.gameObject);
            if (field) Destroy(field.gameObject);
            if (run) run.Sentries.Remove(this);
            crest = field = null;
            speed = 1;
        }
        private void OnDisable() => ResetLook();
    }
}
