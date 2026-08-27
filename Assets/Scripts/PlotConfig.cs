using UnityEngine;

[CreateAssetMenu(fileName = "PlotConfig", menuName = "CosmoFarm/PlotConfig")]
public class PlotConfig : ScriptableObject
{
    [SerializeField] private float _growthDuration = 10f;
    [SerializeField] private float _energyConsumptionRate = 2f;
    [SerializeField] private GameObject _plantPrefab;
    [SerializeField] private string _cropId = "redis";
    [SerializeField] private string _cropDisplayName = "Редис";
    [SerializeField] private int _minSeeds = 1;
    [SerializeField] private int _maxSeeds = 3;
    [SerializeField] private int _harvestAmount = 1;
    [SerializeField] private Color _plotColor = new Color(0.42f, 0.25f, 0.12f, 1f);
    [SerializeField] private AnimationCurve _dropProbabilityCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    public float GrowthDuration => _growthDuration;
    public float EnergyConsumptionRate => _energyConsumptionRate;
    public GameObject PlantPrefab => _plantPrefab;
    public string CropId => _cropId;
    public string CropDisplayName => _cropDisplayName;
    public int MinSeeds => _minSeeds;
    public int MaxSeeds => _maxSeeds;
    public int HarvestAmount => _harvestAmount;
    public Color PlotColor => _plotColor;
    public AnimationCurve DropProbabilityCurve => _dropProbabilityCurve;
}
