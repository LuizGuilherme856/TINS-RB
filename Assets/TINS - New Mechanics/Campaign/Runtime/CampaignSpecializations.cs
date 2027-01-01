using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using E = TINS.Campaign.CampaignSkillEffectType;

namespace TINS.Campaign
{
    public sealed partial class CampaignMissionRuntime
    {
        private float pulseAt, healAt;
        private static readonly Color Cold = new(.25f, .94f, 1f);
        private static readonly Color Warm = new(1f, .61f, .21f);
        internal bool Has(E effect) => SkillEffect(effect).x > 0f;
        internal float FireInterval => HasUpgrade(MissionUpgradeEffect.Overdrive) ? 1f / (1f + UpgradeSettings.fireRateBonusPercent * .01f) : 1f;

        internal void FlashOnKill(EnemyHealth source)
        {
            if (resolved || !source.IsCampaignFlashStunned || !Has(E.ChainFlash)) return;
            Pulse(source.transform.position, 3.3f, Cold, 0, 1f);
        }

        internal void OnSoulArrival(int total)
        {
            ChargeSoulShield();
            if (resolved || !Has(E.SoulBurst) || !tower) return;
            if (total % 4 == 0) Pulse(tower.transform.position, 4.3f, Cold, .3f, 0);
        }

        private void ProtectCore()
        {
            if (!tower || tower.currentLife <= 0 || Time.timeScale <= 0) return;
            if (pulseAt == 0) { pulseAt = Time.time + 9; healAt = Time.time + 30; }
            if (Time.time >= pulseAt)
            {
                pulseAt = Time.time + 9;
                Pulse(DefenseCore.position, 5.2f, Cold, .16f, .9f);
            }
            if (Time.time >= healAt)
            {
                healAt = Time.time + 30;
                if (tower.currentLife < tower.maxLife)
                {
                    tower.currentLife++;
                    CampaignAudio.TowerHealed();
                }
            }
        }

        internal void Pulse(Vector2 point, float reach, Color tint, float fraction, float stun)
        {
            if (!Signals || resolved) return;
            StartCoroutine(Ring(point, reach, tint));
            using (SnapshotTargets(out var targets))
            foreach (var enemy in targets)
            {
                if (!enemy || enemy.currentHealth <= 0 || ((Vector2)enemy.transform.position - point).sqrMagnitude > reach * reach) continue;
                if (stun > 0) enemy.ApplyCampaignFlashStun(stun);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
                using var origin = new DamageOrigin(fraction == .3f ? "SoulBurst" : fraction == .16f ? "Sanctuary" : "SolarFlare");
#endif
                if (fraction > 0) enemy.ApplyHealthDamage(enemy.maxHealth * fraction * (enemy.IsCampaignElite ? .25f : 1), false);
            }
        }

        internal void FlashBurst(Vector2 point, bool perfect)
        {
            if (!Signals || resolved) return;
            StartCoroutine(Ring(point, perfect ? 1.35f : 2.8f, perfect ? Color.white : Warm));
            StartCoroutine(Ring(point, perfect ? .92f : 1.85f, new Color(1f, .88f, .28f)));
            if (!perfect) CampaignAudio.Play(CampaignSound.Repulsion, .4f, pitch: 1.17f);
        }

        private IEnumerator Ring(Vector2 point, float reach, Color tint)
        {
            var ring = Signals.Draw(WorldSignal.Mark.Ripple, tint, 1, point);
            for (float t = 0; ring && t < 1; t += Time.deltaTime * 3f)
            {
                ring.transform.localScale = Vector3.one * (2 * reach * (1 - (1 - t) * (1 - t)));
                tint.a = .75f * (1 - t);
                ring.color = tint;
                yield return null;
            }
            if (ring) Destroy(ring.gameObject);
        }

        // Owned by this flight. Pool returns unregister immediately. Effects that deal
        // damage during traversal need a snapshot because a kill can synchronously despawn.
        private readonly HashSet<EnemyHealth> activeTargets = new();
        internal void RegisterTarget(EnemyHealth enemy) => activeTargets.Add(enemy);
        internal void UnregisterTarget(EnemyHealth enemy) => activeTargets.Remove(enemy);

