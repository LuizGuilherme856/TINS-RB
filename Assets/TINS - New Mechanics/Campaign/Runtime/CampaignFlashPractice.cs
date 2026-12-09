using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignFlashPractice : MonoBehaviour
    {
        private const string AimHint = "flash-aim";
        private const string StunHint = "flash-stunned";
        private const string Practiced = "flash-practiced";
        private readonly List<Collider2D> nearby = new();
        private CampaignMissionRuntime mission;
        private CampaignProfile profile;
        private BeamMeleeUsesManager charges;
        private BeamMeleeAttack beam;
        private EnemySpawnManager spawner;
        private bool placedInvader;
        private float nextSearch;
        private float showStunAt = -1f;
        private int saveAfterFrame = -1;

        internal static void Begin(CampaignMissionRuntime mission, CampaignProfile profile,
            BeamMeleeUsesManager charges, EnemySpawnManager spawner)
        {
            if (!profile.IntroVictoryClaimed || !profile.HasFlash || profile.HasJourneyHint(Practiced) || profile.HasJourneyHint(StunHint) ||
                charges == null || !charges.TryGetComponent(out BeamMeleeAttack beam)) return;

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
            charges.GetComponent<PlayerMovement>()?.StopImmediately();
            charges.transform.position = new Vector3(landing.x, landing.y, charges.transform.position.z);
            if (charges.TryGetComponent(out Rigidbody2D body)) body.position = landing;
        }

        private void OnDisable()
        {
            if (beam != null) beam.EnemyStunned -= OnEnemyStunned;
            SavePractice();
        }

        private void OnEnemyStunned(EnemyHealth enemy)
        {
            if (showStunAt >= 0f || mission.IsResolved || !enemy.IsCampaignFlashStunned) return;
            profile.MarkJourneyHint(Practiced);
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
            if (CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen || Time.timeScale == 0f) return;
            if (showStunAt >= 0f)
            {
                if (Time.time >= showStunAt && CampaignJourneyPopup.Show(profile, StunHint))
                    enabled = false;
                return;
            }
            if (!placedInvader)
            {
                placedInvader = true;
                PlaceInvaderAtLightEdge();
            }
            if (profile.HasJourneyHint(AimHint) || charges.UsesRemaining == 0 || Time.time < nextSearch) return;
            nextSearch = Time.time + .12f;
            if (HasVisibleTarget()) CampaignJourneyPopup.Show(profile, AimHint);
        }

        private void PlaceInvaderAtLightEdge()
        {
            if (spawner == null) return;
            Vector2 center = mission.TowerLight.transform.position;
            Vector2 approach = (Vector2)charges.transform.position - center;
            if (approach.sqrMagnitude < .1f) approach = Vector2.right;
            Vector2 position = center + approach.normalized * (mission.TowerLight.Radius + .55f);
            // Use an invader already counted in the planet's opening wave when possible.
            var invader = spawner.GetComponentInChildren<EnemyHealth>();
            if (invader == null)
            {
                spawner.SpawnCampaignInvader(position);
                return;
            }
            invader.transform.position = position;
            if (invader.TryGetComponent(out Rigidbody2D body)) body.position = position;
        }

        private bool HasVisibleTarget()
        {
            Camera camera = Camera.main;
            if (camera == null) return false;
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
                    return true;
            }
            return false;
        }
    }
}
