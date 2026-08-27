using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Plot : MonoBehaviour, IEnergyConsumer, IBuildingContextActionProvider, IBuildingStatePersistence
{
    public enum PlotState { Empty, Growing, Ready }

    [SerializeField] private PlotConfig _config;
    [SerializeField] private List<PlotConfig> _availableConfigs = new List<PlotConfig>();
    [SerializeField] private Transform _plantSpawnPoint;
    [SerializeField] private ProgressBar _progressBar;
    [SerializeField] private float _reconfigurationDuration = 4f;

    private PlotConfig _pendingConfig;
    private PlotState _state = PlotState.Empty;
    private GameObject _currentPlant;
    private float _growthTimeElapsed;
    private Coroutine _growthCoroutine;
    private bool _hasPower = true;
    private bool _isReconfiguring;
    private string _lastHarvestInfo = string.Empty;
    private BuildingCondition _condition;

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
        && InventoryManager.Instance != null
        && InventoryManager.Instance.GetSeedCount(_config.CropId) > 0;
    public bool HasPendingReconfiguration => _isReconfiguring && _pendingConfig != null;
    public string PendingCropDisplayName => _pendingConfig != null ? _pendingConfig.CropDisplayName : string.Empty;
    public float ReconfigurationDuration => Mathf.Max(0.5f, _reconfigurationDuration);
    public string PersistenceKey => "plot";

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

    private void OnMouseDown()
    {
        if (UIInputBlocker.IsPointerOverUI()) return;

        switch (_state)
        {
            case PlotState.Empty:
                TryPlant();
                break;
            case PlotState.Ready:
                TryHarvest();
                break;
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

    public bool RequestReconfiguration(PlotConfig config)
    {
        if (config == null || _state != PlotState.Empty || _isReconfiguring || config == _config) return false;

        _pendingConfig = config;
        _isReconfiguring = true;
        _lastHarvestInfo = string.Empty;
        SaveBuildingState();
        PlotTooltip.Instance?.Show($"Заказана перестройка под культуру: {config.CropDisplayName}");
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
            bool interactable = _state == PlotState.Empty && !_isReconfiguring && !isCurrent;
            string label = isPending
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
            isReconfiguring = _isReconfiguring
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
        ApplyPlotAppearance();
    }

    private void PlantCrop()
    {
        if (_config == null || _config.PlantPrefab == null || _isReconfiguring) return;

        if (InventoryManager.Instance != null && !InventoryManager.Instance.RemoveSeeds(_config.CropId, 1))
        {
            PlotTooltip.Instance?.Show("⚠️ Нет семян для посадки!");
            return;
        }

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

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.AddCrops(_config.CropId, _config.HarvestAmount);
            InventoryManager.Instance.AddSeeds(_config.CropId, seedsDropped);
        }

        _lastHarvestInfo = $"+{_config.HarvestAmount} {_config.CropDisplayName}, +{seedsDropped} семян";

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
                ? $"{_config.CropDisplayName}: пусто ({_lastHarvestInfo})"
                : $"{_config.CropDisplayName}: пусто",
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
    }
}
