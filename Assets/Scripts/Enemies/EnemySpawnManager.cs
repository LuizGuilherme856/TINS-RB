using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Serialization;
using TINS.Campaign;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using Random = TINS.Campaign.SpawnRandom;
#endif

/// <summary>Adaptive enemy spawner with independent pools for regular and elite enemies.</summary>
public sealed class EnemySpawnManager : MonoBehaviour
{
    [Header("Pool")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject elitePrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private List<Transform> validSpawnPoints = new List<Transform>();
    [SerializeField] private Transform spawnPoint;
    [Min(1)] [SerializeField] private int maxInactive = 20;

    [Header("Adaptive wave balancing")]
    [SerializeField, Range(0f, 100f)] private float elitePercentege;
    [SerializeField, Min(0f)] private float mulMaxEnemies = 1f;
    [SerializeField, Min(0.01f)] private float divSpawnInterval = 15f;
    [SerializeField, Min(0.1f)] private float spawnInterval = 3f;
    [FormerlySerializedAs("maxActiveEnemies")]
    [SerializeField, Min(1)] private int maxEnemies = 5;
    [SerializeField, Min(1)] private int limitOfActiveEnemies = 15;

    [Header("Light radius")]
    public Transform centerLocation;
    public PurificationReveal purificationManager;
    public float extraMargin = 1.0f;

    [Header("Automatic spawning")]
    [SerializeField] private bool spawnOnStart = true;

    private IObjectPool<PoolCreator> regularPool;
    private IObjectPool<PoolCreator> elitePool;
    private readonly Dictionary<GameObject, IObjectPool<PoolCreator>> encounterPools = new();
    private readonly Dictionary<EnemyHealth, System.Action> finalEnemies = new();
    private TowerController campaignTower;
    private bool finalWaveSpawned;
    private Transform inactivePoolRoot;
    private Coroutine spawnRoutine;
    private int activeEnemies;
    internal int ActiveCampaignEnemies => activeEnemies;
    private CampaignMissionEnemies campaignSettings;
    private float initialLightRadius;
    private float campaignGoalRadius;
    private float waveWarningEndsAt;
    private float waveRecoveryEndsAt;
    private readonly List<(CampaignEnemyEntry entry, IObjectPool<PoolCreator> pool)> campaignPools = new();
    private enum WaveKind { Regular, Elite, Final }
    private readonly List<(float radius, WaveKind kind)> waveMilestones = new();
    private int nextWaveMilestone;
    private int skippedElite = -1;

    // There is at most one elite interval per mission. Never skip a regular wave or the boss.
    internal void CreditDelivery(float start, float end)
    {
        for (int i = nextWaveMilestone; i < waveMilestones.Count; i++)
        {
            if (waveMilestones[i].kind != WaveKind.Elite || start >= WaveMilestoneRadius(i) ||
                end + .0001f < EliteWaveEndRadius(i) || (i == nextWaveMilestone && WaveDirection != Vector2Int.zero)) continue;
            skippedElite = i;
            return;
        }
    }
    public int WaveMilestoneCount => waveMilestones.Count;
    public float WaveMilestoneRadius(int index) => waveMilestones[index].radius;
    public bool IsEliteWave(int index) => waveMilestones[index].kind != WaveKind.Regular;
    public bool IsFinalBossWave(int index) => index >= 0 && index < waveMilestones.Count && waveMilestones[index].kind == WaveKind.Final;
    public bool CanFinishCampaign => campaignSettings == null ||
        (!HasPendingEliteWave() && (campaignSettings.finalWave.Count == 0 || (finalWaveSpawned && finalEnemies.Count == 0)));

    private bool HasPendingEliteWave()
    {
        for (int i = nextWaveMilestone; i < waveMilestones.Count; i++)
            if (i != skippedElite && IsEliteWave(i) && WaveMilestoneRadius(i) <= campaignGoalRadius) return true;
        return false;
    }
    public bool IsEliteWaveAnnounced => WaveDirection != Vector2Int.zero &&
        nextWaveMilestone < waveMilestones.Count && waveMilestones[nextWaveMilestone].kind == WaveKind.Elite;
    public bool IsBossWaveAnnounced => WaveDirection != Vector2Int.zero && IsFinalBossWave(nextWaveMilestone);
    public string ActiveBossName
    {
        get
        {
            foreach (var enemy in finalEnemies.Keys) return enemy.enemyData.EnemyName;
            return null;
        }
    }
    public bool IsSurroundWaveAnnounced
    {
        get
        {
            if (WaveDirection == Vector2Int.zero || !IsEliteWave(nextWaveMilestone)) return false;
            var groups = IsFinalBossWave(nextWaveMilestone) ? campaignSettings.finalWave : campaignSettings.eliteWave;
            return groups.Exists(group => group.surround && group.count > 1);
        }
    }
    public float EliteWaveEndRadius(int index) => Mathf.Min(campaignGoalRadius,
        WaveMilestoneRadius(index) + Mathf.Max(0.01f, campaignSettings.eliteWaveSkipWidth));
    public bool IsWaveMilestonePending(int index) => index >= nextWaveMilestone && index != skippedElite;
    public Vector2Int WaveDirection { get; private set; }
    public float WaveWarningRemaining => Mathf.Max(0f, waveWarningEndsAt - Time.time);

    private void Awake()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            spawnPoints = spawnPoint != null ? new[] { spawnPoint } : new Transform[0];

        if (validSpawnPoints == null)
            validSpawnPoints = new List<Transform>();

        if (purificationManager == null)
            purificationManager = FindFirstObjectByType<PurificationReveal>();
        if (centerLocation == null && purificationManager != null)
            centerLocation = purificationManager.transform;

        GameObject poolContainer = new GameObject($"{name} - Inactive Pool");
        poolContainer.transform.SetParent(transform, false);
        poolContainer.SetActive(false);
        inactivePoolRoot = poolContainer.transform;

        UpdateAdaptiveWaveSettings();
    }

