using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using TINS.Campaign;

/// <summary>
/// Projects a cone of light that reveals the arena and stuns enemies in missions.
/// </summary>
public sealed class BeamMeleeAttack : MonoBehaviour
{
    [SerializeField] private PlayerInputHandler playerInput;
    [SerializeField] private Transform beamOrigin;
    [SerializeField] private BeamMeleeUsesManager usesManager;

    private ControlCameraShake cameraShake;
    private CampaignDarknessBands darkness;
    public event System.Action<EnemyHealth> EnemyStunned;
    internal Vector2 Origin => beamOrigin.position;
    internal float Range => Mathf.Max(.1f, FlashData.Shared.coneRange * (1f + campaignRangeFractionBonus + FlashData.Shared.rangePercentPerRank / 100f * areaRank));
    private float FlashDuration => FlashData.Shared.duration * campaignDurationMultiplier;
    private readonly List<ActiveBeam> activeBeams = new List<ActiveBeam>();
    private readonly List<Collider2D> coneOverlaps = new List<Collider2D>(32);
    private float campaignDurationMultiplier = 1f;
    private int areaRank;
    private float campaignAngleBonus;
    private float campaignRangeFractionBonus;

    internal Light2D CurrentCone => activeBeams.Count == 0 ? null : activeBeams[activeBeams.Count - 1].coneLight;

    private sealed class ActiveBeam
    {
        public Transform transform;
        public Light2D coneLight;
        public float coneRange;
        public float coneAngle;
        public float startTime;
        public float reach;
        public float lightIntensity;
        public float lightInnerRadius;
        public readonly HashSet<EnemyHealth> repelledEnemies = new();
        public bool playedGrunt, supernova;
    }

    private void Awake()
    {
        if (playerInput == null) playerInput = GetComponentInParent<PlayerInputHandler>();
        if (beamOrigin == null) beamOrigin = transform;
    }

    public bool FireBeam()
    {
        if (CampaignJourneyPopup.IsOpen || usesManager == null || !usesManager.isActiveAndEnabled || beamOrigin == null) return false;
        FlashData data = FlashData.Shared;
        if (data == null || data.beamPrefab == null || (data.enableConeLight && data.coneLightPrefab == null))
        {
            Debug.LogError("Configure the beam and cone in the shared FlashData asset.", this);
            return false;
        }

        GameObject beam = Instantiate(data.beamPrefab);
        PlayerMeleeAttackSource attackSource = beam.GetComponent<PlayerMeleeAttackSource>();
        Health playerHealth = GetComponentInParent<Health>();
        if (attackSource == null || playerHealth == null)
        {
            Debug.LogError("Cone attack setup requires PlayerMeleeAttackSource and the player Health component.", data.beamPrefab);
            Destroy(beam);
            return false;
        }

        if (!usesManager.TryConsumeUse())
        {
            Destroy(beam);
            if (!usesManager.LastNoChargeAttemptResolvedSkillCheck)
                TowerAudioFeedbacks.Instance?.PlayNoCharges();
            return false;
        }

        TowerAudioFeedbacks.Instance?.PlayBeamAttack();
        if (usesManager.UsesRemaining == 0) CampaignAudio.Play(CampaignSound.FlashEmpty, .36f);

        // The beam only removes enemy protection; it is deliberately not configured
        // with damage stats and its prefab must not use the "Melee" damage tag.
        attackSource.Configure(playerHealth, PlayerAction.melee);

        SpriteRenderer spriteRenderer = beam.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) spriteRenderer.enabled = false;
        Collider2D[] oldColliders = beam.GetComponents<Collider2D>();
        for (int i = 0; i < oldColliders.Length; i++)
        {
            oldColliders[i].enabled = false;
            Destroy(oldColliders[i]);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
        // UpdateBeam supplies the complete polygon. A null graphics device cannot
        // read the disabled decoration's texture to auto-trace an unused path.
        if (PlaytestSession.Active && Application.isBatchMode && spriteRenderer)
            spriteRenderer.sprite = null;
        SimulationRecorder.Live?.Flash(transform.position, usesManager.UsesRemaining);
#endif
        PolygonCollider2D hitbox = beam.AddComponent<PolygonCollider2D>();
        hitbox.isTrigger = true;
        Light2D coneLight = null;
        float angleBonus = campaignAngleBonus + data.anglePerRank * areaRank;
        float range = Range;
        float angle = Mathf.Clamp(data.coneAngle + angleBonus, 5f, 180f);
        if (data.enableConeLight)
        {
            GameObject coneObject = Instantiate(data.coneLightPrefab);
            coneLight = coneObject.GetComponent<Light2D>();
            if (coneLight == null)
            {
                Debug.LogError("Cone light prefab must have a Light2D component on its root.", data.coneLightPrefab);
                Destroy(coneObject);
                Destroy(beam);
                return false;
            }

            data.ConfigureLight(coneLight, range, angle);
        }
        SetConeHitbox(hitbox, range, angle);
        activeBeams.Add(new ActiveBeam
        {
            transform = beam.transform,
            coneLight = coneLight,
            coneRange = range,
            coneAngle = angle,
            startTime = Time.time,
            lightIntensity = coneLight != null ? coneLight.intensity : 0f,
            lightInnerRadius = coneLight != null ? coneLight.pointLightInnerRadius : 0f
        });

        if (coneLight != null && darkness == null && CampaignCombatRules.IsCampaignMission)
            darkness = FindFirstObjectByType<CampaignDarknessBands>();

        ActiveBeam activeBeam = activeBeams[activeBeams.Count - 1];
        UpdateBeam(activeBeam);
        if (data.cameraShakeMagnitude > 0f)
        {
            if (cameraShake == null) cameraShake = FindFirstObjectByType<ControlCameraShake>();
            Vector2 forward = activeBeam.transform.right;
            cameraShake?.TriggerCameraShake(Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg,
                data.cameraShakeMagnitude);
        }
        CampaignMissionRuntime.Active?.DeployFlashTurret(transform.position);
        return true;
    }

