using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignFlashPractice : MonoBehaviour
    {
        private const string AimHint = "flash-aim";
        internal const string StunHint = "flash-stunned";
        private const string Practiced = "flash-practiced";
        private readonly List<Collider2D> nearby = new();
        private CampaignMissionRuntime mission;
        private CampaignProfile profile;
        private BeamMeleeUsesManager charges;
        private BeamMeleeAttack beam;
        private EnemySpawnManager spawner;
        private EnemyHealth trainee;
        private float deadline;
        private bool placedInvader;

        internal static bool CanBegin(CampaignProfile profile, BeamMeleeUsesManager charges) =>
            profile.IntroVictoryClaimed && profile.HasFlash && !profile.HasJourneyHint(Practiced) &&
            !profile.HasJourneyHint(StunHint) && charges && charges.TryGetComponent<BeamMeleeAttack>(out _);
        private float nextSearch;
        private float showStunAt = -1f;
        private EnemyHealth stunnedTarget;
        private int saveAfterFrame = -1;

        internal static void Begin(CampaignMissionRuntime mission, CampaignProfile profile,
            BeamMeleeUsesManager charges, EnemySpawnManager spawner)
        {
            var beam = charges.GetComponent<BeamMeleeAttack>();

            var practice = mission.gameObject.AddComponent<CampaignFlashPractice>();
            practice.mission = mission;
            practice.profile = profile;
            practice.charges = charges;
            practice.beam = beam;
            practice.spawner = spawner;
            beam.EnemyStunned += practice.OnEnemyStunned;
            practice.LandNearTree();
        }

        private void LandNearTree()
        {
            Vector2 center = mission.DefenseCore.position;
            Vector2 fromTree = (Vector2)charges.transform.position - center;
            float landingRadius = Mathf.Min(mission.TowerLight.Radius * .6f, beam.Range * .4f);
            if (fromTree.sqrMagnitude <= landingRadius * landingRadius) return;
            Vector2 landing = center + fromTree.normalized * landingRadius;
            CampaignMissionTutorial.PlacePlayerAtLanding(charges.transform,
                new Vector3(landing.x, landing.y, charges.transform.position.z));
        }

        private void OnDisable()
        {
            if (beam != null) beam.EnemyStunned -= OnEnemyStunned;
            if (trainee) trainee.PracticeTarget = false;
            SavePractice();
        }

        private void OnEnemyStunned(EnemyHealth enemy)
        {
            if (showStunAt >= 0f || mission.IsResolved || !enemy.IsCampaignFlashStunned) return;
            profile.MarkJourneyHint(Practiced);
            stunnedTarget = enemy;
            showStunAt = Time.time + .24f;
            // Let the impact and its first rendered frame finish before writing to disk.
            saveAfterFrame = Time.frameCount;
        }

        private void SavePractice()
        {
            if (saveAfterFrame < 0) return;
            saveAfterFrame = -1;
            profile.Save();
        }

        private void Update()
        {
            if (saveAfterFrame >= 0 && Time.frameCount > saveAfterFrame) SavePractice();
            if (mission.IsResolved)
            {
                enabled = false;
                return;
            }
            if (!mission.FurnaceReady || CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen || Time.timeScale == 0f) return;
            if (placedInvader && (!trainee || !trainee.isActiveAndEnabled || trainee.currentHealth <= 0f || Time.time >= deadline))
            {
                enabled = false;
                if (spawner) spawner.StartAutomaticSpawning();
                return;
            }
            if (showStunAt >= 0f)
            {
                if (!profile.HasJourneyHint(StunHint) && Time.time >= showStunAt)
                    CampaignJourneyPopup.Show(profile, StunHint, target: stunnedTarget != null ? stunnedTarget.transform : null);
                return;
            }
            if (!placedInvader)
            {
                placedInvader = true;
                EnsurePracticeInvader();
            }
            // Never freeze the spawn animation on the tiny first frame of the invader.
            if (!trainee || PretinhoAnimation.StillSpawning(trainee) || profile.HasJourneyHint(AimHint) ||
                charges.UsesRemaining == 0 || Time.time < nextSearch) return;
            nextSearch = Time.time + .12f;
            EnemyHealth target = FindVisibleTarget();
            if (target != null) CampaignJourneyPopup.Show(profile, AimHint, target: target.transform);
        }

        private void EnsurePracticeInvader()
        {
            deadline = Time.time + 15f;
            trainee = spawner.GetComponentInChildren<EnemyHealth>();
            if (!trainee)
            {
                Vector3 center = mission.DefenseCore.position;
                Vector3 direction = charges.transform.position.x > center.x ? Vector3.left : Vector3.right;
                float distance = Mathf.Min(mission.TowerLight.Radius * .65f, beam.Range * .45f);
                var spawned = spawner.SpawnCampaignInvader(center + direction * distance, true);
                if (spawned) trainee = spawned.GetComponent<EnemyHealth>();
            }
            if (trainee) trainee.PracticeTarget = true;
        }

        private EnemyHealth FindVisibleTarget()
        {
            Camera camera = Camera.main;
            if (camera == null) return null;
            var filter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
            filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
            Physics2D.OverlapCircle(beam.Origin, beam.Range, filter, nearby);
            Vector2 center = mission.TowerLight.transform.position;
            float radius = mission.TowerLight.Radius;
            foreach (var hit in nearby)
            {
                var enemy = hit.GetComponentInParent<EnemyHealth>();
                if (enemy == null || enemy.currentHealth <= 0f) continue;
                Vector3 position = enemy.transform.position;
                if (((Vector2)position - center).sqrMagnitude > radius * radius) continue;
                Vector3 screen = camera.WorldToViewportPoint(position);
                if (screen.z > 0f && screen.x > .03f && screen.x < .97f && screen.y > .03f && screen.y < .97f)
                    return enemy;
            }
            return null;
        }
    }
}