    private bool EnsureLegacyPools()
    {
        if (regularPool != null) return true;
        if (!ValidatePrefab(enemyPrefab, "regular"))
            return false;

        if (elitePrefab != null && !ValidatePrefab(elitePrefab, "elite"))
        {
            Debug.LogWarning("Elite prefab is invalid; elite rolls will use the regular enemy instead.", this);
            elitePrefab = null;
        }

        regularPool = CreatePool(enemyPrefab);
        if (elitePrefab != null) elitePool = CreatePool(elitePrefab);
        return true;
    }

    private void Start()
    {
        if (spawnOnStart && !CampaignCombatRules.IsCampaignMission)
            StartAutomaticSpawning();
    }

    /// <summary>Spawns one enemy chosen from the current adaptive elite chance.</summary>
    public GameObject SpawnEnemy() => SpawnEnemy(Vector2Int.zero);

    private GameObject SpawnEnemy(Vector2Int direction)
    {
        UpdateAdaptiveWaveSettings();
        if (activeEnemies >= maxEnemies) return null;
        Transform chosenSpawn = GetRandomValidSpawnSpot(direction);
        if (chosenSpawn == null && direction == Vector2Int.zero && (campaignSettings == null || IsValid(spawnPoint)))
            chosenSpawn = spawnPoint;
        if (chosenSpawn == null && campaignSettings == null) return null;
        Vector3 position = chosenSpawn != null ? chosenSpawn.position : FindHiddenSpawn((Vector2)direction);
        Quaternion rotation = chosenSpawn != null ? chosenSpawn.rotation : Quaternion.identity;
        var pool = SelectEnemyPool(out bool elite);
        return pool == null ? null : ActivateEnemy(pool, elite, position, rotation);
    }

    public GameObject SpawnCampaignInvader(Vector3 position, bool tutorialTarget = false)
    {
        if (campaignSettings == null) return null;
        var pool = SelectEnemyPool(out bool elite);
        if (!tutorialTarget && !IsHiddenCampaignSpawn(position))
            position = FindHiddenSpawn(position - SpawnCenter);
        return pool != null ? ActivateEnemy(pool, elite, position, Quaternion.identity) : null;
    }

