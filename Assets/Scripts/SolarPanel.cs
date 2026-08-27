using UnityEngine;

public class SolarPanel : MonoBehaviour, IEnergyProducer
{
    [SerializeField] private GeneratorConfig _config;
    [SerializeField] private ProgressBar _progressBar;

    private float _dustLevel;
    private BuildingCondition _condition;

    public float DustLevel => _dustLevel;

    public float ProductionRate
    {
        get
        {
            if (_config == null) return 0f;
            float eventSolarMult = EventManager.Instance != null ? EventManager.Instance.GetTotalSolarEfficiencyMultiplier() : 1f;
            float conditionMultiplier = _condition != null ? _condition.EfficiencyMultiplier : 1f;
            float technologyMultiplier = TechnologyManager.Instance != null
                ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.EnergyProduction)
                : 1f;
            return _config.ProductionRate * (1f - _dustLevel) * eventSolarMult * conditionMultiplier * technologyMultiplier;
        }
    }

    public bool IsProducing => gameObject.activeInHierarchy && (_condition == null || _condition.CanOperate);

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
        _condition = GetComponent<BuildingCondition>();
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterProducer(this);
        }
    }

    private void Update()
    {
        if (_config != null && _dustLevel < 1f)
        {
            float eventDustMult = EventManager.Instance != null ? EventManager.Instance.GetTotalDustAccumulationMultiplier() : 1f;
            _dustLevel += _config.DustAccumulationRate * eventDustMult * Time.deltaTime;
            _dustLevel = Mathf.Clamp01(_dustLevel);
        }

        if (_progressBar != null)
        {
            float efficiency = 1f - _dustLevel;
            _progressBar.SetProgress(efficiency);
            _progressBar.SetColor(Color.Lerp(Color.red, Color.green, efficiency));
        }
    }

    public void Clean()
    {
        _dustLevel = 0f;
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    private void OnMouseDown()
    {
        if (UIInputBlocker.IsPointerOverUI()) return;
        Clean();
        PlotTooltip.Instance?.Show(GetStatusText());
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
        if (_config == null) return string.Empty;

        float current = ProductionRate;
        float percent = (1f - _dustLevel) * 100f;

        Color dustColor = Color.Lerp(Color.green, Color.red, _dustLevel);
        string hexColor = ColorUtility.ToHtmlStringRGB(dustColor);

        string title = "<b>Солнечная панель</b>";
        string prodText = $"Выработка: {current:F1} ед/с ({percent:F0}%)";
        string dustText = $"<color=#{hexColor}>Загрязнение: {Mathf.RoundToInt(_dustLevel * 100f)}%</color>";

        return $"{title}\n{prodText}\n{dustText}";
    }
}
