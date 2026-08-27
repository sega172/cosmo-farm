using System;
using UnityEngine;

public class BuildingInstance : MonoBehaviour
{
    [SerializeField] private string _persistentId;
    [SerializeField] private string _buildingTypeId;
    [SerializeField] private Vector2Int _cell;

    private BuildingDefinition _definition;

    public string PersistentId => _persistentId;
    public string BuildingTypeId => _buildingTypeId;
    public Vector2Int Cell => _cell;
    public BuildingDefinition Definition => _definition;

    public void Configure(string persistentId, BuildingDefinition definition, string buildingTypeId, Vector2Int cell)
    {
        _persistentId = string.IsNullOrEmpty(persistentId) ? Guid.NewGuid().ToString("N") : persistentId;
        _definition = definition;
        _buildingTypeId = definition != null ? definition.BuildingTypeId : buildingTypeId;
        _cell = cell;
    }
}
