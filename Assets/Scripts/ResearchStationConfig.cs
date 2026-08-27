using UnityEngine;

[CreateAssetMenu(fileName = "ResearchStationConfig", menuName = "CosmoFarm/ResearchStationConfig")]
public class ResearchStationConfig : ScriptableObject
{
    [SerializeField] private float _researchPointsPerSecond = 1f;
    [SerializeField] private float _energyConsumptionRate = 8f;

    public float ResearchPointsPerSecond => Mathf.Max(0f, _researchPointsPerSecond);
    public float EnergyConsumptionRate => Mathf.Max(0f, _energyConsumptionRate);
}
