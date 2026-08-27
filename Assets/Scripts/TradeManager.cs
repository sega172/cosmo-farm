using System;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct TradeFlightOrder
{
    public string ProductId;
    public int RewardMoney;
    public int DeliveredSeeds;
    public int DeliveredCrops;

    public TradeFlightOrder(string productId, int rewardMoney, int deliveredSeeds, int deliveredCrops)
    {
        ProductId = productId;
        RewardMoney = rewardMoney;
        DeliveredSeeds = deliveredSeeds;
        DeliveredCrops = deliveredCrops;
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
        else
        {
            Destroy(gameObject);
        }
    }

    public List<TradeProductConfig> GetAllConfigs()
    {
        return _products;
    }

    public TradeProductConfig GetConfig(string productId)
    {
        for (int i = 0; i < _products.Count; i++)
        {
            if (_products[i] != null && _products[i].ProductId == productId)
            {
                return _products[i];
            }
        }
        return null;
    }

    public int GetDemand(string productId)
    {
        var config = GetConfig(productId);
        if (config == null) return 0;

        string key = $"Trade_Demand_{productId}";
        if (!PlayerPrefs.HasKey(key) || PlayerPrefs.GetInt(key) <= 0)
        {
            RefreshDemand(productId);
        }

        return PlayerPrefs.GetInt(key, config.MinDemand);
    }

    public void RefreshDemand(string productId)
    {
        var config = GetConfig(productId);
        if (config == null) return;

        float mult = MarsColonyManager.Instance != null ? MarsColonyManager.Instance.GetDemandMultiplier() : 1f;
        if (EventManager.Instance != null)
        {
            mult *= EventManager.Instance.GetTotalDemandMultiplier();
        }
        int minD = Mathf.Max(1, Mathf.RoundToInt(config.MinDemand * mult));
        int maxD = Mathf.Max(minD, Mathf.RoundToInt(config.MaxDemand * mult));
        int newDemand = UnityEngine.Random.Range(minD, maxD + 1);

        PlayerPrefs.SetInt($"Trade_Demand_{productId}", newDemand);
        PlayerPrefs.Save();
        OnTradeDataChanged?.Invoke();
    }

    public bool ExecuteFlightOrder(string productId, int cropsToSell, int seedsToBuy)
    {
        var config = GetConfig(productId);
        if (config == null) return false;

        int currentCrops = InventoryManager.Instance.GetCropCount(productId);
        int currentMoney = InventoryManager.Instance.GetMoney();
        int currentDemand = GetDemand(productId);

        if (cropsToSell > currentCrops || cropsToSell > currentDemand) return false;

        int seedCost = seedsToBuy * config.SeedBuyPrice;
        if (seedCost > currentMoney) return false;

        if (cropsToSell <= 0 && seedsToBuy <= 0) return false;

        // Списываем отгруженный урожай
        if (cropsToSell > 0)
        {
            InventoryManager.Instance.RemoveCrops(productId, cropsToSell);
            int remainingDemand = Mathf.Max(0, currentDemand - cropsToSell);
            PlayerPrefs.SetInt($"Trade_Demand_{productId}", remainingDemand);
            PlayerPrefs.Save();
        }

        // Списываем деньги за покупку семян
        if (seedCost > 0)
        {
            InventoryManager.Instance.RemoveMoney(seedCost);
        }

        int rewardMoney = cropsToSell * config.BaseSellPrice;
        var order = new TradeFlightOrder(productId, rewardMoney, seedsToBuy, cropsToSell);

        OnTradeDataChanged?.Invoke();

        if (Shuttle.Instance != null)
        {
            Shuttle.Instance.LaunchFlight(order);
            return true;
        }

        return false;
    }

    public void OnFlightCompleted(TradeFlightOrder order)
    {
        if (order.RewardMoney > 0)
        {
            InventoryManager.Instance.AddMoney(order.RewardMoney);
        }

        if (order.DeliveredSeeds > 0)
        {
            InventoryManager.Instance.AddSeeds(order.ProductId, order.DeliveredSeeds);
        }

        if (order.DeliveredCrops > 0)
        {
            MarsColonyManager.Instance?.OnCropsDelivered(order.ProductId, order.DeliveredCrops);
        }

        // Если спрос Марса был полностью удовлетворен, генерируем новый
        int remainingDemand = PlayerPrefs.GetInt($"Trade_Demand_{order.ProductId}", 0);
        if (remainingDemand <= 0)
        {
            RefreshDemand(order.ProductId);
        }
        else
        {
            OnTradeDataChanged?.Invoke();
        }
    }

    private void InitializeDemandsIfNeeded()
    {
        for (int i = 0; i < _products.Count; i++)
        {
            if (_products[i] != null)
            {
                GetDemand(_products[i].ProductId);
            }
        }
    }
}
