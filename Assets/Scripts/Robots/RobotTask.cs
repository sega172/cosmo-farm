using UnityEngine;

public class RobotTask
{
    public RobotTaskType TaskType { get; set; }
    public Component TargetComponent { get; set; }
    public Vector3 TargetPosition { get; set; }
    public float WorkDuration { get; set; }
    public LogisticsResourceType? ResourceType { get; set; }
    public string ResourceId { get; set; }
    public int ResourceAmount { get; set; }

    public RobotTask(RobotTaskType taskType, Component targetComponent, Vector3 targetPosition, float workDuration = 2f,
        LogisticsResourceType? resourceType = null, string resourceId = null, int resourceAmount = 0)
    {
        TaskType = taskType;
        TargetComponent = targetComponent;
        TargetPosition = targetPosition;
        WorkDuration = workDuration;
        ResourceType = resourceType;
        ResourceId = resourceId;
        ResourceAmount = Mathf.Max(0, resourceAmount);
    }

    public bool IsTaskValid()
    {
        if (TargetComponent == null) return false;

        switch (TaskType)
        {
            case RobotTaskType.CleanPanel:
                if (TargetComponent is SolarPanel panel)
                {
                    // Панель считается требующей очистки, если уровень пыли больше минимального порога
                    return panel.DustLevel > 0.05f;
                }
                break;
            case RobotTaskType.PlantCrop:
                if (TargetComponent is Plot plot)
                {
                    // Посадка валидна только если грядка пуста и на ней нет текущей перестройки
                    return plot.CanPlant;
                }
                break;
            case RobotTaskType.HarvestCrop:
                if (TargetComponent is Plot readyPlot)
                {
                    // Сбор урожая валиден только если грядка все еще в состоянии готовности
                    return readyPlot.State == Plot.PlotState.Ready;
                }
                break;
            case RobotTaskType.ReconfigurePlot:
                if (TargetComponent is Plot reconfiguredPlot)
                {
                    // Перестройка грядки валидна только если она заказана
                    return reconfiguredPlot.HasPendingReconfiguration;
                }
                break;
            case RobotTaskType.RepairEquipment:
                if (TargetComponent is BuildingCondition condition)
                {
                    // Ремонт валиден, если здание все еще находится в состоянии ремонта (в процессе)
                    return condition.State == BuildingConditionState.Repairing;
                }
                break;
        }

        return true;
    }
}
