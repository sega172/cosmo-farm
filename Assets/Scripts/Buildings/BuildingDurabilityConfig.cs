using UnityEngine;

[CreateAssetMenu(fileName = "BuildingDurabilityConfig", menuName = "CosmoFarm/BuildingDurabilityConfig")]
public class BuildingDurabilityConfig : ScriptableObject
{
    [SerializeField] private float _checkInterval = 60f;
    [SerializeField, Range(0f, 1f)] private float _baseBreakdownChance = 0.025f;
    [SerializeField, Range(0f, 1f)] private float _damagedEfficiencyMultiplier = 0.65f;
    [SerializeField] private float _repairDuration = 6f;

    public float CheckInterval => Mathf.Max(1f, _checkInterval);
    public float BaseBreakdownChance => Mathf.Clamp01(_baseBreakdownChance);
    public float DamagedEfficiencyMultiplier => Mathf.Clamp01(_damagedEfficiencyMultiplier);
    public float RepairDuration => Mathf.Max(0.5f, _repairDuration);
}
