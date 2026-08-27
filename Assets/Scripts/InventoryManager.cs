using System;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public event Action OnInventoryChanged;

    public static InventoryManager Instance { get; private set; }

    [SerializeField] private int _defaultStartingSeeds = 5;
    [SerializeField] private int _defaultStartingMoney = 50;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            InitializeInventoryIfNeeded();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public int GetMoney()
    {
        return PlayerPrefs.GetInt("Inventory_Money", 0);
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0) return;
        int current = GetMoney();
        PlayerPrefs.SetInt("Inventory_Money", current + amount);
        PlayerPrefs.Save();
        OnInventoryChanged?.Invoke();
    }

    public bool RemoveMoney(int amount)
    {
        int current = GetMoney();
        if (current >= amount)
        {
            PlayerPrefs.SetInt("Inventory_Money", current - amount);
            PlayerPrefs.Save();
            OnInventoryChanged?.Invoke();
            return true;
        }
        return false;
    }

    public int GetCropCount(string cropId)
    {
        return PlayerPrefs.GetInt($"Inventory_Crop_{cropId}", 0);
    }

    public int GetSeedCount(string cropId)
    {
        return PlayerPrefs.GetInt($"Inventory_Seed_{cropId}", 0);
    }

    public int GetBiofuelCount()
    {
        return PlayerPrefs.GetInt("Inventory_Biofuel", 0);
    }

    public void AddCrops(string cropId, int amount)
    {
        if (amount <= 0) return;
        int current = GetCropCount(cropId);
        PlayerPrefs.SetInt($"Inventory_Crop_{cropId}", current + amount);
        PlayerPrefs.Save();
        OnInventoryChanged?.Invoke();
    }

    public bool RemoveCrops(string cropId, int amount)
    {
        int current = GetCropCount(cropId);
        if (current >= amount)
        {
            PlayerPrefs.SetInt($"Inventory_Crop_{cropId}", current - amount);
            PlayerPrefs.Save();
            OnInventoryChanged?.Invoke();
            return true;
        }
        return false;
    }

    public void AddSeeds(string cropId, int amount)
    {
        if (amount <= 0) return;
        int current = GetSeedCount(cropId);
        PlayerPrefs.SetInt($"Inventory_Seed_{cropId}", current + amount);
        PlayerPrefs.Save();
        OnInventoryChanged?.Invoke();
    }

    public bool RemoveSeeds(string cropId, int amount)
    {
        int current = GetSeedCount(cropId);
        if (current >= amount)
        {
            PlayerPrefs.SetInt($"Inventory_Seed_{cropId}", current - amount);
            PlayerPrefs.Save();
            OnInventoryChanged?.Invoke();
            return true;
        }
        return false;
    }

    public void AddBiofuel(int amount)
    {
        if (amount <= 0) return;
        PlayerPrefs.SetInt("Inventory_Biofuel", GetBiofuelCount() + amount);
        PlayerPrefs.Save();
        OnInventoryChanged?.Invoke();
    }

    public bool RemoveBiofuel(int amount)
    {
        int current = GetBiofuelCount();
        if (amount <= 0 || current < amount) return false;

        PlayerPrefs.SetInt("Inventory_Biofuel", current - amount);
        PlayerPrefs.Save();
        OnInventoryChanged?.Invoke();
        return true;
    }

    private void InitializeInventoryIfNeeded()
    {
        if (!PlayerPrefs.HasKey("Inventory_Initialized"))
        {
            PlayerPrefs.SetInt("Inventory_Seed_redis", _defaultStartingSeeds);
            PlayerPrefs.SetInt("Inventory_Money", _defaultStartingMoney);
            PlayerPrefs.SetInt("Inventory_Initialized", 1);
            PlayerPrefs.Save();
        }
        else if (!PlayerPrefs.HasKey("Inventory_Initialized_Money"))
        {
            PlayerPrefs.SetInt("Inventory_Money", _defaultStartingMoney);
            PlayerPrefs.SetInt("Inventory_Initialized_Money", 1);
            PlayerPrefs.Save();
        }
    }
}
