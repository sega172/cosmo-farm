using System;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public event Action OnInventoryChanged;

    public static InventoryManager Instance { get; private set; }

    [SerializeField] private int _defaultStartingSeeds = 5;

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

    public int GetCropCount(string cropId)
    {
        return PlayerPrefs.GetInt($"Inventory_Crop_{cropId}", 0);
    }

    public int GetSeedCount(string cropId)
    {
        return PlayerPrefs.GetInt($"Inventory_Seed_{cropId}", 0);
    }

    public void AddCrops(string cropId, int amount)
    {
        if (amount <= 0) return;
        int current = GetCropCount(cropId);
        PlayerPrefs.SetInt($"Inventory_Crop_{cropId}", current + amount);
        PlayerPrefs.Save();
        OnInventoryChanged?.Invoke();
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

    private void InitializeInventoryIfNeeded()
    {
        if (!PlayerPrefs.HasKey("Inventory_Initialized"))
        {
            PlayerPrefs.SetInt("Inventory_Seed_redis", _defaultStartingSeeds);
            PlayerPrefs.SetInt("Inventory_Initialized", 1);
            PlayerPrefs.Save();
        }
    }
}
