using UnityEngine;
using TINS.Campaign;
using MoreMountains.Feedbacks;

/// <summary>A soul on the ground, orbiting its carrier or travelling to the furnace.</summary>
[RequireComponent(typeof(Collider2D), typeof(Rigidbody2D))]
public sealed class BlueCrystalPickup : MonoBehaviour
{
    [SerializeField, Min(1)] private int value = 1;
    [SerializeField, Min(0.1f)] private float pickupRadius = 0.8f;
    [SerializeField, Min(0.1f)] private float followLerpSpeed = 12f;
    [SerializeField] private float rotationSpeed = 35f;
    private static Sprite crystalSprite;
    private SpriteRenderer spriteRenderer;
    private Collider2D pickupCollider;
    private Rigidbody2D body;
    private BlueCrystalInventory carrier;
    private int followIndex;
    private float carriedOrbitAngle;
    private bool isCarried;
    private Vector3 victoryStart;
    private float victoryElapsed = 1f;
    private bool isOrbiting;
    private Vector3 orbitCenter;
    private float orbitRadius;
    private float orbitSpeed;
    private float orbitPhase;
    private bool isAbsorbing;
    private float absorbElapsed;
    private float absorbDuration;
    private Vector3 absorbStart;
    private Vector3 absorbTarget;
    private Vector3 absorbStartScale;
    private SpriteRenderer[] sparks;
    private MMF_Player skillCheckFailurePlayer;

    private void Awake()
    {
        spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        pickupCollider = GetComponent<Collider2D>();
        ApplyPickupRadius();
        body = GetComponent<Rigidbody2D>();
        skillCheckFailurePlayer = GetComponent<MMF_Player>();

        if (spriteRenderer != null)
        {
            // Keep artwork assigned on the prefab. Generate a simple fallback only
            // when no sprite was assigned, and preserve the Inspector tint.
            if (spriteRenderer.sprite == null)
                spriteRenderer.sprite = GetCrystalSprite();
            spriteRenderer.sortingLayerName = "Player";
            spriteRenderer.sortingOrder = SpriteLayerByYValue.OrderAt(transform.position.y);
        }
    }

    private void OnValidate()
    {
        pickupRadius = Mathf.Max(0.1f, pickupRadius);
        ApplyPickupRadius();
    }

    private void ApplyPickupRadius()
    {
        CircleCollider2D circle = pickupCollider as CircleCollider2D;
        if (circle == null)
            circle = GetComponent<CircleCollider2D>();
        if (circle != null)
            circle.radius = Mathf.Max(0.1f, pickupRadius);
    }

    public static BlueCrystalPickup Spawn(Vector3 position, int value = 1)
    {
        BlueCrystalPickup prefab = Resources.Load<BlueCrystalPickup>("BlueCrystal");
        if (prefab == null)
        {
            Debug.LogError("Blue crystal prefab is missing. Expected Assets/TINS - New Mechanics/Resources/BlueCrystal.prefab.");
            return null;
        }

        BlueCrystalPickup pickup = Instantiate(prefab, position, prefab.transform.rotation);
        pickup.value = Mathf.Max(1, value);
        pickup.name = "Blue Crystal";
        return pickup;
    }