    public void SetCampaignDurationMultiplier(float multiplier)
    {
        campaignDurationMultiplier = Mathf.Max(0.1f, multiplier);
    }

    public void SetCampaignArea(float angleBonus, float rangeFractionBonus)
    {
        areaRank = 0;
        campaignAngleBonus = Mathf.Max(0f, angleBonus);
        campaignRangeFractionBonus = Mathf.Max(0f, rangeFractionBonus);
    }

    public void SetCampaignAreaRank(int rank)
    {
        areaRank = Mathf.Max(0, rank);
        campaignAngleBonus = 0f;
        campaignRangeFractionBonus = 0f;
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        for (int i = activeBeams.Count - 1; i >= 0; i--)
        {
            ActiveBeam beam = activeBeams[i];
            if (beam.transform == null || Time.time - beam.startTime >= FlashDuration)
            {
                if (beam.transform != null) Destroy(beam.transform.gameObject);
                if (beam.coneLight != null) Destroy(beam.coneLight.gameObject);
                activeBeams.RemoveAt(i);
                continue;
            }

            UpdateBeam(beam);
        }

    }

    private void UpdateBeam(ActiveBeam beam)
    {
        Vector3 origin = beamOrigin.position;
        Vector2 direction;

        if (playerInput != null && (playerInput.UsesSeatInput || playerInput.isUsingController ||
            (CampaignAccess.AutoAim && CampaignCombatRules.IsCampaignMission)))
        {
            float angle = playerInput.GetAimAngle() * Mathf.Deg2Rad;
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        else if (Camera.main != null)
        {
            Camera camera = Camera.main;
            float depth = Mathf.Abs(camera.transform.position.z - origin.z);
            Vector3 mouseWorld = camera.ScreenToWorldPoint(
                new Vector3(Input.mousePosition.x, Input.mousePosition.y, depth));
            Vector2 toMouse = (Vector2)(mouseWorld - origin);
            direction = toMouse.sqrMagnitude > 0.000001f ? toMouse.normalized : Vector2.right;
        }
        else
        {
            float angle = playerInput != null ? playerInput.GetAimAngle() * Mathf.Deg2Rad : 0f;
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        float angleDegrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        beam.transform.SetPositionAndRotation(
            origin,
            Quaternion.Euler(0f, 0f, angleDegrees));
        float age = Time.time - beam.startTime;
        float travelTime = Mathf.Min(FlashData.Shared.waveTravelTime, FlashDuration * 0.65f);
        float travel = Mathf.Clamp01(age / travelTime);
        float rangeFraction = Mathf.Lerp(0.08f, 1f, 1f - (1f - travel) * (1f - travel));
        beam.reach = beam.coneRange * rangeFraction;
        beam.transform.localScale = Vector3.one * rangeFraction;

        float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(travelTime, FlashDuration, age));

        if (CampaignCombatRules.IsCampaignMission)
            StunEnemiesInCone(origin, direction, beam);

        if (beam.coneLight != null)
        {
            beam.coneLight.pointLightOuterRadius = beam.reach;
            beam.coneLight.pointLightInnerRadius = beam.lightInnerRadius * rangeFraction;
            beam.coneLight.intensity = beam.lightIntensity * fade * Mathf.Lerp(1.25f, 1f, travel) * TINS.Campaign.CampaignAccess.Flash;
            Transform lightTransform = beam.coneLight.transform;
            // URP 2D point-light arcs are authored along local +Y; the beam sprite
            // uses local +X, so compensate by 90 degrees to keep them aligned.
            lightTransform.SetPositionAndRotation(origin, Quaternion.Euler(0f, 0f, angleDegrees - 90f));
            if (fade > 0.18f && darkness != null)
            {
                // Leave a trail in the bright part of the cone. The soft outer edge is light only.
                float trailRadius = Mathf.Lerp(beam.coneLight.pointLightInnerRadius, beam.reach, 0.75f);
                float trailAngle = Mathf.Lerp(beam.coneLight.pointLightInnerAngle, beam.coneAngle, 0.65f);
                darkness.StampFlashTrail(origin, direction, trailRadius, trailAngle * 0.5f, beam.coneRange);
            }
        }
    }

    private void StunEnemiesInCone(Vector3 origin, Vector2 direction, ActiveBeam beam)
    {
        float range = beam.reach;
        var filter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
        filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
        Physics2D.OverlapCircle(origin, range, filter, coneOverlaps);
        float halfAngle = beam.coneAngle * 0.5f;
        CampaignMissionRuntime.Active?.Task?.Flash(origin,direction,range,halfAngle);
        float peakPush = CampaignMissionRuntime.Active?.SkillEffect(CampaignSkillEffectType.FlashConePush).x ?? 0f;
        foreach (Collider2D hit in coneOverlaps)
        {
            if (hit == null) continue;
            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.currentHealth <= 0f) continue;
            Vector2 offset = (Vector2)enemy.transform.position - (Vector2)origin;
            Vector2 closestOffset = hit.ClosestPoint(origin) - (Vector2)origin;
            bool centerInCone = offset.sqrMagnitude <= range * range && Vector2.Angle(direction, offset) <= halfAngle;
            bool colliderInCone = closestOffset.sqrMagnitude <= range * range && Vector2.Angle(direction, closestOffset) <= halfAngle;
            // Flash concussion is guaranteed on a cone hit, including against status-immune enemies.
            if (!centerInCone && !colliderInCone) continue;
            var mission=CampaignMissionRuntime.Active;
            if(!beam.supernova && mission && mission.HasUpgrade(MissionUpgradeEffect.Supernova))
            {
                beam.supernova=true;
                mission.FlashBurst(enemy.transform.position, false);
                mission.Pulse(enemy.transform.position,mission.UpgradeSettings.supernovaRadius,new Color(1f,.6f,.24f),.4f,.45f);
                if(enemy.currentHealth<=0)continue;
            }
            bool wasStunned = enemy.IsCampaignFlashStunned;
            enemy.ApplyCampaignFlashStun(FlashData.Shared.stunDuration * campaignDurationMultiplier);
            if (!wasStunned && enemy.IsCampaignFlashStunned)
            {
                if (!beam.playedGrunt && CampaignMissionRuntime.Active?.IsResolved == false &&
                    enemy.TryGetComponent<HandleAttackOnEnemy>(out var target))
                    beam.playedGrunt = target.TryPlayFlashGrunt();
                EnemyStunned?.Invoke(enemy);
            }
            if (peakPush > 0f && beam.repelledEnemies.Add(enemy))
            {
                Vector2 away = enemy.transform.position - transform.position;
                // Use the full cone length so the expanding front does not weaken every first contact equally.
                float distanceFraction = Mathf.Clamp01(away.magnitude / beam.coneRange);
                float speed = peakPush * Mathf.Lerp(1f, .25f, distanceFraction);
                if (beam.repelledEnemies.Count == 1) CampaignAudio.Play(CampaignSound.FlashPush, .21f, .035f, .1f);
                enemy.ApplyCampaignFlashRepulsion(away.sqrMagnitude > .0001f ? away : direction, speed);
            }
        }
    }

