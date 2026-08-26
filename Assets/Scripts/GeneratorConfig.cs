using UnityEngine;

[CreateAssetMenu(fileName = "GeneratorConfig", menuName = "CosmoFarm/GeneratorConfig")]
public class GeneratorConfig : ScriptableObject
{
    [SerializeField] private float _productionRate = 15f;
    [SerializeField] private float _dustAccumulationRate = 0.02f;

    public float ProductionRate => _productionRate;
    public float DustAccumulationRate => _dustAccumulationRate;
}
