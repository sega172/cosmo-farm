using System.Collections.Generic;
using UnityEngine;

public class ResearchStation : MonoBehaviour, IEnergyConsumer, IBuildingContextActionProvider
{
    [SerializeField] private ResearchStationConfig _config;

    private BuildingCondition _condition;
    private bool _hasPower = true;

    public float ConsumptionRate
    {
        get
        {
            float technologyMultiplier = TechnologyManager.Instance != null
                ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.EnergyConsumption)
                : 1f;
            return _config != null ? _config.EnergyConsumptionRate * technologyMultiplier : 0f;
        }
    }
    public bool IsConsuming => isActiveAndEnabled && (_condition == null || _condition.CanOperate);
    public float CurrentResearchRate
    {
        get
        {
            if (!_hasPower || !IsConsuming || _config == null) return 0f;
            float productionMultiplier = TechnologyManager.Instance != null
                ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.ProductionSpeed)
                : 1f;
            float conditionMultiplier = _condition != null ? _condition.EfficiencyMultiplier : 1f;
            return _config.ResearchPointsPerSecond * productionMultiplier * conditionMultiplier;
        }
    }

    private void OnEnable()
    {
        EnergyManager.Instance?.RegisterConsumer(this);
        TechnologyManager.Instance?.RegisterResearchStation(this);
    }

    private void Start()
    {
        _condition = GetComponent<BuildingCondition>();
        EnergyManager.Instance?.RegisterConsumer(this);
        TechnologyManager.Instance?.RegisterResearchStation(this);
    }

    private void OnDisable()
    {
        EnergyManager.Instance?.UnregisterConsumer(this);
        TechnologyManager.Instance?.UnregisterResearchStation(this);
    }

    public void OnEnergyStateChanged(bool hasEnergy)
    {
        _hasPower = hasEnergy;
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;
        string status = !_hasPower
            ? "НЕТ ЭНЕРГИИ"
            : CurrentResearchRate > 0f
                ? $"+{CurrentResearchRate:F1} ОТ/С"
                : "ОСТАНОВЛЕН";
        actions.Add(new BuildingContextAction($"ИССЛЕДОВАНИЕ: {status}", null, false));
    }
}
