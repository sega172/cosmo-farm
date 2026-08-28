using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct TradeOrderLine
{
    public string ProductId;
    public int RewardMoney;
    public int DeliveredSeeds;
    public int DeliveredCrops;

    public TradeOrderLine(string productId, int rewardMoney, int deliveredSeeds, int deliveredCrops)
    {
        ProductId = productId;
        RewardMoney = rewardMoney;
        DeliveredSeeds = deliveredSeeds;
        DeliveredCrops = deliveredCrops;
    }
}

[Serializable]
public class TradeFlightOrder
{
    public List<TradeOrderLine> Lines = new List<TradeOrderLine>();
    public int SeedCost;
    public int TotalRewardMoney
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Lines.Count; i++) total += Lines[i].RewardMoney;
            return total;
        }
    }

    public int TotalDeliveredSeeds
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Lines.Count; i++) total += Lines[i].DeliveredSeeds;
            return total;
        }
    }
}

public class TradeManager : MonoBehaviour
{
    public event Action OnTradeDataChanged;

    [SerializeField] private List<TradeProductConfig> _products = new List<TradeProductConfig>();
    [SerializeField] private float _shortagePriceMultiplier = 2f;
    [SerializeField] private float _oversupplyPriceMultiplier = 0.4f;
    [SerializeField] private float _fullOversupplySaturation = 1.75f;

    private bool _isSubscribedToColony;

