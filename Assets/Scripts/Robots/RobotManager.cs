using System;
using System.Collections.Generic;
using UnityEngine;

public class RobotManager : MonoBehaviour
{
    public event Action OnRobotsUpdated;

    public static RobotManager Instance { get; private set; }

    [SerializeField] private GameObject _robotPrefab;
    [SerializeField] private Transform _spawnPoint;
    [SerializeField] private int _baseRobotCost = 100;
    [SerializeField] private float _taskScanInterval = 0.5f;
    [SerializeField] private float _panelCleaningThreshold = 0.25f;

    private List<Robot> _robots = new List<Robot>();
    private float _taskScanTimer;
    private bool _isLoadingSave;
    private List<string> _loadedNames = new List<string>();

    public IReadOnlyList<Robot> Robots => _robots;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        _isLoadingSave = true;
        Robot[] existingRobots = FindObjectsOfType<Robot>();
        for (int i = 0; i < existingRobots.Length; i++)
        {
            RegisterRobot(existingRobots[i]);
        }
        _isLoadingSave = false;

        LoadRobots();
    }

    private void Update()
    {
        _taskScanTimer -= Time.deltaTime;
        if (_taskScanTimer > 0f) return;

        _taskScanTimer = Mathf.Max(0.1f, _taskScanInterval);
        ScanAndAssignTasks();
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _robots.Count; i++)
        {
            UnsubscribeFromRobot(_robots[i]);
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public int GetNextRobotCost()
    {
        return _baseRobotCost + _robots.Count * 75;
    }

    public void NotifyTaskTargetsChanged()
    {
        for (int i = 0; i < _robots.Count; i++)
        {
            Robot robot = _robots[i];
            if (robot != null && robot.State != RobotState.Idle && robot.CurrentTask != null)
            {
                if (!robot.CurrentTask.IsTaskValid())
                {
                    robot.CancelTask();
                }
            }
        }
        ScanAndAssignTasks();
    }

    public string GetRandomRobotName()
    {
        if (_loadedNames.Count == 0)
        {
            TextAsset textAsset = Resources.Load<TextAsset>("robot_names");
            if (textAsset != null)
            {
                string[] lines = textAsset.text.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
                _loadedNames.AddRange(lines);
            }
        }

        if (_loadedNames.Count > 0)
        {
            int randIndex = UnityEngine.Random.Range(0, _loadedNames.Count);
            return _loadedNames[randIndex];
        }

        return "Робот";
    }

    public bool BuyNewRobot(RobotRole defaultRole = RobotRole.Universal)
    {
        if (_robotPrefab == null || !_robotPrefab.TryGetComponent<Robot>(out _)) return false;
        if (InventoryManager.Instance == null) return false;

        int cost = GetNextRobotCost();
        if (!InventoryManager.Instance.RemoveMoney(cost)) return false;

        Vector3 position = _spawnPoint != null ? _spawnPoint.position : transform.position;
        CreateRobot(defaultRole, position);
        SaveRobots();
        return true;
    }

    public void RegisterRobot(Robot robot)
    {
        if (robot != null && !_robots.Contains(robot))
        {
            int robotsLayer = LayerMask.NameToLayer("Robots");
            if (robotsLayer >= 0) robot.gameObject.layer = robotsLayer;
            _robots.Add(robot);
            robot.OnRoleChanged += HandleRobotChanged;
            robot.OnTaskCompleted += HandleRobotChanged;
            if (!_isLoadingSave) SaveRobots();
            OnRobotsUpdated?.Invoke();
        }
    }

    public void UnregisterRobot(Robot robot)
    {
        if (robot != null && _robots.Contains(robot))
        {
            UnsubscribeFromRobot(robot);
            _robots.Remove(robot);
            SaveRobots();
            OnRobotsUpdated?.Invoke();
        }
    }

    private void ScanAndAssignTasks()
    {
        for (int i = 0; i < _robots.Count; i++)
        {
            Robot robot = _robots[i];
            if (robot == null || robot.State != RobotState.Idle && robot.State != RobotState.Discharged) continue;

            RobotTask task = FindTaskForRobot(robot);
            if (task != null)
            {
                robot.AssignTask(task);
            }
        }
    }

    private RobotTask FindTaskForRobot(Robot robot)
    {
        if (robot == null) return null;
        RobotRole role = robot.CurrentRole;

        if (robot.IsDischarged)
        {
            Component chargingPoint = FindBestChargingPoint(robot, out int slotIndex, out Vector3 slotPos);
            return chargingPoint != null
                ? new RobotTask(RobotTaskType.ChargeBattery, chargingPoint, slotPos, 0f)
                : null;
        }

        if (robot.IsLowBattery)
        {
            Component chargingPoint = FindBestChargingPoint(robot, out int slotIndex, out Vector3 slotPos);
            if (chargingPoint != null)
            {
                return new RobotTask(RobotTaskType.ChargeBattery, chargingPoint, slotPos, 0f);
            }

            return null;
        }

        bool canPerformLogistics = role == RobotRole.Carrier || role == RobotRole.Universal;
        bool canSupplyPlots = canPerformLogistics || role == RobotRole.Farmer;
        Shuttle shuttle = Shuttle.Instance;
        if (canPerformLogistics && robot.HasFreeCargoSpace)
        {
            RobotTask shuttlePickupTask = FindPickupTask(robot, true);
            if (shuttlePickupTask != null) return shuttlePickupTask;
        }

        if (canPerformLogistics && shuttle != null && shuttle.State == Shuttle.ShuttleState.Loading
            && robot.HasCargoFor(shuttle))
        {
            RobotTask shuttleDeliveryTask = FindDeliveryTask(robot, shuttle);
            if (shuttleDeliveryTask != null) return shuttleDeliveryTask;
        }

        if (canPerformLogistics && shuttle != null && shuttle.State == Shuttle.ShuttleState.Loading
            && robot.HasCargo && !robot.HasFreeCargoSpace)
        {
            RobotTask capacityReleaseTask = FindDeliveryTask(robot, null);
            if (capacityReleaseTask != null) return capacityReleaseTask;
        }

        if (canSupplyPlots)
        {
            RobotTask seedPickupTask = robot.HasFreeCargoSpace ? FindPlotSeedPickupTask(robot) : null;
            if (seedPickupTask != null) return seedPickupTask;

            RobotTask seedDeliveryTask = FindPlotSeedDeliveryTask(robot);
            if (seedDeliveryTask != null) return seedDeliveryTask;
        }

        if (role == RobotRole.Engineer || role == RobotRole.Universal)
        {
            if (robot.CurrentBattery > 15f)
            {
                Robot dischargedRobot = FindDischargedRobot();
                if (dischargedRobot != null)
                {
                    return new RobotTask(RobotTaskType.RescueRobot, dischargedRobot, dischargedRobot.transform.position, 0.5f);
                }
            }
        }

        if (canPerformLogistics)
        {
            RobotTask pickupTask = robot.HasFreeCargoSpace ? FindPickupTask(robot, false) : null;
            if (pickupTask != null) return pickupTask;
            if (robot.HasCargo)
            {
                RobotTask deliveryTask = FindDeliveryTask(robot, null);
                if (deliveryTask != null) return deliveryTask;
            }
        }

        if (role == RobotRole.Engineer)
        {
            BuildingCondition[] conditions = FindObjectsOfType<BuildingCondition>();
            BuildingCondition repairTarget = FindBestRepairTarget(conditions);
            if (repairTarget != null && repairTarget.TryBeginRepair())
            {
                return new RobotTask(RobotTaskType.RepairEquipment, repairTarget, repairTarget.transform.position,
                    repairTarget.RepairDuration);
            }

            Plot[] plots = FindObjectsOfType<Plot>();
            for (int i = 0; i < plots.Length; i++)
            {
                Plot plot = plots[i];
                if (plot == null || !plot.HasPendingReconfiguration || IsComponentAlreadyTargeted(plot)) continue;
                return new RobotTask(RobotTaskType.ReconfigurePlot, plot, plot.transform.position, plot.ReconfigurationDuration);
            }
        }

        if (role == RobotRole.Cleaner || role == RobotRole.Universal)
        {
            SolarPanel[] panels = FindObjectsOfType<SolarPanel>();
            SolarPanel dirtyPanel = null;
            float maxDust = Mathf.Clamp01(_panelCleaningThreshold);

            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] != null && panels[i].DustLevel > maxDust && !IsComponentAlreadyTargeted(panels[i]))
                {
                    maxDust = panels[i].DustLevel;
                    dirtyPanel = panels[i];
                }
            }

            if (dirtyPanel != null)
            {
                return new RobotTask(RobotTaskType.CleanPanel, dirtyPanel, dirtyPanel.transform.position, 2.5f);
            }
        }

        if (role == RobotRole.Farmer || role == RobotRole.Universal)
        {
            Plot[] plots = FindObjectsOfType<Plot>();
            Plot readyPlot = FindBestReadyPlot(plots);
            if (readyPlot != null)
            {
                return new RobotTask(RobotTaskType.HarvestCrop, readyPlot, readyPlot.transform.position, 1.5f);
            }

            Plot plantablePlot = FindBestPlantablePlot(plots);
            if (plantablePlot != null)
            {
                return new RobotTask(RobotTaskType.PlantCrop, plantablePlot, plantablePlot.transform.position, 1.5f);
            }
        }

        return null;
    }

    private RobotTask FindDeliveryTask(Robot robot, Component preferredDestination)
    {
        if (robot == null || !robot.HasCargo) return null;
        Component destination = preferredDestination != null
            ? preferredDestination
            : robot.GetPreferredCargoDestination();
        if (destination == null) destination = Warehouse.FindClosestWithSpace(robot.transform.position, 1);

        Vector3 targetPosition = destination switch
        {
            Warehouse warehouse => warehouse.LogisticsPosition,
            Shuttle shuttle => shuttle.LogisticsPosition,
            Plot plot => plot.transform.position,
            _ => robot.transform.position
        };
        return destination != null
            ? new RobotTask(RobotTaskType.DeliverResource, destination, targetPosition, 0.35f,
                resourceAmount: robot.CargoAmount)
            : null;
    }

    private RobotTask FindPickupTask(Robot robot, bool shuttleOnly)
    {
        LogisticsResourceItem[] resources = FindObjectsByType<LogisticsResourceItem>(FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        LogisticsResourceItem best = null;
        Component bestDestination = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < resources.Length; i++)
        {
            LogisticsResourceItem resource = resources[i];
            if (resource == null || !resource.IsAvailable || resource.IsReserved) continue;

            Component destination = resource.Destination;
            if (shuttleOnly)
            {
                if (destination is not Shuttle shipmentShuttle || !shipmentShuttle.CanAcceptCargo(
                    resource.ResourceType, resource.ResourceId, resource.Amount)) continue;
            }
            else
            {
                if (destination is Shuttle) continue;
                if (destination is Plot assignedPlot && (resource.ResourceType != LogisticsResourceType.Seed
                    || resource.ResourceId != assignedPlot.CropId)) destination = null;
                if (destination == null && resource.StorageOwner != null
                    && resource.ResourceType == LogisticsResourceType.Seed)
                {
                    destination = FindSeedDestination(resource.ResourceId, resource.transform.position);
                }
                if (resource.StorageOwner != null && destination == null) continue;
                if (destination == null)
                {
                    destination = Warehouse.FindClosestWithSpace(resource.transform.position, resource.Amount);
                }
            }
            if (destination == null) continue;

            float distance = Vector3.SqrMagnitude(resource.transform.position - robot.transform.position);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = resource;
            bestDestination = destination;
        }

        if (best == null || !best.TryReserve(robot)) return null;
        best.SetDestination(bestDestination);
        List<LogisticsResourceItem> batch = new List<LogisticsResourceItem> { best };
        int reservedAmount = best.Amount;
        for (int i = 0; i < resources.Length && robot.CargoAmount + reservedAmount < robot.CargoCapacity; i++)
        {
            LogisticsResourceItem candidate = resources[i];
            if (candidate == null || candidate == best || !candidate.IsAvailable || candidate.IsReserved) continue;
            bool hadDestination = candidate.Destination != null;
            bool sharesDestination = candidate.Destination == bestDestination;
            if (!sharesDestination && candidate.Destination == null && bestDestination is Warehouse
                && candidate.StorageOwner == null) sharesDestination = true;
            if (!sharesDestination && candidate.Destination == null && bestDestination is Plot
                && candidate.StorageOwner == best.StorageOwner
                && candidate.ResourceType == best.ResourceType && candidate.ResourceId == best.ResourceId)
            {
                sharesDestination = true;
            }
            if (!sharesDestination || Vector3.SqrMagnitude(
                candidate.transform.position - best.transform.position) > 4f) continue;
            if (!hadDestination && bestDestination is Warehouse targetWarehouse
                && targetWarehouse.AvailableReceivingCapacity < candidate.Amount) continue;
            if (!hadDestination && bestDestination is Plot targetPlot && !targetPlot.CanAcceptResourceAmount(
                candidate.ResourceType, candidate.ResourceId, candidate.Amount)) continue;
            if (robot.CargoAmount + reservedAmount + candidate.Amount > robot.CargoCapacity) continue;
            if (!candidate.TryReserve(robot)) continue;
            candidate.SetDestination(bestDestination);
            batch.Add(candidate);
            reservedAmount += candidate.Amount;
        }
        return new RobotTask(RobotTaskType.PickupResource, best, best.transform.position, 0.3f,
            best.ResourceType, best.ResourceId, reservedAmount, bestDestination, batch);
    }

    private RobotTask FindPlotSeedDeliveryTask(Robot robot)
    {
        if (robot == null || !robot.HasCargo) return null;
        IReadOnlyList<LogisticsResourceItem> resources = robot.CarriedResources;
        for (int i = 0; i < resources.Count; i++)
        {
            LogisticsResourceItem resource = resources[i];
            if (resource == null || resource.ResourceType != LogisticsResourceType.Seed
                || resource.Destination is Shuttle) continue;

            Plot destination = ResolveSeedDestination(resource, robot.transform.position);
            resource.SetDestination(destination);
            if (destination != null) return FindDeliveryTask(robot, destination);
        }

        return null;
    }

    private RobotTask FindPlotSeedPickupTask(Robot robot)
    {
        LogisticsResourceItem[] resources = FindObjectsByType<LogisticsResourceItem>(FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        LogisticsResourceItem best = null;
        Plot bestDestination = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < resources.Length; i++)
        {
            LogisticsResourceItem resource = resources[i];
            if (resource == null || resource.ResourceType != LogisticsResourceType.Seed
                || !resource.IsAvailable || resource.IsReserved || resource.Destination is Shuttle) continue;

            Plot destination = ResolveSeedDestination(resource, resource.transform.position);
            if (destination == null) continue;
            float distance = Vector3.SqrMagnitude(resource.transform.position - robot.transform.position);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = resource;
            bestDestination = destination;
        }

        if (best == null || !best.TryReserve(robot)) return null;
        best.SetDestination(bestDestination);
        List<LogisticsResourceItem> batch = new List<LogisticsResourceItem> { best };
        int reservedAmount = best.Amount;

        for (int i = 0; i < resources.Length && robot.CargoAmount + reservedAmount < robot.CargoCapacity; i++)
        {
            LogisticsResourceItem candidate = resources[i];
            if (candidate == null || candidate == best || candidate.ResourceType != LogisticsResourceType.Seed
                || !candidate.IsAvailable || candidate.IsReserved || candidate.Destination is Shuttle) continue;
            if (Vector3.SqrMagnitude(candidate.transform.position - best.transform.position) > 4f) continue;
            if (robot.CargoAmount + reservedAmount + candidate.Amount > robot.CargoCapacity) continue;

            Plot destination = ResolveSeedDestination(candidate, candidate.transform.position);
            if (destination == null || !candidate.TryReserve(robot)) continue;
            candidate.SetDestination(destination);
            batch.Add(candidate);
            reservedAmount += candidate.Amount;
        }

        return new RobotTask(RobotTaskType.PickupResource, best, best.transform.position, 0.3f,
            best.ResourceType, best.ResourceId, reservedAmount, bestDestination, batch);
    }

    private Plot ResolveSeedDestination(LogisticsResourceItem resource, Vector3 position)
    {
        if (resource == null || resource.ResourceType != LogisticsResourceType.Seed) return null;
        if (resource.Destination is Plot assignedPlot && assignedPlot.isActiveAndEnabled
            && !assignedPlot.HasPendingReconfiguration
            && assignedPlot.CropId == resource.ResourceId
            && assignedPlot.SeedSupplyAmount <= assignedPlot.SeedBufferCapacity)
        {
            return assignedPlot;
        }

        return FindSeedDestination(resource.ResourceId, position);
    }

    private Plot FindSeedDestination(string cropId, Vector3 position)
    {
        Plot[] plots = FindObjectsByType<Plot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Plot best = null;
        float bestSupplyRatio = float.MaxValue;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < plots.Length; i++)
        {
            Plot plot = plots[i];
            if (plot == null || !plot.CanAcceptResource(LogisticsResourceType.Seed, cropId)) continue;
            float supplyRatio = plot.SeedSupplyRatio;
            float distance = Vector3.SqrMagnitude(plot.transform.position - position);
            if (supplyRatio > bestSupplyRatio || (Mathf.Approximately(supplyRatio, bestSupplyRatio)
                && distance >= bestDistance)) continue;
            bestSupplyRatio = supplyRatio;
            bestDistance = distance;
            best = plot;
        }
        return best;
    }

    private Component FindBestChargingPoint(Robot robot, out int reservedSlotIndex, out Vector3 reservedSlotPos)
    {
        reservedSlotIndex = -1;
        reservedSlotPos = Vector3.zero;

        Component bestComponent = null;
        IRobotChargingPoint bestPoint = null;
        float minCompletionTime = float.MaxValue;
        RobotChargingStation[] stations = FindObjectsOfType<RobotChargingStation>();
        for (int i = 0; i < stations.Length; i++)
        {
            RobotChargingStation station = stations[i];
            TrySelectChargingPoint(robot, station, station, ref bestComponent, ref bestPoint, ref minCompletionTime);
        }

        SolarPanel[] panels = FindObjectsOfType<SolarPanel>();
        for (int i = 0; i < panels.Length; i++)
        {
            SolarPanel panel = panels[i];
            TrySelectChargingPoint(robot, panel, panel, ref bestComponent, ref bestPoint, ref minCompletionTime);
        }

        if (bestPoint == null || !bestPoint.TryReserveSlot(robot, out reservedSlotIndex, out reservedSlotPos)) return null;
        return bestComponent;
    }

    private void TrySelectChargingPoint(Robot robot, Component component, IRobotChargingPoint chargingPoint,
        ref Component bestComponent, ref IRobotChargingPoint bestPoint, ref float minCompletionTime)
    {
        if (component == null || chargingPoint == null || !chargingPoint.IsChargingAvailable
            || !chargingPoint.HasFreeSlot()) return;
        float travelTime = Vector3.Distance(robot.transform.position, component.transform.position) / robot.MoveSpeed;
        float chargeTime = (robot.MaxBattery - robot.CurrentBattery) / chargingPoint.ChargeSpeedPerSec;
        float completionTime = travelTime + chargeTime;
        if (completionTime >= minCompletionTime) return;
        minCompletionTime = completionTime;
        bestComponent = component;
        bestPoint = chargingPoint;
    }

    private Robot FindDischargedRobot()
    {
        for (int i = 0; i < _robots.Count; i++)
        {
            Robot r = _robots[i];
            if (r != null && r.IsDischarged && !IsComponentAlreadyTargeted(r))
            {
                return r;
            }
        }
        return null;
    }

    private BuildingCondition FindBestRepairTarget(BuildingCondition[] conditions)
    {
        BuildingCondition bestTarget = null;
        for (int i = 0; i < conditions.Length; i++)
        {
            BuildingCondition condition = conditions[i];
            if (condition == null || !condition.NeedsRepair || IsComponentAlreadyTargeted(condition)) continue;
            if (bestTarget == null || condition.State == BuildingConditionState.Broken)
            {
                bestTarget = condition;
                if (condition.State == BuildingConditionState.Broken) break;
            }
        }
        return bestTarget;
    }

    private Plot FindBestReadyPlot(Plot[] plots)
    {
        Plot bestPlot = null;
        float bestScore = float.MinValue;

        for (int i = 0; i < plots.Length; i++)
        {
            Plot plot = plots[i];
            if (plot == null || plot.State != Plot.PlotState.Ready || IsComponentAlreadyTargeted(plot)) continue;

            float score = plot.GrowthDuration;
            if (score > bestScore)
            {
                bestScore = score;
                bestPlot = plot;
            }
        }

        return bestPlot;
    }

    private Plot FindBestPlantablePlot(Plot[] plots)
    {
        Plot bestPlot = null;
        float bestScore = float.MinValue;
        bool needsBasicFood = MarsColonyManager.Instance != null && MarsColonyManager.Instance.BasicFoodSupply < 30f;

        for (int i = 0; i < plots.Length; i++)
        {
            Plot plot = plots[i];
            if (plot == null || !plot.CanPlant || IsComponentAlreadyTargeted(plot)) continue;

            float basicFoodPriority = needsBasicFood && plot.CropId == "redis" ? 10000f : 0f;
            float score = basicFoodPriority + plot.GrowthDuration;
            if (score > bestScore)
            {
                bestScore = score;
                bestPlot = plot;
            }
        }

        return bestPlot;
    }

    private bool IsComponentAlreadyTargeted(Component component)
    {
        if (component == null) return false;
        for (int i = 0; i < _robots.Count; i++)
        {
            if (_robots[i] != null && _robots[i].CurrentTask != null && _robots[i].CurrentTask.TargetComponent == component)
            {
                return true;
            }
        }
        return false;
    }

    private void HandleRobotChanged(Robot robot)
    {
        SaveRobots();
        OnRobotsUpdated?.Invoke();
    }

    private void LoadRobots()
    {
        if (_robotPrefab == null || !_robotPrefab.TryGetComponent<Robot>(out _)) return;

        int savedCount = Mathf.Max(0, PlayerPrefs.GetInt("Robots_Count", 0));
        _isLoadingSave = true;

        for (int i = _robots.Count; i < savedCount; i++)
        {
            RobotRole role = (RobotRole)PlayerPrefs.GetInt($"Robots_Role_{i}", (int)RobotRole.Universal);
            string robotName = PlayerPrefs.GetString($"Robots_Name_{i}", string.Empty);
            float battery = PlayerPrefs.GetFloat($"Robots_Battery_{i}", 100f);
            Vector3 spawnPosition = GetSpawnPosition(i);
            CreateRobot(role, spawnPosition, robotName, battery);
        }

        _isLoadingSave = false;
        SaveRobots();
        OnRobotsUpdated?.Invoke();
    }

    private void SaveRobots()
    {
        if (_isLoadingSave || GameSessionReset.IsSaveBlockedFor(this)) return;

        PlayerPrefs.SetInt("Robots_Count", _robots.Count);
        for (int i = 0; i < _robots.Count; i++)
        {
            Robot robot = _robots[i];
            RobotRole role = robot != null ? robot.CurrentRole : RobotRole.Universal;
            string name = robot != null ? robot.RobotName : string.Empty;
            float battery = robot != null ? robot.CurrentBattery : 100f;

            PlayerPrefs.SetInt($"Robots_Role_{i}", (int)role);
            PlayerPrefs.SetString($"Robots_Name_{i}", name);
            PlayerPrefs.SetFloat($"Robots_Battery_{i}", battery);
        }
        PlayerPrefs.Save();
    }

    private Robot CreateRobot(RobotRole role, Vector3 position, string robotName = "", float battery = 100f)
    {
        GameObject robotObject = Instantiate(_robotPrefab, position, Quaternion.identity);
        Robot robot = robotObject.GetComponent<Robot>();
        if (string.IsNullOrEmpty(robotName))
        {
            robotName = GetRandomRobotName();
        }
        robot.Initialize(role, robotName);
        robot.SetBattery(battery);
        RegisterRobot(robot);
        return robot;
    }

    private Vector3 GetSpawnPosition(int robotIndex)
    {
        Vector3 origin = _spawnPoint != null ? _spawnPoint.position : transform.position;
        int column = robotIndex % 3;
        int row = robotIndex / 3;
        return origin + new Vector3(column * 1.5f, 0f, row * 1.5f);
    }

    private void UnsubscribeFromRobot(Robot robot)
    {
        if (robot == null) return;

        robot.OnRoleChanged -= HandleRobotChanged;
        robot.OnTaskCompleted -= HandleRobotChanged;
    }
}
