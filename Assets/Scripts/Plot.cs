using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Plot : MonoBehaviour, IEnergyConsumer, IBuildingContextActionProvider, IBuildingStatePersistence,
    IBuildingLogisticsEndpoint
{
    public enum PlotState { Empty, Growing, Ready }

    [SerializeField] private PlotConfig _config;
    [SerializeField] private List<PlotConfig> _availableConfigs = new List<PlotConfig>();
    [SerializeField] private Transform _plantSpawnPoint;
    [SerializeField] private Transform _harvestSpawnPoint;
    [SerializeField] private ProgressBar _progressBar;
    [SerializeField] private float _reconfigurationDuration = 4f;
    [SerializeField] private int _seedBufferCapacity = 5;
    [SerializeField] private float _robotInteractionRadius = 1f;

    private PlotConfig _pendingConfig;
    private PlotState _state = PlotState.Empty;
    private GameObject _currentPlant;
    private float _growthTimeElapsed;
    private Coroutine _growthCoroutine;
    private bool _hasPower = true;
    private bool _isReconfiguring;
    private string _lastHarvestInfo = string.Empty;
    private BuildingCondition _condition;
    private int _storedSeeds;

    public float ConsumptionRate => _config != null ? _config.EnergyConsumptionRate : 0f;
    public bool IsConsuming => _state == PlotState.Growing;
    public PlotState State => _state;
    public string CropId => _config != null ? _config.CropId : string.Empty;
    public string CropDisplayName => _config != null ? _config.CropDisplayName : string.Empty;
    public float GrowthDuration => _config != null ? _config.GrowthDuration : 0f;
    public bool CanPlant => _state == PlotState.Empty
        && !_isReconfiguring
        && (_condition == null || _condition.CanOperate)
        && _config != null
        && _config.PlantPrefab != null
        && _storedSeeds > 0;
    public bool HasPendingReconfiguration => _isReconfiguring && _pendingConfig != null;
    public string PendingCropDisplayName => _pendingConfig != null ? _pendingConfig.CropDisplayName : string.Empty;
    public float ReconfigurationDuration => Mathf.Max(0.5f, _reconfigurationDuration);
    public string PersistenceKey => "plot";
    public Vector3 LogisticsPosition => transform.position;
    public int SeedBufferCapacity => Mathf.Max(1, _seedBufferCapacity);
    public int StoredSeedAmount => Mathf.Max(0, _storedSeeds);
    public int SeedSupplyAmount
    {
        get
        {
            int incoming = 0;
            LogisticsResourceItem[] items = FindObjectsByType<LogisticsResourceItem>(FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            for (int i = 0; i < items.Length; i++)
            {
                LogisticsResourceItem item = items[i];
                if (item != null && item.Destination == this && item.ResourceType == LogisticsResourceType.Seed
                    && item.ResourceId == CropId) incoming += item.Amount;
            }
            return StoredSeedAmount + incoming;
        }
    }
    public float SeedSupplyRatio => Mathf.Clamp01(SeedSupplyAmount / (float)SeedBufferCapacity);
    public int AvailableSeedCapacity => Mathf.Max(0, SeedBufferCapacity - SeedSupplyAmount);
    public float RobotInteractionRadius => Mathf.Max(0.1f, _robotInteractionRadius);

    private void OnEnable()
    {
        if (_state == PlotState.Growing && EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterConsumer(this);
        }
    }

    private void Start()
    {
        _condition = GetComponent<BuildingCondition>();
        EnsureHarvestSpawnPoint();
        if (_progressBar != null)
        {
            _progressBar.SetColor(new Color(0.2f, 0.9f, 0.2f));
            _progressBar.SetVisible(false);
        }

        ApplyPlotAppearance();
    }

    private void OnDisable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterConsumer(this);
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

        if (_state == PlotState.Growing || _isReconfiguring)
        {
            PlotTooltip.Instance?.Show(GetStatusText());
        }
    }

    private void OnMouseExit()
    {
        PlotTooltip.Instance?.Hide();
    }

    public void OnEnergyStateChanged(bool hasEnergy)
    {
        _hasPower = hasEnergy;
    }

    public bool TryPlant()
    {
        if (!CanPlant) return false;

        PlantCrop();
        return _state == PlotState.Growing;
    }

    public bool TryHarvest()
    {
        if (_state != PlotState.Ready) return false;

        Harvest();
        return _state == PlotState.Empty;
    }

    public bool CanAcceptResource(LogisticsResourceType resourceType, string resourceId)
    {
        return CanAcceptResourceAmount(resourceType, resourceId, 1);
    }

    public bool CanProvideResource(LogisticsResourceType resourceType, string resourceId)
    {
        return false;
    }

    public bool TryStoreSeed(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (amount <= 0 || _isReconfiguring || resourceType != LogisticsResourceType.Seed || resourceId != CropId
            || _storedSeeds + amount > Mathf.Max(1, _seedBufferCapacity)) return false;
        _storedSeeds += amount;
        SaveBuildingState();
        RobotManager.Instance?.NotifyTaskTargetsChanged();
        return true;
    }

    public bool CanAcceptResourceAmount(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        return amount > 0 && !_isReconfiguring && resourceType == LogisticsResourceType.Seed && resourceId == CropId
            && AvailableSeedCapacity >= amount;
    }

    public bool RequestReconfiguration(PlotConfig config)
    {
        if (config == null || config == _config || config == _pendingConfig) return false;
        if (TradeManager.Instance != null && !TradeManager.Instance.IsProductUnlocked(config.CropId)) return false;

        CancelCurrentCrop();
        _pendingConfig = config;
        _isReconfiguring = true;
        ReleaseIncomingSeeds();
        DropStoredSeeds();
        _lastHarvestInfo = string.Empty;
        SaveBuildingState();
        PlotTooltip.Instance?.Show($"Заказана перестройка под культуру: {config.CropDisplayName}");
        RobotManager.Instance?.NotifyTaskTargetsChanged();
        return true;
    }

    public bool CompleteReconfiguration()
    {
        if (!HasPendingReconfiguration || _state != PlotState.Empty) return false;

        _config = _pendingConfig;
        _pendingConfig = null;
        _isReconfiguring = false;
        ApplyPlotAppearance();
        SaveBuildingState();
        PlotTooltip.Instance?.Show($"Грядка готова: {_config.CropDisplayName}");
        RobotManager.Instance?.NotifyTaskTargetsChanged();
        return true;
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;

        for (int i = 0; i < _availableConfigs.Count; i++)
        {
            PlotConfig candidate = _availableConfigs[i];
            if (candidate == null) continue;

            bool isCurrent = candidate == _config;
            bool isPending = candidate == _pendingConfig;
            bool isUnlocked = TradeManager.Instance == null || TradeManager.Instance.IsProductUnlocked(candidate.CropId);
            bool interactable = !isCurrent && !isPending && isUnlocked;
            TradeProductConfig tradeConfig = TradeManager.Instance?.GetConfig(candidate.CropId);
            string label = !isUnlocked && tradeConfig != null
                ? $"ЗАКРЫТО: {candidate.CropDisplayName.ToUpperInvariant()} · {tradeConfig.RequiredDevelopmentPoints:F0} РАЗВИТИЯ"
                : isPending
                ? $"ОЖИДАЕТ ИНЖЕНЕРА: {candidate.CropDisplayName.ToUpperInvariant()}"
                : isCurrent
                    ? $"ТЕКУЩАЯ: {candidate.CropDisplayName.ToUpperInvariant()}"
                    : $"ВЫРАЩИВАТЬ: {candidate.CropDisplayName.ToUpperInvariant()}";
            PlotConfig selectedConfig = candidate;
            actions.Add(new BuildingContextAction(label, () => RequestReconfiguration(selectedConfig), interactable));
        }
    }

    public string CaptureBuildingState()
    {
        PlotBuildingState state = new PlotBuildingState
        {
            currentCropId = _config != null ? _config.CropId : string.Empty,
            pendingCropId = _pendingConfig != null ? _pendingConfig.CropId : string.Empty,
            isReconfiguring = _isReconfiguring,
            storedSeeds = _storedSeeds
        };
        return JsonUtility.ToJson(state);
    }

    public void RestoreBuildingState(string json)
    {
        if (string.IsNullOrEmpty(json)) return;

        PlotBuildingState state = JsonUtility.FromJson<PlotBuildingState>(json);
        PlotConfig restoredConfig = FindConfig(state.currentCropId);
        if (restoredConfig != null) _config = restoredConfig;
        _pendingConfig = FindConfig(state.pendingCropId);
        _isReconfiguring = state.isReconfiguring && _pendingConfig != null && _pendingConfig != _config;
        _storedSeeds = Mathf.Clamp(state.storedSeeds, 0, Mathf.Max(1, _seedBufferCapacity));
        if (_isReconfiguring) DropStoredSeeds();
        ApplyPlotAppearance();
    }

    private void PlantCrop()
    {
        if (_config == null || _config.PlantPrefab == null || _isReconfiguring) return;

        if (_storedSeeds <= 0) return;
        _storedSeeds--;
        SaveBuildingState();

        _state = PlotState.Growing;
        _growthTimeElapsed = 0f;
        _lastHarvestInfo = string.Empty;

        if (_progressBar != null)
        {
            _progressBar.SetProgress(0f);
            _progressBar.SetVisible(true);
        }

        Transform spawnPoint = _plantSpawnPoint != null ? _plantSpawnPoint : transform;
        _currentPlant = Instantiate(_config.PlantPrefab, spawnPoint.position, Quaternion.identity, transform);

        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterConsumer(this);
        }

        if (_growthCoroutine != null)
        {
            StopCoroutine(_growthCoroutine);
        }
        _growthCoroutine = StartCoroutine(GrowthRoutine());
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    private void Harvest()
    {
        _state = PlotState.Empty;

        float sample = UnityEngine.Random.value;
        float curveValue = _config.DropProbabilityCurve != null ? _config.DropProbabilityCurve.Evaluate(sample) : sample;
        curveValue = Mathf.Clamp01(curveValue);
        int seedsDropped = Mathf.RoundToInt(Mathf.Lerp(_config.MinSeeds, _config.MaxSeeds, curveValue));

        EnsureHarvestSpawnPoint();
        for (int i = 0; i < _config.HarvestAmount; i++)
        {
            int column = i % 3;
            int row = i / 3;
            Vector3 offset = new Vector3((column - 1) * 0.7f, 0.15f, row * 0.7f);
            LogisticsResourceItem.Spawn(LogisticsResourceType.Crop, _config.CropId, 1,
                _harvestSpawnPoint.position + offset);
        }

        for (int i = 0; i < seedsDropped; i++)
        {
            int column = i % 3;
            int row = i / 3;
            Vector3 offset = new Vector3((column - 1) * 0.55f, 0.48f, row * 0.55f + 0.75f);
            LogisticsResourceItem.Spawn(LogisticsResourceType.Seed, _config.CropId, 1,
                _harvestSpawnPoint.position + offset);
        }

        _lastHarvestInfo = $"урожай ожидает носильщика: {_config.HarvestAmount}, семян: +{seedsDropped}";

        if (_progressBar != null)
        {
            _progressBar.SetVisible(false);
        }

        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterConsumer(this);
        }

        if (_currentPlant != null)
        {
            Destroy(_currentPlant);
            _currentPlant = null;
        }

        if (_growthCoroutine != null)
        {
            StopCoroutine(_growthCoroutine);
            _growthCoroutine = null;
        }

        PlotTooltip.Instance?.Show(GetStatusText());
        RobotManager.Instance?.NotifyTaskTargetsChanged();
    }

    private IEnumerator GrowthRoutine()
    {
        float targetDuration = _config != null ? _config.GrowthDuration : 10f;
        while (_growthTimeElapsed < targetDuration)
        {
            if (_hasPower)
            {
                float conditionMultiplier = _condition != null ? _condition.EfficiencyMultiplier : 1f;
                float technologyMultiplier = TechnologyManager.Instance != null
                    ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.ProductionSpeed)
                    : 1f;
                _growthTimeElapsed += Time.deltaTime * conditionMultiplier * technologyMultiplier;
                if (_progressBar != null)
                {
                    _progressBar.SetProgress(_growthTimeElapsed / targetDuration);
                }
            }
            yield return null;
        }

        _state = PlotState.Ready;
        if (_progressBar != null)
        {
            _progressBar.SetVisible(false);
        }

        _currentPlant?.GetComponent<PlantVisual>()?.SetReady();

        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterConsumer(this);
        }
    }

    private PlotConfig FindConfig(string cropId)
    {
        if (string.IsNullOrEmpty(cropId)) return null;
        if (_config != null && _config.CropId == cropId) return _config;

        for (int i = 0; i < _availableConfigs.Count; i++)
        {
            PlotConfig candidate = _availableConfigs[i];
            if (candidate != null && candidate.CropId == cropId) return candidate;
        }
        return null;
    }

    private void EnsureHarvestSpawnPoint()
    {
        if (_harvestSpawnPoint != null) return;
        Transform existing = transform.Find("HarvestPoint");
        if (existing != null)
        {
            _harvestSpawnPoint = existing;
            return;
        }

        GameObject point = new GameObject("HarvestPoint");
        point.transform.SetParent(transform, false);
        point.transform.localPosition = new Vector3(2.4f, 0.65f, 0f);
        _harvestSpawnPoint = point.transform;
    }

    private void CancelCurrentCrop()
    {
        if (_growthCoroutine != null)
        {
            StopCoroutine(_growthCoroutine);
            _growthCoroutine = null;
        }
        if (_currentPlant != null)
        {
            if (Application.isPlaying) Destroy(_currentPlant);
            else DestroyImmediate(_currentPlant);
            _currentPlant = null;
        }

        _state = PlotState.Empty;
        _growthTimeElapsed = 0f;
        if (_progressBar != null) _progressBar.SetVisible(false);
        if (EnergyManager.Instance != null) EnergyManager.Instance.UnregisterConsumer(this);
    }

    private void DropStoredSeeds()
    {
        if (_storedSeeds <= 0 || _config == null) return;
        EnsureHarvestSpawnPoint();
        int seedsToDrop = _storedSeeds;
        _storedSeeds = 0;
        for (int i = 0; i < seedsToDrop; i++)
        {
            int column = i % 3;
            int row = i / 3;
            Vector3 offset = new Vector3((column - 1) * 0.55f, 0.35f, row * 0.55f + 0.75f);
            LogisticsResourceItem.Spawn(LogisticsResourceType.Seed, _config.CropId, 1,
                _harvestSpawnPoint.position + offset, null, false);
        }
    }

    private void ReleaseIncomingSeeds()
    {
        LogisticsResourceItem[] items = FindObjectsByType<LogisticsResourceItem>(FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        for (int i = 0; i < items.Length; i++)
        {
            LogisticsResourceItem item = items[i];
            if (item != null && item.Destination == this && item.ResourceType == LogisticsResourceType.Seed)
            {
                item.SetDestination(null);
            }
        }
    }

    private void ApplyPlotAppearance()
    {
        if (_config == null) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", _config.PlotColor);
        block.SetColor("_Color", _config.PlotColor);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (_currentPlant != null && renderers[i].transform.IsChildOf(_currentPlant.transform)) continue;
            renderers[i].SetPropertyBlock(block);
        }
    }

    private void SaveBuildingState()
    {
        BuildingSystem.Instance?.SaveBuildings();
    }

    private string GetStatusText()
    {
        if (_isReconfiguring && _pendingConfig != null)
        {
            return $"Ожидает инженера: {_config.CropDisplayName} → {_pendingConfig.CropDisplayName}";
        }

        float targetDuration = _config != null ? _config.GrowthDuration : 10f;
        return _state switch
        {
            PlotState.Empty => !string.IsNullOrEmpty(_lastHarvestInfo)
                ? $"{_config.CropDisplayName}: пусто ({_lastHarvestInfo}) · семена {_storedSeeds}/{_seedBufferCapacity}"
                : $"{_config.CropDisplayName}: пусто · семена {_storedSeeds}/{_seedBufferCapacity}",
            PlotState.Growing => _hasPower
                ? $"Растёт: {Mathf.CeilToInt(targetDuration - _growthTimeElapsed)} сек"
                : "⚠️ Нет питания! Рост остановлен.",
            PlotState.Ready => "✓ Готово к сбору!",
            _ => string.Empty
        };
    }

    [Serializable]
    private class PlotBuildingState
    {
        public string currentCropId;
        public string pendingCropId;
        public bool isReconfiguring;
        public int storedSeeds;
    }
}
