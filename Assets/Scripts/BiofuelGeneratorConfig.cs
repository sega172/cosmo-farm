using UnityEngine;

[CreateAssetMenu(fileName = "BiofuelGeneratorConfig", menuName = "CosmoFarm/BiofuelGeneratorConfig")]
public class BiofuelGeneratorConfig : ScriptableObject
{
    [SerializeField] private float _productionRate = 75f;
    [SerializeField] private float _fuelConsumptionPerSecond = 0.25f;
    [SerializeField] private float _tankCapacity = 50f;

    public float ProductionRate => Mathf.Max(0f, _productionRate);
    public float FuelConsumptionPerSecond => Mathf.Max(0f, _fuelConsumptionPerSecond);
    public float TankCapacity => Mathf.Max(1f, _tankCapacity);
}
