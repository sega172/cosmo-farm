using System;
using System.Collections.Generic;
using UnityEngine;

public enum RobotState
{
    Idle,
    MovingToTask,
    Working,
    Charging,
    Discharged
}

public class Robot : MonoBehaviour
{
    public event Action<Robot> OnRoleChanged;
    public event Action<Robot> OnTaskCompleted;

    [SerializeField] private RobotRole _currentRole = RobotRole.Universal;
    [SerializeField] private float _moveSpeed = 4f;
    [SerializeField] private ProgressBar _progressBar;
    [SerializeField] private string _robotName = string.Empty;
    [SerializeField] private float _lineHeightOffset = 1.35f;
    [SerializeField] private float _maxBattery = 100f;
    [SerializeField] private float _currentBattery = 100f;
    [SerializeField] private float _moveBatteryDrainPerSec = 1.5f;
    [SerializeField] private float _workBatteryDrainPerSec = 2.5f;
    [SerializeField] private float _lowBatteryThresholdPercent = 0.30f;
    [SerializeField] private float _dischargedMoveSpeedMultiplier = 0.25f;
    [SerializeField] private int _baseCargoCapacity = 5;
    [SerializeField] private Material _universalMaterial;
    [SerializeField] private Material _engineerMaterial;
    [SerializeField] private Material _farmerMaterial;
    [SerializeField] private Material _cleanerMaterial;
    [SerializeField] private Material _carrierMaterial;
    [SerializeField] private Renderer _headRenderer;
    [SerializeField] private Renderer _bodyRenderer;

    private RobotState _state = RobotState.Idle;
    private RobotTask _currentTask;
    private float _workTimer;
    private LineRenderer _lineRenderer;
    private readonly List<LogisticsResourceItem> _carriedResources = new List<LogisticsResourceItem>();

