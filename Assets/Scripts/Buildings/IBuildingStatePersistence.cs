public interface IBuildingStatePersistence
{
    string PersistenceKey { get; }
    string CaptureBuildingState();
    void RestoreBuildingState(string json);
}
