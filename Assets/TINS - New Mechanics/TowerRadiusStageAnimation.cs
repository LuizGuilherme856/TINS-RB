using TINS.Campaign;
using UnityEngine;

/// <summary>Maps the existing light radius or tutorial deposits to the furnace's four fire stages.</summary>
[DisallowMultipleComponent]
public sealed class TowerRadiusStageAnimation : MonoBehaviour
{
    [SerializeField] private PurificationReveal purificationReveal;
    [SerializeField] private Animator towerAnimator;
    [SerializeField, Min(.01f)] private float firstStageRadius = 3f;
    [SerializeField, Min(.01f)] private float secondStageRadius = 7f;
    [SerializeField, Min(.01f)] private float thirdStageRadius = 11f;
    [SerializeField, Min(.01f)] private float finalStageRadius = 15f;

    private FurnaceVisual visual;
    private FurnaceArrival arrival;
    private TowerCrystalDeposit delivery;
    private int deliveryGoal;
    private int currentStage;

    private void Awake()
    {
        visual = GetComponentInChildren<FurnaceVisual>();
        if (visual) arrival = visual.GetComponent<FurnaceArrival>();
        if (visual && towerAnimator) towerAnimator.gameObject.SetActive(false);
    }

    private void OnValidate()
    {
        secondStageRadius = Mathf.Max(firstStageRadius + .01f, secondStageRadius);
        thirdStageRadius = Mathf.Max(secondStageRadius + .01f, thirdStageRadius);
        finalStageRadius = Mathf.Max(thirdStageRadius + .01f, finalStageRadius);
    }

    public void BeginMission(TowerCrystalDeposit source, int tutorialGoal, bool repulsion)
    {
        delivery = source;
        deliveryGoal = tutorialGoal;
        currentStage = 1;
        if (arrival) arrival.Launch();
        if (!arrival || arrival.Ready) Restore(source, tutorialGoal, repulsion);
    }

    public void Restore(TowerCrystalDeposit source, int tutorialGoal, bool repulsion)
    {
        delivery = source;
        deliveryGoal = tutorialGoal;
        currentStage = CalculateStage();
        if (arrival) arrival.Restore(currentStage, repulsion);
        else visual.Restore(currentStage, repulsion);
    }

    private int CalculateStage()
    {
        if (deliveryGoal > 0) return 1 + Mathf.Clamp(delivery.SoulsDelivered * 3 / deliveryGoal, 0, 3);
        float radius = purificationReveal.Radius;
        if (radius >= finalStageRadius) return 4;
        if (radius >= thirdStageRadius) return 3;
        return radius >= secondStageRadius ? 2 : 1;
    }

    private void Update()
    {
        if (!visual || !visual.isActiveAndEnabled || !purificationReveal) return;
        int stage = CalculateStage();
        if (stage == currentStage) return;
        currentStage = stage;
        visual.RequestStage(stage);
    }
}
