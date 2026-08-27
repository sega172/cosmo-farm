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

    public static TradeManager Instance { get; private set; }

    [SerializeField] private List<TradeProductConfig> _products = new List<TradeProductConfig>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            InitializeDemandsIfNeeded();
        }
        else Destroy(gameObject);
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

    public int GetDemand(string productId)
    {
        TradeProductConfig config = GetConfig(productId);
        if (config == null) return 0;
        string key = $"Trade_Demand_{productId}";
        if (!PlayerPrefs.HasKey(key) || PlayerPrefs.GetInt(key) <= 0) RefreshDemand(productId);
        return PlayerPrefs.GetInt(key, config.MinDemand);
    }

    public void RefreshDemand(string productId)
    {
        TradeProductConfig config = GetConfig(productId);
        if (config == null) return;
        float multiplier = MarsColonyManager.Instance != null ? MarsColonyManager.Instance.GetDemandMultiplier() : 1f;
        if (EventManager.Instance != null) multiplier *= EventManager.Instance.GetTotalDemandMultiplier();
        int minDemand = Mathf.Max(1, Mathf.RoundToInt(config.MinDemand * multiplier));
        int maxDemand = Mathf.Max(minDemand, Mathf.RoundToInt(config.MaxDemand * multiplier));
        PlayerPrefs.SetInt($"Trade_Demand_{productId}", UnityEngine.Random.Range(minDemand, maxDemand + 1));
        PlayerPrefs.Save();
        OnTradeDataChanged?.Invoke();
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
            if (sellCount > InventoryManager.Instance.GetCropCount(config.ProductId) || sellCount > GetDemand(config.ProductId)) return false;
            seedCost += buyCount * config.SeedBuyPrice;
            if (sellCount > 0 || buyCount > 0) order.Lines.Add(new TradeOrderLine(config.ProductId, sellCount * config.BaseSellPrice, buyCount, sellCount));
        }

        if (order.Lines.Count == 0 || seedCost > InventoryManager.Instance.GetMoney()) return false;
        for (int i = 0; i < order.Lines.Count; i++)
        {
            TradeOrderLine line = order.Lines[i];
            if (line.DeliveredCrops <= 0) continue;
            InventoryManager.Instance.RemoveCrops(line.ProductId, line.DeliveredCrops);
            PlayerPrefs.SetInt($"Trade_Demand_{line.ProductId}", Mathf.Max(0, GetDemand(line.ProductId) - line.DeliveredCrops));
        }
        if (seedCost > 0) InventoryManager.Instance.RemoveMoney(seedCost);
        PlayerPrefs.Save();
        OnTradeDataChanged?.Invoke();
        Shuttle.Instance.LaunchFlight(order);
        return true;
    }

    public void OnFlightCompleted(TradeFlightOrder order)
    {
        if (order == null) return;
        for (int i = 0; i < order.Lines.Count; i++)
        {
            TradeOrderLine line = order.Lines[i];
            if (line.RewardMoney > 0) InventoryManager.Instance.AddMoney(line.RewardMoney);
            if (line.DeliveredSeeds > 0) InventoryManager.Instance.AddSeeds(line.ProductId, line.DeliveredSeeds);
            if (line.DeliveredCrops > 0) MarsColonyManager.Instance?.OnCropsDelivered(line.ProductId, line.DeliveredCrops);
            if (PlayerPrefs.GetInt($"Trade_Demand_{line.ProductId}", 0) <= 0) RefreshDemand(line.ProductId);
        }
        OnTradeDataChanged?.Invoke();
    }

    private void InitializeDemandsIfNeeded()
    {
        for (int i = 0; i < _products.Count; i++) if (_products[i] != null) GetDemand(_products[i].ProductId);
    }
}
