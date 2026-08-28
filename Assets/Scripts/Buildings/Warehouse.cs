using System;
using System.Collections.Generic;
using UnityEngine;

public class Warehouse : MonoBehaviour, IBuildingContextActionProvider, IBuildingStatePersistence,
    IBuildingLogisticsEndpoint
{
    public static event Action StorageChanged;

    [SerializeField] private int _capacity = 100;
    [SerializeField] private Transform _logisticsPoint;
    [SerializeField] private float _pileSpacing = 1.25f;
    [SerializeField] private float _itemSpacing = 0.38f;

    private readonly Dictionary<string, int> _storage = new Dictionary<string, int>();

    public int Capacity => Mathf.Max(1, _capacity);
    public int StoredAmount
    {
        get
        {
            int total = 0;
            foreach (KeyValuePair<string, int> pair in _storage) total += Mathf.Max(0, pair.Value);
            return total;
        }
    }
    public int FreeCapacity => Mathf.Max(0, Capacity - StoredAmount);
    public int AvailableReceivingCapacity => Mathf.Max(0, FreeCapacity - GetIncomingAmount());
    public string PersistenceKey => "warehouse";
    public Vector3 LogisticsPosition => _logisticsPoint != null ? _logisticsPoint.position : transform.position;

    private void OnEnable()
    {
        StorageChanged?.Invoke();
    }

    private void Start()
    {
        EnsurePhysicalStorage();
    }

    private void OnDisable()
    {
        StorageChanged?.Invoke();
    }

    public bool CanAcceptResource(LogisticsResourceType resourceType, string resourceId)
    {
        return isActiveAndEnabled && AvailableReceivingCapacity > 0;
    }

    public bool CanProvideResource(LogisticsResourceType resourceType, string resourceId)
    {
        return GetAmount(resourceType, resourceId) > 0;
    }

    public int GetAmount(LogisticsResourceType resourceType, string resourceId)
    {
        _storage.TryGetValue(GetKey(resourceType, resourceId), out int amount);
        return Mathf.Max(0, amount);
    }

    public bool TryStore(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (amount <= 0 || FreeCapacity < amount) return false;
        string key = GetKey(resourceType, resourceId);
        _storage.TryGetValue(key, out int current);
        _storage[key] = current + amount;
        for (int i = 0; i < amount; i++)
        {
            LogisticsResourceItem item = LogisticsResourceItem.Spawn(resourceType, resourceId, 1,
                LogisticsPosition, null, false);
            PlaceStoredItem(item);
        }
        RefreshPileLayout();
        NotifyStorageChanged();
        return true;
    }

    public bool TryStoreItem(LogisticsResourceItem item)
    {
        if (item == null || item.Amount <= 0 || FreeCapacity < item.Amount) return false;
        string key = GetKey(item.ResourceType, item.ResourceId);
        _storage.TryGetValue(key, out int current);
        _storage[key] = current + item.Amount;
        item.SetDestination(null);
        PlaceStoredItem(item);
        RefreshPileLayout();
        NotifyStorageChanged();
        return true;
    }

    public bool TryTakeStoredItem(LogisticsResourceItem item)
    {
        if (item == null || item.StorageOwner != this
            || !TryExtractWithoutNotification(item.ResourceType, item.ResourceId, item.Amount)) return false;
        item.ClearStorageOwner();
        item.transform.SetParent(null, true);
        RefreshPileLayout();
        NotifyStorageChanged();
        return true;
    }

    public bool TryConsumeStoredItem(LogisticsResourceItem item)
    {
        if (item == null || item.StorageOwner != this
            || !TryExtractWithoutNotification(item.ResourceType, item.ResourceId, item.Amount)) return false;
        item.ClearStorageOwner();
        item.Consume();
        RefreshPileLayout();
        NotifyStorageChanged();
        return true;
    }

    public bool TryExtract(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (!TryExtractWithoutNotification(resourceType, resourceId, amount)) return false;
        NotifyStorageChanged();
        return true;
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;
        actions.Add(new BuildingContextAction($"ХРАНИЛИЩЕ: {StoredAmount}/{Capacity}", null, false));
        foreach (KeyValuePair<string, int> pair in _storage)
        {
            if (pair.Value <= 0) continue;
            actions.Add(new BuildingContextAction($"{GetReadableKey(pair.Key)}: {pair.Value}", null, false));
        }
    }

    public string CaptureBuildingState()
    {
        WarehouseSaveData data = new WarehouseSaveData();
        foreach (KeyValuePair<string, int> pair in _storage)
        {
            if (pair.Value > 0) data.entries.Add(new WarehouseEntry { key = pair.Key, amount = pair.Value });
        }
        return JsonUtility.ToJson(data);
    }

    public void RestoreBuildingState(string json)
    {
        _storage.Clear();
        if (string.IsNullOrEmpty(json))
        {
            EnsurePhysicalStorage();
            StorageChanged?.Invoke();
            return;
        }
        WarehouseSaveData data = JsonUtility.FromJson<WarehouseSaveData>(json);
        if (data?.entries != null)
        {
            for (int i = 0; i < data.entries.Count; i++)
            {
                WarehouseEntry entry = data.entries[i];
                if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.amount > 0)
                {
                    _storage[entry.key] = entry.amount;
                }
            }
        }
        EnsurePhysicalStorage();
        StorageChanged?.Invoke();
    }

    public static void EnsureAllPhysicalStorage()
    {
        Warehouse[] warehouses = FindObjectsByType<Warehouse>(FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        for (int i = 0; i < warehouses.Length; i++) warehouses[i]?.EnsurePhysicalStorage();
    }

    public static int GetTotalAmount(LogisticsResourceType resourceType, string resourceId)
    {
        int total = 0;
        Warehouse[] warehouses = FindObjectsByType<Warehouse>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < warehouses.Length; i++)
        {
            if (warehouses[i] != null && warehouses[i].isActiveAndEnabled)
            {
                total += warehouses[i].GetAmount(resourceType, resourceId);
            }
        }
        return total;
    }

    public static Warehouse FindClosestWithSpace(Vector3 position, int amount = 1)
    {
        Warehouse[] warehouses = FindObjectsByType<Warehouse>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Warehouse best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < warehouses.Length; i++)
        {
            Warehouse warehouse = warehouses[i];
            if (warehouse == null || !warehouse.isActiveAndEnabled
                || warehouse.AvailableReceivingCapacity < amount) continue;
            float distance = Vector3.SqrMagnitude(warehouse.LogisticsPosition - position);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = warehouse;
        }
        return best;
    }

    public static bool TryRemoveAmount(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        return LogisticsNetwork.TryConsumeAvailable(resourceType, resourceId, amount);
    }

    public static int TryStoreAcrossWarehouses(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (amount <= 0) return 0;
        Warehouse[] warehouses = FindObjectsByType<Warehouse>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int remaining = amount;
        for (int i = 0; i < warehouses.Length && remaining > 0; i++)
        {
            Warehouse warehouse = warehouses[i];
            if (warehouse == null || !warehouse.isActiveAndEnabled) continue;
            int stored = Mathf.Min(remaining, warehouse.FreeCapacity);
            if (stored <= 0 || !warehouse.TryStore(resourceType, resourceId, stored)) continue;
            remaining -= stored;
        }
        return amount - remaining;
    }

    private void NotifyStorageChanged()
    {
        BuildingSystem.Instance?.SaveBuildings();
        StorageChanged?.Invoke();
        TradeManager.Instance?.NotifyStorageChanged();
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    private bool TryExtractWithoutNotification(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (amount <= 0) return false;
        string key = GetKey(resourceType, resourceId);
        _storage.TryGetValue(key, out int current);
        if (current < amount) return false;
        int remainder = current - amount;
        if (remainder > 0) _storage[key] = remainder;
        else _storage.Remove(key);
        return true;
    }

    private void EnsurePhysicalStorage()
    {
        Dictionary<string, List<LogisticsResourceItem>> physicalItems =
            new Dictionary<string, List<LogisticsResourceItem>>();
        LogisticsResourceItem[] items = GetComponentsInChildren<LogisticsResourceItem>(true);
        for (int i = 0; i < items.Length; i++)
        {
            LogisticsResourceItem item = items[i];
            if (item == null || item.StorageOwner != this) continue;
            string key = GetKey(item.ResourceType, item.ResourceId);
            if (!physicalItems.TryGetValue(key, out List<LogisticsResourceItem> list))
            {
                list = new List<LogisticsResourceItem>();
                physicalItems[key] = list;
            }
            list.Add(item);
        }

        foreach (KeyValuePair<string, List<LogisticsResourceItem>> pair in physicalItems)
        {
            _storage.TryGetValue(pair.Key, out int targetAmount);
            int currentAmount = 0;
            for (int i = 0; i < pair.Value.Count; i++) currentAmount += pair.Value[i].Amount;
            for (int i = pair.Value.Count - 1; i >= 0 && currentAmount > targetAmount; i--)
            {
                LogisticsResourceItem item = pair.Value[i];
                currentAmount -= item.Amount;
                item.ClearStorageOwner();
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
                pair.Value.RemoveAt(i);
            }
        }
        foreach (KeyValuePair<string, int> pair in _storage)
        {
            int physicalAmount = 0;
            if (physicalItems.TryGetValue(pair.Key, out List<LogisticsResourceItem> list))
            {
                for (int i = 0; i < list.Count; i++) physicalAmount += list[i].Amount;
            }
            int missing = Mathf.Max(0, pair.Value - physicalAmount);
            ParseKey(pair.Key, out LogisticsResourceType resourceType, out string resourceId);
            for (int i = 0; i < missing; i++)
            {
                LogisticsResourceItem item = LogisticsResourceItem.Spawn(resourceType, resourceId, 1,
                    LogisticsPosition, null, false);
                PlaceStoredItem(item);
            }
        }
        RefreshPileLayout();
    }

    private void PlaceStoredItem(LogisticsResourceItem item)
    {
        if (item == null) return;
        item.StoreAt(this, LogisticsPosition);
    }

    private void RefreshPileLayout()
    {
        LogisticsResourceItem[] items = GetComponentsInChildren<LogisticsResourceItem>(true);
        List<string> keys = new List<string>(_storage.Keys);
        keys.Sort(StringComparer.Ordinal);
        Dictionary<string, int> indexes = new Dictionary<string, int>();
        for (int i = 0; i < items.Length; i++)
        {
            LogisticsResourceItem item = items[i];
            if (item == null || item.StorageOwner != this) continue;
            string key = GetKey(item.ResourceType, item.ResourceId);
            int pileIndex = Mathf.Max(0, keys.IndexOf(key));
            indexes.TryGetValue(key, out int itemIndex);
            indexes[key] = itemIndex + 1;

            int pileColumn = pileIndex % 3;
            int pileRow = pileIndex / 3;
            int itemColumn = itemIndex % 3;
            int itemRow = itemIndex / 3 % 3;
            int itemLayer = itemIndex / 9;
            Vector3 pileOffset = new Vector3((pileColumn - 1) * _pileSpacing, 0f, pileRow * _pileSpacing);
            Vector3 itemOffset = new Vector3((itemColumn - 1) * _itemSpacing,
                0.28f + itemLayer * _itemSpacing, (itemRow - 1) * _itemSpacing);
            item.transform.position = LogisticsPosition + transform.TransformDirection(pileOffset + itemOffset);
            item.transform.rotation = Quaternion.identity;
        }
    }

    private void ParseKey(string key, out LogisticsResourceType resourceType, out string resourceId)
    {
        string[] parts = key.Split(':');
        resourceType = parts.Length > 0 && int.TryParse(parts[0], out int typeValue)
            ? (LogisticsResourceType)typeValue
            : LogisticsResourceType.Crop;
        resourceId = parts.Length > 1 ? parts[1] : string.Empty;
    }

    private int GetIncomingAmount()
    {
        int incoming = 0;
        LogisticsResourceItem[] items = FindObjectsByType<LogisticsResourceItem>(FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null && items[i].Destination == this) incoming += items[i].Amount;
        }
        return incoming;
    }

    private string GetKey(LogisticsResourceType resourceType, string resourceId)
    {
        return $"{(int)resourceType}:{resourceId}";
    }

    private string GetReadableKey(string key)
    {
        string[] parts = key.Split(':');
        string resourceId = parts.Length > 1 ? parts[1] : key;
        TradeProductConfig config = TradeManager.Instance?.GetConfig(resourceId);
        return config != null ? config.DisplayName : resourceId;
    }

    [Serializable]
    private class WarehouseEntry
    {
        public string key;
        public int amount;
    }

    [Serializable]
    private class WarehouseSaveData
    {
        public List<WarehouseEntry> entries = new List<WarehouseEntry>();
    }
}
