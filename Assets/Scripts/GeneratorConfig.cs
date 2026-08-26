using UnityEngine;

[CreateAssetMenu(fileName = "GeneratorConfig", menuName = "CosmoFarm/GeneratorConfig")]
public class GeneratorConfig : ScriptableObject
{
    [SerializeField] private float _productionRate = 15f;

    public float ProductionRate => _productionRate;
}