    private GameObject ActivateEnemy(IObjectPool<PoolCreator> selectedPool, bool elite, Vector3 position, Quaternion rotation, bool eliteWave = false)
    {
        PoolCreator enemy = selectedPool.Get();
        enemy.transform.SetParent(transform, true);
        enemy.transform.SetPositionAndRotation(position, rotation);

        Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            if (body.bodyType == RigidbodyType2D.Static)
                body.bodyType = RigidbodyType2D.Dynamic;
            if (CampaignMissionRuntime.Active?.CityRoutes != null)
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        enemy.GetComponent<EnemyHealth>()?.SetCampaignElite(elite, eliteWave);
        enemy.gameObject.SetActive(true);
        if (campaignTower != null)
        {
            if (enemy.TryGetComponent(out ChangeTarget targeting))
                targeting.SetNewTarget(campaignTower.transform);
            else
            {
                if (enemy.TryGetComponent(out EnemyAI ai)) ai.SetTarget(campaignTower.transform);
                if (enemy.TryGetComponent(out MoveTowardsPlayer chaser)) chaser.SetTarget(campaignTower.transform);
            }
            if (enemy.TryGetComponent(out EnemyTowerAttack attack)) attack.SetTargetTower(campaignTower);
        }
        activeEnemies++;
        return enemy.gameObject;
    }

    public void StartCampaignSpawning(CampaignMissionEnemies settings, float goalRadius,
        TowerController tower = null, PurificationReveal reveal = null, bool automatic = true)
    {
        StopAutomaticSpawning();
        campaignSettings = settings;
        campaignTower = tower;
        if (reveal != null) purificationManager = reveal;
        initialLightRadius = CurrentPressureRadius;
        campaignGoalRadius = goalRadius;
        campaignPools.Clear();
        waveMilestones.Clear();
        foreach (var enemy in finalEnemies)
            if (enemy.Key != null) enemy.Key.OnZeroHealth -= enemy.Value;
        finalEnemies.Clear();
        encounterPools.Clear();
        finalWaveSpawned = false;
        nextWaveMilestone = 0;
        skippedElite = -1;

        if (settings != null)
        {
            foreach (CampaignEnemyEntry entry in settings.enemies)
            {
                if (entry == null || entry.weight <= 0f || !ValidatePrefab(entry.prefab, "Campaign")) continue;
                campaignPools.Add((entry, PoolFor(entry.prefab)));
            }
            if (!automatic) return;

            foreach (var group in settings.eliteWave)
                if (ValidatePrefab(group.prefab, "Campaign elite")) PoolFor(group.prefab);
            foreach (var group in settings.finalWave)
                if (ValidatePrefab(group.prefab, "Campaign boss")) PoolFor(group.prefab);
            if (settings.eliteWave.Count > 0 && settings.eliteWaveRadius < goalRadius)
                waveMilestones.Add((Mathf.Max(initialLightRadius, settings.eliteWaveRadius), WaveKind.Elite));
            foreach (float radius in settings.waveRadii)
                if (radius >= initialLightRadius && radius < goalRadius)
                    waveMilestones.Add((radius, WaveKind.Regular));
            waveMilestones.Sort((left, right) => left.radius.CompareTo(right.radius));
            if (settings.finalWave.Count > 0) waveMilestones.Add((goalRadius, WaveKind.Final));

            IObjectPool<PoolCreator> PoolFor(GameObject prefab)
            {
                if (!encounterPools.TryGetValue(prefab, out var pool))
                {
                    pool = CreatePool(prefab);
                    encounterPools.Add(prefab, pool);
                }
                return pool;
            }
        }

        if (automatic && spawnOnStart) StartAutomaticSpawning();
    }

    private IObjectPool<PoolCreator> SelectEnemyPool(out bool elite)
    {
        elite = false;
        if (campaignSettings == null)
        {
            if (!EnsureLegacyPools()) return null;
            elite = elitePool != null && Random.Range(0f, 100f) < elitePercentege;
            return elite ? elitePool : regularPool;
        }

        float radius = CurrentPressureRadius;
        int delivered = CampaignMissionRuntime.Active?.SoulsDelivered ?? 0;
        float totalWeight = 0f;
        for (int i = 0; i < campaignPools.Count; i++)
        {
            CampaignEnemyEntry entry = campaignPools[i].entry;
            if (entry.minimumLightRadius <= radius) totalWeight += campaignSettings.SpawnWeight(entry, delivered);
        }
        if (totalWeight <= 0f) return null;

        float roll = Random.Range(0f, totalWeight);
        int selection = -1;
        for (int i = 0; i < campaignPools.Count; i++)
        {
            var candidate = campaignPools[i];
            if (candidate.entry.minimumLightRadius > radius) continue;
            float weight = campaignSettings.SpawnWeight(candidate.entry, delivered);
            if (weight <= 0f) continue;
            selection = i;
            roll -= weight;
            if (roll <= 0f) break;
        }
        return selection >= 0 ? campaignPools[selection].pool : null;
    }

