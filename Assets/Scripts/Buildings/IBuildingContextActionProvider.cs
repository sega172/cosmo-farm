using System.Collections.Generic;

public interface IBuildingContextActionProvider
{
    void CollectContextActions(List<BuildingContextAction> actions);
}
