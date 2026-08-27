public interface IBuildingDurabilityModifierProvider
{
    float GetBreakdownChanceMultiplier(BuildingInstance building);
    float GetCheckIntervalMultiplier(BuildingInstance building);
    float GetRepairDurationMultiplier(BuildingInstance building);
}
