using System;
using System.Collections.Generic;

[Serializable]
public class BuildingComponentSaveData
{
    public string persistenceKey;
    public string json;
}

[Serializable]
public class BuildingSaveRecord
{
    public string persistentId;
    public string buildingTypeId;
    public int cellX;
    public int cellY;
    public float rotationY;
    public List<BuildingComponentSaveData> componentStates = new List<BuildingComponentSaveData>();
}

[Serializable]
public class BuildingSaveCollection
{
    public int version = 1;
    public List<BuildingSaveRecord> buildings = new List<BuildingSaveRecord>();
}
