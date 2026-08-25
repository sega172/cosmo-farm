using System.Collections;
using UnityEngine;

public class Plot : MonoBehaviour
{
    public enum PlotState { Empty, Growing, Ready }

    [SerializeField] private GameObject _plantPrefab;
    [SerializeField] private Transform _plantSpawnPoint;
    [SerializeField] private float _growthDuration = 10f;

    private PlotState _state = PlotState.Empty;
    private GameObject _currentPlant;
    private float _growthStartTime;
    private Coroutine _growthCoroutine;

    private void OnMouseDown()
    {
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
            PlotTooltip.Instance?.Show(GetStatusText());
    }

    private void OnMouseExit()
    {
        PlotTooltip.Instance?.Hide();
    }

    private void PlantCrop()
    {
        _state = PlotState.Growing;
        _growthStartTime = Time.time;

        Transform spawnPoint = _plantSpawnPoint != null ? _plantSpawnPoint : transform;
        _currentPlant = Instantiate(_plantPrefab, spawnPoint.position, Quaternion.identity, transform);

        if (_growthCoroutine != null) StopCoroutine(_growthCoroutine);
        _growthCoroutine = StartCoroutine(GrowthRoutine());
    }

    private void Harvest()
    {
        _state = PlotState.Empty;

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
        yield return new WaitForSeconds(_growthDuration);
        _state = PlotState.Ready;
        _currentPlant?.GetComponent<PlantVisual>()?.SetReady();
    }

    private string GetStatusText()
    {
        return _state switch
        {
            PlotState.Empty   => "Пусто",
            PlotState.Growing => $"Растёт: {Mathf.CeilToInt(_growthDuration - (Time.time - _growthStartTime))} сек",
            PlotState.Ready   => "✓ Готово к сбору!",
            _                 => string.Empty
        };
    }
}
