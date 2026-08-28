using System.Collections.Generic;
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
    public Component DestinationComponent { get; set; }
    public IReadOnlyList<LogisticsResourceItem> ResourceItems { get; set; }

    public RobotTask(RobotTaskType taskType, Component targetComponent, Vector3 targetPosition, float workDuration = 2f,
        LogisticsResourceType? resourceType = null, string resourceId = null, int resourceAmount = 0,
        Component destinationComponent = null, IReadOnlyList<LogisticsResourceItem> resourceItems = null)
    {
        TaskType = taskType;
        TargetComponent = targetComponent;
        TargetPosition = targetPosition;
        WorkDuration = workDuration;
        ResourceType = resourceType;
        ResourceId = resourceId;
        ResourceAmount = Mathf.Max(0, resourceAmount);
        DestinationComponent = destinationComponent;
        ResourceItems = resourceItems;
    }

    public bool IsTaskValid()
    {
        if (TargetComponent == null) return false;

        switch (TaskType)
        {
            case RobotTaskType.CleanPanel:
                if (TargetComponent is SolarPanel panel)
                {
                    return panel.DustLevel > 0.05f;
                }
                break;
            case RobotTaskType.PlantCrop:
                if (TargetComponent is Plot plot)
                {
                    return plot.CanPlant;
                }
                break;
            case RobotTaskType.HarvestCrop:
                if (TargetComponent is Plot readyPlot)
                {
                    return readyPlot.State == Plot.PlotState.Ready;
                }
                break;
            case RobotTaskType.ReconfigurePlot:
                if (TargetComponent is Plot reconfiguredPlot)
                {
                    return reconfiguredPlot.HasPendingReconfiguration;
                }
                break;
            case RobotTaskType.RepairEquipment:
                if (TargetComponent is BuildingCondition condition)
                {
                    return condition.State == BuildingConditionState.Repairing;
                }
                break;
            case RobotTaskType.PickupResource:
                if (TargetComponent is LogisticsResourceItem resourceItem)
                {
                    return resourceItem.IsAvailable;
                }
                break;
            case RobotTaskType.DeliverResource:
                if (TargetComponent is Warehouse targetWarehouse)
                {
                    return targetWarehouse.isActiveAndEnabled && targetWarehouse.FreeCapacity > 0;
                }
                if (TargetComponent is Shuttle targetShuttle)
                {
                    return targetShuttle.State == Shuttle.ShuttleState.Loading;
                }
                if (TargetComponent is Plot targetPlot)
                {
                    return targetPlot.isActiveAndEnabled;
                }
                return false;
            case RobotTaskType.ChargeBattery:
                if (TargetComponent is IRobotChargingPoint chargingPoint)
                {
                    return chargingPoint.IsChargingAvailable;
                }
                break;
            case RobotTaskType.RescueRobot:
                if (TargetComponent is Robot targetRobot)
                {
                    return targetRobot.State == RobotState.Discharged;
                }
                break;
        }

        return true;
    }
}
