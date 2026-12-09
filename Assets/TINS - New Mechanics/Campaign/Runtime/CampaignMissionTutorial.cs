using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    public sealed class CampaignMissionTutorial : MonoBehaviour
    {
        public const int SoulGoal = 3;
        [SerializeField] private TMP_Text instruction;
        [SerializeField, Min(1f)] private float secondsBetweenInvaders = 22.5f;
        [SerializeField, Min(.1f)] private float lightGrowthPerSoul = .85f;
        [SerializeField, Range(.1f, 1f)] private float enemySpeedMultiplier = .45f;
        public float LightGrowthPerSoul => lightGrowthPerSoul;
        public float EnemySpeedMultiplier => enemySpeedMultiplier;

        private readonly HashSet<EnemyHealth> invaders = new();
        private GameObject pickupHint;
        private bool collectionTaught;

        internal IEnumerator Run(CampaignMissionRuntime mission, EnemySpawnManager spawner)
        {
            Transform tree = mission.DefenseCore;
            Transform player = mission.CrystalCollector.transform;
            Vector3 landing = tree.position + new Vector3(-1.6f, -.75f);
            player.position = landing;
            if (player.TryGetComponent(out Rigidbody2D body)) body.position = landing;
            var firstEnemy = Spawn(spawner, tree.position + new Vector3(2.4f, .65f));
            var arrival = firstEnemy != null ? firstEnemy.GetComponent<PretinhoAnimation>() : null;
            arrival?.ArriveBeforeLanding();

            var camera = Camera.main;
            var rig = camera != null ? camera.GetComponentInParent<CameraController>() : null;
            Vector3 focus = firstEnemy != null ? (tree.position + firstEnemy.transform.position) * .5f : tree.position;
            rig?.SnapToWorldPoint(focus);
            while (CampaignMissionVignette.IsLoading) yield return null;
            // Let Cinemachine present the cut before the prompt pauses physics and camera follow.
            yield return null;
            while (camera != null && rig != null && firstEnemy != null &&
                (!InLandingView(camera, tree.position) || !InLandingView(camera, firstEnemy.transform.position)))
            {
                rig.SnapToWorldPoint(focus);
                yield return null;
            }
            if (mission.IsResolved) yield break;
            mission.EnableLandingInput();
            if (mission.SoulsCollected == 0 && invaders.Count > 0)
                CampaignJourneyPopup.Show(mission.Profile, "intro-aim");
            while (CampaignJourneyPopup.IsOpen) yield return null;
            arrival?.FinishSpawn();

            // Scaled time excludes the journey flight, reading and the pause menu.
            yield return new WaitForSeconds(secondsBetweenInvaders);
            if (mission.IsResolved) yield break;
            Spawn(spawner, tree.position + new Vector3(-4.1f, 2.4f));
            yield return new WaitForSeconds(secondsBetweenInvaders);
            if (!mission.IsResolved) Spawn(spawner, tree.position + new Vector3(4.5f, -1.4f));
        }

        private static bool InLandingView(Camera camera, Vector3 point)
        {
            Vector3 viewport = camera.WorldToViewportPoint(point);
            return viewport.z > 0f && viewport.x > .05f && viewport.x < .95f &&
                viewport.y > .05f && viewport.y < .95f;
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
            if (pickup == null || collectionTaught || pickupHint != null || profile.HasJourneyHint("intro-deposit")) return;

            pickupHint = new GameObject("Primeira alma", typeof(TextMeshPro));
            pickupHint.transform.SetParent(pickup.transform, true);
            pickupHint.transform.position = pickup.transform.position + Vector3.up * .85f;
            var label = pickupHint.GetComponent<TextMeshPro>();
            if (instruction != null) label.font = instruction.font;
            label.fontSize = 2.7f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(5f, .7f);
            label.color = new Color32(210, 255, 255, 255);
            label.outlineWidth = .18f;
            label.renderer.sortingLayerName = "AbovePlayer";
            label.sortingOrder = 200;
            label.text = "Passe por cima para recolher.";
        }

        internal void FirstCollection(CampaignMissionRuntime mission)
        {
            if (collectionTaught) return;
            collectionTaught = true;
            if (pickupHint != null) Destroy(pickupHint);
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
