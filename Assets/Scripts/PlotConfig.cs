using UnityEngine;

[CreateAssetMenu(fileName = "PlotConfig", menuName = "CosmoFarm/PlotConfig")]
public class PlotConfig : ScriptableObject
{
    [SerializeField] private float _growthDuration = 10f;
    [SerializeField] private float _energyConsumptionRate = 2f;
    [SerializeField] private GameObject _plantPrefab;

    public float GrowthDuration => _growthDuration;
    public float EnergyConsumptionRate => _energyConsumptionRate;
    public GameObject PlantPrefab => _plantPrefab;
}
