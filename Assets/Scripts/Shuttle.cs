using System.Collections;
using DG.Tweening;
using UnityEngine;

public class Shuttle : MonoBehaviour
{
    public enum ShuttleState { Docked, InFlight }

    public static Shuttle Instance { get; private set; }

    [SerializeField] private Transform door;
    [SerializeField] private Vector3 doorOpenedEuler;
    [SerializeField] private Vector3 doorClosedEuler;
    [SerializeField] private Transform plasma;
    [SerializeField] private float plasmaEnabledZ = 2.5f;
    [SerializeField] private float _flightDuration = 10f;

    private ShuttleState _state = ShuttleState.Docked;
    private Vector3 _dockedPosition;
    private Quaternion _dockedRotation;
    private TradeFlightOrder _currentOrder;
    private float _flightRemainingTime;
    private Sequence _animationSequence;

    public ShuttleState State => _state;
    public float FlightRemainingTime => _flightRemainingTime;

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

        if (_state == ShuttleState.InFlight)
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
        if (_state != ShuttleState.Docked) return;

        _currentOrder = order;
        _state = ShuttleState.InFlight;
        TradeUI.Instance?.Close();
        StartCoroutine(FlightRoutine());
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
        else
        {
            return $"<b>Шаттл в рейсе на Марс</b>\nВозвращение через {Mathf.CeilToInt(_flightRemainingTime)} сек.";
        }
    }
}
