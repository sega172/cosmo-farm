using UnityEngine;

[CreateAssetMenu(fileName = "BiofuelGeneratorConfig", menuName = "CosmoFarm/BiofuelGeneratorConfig")]
public class BiofuelGeneratorConfig : ScriptableObject
{
    [SerializeField] private float _productionRate = 50f;
    [SerializeField] private float _fuelConsumptionPerSecond = 0.2f;
    [SerializeField] private float _tankCapacity = 30f;

    public float ProductionRate => Mathf.Max(0f, _productionRate);
    public float FuelConsumptionPerSecond => Mathf.Max(0f, _fuelConsumptionPerSecond);
    public float TankCapacity => Mathf.Max(1f, _tankCapacity);
}