    public static TradeManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else Destroy(gameObject);
    }

    private void OnEnable()
    {
        SubscribeToMarketFactors();
    }

    private void Start()
    {
        SubscribeToMarketFactors();
    }

    private void OnDisable()
    {
        UnsubscribeFromMarketFactors();
    }

    public List<TradeProductConfig> GetAllConfigs() => _products;

    public TradeProductConfig GetConfig(string productId)
    {
        for (int i = 0; i < _products.Count; i++)
        {
            if (_products[i] != null && _products[i].ProductId == productId) return _products[i];
        }
        return null;
    }

    public bool IsProductUnlocked(string productId)
    {
        TradeProductConfig config = GetConfig(productId);
        if (config == null) return false;
        return config.RequiredDevelopmentPoints <= 0f || MarsColonyManager.Instance != null
            && MarsColonyManager.Instance.DevelopmentPoints >= config.RequiredDevelopmentPoints;
    }

    public int GetAvailableCropCount(string productId)
    {
        return LogisticsNetwork.GetTotalAmount(LogisticsResourceType.Crop, productId);
    }

    public void NotifyStorageChanged()
    {
        OnTradeDataChanged?.Invoke();
    }

    public int GetDemand(string productId)
    {
        TradeProductConfig config = GetConfig(productId);
        if (config == null || MarsColonyManager.Instance == null) return 0;
        float deficit = Mathf.Max(0f, MarsColonyManager.Instance.GetNutritionTarget(productId)
            - MarsColonyManager.Instance.GetNutritionStock(productId));
        return Mathf.CeilToInt(deficit / config.NutritionValue);
    }

    public void RefreshDemand(string productId)
    {
        OnTradeDataChanged?.Invoke();
    }

    public int GetSellUnitPrice(string productId)
    {
        TradeProductConfig config = GetConfig(productId);
        if (config == null) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(config.BaseSellPrice * GetPriceMultiplier(config, 0f)));
    }

    public int CalculateSaleRevenue(string productId, int amount)
    {
        TradeProductConfig config = GetConfig(productId);
        if (config == null || amount <= 0) return 0;
        float midpointNutrition = amount * config.NutritionValue * 0.5f;
        float averageMultiplier = GetPriceMultiplier(config, midpointNutrition);
        return Mathf.Max(amount, Mathf.RoundToInt(amount * config.BaseSellPrice * averageMultiplier));
    }

    public float GetPriceMultiplier(string productId)
    {
        TradeProductConfig config = GetConfig(productId);
        return config != null ? GetPriceMultiplier(config, 0f) : 1f;
    }

    public float GetAveragePriceMultiplier()
    {
        float total = 0f;
        int count = 0;
        for (int i = 0; i < _products.Count; i++)
        {
            if (_products[i] == null) continue;
            total += GetPriceMultiplier(_products[i], 0f);
            count++;
        }
        return count > 0 ? total / count : 1f;
    }

    public string GetMarketStatusText(string productId)
    {
        float saturation = MarsColonyManager.Instance != null
            ? MarsColonyManager.Instance.GetNutritionSaturation(productId)
            : 1f;
        if (saturation < 1f) return "дефицит";
        if (saturation < 1.5f) return "норма";
        return "избыток";
    }

    public bool ExecuteFlightOrder(IReadOnlyDictionary<string, int> cropsToSell, IReadOnlyDictionary<string, int> seedsToBuy)
    {
        if (InventoryManager.Instance == null || Shuttle.Instance == null || Shuttle.Instance.State != Shuttle.ShuttleState.Docked) return false;
        int seedCost = 0;
        TradeFlightOrder order = new TradeFlightOrder();

        for (int i = 0; i < _products.Count; i++)
        {
            TradeProductConfig config = _products[i];
            if (config == null) continue;
            cropsToSell.TryGetValue(config.ProductId, out int sellCount);
            seedsToBuy.TryGetValue(config.ProductId, out int buyCount);
            if (sellCount < 0 || buyCount < 0) return false;
            if (buyCount > 0 && !IsProductUnlocked(config.ProductId)) return false;
            if (sellCount > GetAvailableCropCount(config.ProductId)) return false;
            seedCost += buyCount * config.SeedBuyPrice;
            if (sellCount > 0 || buyCount > 0) order.Lines.Add(new TradeOrderLine(config.ProductId,
                CalculateSaleRevenue(config.ProductId, sellCount), buyCount, sellCount));
        }

        if (order.Lines.Count == 0 || seedCost > InventoryManager.Instance.GetMoney()) return false;
        order.SeedCost = seedCost;
        if (seedCost > 0 && !InventoryManager.Instance.RemoveMoney(seedCost)) return false;
        if (!Shuttle.Instance.BeginLoading(order))
        {
            OnFlightCancelled(order);
            return false;
        }
        for (int i = 0; i < order.Lines.Count; i++)
        {
            TradeOrderLine line = order.Lines[i];
            if (line.DeliveredCrops <= 0) continue;
            if (!LogisticsNetwork.TryAssignShipment(LogisticsResourceType.Crop, line.ProductId,
                line.DeliveredCrops, Shuttle.Instance))
            {
                Debug.LogError($"Не удалось назначить груз для шаттла: {line.ProductId} x{line.DeliveredCrops}");
                Shuttle.Instance.CancelLoading();
                return false;
            }
        }
        PlayerPrefs.Save();
        OnTradeDataChanged?.Invoke();
        return true;
    }

    public void OnFlightCompleted(TradeFlightOrder order)
    {
        if (order == null) return;
        for (int i = 0; i < order.Lines.Count; i++)
        {
            TradeOrderLine line = order.Lines[i];
            if (line.RewardMoney > 0) InventoryManager.Instance.AddMoney(line.RewardMoney);
            for (int seedIndex = 0; seedIndex < line.DeliveredSeeds; seedIndex++)
            {
                int column = seedIndex % 3;
                int row = seedIndex / 3;
                Vector3 offset = new Vector3((column - 1) * 0.55f, 0.45f, row * 0.55f);
                LogisticsResourceItem.Spawn(LogisticsResourceType.Seed, line.ProductId, 1,
                    Shuttle.Instance.LogisticsPosition + offset);
            }
            if (line.DeliveredCrops > 0) MarsColonyManager.Instance?.OnCropsDelivered(line.ProductId, line.DeliveredCrops);
        }
        OnTradeDataChanged?.Invoke();
    }

    public void OnFlightCancelled(TradeFlightOrder order)
    {
        if (order == null) return;
        if (order.SeedCost > 0) InventoryManager.Instance?.AddMoney(order.SeedCost);
        PlayerPrefs.Save();
        OnTradeDataChanged?.Invoke();
    }

    private float GetPriceMultiplier(TradeProductConfig config, float additionalNutrition)
    {
        if (config == null || MarsColonyManager.Instance == null) return 1f;
        float saturation = MarsColonyManager.Instance.GetNutritionSaturation(config.ProductId,
            additionalNutrition);
        if (saturation < 1f)
        {
            return Mathf.Lerp(Mathf.Max(1f, _shortagePriceMultiplier), 1f, Mathf.Clamp01(saturation));
        }

        float oversupplyProgress = Mathf.InverseLerp(1f, Mathf.Max(1.01f, _fullOversupplySaturation),
            saturation);
        return Mathf.Lerp(1f, Mathf.Clamp(_oversupplyPriceMultiplier, 0.05f, 1f), oversupplyProgress);
    }

    private void SubscribeToMarketFactors()
    {
        if (!_isSubscribedToColony && MarsColonyManager.Instance != null)
        {
            MarsColonyManager.Instance.OnColonyDataChanged += HandleMarketFactorsChanged;
            _isSubscribedToColony = true;
        }
    }

    private void UnsubscribeFromMarketFactors()
    {
        if (_isSubscribedToColony && MarsColonyManager.Instance != null)
        {
            MarsColonyManager.Instance.OnColonyDataChanged -= HandleMarketFactorsChanged;
        }
        _isSubscribedToColony = false;
    }

    private void HandleMarketFactorsChanged()
    {
        OnTradeDataChanged?.Invoke();
    }
}