    public RobotRole CurrentRole => _currentRole;
    public RobotState State => _state;
    public RobotTask CurrentTask => _currentTask;
    public float MaxBattery => _maxBattery;
    public float CurrentBattery => _currentBattery;
    public float MoveSpeed => Mathf.Max(0.01f, _moveSpeed * (IsDischarged ? _dischargedMoveSpeedMultiplier : 1f));
    public float BatteryPercent => _maxBattery > 0f ? Mathf.Clamp01(_currentBattery / _maxBattery) : 0f;
    public bool IsLowBattery => BatteryPercent < _lowBatteryThresholdPercent;
    public bool IsDischarged => _currentBattery <= 0f;
    public int CargoCapacity
    {
        get
        {
            float multiplier = TechnologyManager.Instance != null
                ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.RobotCargoCapacity)
                : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(_baseCargoCapacity * multiplier));
        }
    }
    public int CargoAmount
    {
        get
        {
            int amount = 0;
            for (int i = _carriedResources.Count - 1; i >= 0; i--)
            {
                if (_carriedResources[i] == null)
                {
                    _carriedResources.RemoveAt(i);
                    continue;
                }
                amount += _carriedResources[i].Amount;
            }
            return amount;
        }
    }
    public bool HasCargo => CargoAmount > 0;
    public bool HasFreeCargoSpace => CargoAmount < CargoCapacity;
    public IReadOnlyList<LogisticsResourceItem> CarriedResources => _carriedResources;

    public string RobotName
    {
        get
        {
            if (string.IsNullOrEmpty(_robotName))
            {
                if (RobotManager.Instance != null)
                {
                    _robotName = RobotManager.Instance.GetRandomRobotName();
                    gameObject.name = _robotName;
                }
                else
                {
                    return "Робот";
                }
            }
            return _robotName;
        }
    }

    private void Start()
    {
        _lineRenderer = GetComponent<LineRenderer>();
        if (_lineRenderer == null)
        {
            _lineRenderer = gameObject.AddComponent<LineRenderer>();
        }

        _lineRenderer.startWidth = 0.08f;
        _lineRenderer.endWidth = 0.08f;
        _lineRenderer.positionCount = 2;
        _lineRenderer.useWorldSpace = true;
        _lineRenderer.enabled = false;

        _lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        _lineRenderer.startColor = new Color(0.35f, 0.78f, 0.98f, 0.8f);
        _lineRenderer.endColor = new Color(0.35f, 0.78f, 0.98f, 0.2f);

        if (_progressBar != null)
        {
            _progressBar.SetVisible(false);
        }

        ApplyRoleMaterial();
    }

    private void Update()
    {
        if (_state == RobotState.Discharged)
        {
            if (_lineRenderer != null && _lineRenderer.enabled) _lineRenderer.enabled = false;
            if (_progressBar != null) _progressBar.SetVisible(false);
            return;
        }

        if (_state == RobotState.Charging)
        {
            if (_lineRenderer != null && _lineRenderer.enabled) _lineRenderer.enabled = false;
            return;
        }

        if (_state == RobotState.MovingToTask || _state == RobotState.Working)
        {
            if (_currentTask == null || !_currentTask.IsTaskValid())
            {
                CancelTask();
                return;
            }
        }

        if (_state == RobotState.MovingToTask && _currentTask != null && _lineRenderer != null)
        {
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.enabled = true;

            Transform headTransform = transform.Find("Head");
            Vector3 startPos = headTransform != null ? headTransform.position : transform.position + Vector3.up * _lineHeightOffset;
            Vector3 endPos = _currentTask.TargetPosition + Vector3.up * _lineHeightOffset;

            _lineRenderer.SetPosition(0, startPos);
            _lineRenderer.SetPosition(1, endPos);
        }
        else if (_lineRenderer != null && _lineRenderer.enabled)
        {
            _lineRenderer.enabled = false;
        }

        switch (_state)
        {
            case RobotState.Idle:
                break;
            case RobotState.MovingToTask:
                MoveToTaskStep();
                break;
            case RobotState.Working:
                WorkStep();
                break;
        }
    }

    public void Initialize(RobotRole role, string name)
    {
        _currentRole = role;
        _robotName = name;
        gameObject.name = name;
        ApplyRoleMaterial();
    }

    public void SetRole(RobotRole newRole)
    {
        if (_currentRole == newRole) return;
        _currentRole = newRole;

        CancelTask();
        if (!CanTransportCargo(newRole)) DropAllCargo();
        ApplyRoleMaterial();
        OnRoleChanged?.Invoke(this);
    }

    public void AssignTask(RobotTask task)
    {
        if (task == null || (IsLowBattery && task.TaskType != RobotTaskType.ChargeBattery)) return;

        _currentTask = task;
        _state = RobotState.MovingToTask;
        _workTimer = 0f;
    }

    public void CancelTask()
    {
        if (_currentTask != null)
        {
            if (_currentTask.TaskType == RobotTaskType.RepairEquipment && _currentTask.TargetComponent is BuildingCondition condition)
            {
                condition.CancelRepair();
            }
            else if (_currentTask.TaskType == RobotTaskType.ChargeBattery
                && _currentTask.TargetComponent is IRobotChargingPoint chargingPoint)
            {
                chargingPoint.ReleaseSlot(this);
            }
            else if (_currentTask.TaskType == RobotTaskType.PickupResource
                && _currentTask.TargetComponent is LogisticsResourceItem targetResource)
            {
                if (_currentTask.ResourceItems == null)
                {
                    targetResource.ReleaseReservation(this);
                }
                else
                {
                    for (int i = 0; i < _currentTask.ResourceItems.Count; i++)
                    {
                        _currentTask.ResourceItems[i]?.ReleaseReservation(this);
                    }
                }
            }
        }

        _currentTask = null;
        _state = IsDischarged ? RobotState.Discharged : RobotState.Idle;
        _workTimer = 0f;
        if (_progressBar != null)
        {
            _progressBar.SetVisible(false);
        }
        if (_lineRenderer != null)
        {
            _lineRenderer.enabled = false;
        }
    }

    public void AddBattery(float amount)
    {
        _currentBattery = Mathf.Clamp(_currentBattery + amount, 0f, _maxBattery);
    }

    public void SetBattery(float value)
    {
        _currentBattery = Mathf.Clamp(value, 0f, _maxBattery);
    }

    public void ReviveFromDischarge(float initialBattery)
    {
        _currentBattery = Mathf.Clamp(initialBattery, 1f, _maxBattery);
        _state = RobotState.Idle;
        _currentTask = null;
        _workTimer = 0f;
        if (_progressBar != null) _progressBar.SetVisible(false);
        if (_lineRenderer != null) _lineRenderer.enabled = false;
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    public void Discharge()
    {
        _currentBattery = 0f;
        if (_currentTask != null && _currentTask.TargetComponent is IRobotChargingPoint chargingPoint)
        {
            chargingPoint.ReleaseSlot(this);
        }
        CancelTask();
        _state = RobotState.Discharged;
        if (_lineRenderer != null) _lineRenderer.enabled = false;
        if (_progressBar != null) _progressBar.SetVisible(false);
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    public void CompleteCharging()
    {
        _currentBattery = _maxBattery;
        _state = RobotState.Idle;
        _currentTask = null;
        if (_lineRenderer != null) _lineRenderer.enabled = false;
        if (_progressBar != null) _progressBar.SetVisible(false);
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    public bool TryPickupResource(LogisticsResourceItem resourceItem)
    {
        if (resourceItem == null || CargoAmount + resourceItem.Amount > CargoCapacity
            || !resourceItem.TryAttachTo(this, _carriedResources.Count)) return false;
        _carriedResources.Add(resourceItem);
        return true;
    }

    public bool TryDeliverResource(Component destination)
    {
        if (!HasCargo || destination == null) return false;

        bool deliveredAny = false;
        for (int i = _carriedResources.Count - 1; i >= 0; i--)
        {
            LogisticsResourceItem resource = _carriedResources[i];
            if (resource == null)
            {
                _carriedResources.RemoveAt(i);
                continue;
            }

            bool delivered = false;
            bool keepPhysicalItem = false;
            if (destination is Shuttle shuttle && resource.Destination == shuttle)
            {
                delivered = shuttle.TryReceiveCargo(resource.ResourceType, resource.ResourceId, resource.Amount);
            }
            else if (destination is Warehouse warehouse && resource.Destination is not Shuttle
                && (resource.ResourceType != LogisticsResourceType.Seed || CanTransportCargo(_currentRole)))
            {
                delivered = warehouse.TryStoreItem(resource);
                keepPhysicalItem = delivered;
            }
            else if (destination is Plot plot && resource.Destination == plot)
            {
                delivered = plot.TryStoreSeed(resource.ResourceType, resource.ResourceId, resource.Amount);
            }
            if (!delivered) continue;

            _carriedResources.RemoveAt(i);
            if (!keepPhysicalItem) Destroy(resource.gameObject);
            deliveredAny = true;
        }
        RepositionCargo();
        return deliveredAny;
    }

    public int DropAllCargo()
    {
        int droppedAmount = 0;
        int cargoSlots = Mathf.Max(1, _carriedResources.Count);
        for (int i = _carriedResources.Count - 1; i >= 0; i--)
        {
            LogisticsResourceItem resource = _carriedResources[i];
            _carriedResources.RemoveAt(i);
            if (resource == null) continue;

            float angle = 360f * i / cargoSlots;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 1.1f;
            resource.Detach(transform.position + offset + Vector3.up * 0.2f);
            droppedAmount += resource.Amount;
        }

        if (droppedAmount <= 0) return 0;
        TradeManager.Instance?.NotifyStorageChanged();
        RobotManager.Instance?.NotifyTaskTargetsChanged();
        return droppedAmount;
    }

    public bool HasCargoFor(Component destination)
    {
        if (destination == null) return false;
        for (int i = 0; i < _carriedResources.Count; i++)
        {
            if (_carriedResources[i] != null && _carriedResources[i].Destination == destination) return true;
        }
        return false;
    }

    public Component GetPreferredCargoDestination()
    {
        for (int i = 0; i < _carriedResources.Count; i++)
        {
            LogisticsResourceItem item = _carriedResources[i];
            if (item != null && item.Destination != null) return item.Destination;
        }
        return null;
    }

    public void ApplyRoleMaterial()
    {
        if (_headRenderer == null)
        {
            Transform head = transform.Find("Head");
            if (head != null) _headRenderer = head.GetComponent<Renderer>();
        }

        if (_bodyRenderer == null)
        {
            Transform body = transform.Find("Body");
            if (body != null) _bodyRenderer = body.GetComponent<Renderer>();
            if (_bodyRenderer == null) _bodyRenderer = GetComponent<Renderer>();
        }

        Material targetMat = _currentRole switch
        {
            RobotRole.Universal => _universalMaterial,
            RobotRole.Engineer => _engineerMaterial,
            RobotRole.Farmer => _farmerMaterial,
            RobotRole.Cleaner => _cleanerMaterial,
            RobotRole.Carrier => _carrierMaterial != null ? _carrierMaterial : _universalMaterial,
            _ => _universalMaterial
        };

        if (targetMat != null)
        {
            if (_headRenderer != null) _headRenderer.sharedMaterial = targetMat;
            if (_bodyRenderer != null) _bodyRenderer.sharedMaterial = targetMat;
        }
    }

    private void MoveToTaskStep()
    {
        if (_currentTask == null || _currentTask.TargetComponent == null)
        {
            CancelTask();
            return;
        }

        bool isMovingToCharge = _currentTask.TaskType == RobotTaskType.ChargeBattery;
        if (!IsDischarged)
        {
            _currentBattery = Mathf.Max(0f, _currentBattery - _moveBatteryDrainPerSec * Time.deltaTime);
        }

        if (IsDischarged && !isMovingToCharge)
        {
            Discharge();
            return;
        }

        if (IsLowBattery && _currentTask.TaskType != RobotTaskType.ChargeBattery)
        {
            CancelTask();
            RobotManager.Instance?.NotifyTaskTargetsChanged();
            return;
        }

        Vector3 targetPos = _currentTask.TargetPosition;
        float arrivalDistance = _currentTask.TargetComponent is Plot plot
            ? plot.RobotInteractionRadius
            : _currentTask.TaskType == RobotTaskType.RescueRobot ? 0.8f : 0.3f;
        if (Vector3.Distance(transform.position, targetPos) <= arrivalDistance)
        {
            BeginCurrentTask();
            return;
        }

        transform.position = Vector3.MoveTowards(transform.position, targetPos, MoveSpeed * Time.deltaTime);

        Vector3 direction = (targetPos - transform.position);
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 10f);
        }

        if (Vector3.Distance(transform.position, targetPos) <= arrivalDistance)
        {
            BeginCurrentTask();
        }
    }

    private void BeginCurrentTask()
    {
        if (_currentTask == null) return;
        if (_currentTask.TaskType == RobotTaskType.ChargeBattery)
        {
            _state = RobotState.Charging;
            if (_lineRenderer != null) _lineRenderer.enabled = false;
            return;
        }

        _state = RobotState.Working;
        _workTimer = 0f;
        if (_progressBar != null)
        {
            _progressBar.SetProgress(0f);
            _progressBar.SetVisible(true);
        }
    }

    private void WorkStep()
    {
        if (_currentTask == null || _currentTask.TargetComponent == null)
        {
            CancelTask();
            return;
        }

        _currentBattery -= _workBatteryDrainPerSec * Time.deltaTime;
        if (_currentBattery <= 0f)
        {
            Discharge();
            return;
        }

        if (IsLowBattery && _currentTask.TaskType != RobotTaskType.ChargeBattery)
        {
            CancelTask();
            RobotManager.Instance?.NotifyTaskTargetsChanged();
            return;
        }

        _workTimer += Time.deltaTime;
        float duration = Mathf.Max(0.1f, _currentTask.WorkDuration);

        if (_progressBar != null)
        {
            _progressBar.SetProgress(_workTimer / duration);
        }

        if (_workTimer >= duration)
        {
            ExecuteTaskEffect(_currentTask);
            CancelTask();
            OnTaskCompleted?.Invoke(this);
        }
    }

    private void ExecuteTaskEffect(RobotTask task)
    {
        if (task == null || task.TargetComponent == null) return;

        switch (task.TaskType)
        {
            case RobotTaskType.CleanPanel:
                if (task.TargetComponent is SolarPanel panel)
                {
                    panel.Clean();
                }
                break;
            case RobotTaskType.PlantCrop:
                if (task.TargetComponent is Plot plot)
                {
                    plot.TryPlant();
                }
                break;
            case RobotTaskType.HarvestCrop:
                if (task.TargetComponent is Plot readyPlot)
                {
                    readyPlot.TryHarvest();
                }
                break;
            case RobotTaskType.ReconfigurePlot:
                if (task.TargetComponent is Plot reconfiguredPlot)
                {
                    reconfiguredPlot.CompleteReconfiguration();
                }
                break;
            case RobotTaskType.RepairEquipment:
                if (task.TargetComponent is BuildingCondition condition)
                {
                    condition.CompleteRepair();
                }
                break;
            case RobotTaskType.PickupResource:
                TryPickupResources(task.ResourceItems);
                break;
            case RobotTaskType.DeliverResource:
                TryDeliverResource(task.TargetComponent);
                break;
            case RobotTaskType.RescueRobot:
                if (task.TargetComponent is Robot targetRobot && targetRobot.State == RobotState.Discharged)
                {
                    float total = _currentBattery + targetRobot.CurrentBattery;
                    float half = total * 0.5f;
                    _currentBattery = half;
                    targetRobot.ReviveFromDischarge(half);
                }
                break;
        }
    }

    private void OnMouseEnter()
    {
        if (UIInputBlocker.IsPointerOverUI()) return;
        PlotTooltip.Instance?.Show(GetStatusText());
    }

    private void OnMouseOver()
    {
        if (UIInputBlocker.IsPointerOverUI())
        {
            PlotTooltip.Instance?.Hide();
            return;
        }
        PlotTooltip.Instance?.Show(GetStatusText());
    }

    private void OnMouseExit()
    {
        PlotTooltip.Instance?.Hide();
    }

    private string GetRoleNameRu()
    {
        return _currentRole switch
        {
            RobotRole.Cleaner => "Очиститель",
            RobotRole.Farmer => "Фермер",
            RobotRole.Engineer => "Инженер",
            RobotRole.Carrier => "Носильщик",
            RobotRole.Universal => "Универсал",
            _ => "Робот"
        };
    }

    private string GetStatusText()
    {
        string roleName = GetRoleNameRu();
        string stateText = _state switch
        {
            RobotState.Idle => "<color=#8E8E93>Ожидание</color>",
            RobotState.MovingToTask when IsDischarged =>
                "<color=#FF9500>Разряжен — движется к зарядке (25% скорости)</color>",
            RobotState.MovingToTask => "<color=#5AC8FA>В пути к задаче</color>",
            RobotState.Working => "<color=#34C759>Выполняет задачу</color>",
            RobotState.Charging when _currentTask?.TargetComponent is SolarPanel =>
                "<color=#5AC8FA>Заряжается от солнечной панели</color>",
            RobotState.Charging => "<color=#5AC8FA>Заряжается на станции</color>",
            RobotState.Discharged => "<color=#FF3B30>РАЗРЯЖЕН — ИЩЕТ ЗАРЯДКУ</color>",
            _ => string.Empty
        };

        string battColor = BatteryPercent > 0.5f ? "#34C759" : BatteryPercent > 0.2f ? "#FFCC00" : "#FF3B30";
        string battText = $"Батарея: <color={battColor}>{Mathf.RoundToInt(_currentBattery)}/{Mathf.RoundToInt(_maxBattery)} ({Mathf.RoundToInt(BatteryPercent * 100)}%)</color>";

        string taskText = string.Empty;
        if (_currentTask != null)
        {
            string typeText = _currentTask.TaskType switch
            {
                RobotTaskType.CleanPanel => "Очистка солнечной панели",
                RobotTaskType.PlantCrop => "Посадка семян",
                RobotTaskType.HarvestCrop => "Сбор урожая",
                RobotTaskType.ReconfigurePlot => "Перестройка грядки",
                RobotTaskType.RepairEquipment => "Ремонт оборудования",
                RobotTaskType.PickupResource => "Подбор груза",
                RobotTaskType.DeliverResource => "Доставка груза",
                RobotTaskType.ChargeBattery => "Зарядка аккумулятора",
                RobotTaskType.RescueRobot => "Спасение разряженного робота",
                _ => "Работа"
            };
            taskText = $"\nЗадача: <color=#FFCC00>{typeText}</color>";
        }

        string cargoText = $"\nГруз: <color=#FF9F0A>{CargoAmount}/{CargoCapacity}</color>";
        return $"<b>{RobotName}</b>\nРоль: {roleName}\n{battText}{cargoText}\nСтатус: {stateText}{taskText}";
    }

    private void RepositionCargo()
    {
        for (int i = 0; i < _carriedResources.Count; i++)
        {
            LogisticsResourceItem resource = _carriedResources[i];
            if (resource == null) continue;
            int column = i % 3;
            int row = i / 3;
            resource.transform.localPosition = new Vector3((column - 1) * 0.48f, 1.45f + row * 0.42f, 0.55f);
        }
    }

    private void TryPickupResources(IReadOnlyList<LogisticsResourceItem> resourceItems)
    {
        if (resourceItems == null) return;
        for (int i = 0; i < resourceItems.Count && HasFreeCargoSpace; i++)
        {
            LogisticsResourceItem resourceItem = resourceItems[i];
            if (resourceItem == null) continue;
            if (!TryPickupResource(resourceItem)) resourceItem.ReleaseReservation(this);
        }
    }

    private bool CanTransportCargo(RobotRole role)
    {
        return role == RobotRole.Carrier || role == RobotRole.Universal;
    }
}
