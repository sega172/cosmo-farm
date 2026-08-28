using UnityEngine;

public enum BuildingCategory
{
    None,
    Farming,
    Energy,
    Science,
    Processing,
    Logistics
}

[CreateAssetMenu(fileName = "BuildingDefinition", menuName = "CosmoFarm/BuildingDefinition")]
public class BuildingDefinition : ScriptableObject
{
    [SerializeField] private string _buildingTypeId;
    [SerializeField] private string _displayName;
    [SerializeField] private BuildingCategory _category;
    [SerializeField] private GameObject _prefab;
    [SerializeField] private int _constructionCost;
    [SerializeField, Range(0f, 1f)] private float _demolitionRefundRatio = 0.5f;
    [SerializeField] private BuildingDurabilityConfig _durabilityConfig;

    public string BuildingTypeId => _buildingTypeId;
    public string DisplayName => _displayName;
    public BuildingCategory Category => _category;
    public GameObject Prefab => _prefab;
    public int ConstructionCost => Mathf.Max(0, _constructionCost);
    public float DemolitionRefundRatio => Mathf.Clamp01(_demolitionRefundRatio);
    public int DemolitionRefund => Mathf.RoundToInt(ConstructionCost * DemolitionRefundRatio);
    public BuildingDurabilityConfig DurabilityConfig => _durabilityConfig;
}
