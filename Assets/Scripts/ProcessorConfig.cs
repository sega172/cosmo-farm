using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ProcessorConfig", menuName = "CosmoFarm/ProcessorConfig")]
public class ProcessorConfig : ScriptableObject
{
    [SerializeField] private float _energyConsumptionRate = 10f;
    [SerializeField] private List<ProcessingRecipeDefinition> _recipes = new List<ProcessingRecipeDefinition>();

    public float EnergyConsumptionRate => Mathf.Max(0f, _energyConsumptionRate);
    public IReadOnlyList<ProcessingRecipeDefinition> Recipes => _recipes;
}
