using System;
using System.Collections.Generic;
using UnityEngine;

public class BiofuelGenerator : MonoBehaviour, IEnergyProducer, IBuildingContextActionProvider,
    IBuildingStatePersistence, IBuildingLogisticsEndpoint
{
    [SerializeField] private BiofuelGeneratorConfig _config;

    private BuildingCondition _condition;
    private float _storedFuel;
    private float _saveTimer;
    private bool _isEnabled = true;
    private bool _isDirty;

    public float ProductionRate
    {
        get
        {
            if (_config == null) return 0f;
            float technologyMultiplier = TechnologyManager.Instance != null
                ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.EnergyProduction)
                : 1f;
            float conditionMultiplier = _condition != null ? _condition.EfficiencyMultiplier : 1f;
            return _config.ProductionRate * technologyMultiplier * conditionMultiplier;
        }
    }
    public bool IsProducing => isActiveAndEnabled && _isEnabled && _storedFuel > 0f
        && (_condition == null || _condition.CanOperate);
    public string PersistenceKey => "biofuel_generator";
    public Vector3 LogisticsPosition => transform.position;
    public float StoredFuel => _storedFuel;
    public float TankCapacity => _config != null ? _config.TankCapacity : 0f;
    public bool GeneratorEnabled => _isEnabled;

    private void OnEnable()
    {
        EnergyManager.Instance?.RegisterProducer(this);
    }

    private void Start()
    {
        _condition = GetComponent<BuildingCondition>();
        EnergyManager.Instance?.RegisterProducer(this);
    }

    private void Update()
    {
        if (IsProducing && _config != null)
        {
            _storedFuel = Mathf.Max(0f, _storedFuel - _config.FuelConsumptionPerSecond * Time.deltaTime);
            _isDirty = true;
        }

        _saveTimer -= Time.deltaTime;
        if (_isDirty && _saveTimer <= 0f)
        {
            SaveBuildingState();
            _saveTimer = 1f;
        }
    }

    private void OnDisable()
    {
        EnergyManager.Instance?.UnregisterProducer(this);
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;
        string state = IsProducing ? $"РАБОТАЕТ · {ProductionRate:F0} ЭН/С" : _isEnabled ? "ОЖИДАЕТ ТОПЛИВО" : "ВЫКЛЮЧЕН";
        actions.Add(new BuildingContextAction($"БАК: {_storedFuel:F1}/{TankCapacity:F0} · {state}", null, false));
        actions.Add(new BuildingContextAction("ЗАГРУЗИТЬ 1 БИОТОПЛИВО", () => TryLoadFuel(1), CanLoadFuel(1), false));
        actions.Add(new BuildingContextAction("ЗАГРУЗИТЬ МАКС", LoadMaximumFuel, CanLoadFuel(1), false));
        actions.Add(new BuildingContextAction(_isEnabled ? "ВЫКЛЮЧИТЬ ГЕНЕРАТОР" : "ВКЛЮЧИТЬ ГЕНЕРАТОР",
            ToggleGenerator, true, false));
    }

    public bool TryLoadFuel(int amount)
    {
        if (!CanLoadFuel(amount) || !InventoryManager.Instance.RemoveBiofuel(amount)) return false;
        _storedFuel = Mathf.Min(TankCapacity, _storedFuel + amount);
        _isDirty = true;
        SaveBuildingState();
        return true;
    }

    public bool CanAcceptResource(LogisticsResourceType resourceType, string resourceId)
    {
        return resourceType == LogisticsResourceType.Biofuel && _storedFuel < TankCapacity;
    }

    public bool CanProvideResource(LogisticsResourceType resourceType, string resourceId)
    {
        return false;
    }

    public string CaptureBuildingState()
    {
        return JsonUtility.ToJson(new BiofuelGeneratorSaveData
        {
            storedFuel = _storedFuel,
            isEnabled = _isEnabled
        });
    }

    public void RestoreBuildingState(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            BiofuelGeneratorSaveData data = JsonUtility.FromJson<BiofuelGeneratorSaveData>(json);
            if (data == null) return;
            _storedFuel = Mathf.Clamp(data.storedFuel, 0f, TankCapacity);
            _isEnabled = data.isEnabled;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Не удалось восстановить биотопливный генератор: {exception.Message}");
        }
        _isDirty = false;
    }

    private bool CanLoadFuel(int amount)
    {
        return amount > 0 && InventoryManager.Instance != null
            && InventoryManager.Instance.GetBiofuelCount() >= amount
            && _storedFuel + amount <= TankCapacity + 0.0001f;
    }

    private void LoadMaximumFuel()
    {
        if (InventoryManager.Instance == null) return;
        int capacity = Mathf.Max(0, Mathf.FloorToInt(TankCapacity - _storedFuel));
        int amount = Mathf.Min(capacity, InventoryManager.Instance.GetBiofuelCount());
        if (amount > 0) TryLoadFuel(amount);
    }

    private void ToggleGenerator()
    {
        _isEnabled = !_isEnabled;
        _isDirty = true;
        SaveBuildingState();
    }

    private void SaveBuildingState()
    {
        if (!_isDirty || GetComponent<BuildingInstance>() == null) return;
        BuildingSystem.Instance?.SaveBuildings();
        _isDirty = false;
    }

    [Serializable]
    private class BiofuelGeneratorSaveData
    {
        public float storedFuel;
        public bool isEnabled = true;
    }
}
