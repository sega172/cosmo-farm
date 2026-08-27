using UnityEngine;

public enum LogisticsResourceType
{
    Crop,
    Seed,
    Biofuel
}

public interface IBuildingLogisticsEndpoint
{
    Vector3 LogisticsPosition { get; }
    bool CanAcceptResource(LogisticsResourceType resourceType, string resourceId);
    bool CanProvideResource(LogisticsResourceType resourceType, string resourceId);
}
