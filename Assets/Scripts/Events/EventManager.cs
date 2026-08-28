using System;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class ActiveEvent
{
    public GameEventSO Config;
    public float TimeRemaining;

    public ActiveEvent(GameEventSO config)
    {
        Config = config;
        TimeRemaining = config != null ? config.Duration : 10f;
    }
}

public class EventManager : MonoBehaviour
{
    public event Action<ActiveEvent> OnEventStarted;
    public event Action<ActiveEvent> OnEventEnded;
    public event Action OnEventsUpdated;

    public static EventManager Instance { get; private set; }

    [SerializeField] private List<GameEventSO> _possibleEvents = new List<GameEventSO>();
    [SerializeField] private float _minIntervalBetweenEvents = 90f;
    [SerializeField] private float _maxIntervalBetweenEvents = 150f;
    [SerializeField] private bool _autoTriggerEvents = true;

    private List<ActiveEvent> _activeEvents = new List<ActiveEvent>();
    private float _nextEventTimer;

    public IReadOnlyList<ActiveEvent> ActiveEvents => _activeEvents;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        ResetNextEventTimer();
    }

    private void Update()
    {
        UpdateActiveEvents();

        if (_autoTriggerEvents && _possibleEvents.Count > 0)
        {
            _nextEventTimer -= Time.deltaTime;
            if (_nextEventTimer <= 0f)
            {
                TriggerRandomEvent();
                ResetNextEventTimer();
            }
        }
    }

    public float GetTotalDemandMultiplier()
    {
        float mult = 1f;
        for (int i = 0; i < _activeEvents.Count; i++)
        {
            if (_activeEvents[i].Config != null)
            {
                mult *= _activeEvents[i].Config.DemandMultiplier;
            }
        }
        return mult;
    }

    public float GetTotalFoodConsumptionMultiplier()
    {
        float mult = 1f;
        for (int i = 0; i < _activeEvents.Count; i++)
        {
            if (_activeEvents[i].Config != null)
            {
                mult *= _activeEvents[i].Config.FoodConsumptionMultiplier;
            }
        }
        return mult;
    }

    public float GetTotalSolarEfficiencyMultiplier()
    {
        float mult = 1f;
        for (int i = 0; i < _activeEvents.Count; i++)
        {
            if (_activeEvents[i].Config != null)
            {
                mult *= _activeEvents[i].Config.SolarEfficiencyMultiplier;
            }
        }
        return mult;
    }

    public float GetTotalDustAccumulationMultiplier()
    {
        float mult = 1f;
        for (int i = 0; i < _activeEvents.Count; i++)
        {
            if (_activeEvents[i].Config != null)
            {
                mult *= _activeEvents[i].Config.DustAccumulationMultiplier;
            }
        }
        return mult;
    }

    public float GetTotalEquipmentDamageChance()
    {
        float chance = 0f;
        for (int i = 0; i < _activeEvents.Count; i++)
        {
            if (_activeEvents[i].Config != null)
            {
                chance += _activeEvents[i].Config.EquipmentDamageChance;
            }
        }
        return Mathf.Clamp01(chance);
    }

    public void TriggerEvent(GameEventSO config)
    {
        if (config == null) return;

        // Проверяем, не запущен ли уже этот тип события
        for (int i = 0; i < _activeEvents.Count; i++)
        {
            if (_activeEvents[i].Config != null && _activeEvents[i].Config.EventId == config.EventId)
            {
                _activeEvents[i].TimeRemaining = config.Duration;
                OnEventsUpdated?.Invoke();
                return;
            }
        }

        ActiveEvent newEvent = new ActiveEvent(config);
        _activeEvents.Add(newEvent);
        OnEventStarted?.Invoke(newEvent);
        OnEventsUpdated?.Invoke();
    }

    private void TriggerRandomEvent()
    {
        if (_possibleEvents.Count == 0) return;

        int randomIndex = UnityEngine.Random.Range(0, _possibleEvents.Count);
        GameEventSO selected = _possibleEvents[randomIndex];
        TriggerEvent(selected);
    }

    private void UpdateActiveEvents()
    {
        bool changed = false;
        for (int i = _activeEvents.Count - 1; i >= 0; i--)
        {
            _activeEvents[i].TimeRemaining -= Time.deltaTime;
            changed = true;

            if (_activeEvents[i].TimeRemaining <= 0f)
            {
                ActiveEvent ended = _activeEvents[i];
                _activeEvents.RemoveAt(i);
                OnEventEnded?.Invoke(ended);
            }
        }

        if (changed)
        {
            OnEventsUpdated?.Invoke();
        }
    }

    private void ResetNextEventTimer()
    {
        _nextEventTimer = UnityEngine.Random.Range(_minIntervalBetweenEvents, _maxIntervalBetweenEvents);
    }
}