    private static Sprite GetCrystalSprite()
    {
        if (crystalSprite == null)
            crystalSprite = Sprite.Create(Texture2D.whiteTexture,
                new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f), 1f);
        return crystalSprite;
    }

    private Transform courier;
    internal bool Fetch(Transform cat)
    {
        if (!Loose || !cat) return false;
        courier = cat;
        pickupCollider.enabled = false;
        body.simulated = false;
        return true;
    }

    internal void Deliver(BlueCrystalInventory destination, Transform cat)
    {
        if (courier == cat && cat && destination) destination.Collect(this, value);
    }

    internal bool Loose => !courier && isActiveAndEnabled && !isCarried && !isAbsorbing && !isOrbiting;

    internal int Steal()
    {
        if (!Loose) return 0;
        gameObject.SetActive(false);
        Destroy(gameObject);
        return value;
    }

    internal void CollectOnVictory(BlueCrystalInventory inventory)
    {
        if (!isCarried && isActiveAndEnabled)
        {
            victoryStart = transform.position;
            victoryElapsed = 0f;
            inventory.Collect(this, value, silent: true);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!Loose) return;

        var inventory = other.GetComponentInParent<BlueCrystalInventory>();
        if (inventory == null) return;
        if (CampaignMissionRuntime.Active?.Duo && inventory.TryGetComponent<Health>(out var health) && !health.IsAlive()) return;
        inventory.Collect(this, value);
    }

    public void SetAsCarried(BlueCrystalInventory inventory, int index)
    {
        bool joiningOrbit = inventory != carrier || !isCarried || isOrbiting || isAbsorbing;
        courier = null;
        carrier = inventory;
        followIndex = index;
        isCarried = true;
        isOrbiting = false;
        isAbsorbing = false;

        if (pickupCollider != null)
            pickupCollider.enabled = false;
        if (body != null)
            body.simulated = false;
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingLayerName = "AbovePlayer";
            spriteRenderer.sortingOrder = 25 + index;
        }

        if (joiningOrbit && carrier != null)
            carriedOrbitAngle = carrier.GetPlayerOrbitPhase(index);
    }

    public void SetOrbit(Vector3 center, float radius, float degreesPerSecond, float phase)
    {
        isOrbiting = true;
        orbitCenter = center;
        orbitRadius = Mathf.Max(0f, radius);
        orbitSpeed = degreesPerSecond;
        orbitPhase = phase;
    }

    public void BeginAbsorption(Vector3 center, float duration)
    {
        isOrbiting = false;
        isAbsorbing = true;
        absorbElapsed = 0f;
        absorbDuration = Mathf.Max(0.01f, duration);
        absorbStart = transform.position;
        absorbTarget = center;
        absorbStartScale = transform.localScale;
        if (!spriteRenderer) return;
        // Ghosts reuse only the pixel sprite, never the pickup, its colliders or light.
        sparks = new SpriteRenderer[5];
        for (int i = 0; i < sparks.Length; i++)
        {
            var spark = new GameObject("Rastro da alma").AddComponent<SpriteRenderer>();
            spark.transform.SetParent(transform, false);
            spark.sprite = spriteRenderer.sprite;
            spark.sharedMaterial = spriteRenderer.sharedMaterial;
            spark.sortingLayerID = spriteRenderer.sortingLayerID;
            spark.sortingOrder = spriteRenderer.sortingOrder - 1 - i;
            spark.transform.localScale = spriteRenderer.transform.localScale * (.86f - .12f * i);
            spark.enabled = false;
            sparks[i] = spark;
        }
    }

    public void PlaySkillCheckFailureFeedback()
    {
        if (skillCheckFailurePlayer != null)
            skillCheckFailurePlayer.PlayFeedbacks(transform.position);
    }

    public void PlayCollectSound()
    {
        TowerAudioFeedbacks.Instance?.PlayCrystalPickup();
    }

    private void LateUpdate()
    {
        if (courier)
        {
            transform.position = courier.position + Vector3.up * .87f;
            if (spriteRenderer) spriteRenderer.sortingOrder = SpriteLayerByYValue.OrderAt(courier.position.y) + 1;
            return;
        }
        if (!isCarried)
        {
            if (spriteRenderer) spriteRenderer.sortingOrder = SpriteLayerByYValue.OrderAt(transform.position.y);
            AttractToCollector();
            return;
        }
        if (carrier == null) return;

        if (isAbsorbing)
        {
            absorbElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(absorbElapsed / absorbDuration);
            // Keep most of the transfer visible, even for rapidly delivered souls.
            float eased = t * t;
            transform.position = Vector3.LerpUnclamped(absorbStart, absorbTarget, eased);
            float shrinkProgress = Mathf.InverseLerp(.88f, 1f, t);
            transform.localScale = absorbStartScale * (1f - Mathf.SmoothStep(0f, 1f, shrinkProgress));
            if (t >= 1f) return;
            if (sparks != null)
            {
                for (int i = 0; i < sparks.Length; i++)
                {
                    float at = t - .065f * (i + 1);
                    var spark = sparks[i];
                    spark.enabled = at >= 0f;
                    if (!spark.enabled) continue;
                    spark.transform.position = Vector3.Lerp(absorbStart, absorbTarget, at * at);
                    spark.color = new Color(.55f, .98f, 1f, (.84f - .13f * i) * (1 - Mathf.InverseLerp(.8f, 1f, t)));
                }
            }
            return;
        }

        if (isOrbiting)
        {
            float angle = (Time.unscaledTime * orbitSpeed + orbitPhase) * Mathf.Deg2Rad;
            Vector3 orbitTarget = orbitCenter + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * orbitRadius;
            transform.position = InterpolateTowards(transform.position, orbitTarget, Time.unscaledDeltaTime);
            transform.Rotate(0f, 0f, rotationSpeed * Time.unscaledDeltaTime);
            return;
        }

        carriedOrbitAngle = Mathf.Repeat(carriedOrbitAngle + carrier.GetPlayerOrbitSpeed(followIndex) * Time.deltaTime, 360f);
        float radians = carriedOrbitAngle * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * carrier.PlayerOrbitRadius;
        Vector3 orbit = carrier.transform.position + offset;
        if (victoryElapsed < 1f)
        {
            victoryElapsed = Mathf.Min(1f, victoryElapsed + Time.deltaTime / .62f);
            orbit = Vector3.Lerp(victoryStart, orbit, Mathf.SmoothStep(0f, 1f, victoryElapsed));
        }
        transform.position = orbit;
        transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
    }

    private void AttractToCollector()
    {
        CampaignMissionRuntime mission = CampaignMissionRuntime.Active;
        BlueCrystalInventory target = mission?.CollectorAt(transform.position);
        if (target == null || !target.isActiveAndEnabled) return;

        float reachBonus = mission.SkillEffect(CampaignSkillEffectType.CrystalMagnet).x;
        if (reachBonus <= 0f) return;
        Vector2 offset = (Vector2)(target.transform.position - transform.position);
        float attractionRadius = pickupRadius + reachBonus;
        if (offset.sqrMagnitude > attractionRadius * attractionRadius) return;

        if (offset.sqrMagnitude <= pickupRadius * pickupRadius) target.Collect(this, value);
        else if (body != null) body.position = Vector2.MoveTowards(body.position, target.transform.position, 9f * Time.deltaTime);
    }

    private Vector3 InterpolateTowards(Vector3 current, Vector3 target, float deltaTime)
    {
        float t = 1f - Mathf.Exp(-Mathf.Max(0.1f, followLerpSpeed) * deltaTime);
        return Vector3.Lerp(current, target, t);
    }
}