        private PooledObject<List<EnemyHealth>>
            SnapshotTargets(out List<EnemyHealth> targets)
        {
            var lease = ListPool<EnemyHealth>.Get(out targets);
            targets.AddRange(activeTargets);
            return lease;
        }

        private int? obstacleMask;

        internal void Deflect(EnemyHealth source, Vector2 momentum, float damage)
        {
            bool pierce = Has(E.RailShot), bounce = HasUpgrade(MissionUpgradeEffect.Ricochet);
            if (resolved || !source || !(pierce || bounce) || damage <= 0 || !Signals) return;
            Vector2 p = source.transform.position;
            Vector2 direction = momentum.normalized;
            // A nearby side target must never steal the permanent skill's forward shot.
            EnemyHealth through = null, first = null, second = null;
            float line = 36f, near = 36f, next = 36f;
            int obstacles = obstacleMask ??= LayerMask.GetMask("Obstacle");
            foreach (var enemy in activeTargets)
            {
                if (!enemy || enemy == source || enemy.currentHealth <= 0) continue;
                Vector2 d = (Vector2)enemy.transform.position - p;
                float distance = d.sqrMagnitude;
                bool forward = pierce && distance < line && Vector2.Dot(direction, d.normalized) >= .94f;
                if (distance < .00001f || (!forward && (!bounce || distance >= next))) continue;
                if (Physics2D.Linecast(p, enemy.transform.position, obstacles)) continue;
                if (forward) { line = distance; through = enemy; }
                if (!bounce || distance >= next) continue;
                if (distance < near)
                {
                    second = first;
                    next = near;
                    first = enemy;
                    near = distance;
                }
                else { second = enemy; next = distance; }
            }
            if (through) Strike(through, true);
            var ricochet = first == through ? second : first;
            if (ricochet && ricochet.currentHealth > 0) Strike(ricochet, false);

            void Strike(EnemyHealth target, bool straight)
            {
                Vector2 q = target.transform.position;
                var trace = Signals.Draw(WorldSignal.Mark.Blade, straight ? Cold : Warm, 1, (q + p) * .5f);
                trace.transform.localScale = new Vector3((q - p).magnitude, .14f, 1);
                trace.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg);
                Destroy(trace.gameObject, .21f);
                if (!straight)
                {
                    StartCoroutine(Ring(q, .72f, Warm));
                    CampaignAudio.Play(CampaignSound.Critical, .18f, .04f, .14f, pitch: 1.26f);
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
                using var origin = new DamageOrigin(straight ? "RailShot" : "Ricochet");
#endif
                target.ApplyHealthDamage(damage * (straight ? CampaignBalance.Current.railDamage : UpgradeSettings.ricochetDamage), false);
            }
        }

        private IEnumerator DashTrail()
        {
            playerHealth.SetInvulnerableTime(.32f);
            var gun = playerHealth.GetComponentInChildren<GunManager>();
            if (gun && gun.gunData)
            {
                int capacity = gun.gunData.GetMaxAmmoOnClip(true);
                gun.Ammo.SetRounds(Mathf.Min(capacity, gun.Ammo.Rounds + Mathf.Max(1, Mathf.CeilToInt(capacity * .3f))));
            }
            var points = new List<Vector2>();
            var hurt = new HashSet<EnemyHealth>();
            float until = Time.time + 1.45f;
            while (Time.time < until && !resolved && playerHealth)
            {
                if (until - Time.time > 1.09f)
                {
                    Vector2 p = playerHealth.transform.position;
                    points.Add(p);
                    var fire = Signals.Draw(WorldSignal.Mark.Star, Warm, 1.08f, p);
                    Destroy(fire.gameObject, until - Time.time);
                }
                using (SnapshotTargets(out var targets))
                foreach (var enemy in targets)
                {
                    if (!enemy || enemy.currentHealth <= 0 || hurt.Contains(enemy)) continue;
                    foreach (var p in points)
                    {
                        if (((Vector2)enemy.transform.position - p).sqrMagnitude > 1.44f) continue;
                        hurt.Add(enemy);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
                        using var origin = new DamageOrigin("SolarWake");
#endif
                        enemy.ApplyHealthDamage(enemy.maxHealth * (enemy.IsCampaignElite ? .11f : .55f), false);
                        break;
                    }
                }
                yield return new WaitForSeconds(.06f);
            }
        }
    }
}
