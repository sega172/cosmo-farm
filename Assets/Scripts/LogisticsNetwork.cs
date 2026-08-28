using System.Collections.Generic;
using UnityEngine;

public static class LogisticsNetwork
{
    public static int GetTotalAmount(LogisticsResourceType resourceType, string resourceId)
    {
        Warehouse.EnsureAllPhysicalStorage();
        int total = Warehouse.GetTotalAmount(resourceType, resourceId);
        LogisticsResourceItem[] items = FindItems();
        for (int i = 0; i < items.Length; i++)
        {
            LogisticsResourceItem item = items[i];
            if (item == null || item.StorageOwner != null || item.ResourceType != resourceType
                || item.ResourceId != resourceId) continue;
            total += item.Amount;
        }
        return total;
    }

    public static bool TryAssignShipment(LogisticsResourceType resourceType, string resourceId, int amount,
        Component destination)
    {
        if (amount <= 0 || destination == null || GetTotalAmount(resourceType, resourceId) < amount) return false;

        LogisticsResourceItem[] items = FindItems();
        int remaining = AssignMatching(items, resourceType, resourceId, amount, destination, true, false);
        remaining = AssignMatching(items, resourceType, resourceId, remaining, destination, false, false);
        remaining = AssignMatching(items, resourceType, resourceId, remaining, destination, false, true);
        if (remaining > 0) return false;

        TradeManager.Instance?.NotifyStorageChanged();
        RobotManager.Instance?.NotifyTaskTargetsChanged();
        return true;
    }

    public static bool TryConsumeAvailable(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (amount <= 0) return false;
        Warehouse.EnsureAllPhysicalStorage();
        LogisticsResourceItem[] items = FindItems();
        int available = GetConsumableAmount(items, resourceType, resourceId);
        if (available < amount) return false;

        int remaining = amount;
        for (int i = 0; i < items.Length && remaining > 0; i++)
        {
            LogisticsResourceItem item = items[i];
            if (!CanConsume(item, resourceType, resourceId) || item.Amount > remaining) continue;
            if (item.StorageOwner != null) item.StorageOwner.TryConsumeStoredItem(item);
            else item.Consume();
            remaining -= item.Amount;
        }
        return remaining == 0;
    }

    public static int GetConsumableAmount(LogisticsResourceType resourceType, string resourceId)
    {
        Warehouse.EnsureAllPhysicalStorage();
        return GetConsumableAmount(FindItems(), resourceType, resourceId);
    }

    private static LogisticsResourceItem[] FindItems()
    {
        return Object.FindObjectsByType<LogisticsResourceItem>(FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
    }

    private static int AssignMatching(LogisticsResourceItem[] items, LogisticsResourceType resourceType,
        string resourceId, int amount, Component destination, bool carriedOnly, bool storedOnly)
    {
        int remaining = amount;
        for (int i = 0; i < items.Length && remaining > 0; i++)
        {
            LogisticsResourceItem item = items[i];
            if (item == null || item.ResourceType != resourceType || item.ResourceId != resourceId
                || item.Amount > remaining) continue;
            if (carriedOnly != item.IsCarried) continue;
            if (!carriedOnly && storedOnly != (item.StorageOwner != null)) continue;
            item.SetDestination(destination);
            remaining -= item.Amount;
        }
        return remaining;
    }

    private static bool CanConsume(LogisticsResourceItem item, LogisticsResourceType resourceType,
        string resourceId)
    {
        return item != null && !item.IsCarried && item.Destination is not Shuttle
            && item.ResourceType == resourceType && item.ResourceId == resourceId;
    }

    private static int GetConsumableAmount(LogisticsResourceItem[] items, LogisticsResourceType resourceType,
        string resourceId)
    {
        int available = 0;
        for (int i = 0; i < items.Length; i++)
        {
            LogisticsResourceItem item = items[i];
            if (CanConsume(item, resourceType, resourceId)) available += item.Amount;
        }
        return available;
    }
}
