using UnityEngine;

public class SolarPanel : MonoBehaviour, IEnergyProducer
{
    [SerializeField] private GeneratorConfig _config;

    public float ProductionRate => _config != null ? _config.ProductionRate : 0f;
    public bool IsProducing => gameObject.activeInHierarchy;

    private void OnEnable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterProducer(this);
        }
    }

    private void OnDisable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterProducer(this);
        }
    }

    private void Start()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterProducer(this);
        }
    }
}
