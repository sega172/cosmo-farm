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

    private RobotState _state = RobotState.Idle;
    private RobotTask _currentTask;
    private float _workTimer;

    public RobotRole CurrentRole => _currentRole;
    public RobotState State => _state;
    public RobotTask CurrentTask => _currentTask;

    private void Start()
    {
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
}
