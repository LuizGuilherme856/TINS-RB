using System.Collections;
using TMPro;
using UnityEngine;
using Mark = TINS.Campaign.WorldSignal.Mark;

namespace TINS.Campaign
{
    internal sealed class SacrificeHeart : MonoBehaviour
    {
        private CampaignMissionRuntime run;
        private SacrificeData data;
        private SacrificeHud hud;
        private SpriteRenderer organ, shield, target, wave;
        private CircleCollider2D hitbox;
        private float health, remaining, beatPhase, hitFlash, fedFlash, blockedFlash;
        private int offerings, segmentsLeft;
        private bool open;

        internal float LightRadius => data.lightRadius;
        internal float Life => health / data.health;
        internal float Birth => (float)offerings / data.birthLimit;
        internal bool HeavyFed { get; private set; }
        internal bool Born => offerings >= data.birthLimit;
        internal bool Destroyed => health <= 0;
        // Never reach the spawner's purification cutoff. The horde continues until either side wins.
        internal float Pressure => .96f * Mathf.Clamp01(run.Elapsed / data.rampSeconds);
        private bool Running => !run.IsResolved && !Born && !Destroyed && !CampaignMissionVignette.IsLoading &&
            Time.timeScale > 0 && !run.ChoosingBonus && !run.BossIntroduction.Frozen;
        internal bool Vulnerable => open && Running;

        internal static SacrificeHeart Create(CampaignMissionRuntime owner, TMP_Text anchor)
        {
            var go = new GameObject("Coração da entidade");
            go.transform.SetParent(owner.transform, false);
            go.transform.position = owner.DefenseCore.position;
            go.layer = LayerMask.NameToLayer("OnlyTouchBullet");
            var heart = go.AddComponent<SacrificeHeart>();
            heart.Initialize(owner, anchor);
            return heart;
        }

        private void Initialize(CampaignMissionRuntime owner, TMP_Text anchor)
        {
            run = owner;
            data = Resources.Load<SacrificeData>("Sacrifice");
            health = data.health;
            segmentsLeft = data.segments;
            remaining = data.sealedSeconds;
            hitbox = gameObject.AddComponent<CircleCollider2D>();
            hitbox.isTrigger = true;
            hitbox.radius = data.contactRadius;
            organ = new GameObject("Coração").AddComponent<SpriteRenderer>();
            organ.transform.SetParent(transform, false);
            organ.sprite = data.heart;
            organ.sortingLayerName = "Player";
            organ.sortingOrder = SpriteLayerByYValue.OrderAt(transform.position.y - .45f);
            Vector2 center = transform.position;
            shield = run.Signals.Draw(Mark.Shield, UIChrome.T.violet, 1.12f, center);
            target = run.Signals.Draw(Mark.Target, UIChrome.T.gold, 4.55f, center);
            wave = run.Signals.Draw(Mark.Ripple, Color.clear, 3f, center, organ.sortingOrder - 1);
            if (anchor) hud = new SacrificeHud(anchor, data.segments);
            Draw();
        }

        internal void Tick()
        {
            if (!Running) return;
            float dt = Time.deltaTime;
            remaining -= dt;
            if (remaining <= 0)
            {
                open = !open;
                remaining += open ? data.vulnerableSeconds : data.sealedSeconds;
                if (open) CampaignAudio.PlayHeart(data.opening, .3f);
            }
            float previous = beatPhase;
            beatPhase += dt * Mathf.Lerp(1f, 2.05f, Birth);
            if (previous < .22f && beatPhase >= .22f) CampaignAudio.PlayHeart(data.echo, .13f);
            if (beatPhase >= 1)
            {
                beatPhase -= 1;
                CampaignAudio.PlayHeart(data.beat, Mathf.Lerp(.17f, .37f, Birth));
            }
            hitFlash = Mathf.Max(0, hitFlash - dt * 9);
            blockedFlash = Mathf.Max(0, blockedFlash - dt * 6);
            fedFlash = Mathf.Max(0, fedFlash - dt * 3);
            Draw();
        }

