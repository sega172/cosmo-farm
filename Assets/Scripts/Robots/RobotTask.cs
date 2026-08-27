using UnityEngine;

public class RobotTask
{
    public RobotTaskType TaskType { get; set; }
    public Component TargetComponent { get; set; }
    public Vector3 TargetPosition { get; set; }
    public float WorkDuration { get; set; }

    public RobotTask(RobotTaskType taskType, Component targetComponent, Vector3 targetPosition, float workDuration = 2f)
    {
        TaskType = taskType;
        TargetComponent = targetComponent;
        TargetPosition = targetPosition;
        WorkDuration = workDuration;
    }
}
