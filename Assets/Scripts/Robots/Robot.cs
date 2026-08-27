using System;
using UnityEngine;

public enum RobotState
{
    Idle,
    MovingToTask,
    Working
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

    private RobotState _state = RobotState.Idle;
    private RobotTask _currentTask;
    private float _workTimer;
    private LineRenderer _lineRenderer;

    public RobotRole CurrentRole => _currentRole;
    public RobotState State => _state;
    public RobotTask CurrentTask => _currentTask;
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
    }

    private void Update()
    {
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
                // Ожидание новой задачи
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
    }

    public void SetRole(RobotRole newRole)
    {
        if (_currentRole == newRole) return;
        _currentRole = newRole;

        // Если сменилась роль, отменяем текущую задачу
        CancelTask();
        OnRoleChanged?.Invoke(this);
    }

    public void AssignTask(RobotTask task)
    {
        if (task == null) return;

        _currentTask = task;
        _state = RobotState.MovingToTask;
        _workTimer = 0f;
    }

    public void CancelTask()
    {
        if (_currentTask != null
            && _currentTask.TaskType == RobotTaskType.RepairEquipment
            && _currentTask.TargetComponent is BuildingCondition condition)
        {
            condition.CancelRepair();
        }

        _currentTask = null;
        _state = RobotState.Idle;
        _workTimer = 0f;
        if (_progressBar != null)
        {
            _progressBar.SetVisible(false);
        }
    }

    public string GetRoleNameRu()
    {
        return _currentRole switch
        {
            RobotRole.Cleaner => "Очиститель",
            RobotRole.Farmer => "Фермер",
            RobotRole.Engineer => "Инженер",
            RobotRole.Universal => "Универсал",
            _ => "Робот"
        };
    }

    private void MoveToTaskStep()
    {
        if (_currentTask == null || _currentTask.TargetComponent == null)
        {
            CancelTask();
            return;
        }

        Vector3 targetPos = _currentTask.TargetPosition;
        transform.position = Vector3.MoveTowards(transform.position, targetPos, _moveSpeed * Time.deltaTime);

        // Поворачиваем робота в сторону движения
        Vector3 dir = (targetPos - transform.position).normalized;
        if (dir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
        }

        if (Vector3.Distance(transform.position, targetPos) < 0.3f)
        {
            _state = RobotState.Working;
            _workTimer = 0f;
            if (_progressBar != null)
            {
                _progressBar.SetProgress(0f);
                _progressBar.SetVisible(true);
            }
        }
    }

    private void WorkStep()
    {
        if (_currentTask == null || _currentTask.TargetComponent == null)
        {
            CancelTask();
            return;
        }

        _workTimer += Time.deltaTime;
        float technologyMultiplier = TechnologyManager.Instance != null
            ? Mathf.Max(0.1f, TechnologyManager.Instance.GetModifier(TechnologyModifierType.RobotWorkSpeed))
            : 1f;
        float duration = Mathf.Max(0.5f, _currentTask.WorkDuration / technologyMultiplier);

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

    private string GetStatusText()
    {
        string roleName = GetRoleNameRu();
        string stateText = _state switch
        {
            RobotState.Idle => "<color=#8E8E93>Ожидание</color>",
            RobotState.MovingToTask => "<color=#5AC8FA>В пути к задаче</color>",
            RobotState.Working => "<color=#34C759>Выполняет задачу</color>",
            _ => string.Empty
        };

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
                _ => "Работа"
            };
            taskText = $"\nЗадача: <color=#FFCC00>{typeText}</color>";
        }

        return $"<b>{RobotName}</b>\nРоль: {roleName}\nСтатус: {stateText}{taskText}";
    }
}
