using UnityEngine;

[CreateAssetMenu(fileName = "TradeProductConfig", menuName = "CosmoFarm/TradeProductConfig")]
public class TradeProductConfig : ScriptableObject
{
    [SerializeField] private string _productId = "redis";
    [SerializeField] private string _displayName = "Редис";
    [SerializeField] private int _baseSellPrice = 25;
    [SerializeField] private int _seedBuyPrice = 10;
    [SerializeField] private int _minDemand = 3;
    [SerializeField] private int _maxDemand = 8;
    [SerializeField] private float _foodValue = 15f;
    [SerializeField] private float _developmentValue = 25f;
    [SerializeField] private float _developmentCap = 100f;
    [SerializeField] private float _requiredDevelopmentPoints;

    public string ProductId => _productId;
    public string DisplayName => _displayName;
    public int BaseSellPrice => _baseSellPrice;
    public int SeedBuyPrice => _seedBuyPrice;
    public int MinDemand => _minDemand;
    public int MaxDemand => _maxDemand;
    public float FoodValue => _foodValue;
    public float NutritionValue => Mathf.Max(0.1f, _foodValue);
    public float DevelopmentValue => _developmentValue;
    public float DevelopmentCap => _developmentCap;
    public float RequiredDevelopmentPoints => Mathf.Max(0f, _requiredDevelopmentPoints);
}
