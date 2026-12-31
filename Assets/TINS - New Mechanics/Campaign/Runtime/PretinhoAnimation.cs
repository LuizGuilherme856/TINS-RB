using UnityEngine;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Animator), typeof(EnemyAI), typeof(EnemyTowerAttack))]
    public sealed class PretinhoAnimation : MonoBehaviour
    {
        [SerializeField] private AnimationClip spawnClip;
        private static readonly int Spawn = Animator.StringToHash("Base Layer.Spawn");
        private static readonly int Hit = Animator.StringToHash("Hit");

        private Animator animator;
        private EnemyAI movement;
        private EnemyTowerAttack towerAttack;
        private EnemyHealth health;

        internal static bool StillSpawning(EnemyHealth enemy) =>
            enemy && enemy.TryGetComponent<PretinhoAnimation>(out var pose) && pose.animator &&
            pose.animator.GetCurrentAnimatorStateInfo(0).fullPathHash == Spawn;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            movement = GetComponent<EnemyAI>();
            towerAttack = GetComponent<EnemyTowerAttack>();
            health = GetComponent<EnemyHealth>();
        }

        private void OnEnable()
        {
            movement.enabled = false;
            towerAttack.enabled = false;
            health.SetInvulnerableTime(spawnClip.length);
            health.OnTakeDamage += PlayHit;
            animator.enabled = true;
            animator.ResetTrigger(Hit);
            animator.ResetTrigger(CampaignEnemyAnimation.AttackTrigger);
            animator.Play(Spawn, 0, 0f);
        }

        private void OnDisable() => health.OnTakeDamage -= PlayHit;

        public void ArriveBeforeLanding()
        {
            // The landing prompt freezes the world. Pose the first invader after its arrival animation.
            animator.Play("Base Layer.Andar", 0, 0f);
            animator.Update(0f);
            movement.enabled = false;
            towerAttack.enabled = false;
            health.SetInvulnerableTime(0f);
        }

        // Animation event on the final spawn frame.
        public void FinishSpawn()
        {
            movement.enabled = true;
            towerAttack.enabled = true;
        }

        private void PlayHit()
        {
            if (movement.enabled && health.currentHealth > 0f && !towerAttack.IsAttacking)
                animator.SetTrigger(Hit);
        }
    }
}
