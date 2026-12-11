using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignMissionTutorial : MonoBehaviour
    {
        public const int SoulGoal = 3;
        [SerializeField, Min(1f)] private float secondsBetweenInvaders = 22.5f;
        [SerializeField, Min(0f)] private float secondsAfterDelivery = 2f;
        [SerializeField, Min(.1f)] private float lightGrowthPerSoul = .85f;
        [SerializeField, Range(.1f, 1f)] private float enemySpeedMultiplier = .45f;
        [SerializeField, Min(.01f)] private float enemyHealthMultiplier = .5f;
        public float EnemyHealthMultiplier => enemyHealthMultiplier;
        public float LightGrowthPerSoul => lightGrowthPerSoul;
        public float EnemySpeedMultiplier => enemySpeedMultiplier;

        private readonly HashSet<EnemyHealth> invaders = new();
        private bool collectionTaught;

        internal IEnumerator Run(CampaignMissionRuntime mission, EnemySpawnManager spawner)
        {
            Transform tree = mission.DefenseCore;
            Transform player = mission.CrystalCollector.transform;
            Vector3 landing = tree.position + new Vector3(-1.6f, -.75f);
            PlacePlayerAtLanding(player, landing, suppressCombatTrails: true);
            var firstEnemy = Spawn(spawner, tree.position + new Vector3(2.4f, .65f));
            var arrival = firstEnemy != null ? firstEnemy.GetComponent<PretinhoAnimation>() : null;
            arrival?.ArriveBeforeLanding();

            var camera = Camera.main;
            var rig = camera != null ? camera.GetComponentInParent<CameraController>() : null;
            Vector3 focus = firstEnemy != null ? (tree.position + firstEnemy.transform.position) * .5f : tree.position;
            bool resumeFollow = rig != null && rig.autoUpdatePos;
            rig?.SetAutoUpdatePos(false);
            try
            {
                rig?.SnapToWorldPoint(focus);
                while (CampaignMissionVignette.IsLoading) yield return null;
                yield return null;
                if (mission.IsResolved) yield break;
                mission.EnableLandingInput();
                if (mission.SoulsCollected == 0 && invaders.Count > 0)
                    CampaignJourneyPopup.Show(mission.Profile, "intro-aim");
                while (CampaignJourneyPopup.IsOpen) yield return null;
            }
            finally
            {
                if (rig != null) rig.SetAutoUpdatePos(resumeFollow);
            }
            arrival?.FinishSpawn();

            yield return WaitForNextInvader(mission, 1);
            if (mission.IsResolved) yield break;
            Spawn(spawner, tree.position + new Vector3(-4.1f, 2.4f));
            yield return WaitForNextInvader(mission, 2);
            if (!mission.IsResolved) Spawn(spawner, tree.position + new Vector3(4.5f, -1.4f));
        }

        private IEnumerator WaitForNextInvader(CampaignMissionRuntime mission, int requiredDeliveries)
        {
            float deadline = Time.time + secondsBetweenInvaders;
            while (!mission.IsResolved && mission.SoulsDelivered < requiredDeliveries && Time.time < deadline)
                yield return null;

            float remaining = Mathf.Min(secondsAfterDelivery, deadline - Time.time);
            if (!mission.IsResolved && remaining > 0f)
                yield return new WaitForSeconds(remaining);
        }

        internal static void PlacePlayerAtLanding(Transform player, Vector3 landing, bool suppressCombatTrails = false)
        {
            player.GetComponent<PlayerMovement>()?.StopImmediately();
            if (player.TryGetComponent(out Rigidbody2D body)) body.position = landing;
            player.position = landing;
            foreach (var trail in player.GetComponentsInChildren<TrailRenderer>(true))
            {
                if (suppressCombatTrails) trail.emitting = false;
                trail.Clear();
            }
        }

        private GameObject Spawn(EnemySpawnManager spawner, Vector3 position)
        {
            GameObject enemy = spawner.SpawnCampaignInvader(position);
            if (enemy != null) invaders.Add(enemy.GetComponent<EnemyHealth>());
            return enemy;
        }

        internal void DropSoul(EnemyHealth enemy, CampaignProfile profile)
        {
            // Only this wave's kills pay out, once per activation of a pooled enemy.
            if (!invaders.Remove(enemy)) return;
            BlueCrystalPickup pickup = BlueCrystalPickup.Spawn(enemy.transform.position);
            if (pickup == null || collectionTaught || profile.HasJourneyHint("intro-deposit")) return;
            gameObject.SetActive(true);
        }

        internal void FirstCollection(CampaignMissionRuntime mission)
        {
            if (collectionTaught) return;
            collectionTaught = true;
            gameObject.SetActive(false);
            if (mission.SoulsDelivered == 0)
                CampaignJourneyPopup.Show(mission.Profile, "intro-deposit");
            mission.StartCoroutine(PulseTree(mission));
        }

        private static IEnumerator PulseTree(CampaignMissionRuntime mission)
        {
            var light = mission.TowerLight.PurificationLight;
            if (light == null) yield break;
            float initial = light.intensity;
            for (float elapsed = 0f; elapsed < 1.2f && !mission.IsResolved; elapsed += Time.deltaTime)
            {
                float wave = Mathf.Sin(elapsed / 1.2f * Mathf.PI * 2f);
                light.intensity = initial * (1f + .65f * wave * wave);
                yield return null;
            }
            light.intensity = initial;
        }
    }
}
