using System.Collections;
using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using UnityEngine;

public class Shuttle : MonoBehaviour
{
    public enum ShuttleState { Docked, Loading, InFlight }

    public static Shuttle Instance { get; private set; }

    [SerializeField] private Transform door;
    [SerializeField] private Vector3 doorOpenedEuler;
    [SerializeField] private Vector3 doorClosedEuler;
    [SerializeField] private Transform plasma;
    [SerializeField] private float plasmaEnabledZ = 2.5f;
    [SerializeField] private float _flightDuration = 10f;
    [SerializeField] private Transform _logisticsPoint;

    private ShuttleState _state = ShuttleState.Docked;
    private Vector3 _dockedPosition;
    private Quaternion _dockedRotation;
    private TradeFlightOrder _currentOrder;
    private float _flightRemainingTime;
    private Sequence _animationSequence;
    private readonly Dictionary<string, int> _requiredCargo = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _loadedCargo = new Dictionary<string, int>();

    public ShuttleState State => _state;
    public float FlightRemainingTime => _flightRemainingTime;
    public Vector3 LogisticsPosition => _logisticsPoint != null ? _logisticsPoint.position : transform.position;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            _dockedPosition = transform.position;
            _dockedRotation = transform.rotation;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // Изначально люк открыт, двигатель выключен
        if (door != null) door.localEulerAngles = doorOpenedEuler;
        if (plasma != null) plasma.localScale = new Vector3(plasma.localScale.x, plasma.localScale.y, 0f);
    }

    private void OnMouseDown()
    {
        if (UIInputBlocker.IsPointerOverUI()) return;

        if (_state == ShuttleState.Docked)
        {
            TradeUI.Instance?.Open();
        }
        else if (_state == ShuttleState.Loading)
        {
            CancelLoading();
        }
        else
        {
            PlotTooltip.Instance?.Show(GetStatusText());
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

        if (_state == ShuttleState.InFlight || _state == ShuttleState.Loading)
        {
            PlotTooltip.Instance?.Show(GetStatusText());
        }
    }

    private void OnMouseExit()
    {
        PlotTooltip.Instance?.Hide();
    }

    public void LaunchFlight(TradeFlightOrder order)
    {
        if (_state != ShuttleState.Docked && _state != ShuttleState.Loading) return;

        _currentOrder = order;
        _state = ShuttleState.InFlight;
        TradeUI.Instance?.Close();
        StartCoroutine(FlightRoutine());
    }

    public bool BeginLoading(TradeFlightOrder order)
    {
        if (order == null || _state != ShuttleState.Docked) return false;

        _currentOrder = order;
        _requiredCargo.Clear();
        _loadedCargo.Clear();
        for (int i = 0; i < order.Lines.Count; i++)
        {
            TradeOrderLine line = order.Lines[i];
            if (line.DeliveredCrops <= 0) continue;
            _requiredCargo.TryGetValue(line.ProductId, out int current);
            _requiredCargo[line.ProductId] = current + line.DeliveredCrops;
        }

        _state = ShuttleState.Loading;
        TradeUI.Instance?.Close();
        if (GetRemainingCargoCount() == 0) LaunchFlight(order);
        return true;
    }

    public bool CanAcceptCargo(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (_state != ShuttleState.Loading || resourceType != LogisticsResourceType.Crop || amount <= 0) return false;
        _requiredCargo.TryGetValue(resourceId, out int required);
        _loadedCargo.TryGetValue(resourceId, out int loaded);
        return loaded + amount <= required;
    }

    public bool TryReceiveCargo(LogisticsResourceType resourceType, string resourceId, int amount)
    {
        if (!CanAcceptCargo(resourceType, resourceId, amount)) return false;
        _loadedCargo.TryGetValue(resourceId, out int loaded);
        _loadedCargo[resourceId] = loaded + amount;
        TradeManager.Instance?.NotifyStorageChanged();
        if (GetRemainingCargoCount() == 0) LaunchFlight(_currentOrder);
        return true;
    }

    public bool CancelLoading()
    {
        if (_state != ShuttleState.Loading || _currentOrder == null) return false;

        TradeFlightOrder cancelledOrder = _currentOrder;
        LogisticsResourceItem[] queuedResources = FindObjectsByType<LogisticsResourceItem>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < queuedResources.Length; i++)
        {
            if (queuedResources[i] != null && queuedResources[i].Destination == this)
            {
                queuedResources[i].SetDestination(null);
            }
        }

        int visualIndex = 0;
        foreach (KeyValuePair<string, int> pair in _loadedCargo)
        {
            for (int amountIndex = 0; amountIndex < pair.Value; amountIndex++)
            {
                int column = visualIndex % 3;
                int row = visualIndex / 3;
                Vector3 offset = new Vector3((column - 1) * 0.65f, 0.35f, row * 0.65f);
                LogisticsResourceItem.Spawn(LogisticsResourceType.Crop, pair.Key, 1,
                    LogisticsPosition + offset);
                visualIndex++;
            }
        }

        _state = ShuttleState.Docked;
        _currentOrder = null;
        _requiredCargo.Clear();
        _loadedCargo.Clear();
        TradeManager.Instance?.OnFlightCancelled(cancelledOrder);
        RobotManager.Instance?.NotifyTaskTargetsChanged();
        PlotTooltip.Instance?.Show("Рейс отменён. Груз выгружается и будет возвращён на склады.");
        return true;
    }

    private IEnumerator FlightRoutine()
    {
        // 1. Закрытие дверей
        if (door != null)
        {
            door.DOLocalRotate(doorClosedEuler, 0.5f).SetEase(Ease.InQuad);
        }
        yield return new WaitForSeconds(0.5f);

        // 2. Включение двигателя (плазмы)
        if (plasma != null)
        {
            plasma.DOScaleZ(plasmaEnabledZ, 1.2f).SetEase(Ease.InBounce);
        }
        yield return new WaitForSeconds(1.2f);

        // 3. Взлет и полет в космос
        Vector3 launchTarget = _dockedPosition + new Vector3(0f, 35f, -50f);
        transform.DOMove(launchTarget, 2.5f).SetEase(Ease.InCubic);
        yield return new WaitForSeconds(2.5f);

        // 4. Полет на Марс и пребывание там
        _flightRemainingTime = _flightDuration;
        while (_flightRemainingTime > 0f)
        {
            _flightRemainingTime -= Time.deltaTime;
            yield return null;
        }

        // 5. Возвращение и посадка
        transform.position = _dockedPosition + new Vector3(0f, 35f, -50f);
        transform.DOMove(_dockedPosition, 2.5f).SetEase(Ease.OutCubic);
        yield return new WaitForSeconds(2.5f);

        // 6. Выключение плазмы
        if (plasma != null)
        {
            plasma.DOScaleZ(0f, 1f).SetEase(Ease.InQuad);
        }
        yield return new WaitForSeconds(1f);

        // 7. Открытие дверей
        if (door != null)
        {
            door.DOLocalRotate(doorOpenedEuler, 1f, RotateMode.Fast).SetEase(Ease.OutBounce);
        }
        yield return new WaitForSeconds(1f);

        // 8. Передача доставленных денег и семян
        TradeManager.Instance?.OnFlightCompleted(_currentOrder);
        _state = ShuttleState.Docked;

        PlotTooltip.Instance?.Show($"🚀 Рейс завершен!\nДоставлено: <color=#FFD700>+{_currentOrder.TotalRewardMoney} 💰</color>, <color=#FFCC00>+{_currentOrder.TotalDeliveredSeeds} семян</color>");
    }

    private string GetStatusText()
    {
        if (_state == ShuttleState.Docked)
        {
            return "<b>Торговый Шаттл</b>\nНажмите для торговли с Марсом";
        }
        if (_state == ShuttleState.Loading)
        {
            return GetLoadingStatusText();
        }
        else
        {
            return $"<b>Шаттл в рейсе на Марс</b>\nВозвращение через {Mathf.CeilToInt(_flightRemainingTime)} сек.";
        }
    }

    private int GetRemainingCargoCount()
    {
        int remaining = 0;
        foreach (KeyValuePair<string, int> pair in _requiredCargo)
        {
            _loadedCargo.TryGetValue(pair.Key, out int loaded);
            remaining += Mathf.Max(0, pair.Value - loaded);
        }
        return remaining;
    }

    private string GetLoadingStatusText()
    {
        StringBuilder status = new StringBuilder("<b>Шаттл загружается</b>");
        foreach (KeyValuePair<string, int> pair in _requiredCargo)
        {
            _loadedCargo.TryGetValue(pair.Key, out int loaded);
            TradeProductConfig config = TradeManager.Instance?.GetConfig(pair.Key);
            string displayName = config != null ? config.DisplayName : pair.Key;
            status.Append($"\n{displayName}: {loaded}/{pair.Value} · осталось {Mathf.Max(0, pair.Value - loaded)}");
        }
        status.Append("\n<color=#FF9F0A>Нажмите на шаттл, чтобы отменить рейс</color>");
        return status.ToString();
    }
}
