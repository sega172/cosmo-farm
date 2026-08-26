using System.Collections;
using UnityEngine;

public class Plot : MonoBehaviour, IEnergyConsumer
{
    public enum PlotState { Empty, Growing, Ready }

    [SerializeField] private PlotConfig _config;
    [SerializeField] private Transform _plantSpawnPoint;
    [SerializeField] private ProgressBar _progressBar;

    private PlotState _state = PlotState.Empty;
    private GameObject _currentPlant;
    private float _growthTimeElapsed;
    private Coroutine _growthCoroutine;
    private bool _hasPower = true;
    private string _lastHarvestInfo = string.Empty;

    public float ConsumptionRate => _config != null ? _config.EnergyConsumptionRate : 0f;
    public bool IsConsuming => _state == PlotState.Growing;

    private void OnEnable()
    {
        if (_state == PlotState.Growing && EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterConsumer(this);
        }
    }

    private void OnDisable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterConsumer(this);
        }
    }

    private void Start()
    {
        if (_progressBar != null)
        {
            _progressBar.SetColor(new Color(0.2f, 0.9f, 0.2f));
            _progressBar.SetVisible(false);
        }
    }

    private void OnMouseDown()
    {
        if (_config == null) return;

        switch (_state)
        {
            case PlotState.Empty:
                PlantCrop();
                break;
            case PlotState.Ready:
                Harvest();
                break;
        }
    }

    private void OnMouseEnter()
    {
        PlotTooltip.Instance?.Show(GetStatusText());
    }

    private void OnMouseOver()
    {
        if (_state == PlotState.Growing)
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

    private void PlantCrop()
    {
        if (_config == null || _config.PlantPrefab == null) return;

        // Проверяем наличие семян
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
    }

    private void Harvest()
    {
        _state = PlotState.Empty;

        // Расчет выпадения семян по AnimationCurve
        float sample = Random.value;
        float curveVal = _config.DropProbabilityCurve != null ? _config.DropProbabilityCurve.Evaluate(sample) : sample;
        curveVal = Mathf.Clamp01(curveVal);
        int seedsDropped = Mathf.RoundToInt(Mathf.Lerp(_config.MinSeeds, _config.MaxSeeds, curveVal));

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.AddCrops(_config.CropId, 1);
            InventoryManager.Instance.AddSeeds(_config.CropId, seedsDropped);
        }

        _lastHarvestInfo = $"+1 {_config.CropDisplayName}, +{seedsDropped} Семени";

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
    }

    private IEnumerator GrowthRoutine()
    {
        float targetDuration = _config != null ? _config.GrowthDuration : 10f;
        while (_growthTimeElapsed < targetDuration)
        {
            if (_hasPower)
            {
                _growthTimeElapsed += Time.deltaTime;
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

    private string GetStatusText()
    {
        float targetDuration = _config != null ? _config.GrowthDuration : 10f;
        return _state switch
        {
            PlotState.Empty   => !string.IsNullOrEmpty(_lastHarvestInfo) ? $"Пусто ({_lastHarvestInfo})" : "Пусто",
            PlotState.Growing => _hasPower
                ? $"Растёт: {Mathf.CeilToInt(targetDuration - _growthTimeElapsed)} сек"
                : "⚠️ Нет питания! Рост остановлен.",
            PlotState.Ready   => "✓ Готово к сбору!",
            _                 => string.Empty
        };
    }
}
