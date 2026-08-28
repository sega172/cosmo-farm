using UnityEngine;

public class LogisticsResourceItem : MonoBehaviour
{
    [SerializeField] private LogisticsResourceType _resourceType = LogisticsResourceType.Crop;
    [SerializeField] private string _resourceId = string.Empty;
    [SerializeField] private int _amount = 1;

    private Component _destination;
    private Warehouse _storageOwner;
    private Robot _reservedBy;
    private Robot _carriedBy;

    public LogisticsResourceType ResourceType => _resourceType;
    public string ResourceId => _resourceId;
    public int Amount => _amount;
    public Component Destination => _destination;
    public Warehouse StorageOwner => _storageOwner;
    public bool IsCarried => _carriedBy != null;
    public bool IsReserved => _reservedBy != null;
    public bool IsAvailable => _amount > 0 && _carriedBy == null && gameObject.activeInHierarchy;

    private void OnDestroy()
    {
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    public void Initialize(LogisticsResourceType resourceType, string resourceId, int amount, Component destination)
    {
        _resourceType = resourceType;
        _resourceId = resourceId ?? string.Empty;
        _amount = Mathf.Max(1, amount);
        _destination = destination;
        ApplyAppearance();
    }

    public void SetDestination(Component destination)
    {
        _destination = destination;
    }

    public bool TryReserve(Robot robot)
    {
        if (robot == null || !IsAvailable || (_reservedBy != null && _reservedBy != robot)) return false;
        _reservedBy = robot;
        return true;
    }

    public void ReleaseReservation(Robot robot)
    {
        if (_reservedBy == robot) _reservedBy = null;
    }

    public bool IsReservedBy(Robot robot)
    {
        return _reservedBy == robot;
    }

    public bool TryAttachTo(Robot robot, int slotIndex)
    {
        if (robot == null || !IsAvailable || _reservedBy != robot) return false;
        if (_storageOwner != null && !_storageOwner.TryTakeStoredItem(this)) return false;

        _carriedBy = robot;
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
        transform.SetParent(robot.transform, true);
        int column = slotIndex % 3;
        int row = slotIndex / 3;
        transform.localPosition = new Vector3((column - 1) * 0.48f, 1.45f + row * 0.42f, 0.55f);
        transform.localRotation = Quaternion.identity;
        return true;
    }

    public void Detach(Vector3 worldPosition)
    {
        transform.SetParent(null, true);
        transform.position = worldPosition;
        _carriedBy = null;
        _reservedBy = null;
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = true;
    }

    public void StoreAt(Warehouse warehouse, Vector3 worldPosition)
    {
        Detach(worldPosition);
        _storageOwner = warehouse;
        if (warehouse != null) transform.SetParent(warehouse.transform, true);
    }

    public void ClearStorageOwner()
    {
        _storageOwner = null;
    }

    public void Consume()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
        TradeManager.Instance?.NotifyStorageChanged();
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    public static LogisticsResourceItem Spawn(LogisticsResourceType resourceType, string resourceId, int amount,
        Vector3 position, Component destination = null, bool notifyTaskTargets = true)
    {
        GameObject prefab = Resources.Load<GameObject>("LogisticsResourceItem");
        GameObject itemObject;
        if (prefab != null)
        {
            itemObject = Instantiate(prefab, position, Quaternion.identity);
        }
        else
        {
            itemObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            itemObject.transform.position = position;
            itemObject.transform.localScale = Vector3.one * 0.65f;
        }

        itemObject.name = $"Груз {resourceType} {resourceId}";
        LogisticsResourceItem item = itemObject.GetComponent<LogisticsResourceItem>();
        if (item == null) item = itemObject.AddComponent<LogisticsResourceItem>();
        item.Initialize(resourceType, resourceId, amount, destination);
        if (notifyTaskTargets) RobotManager.Instance?.NotifyTaskTargetsChanged();
        return item;
    }

    private void ApplyAppearance()
    {
        Color color = _resourceType switch
        {
            LogisticsResourceType.Seed => new Color(0.92f, 0.72f, 0.25f),
            LogisticsResourceType.Biofuel => new Color(0.25f, 0.85f, 0.45f),
            _ => GetCropColor(_resourceId)
        };

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        for (int i = 0; i < renderers.Length; i++) renderers[i].SetPropertyBlock(block);
    }

    private Color GetCropColor(string cropId)
    {
        return cropId switch
        {
            "redis" => new Color(0.92f, 0.18f, 0.28f),
            "tomato" => new Color(0.95f, 0.25f, 0.12f),
            "potato" => new Color(0.58f, 0.38f, 0.18f),
            "wheat" => new Color(0.92f, 0.72f, 0.24f),
            "soy" => new Color(0.55f, 0.78f, 0.30f),
            _ => new Color(0.35f, 0.75f, 0.35f)
        };
    }
}
