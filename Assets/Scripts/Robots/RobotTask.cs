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
}
