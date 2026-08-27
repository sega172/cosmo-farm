using UnityEngine;
using UnityEngine.EventSystems;

public class BuildingDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private BuildingDefinition _definition;
    private BuildingSystem _buildingSystem;
    private RectTransform _rectTransform;
    private bool _placementStarted;

    public void Configure(BuildingSystem buildingSystem, BuildingDefinition definition)
    {
        _buildingSystem = buildingSystem;
        _definition = definition;
        _rectTransform = transform as RectTransform;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _placementStarted = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_placementStarted && _rectTransform != null
            && !RectTransformUtility.RectangleContainsScreenPoint(_rectTransform, eventData.position, eventData.pressEventCamera))
        {
            _placementStarted = true;
            _buildingSystem?.BeginPlacement(_definition, eventData.position);
        }

        if (!_placementStarted) return;
        _buildingSystem?.UpdatePlacement(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_placementStarted) return;
        _buildingSystem?.EndPlacement(eventData.position);
        _placementStarted = false;
    }
}
