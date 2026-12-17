using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Reveals the purified floor inside a circular radius and keeps a 2D point light
/// matched to that area. Put the corrupted SpriteRenderer above the purified one.
/// </summary>
[ExecuteAlways]
public sealed class PurificationReveal : MonoBehaviour
{
    [Min(0.01f)]
    [SerializeField] public float radius = 2f;
    [Min(0.01f)] public float WinRadius = 10f;
    public UnityEvent OnWinGame = new UnityEvent();
    public bool NotifyAtWinRadius { get; set; } = true;
    [Min(0f)]
    [Tooltip("Extra light radius beyond the purification edge, used only for the soft falloff.")]
    [SerializeField] private float glowLightPadding = 0.75f;
    [Header("Enemy effects")]
    [Range(0f, 100f)]
    [Tooltip("Percentage of enemy movement speed removed while inside this tower's purification radius.")]
    public float enemySlowDownPercentage = 30f;
    [Min(1)]
    [Tooltip("Number of separate entries into the tower light required to expose a protected enemy.")]
    public int towerLightExpose = 1;
    [SerializeField] private SpriteMask revealMask;
    [SerializeField] private Light2D purificationLight;
    [SerializeField] private SpriteRenderer corruptedFloor;
    [SerializeField] private SpriteRenderer edgeGlow;
    private bool hasInvokedWinGame;
    private System.Func<float, (float core, float width)> visualRadiiAt;

    public Light2D PurificationLight => purificationLight;

    public float Radius
    {
        get => radius;
        set
        {
            radius = Mathf.Max(0.01f, value);
            ApplyRadius();
        }
    }

    public float EnemySpeedMultiplierInsideLight => 1f - Mathf.Clamp(enemySlowDownPercentage, 0f, 100f) / 100f;

    private void OnEnable()
    {
        ApplyRadius();
    }

    private void OnValidate()
    {
        radius = Mathf.Max(0.01f, radius);
        ApplyRadius();
    }

    // The mask follows the visible core. Combat and the win condition still use Radius.
    internal void SetVisualRadii(System.Func<float, (float core, float width)> radiiAt)
    {
        visualRadiiAt = radiiAt;
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        var (core, width) = visualRadiiAt?.Invoke(radius) ?? (radius, glowLightPadding);
        Vector3 scale = Vector3.one * (core * 2f);
        if (revealMask != null) revealMask.transform.localScale = scale;
        if (edgeGlow != null) edgeGlow.transform.localScale = scale;
        if (purificationLight != null)
            SetLightRadii(purificationLight, core, width, visualRadiiAt != null);
    }

    public static void SetLightRadii(Light2D light, float radius, float width, bool stepped)
    {
        // Keep real 2D shadows. The campaign shader handles the falloff in discrete bands.
        float outer = radius + width;
        light.pointLightOuterRadius = outer;
        light.pointLightInnerRadius = stepped ? Mathf.Max(radius, outer - .001f) : radius;
    }

    private void ApplyRadius()
    {

        if (corruptedFloor != null)
        {
            corruptedFloor.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        }

        if (revealMask != null)
        {
            if (corruptedFloor != null)
            {
                // Cover the full order range on the corrupted sprite's sorting layer.
                // The default SpriteMask range of order 0 only fails as soon as a
                // scene's floor renderers are drawn at a different order.
                revealMask.backSortingLayerID = corruptedFloor.sortingLayerID;
                revealMask.frontSortingLayerID = corruptedFloor.sortingLayerID;
            }
            revealMask.backSortingOrder = short.MinValue;
            revealMask.frontSortingOrder = short.MaxValue;
            revealMask.isCustomRangeActive = true;
        }

        if (edgeGlow != null && corruptedFloor != null)
        {
            edgeGlow.sortingLayerID = corruptedFloor.sortingLayerID;
            edgeGlow.sortingOrder = corruptedFloor.sortingOrder + 1;
        }

        UpdateVisuals();

        if (Application.isPlaying && NotifyAtWinRadius && !hasInvokedWinGame && radius >= Mathf.Max(0.01f, WinRadius))
        {
            hasInvokedWinGame = true;
            OnWinGame?.Invoke();
        }
    }

}
