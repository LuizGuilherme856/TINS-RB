using System.Collections;
using System.Collections.Generic;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    public static class CampaignCombatRules
    {
        public static int RoundsPerShot(GunData gun)
        {
            int extra = Mathf.RoundToInt(CampaignMissionRuntime.Active?.SkillEffect(CampaignSkillEffectType.ScatterShot).y ?? 0f);
            return Mathf.Max(1, gun.GetAmmoConsumedPerShot() + extra);
        }

        public static bool IsCampaignMission { get; private set; }
        private static float baseEnemySpeedMultiplier = 1f;
        public static float EnemySpeedMultiplier =>
            baseEnemySpeedMultiplier * (CampaignMissionRuntime.Active?.OpeningEnemySpeedFactor ?? 1f);
        public static float EnemyHealthMultiplier { get; private set; } = 1.5f;
        public static void SetMissionActive(bool active, float enemySpeedMultiplier = 1f, float enemyHealthMultiplier = 1.5f)
        {
            IsCampaignMission = active;
            baseEnemySpeedMultiplier = active ? Mathf.Max(0.1f, enemySpeedMultiplier) : 1f;
            EnemyHealthMultiplier = active ? Mathf.Max(0.01f, enemyHealthMultiplier) : 1f;
        }
    }

    [DefaultExecutionOrder(900)]
    public sealed partial class CampaignMissionRuntime : MonoBehaviour
    {
        [SerializeField] private CampaignCatalog catalog;
        [SerializeField] private TowerController tower;
        [SerializeField] private TowerCrystalDeposit deposit;
        [SerializeField] private PurificationReveal lightReveal;
        [SerializeField] private Health playerHealth;
        [SerializeField] private BlueCrystalInventory soulInventory;
        [SerializeField] private TMP_Text missionLabel;
        [SerializeField] private TMP_Text objectiveLabel;
        [SerializeField] private CampaignDeathScreen deathScreenPrefab;
        [SerializeField, Min(0f)] private float resultReturnDelay = 3f;
        [Header("Extração")]
        [SerializeField] private Sprite extractionArrow;
        [SerializeField] private Vector2 extractionOffset = new Vector2(0f, -3.2f);
        [SerializeField, Min(.25f)] private float extractionRadius = 1f;
        [SerializeField, Min(1)] private int soulsPerDrop = 1;
        [SerializeField] private CampaignFlashHUD flashHud;
        [SerializeField] private CampaignTowerHealthHUD towerHealthHud;
        [SerializeField] private CampaignMissionTimeline missionTimeline;
        [SerializeField] private CampaignMissionTutorial tutorial;
        [Header("Defeat Transition")]
        [SerializeField, Min(0.1f)] private float defeatTransitionDuration = .85f;
        [Header("Campaign Tower")]
        [Tooltip("Campaign starting and maximum life, before the Reinforced Tower upgrade. TowerSO controls immunity.")]
        [SerializeField, Min(1)] private int towerBaseMaxLife = 5;
        [SerializeField, Min(1)] private int soulsPerTowerHeal = 10;
        [Header("Depósitos de recursos")]
        [SerializeField, Tooltip("Optional scene objects in collection order. The tutorial hides this group.")]
        private Transform sceneCaches;
        [SerializeField, Min(.01f)] private float cacheInteractionRadius = 1.25f;
        [SerializeField, Min(.1f)] private float cacheTimingDuration = 1.5f;
        [Header("Purification Burst")]
        [SerializeField] private AudioClip purificationBurstSound;
        [SerializeField, Min(0.1f)] private float purificationBurstDuration = 0.9f;
        [SerializeField, Min(0f)] private float corpseThrowDistance = 5f;
        private readonly List<GameObject> corpses = new();
        private readonly Dictionary<CampaignSkillEffectType, Vector2> skillEffects = new();
        private CampaignDefenseUpgrades defenses;
        internal int FurnaceRank { get; private set; }
        public float SuperCriticalChance { get; private set; }
        internal AvenueCoop Duo { get; private set; }
        internal int CarriedSouls => (soulInventory ? soulInventory.Count : 0) + (Duo ? Duo.GuestInventory.Count : 0);
        public BlueCrystalInventory CrystalCollector => resolved ? null : soulInventory;
        internal BlueCrystalInventory CollectorAt(Vector2 point) =>
            resolved ? null : Duo ? Duo.NearestCollector(point) : soulInventory;
        public Vector2 SkillEffect(CampaignSkillEffectType effect) =>
            skillEffects.TryGetValue(effect, out Vector2 value) ? value : Vector2.zero;
        public void DeployDashDecoy(Vector3 position)
        {
            if (resolved) return;
            defenses?.DeployDecoy(position);
            if (HasUpgrade(MissionUpgradeEffect.FrostStep)) Pulse(position, 3f, Cold, 0, 1.25f);
            if (Has(CampaignSkillEffectType.SolarWake)) StartCoroutine(DashTrail());
        }
        public void DeployFlashTurret(Vector3 position)
        {
            if (!resolved) defenses?.DeployTurret(position);
        }

        public void OnEliteDefeated()
        {
            if (!resolved)
                playerCharges?.RestoreUses(Mathf.RoundToInt(SkillEffect(CampaignSkillEffectType.EliteFlashRecovery).x));
        }
        private BeamMeleeUsesManager playerCharges;
        private CampaignProfile profile;
        private CampaignPlanet planet;
        private CampaignMissionEnemies expeditionEnemies;
        internal WorldSignal Signals { get; private set; }
        private int surfaceNode=-1;
        internal ExpeditionTask Task { get; private set; }
        internal bool GentleLanding { get; private set; }
        internal bool Delivering => deposit && deposit.IsDepositing;
        internal void CreditDelivery(float start, float end)
        {
            if (spawner && Task?.Kind == Contract.Defense && !Duo)
                spawner.CreditDelivery(start, end);
        }
        [SerializeField] private CampaignDarknessBands darkness;
        [SerializeField] private EnemySpawnManager spawner;
        [SerializeField] private GlobalStats statsDefinition;
        [SerializeField] private RuneInventory runes;
        private CampaignResourceCaches resourceCaches;
        private CampaignCatRescue rescueCat;
        private CatCouriers couriers;
        private GraveyardShift.Gameplay.SkillCheckBar cacheTiming;
        private PlayerInputHandler playerInput;
        private CampaignExpeditionResult victory;
        private CampaignExtractionBeam extractionBeam;
        internal CampaignExtractionBeam Extraction => extractionBeam;
        private PixelVoidMusic music;
        private CampaignMissionPause missionPause;
        private CampaignMissionBonus bonuses;
        internal bool ChoosingBonus => bonuses?.Blocking == true;
        private bool teachDash;
        private bool teachRecharge;

        internal bool TryRequestPause(PlayerInputHandler source)
        {
            if (!BossIntroduction.HidingHud && source == playerInput && !source.PauseInputBlocked && !CampaignJourneyPopup.IsOpen &&
                !CampaignMissionVignette.IsLoading && (!resolved || AwaitingExtraction))
            {
                if (missionPause == null) missionPause = CampaignMissionPause.Create(this, source, missionLabel);
                if (!missionPause.isActiveAndEnabled || !CampaignControls.Submitting) missionPause.Toggle();
            }
            return true;
        }
        internal bool Boarding { get; private set; }
        private int initialWave;
        private int soulsCollected;
        private int soulsBeforeDefense = -1;
        internal void BeginFinalDefense()
        {
            if (IsRepeatDefense && soulsBeforeDefense < 0) soulsBeforeDefense = soulsCollected;
        }
        private float defenseTime;
        private int lastInventoryCount;
        private bool resolved;
        private bool newlyPurified;
        private float? timeScaleBeforeDefeat;
        private MMTimeManager defeatTimeManager;
        private GameObject defeatFade;

        public static CampaignMissionRuntime Active { get; private set; }
        internal void TrackBoss(EnemyHealth enemy, SpriteRenderer sprite)
        {
            if (!Duo)
            {
                SetVariant(enemy,Foe.Champion);
                enemy.AddToMaxHealth(enemy.maxHealth*.65f);
            }
            BossIntroduction.Track(sprite, enemy.enemyData ? enemy.enemyData.EnemyName : null,
                missionLabel && missionLabel.canvas ? missionLabel.canvas.rootCanvas : null);
            if (missionLabel && sprite)
                CampaignBossHealthBar.Create(missionLabel.canvas.rootCanvas, enemy, sprite, darkness, lightReveal);
        }

        internal CampaignBossIntroduction BossIntroduction { get; } = new();
        private FurnaceArrival arrival;
        public bool FurnaceReady => !arrival || arrival.Ready;
        public Transform DefenseCore => tower != null ? tower.transform : null;
        public PurificationReveal TowerLight => lightReveal;
        internal bool AlternateTrail => surfaceNode == 4;
        internal SacrificeHeart Heart { get; private set; }
        internal Transform EnemyTarget => Field?.Trail?.Cat.Transform ?? DefenseCore;
        internal float EnemySpawnBoundary => Field?.Trail != null ? 6.5f : darkness != null ? darkness.BreuRadius : lightReveal.Radius;
        internal Transform SpawnPlayer => playerHealth != null ? playerHealth.transform : null;
        internal float EnemyPressureRadius => Field?.Pressure ?? (lightReveal != null ? lightReveal.Radius : 0f);
        internal float OpeningEnemySpeedFactor => !IsIntroMission && planet?.enemySettings is CampaignMissionEnemies settings
            ? settings.SpeedFactorForLightGrowth(EnemyPressureRadius - planet.initialLightRadius)
            : 1f;
        internal float ProjectedPurificationRadius => Field?.Preview ?? (!resolved && deposit != null
            ? deposit.ProjectedRadius(CarriedSouls)
            : EnemyPressureRadius);
        internal bool AwaitingExtraction => extractionBeam != null && !Boarding;
        internal Vector2 OffsetToExtraction => extractionBeam != null
            ? (Vector2)(extractionBeam.transform.position - playerHealth.transform.position) : Vector2.zero;
        public int Wave => Mathf.Max(1, 1 + Mathf.FloorToInt(EnemyPressureRadius / 3f));
        public CampaignPlanet Planet => planet;
        public int SoulsCollected => soulsCollected;
        internal void SyncViewer(int collected, int delivered, int life, float radius)
        {
            soulsCollected = collected;
            if (deposit) deposit.SyncDelivered(delivered);
            tower.currentLife = life;
            lightReveal.Radius = radius;
        }
        internal int CoreLife => tower.currentLife;
        public bool IsResolved => resolved;
        internal int EnemiesDefeated { get; private set; }
        internal CampaignCityRoutes CityRoutes { get; private set; }
        internal KeplerWeather Weather { get; private set; }

        private int recordedSouls, recordedCaches, perfectRecharges, bonusesChosen;
        private bool furnaceHit;

        private int enemySequence;
        private bool splitting;
        internal readonly List<PlanetFoe> Sentries = new();
        internal void SpawnVariant(EnemyHealth unit)
        {
            if (Heart || IsIntroMission || planet.id == "velaria" || Duo || !Signals || !planet.enemySettings || resolved || splitting) return;
            int serial=++enemySequence;
            if (!unit.IsCampaignElite && serial % 3 != 0) return;
            SetVariant(unit,PlanetFoe.Resident(planet.id, (serial/3)%2==0));
        }

        private string SpecimenKey(Foe type) => type==Foe.Champion?"boss-"+planet.id:type.ToString().ToLowerInvariant();

        private void SetVariant(EnemyHealth unit,Foe kind)
        {
            if (!unit.Variant) unit.Variant=unit.gameObject.AddComponent<PlanetFoe>();
            unit.Variant.Assign(this,unit,kind);
            profile.logbook.Seen(SpecimenKey(kind),false);
            if(kind==Foe.Sentry)Sentries.Add(unit.Variant);
        }

        internal void Infest() { if (!Heart && tower && !resolved) (Field?.Trail?.Pack ?? Field?.OnlineCore ?? tower).TryTakeDamageFromEnemy(1); }
        internal void RepelExplorer(Vector2 origin)
        {
            if (resolved || !playerHealth || playerHealth.invulnerable_dash ||
                !playerHealth.TryGetComponent(out Rigidbody2D body)) return;
            var away = body.position - origin;
            if (away.sqrMagnitude < .001f) away = body.position - (Vector2)DefenseCore.position;
            body.AddForce(away.normalized * (5f * body.mass * playerHealth.IncomingImpulseScale), ForceMode2D.Impulse);
        }
        internal void SpawnSplit(Vector2 point) => StartCoroutine(SplitAfterDeath(point));
        private IEnumerator SplitAfterDeath(Vector2 point)
        {
            yield return new WaitForSeconds(.4f);
            if (!spawner || resolved)yield break;
            splitting=true;
            try
            {
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 p=point+Vector2.right*(.6f*side);
                    if(CityRoutes!=null && !CityRoutes.CanSpawn(p))p=point;
                    var child=spawner.SpawnCampaignInvader(p,true);
                    if(child && child.TryGetComponent<EnemyHealth>(out var unit))
                    {
                        unit.SetMaxHealth(Mathf.Max(1,unit.maxHealth*.4f));
                        unit.ReplenishHealth();
                    }
                }
            }
            finally { splitting=false; }
        }

        private bool pendingReloadLesson;
        internal void RegisterShot(GunManager weapon)
        {
            if (resolved || profile == null) return;
            profile.logbook.shots++;
            if (IsIntroMission && !profile.HasJourneyHint("intro-reload") && weapon && weapon.Ammo != null &&
                weapon.Ammo.Rounds <= 1 + Mathf.CeilToInt(weapon.gunData.GetMaxAmmoOnClip() * .2f))
                pendingReloadLesson = true;
        }

        internal void RegisterKill(EnemyHealth enemy)
        {
            if (resolved) return;
            EnemiesDefeated++;
            UpgradeKill(enemy);
            if (profile == null) return;
            profile.logbook.kills++;
            if(enemy.Variant && enemy.Variant.enabled)
                profile.logbook.Seen(SpecimenKey(enemy.Variant.Kind),true);
            profile.achievements.Kill(EnemiesDefeated);
            if (profile.achievements.HasNew) profile.Save();
        }

        internal void RegisterPerfectRecharge(BeamMeleeUsesManager source)
        {
            if (resolved || profile == null || source != playerCharges) return;
            if (flashHud) flashHud.Perfect();
            profile.achievements.PerfectRecharge(++perfectRecharges);
            if (profile.achievements.HasNew) profile.Save();
        }

        private void TrackAchievements()
        {
            int delivered = SoulsDelivered;
            int opened = resourceCaches?.Opened ?? 0;
            if (delivered == recordedSouls && opened == recordedCaches) return;
            if (delivered > recordedSouls)
                profile.achievements.Deliver(delivered - recordedSouls, delivered);
            if (opened > recordedCaches) profile.achievements.OpenCaches(opened - recordedCaches);
            recordedSouls = delivered;
            recordedCaches = opened;
            if (!resolved && profile.achievements.HasNew) profile.Save();
        }
        public CampaignProfile Profile => profile;
        public bool IsIntroMission { get; private set; }
        internal int SoulsPerHeal
        {
            get
            {
                int rank = Mathf.RoundToInt(SkillEffect(CampaignSkillEffectType.FurnaceRepair).x);
                return rank > 0 ? Mathf.Max(1, soulsPerTowerHeal + 1 - rank) : 0;
            }
        }
        internal void ResumeAfterUpgrade() => deposit?.ResumeAfterUpgrade();
        internal Transform HeartsTarget => towerHealthHud ? towerHealthHud.HintTarget : null;
        internal bool IsRepeatDefense => !IsIntroMission && profile != null && profile.IsPurified(planet);
        internal int UntilNextHeal => deposit ? deposit.UntilNextHeal : 0;
        internal float ExtractionBoundary { get; private set; }
        public int SoulsDelivered => (deposit != null ? deposit.SoulsDelivered : 0)+(Field?.Delivered??0);

        public static void TryDropSoul(EnemyHealth enemy)
        {
            CampaignMissionRuntime active = Active;
            if (active == null || active.resolved || active.planet == null) return;
            if (active.IsIntroMission)
            {
                active.tutorial.DropSoul(enemy, active.profile);
                return;
            }
            float chance = active.planet.SoulChance(active.SkillEffect(CampaignSkillEffectType.SoulDropChance).x);
            if (chance <= 0f || (chance < 1f && Random.value >= chance)) return;
            BlueCrystalPickup.Spawn(enemy.transform.position, active.soulsPerDrop);
        }

        public void TrackCorpse(GameObject corpse)
        {
            corpses.RemoveAll(existing => existing == null);
            corpses.Add(corpse);
        }

        private void Awake()
        {
            Active = this;
            cacheTiming = CampaignResourceCaches.PrepareTiming(transform);
            CampaignCombatRules.SetMissionActive(true);
        }

        private MissionCompleteBanner victoryBanner;

        private void Start()
        {
            if (catalog == null) catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            bool trial = AvenueCoop.ConsumeLaunch(gameObject.scene.name);
            surfaceNode=CampaignTravel.Node;
            Mode = CampaignTravel.Requested;
            string planetId = CampaignTravel.ConsumeMission();
            // Direct Play in the editor also uses the planet that belongs to the open scene.
            bool isVelaria = CampaignTravel.IsVelariaScene(gameObject.scene.name);
            if (isVelaria) planetId = "velaria";
            else if (string.IsNullOrEmpty(planetId)) planetId = "nivora";
            else if (!CampaignEdition.Includes(planetId) || planetId == "velaria")
            {
                Debug.LogError("Invalid destination for this campaign scene: " + planetId, this);
                CampaignCombatRules.SetMissionActive(false);
                enabled = false;
                return;
            }
            planet = catalog != null ? catalog.GetPlanet(planetId=="sun"?"varkora":planetId) : null;
            if (planet == null || tower == null || lightReveal == null || playerHealth == null)
            {
                Debug.LogError("Campaign mission references or selected planet are missing.", this);
                CampaignCombatRules.SetMissionActive(false);
                enabled = false;
                return;
            }
            victoryBanner = new MissionCompleteBanner();
            PixelVoidMusic.StopLegacyTrack(this, catalog);
            profile = trial ? CampaignProfile.AvenueTrial(catalog, ShipCrew.HostWeapon) : CampaignProfile.Load();
            if(trial || !profile.logbook.Finished || CampaignEdition.Demo)Mode=FlightMode.Campaign;
            if(planetId=="sun")
            {
                if(!SolarFinale.Ready(catalog,profile))
                {
                    enabled=false;
                    CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene);
                    return;
                }
                planet=SolarFinale.Destination(planet);
            }
            if (trial)
            {
                Duo = gameObject.AddComponent<AvenueCoop>();
                Duo.Initialize(this, playerHealth, missionLabel);
            }
            bool profileChanged = profile.EnsurePurchaseLedger(catalog.skills);
            if (isVelaria && profile.lastVelariaScene != gameObject.scene.name)
            {
                profile.lastVelariaScene = gameObject.scene.name;
                profileChanged = true;
            }
            if (profile.lastVisitedPlanetId != planet.id)
            {
                profile.lastVisitedPlanetId = planet.id;
                profileChanged = true;
            }
            // A cat is an optional encounter during the refuge defense, never a separate contract.
            bool refuge = surfaceNode == 2 && SurfaceNode.UsesMap(planet.id);
            string coat = planet.id=="sun" || (surfaceNode>=0 && planet.id!="velaria" && !refuge) ? null :
                profile.PrepareCat(planet, ref profileChanged, refuge);
            if (profileChanged) profile.Save();

            IsIntroMission = !profile.IntroVictoryClaimed && planet.id == "velaria";
            planet = planet.CopyForMission();
            if (IsIntroMission)
            {
                planet.lightGrowthPerSoul = tutorial.LightGrowthPerSoul;
                planet.missionTargetRadius = planet.initialLightRadius + CampaignMissionTutorial.SoulGoal * planet.lightGrowthPerSoul;
                planet.rewardPerMission = 0;
                planet.resourceCacheCount = 0;
            }
            // Set the win threshold before Radius, whose setter can invoke the win event.
            lightReveal.WinRadius = planet.missionTargetRadius;
            lightReveal.Radius = planet.initialLightRadius;
            if (darkness == null) darkness = FindFirstObjectByType<CampaignDarknessBands>();
            int victories = profile.MissionsOn(planet.id);
            var objective = planet.id=="sun" ? Contract.Sun : Mode switch {
                FlightMode.Survival=>Contract.Survival,
                FlightMode.Weapon=>Contract.Weapon,
                _=>surfaceNode>=0 && SurfaceNode.UsesMap(planet.id)
                    ? SurfaceNode.Map[surfaceNode].Kind
                    : ExpeditionTask.For(planet.id,victories)
            };
            bool exploring = objective == Contract.Expedition;
            bool sacrifice = objective == Contract.Sacrifice;
            var companion = exploring ? profile.TrailCat() : null;
            if (exploring && companion == null)
            {
                enabled = false;
                CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene);
                return;
            }
            string firstMode = "mode-" + objective;
            GentleLanding = !Duo && !IsIntroMission && (planet.id == "nivora" ||
                objective != Contract.Defense && !profile.HasJourneyHint(firstMode));
            if (GentleLanding) profile.MarkJourneyHint(firstMode);
            Signals = new GameObject("Mission signals").AddComponent<WorldSignal>();
            Signals.transform.SetParent(transform, true);
            darkness?.ConfigurePlanet(planet, victories);
            if (darkness && darkness.SceneScenery && darkness.SceneScenery.TryGetComponent<FrontierTerrain>(out var frontier))
                frontier.Bind(this, playerHealth);
            if (planet.id == "nivora" && darkness && darkness.SceneScenery &&
                darkness.SceneScenery.TryGetComponent(out KeplerTerrain ice))
            {
                Weather = ice.gameObject.AddComponent<KeplerWeather>();
                Weather.Initialize(this, ice, playerHealth.transform, victories);
            }
            if (darkness != null && darkness.SceneScenery != null)
                CityRoutes = CampaignCityRoutes.Build(darkness.SceneScenery, tower.transform.position);
            bool cachesEnabled = !sacrifice && !exploring && darkness != null && planet.resourceCacheCount > 0 && planet.resourceCacheSprite != null &&
                catalog.depletedCacheSprite != null && !string.IsNullOrWhiteSpace(planet.rewardResourceId);
            if (sceneCaches != null) sceneCaches.gameObject.SetActive(cachesEnabled);
            if (cachesEnabled)
                resourceCaches = new CampaignResourceCaches(transform, lightReveal.transform.position, planet,
                    catalog.depletedCacheSprite, cacheInteractionRadius, cacheTimingDuration, cacheTiming, catalog.cacheOutlineMaterial, missionLabel, sceneCaches, CityRoutes);
            if (!IsIntroMission && planet.enemySettings != null)
            {
                expeditionEnemies = planet.enemySettings.ForExpedition(profile.MissionsOn(planet.id), planet.missionsToPurify);
                bool dumontFinal = Mode == FlightMode.Campaign && planet.id == "velaria" &&
                    (surfaceNode >= 0 ? surfaceNode : victories) == planet.missionsToPurify - 1;
                if (!Duo && Mode == FlightMode.Campaign && planet.id == "velaria" && !IsIntroMission)
                {
                    int sector = surfaceNode >= 0 ? surfaceNode : victories;
                    if (sector < 2) expeditionEnemies.eliteWave.Clear();
                    else if (sector == 2 && expeditionEnemies.eliteWave.Count > 0)
                    {
                        var horde = expeditionEnemies.eliteWave[0];
                        horde.count = Mathf.Max(horde.count, 9);
                        horde.surround = false;
                        expeditionEnemies.eliteWaveRadius = Mathf.Lerp(planet.initialLightRadius, planet.missionTargetRadius, .57f);
                    }
                }
                if (sacrifice) expeditionEnemies.eliteWave.Clear();
                // Per-mission clone, after sector overrides. Do not multiply the boss group.
                foreach (var group in expeditionEnemies.eliteWave)
                    group.count = Mathf.Max(1, group.count) * 2;
                if (!Duo && !dumontFinal && objective != Contract.Confrontation)
                    expeditionEnemies.finalWave.Clear();
                else if (!Duo && expeditionEnemies.finalWave.Count > 0)
                {
                    // A single champion, with the planet's own attack cycle.
                    expeditionEnemies.finalWave.RemoveRange(1, expeditionEnemies.finalWave.Count - 1);
                    expeditionEnemies.finalWave[0].count = 1;
                }
                if (!Duo)
                {
                    float challenge=1f+Mathf.Min(2f,profile.logbook.cycles*.25f)+(profile.logbook.eclipse?.45f:0);
                    expeditionEnemies.healthMultiplier*=challenge;
                    expeditionEnemies.initialSpawnInterval/=Mathf.Sqrt(challenge);
                    expeditionEnemies.minimumSpawnInterval/=Mathf.Sqrt(challenge);
                    if(profile.logbook.eclipse)expeditionEnemies.planetSpeedFactor*=1.16f;
                }
                planet.enemySettings = expeditionEnemies;
            }
            CampaignMissionEnemies settings = planet.enemySettings;
            initialWave = Wave;
            CampaignCombatRules.SetMissionActive(true,
                (IsIntroMission ? tutorial.EnemySpeedMultiplier : settings != null ? settings.movementSpeedMultiplier : planet.enemySpeedMultiplier) *
                (settings != null ? settings.planetSpeedFactor : 1f),
                IsIntroMission ? tutorial.EnemyHealthMultiplier : settings != null ? settings.healthMultiplier : 1.5f);

            if (soulInventory != null)
            {
                lastInventoryCount = soulInventory.Count;
                soulInventory.OnCountChanged += TrackCollectedSouls;
                if (Duo) Duo.GuestInventory.OnCountChanged += TrackCollectedSouls;
            }
            if (statsDefinition == null) statsDefinition = AssetFinder.GetGlobalStats();
            if (runes == null) runes = AssetFinder.GetRuneInventory();
            statsDefinition?.ForCurrentRun.ResetValues();
            runes?.ResetUpgrades();
            playerCharges = playerHealth.GetComponent<BeamMeleeUsesManager>();
            playerInput = playerHealth.GetComponent<PlayerInputHandler>();
            if (playerInput != null && (IsIntroMission || CampaignMissionVignette.IsLoading))
            {
                playerInput.SetCanMove(false);
                playerInput.SetPauseInputBlocked(true);
                if (!IsIntroMission) StartCoroutine(EnableInputAfterTravel());
            }
            if (playerInput != null) playerInput.OnInteract += InteractWithNearbyObject;
            arrival = tower.GetComponentInChildren<FurnaceArrival>();
            if (sacrifice)
            {
                tower.GetComponentInChildren<FurnaceVisual>()?.HideForLanding();
                Heart = SacrificeHeart.Create(this, missionLabel);
                lightReveal.Radius = Heart.LightRadius;
                Field = new SurfaceField(this, objective, missionLabel, tower, soulInventory, null);
            }
            ApplyCampaignSkills();
            if (Duo) ApplyActorSkills(Duo.Guest, Duo.Guest.GetComponent<BeamMeleeUsesManager>());
            if (!IsIntroMission && !sacrifice)
                bonuses = new CampaignMissionBonus(Resources.Load<MissionUpgradeCatalog>("MissionUpgrades"),
                    CanFlash, playerInput, ApplyMissionBonus, UpgradeDestination);
            if (exploring)
            {
                tower.GetComponentInChildren<FurnaceVisual>()?.Dormant();
                lightReveal.Radius = 0;
                Field = new SurfaceField(this, objective, missionLabel, tower, soulInventory, companion);
            }
            else if (!sacrifice && deposit)
                deposit.GetComponent<TowerRadiusStageAnimation>()?.BeginMission(deposit,
                    IsIntroMission ? CampaignMissionTutorial.SoulGoal : 0,
                    SkillEffect(CampaignSkillEffectType.FlashRepulsion).x > 0f);
            if (Duo) Duo.BindFlash(flashHud);
            flashHud?.Bind(CanFlash ? playerCharges : null);
            tower.maxLife = Mathf.Max(1, towerBaseMaxLife + Mathf.RoundToInt(SkillEffect(CampaignSkillEffectType.TowerHealth).x));
            tower.currentLife = tower.maxLife;
            if (!sacrifice)
            {
                // Keep approaching enemies out of the furnace silhouette, without blocking shots or the player.
                int enemyLayers = LayerMask.GetMask("Enemy/DefaultEnemy", "Enemy/CantTouchEnemies", "GhostEnemy");
                var guard = new GameObject("Fornalha • limite dos inimigos");
                guard.transform.position = tower.transform.position + Vector3.up * .46f;
                guard.transform.SetParent(tower.transform, true);
                var footprint = guard.AddComponent<BoxCollider2D>();
                footprint.layerOverridePriority = 10;
                footprint.includeLayers = enemyLayers;
                footprint.excludeLayers = ~enemyLayers;
                footprint.size = new Vector2(1.38f, .92f);
                footprint.edgeRadius = .08f;
            }
            towerHealthHud?.Bind(sacrifice ? null : Field?.Trail?.Pack ?? tower);
            playerHealth.GetComponent<EnsureStartingPistol>()?.Equip(catalog, profile);
            playerHealth.ResetHealth();
            CampaignVitals.Create(missionLabel, objectiveLabel, resourceCaches, planet.rewardResourceId);
            if (spawner == null) spawner = FindFirstObjectByType<EnemySpawnManager>();
            float growth = IsIntroMission ? planet.lightGrowthPerSoul :
                planet.lightGrowthPerSoul * (1f + SkillEffect(CampaignSkillEffectType.LightGrowth).x);
            var pressureOverride = settings?.expeditionOverride;
            if (!IsIntroMission && pressureOverride != null && pressureOverride.priorVictories > 0 &&
                victories >= pressureOverride.priorVictories && victories < planet.missionsToPurify)
                growth /= Mathf.Max(1f, pressureOverride.soulsToPurifyMultiplier);
            deposit?.Configure(growth, SoulsPerHeal);
            lightReveal.enemySlowDownPercentage = Mathf.Clamp(lightReveal.enemySlowDownPercentage, 0f, 100f);
            tower.Damaged += OnDefenseCoreDamaged;
            var death = tower.OnTowerDeath;
            if (death != null)
            {
                // Legacy mission overrides hide the whole tower, including the animated wreck.
                for (int i = 0; i < death.GetPersistentEventCount(); i++)
                    if (death.GetPersistentTarget(i) == tower.gameObject &&
                        death.GetPersistentMethodName(i) == nameof(GameObject.SetActive))
                        death.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
                death.AddListener(OnDefenseCoreDestroyed);
            }
            EnemyHealth[] existingEnemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
            if (AvenueLink.Viewer && Duo)
            {
                // This process only presents snapshots. Spawns, damage, rewards and the clock belong to P1.
                foreach (var enemy in existingEnemies) if (enemy) enemy.gameObject.SetActive(false);
                Duo.Land(catalog, profile);
                arrival?.Restore(1, false);
                if (AvenueLink.SeparateAudio)
                    music = PixelVoidMusic.PlayMission(this, Duo.Guest, null);
                Time.timeScale = 0f;
                enabled = false;
                return;
            }
            foreach (EnemyHealth enemy in existingEnemies)
                if (enemy != null)
                {
                    if (IsIntroMission)
                    {
                        enemy.gameObject.SetActive(false);
                        continue;
                    }
                    enemy.BeginCampaignMissionState();
                    enemy.InitializeCampaignHealth();
                }
            EnemyAI[] enemyAgents = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
            foreach (EnemyAI enemy in enemyAgents)
                if (enemy != null) enemy.SetTarget(EnemyTarget);
            MoveTowardsPlayer[] simpleChasers = FindObjectsByType<MoveTowardsPlayer>(FindObjectsSortMode.None);
            foreach (MoveTowardsPlayer enemy in simpleChasers)
                if (enemy != null) enemy.SetTarget(EnemyTarget);

            if (exploring)
            {
                foreach (var strike in FindObjectsByType<EnemyTowerAttack>(FindObjectsSortMode.None))
                    strike.SetTargetTower(Field.Trail.Pack);
                if (spawner) spawner.centerLocation = EnemyTarget;
            }
            bool practiceFlash = !sacrifice && !exploring && !IsIntroMission && !Duo && spawner && CampaignFlashPractice.CanBegin(profile, playerCharges);
            spawner?.StartCampaignSpawning(settings, planet.missionTargetRadius, Field?.Trail?.Pack ?? tower, lightReveal, !IsIntroMission && !practiceFlash);
            missionTimeline?.Bind(this, planet, spawner);
            CampaignSoundscape.Bind(playerInput, this, spawner);
            music = PixelVoidMusic.PlayMission(this, playerHealth, spawner);
            if (IsIntroMission)
            {
                if (objectiveLabel) objectiveLabel.text = string.Empty;
                StartCoroutine(tutorial.Run(this, spawner));
            }
            else
            {
                // The shared scene's landing spot can be outside a small starting light.
                if (sacrifice)
                    CampaignMissionTutorial.PlacePlayerAtLanding(playerHealth.transform, tower.transform.position + Vector3.down * 3.5f);
                else if (!exploring && (planet.floorTiles != null || (darkness != null && darkness.HasAuthoredFloor)))
                {
                    Transform hero = playerHealth.transform;
                    Vector2 offset = (Vector2)hero.position - (Vector2)lightReveal.transform.position;
                    Vector2 entry = (Vector2)lightReveal.transform.position + Vector2.ClampMagnitude(offset, planet.initialLightRadius * .7f);
                    CampaignMissionTutorial.PlacePlayerAtLanding(hero, new Vector3(entry.x, entry.y, hero.position.z));
                }
                if (Duo) Duo.Land(catalog, profile);
                else if (practiceFlash) CampaignFlashPractice.Begin(this, profile, playerCharges, spawner);
                teachDash = !Duo && SkillEffect(CampaignSkillEffectType.ExtraDash).x > 0f && !profile.HasJourneyHint("dash-use");
                teachRecharge = !Duo && profile.HasFlash && !profile.HasJourneyHint(CampaignJourneyPopup.RechargeHint);
                if (!sacrifice && soulInventory && Has(CampaignSkillEffectType.CatCourier))
                    couriers = new CatCouriers(profile, soulInventory, companion);
                if (coat != null)
                    rescueCat = new CampaignCatRescue(this, missionLabel, cacheTiming, coat);
                if (!Duo)
                {
                    Task = new ExpeditionTask(this, objective, spawner, missionLabel);
                    if(surfaceNode>=0)
                    {
                        Goals=new SideGoals(this,Task.Kind,surfaceNode,missionLabel);
                        Field ??= new SurfaceField(this, Task.Kind, missionLabel, tower, soulInventory, companion);
                    }
                }
                Camera.main?.GetComponentInParent<CameraController>()?.SnapToPlayerFollow();
            }
            if (missionLabel != null) StartCoroutine(ShowPlanetArrival());
        }

        private IEnumerator ShowPlanetArrival()
        {
            const float duration = 3.5f;
            var panel = new GameObject("Planet Arrival", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(missionLabel.transform.parent, false);
            UIChrome.Place(rect, new Vector2(.5f, 1), 0, Task != null ? -166 : -105, 560, 100);
            var group = panel.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            var star = UIChrome.Layer(rect, "Estrela", UIChrome.T.violet);
            UIChrome.Icon(star, UIChrome.T.crest, UIChrome.T.violet);
            UIChrome.Place(star.rectTransform, UIChrome.Center, 0, 32, 32, 32);
            foreach (int side in new[] { -1, 1 })
            {
                var line = UIChrome.Layer(rect, "Linha", UIChrome.T.violet);
                UIChrome.Place(line.rectTransform, UIChrome.Center, side * 46, 32, 32, 3);
            }

            var label = new GameObject("Location", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(rect, false);
            UIChrome.Place(label.rectTransform, UIChrome.Center, 0, -19, 550, 65);
            label.alignment = TextAlignmentOptions.Center;
            label.text = planet.displayName.ToUpperInvariant();
            if (Task != null && !IsIntroMission)
            {
                UIChrome.Place(label.rectTransform, UIChrome.Center, 0, -47, 920, 126);
                label.text += "\n<size=60%>" + SurfaceMissionMap.Mode(Task.Kind) +
                    "</size>\n<size=43%>" + (Task.Kind is Contract.Weapon or Contract.Sun or Contract.Survival
                        ? ExpeditionTask.Description(Task.Kind) : SurfaceNode.Goal(Task.Kind)) + "</size>";
            }
            else if (darkness && !string.IsNullOrEmpty(darkness.Location))
            {
                UIChrome.Place(label.rectTransform, UIChrome.Center, 0, -36, 550, 100);
                label.text += "\n<size=56%>" + darkness.Location.ToUpperInvariant() + "</size>";
            }
            UIChrome.Title(label, 56, new Color32(255, 225, 171, 255));
            label.characterSpacing = 6f;
            label.raycastTarget = false;
            UIChrome.Shadow(label);

            float elapsed = 0f;
            while (elapsed < duration && !resolved)
            {
                if (CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen || Time.timeScale <= 0f ||
                    (playerInput != null && !playerInput.MovementInputEnabled))
                    group.alpha = 0f;
                else
                {
                    elapsed += Time.deltaTime;
                    group.alpha = Mathf.Clamp01(Mathf.Min(elapsed / .25f, (duration - elapsed) / .5f));
                }
                yield return null;
            }
            Destroy(panel);
        }

        public float GetEnemyHealthWaveMultiplier()
        {
            CampaignMissionEnemies settings = planet?.enemySettings;
            if (settings == null) return 1f + 0.2f * (Wave - 1);
            return 1f + Mathf.Max(0f, settings.extraHealthPerWave) * Mathf.Max(0, Wave - initialWave);
        }

        private IEnumerator EnableInputAfterTravel()
        {
            while (CampaignMissionVignette.IsLoading) yield return null;
            EnableLandingInput();
        }

        internal void EnableLandingInput()
        {
            if (resolved || playerInput == null) return;
            playerInput.SetPauseInputBlocked(false);
            playerInput.SetCanMove(true);
        }

        private void Update()
        {
            if (BossIntroduction.Frozen) return;
            if(!CampaignMissionVignette.IsLoading)profile?.CabinTime(Time.unscaledDeltaTime);
            if (CampaignMissionVignette.IsLoading) return;
            if (ChoosingBonus)
            {
                bonuses.Tick(0f);
                return;
            }
            bool nearCat = rescueCat?.Tick(resourceCaches?.Busy == true) == true;
            if (resolved)
            {
                if (!Boarding && Field?.Trail?.Ignited == true) Field.Trail.Follow();
                return;
            }
            if (pendingReloadLesson && !CampaignJourneyPopup.IsOpen && Time.timeScale > 0f &&
                CampaignJourneyPopup.Show(profile, "intro-reload", target: playerInput.transform))
                pendingReloadLesson = false;
            couriers?.Tick();
            TrackAchievements();
            defenseTime += Time.deltaTime;
            if(FurnaceReady && Time.timeScale>0 && Field!=null)
            {
                Field.Tick();
                Goals.Tick();
            }
            if (!Heart && tower != null && tower.currentLife <= 0 && Field?.Surviving != true)
            {
                OnDefenseCoreDestroyed();
                return;
            }
            if (!Heart && FurnaceReady && Time.timeScale > 0f) TickFurnaceUpgrades();
            if (!Heart && Field?.Trail == null && FurnaceReady && Has(CampaignSkillEffectType.Sanctuary)) ProtectCore();
            bool full = planet != null && lightReveal.Radius >= planet.missionTargetRadius;
            bool objectiveComplete = IsIntroMission ? SoulsDelivered >= CampaignMissionTutorial.SoulGoal :
                Task != null ? Task.Tick(full) : full && spawner?.CanFinishCampaign != false;
            if(Mode==FlightMode.Survival && FurnaceReady && Time.timeScale>0)Endless(defenseTime);
            if (Task?.Failed == true)
            {
                Finish(false, Heart ? "A criatura nasceu" : Field?.Trail?.Failed == true ? "Mochila de luz destruída" : CampaignText.Get("final.lost"));
                return;
            }
            if (objectiveComplete)
            {
                Finish(true, Heart ? "Coração destruído" : CampaignText.Get("mission.runtime.area.purified"));
                return;
            }
            if ((teachDash || teachRecharge) && FurnaceReady && playerInput && playerInput.MovementInputEnabled &&
                Time.timeScale > 0f && !CampaignJourneyPopup.IsOpen && resourceCaches?.Busy != true && !nearCat)
            {
                if (teachRecharge && playerCharges && playerCharges.IsPerfectRechargeWindow)
                {
                    if (CampaignJourneyPopup.Show(profile, CampaignJourneyPopup.RechargeHint,
                        target: flashHud ? flashHud.RechargeTarget : playerCharges.transform))
                        teachRecharge = false;
                }
                else if (teachDash && defenseTime >= 3.5f && CampaignJourneyPopup.Show(profile, "dash-use"))
                    teachDash = false;
            }
            if (bonuses != null && FurnaceReady && resourceCaches?.Busy != true && !nearCat)
            {
                // Only delivered souls move the real light. The HUD also previews carried souls.
                bonuses.Tick(Mathf.Max(Task?.SiegeProgress ?? 0f,
                    Mathf.InverseLerp(planet.initialLightRadius, planet.missionTargetRadius, EnemyPressureRadius)));
                if (ChoosingBonus) return;
            }
            if (resourceCaches != null && darkness != null)
                resourceCaches.Update(Duo && !playerHealth.IsAlive() ? Vector2.positiveInfinity : playerHealth.transform.position,
                    Field?.Reach ?? darkness.BreuRadius, nearCat, Duo && Duo.Guest.IsAlive() ? Duo.GuestBody.position : null);
        }

        private void LateUpdate()
        {
            if (catalog) BossIntroduction.Tick(darkness, lightReveal, catalog);
        }

        private void OnDisable()
        {
            bonuses?.Close();
            BossIntroduction.Stop();
        }

        internal void InteractAsGuest(Vector2 position)
        {
            if (Duo && !resolved && darkness && Time.timeScale > 0f && !CampaignJourneyPopup.IsOpen)
                resourceCaches?.Interact(position, darkness.BreuRadius, true);
        }

        private void InteractWithNearbyObject()
        {
            if (resolved || Time.timeScale <= 0f || CampaignMissionVignette.IsLoading || CampaignJourneyPopup.IsOpen) return;
            if(resourceCaches?.Busy!=true && Field?.Interact()==true)return;
            if (resourceCaches?.Busy != true && rescueCat?.TryInteract() == true) return;
            if (resourceCaches?.Busy != true && Task?.Interact(playerHealth.transform.position) == true) return;
            if (darkness != null)
                resourceCaches?.Interact(playerHealth.transform.position, Field?.Reach ?? darkness.BreuRadius);
        }

        private void TrackCollectedSouls(int currentCount)
        {
            if (Duo) currentCount = CarriedSouls;
            if (currentCount > lastInventoryCount)
            {
                soulsCollected += currentCount - lastInventoryCount;
                if (!resolved && IsIntroMission) tutorial.FirstCollection(this);
            }
            lastInventoryCount = currentCount;
        }

        private void OnDefenseCoreDamaged()
        {
            furnaceHit = true;
            // The fatal hit has its own collapse sound.
            if (tower.currentLife <= 0 || resolved) return;
            CampaignAudio.Play(CampaignSound.FurnaceHit, .82f, .04f);
            if (darkness) darkness.PulseFurnaceHit();
            var rig = Camera.main?.GetComponentInParent<CameraController>();
            if (rig)
            {
                var settings = FindFirstObjectByType<GameDataAndSettings>();
                float strength = settings ? Mathf.Clamp01(settings.cameraShakeIntensity) : 1f;
                if (strength > 0f) rig.Shake(Vector3.down, .48f * strength, .12f);
            }
        }

        private void OnDefenseCoreDestroyed()
        {
            if (Heart || Field?.Surviving == true) return;
            Finish(false, CampaignText.Get("mission.runtime.the.cosmic.furnace.was.destroyed"), true);
        }
        internal void NetworkHit()=>furnaceHit=true;

        private void Finish(bool success, string message, bool towerDestroyed = false)
        {
            if (resolved) return;
            resolved = true;
            ClearUpgrades();
            int extra=success && Goals!=null?Goals.Percent:0;
            string report=Goals?.Settle();
            Heart?.Close();
            Field?.Close();
            Task?.Close();
            if (Duo) Duo.Resolve(success);
            bonuses?.Close();
            // Record the existing choice milestone with the mission result, never a card or rank.
            if (bonusesChosen > 0) profile.achievements.Reach(CampaignAchievements.Boost, bonusesChosen);
            TrackAchievements();
            if (success && !Heart && !IsIntroMission && !furnaceHit)
                profile.achievements.Reach(CampaignAchievements.Pristine, 1);
            // Capture the playable radius before the cinematic wave expands past the map.
            if (success)
                ExtractionBoundary = Mathf.Max(Mathf.Max(14f, EnemySpawnBoundary + 2f),
                    extractionOffset.magnitude + extractionRadius + 1f);
            BossIntroduction.Stop();
            if (music) music.Resolve(success);
            if (!success)
                foreach (var manager in FindObjectsByType<MusicManager>(FindObjectsSortMode.None))
                    if (manager.gameObject.scene == gameObject.scene) manager.StopAllMusic();
            CampaignAudio.StopCombat();
            // The tower sequence plays the defeat cue when the summary appears.
            if (!success && (!towerDestroyed || !deathScreenPrefab)) CampaignAudio.Defeat();
            defenses?.StopDefenses();
            rescueCat?.Finish(success);
            resourceCaches?.Finish(success);
            StopRechargeFeedback();

            // Credit loose souls before detaching the inventory listener and settling the reward.
            // Souls carried or already travelling to the furnace were credited on pickup.
            if (success && soulInventory)
                foreach (var soul in FindObjectsByType<BlueCrystalPickup>(FindObjectsSortMode.None))
                    if (soul && soul.gameObject.scene == gameObject.scene)
                        soul.CollectOnVictory(soulInventory);
            UnbindMissionEvents();

            // This is the per-run planet copy. CompleteRoute credits the same adjusted award as the result screen.
            if (success && Task?.Kind == Contract.Network) Field.ScaleVictory(planet);
            int returnedSouls = IsIntroMission ? soulsCollected : planet.ExpeditionSouls(soulsCollected, success);
            // On repeat defenses the final assault pays on top of the normal minimum.
            // Split at the start of the fight so picked-up souls are never counted twice.
            if (success && soulsBeforeDefense >= 0)
                returnedSouls = planet.ExpeditionSouls(soulsBeforeDefense, true) + Mathf.Max(0, soulsCollected - soulsBeforeDefense);
            profile.firstExpeditionSettled = true;
            int bonusSouls = Mathf.RoundToInt(returnedSouls * extra / 100f);
            returnedSouls += bonusSouls;
            int returnedMaterials = resourceCaches?.Collected ?? 0;
            int bonusMaterials = Mathf.RoundToInt((returnedMaterials + planet.rewardPerMission) * extra / 100f);
            returnedMaterials += bonusMaterials;
            profile.AddResource(planet.rewardResourceId, returnedMaterials);
            CampaignSkill availableUpgrade = !success && planet.id == "nivora"
                ? profile.SettleFirstNivoraDefeat(catalog.skills, ref returnedSouls)
                : null;
            profile.souls = Mathf.Max(0, profile.souls + returnedSouls);
            if (!Duo && !success && availableUpgrade == null)
                availableUpgrade = profile.AffordableUpgrade(catalog.skills);
            if (!Duo)
            {
                string key=Mode==FlightMode.Campaign?planet.id:planet.id+"-"+Mode;
                profile.logbook.Finish(key,Mathf.Min(planet.missionsToPurify-1,profile.MissionsOn(planet.id)),success,defenseTime,SoulsDelivered);
                if(Mode==FlightMode.Survival)profile.logbook.bestEndless=Mathf.Max(profile.logbook.bestEndless,Mathf.FloorToInt(defenseTime));
                string weapon=profile.SelectedWeaponSkillId??"";
                if(success && Mode==FlightMode.Weapon && !profile.logbook.weaponVictories.Contains(weapon))
                    profile.logbook.weaponVictories.Add(weapon);
            }
            bool introReward = false;
            if (success)
            {
                bool wasPurified = profile.IsPurified(planet);
                if (IsIntroMission) introReward = profile.CompleteIntroMission(planet);
                else if(planet.id=="sun")
                {
                    profile.logbook.sunFreed=true;
                    profile.lastVisitedPlanetId="velaria";
                    profile.AddResource(planet.rewardResourceId,planet.rewardPerMission);
                }
                else if(Mode==FlightMode.Campaign)profile.CompleteRoute(planet,surfaceNode);
                else profile.AddResource(planet.rewardResourceId,planet.rewardPerMission);
                newlyPurified = planet.id=="sun" || !wasPurified && profile.IsPurified(planet);
                victory = new CampaignExpeditionResult(planet,
                    returnedSouls + (introReward ? CampaignProfile.IntroVictoryBonus : 0),
                    returnedMaterials + planet.rewardPerMission, planet.rewardResourceId, soulsCollected, resourceCaches?.Collected??0,
                    profile.MissionsOn(planet.id), planet.missionsToPurify, EnemiesDefeated,
                    rescueCat?.Befriended == true ? rescueCat.Coat : null);
                if (Task?.Kind == Contract.Network) victory.network = Field.NetworkReport;
                victory.extra = extra;
                victory.bonusSouls = bonusSouls;
                victory.bonusMaterials = bonusMaterials;
                victory.objectives = report;
                victory.singleObjective = Goals?.SingleObjective;
                if(planet.id=="sun")victory=null;
            }
            profile.Save();

            spawner?.StopAutomaticSpawning();
            playerInput?.SetCanMove(false);

            if (!success && deathScreenPrefab != null)
            {
                playerInput?.SetPauseInputBlocked(true);
                if (towerDestroyed)
                {
                    BeginDefeatSlowdown();
                    playerHealth.SetInvulnerableTime(float.PositiveInfinity);
                    deposit?.StopForDestruction();
                    if (tower.TryGetComponent<CircleCollider2D>(out var trigger) && trigger.isTrigger)
                        trigger.enabled = false;
                    // The mission and weapon HUDs use separate canvases in the outgoing scene.
                    foreach (var hud in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        if (hud.gameObject.scene == gameObject.scene && hud.isRootCanvas && hud.renderMode != RenderMode.WorldSpace)
                            hud.enabled = false;
                    StartCoroutine(PlayFurnaceDestruction(returnedSouls, returnedMaterials, availableUpgrade));
                    return;
                }
                StartCoroutine(PlayDefeatTransition(returnedSouls, returnedMaterials, availableUpgrade));
                return;
            }

            if (missionLabel != null) missionLabel.text = success ? string.Empty : CampaignText.Get("mission.runtime.mission.ended");
            if (objectiveLabel != null)
                objectiveLabel.text = introReward
                    ? CampaignText.Format("mission.runtime.collected.bonus", CampaignCatalog.Amount("almas", returnedSouls), CampaignProfile.IntroVictoryBonus, CampaignCatalog.ResourceIcon("almas"), returnedSouls + CampaignProfile.IntroVictoryBonus)
                    : $"{planet.displayName}\n{message}\n{CampaignCatalog.ResourceIcon("almas")}+{returnedSouls}" +
                      ResourceRewardText(returnedMaterials + (success ? planet.rewardPerMission : 0), "\n");
            StartCoroutine(ReturnToBase(success, spawner));
        }

        private IEnumerator ReturnToBase(bool success, EnemySpawnManager spawner)
        {
            if (success)
            {
                playerHealth.SetInvulnerableTime(float.PositiveInfinity);
                var banner = StartCoroutine(victoryBanner.Play(missionLabel));
                yield return PlayPurificationBurst(spawner);
                yield return WaitForExtraction();
                yield return banner;
                if (newlyPurified) CampaignAudio.Play(CampaignSound.Purified, .34f);
            }
            else if (resultReturnDelay > 0f)
                yield return new WaitForSecondsRealtime(resultReturnDelay);
            CampaignTravel.ReturnResult = Duo ? null : victory;
            CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene);
        }

        private Vector3 BoardingPoint()
        {
            // Keep the furnace clear of the beam. Respect the reachable area baked for each street or ice shelf.
            Vector3 core = DefenseCore.position;
            foreach (float depth in new[] { -1.8f, -3.2f, -4.5f })
                foreach (float side in new[] { 3.75f, -3.75f, 3.1f, -3.1f })
                {
                    var candidate = core + new Vector3(side, depth);
                    if (CityRoutes != null && !CityRoutes.CanSpawn(candidate)) continue;
                    if (!Physics2D.OverlapBox(candidate, new Vector2(4.2f, 2.25f), 0, LayerMask.GetMask("Obstacle")))
                        return candidate;
                }
            return core + (Vector3)extractionOffset;
        }

        private IEnumerator WaitForExtraction()
        {
            Vector3 point = BoardingPoint();
            extractionBeam = CampaignExtractionBeam.Create(point, extractionRadius);
            var pointer = missionLabel != null && missionLabel.canvas != null && extractionArrow != null
                ? CampaignExtractionPointer.Create(missionLabel.canvas, extractionArrow, extractionBeam) : null;
            playerInput?.SetCanMove(true);
            UnityEngine.UI.Image extractionTip = null;
            if (objectiveLabel)
            {
                objectiveLabel.text = CampaignText.Get("mission.runtime.purification.complete.step.into.the.beam");
                extractionTip = UIChrome.Backplate(objectiveLabel);
            }

            float nextBeacon = 0f;
            while (!extractionBeam.IsReady || (Duo && !extractionBeam.Contains(Duo.GuestBody.position)) ||
                !extractionBeam.Contains(playerHealth.transform.position) || Time.timeScale <= 0f || CampaignJourneyPopup.IsOpen ||
                (playerInput != null && !playerInput.MovementInputEnabled))
            {
                couriers?.Gather();
                if (extractionBeam.IsReady && Time.timeScale > 0f && !CampaignJourneyPopup.IsOpen &&
                    Time.time >= nextBeacon && !extractionBeam.Contains(playerHealth.transform.position))
                {
                    CampaignAudio.Play(CampaignSound.Beacon, nextBeacon == 0f ? .21f : .12f,
                        pan: Mathf.Clamp(OffsetToExtraction.x * .075f, -.48f, .48f));
                    nextBeacon = Time.time + 4f;
                }
                yield return null;
            }
            CampaignAudio.Stop(CampaignSound.Beacon);

            if (pointer != null) Destroy(pointer.gameObject);
            if (extractionTip) Destroy(extractionTip.gameObject);
            Boarding = true;
            playerInput?.SetCanMove(false);
            playerInput?.SetPauseInputBlocked(true);
            if (flashHud != null) flashHud.gameObject.SetActive(false);
            if (objectiveLabel != null) objectiveLabel.text = string.Empty;
            couriers?.Board();
            if (Duo) Duo.Board();
            yield return extractionBeam.Lift(playerHealth, Task?.Sun?.Passenger ?? Field?.Trail?.Cat ?? rescueCat?.Passenger, partner: Duo ? Duo.Guest : null);
            if (rescueCat?.Befriended == true)
            {
                profile.RescueCat(planet.id);
                profile.Save();
            }
        }

        private void StopRechargeFeedback()
        {
            if (playerCharges) playerCharges.enabled = false;
            TowerAudioFeedbacks.Instance?.StopBeamRecharge();
            if (playerHealth)
                foreach (var reload in playerHealth.GetComponentsInChildren<HandleReload>(true))
                    reload.StopReloadAudio();
        }

        internal enum PauseExit { Restart, Base, Title }

        internal void ExitPause(PauseExit destination)
        {
            if (CampaignMissionVignette.IsLoading || Boarding) return;
            // Keep achievement progress without awarding abandoned mission loot.
            resolved = true;
            TrackAchievements();
            profile.Save();
            SuspendForTravel();
            if (destination == PauseExit.Restart) RestartScene();
            else if (destination == PauseExit.Base)
            {
                // A completed mission was already settled when extraction started.
                CampaignTravel.ReturnResult = Duo ? null : victory;
                CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene);
            }
            else CampaignMissionVignette.LoadScene(CampaignMainMenu.TitleScene);
        }

        internal void SuspendForTravel()
        {
            resolved = true;
            ClearUpgrades();
            Boarding = true;
            playerInput?.SetCanMove(false);
            playerInput?.SetPauseInputBlocked(true);
            spawner?.StopAutomaticSpawning();
            CampaignAudio.StopCombat();
            StopRechargeFeedback();
            StopAllCoroutines();
        }

        private void RestartScene()
        {
            if (Duo) Duo.QueueRetry();
            CampaignTravel.QueueMission(planet.id,Mode,surfaceNode);
            CampaignMissionVignette.LoadScene(gameObject.scene.name);
        }

        internal void ExtractAfterDefeat(bool retry, System.Action returnToShip)
        {
            if (!resolved || Boarding || CampaignMissionVignette.IsLoading) return;
            Boarding = true;
            StartCoroutine(EmergencyPickup());

            IEnumerator EmergencyPickup()
            {
                // Keep combat frozen while the ship retrieves the player, even after the furnace goes out.
                Time.timeScale = 0f;
                foreach (var hud in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (hud.gameObject.scene == gameObject.scene && hud.isRootCanvas && hud.renderMode != RenderMode.WorldSpace)
                        hud.enabled = false;
                if (playerHealth)
                {
                    extractionBeam = CampaignExtractionBeam.Create(playerHealth.transform.position, extractionRadius);
                    couriers?.Board();
                    yield return extractionBeam.Lift(playerHealth, emergency: true, partner: Duo ? Duo.Guest : null);
                }
                RestoreDefeatTimeScale();
                if (retry) RestartScene();
                else returnToShip?.Invoke();
            }
        }

        private void LeaveDefeatScreen(CampaignSkill upgrade)
        {
            RestoreDefeatTimeScale();
            string tip = Duo ? CampaignText.Get("avenue.coop.trial") : upgrade
                ? CampaignText.Format("defeat.upgrade.tip", upgrade.DisplayName)
                : CampaignText.Get("mission.runtime.you.keep.the.souls.you.delivered");
            CampaignMissionVignette.LoadScene(CampaignTravel.BaseScene, tip);
        }

        private IEnumerator PlayFurnaceDestruction(int returnedSouls, int returnedMaterials, CampaignSkill availableUpgrade)
        {
            var target = Field?.PrimaryOffline == true ? Field.Fallen : null;
            var furnace = (target && target.currentLife <= 0 ? target : tower).GetComponentInChildren<FurnaceVisual>();
            if (furnace) yield return furnace.Collapse();
            else CampaignAudio.TowerCollapsed();

            Instantiate(deathScreenPrefab).Present(this, true, defenseTime, returnedSouls,
                ResourceRewardText(returnedMaterials), availableUpgrade, () => LeaveDefeatScreen(availableUpgrade));
        }

        private IEnumerator PlayDefeatTransition(int returnedSouls, int returnedMaterials, CampaignSkill availableUpgrade)
        {
            BeginDefeatSlowdown();
            defeatFade = new GameObject("Defeat Fade", typeof(RectTransform), typeof(Canvas));
            Canvas fadeCanvas = defeatFade.GetComponent<Canvas>();
            fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            fadeCanvas.sortingOrder = short.MaxValue;
            var fade = new GameObject("Darkness", typeof(RectTransform), typeof(UnityEngine.UI.Image))
                .GetComponent<UnityEngine.UI.Image>();
            fade.rectTransform.SetParent(fadeCanvas.transform, false);
            fade.rectTransform.anchorMin = Vector2.zero;
            fade.rectTransform.anchorMax = Vector2.one;
            fade.rectTransform.offsetMin = fade.rectTransform.offsetMax = Vector2.zero;
            fade.raycastTarget = false;

            var light = lightReveal.PurificationLight;
            float intensity = light != null ? light.intensity : 0f;
            float duration = Mathf.Max(.1f, defeatTransitionDuration);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float progress = elapsed / duration;
                if (light != null)
                {
                    float flicker = .5f + .5f * Mathf.Cos(progress * 6f * Mathf.PI);
                    light.intensity = intensity * (.18f + .82f * flicker) * (1f - progress);
                }
                float fadeProgress = Mathf.InverseLerp(.22f, 1f, progress);
                fade.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, fadeProgress));
                yield return null;
            }

            if (light != null) light.intensity = 0f;
            Time.timeScale = 0f;
            Instantiate(deathScreenPrefab).Present(this, false, defenseTime, returnedSouls,
                ResourceRewardText(returnedMaterials), availableUpgrade, () => LeaveDefeatScreen(availableUpgrade));
            Destroy(defeatFade);
        }

        private void BeginDefeatSlowdown()
        {
            timeScaleBeforeDefeat = Time.timeScale;
            // The feedback manager can keep changing global time after a death hit-stop.
            var manager = FindFirstObjectByType<MMTimeManager>();
            if (manager != null && manager.isActiveAndEnabled)
            {
                defeatTimeManager = manager;
                timeScaleBeforeDefeat = manager.NormalTimeScale;
                manager.enabled = false;
            }
            Time.timeScale = .45f;
        }

        private void RestoreDefeatTimeScale()
        {
            if (!timeScaleBeforeDefeat.HasValue) return;
            Time.timeScale = timeScaleBeforeDefeat.Value;
            timeScaleBeforeDefeat = null;
            if (defeatTimeManager != null)
            {
                defeatTimeManager.ResetTimeScale();
                defeatTimeManager.enabled = true;
                defeatTimeManager = null;
            }
        }

        private IEnumerator PlayPurificationBurst(EnemySpawnManager spawner)
        {
            // The final delivery already paid out and reached the target radius.
            deposit?.StopAllCoroutines();
            Vector2 origin = lightReveal.transform.position;
            float arenaRadius = Mathf.Max(lightReveal.Radius, spawner != null ? spawner.FarthestSpawnDistance(origin) : 0f);
            Camera camera = Camera.main;
            if (camera != null && camera.orthographic)
            {
                float halfDiagonal = camera.orthographicSize * Mathf.Sqrt(1f + camera.aspect * camera.aspect);
                arenaRadius = Mathf.Max(arenaRadius, Vector2.Distance(origin, camera.transform.position) + halfDiagonal);
            }

            foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
                if (enemy != null && enemy.isActiveAndEnabled) enemy.DefeatByPurification();

            var throws = new List<(Transform body, Vector3 start, Vector2 direction, float distance, float angle)>();
            foreach (GameObject corpse in corpses)
            {
                if (corpse == null || !corpse.activeInHierarchy) continue;
                Vector2 offset = (Vector2)corpse.transform.position - origin;
                Vector2 direction = offset.sqrMagnitude > 0.001f ? offset.normalized : Vector2.right;
                float distance = corpseThrowDistance * Random.Range(0.85f, 1.3f);
                foreach (Rigidbody2D body in corpse.GetComponentsInChildren<Rigidbody2D>())
                    body.simulated = false;
                arenaRadius = Mathf.Max(arenaRadius, offset.magnitude + distance);
                // Fixed perspective corpses such as the Rastejante must stay upright during the burst.
                bool upright = corpse.TryGetComponent<Rigidbody2D>(out var rigid) && rigid.freezeRotation &&
                    !corpse.TryGetComponent<AnimatedEnemyCorpse>(out _);
                throws.Add((corpse.transform, corpse.transform.position, direction, distance, upright ? 0f : Random.Range(-160f, 160f)));
            }

            if (purificationBurstSound != null)
            {
                AudioSource audio = gameObject.AddComponent<AudioSource>();
                audio.outputAudioMixerGroup = CampaignAudio.EffectsMixer;
                audio.PlayOneShot(purificationBurstSound, 0.22f);
            }
            FindFirstObjectByType<ControlCameraShake>()?.TriggerCameraShake(75f, 2.4f);
            float initialRadius = lightReveal.Radius;
            arenaRadius += 2f; // Keep the final shockwave beyond the visible arena.
            float elapsed = 0f;
            while (true)
            {
                float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, purificationBurstDuration));
                float travel = 1f - Mathf.Pow(1f - progress, 2f);
                float radius = Mathf.Lerp(initialRadius, arenaRadius, travel);
                if (darkness) darkness.PurificationProgress = Mathf.SmoothStep(0f, 1f, progress);
                lightReveal.Radius = radius;
                darkness?.SetPurificationWave(radius, 1.35f, 0.9f * (1f - progress));
                foreach (var launched in throws)
                    if (launched.body != null)
                        launched.body.SetPositionAndRotation(launched.start + (Vector3)(launched.direction * launched.distance * travel),
                            Quaternion.Euler(0f, 0f, launched.angle * travel));
                if (progress >= 1f) break;
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            darkness?.SetPurificationWave(0f, 0f, 0f);
        }

        private void ApplyCampaignSkills()
        {
            if (catalog != null && catalog.skills != null)
            {
                foreach (CampaignSkill skill in catalog.skills)
                {
                    // Do not activate full-campaign effects in a demo profile.
                    if (skill == null || (CampaignEdition.Demo && !profile.IsSkillVisible(skill))) continue;
                    int rank = profile.Rank(skill.id);
                    if (skill.effectType == CampaignSkillEffectType.FlashRepulsion)
                        FurnaceRank = Mathf.Clamp(rank, 0, skill.maximumRank);
                    Vector2 effect = skill.EffectAtRank(rank);
                    if (rank <= 0 || effect == Vector2.zero) continue;
                    skillEffects[skill.effectType] = SkillEffect(skill.effectType) + effect;
                    if (skill.effectType == CampaignSkillEffectType.SuperCritical)
                        SuperCriticalChance = Mathf.Max(SuperCriticalChance, Mathf.Clamp01(effect.x));
                    if (skill.effectType == CampaignSkillEffectType.MonkeyDecoy ||
                        skill.effectType == CampaignSkillEffectType.BladeTurret ||
                        (!Heart && skill.effectType == CampaignSkillEffectType.GuardianBlades))
                    {
                        if (defenses == null) defenses = gameObject.AddComponent<CampaignDefenseUpgrades>();
                        defenses.Configure(tower, skill, effect);
                    }
                }
            }

            ApplyActorSkills(playerHealth, playerCharges);
        }

        private bool CanFlash => profile.HasFlash || planet?.id=="sun";

        private void ApplyActorSkills(Health actor, BeamMeleeUsesManager playerCharges)
        {
            actor.SetExpeditionProtection(true, SkillEffect(CampaignSkillEffectType.ImpactResistance).x);
            Vector2 flashAreaEffect = SkillEffect(CampaignSkillEffectType.FlashArea);
            BeamMeleeAttack flash = actor.GetComponent<BeamMeleeAttack>();
            flash?.SetCampaignDurationMultiplier(1f + SkillEffect(CampaignSkillEffectType.FlashDuration).x);
            flash?.SetCampaignArea(flashAreaEffect.x, flashAreaEffect.y);

            if (playerCharges != null)
            {
                playerCharges.enabled = CanFlash;
                if (CanFlash)
                {
                    playerCharges.ConfigureMaximumUses(Mathf.Max(0, Mathf.RoundToInt(SkillEffect(CampaignSkillEffectType.FlashCapacity).x)));
                    float rechargeMultiplier = 1f - Mathf.Clamp(SkillEffect(CampaignSkillEffectType.FlashRecharge).x, 0f, 0.9f);
                    playerCharges.ConfigureRechargeDuration(FlashData.Shared.rechargeDuration * rechargeMultiplier);
                    playerCharges.RefillUses();
                }
            }

            actor.GetComponent<PlayerMovement>()?.SetCampaignSpeedMultiplier(1f + SkillEffect(CampaignSkillEffectType.MovementSpeed).x);
            if (SkillEffect(CampaignSkillEffectType.ExtraDash).x > 0f)
                foreach (MeleeManager action in actor.GetComponentsInChildren<MeleeManager>())
                    action.RefillCampaignDash();
        }

        private string ResourceRewardText(int amount, string prefix = "") => amount > 0
            ? $"{prefix}{CampaignCatalog.ResourceIcon(planet.rewardResourceId)}+{amount}"
            : string.Empty;

        private void UnbindMissionEvents()
        {
            if (playerInput != null) playerInput.OnInteract -= InteractWithNearbyObject;
            if (soulInventory != null) soulInventory.OnCountChanged -= TrackCollectedSouls;
            if (Duo && Duo.GuestInventory) Duo.GuestInventory.OnCountChanged -= TrackCollectedSouls;
            if (tower != null)
            {
                tower.Damaged -= OnDefenseCoreDamaged;
                tower.OnTowerDeath?.RemoveListener(OnDefenseCoreDestroyed);
            }
        }

        private void OnApplicationQuit(){if(profile!=null && !resolved && profile.CabinBusy)profile.Save();}
        private void OnDestroy()
        {
            ClearUpgrades();
            victoryBanner?.Release();
            if (playerHealth) playerHealth.SetExpeditionProtection(false);
            if (Duo && Duo.Guest) Duo.Guest.SetExpeditionProtection(false);
            if (expeditionEnemies != null) Destroy(expeditionEnemies);
            if (defeatFade != null) Destroy(defeatFade);
            RestoreDefeatTimeScale();
            UnbindMissionEvents();
            if (Active == this)
            {
                Active = null;
                CampaignCombatRules.SetMissionActive(false);
            }
        }
    }
}
