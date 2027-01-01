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
    private Vector3 baseScale;
    private FurnaceVisual furnace;
    private readonly HashSet<EnemyHealth> repelled = new();
    private float DeliveryRadius => CampaignCombatRules.IsCampaignMission ? interactionRadius * 1.65f : interactionRadius;
    public int UntilNextHeal => Mathf.Max(0, soulsPerTowerHeal - soulsTowardHeal);

    public bool IsDepositing => depositSequenceRunning;
    public int SoulsDelivered { get; private set; }
    internal void SyncDelivered(int count) => SoulsDelivered = count;
    private bool CanTransfer => !CampaignJourneyPopup.IsOpen && Time.timeScale > 0f;

    public void Configure(float radiusPerSoul, int soulsPerHeal)
    {
        radiusPerCrystal = Mathf.Max(0.01f, radiusPerSoul);
        soulsPerTowerHeal = Mathf.Max(0, soulsPerHeal);
    }

    public float ProjectedRadius(int carriedSouls) => depositSequenceRunning
        ? depositTargetRadius
        : purificationReveal != null ? RadiusAfterSouls(purificationReveal.Radius, carriedSouls) : 0f;

    private float RadiusAfterSouls(float startingRadius, int souls) =>
        Mathf.Min(purificationReveal.WinRadius, startingRadius + souls * radiusPerCrystal);

    private void Awake()
    {
        tower = GetComponent<TowerController>();
        furnace = GetComponentInChildren<FurnaceVisual>();
        if (furnace) furnace.Impact += OnRepulsionImpact;
        if (purificationReveal == null)
            purificationReveal = FindFirstObjectByType<PurificationReveal>();
        if (purificationReveal != null)
            purificationReveal.transform.position = transform.position;
        baseScale = transform.localScale;
    }

    private void Update()
    {
        var mission = CampaignMissionRuntime.Active;
        if (mission)
        {
            if (!mission.FurnaceReady || mission.Field?.HoldDelivery==true || tower && tower.currentLife<=0) return;
            if (furnace) furnace.SetRepulsion(mission.FurnaceRank);
            if (mission.IsResolved || CampaignJourneyPopup.IsOpen) return;
        }
        if (mission && mission.Duo)
        {
            // Serialize the two batches so the radius, healing and wave events advance once per soul.
            if (depositSequenceRunning) return;
            nearbyInventory = mission.Duo.NextDelivery(transform.position, DeliveryRadius);
            nearbyPlayer = nearbyInventory ? nearbyInventory.GetComponent<PlayerInputHandler>() : null;
        }
        else if (mission)
        {
            // Cache even outside the delivery radius. Campaign has one collector unless Duo is active.
            nearbyInventory = mission.CrystalCollector;
            if (!nearbyPlayer || nearbyPlayer.transform != mission.SpawnPlayer)
                nearbyPlayer = mission.SpawnPlayer ? mission.SpawnPlayer.GetComponent<PlayerInputHandler>() : null;
            if (!nearbyPlayer || !nearbyPlayer.isActiveAndEnabled || nearbyPlayer.GetIsClone()) return;
        }
        else if (nearbyPlayer == null || !nearbyPlayer.isActiveAndEnabled || nearbyPlayer.GetIsClone())
            FindNearbyPlayer();

        if (!depositSequenceRunning && nearbyPlayer != null && nearbyInventory != null &&
            nearbyInventory.Count > 0 && IsPlayerCloseEnough() && CanTransfer)
            StartCoroutine(DepositAutomatically());
    }

    internal void StopForDestruction()
    {
        StopAllCoroutines();
        depositSequenceRunning = false;
        transform.localScale = baseScale;
        enabled = false;
    }

    private void FindNearbyPlayer()
    {
        nearbyPlayer = null;
        nearbyInventory = null;
        PlayerInputHandler[] players = FindObjectsByType<PlayerInputHandler>(FindObjectsSortMode.None);
        float bestDistance = DeliveryRadius;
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
        Vector2.Distance(nearbyPlayer.transform.position, transform.position) <= DeliveryRadius;

    private IEnumerator DepositAutomatically()
    {
        depositSequenceRunning = true;
        int before = SoulsDelivered;
        BlueCrystalInventory inventory = nearbyInventory;
        Vector3 targetPosition = purificationReveal != null ? purificationReveal.transform.position : transform.position;
        int deliverySize = inventory.Count;
        float speed = 1f + Mathf.Max(0f, CampaignMissionRuntime.Active?.SkillEffect(CampaignSkillEffectType.DeliverySpeed).x ?? 0f);
        float startingRadius = purificationReveal != null ? purificationReveal.Radius : 0f;
        depositTargetRadius = purificationReveal != null ? RadiusAfterSouls(startingRadius, deliverySize) : startingRadius;
        // Count only souls actually credited in this delivery.
        for (int delivered = 0; delivered < deliverySize && inventory != null; delivered++)
        {
            if (CampaignMissionRuntime.Active?.IsResolved == true || !CanTransfer ||
                CampaignMissionRuntime.Active?.Field?.HoldDelivery == true || tower && tower.currentLife <= 0 ||
                (CampaignMissionRuntime.Active?.IsIntroMission == true && !IsPlayerCloseEnough())) break;
            float duration = crystalTravelDuration / (speed * (1f + delivered * accelerationPerDeliveredCrystal));
            duration = Mathf.Max(0.04f, duration * .8f);
            if (!inventory.TryAbsorbOneAt(targetPosition, duration, out IEnumerator transfer)) break;
            yield return transfer;

            if (CampaignMissionRuntime.Active?.IsResolved == true || tower && tower.currentLife <= 0) break;
            SoulsDelivered++;
            var goals=CampaignMissionRuntime.Active?.Goals;
            if(goals!=null)goals.batch=Mathf.Max(goals.batch,SoulsDelivered-before);
            CampaignMissionRuntime.Active?.OnSoulArrival(SoulsDelivered);
            HealTowerWithSoul();
            int deliveredCount = delivered + 1;
            TowerAudioFeedbacks.Instance?.PlayCrystalDeposit(deliveredCount);
            if (purificationReveal != null)
            {
                float oldRadius = purificationReveal.Radius;
                float newRadius = RadiusAfterSouls(startingRadius, deliveredCount);
                yield return AnimateExpansion(oldRadius, newRadius, pulseDuration / speed);
                if (CampaignCombatRules.IsCampaignMission)
                {
                    if (furnace) furnace.Activate();
                }
                else PushEnemiesAway(newRadius, 1);
            }
        }

        if (SoulsDelivered > before && purificationReveal)
            CampaignMissionRuntime.Active?.CreditDelivery(startingRadius, purificationReveal.Radius);
        depositSequenceRunning = false;
        if (SoulsDelivered > before && CampaignMissionRuntime.Active?.IsResolved == false)
            CampaignAudio.Play(CampaignSound.Deposit, .32f, interval: .85f);
    }

    private void HealTowerWithSoul()
    {
        if (soulsPerTowerHeal <= 0 || ++soulsTowardHeal < soulsPerTowerHeal) return;
        soulsTowardHeal = 0;
        if (tower.currentLife > 0 && tower.currentLife < tower.maxLife)
        {
            if(tower.currentLife==1 && CampaignMissionRuntime.Active?.Field is { } field)field.Saved=true;
            tower.currentLife++;
            CampaignAudio.TowerHealed();
        }
    }

    private IEnumerator AnimateExpansion(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            purificationReveal.Radius = Mathf.Lerp(from, to, t);
            if (!furnace)
                transform.localScale = baseScale * (1f + Mathf.Sin(t * Mathf.PI) * pulseAmplitude);
            yield return null;
        }
        purificationReveal.Radius = to;
        transform.localScale = baseScale;
    }

    private void OnRepulsionImpact()
    {
        if (isActiveAndEnabled && CampaignMissionRuntime.Active && !CampaignMissionRuntime.Active.IsResolved)
            PushEnemiesAway(0f, 1);
    }

    internal void SignalUpgrade()
    {
        if (furnace) furnace.SignalUpgrade();
    }

    internal void ResumeAfterUpgrade()
    {
        if (!isActiveAndEnabled || CampaignMissionRuntime.Active?.IsResolved != false) return;
        PushEnemiesAway(0f, 1, true);
        CampaignAudio.Play(CampaignSound.Repulsion, .42f);
    }

    private void PushEnemiesAway(float radius, int deliveredCrystals, bool resume = false)
    {
        bool campaign = CampaignCombatRules.IsCampaignMission;
        Vector2 upgrade = CampaignMissionRuntime.Active?.SkillEffect(CampaignSkillEffectType.FlashRepulsion) ?? Vector2.zero;
        float speed = (campaign ? upgrade.x : knockbackImpulsePerCrystal) * deliveredCrystals;
        if (campaign)
        {
            radius = resume ? Mathf.Max(5.5f, upgrade.y + 1.25f) : upgrade.y;
            speed = resume ? 13f + upgrade.x : speed > 0f ? 5f + speed * 1.55f : 0f;
        }
        if (radius <= 0f || speed <= 0f) return;
        Vector2 center = purificationReveal != null ? purificationReveal.transform.position : transform.position;
        Collider2D[] colliders = Physics2D.OverlapCircleAll(center, radius);
        if (CampaignCombatRules.IsCampaignMission)
        {
            repelled.Clear();
            foreach (Collider2D hit in colliders)
            {
                EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
                if (enemy == null || !repelled.Add(enemy)) continue;
                Vector2 direction = (Vector2)enemy.transform.position - center;
                if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
                float force = speed * Mathf.Lerp(1f, .68f, direction.magnitude / radius);
                if (force <= 0f) continue;
                enemy.ApplyCampaignKnockback(direction, force, resume ? .38f : knockbackMovementLockDuration);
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

    private void OnDestroy()
    {
        if (furnace) furnace.Impact -= OnRepulsionImpact;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, DeliveryRadius);
    }
}
