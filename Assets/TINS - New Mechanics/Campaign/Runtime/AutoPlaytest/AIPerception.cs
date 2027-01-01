#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using UnityEngine;
using System.Collections.Generic;

namespace TINS.Campaign
{
    internal struct Contact
    {
        internal Vector2 position, velocity;
        internal float distance, harm, priority;
        internal bool missile, charging, elite, imminent;
        internal int id;
    }

    // Frozen values only. Never carry a Transform across the reaction delay.
    internal sealed class Observation
    {
        internal readonly Contact[] threats = new Contact[64];
        internal int count, near, occupied, carried, coreHP, charges, rounds;
        internal float time, ready, nearest, range, muzzleSpeed, health, light, load, collectionDistance;
        internal Vector2 origin, objective, defend, pickup, warning;
        internal bool collect, interact, escort, sanctuary, sacrifice, exposed, collectNeeded, flash, perfect,
            escape, burst, danger, search, boss, reload, delivering, extracting;
        internal int focusId;
        internal bool checking, optional;
        internal float marker, goalMarker, markerSpeed;
        internal Vector2 loot;
        internal Vector2 focus;
        internal bool target, defending;
    }

    internal sealed class AIPerception
    {
        internal static readonly int Walls = LayerMask.GetMask("Obstacle", "ClosedDoor", "cliff Obstacle", "Table");
        private readonly CampaignMissionRuntime mission;
        private float previousMarker,lastTiming,checkSince=-1,retryAfter;
        private bool Visible(Vector2 p,Vector2 core,SurfaceField field)
        {
            if (field==null || field.LightCount==0) return Vector2.Distance(p,core)<=mission.LitBoundary;
            for(int i=0;i<field.LightCount;i++)
            {
                var light=field.Lights[i];
                if(Vector2.Distance(p,new Vector2(light.x,light.y))<=light.z+light.w)return true;
            }
            return false;
        }
        private readonly PilotTuning tuning;
        private readonly Health life;
        private readonly BeamMeleeUsesManager flash;
        private readonly GunManager gun;
        private readonly Camera camera;
        private readonly Collider2D[] overlaps = new Collider2D[256];
        private readonly HashSet<EnemyHealth> visited = new();
        private readonly int enemyBullet = LayerMask.NameToLayer("EnemyBullet");
        private readonly ContactFilter2D filter = new() { useTriggers = true };
        private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
        private readonly ContactFilter2D walls = new() { useTriggers = false, useLayerMask = true, layerMask = Walls };
        private float initialHP;
        internal bool Blocked(Vector2 a, Vector2 b) => Physics2D.Linecast(a,b,walls,hits)>0;

        internal AIPerception(CampaignMissionRuntime run, PilotTuning config)
        {
            mission = run;
            tuning = config;
            camera = Camera.main;
            life = run.SpawnPlayer.GetComponent<Health>();
            initialHP = Mathf.Max(1, life.GetCurrentHealth());
            flash = run.SpawnPlayer.GetComponent<BeamMeleeUsesManager>();
            gun = run.SpawnPlayer.GetComponentInChildren<GunManager>();
        }

        private bool OnScreen(Vector2 p)
        {
            if (!camera) return false;
            Vector3 screen = camera.WorldToViewportPoint(p);
            return screen.z > 0 && screen.x >= 0 && screen.x <= 1 && screen.y >= 0 && screen.y <= 1;
        }