        // Releasing directly avoids the kill, loot and corpse hooks. Pooled enemies return to the spawn budget.
        internal void TryFeed(EnemyHealth enemy, Rigidbody2D body)
        {
            if (!enemy || !enemy.isActiveAndEnabled || enemy.currentHealth <= 0) return;
            Vector2 offset = enemy.transform.position - transform.position;
            if (offset.sqrMagnitude > data.contactRadius * data.contactRadius || !Running) return;

            float mass = body ? body.mass : 0;
            int amount = enemy.IsCampaignElite || mass >= data.largeMass ? data.largeOffering :
                mass >= data.mediumMass ? data.mediumOffering : data.smallOffering;
            HeavyFed |= amount > data.smallOffering;
            offerings = Mathf.Min(data.birthLimit, offerings + amount);
            if (fedFlash < .7f) CampaignAudio.PlayHeart(data.rupture, .17f);
            fedFlash = 1;
            if (enemy.TryGetComponent<PoolCreator>(out var pool) && pool.HasPool)
                pool.ReleaseToPool();
            else enemy.gameObject.SetActive(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!Running || other.gameObject.layer != LayerMask.NameToLayer("Bullet") ||
                !other.TryGetComponent<BulletStats>(out var bullet) || !bullet.isActiveAndEnabled) return;
            // The player can stand inside the organ. Let shots aimed out at the horde leave the shield.
            Vector2 toHeart = transform.position - run.SpawnPlayer.position;
            if (toHeart.sqrMagnitude < data.contactRadius * data.contactRadius && other.attachedRigidbody &&
                Vector2.Dot(toHeart, other.attachedRigidbody.linearVelocity) <= 0) return;
            if (open)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
                using var origin = new DamageOrigin(bullet);
#endif
                var roll = bullet.GetDamage();
                Strike(roll.critical == CriticalDamage.instaKill ? bullet.GetGunData().GetDamage() : roll.damage);
            }
            else blockedFlash = 1;
            bullet.GetComponent<BulletDeathHandler>()?.BulletKilledByCollision();
        }

        internal bool Strike(float damage)
        {
            if (!Vulnerable || damage <= 0) return false;
            // A timeout preserves partial damage. Breaking a segment immediately reseals the heart.
            float threshold = data.health * (segmentsLeft - 1) / data.segments;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            SimulationRecorder.Live?.Heart(Mathf.Min(health-threshold,damage));
#endif
            health = Mathf.Max(threshold, health - damage);
            hitFlash = 1;
            if (health <= threshold && !Destroyed)
            {
                segmentsLeft--;
                open = false;
                remaining = data.sealedSeconds;
                blockedFlash = 1;
                CampaignAudio.PlayHeart(data.rupture, .42f);
            }
            return true;
        }

        private void Draw()
        {
            float pulse = Mathf.Clamp01(1 - beatPhase * 6) + .58f * Mathf.Clamp01(1 - Mathf.Abs(beatPhase - .23f) * 9);
            float scale = (open ? 1.05f : .94f) + pulse * .09f + fedFlash * .14f - hitFlash * .06f;
            organ.transform.localScale = Vector3.one * scale;
            organ.transform.localPosition = -organ.sprite.bounds.center * scale;
            organ.color = Color.Lerp(open ? Color.white : new Color(.56f, .44f, .78f), new Color(1, .4f, .46f), fedFlash);
            shield.enabled = !open;
            shield.color = Color.Lerp(UIChrome.T.violet, Color.white, blockedFlash);
            target.enabled = open;
            target.color = Color.Lerp(UIChrome.T.gold, Color.white, hitFlash);
            wave.transform.localScale = Vector3.one * (3.2f + (fedFlash > 0 ? fedFlash : beatPhase) * 1.6f);
            wave.color = new Color(1, .12f, .28f, Mathf.Max(.27f * (1 - beatPhase), fedFlash * .74f));
            hud?.Draw(Life, Birth, open, Mathf.CeilToInt(remaining), fedFlash);
        }

        internal void Close()
        {
            hitbox.enabled = shield.enabled = target.enabled = false;
            hud?.Resolve(Life, Birth);
            StartCoroutine(Resolve());
        }

        private IEnumerator Resolve()
        {
            CampaignAudio.PlayHeart(Destroyed ? data.rupture : data.opening, .58f);
            var initial = organ.transform.localScale;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime * 2.5f)
            {
                organ.transform.localScale = initial * (Destroyed ? 1 - t * t : 1 + t * .55f);
                organ.transform.localPosition = -organ.sprite.bounds.center * organ.transform.localScale.x;
                wave.transform.localScale = Vector3.one * (3 + 6 * t);
                wave.color = new Color(1, .16f, .32f, 1 - t);
                yield return null;
            }
            hud?.Hide();
            organ.enabled = Born;
            wave.enabled = false;
        }
    }
}
