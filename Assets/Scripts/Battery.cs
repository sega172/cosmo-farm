using UnityEngine;

public class Battery : MonoBehaviour, IEnergyStorage
{
    [SerializeField] private BatteryConfig _config;
    [SerializeField] private ProgressBar _progressBar;

    private BuildingCondition _condition;

    public float Capacity => _config != null
        ? _config.Capacity * (_condition != null ? _condition.EfficiencyMultiplier : 1f)
        : 0f;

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
        _condition = GetComponent<BuildingCondition>();
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterStorage(this);
        }

        if (_progressBar != null)
        {
            _progressBar.SetColor(new Color(0.2f, 0.6f, 1f)); // Голубой/синий цвет полоски заряда
        }
    }

    private void Update()
    {
        if (_progressBar != null && EnergyManager.Instance != null && EnergyManager.Instance.MaxEnergy > 0f)
        {
            float ratio = EnergyManager.Instance.CurrentEnergy / EnergyManager.Instance.MaxEnergy;
            _progressBar.SetProgress(ratio);
        }
    }

    private void OnMouseEnter()
    {
        if (UIInputBlocker.IsPointerOverUI()) return;
        PlotTooltip.Instance?.Show(GetStatusText());
    }

    private void OnMouseOver()
    {
        if (UIInputBlocker.IsPointerOverUI())
        {
            PlotTooltip.Instance?.Hide();
            return;
        }

        PlotTooltip.Instance?.Show(GetStatusText());
    }

    private void OnMouseExit()
    {
        PlotTooltip.Instance?.Hide();
    }

    private string GetStatusText()
    {
        if (EnergyManager.Instance == null || EnergyManager.Instance.MaxEnergy <= 0f)
        {
            return "<b>Аккумулятор</b>\nЗаряд: 0 ед.";
        }

        float ratio = EnergyManager.Instance.CurrentEnergy / EnergyManager.Instance.MaxEnergy;
        float currentCharge = Capacity * ratio;

        string title = "<b>Аккумулятор</b>";
        string chargeText = $"Заряд: {currentCharge:F0} / {Capacity:F0} ед. ({ratio * 100f:F0}%)";

        return $"{title}\n{chargeText}";
    }
}
