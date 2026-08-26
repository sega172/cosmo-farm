public interface IEnergyProducer
{
    float ProductionRate { get; }
    bool IsProducing { get; }
}

public interface IEnergyConsumer
{
    float ConsumptionRate { get; }
    bool IsConsuming { get; }
    void OnEnergyStateChanged(bool hasEnergy);
}

public interface IEnergyStorage
{
    float Capacity { get; }
}