        internal void Sense(Observation o, float now, Vector2 gaze)
        {
            o.time = now;
            o.origin = mission.SpawnPlayer.position;
            o.health = Mathf.Clamp01(life.GetCurrentHealth() / initialHP);
            var field = mission.Field;
            var trail = field?.Trail;
            var sun = mission.Task?.Sun;
            o.defend = mission.DefenseCore.position;
            o.objective = field?.DeliveryMarker(o.origin) ?? o.defend;
            o.coreHP = trail != null ? trail.Pack.currentLife : mission.CoreLife;
            o.carried = mission.CarriedSouls;
            o.delivering = mission.Delivering;
            o.light = mission.ObjectiveProgress;
            o.sacrifice = mission.Heart;
            o.exposed = o.sacrifice && mission.Heart.Vulnerable;
            o.escort = mission.Task?.Kind == Contract.Escort;
            o.sanctuary = trail != null;
            o.search = sun?.Searching == true;
            o.interact = trail?.Lit == TorchTrail.Count;
            if (sun?.VisibleWeakSpot is Vector2 weak) { o.objective = weak; o.interact = true; }
            o.extracting = mission.AwaitingExtraction;
            if (o.extracting) { o.objective = o.origin + mission.OffsetToExtraction; o.interact = true; }
            o.collectNeeded = !o.interact && !o.sacrifice && !o.search && o.light < .999f;
            var timing=mission.TimingBar;
            bool active=timing && timing.isActiveAndEnabled && timing.IsRunning;
            if(active && checkSince<0) checkSince=now;
            bool expired=active && now-checkSince>=tuning.optionalTimeLimit;
            // Drop an unfinished interaction, or give a failed cache some space before trying again.
            if(checkSince>=0 && (!active || expired))
            {
                retryAfter=now+tuning.retryOptionalAfter;
                if(!active)checkSince=-1;
            }
            o.checking=active && !expired;
            o.marker=o.checking?timing.CurrentMarkerPosition:0;
            o.goalMarker=o.checking?timing.CurrentTargetPosition:0;
            o.markerSpeed=previousMarker>0 && o.marker>previousMarker?(o.marker-previousMarker)/Mathf.Max(.01f,now-lastTiming):0;
            previousMarker=o.marker;lastTiming=now;
            var loot=mission.NearbyLoot(o.origin);
            o.optional=now>=retryAfter && loot.HasValue && OnScreen(loot.Value) && !Blocked(o.origin,loot.Value);
            o.loot=loot??o.origin;
            o.danger = sun?.Warning != null;
            o.warning = sun?.Warning ?? Vector2.zero;
            o.charges = flash ? flash.UsesRemaining : 0;
            o.flash = flash && flash.isActiveAndEnabled && (mission.Profile.HasFlash || sun != null);
            o.perfect = o.flash && flash.IsPerfectRechargeWindow;
            var weapon = gun ? gun.gunData : null;
            o.rounds = weapon ? gun.Ammo.Rounds : 0;
            o.reload = weapon && o.rounds < weapon.GetMaxAmmoOnClip() * .25f;
            o.muzzleSpeed = weapon ? Mathf.Max(1,weapon.bulletSpeed) : 1;
            o.range = weapon ? Mathf.Min(tuning.sight, o.muzzleSpeed * weapon.bulletLifeTime) : 0;
            o.count = o.near = o.occupied = 0;
            o.collect = o.boss = o.target = o.defending = false;
            o.collectionDistance = o.nearest = float.PositiveInfinity;
            o.burst = mission.SkillEffect(CampaignSkillEffectType.ScatterShot).x > 0;
            int directions = 0;
            visited.Clear();
            int total = Physics2D.OverlapCircle(o.origin,tuning.sight,filter,overlaps);
            for (int i = 0; i < total; i++)
            {
                var c = overlaps[i];
                if (!c || !c.enabled) continue;
                var rb = c.attachedRigidbody;
                Vector2 p = rb ? rb.position : (Vector2)c.transform.position;
                Vector2 v = p - o.origin;
                float d = v.magnitude;
                if (d > tuning.sight || !OnScreen(p)) continue;
                if (d > 3 && Vector2.Dot(gaze,v.normalized) < -tuning.peripheralAwareness) continue;
                if (c.TryGetComponent<BlueCrystalPickup>(out var soul))
                {
                    if (soul.Loose && d < o.collectionDistance && !Blocked(o.origin,p))
                    {
                        o.collect = true;
                        o.collectionDistance = d;
                        o.pickup = p;
                    }
                    continue;
                }
                bool projectile = c.gameObject.layer == enemyBullet;
                EnemyHealth enemy = null;
                if (!projectile)
                {
                    if (!rb || !rb.TryGetComponent(out enemy) || !visited.Add(enemy) || enemy.currentHealth <= 0) continue;
                    if (!Visible(p,o.defend,field)) continue;
                }
                if (Blocked(o.origin,p)) continue;
                bool elite = enemy && enemy.IsCampaignElite;
                bool strike = enemy && enemy.TryGetComponent<EnemyTowerAttack>(out var attack) && attack.WindingUp;
                var threat = new Contact
                {
                    id = rb ? rb.GetInstanceID() : c.GetInstanceID(), position = p, velocity = rb ? rb.linearVelocity : Vector2.zero,
                    missile = projectile, distance = d, charging = strike, elite = elite,
                    harm = enemy && enemy.enemyData ? Mathf.Max(1,enemy.enemyData.attackDamage) : 1
                };
                float coreDistance = Vector2.Distance(p,o.defend);
                threat.priority = (projectile ? 3 : strike ? 5 : elite ? 1.5f : 0) + 3/(.6f + d) +
                    (o.sanctuary ? 0 : (o.sacrifice && rb ? 2 + Mathf.Min(3,rb.mass / 5) : 2) / (.5f + coreDistance));
                if(enemy && weapon && !o.sanctuary && !o.sacrifice && !o.extracting && d<=o.range &&
                    !enemy.IsCampaignFlashStunned && !enemy.IsCampaignRepelled)
                {
                    float closing=Vector2.Dot(threat.velocity,(o.defend-p).normalized);
                    float eta=Mathf.Max(0,coreDistance-2f)/Mathf.Max(.1f,closing);
                    threat.imminent=strike || coreDistance<=2f || (closing>0 && eta<.7f);
                    if(threat.imminent)
                    {
                        float shots=enemy.currentHealth/Mathf.Max(.01f,weapon.GetDamage(true));
                        // An incoming light enemy can often be eliminated before a tank takes another hit.
                        float finish=shots<=2 ? 4f : 1f/Mathf.Max(1f,shots);
                        threat.priority+=tuning.anticipation*(3f+finish+(strike ? 1f : 1f-Mathf.Clamp01(eta/.7f)));
                    }
                }
                int j = o.count;
                if (j >= tuning.attention && threat.priority <= o.threats[j-1].priority) continue;
                if (j < tuning.attention) o.count++; else j--;
                while (j > 0 && o.threats[j-1].priority < threat.priority) { o.threats[j] = o.threats[j-1]; j--; }
                o.threats[j] = threat;
            }
            for (int i=0;i<o.count;i++)
            {
                var c = o.threats[i];
                if (c.missile) continue;
                o.boss |= c.elite;
                o.nearest = Mathf.Min(c.distance,o.nearest);
                if (c.distance > tuning.spacing + 1) continue;
                o.near++;
                var v = c.position - o.origin;
                int octant = Mathf.RoundToInt(Mathf.Atan2(v.y,v.x) * (4/Mathf.PI)) & 7;
                if ((directions & (1<<octant)) == 0) { directions |= 1<<octant; o.occupied++; }
            }
            o.load = Mathf.Clamp01(o.near / 6f + o.occupied / 8f);
            o.escape = o.occupied >= 3 || o.nearest < 1.35f || o.danger && Vector2.Distance(o.warning,o.origin)<2.2f;
        }
    }
}
#endif
