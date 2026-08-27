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
            if (robot == null || robot.State != RobotState.Idle || robot.IsDischarged) continue;

            RobotTask task = FindTaskForRobot(robot);
            if (task != null)
            {
                robot.AssignTask(task);
            }
        }
    }

    private RobotTask FindTaskForRobot(Robot robot)
    {
        if (robot == null || robot.IsDischarged) return null;
        RobotRole role = robot.CurrentRole;

        if (robot.IsLowBattery)
        {
            RobotChargingStation station = FindBestChargingStation(robot, out int slotIndex, out Vector3 slotPos);
            if (station != null)
            {
                return new RobotTask(RobotTaskType.ChargeBattery, station, slotPos, 0f);
            }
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

    private RobotChargingStation FindBestChargingStation(Robot robot, out int reservedSlotIndex, out Vector3 reservedSlotPos)
    {
        reservedSlotIndex = -1;
        reservedSlotPos = Vector3.zero;

        RobotChargingStation[] stations = FindObjectsOfType<RobotChargingStation>();
        RobotChargingStation bestStation = null;
        float minDistance = float.MaxValue;

        for (int i = 0; i < stations.Length; i++)
        {
            RobotChargingStation station = stations[i];
            if (station == null || !station.HasPower || !station.HasFreeSlot()) continue;

            float dist = Vector3.Distance(robot.transform.position, station.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                bestStation = station;
            }
        }

        if (bestStation != null)
        {
            if (bestStation.TryReserveSlot(robot, out reservedSlotIndex, out reservedSlotPos))
            {
                return bestStation;
            }
        }

        return null;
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
        if (_isLoadingSave) return;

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