    public void StopAutomaticSpawning()
    {
        WaveDirection = Vector2Int.zero;
        waveWarningEndsAt = 0f;
        waveRecoveryEndsAt = 0f;
        if (spawnRoutine == null)
            return;

        StopCoroutine(spawnRoutine);
        spawnRoutine = null;
    }

    public void StartAutomaticSpawning()
    {
        if (spawnRoutine != null || (campaignSettings == null && !EnsureLegacyPools())) return;
        if (campaignSettings != null && campaignPools.Count == 0) return;

        int initialCount = campaignSettings == null ? 1 :
            Mathf.Clamp(campaignSettings.initialEnemyCount, 0, campaignSettings.ActiveEnemyLimit(0f));
        if (GentleLanding) initialCount = Mathf.Min(initialCount, CampaignBalance.Current.difficulty.landingEnemyLimit);
        for (int i = 0; i < initialCount; i++)
            if (SpawnEnemy() == null) break;
        spawnRoutine = StartCoroutine(AutomaticSpawnLoop());
    }

    private bool GentleLanding => campaignSettings != null && CampaignMissionRuntime.Active &&
        CampaignMissionRuntime.Active.GentleLanding;

    private IEnumerator AutomaticSpawnLoop()
    {
        int spawnsSinceGroup = 0;
        float landing = Time.time;
        var landingSettings = CampaignBalance.Current.difficulty;
        if (GentleLanding) yield return new WaitForSeconds(landingSettings.landingDelay);
        while (true)
        {
            UpdateAdaptiveWaveSettings();
            bool recovering = Time.time < waveRecoveryEndsAt;
            yield return new WaitForSeconds(Mathf.Max(0.1f, spawnInterval) * (recovering ? 2f : 1f) *
                (GentleLanding ? landingSettings.IntervalFactor(Time.time - landing) : 1f));
            // Siege continues after the light is full and the last milestone has been cleared.
            // The mission stops this routine when its countdown ends.
            if (campaignSettings != null && CurrentPressureRadius >= campaignGoalRadius && CanFinishCampaign &&
                CampaignMissionRuntime.Active?.Task?.Kind != Contract.Siege) yield break;
            if (nextWaveMilestone == skippedElite) nextWaveMilestone++;
            if (Time.time >= waveRecoveryEndsAt && nextWaveMilestone < waveMilestones.Count &&
                CurrentPressureRadius >= WaveMilestoneRadius(nextWaveMilestone) &&
                (waveMilestones[nextWaveMilestone].kind != WaveKind.Elite || CampaignMissionRuntime.Active?.Delivering != true))
            {
                Transform point = GetRandomValidSpawnSpot();
                Vector2Int direction = point != null ? DirectionOf(point) : DirectionOf(FindHiddenSpawn(Vector2.up));
                spawnsSinceGroup = 0;
                yield return RunAnnouncedWave(direction);
                continue;
            }
            if (SpawnEnemy() == null || recovering || campaignSettings == null || (GentleLanding && Time.time - landing < landingSettings.landingReinforcementDelay) ||
                campaignSettings.spawnsBetweenReinforcements <= 0 || CurrentPressureRadius < campaignSettings.minimumReinforcementRadius)
                continue;
            if (++spawnsSinceGroup < campaignSettings.spawnsBetweenReinforcements) continue;

            spawnsSinceGroup = 0;
            for (int i = 0; i < campaignSettings.extraEnemiesInGroup; i++)
                if (SpawnEnemy() == null) break;
        }
    }

