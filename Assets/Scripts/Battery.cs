using UnityEngine;

public class Battery : MonoBehaviour, IEnergyStorage
{
    [SerializeField] private BatteryConfig _config;

    public float Capacity => _config != null ? _config.Capacity : 0f;

    private void OnEnable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterStorage(this);
        }
    }

    private void OnDisable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterStorage(this);
        }
    }

    private void Start()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterStorage(this);
        }
    }
}
