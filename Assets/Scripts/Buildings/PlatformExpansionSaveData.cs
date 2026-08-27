using System;
using System.Collections.Generic;

[Serializable]
public class PlatformSectorSaveData
{
    public int x;
    public int y;
}

[Serializable]
public class PlatformExpansionSaveData
{
    public int version = 1;
    public List<PlatformSectorSaveData> sectors = new List<PlatformSectorSaveData>();
}
