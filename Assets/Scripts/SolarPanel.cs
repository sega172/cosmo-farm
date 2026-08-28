using UnityEngine;

public class SolarPanel : MonoBehaviour, IEnergyProducer, IRobotChargingPoint
{
    [SerializeField] private GeneratorConfig _config;
    [SerializeField] private ProgressBar _progressBar;
    [SerializeField] private float _robotChargeSpeedPerSec = 5f;
    [SerializeField] private Vector3 _chargingSlotOffset = new Vector3(0f, 0.1f, -1.8f);

    private float _dustLevel;
    private BuildingCondition _condition;
    private Robot _chargingRobot;

    public float DustLevel => _dustLevel;
    public bool IsChargingAvailable => IsProducing && ProductionRate > 0.01f;
    public float ChargeSpeedPerSec => Mathf.Max(0.01f, _robotChargeSpeedPerSec);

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

        ChargeRobot();
    }

    private void OnDisable()
    {
        ReleaseChargingRobot();
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterProducer(this);
        }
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

    public void Clean()
    {
        _dustLevel = 0f;
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    public bool HasFreeSlot()
    {
        return _chargingRobot == null;
    }

    public bool TryReserveSlot(Robot robot, out int slotIndex, out Vector3 worldPosition)
    {
        slotIndex = 0;
        worldPosition = transform.TransformPoint(_chargingSlotOffset);
        if (robot == null || !IsChargingAvailable) return false;
        if (_chargingRobot != null && _chargingRobot != robot) return false;
        _chargingRobot = robot;
        return true;
    }

    public void ReleaseSlot(Robot robot)
    {
        if (_chargingRobot == robot) _chargingRobot = null;
    }

    public bool IsSlotReservedBy(Robot robot)
    {
        return robot != null && _chargingRobot == robot;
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
        string chargeText = _chargingRobot != null
            ? $"\nЗарядка робота: {_chargingRobot.RobotName} · {ChargeSpeedPerSec:F1} ед/с"
            : $"\nЗарядный слот: свободен · {ChargeSpeedPerSec:F1} ед/с";

        return $"{title}\n{prodText}\n{dustText}{chargeText}";
    }

    private void ChargeRobot()
    {
        if (_chargingRobot == null) return;
        if (_chargingRobot.State == RobotState.Discharged)
        {
            _chargingRobot = null;
            return;
        }
        if (_chargingRobot.State != RobotState.Charging || !IsChargingAvailable) return;

        _chargingRobot.AddBattery(ChargeSpeedPerSec * Time.deltaTime);
        if (_chargingRobot.CurrentBattery < _chargingRobot.MaxBattery) return;
        _chargingRobot.CompleteCharging();
        _chargingRobot = null;
    }

    private void ReleaseChargingRobot()
    {
        if (_chargingRobot == null) return;
        Robot robot = _chargingRobot;
        _chargingRobot = null;
        if (robot.State == RobotState.Charging) robot.CancelTask();
    }
}
