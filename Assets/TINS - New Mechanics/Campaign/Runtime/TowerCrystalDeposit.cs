using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GraveyardShift.Gameplay;
using TINS.Campaign;

/// <summary>Automatically delivers carried souls to the defense core when the player approaches.</summary>
[RequireComponent(typeof(TowerController))]
public sealed class TowerCrystalDeposit : MonoBehaviour
{
    [SerializeField, Min(0f)] private float radiusPerCrystal = 0.75f;
    [SerializeField, Min(0.01f)] private float crystalTravelDuration = 0.22f;
    [SerializeField, Min(0f)] private float accelerationPerDeliveredCrystal = 0.16f;
    [SerializeField, Min(0f)] private float interactionRadius = 2.2f;
    [SerializeField, Min(0f)] private float pulseDuration = 0.08f;
    [SerializeField, Min(0f)] private float pulseAmplitude = 0.06f;
    [SerializeField] private PurificationReveal purificationReveal;
    [SerializeField, Min(0f)] private float knockbackImpulsePerCrystal = 2f;
    [SerializeField, Min(0f)] private float knockbackMovementLockDuration = 0.25f;

    private TowerController tower;
    private PlayerInputHandler nearbyPlayer;
    private BlueCrystalInventory nearbyInventory;
    private bool depositSequenceRunning;
    private float depositTargetRadius;
    private int soulsPerTowerHeal;
    private int soulsTowardHeal;
    private EnemySpawnManager waveSpawner;
    private Vector3 baseScale;

    public bool IsDepositing => depositSequenceRunning;
    public int SoulsDelivered { get; private set; }
    private bool CanTransfer => CampaignMissionRuntime.Active?.IsIntroMission != true ||
        (nearbyPlayer != null && nearbyPlayer.IsInteractHeld && !CampaignJourneyPopup.IsOpen && Time.timeScale > 0f);

    public void Configure(float radiusPerSoul, int soulsPerHeal, EnemySpawnManager spawner)
    {
        radiusPerCrystal = Mathf.Max(0.01f, radiusPerSoul);
        soulsPerTowerHeal = Mathf.Max(1, soulsPerHeal);
        waveSpawner = spawner;
    }

    public float ProjectedRadius(int carriedSouls) => depositSequenceRunning
        ? depositTargetRadius
        : purificationReveal != null ? RadiusAfterSouls(purificationReveal.Radius, carriedSouls) : 0f;

    private float RadiusAfterSouls(float startingRadius, int souls) =>
        Mathf.Min(purificationReveal.WinRadius, startingRadius + souls * radiusPerCrystal);

    private void Awake()
    {
        tower = GetComponent<TowerController>();
        if (purificationReveal == null)
            purificationReveal = FindFirstObjectByType<PurificationReveal>();
        if (purificationReveal != null)
            purificationReveal.transform.position = transform.position;
        baseScale = transform.localScale;
    }

    private void Update()
    {
        if (CampaignMissionRuntime.Active?.IsResolved == true) return;
        if (nearbyPlayer == null || !nearbyPlayer.isActiveAndEnabled || nearbyPlayer.GetIsClone())
            FindNearbyPlayer();

        if (!depositSequenceRunning && nearbyPlayer != null && nearbyInventory != null &&
            nearbyInventory.Count > 0 && IsPlayerCloseEnough() && CanTransfer)
            StartCoroutine(DepositAutomatically());
    }

    private void FindNearbyPlayer()
    {
        nearbyPlayer = null;
        nearbyInventory = null;
        PlayerInputHandler[] players = FindObjectsByType<PlayerInputHandler>(FindObjectsSortMode.None);
        float bestDistance = interactionRadius;
        foreach (PlayerInputHandler candidate in players)
        {
            if (candidate == null || !candidate.isActiveAndEnabled || candidate.GetIsClone()) continue;
            float distance = Vector2.Distance(candidate.transform.position, transform.position);
            if (distance > bestDistance) continue;
            BlueCrystalInventory inventory = candidate.GetComponent<BlueCrystalInventory>();
            if (inventory == null) inventory = candidate.GetComponentInChildren<BlueCrystalInventory>();
            if (inventory == null) continue;
            bestDistance = distance;
            nearbyPlayer = candidate;
            nearbyInventory = inventory;
        }
    }

    private bool IsPlayerCloseEnough() => nearbyPlayer != null &&
        Vector2.Distance(nearbyPlayer.transform.position, transform.position) <= interactionRadius;