    private IEnumerator RunAnnouncedWave(Vector2Int direction)
    {
        WaveDirection = direction;
        float warning = Mathf.Max(0.5f, campaignSettings.waveWarningSeconds);
        waveWarningEndsAt = Time.time + warning;
        if (!IsEliteWaveAnnounced)
        {
            if (IsSurroundWaveAnnounced || IsBossWaveAnnounced)
                CampaignAudio.Play(CampaignSound.Surround, .35f, pan: IsSurroundWaveAnnounced ? 0f : direction.x * .35f);
            else
                CampaignAudio.Play(CampaignSound.Wave, .32f, .022f, pan: direction.x * .6f, pitch: 1f + direction.y * .07f);
        }
        yield return new WaitForSeconds(warning);

        UpdateAdaptiveWaveSettings();
        bool final = IsFinalBossWave(nextWaveMilestone);
        bool encounter = IsEliteWave(nextWaveMilestone);
        var groups = final ? campaignSettings.finalWave : campaignSettings.eliteWave;
        int count = encounter ? 0 : Mathf.Clamp(campaignSettings.waveEnemyCount, 1, maxEnemies);
        if (encounter)
            foreach (var group in groups) count += Mathf.Max(1, group.count);
        // The announced elite formation is a single event. Waiting for a completely empty
        // field when its size exceeds the normal cap can leave the warning up indefinitely.
        while (!encounter && activeEnemies + count > Mathf.Max(maxEnemies, count))
        {
            yield return null;
            UpdateAdaptiveWaveSettings();
        }

        if (encounter)
        {
            if (final) CampaignMissionRuntime.Active?.BeginFinalDefense();
            foreach (var group in groups) SpawnEncounterGroup(group, direction, final);
            // A purified planet has a second assault. Completion already waits for every
            // tracked boss, so never insert a timer after the last kill.
            if (final && CampaignMissionRuntime.Active?.IsRepeatDefense == true)
            {
                WaveDirection = Vector2Int.zero;
                // Keep the first group alive as the gate for the second. Overlapping both
                // boss groups would double damage pressure without extending the fight.
                float nextReinforcement = Time.time;
                int side = 1;
                while (finalEnemies.Count > 0)
                {
                    if (activeEnemies < maxEnemies && Time.time >= nextReinforcement)
                    {
                        SpawnEnemy(direction * side);
                        side = -side;
                        nextReinforcement = Time.time + .55f;
                    }
                    yield return null;
                }
                WaveDirection = -direction;
                waveWarningEndsAt = Time.time + warning;
                CampaignAudio.Play(CampaignSound.Surround, .35f);
                while (Time.time < waveWarningEndsAt)
                {
                    if (activeEnemies < maxEnemies) SpawnEnemy(direction);
                    yield return new WaitForSeconds(.33f);
                }
                foreach (var group in groups) SpawnEncounterGroup(group, -direction, true);
            }
            if (final) finalWaveSpawned = true;
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                if (i > 0) yield return new WaitForSeconds(.25f);
                if (SpawnEnemy(direction) == null) break;
            }
        }
        nextWaveMilestone++;
        waveRecoveryEndsAt = Time.time + Mathf.Max(0f, campaignSettings.waveRecoverySeconds);
        WaveDirection = Vector2Int.zero;
        waveWarningEndsAt = 0f;
    }

    private void SpawnEncounterGroup(CampaignWaveGroup group, Vector2Int direction, bool final)
    {
        if (!encounterPools.TryGetValue(group.prefab, out var pool)) return;
        int count = Mathf.Max(1, group.count);
        bool packed = !final && !group.surround && count >= 6;
        Transform origin = packed ? GetRandomValidSpawnSpot(direction) : null;
        Vector3 anchor = packed ? (origin ? origin.position : FindHiddenSpawn((Vector2)direction)) : Vector3.zero;
        int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
        for (int i = 0; i < count; i++)
        {
            Vector3 outward = (Vector3)(Vector2)direction;
            Transform point = null;
            if (group.surround)
                outward = Quaternion.Euler(0, 0, 360f * i / count) * outward;
            else if (!packed)
                point = GetRandomValidSpawnSpot(direction);

            Vector3 position = packed ? anchor : point != null ? point.position : FindHiddenSpawn(outward);
            if (packed)
                position += outward * (i / columns * .58f) +
                    new Vector3(-outward.y, outward.x) * ((i % columns - (columns - 1) * .5f) * .58f);
            else if (!group.surround && count > 1)
                position += new Vector3(-outward.y, outward.x) * ((i - (count - 1) * .5f) * .55f);
            if (!IsHiddenCampaignSpawn(position)) position = FindHiddenSpawn(outward);
            var enemy = ActivateEnemy(pool, true, position, Quaternion.identity, eliteWave: !final).GetComponent<EnemyHealth>();
            var introduction = CampaignMissionRuntime.Active?.BossIntroduction;
            var sprite = enemy.GetComponent<SpriteRenderer>();
            if (!final)
            {
                introduction?.TrackElite(sprite);
                continue;
            }
            CampaignMissionRuntime.Active?.TrackBoss(enemy, sprite);
            if (i == 0 && enemy.enemyData) CampaignAudio.HeavyEnemy(enemy.enemyData.EnemyName, true);
            void OnDefeated()
            {
                enemy.OnZeroHealth -= OnDefeated;
                finalEnemies.Remove(enemy);
                introduction?.Forget(sprite);
            }
            finalEnemies.Add(enemy, OnDefeated);
            enemy.OnZeroHealth += OnDefeated;
        }
    }

    public float FarthestSpawnDistance(Vector2 origin)
    {
        float distance = spawnPoint != null ? Vector2.Distance(origin, spawnPoint.position) : 0f;
        foreach (Transform point in spawnPoints)
            if (point != null) distance = Mathf.Max(distance, Vector2.Distance(origin, point.position));
        return distance;
    }

    private float CurrentLightRadius => purificationManager != null ? Mathf.Max(0f, purificationManager.Radius) : 0f;
    private float CurrentPressureRadius => campaignSettings != null && CampaignMissionRuntime.Active != null
        ? CampaignMissionRuntime.Active.EnemyPressureRadius : CurrentLightRadius;

    private void UpdateAdaptiveWaveSettings()
    {
        float radius = CurrentPressureRadius;
        if (campaignSettings != null)
        {
            float growth = radius - initialLightRadius;
            spawnInterval = campaignSettings.SpawnInterval(growth);
            maxEnemies = campaignSettings.ActiveEnemyLimit(growth);
            return;
        }

        float safeDivisor = Mathf.Max(0.01f, divSpawnInterval);

        // Requested formula: interval = 4.5 - ceil(radius) / divSpawnInterval.
        if (radius <= 17f)
        {
            spawnInterval = Mathf.Max(0.2f, 4.5f - Mathf.Ceil(radius) / safeDivisor);
        }
        else 
        {
            spawnInterval = Mathf.Max(0.2f, 1.9f - Mathf.Ceil(radius) / 20);
        }
            
        maxEnemies = Mathf.Min(Mathf.Max(1, 2 + Mathf.FloorToInt(radius * Mathf.Max(0f, mulMaxEnemies))),limitOfActiveEnemies);
        if (radius <= 3.6f)
        {
            elitePercentege = 0f;
        }
        else 
        {
            elitePercentege = Mathf.Clamp(1f + Mathf.Floor(radius), 0f, 100f);
        }
           // elitePercentege = radius <= 3.6f ? 0f : Mathf.Clamp(1f + Mathf.Floor(radius), 0f, 100f);
    }

    private IObjectPool<PoolCreator> CreatePool(GameObject prefab)
    {
        IObjectPool<PoolCreator> createdPool = null;
        createdPool = new ObjectPool<PoolCreator>(
            () => CreateEnemy(prefab, createdPool),
            OnTakeFromPool,
            OnReturnToPool,
            OnDestroyPooledEnemy,
            collectionCheck: true,
            defaultCapacity: Mathf.Max(1, maxInactive),
            maxSize: Mathf.Max(1, maxInactive));
        return createdPool;
    }

    private PoolCreator CreateEnemy(GameObject prefab, IObjectPool<PoolCreator> owningPool)
    {
        PoolCreator enemy = Instantiate(prefab, inactivePoolRoot).GetComponent<PoolCreator>();
        enemy.gameObject.SetActive(false);
        enemy.SetPool(owningPool);
        return enemy;
    }

    private void OnTakeFromPool(PoolCreator enemy)
    {
        enemy.gameObject.SetActive(false);
    }

    private void OnReturnToPool(PoolCreator enemy)
    {
        activeEnemies = Mathf.Max(0, activeEnemies - 1);
        enemy.gameObject.SetActive(false);
        enemy.transform.SetParent(inactivePoolRoot, false);
    }

    private static void OnDestroyPooledEnemy(PoolCreator enemy)
    {
        if (enemy != null)
            Destroy(enemy.gameObject);
    }

    private bool ValidatePrefab(GameObject prefab, string role)
    {
        if (prefab == null)
        {
            Debug.LogError($"{nameof(EnemySpawnManager)} on {name} needs a {role} enemy prefab.", this);
            return false;
        }

        if (prefab.GetComponent<PoolCreator>() == null || prefab.GetComponent<EnemyHealth>() == null)
        {
            Debug.LogError($"{role} enemy prefab '{prefab.name}' must have PoolCreator and EnemyHealth components.", prefab);
            return false;
        }

        return true;
    }

    private Vector2Int DirectionOf(Transform point) => DirectionOf(point.position);

    private Vector2Int DirectionOf(Vector3 point)
    {
        Vector2 offset = point - SpawnCenter;
        if (Mathf.Abs(offset.x) > Mathf.Abs(offset.y))
            return offset.x >= 0f ? Vector2Int.right : Vector2Int.left;
        return offset.y >= 0f ? Vector2Int.up : Vector2Int.down;
    }

    private Transform GetRandomValidSpawnSpot(Vector2Int direction = default)
    {
        validSpawnPoints.Clear();
        Transform nearest = null;
        float nearestDistance = float.PositiveInfinity;
        Transform lightCenter = centerLocation != null ? centerLocation : purificationManager?.transform;
        float bandStart = MinimumSpawnDistance;
        float bandEnd = bandStart + (campaignSettings != null ? Mathf.Max(0.1f, campaignSettings.spawnBandWidth) : 0f);

        foreach (Transform target in spawnPoints)
        {
            if (target == null || (direction != Vector2Int.zero && DirectionOf(target) != direction)) continue;
            float distance = lightCenter != null ? Vector2.Distance(lightCenter.position, target.position) : float.PositiveInfinity;
            if (distance < bandStart || (campaignSettings != null && !IsHiddenCampaignSpawn(target.position))) continue;
            if (campaignSettings != null && lightCenter != null)
            {
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = target;
                }
                if (distance > bandEnd) continue;
            }
            validSpawnPoints.Add(target);
        }

        if (validSpawnPoints.Count == 0)
            return nearest;

        return validSpawnPoints[Random.Range(0, validSpawnPoints.Count)];
    }

    private Vector3 SpawnCenter => centerLocation != null ? centerLocation.position : transform.position;

    private bool IsHiddenCampaignSpawn(Vector3 position)
    {
        if (Vector2.Distance(SpawnCenter, position) < MinimumSpawnDistance) return false;
        var routes = CampaignMissionRuntime.Active?.CityRoutes;
        if (routes != null && !routes.CanSpawn(position)) return false;
        var player = CampaignMissionRuntime.Active?.SpawnPlayer;
        if (player != null && Vector2.Distance(player.position, position) < 5f) return false;
        var camera = Camera.main;
        if (camera == null) return true;
        Vector3 view = camera.WorldToViewportPoint(position);
        return view.z <= 0f || view.x < -.06f || view.x > 1.06f || view.y < -.06f || view.y > 1.06f;
    }

    private Vector3 FindHiddenSpawn(Vector2 preferred)
    {
        if (preferred.sqrMagnitude < .01f) preferred = Random.insideUnitCircle.normalized;
        if (preferred.sqrMagnitude < .01f) preferred = Vector2.up;
        float radius = MinimumSpawnDistance + .75f;
        var routes = CampaignMissionRuntime.Active?.CityRoutes;
        bool bounded = routes != null && routes.Bounded;
        int samples = bounded ? 32 : 8;
        Vector3 candidate;
        do
        {
            for (int i = 0; i < samples; i++)
            {
                // Search both sides of the requested heading on a finite ice shelf.
                int offset = bounded ? ((i % 2 == 0) ? -i / 2 : (i + 1) / 2) : i;
                var direction = Quaternion.Euler(0f, 0f, offset * (360f / samples)) * preferred.normalized;
                candidate = SpawnCenter + direction * radius;
                if (IsHiddenCampaignSpawn(candidate)) return candidate;
            }
            radius += 2f;
        } while (!bounded || radius <= Vector2.Distance(SpawnCenter, routes.FarthestPoint));
        return routes.FarthestPoint;
    }

    private float MinimumSpawnDistance
    {
        get
        {
            float radius = campaignSettings != null && CampaignMissionRuntime.Active != null
                ? CampaignMissionRuntime.Active.EnemySpawnBoundary
                : CurrentLightRadius;
            return radius + extraMargin;
        }
    }

    /// <summary>A valid spawn point is beyond the active light boundary plus margin.</summary>
    private bool IsValid(Transform targetToCheck)
    {
        if (targetToCheck == null)
            return false;

        Transform lightCenter = centerLocation != null
            ? centerLocation
            : purificationManager != null ? purificationManager.transform : null;
        if (lightCenter == null)
            return true;

        return campaignSettings != null ? IsHiddenCampaignSpawn(targetToCheck.position) :
            Vector2.Distance(lightCenter.position, targetToCheck.position) >= MinimumSpawnDistance;
    }
}
