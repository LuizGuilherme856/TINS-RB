using System.Collections.Generic;
using UnityEngine;
using U = TINS.Campaign.MissionUpgradeEffect;

namespace TINS.Campaign
{
    public sealed partial class CampaignMissionRuntime
    {
        internal MissionUpgradeCatalog UpgradeSettings => bonuses.Settings;
        private readonly HashSet<U> upgrades = new();
        private int forgeKills;
        private float shieldUntil, nextBlade, nextPurge, nextVortex;
        private bool emberSpent;
        private TowerController UpgradeCore => Field?.OnlineCore ?? tower;

        internal bool HasUpgrade(U effect) => !resolved && upgrades.Contains(effect);

        private void ApplyMissionBonus(U effect)
        {
            if (resolved || !upgrades.Add(effect)) return;
            bonusesChosen++;
            if (effect == U.Razor) nextBlade = Time.time + UpgradeSettings.bladeInterval;
        }

        private void ClearUpgrades()
        {
            upgrades.Clear();
            forgeKills = 0;
            emberSpent = false;
            shieldUntil = nextBlade = nextPurge = nextVortex = 0f;
        }

        internal Vector3 UpgradeDestination(UpgradeTarget target)
        {
            if (target == UpgradeTarget.Furnace && UpgradeCore)
            {
                var visual = UpgradeCore.GetComponentInChildren<FurnaceVisual>();
                return visual ? visual.Mouth : UpgradeCore.transform.position;
            }
            var actor = Duo && !playerHealth.IsAlive() && Duo.Guest ? Duo.Guest : playerHealth;
            return actor.TryGetComponent<Collider2D>(out var body) && body.enabled
                ? body.bounds.center : actor.transform.position;
        }

        internal void ChargeSoulShield()
        {
            if (!HasUpgrade(U.SoulShield)) return;
            shieldUntil = Time.time + UpgradeSettings.shieldSeconds;
        }

        internal bool AbsorbUpgradeHit(TowerController core, int damage)
        {
            if (resolved || !core || upgrades.Count == 0 || core != UpgradeCore) return false;
            if (Time.time >= shieldUntil)
            {
                if (emberSpent || !HasUpgrade(U.LastEmber) || damage < core.currentLife) return false;
                emberSpent = true;
            }
            if (Signals) StartCoroutine(Ring(core.transform.position, 2f, Cold));
            return true;
        }

        internal void UpgradeRetaliation(TowerController core)
        {
            if (core != UpgradeCore || !HasUpgrade(U.Backdraft) || core.currentLife <= 0) return;
            DisplaceEnemies(core.transform.position, UpgradeSettings.repulsionRadius, UpgradeSettings.repulsionForce);
        }

        private void DisplaceEnemies(Vector2 center, float radius, float impulse)
        {
            if (Signals) StartCoroutine(Ring(center, radius, impulse > 0 ? Warm : Cold));
            using (SnapshotTargets(out var targets))
            foreach (var enemy in targets)
            {
                if (!enemy || enemy.currentHealth <= 0) continue;
                Vector2 delta = (Vector2)enemy.transform.position - center;
                if (delta.sqrMagnitude > radius * radius || delta.sqrMagnitude < .0001f) continue;
                enemy.ApplyCampaignKnockback(delta * Mathf.Sign(impulse), Mathf.Abs(impulse), .24f);
            }
        }

        private void UpgradeKill(EnemyHealth enemy)
        {
            if (upgrades.Count == 0 || !enemy) return;
            var core = UpgradeCore;
            if (!core || core.currentLife <= 0) return;
            if (HasUpgrade(U.Reforge) && ++forgeKills >= UpgradeSettings.killsPerRepair)
            {
                forgeKills = 0;
                if (core.currentLife < core.maxLife)
                {
                    core.currentLife++;
                    CampaignAudio.TowerHealed();
                }
            }
            if (HasUpgrade(U.Vortex) && Time.time >= nextVortex &&
                (enemy.transform.position - core.transform.position).sqrMagnitude <= UpgradeSettings.vortexTriggerRadius * UpgradeSettings.vortexTriggerRadius)
            {
                nextVortex = Time.time + UpgradeSettings.vortexCooldown;
                DisplaceEnemies(enemy.transform.position, UpgradeSettings.vortexPullRadius, -UpgradeSettings.vortexForce);
            }
            if (HasUpgrade(U.SolarFlare) && enemy.IsCampaignElite)
                Pulse(core.transform.position, UpgradeSettings.flareRadius, Warm, .65f, 0);
        }

        private void TickFurnaceUpgrades()
        {
            bool blade = HasUpgrade(U.Razor) && Time.time >= nextBlade;
            bool purge = HasUpgrade(U.Purge) && Time.time >= nextPurge;
            if (!blade && !purge) return;
            var core = UpgradeCore;
            if (!core || core.currentLife <= 0) return;
            if (blade) nextBlade = Time.time + .25f;
            if (purge) nextPurge = Time.time + .25f;
            Vector2 origin = core.transform.position;
            EnemyHealth closest = null;
            float best = UpgradeSettings.bladeRadius * UpgradeSettings.bladeRadius;
            using (SnapshotTargets(out var targets))
            foreach (var enemy in targets)
            {
                if (!enemy || enemy.currentHealth <= 0) continue;
                float distance = ((Vector2)enemy.transform.position - origin).sqrMagnitude;
                if (purge && distance <= UpgradeSettings.executeRadius * UpgradeSettings.executeRadius && !enemy.IsCampaignElite && enemy is not BossHealth &&
                    enemy.currentHealth <= enemy.maxHealth * (UpgradeSettings.executePercent * .01f))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
                    using var purgeSource = new DamageOrigin("Purge");
#endif
                    enemy.ApplyHealthDamage(enemy.maxHealth, false);
                    continue;
                }
                if (!blade || distance > best) continue;
                best = distance;
                closest = enemy;
            }
            if (!closest || closest.currentHealth <= 0) return;
            nextBlade = Time.time + UpgradeSettings.bladeInterval;
            Vector2 end = closest.transform.position;
            if (Signals)
            {
                var edge = Signals.Draw(WorldSignal.Mark.Blade, Cold, 1f, (origin + end) * .5f);
                edge.transform.localScale = new Vector3(Mathf.Sqrt(best), .18f, 1f);
                edge.transform.rotation = Quaternion.FromToRotation(Vector3.right, end - origin);
                Destroy(edge.gameObject, .22f);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            using var razor = new DamageOrigin("Razor");
#endif
            closest.ApplyHealthDamage(closest.maxHealth * (closest.IsCampaignElite ? UpgradeSettings.eliteBladeHealthFraction : UpgradeSettings.bladeHealthFraction), false);
        }
    }
}
