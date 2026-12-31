using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignMissionTutorial : MonoBehaviour
    {
        private const int Stages = 3;
        private const int SoulsPerStage = 6;
        public const int SoulGoal = Stages * SoulsPerStage;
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

        // This panel is stored inactive in each mission scene, outside the Journey popups.
        private void OnEnable()
        {
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.name is "Instruction Heading" or "Instruction Text")
                    label.font = CampaignText.Face(label.name == "Instruction Heading" ? UIChrome.T.display : UIChrome.T.body);
                switch (label.name)
                {
                    case "Instruction Heading":
                        label.text = CampaignText.Get("mission.tutorial.first.soul");
                        break;
                    case "Instruction Text":
                        label.text = CampaignText.Get("mission.tutorial.walk.over.the.soul.to.collect");
                        break;
                }
            }
        }

        internal IEnumerator Run(CampaignMissionRuntime mission, EnemySpawnManager spawner)
        {
            Transform tree = mission.DefenseCore;
            Transform player = mission.CrystalCollector.transform;
            Vector3 landing = tree.position + new Vector3(-1.6f, -.75f);
            PlacePlayerAtLanding(player, landing, suppressCombatTrails: true);
            while (CampaignMissionVignette.IsLoading) yield return null;
            if (mission.IsResolved) yield break;
            // Frame both the tree and the player before a hint freezes the camera.
            Camera.main?.GetComponentInParent<CameraController>()?.SnapToPlayerFollow();
            yield return null;
            while (!mission.FurnaceReady && !mission.IsResolved) yield return null;
            if (mission.IsResolved) yield break;
            var firstEnemy = Spawn(spawner, tree.position + new Vector3(2.1f, .65f), true);
            var firstHealth = firstEnemy ? firstEnemy.GetComponent<EnemyHealth>() : null;
            mission.EnableLandingInput();
            CampaignJourneyPopup.Show(mission.Profile, "intro-defense", target: tree);
            while (CampaignJourneyPopup.IsOpen) yield return null;
            if (mission.IsResolved) yield break;
            CampaignJourneyPopup.Show(mission.Profile, "intro-life", target: mission.HeartsTarget, belowTarget: true);
            while (CampaignJourneyPopup.IsOpen) yield return null;
            while (firstEnemy != null && firstEnemy.activeInHierarchy && !mission.IsResolved)
            {
                if (PretinhoAnimation.StillSpawning(firstHealth))
                {
                    yield return null;
                    continue;
                }
                var camera = Camera.main;
                Vector3 view = camera != null ? camera.WorldToViewportPoint(firstEnemy.transform.position) : Vector3.zero;
                if (Vector2.Distance(tree.position, firstEnemy.transform.position) <= mission.TowerLight.Radius * .85f &&
                    (camera == null || (view.z > 0f && view.x > .08f && view.x < .92f && view.y > .15f && view.y < .85f)))
                {
                    if (mission.SoulsCollected == 0)
                        CampaignJourneyPopup.Show(mission.Profile, "intro-aim", target: firstEnemy.transform);
                    break;
                }
                yield return null;
            }
            while (CampaignJourneyPopup.IsOpen) yield return null;

            if (firstEnemy && firstEnemy.activeInHierarchy && !mission.IsResolved && !mission.Profile.HasJourneyHint("intro-fire"))
            {
                var input = player.GetComponent<PlayerInputHandler>();
                if (firstHealth) firstHealth.PracticeTarget = true;
                float deadline = Time.time + 6f;
                while (input && firstEnemy && firstEnemy.activeInHierarchy && !mission.IsResolved && Time.time < deadline)
                {
                    Vector2 delta = firstEnemy.transform.position - player.position;
                    float desired = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(input.GetAimAngle(), desired)) < 14f) break;
                    yield return null;
                }
                if (firstEnemy && firstEnemy.activeInHierarchy && !mission.IsResolved)
                {
                    CampaignJourneyPopup.Show(mission.Profile, "intro-fire", target: firstEnemy.transform);
                    while (CampaignJourneyPopup.IsOpen) yield return null;
                    deadline = Time.time + 4f;
                    while (firstEnemy && firstEnemy.activeInHierarchy && !mission.IsResolved && Time.time < deadline)
                        yield return null;
                }
                if (firstHealth) firstHealth.PracticeTarget = false;
            }

            // Repeat the original three delivery beats, with the same cadence and no repeated lessons.
            for (int stage = 0; stage < Stages && !mission.IsResolved; stage++)
            {
                int delivered = stage * SoulsPerStage;
                if (stage > 0) Spawn(spawner, tree.position + new Vector3(2.4f, .65f));
                Spawn(spawner, tree.position + new Vector3(-1.5f, -4.6f));
                Spawn(spawner, tree.position + new Vector3(1.2f, 4.5f));
                yield return WaitForNextInvader(mission, delivered + 1);
                if (mission.IsResolved) yield break;
                Spawn(spawner, tree.position + new Vector3(-4.1f, 2.4f));
                Spawn(spawner, tree.position + new Vector3(3.2f, -3.5f));
                yield return WaitForNextInvader(mission, delivered + 2);
                if (mission.IsResolved) yield break;
                Spawn(spawner, tree.position + new Vector3(4.5f, -1.4f));
                Spawn(spawner, tree.position + new Vector3(-3.7f, -2.8f));
                yield return WaitForNextInvader(mission, delivered + SoulsPerStage);
            }
            // Missed pickups or failed spawns must never leave an unwinnable tutorial.
            while (!mission.IsResolved && mission.SoulsDelivered < SoulGoal)
            {
                Spawn(spawner, tree.position + new Vector3(-3.7f, -2.8f));
                yield return WaitForNextInvader(mission, SoulGoal);
            }
        }

        private IEnumerator WaitForNextInvader(CampaignMissionRuntime mission, int requiredDeliveries)
        {
            float deadline = Time.time + secondsBetweenInvaders;
            while (!mission.IsResolved && mission.SoulsDelivered < requiredDeliveries && Time.time < deadline)
            {
                invaders.RemoveWhere(enemy => !enemy || !enemy.gameObject.activeInHierarchy);
                if (invaders.Count == 0) break;
                yield return null;
            }

            float remaining = Mathf.Min(Mathf.Min(.4f, secondsAfterDelivery * .6f), deadline - Time.time);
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

        private GameObject Spawn(EnemySpawnManager spawner, Vector3 position, bool firstTarget = false)
        {
            GameObject enemy = spawner.SpawnCampaignInvader(position, firstTarget);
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
                CampaignJourneyPopup.Show(mission.Profile, "intro-deposit", target: mission.DefenseCore);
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
