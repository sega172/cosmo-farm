using UnityEngine;

public interface IRobotChargingPoint
{
    bool IsChargingAvailable { get; }
    float ChargeSpeedPerSec { get; }

    bool HasFreeSlot();
    bool TryReserveSlot(Robot robot, out int slotIndex, out Vector3 worldPosition);
    void ReleaseSlot(Robot robot);
    bool IsSlotReservedBy(Robot robot);
}