    private void SetConeHitbox(PolygonCollider2D hitbox, float range, float angle)
    {
        if (hitbox == null) return;

        int segments = Mathf.Clamp(FlashData.Shared.hitboxArcSegments, 3, 64);
        Vector2[] points = new Vector2[segments + 2];
        points[0] = Vector2.zero;
        float halfAngle = angle * 0.5f;
        for (int i = 0; i <= segments; i++)
        {
            float degrees = Mathf.Lerp(-halfAngle, halfAngle, i / (float)segments);
            float radians = degrees * Mathf.Deg2Rad;
            points[i + 1] = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * range;
        }
        hitbox.pathCount = 1;
        hitbox.SetPath(0, points);
    }

    private void OnDrawGizmosSelected()
    {
        FlashData data = FlashData.Shared;
        if (data == null) return;
        Transform source = beamOrigin != null ? beamOrigin : transform;
        Vector3 origin = source.position;
        float halfAngle = data.coneAngle * 0.5f;
        Vector3 previous = origin;
        Gizmos.color = new Color(0.25f, 0.9f, 1f, 0.85f);
        for (int i = 0; i <= 24; i++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, i / 24f);
            Vector3 point = origin + Quaternion.AngleAxis(angle, Vector3.forward) * source.right * data.coneRange;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
        Gizmos.DrawLine(previous, origin);
    }

    private void OnDisable()
    {
        for (int i = 0; i < activeBeams.Count; i++)
        {
            if (activeBeams[i].transform != null)
                Destroy(activeBeams[i].transform.gameObject);
            if (activeBeams[i].coneLight != null)
                Destroy(activeBeams[i].coneLight.gameObject);
        }
        activeBeams.Clear();
    }
}