    private IEnumerator DepositAutomatically()
    {
        depositSequenceRunning = true;
        BlueCrystalInventory inventory = nearbyInventory;
        Vector3 targetPosition = purificationReveal != null ? purificationReveal.transform.position : transform.position;
        int deliverySize = inventory.Count;
        float startingRadius = purificationReveal != null ? purificationReveal.Radius : 0f;
        depositTargetRadius = purificationReveal != null ? RadiusAfterSouls(startingRadius, deliverySize) : startingRadius;
        // Only the souls carried on arrival count toward crossing an elite band in one delivery.
        for (int delivered = 0; delivered < deliverySize && inventory != null; delivered++)
        {
            if (CampaignMissionRuntime.Active?.IsResolved == true || !CanTransfer ||
                (CampaignMissionRuntime.Active?.IsIntroMission == true && !IsPlayerCloseEnough())) break;
            float duration = crystalTravelDuration / (1f + delivered * accelerationPerDeliveredCrystal);
            duration = Mathf.Max(0.04f, duration);
            if (!inventory.TryAbsorbOneAt(targetPosition, duration, out IEnumerator transfer)) break;
            if (delivered == 0)
                waveSpawner?.SkipEliteWavesCrossedByDelivery(startingRadius, depositTargetRadius);
            yield return transfer;

            if (CampaignMissionRuntime.Active?.IsResolved == true) break;
            HealTowerWithSoul();
            int deliveredCount = delivered + 1;
            TowerAudioFeedbacks.Instance?.PlayCrystalDepositPitch(Mathf.Min(1.8f, 0.86f + deliveredCount * 0.06f));
            if (purificationReveal != null)
            {
                float oldRadius = purificationReveal.Radius;
                float newRadius = RadiusAfterSouls(startingRadius, deliveredCount);
                yield return AnimateExpansion(oldRadius, newRadius);
                PushEnemiesAway(newRadius, 1);
            }
            SoulsDelivered++;
        }

        depositSequenceRunning = false;
    }

    private void HealTowerWithSoul()
    {
        if (soulsPerTowerHeal <= 0 || ++soulsTowardHeal < soulsPerTowerHeal) return;
        soulsTowardHeal = 0;
        if (tower.currentLife > 0 && tower.currentLife < tower.maxLife)
            tower.currentLife++;
    }

    private IEnumerator AnimateExpansion(float from, float to)
    {
        float elapsed = 0f;
        while (elapsed < pulseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, pulseDuration));
            purificationReveal.Radius = Mathf.Lerp(from, to, t);
            float pulse = 1f + Mathf.Sin(t * Mathf.PI) * pulseAmplitude;
            transform.localScale = baseScale * pulse;
            yield return null;
        }
        purificationReveal.Radius = to;
        transform.localScale = baseScale;
    }

    private void PushEnemiesAway(float radius, int deliveredCrystals)
    {
        if (radius <= 0f || deliveredCrystals <= 0 || knockbackImpulsePerCrystal <= 0f) return;
        Vector2 center = purificationReveal != null ? purificationReveal.transform.position : transform.position;
        Collider2D[] colliders = Physics2D.OverlapCircleAll(center, radius);
        if (CampaignCombatRules.IsCampaignMission)
        {
            var affectedEnemies = new HashSet<EnemyHealth>();
            foreach (Collider2D hit in colliders)
            {
                EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
                if (enemy == null || !affectedEnemies.Add(enemy)) continue;
                Vector2 direction = (Vector2)enemy.transform.position - center;
                if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
                enemy.ApplyCampaignKnockback(direction, knockbackImpulsePerCrystal * deliveredCrystals, knockbackMovementLockDuration);
            }
            return;
        }

        HashSet<EnemyAI> affected = new HashSet<EnemyAI>();
        foreach (Collider2D hit in colliders)
        {
            if (hit == null) continue;
            EnemyAI enemy = hit.GetComponentInParent<EnemyAI>();
            if (enemy == null || !affected.Add(enemy)) continue;
            Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
            if (body == null) body = hit.attachedRigidbody;
            if (body == null) continue;
            Vector2 direction = body.worldCenterOfMass - center;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
            else direction.Normalize();
            enemy.ApplyExternalKnockback(direction * knockbackImpulsePerCrystal * deliveredCrystals, knockbackMovementLockDuration);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactionRadius);
    }
}
