using UnityEngine;

public enum EventCategory
{
    Mars,
    Cosmic
}

[CreateAssetMenu(fileName = "GameEventConfig", menuName = "CosmoFarm/GameEventConfig")]
public class GameEventSO : ScriptableObject
{
    [SerializeField] private string _eventId = "mars_drought";
    [SerializeField] private string _title = "Засуха на Марсе";
    [SerializeField] private string _description = "Потребность в продовольствии резко возросла.";
    [SerializeField] private EventCategory _category = EventCategory.Mars;
    [SerializeField] private float _duration = 30f;
    [SerializeField] private float _demandMultiplier = 1.5f;
    [SerializeField] private float _foodConsumptionMultiplier = 1.2f;
    [SerializeField] private float _solarEfficiencyMultiplier = 1f;
    [SerializeField] private float _dustAccumulationMultiplier = 1f;
    [SerializeField] private float _equipmentDamageChance = 0f;
    [SerializeField] private string _colorHex = "#FF9500";

    public string EventId => _eventId;
    public string Title => _title;
    public string Description => _description;
    public EventCategory Category => _category;
    public float Duration => _duration;
    public float DemandMultiplier => _demandMultiplier;
    public float FoodConsumptionMultiplier => _foodConsumptionMultiplier;
    public float SolarEfficiencyMultiplier => _solarEfficiencyMultiplier;
    public float DustAccumulationMultiplier => _dustAccumulationMultiplier;
    public float EquipmentDamageChance => _equipmentDamageChance;
    public string ColorHex => _colorHex;
}
