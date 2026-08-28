using UnityEngine;

[CreateAssetMenu(fileName = "ResearchStationConfig", menuName = "CosmoFarm/ResearchStationConfig")]
public class ResearchStationConfig : ScriptableObject
{
    [SerializeField] private float _researchPointsPerSecond = 0.5f;
    [SerializeField] private float _energyConsumptionRate = 6f;

    public float ResearchPointsPerSecond => Mathf.Max(0f, _researchPointsPerSecond);
    public float EnergyConsumptionRate => Mathf.Max(0f, _energyConsumptionRate);
}
