using System;
using System.Collections.Generic;
using UnityEngine;

public class EnergyManager : MonoBehaviour
{
    public event Action<float, float, float, float> OnEnergyChanged;

    public static EnergyManager Instance { get; private set; }

    [SerializeField] private float _baseCapacity = 100f;
    [SerializeField] private float _startingEnergy = 250f;

    private float _currentEnergy;
    private float _maxEnergy;
    private List<IEnergyProducer> _producers = new List<IEnergyProducer>();
    private List<IEnergyConsumer> _consumers = new List<IEnergyConsumer>();
    private List<IEnergyStorage> _storages = new List<IEnergyStorage>();
    private bool _hasEnergyNet = true;

    public float CurrentEnergy => _currentEnergy;
    public float MaxEnergy => _maxEnergy;
    public float ProductionRate { get; private set; }
    public float ConsumptionRate { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            UpdateMaxEnergy();
            _currentEnergy = Mathf.Clamp(_startingEnergy, 0f, _maxEnergy);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        CalculateRates();
        UpdateEnergyLevel();
    }

    public void RegisterProducer(IEnergyProducer producer)
    {
        if (!_producers.Contains(producer))
        {
            _producers.Add(producer);
        }
    }

    public void UnregisterProducer(IEnergyProducer producer)
    {
        if (_producers.Contains(producer))
        {
            _producers.Remove(producer);
        }
    }

    public void RegisterConsumer(IEnergyConsumer consumer)
    {
        if (!_consumers.Contains(consumer))
        {
            _consumers.Add(consumer);
            consumer.OnEnergyStateChanged(_hasEnergyNet);
        }
    }

    public void UnregisterConsumer(IEnergyConsumer consumer)
    {
        if (_consumers.Contains(consumer))
        {
            _consumers.Remove(consumer);
        }
    }

    public void RegisterStorage(IEnergyStorage storage)
    {
        if (!_storages.Contains(storage))
        {
            _storages.Add(storage);
            UpdateMaxEnergy();
        }
    }

    public void UnregisterStorage(IEnergyStorage storage)
    {
        if (_storages.Contains(storage))
        {
            _storages.Remove(storage);
            UpdateMaxEnergy();
        }
    }

    private void CalculateRates()
    {
        float totalProd = 0f;
        for (int i = 0; i < _producers.Count; i++)
        {
            if (_producers[i] != null && _producers[i].IsProducing)
            {
                totalProd += _producers[i].ProductionRate;
            }
        }
        ProductionRate = totalProd;

        float totalCons = 0f;
        for (int i = 0; i < _consumers.Count; i++)
        {
            if (_consumers[i] != null && _consumers[i].IsConsuming)
            {
                totalCons += _consumers[i].ConsumptionRate;
            }
        }
        ConsumptionRate = totalCons;
    }

    private void UpdateEnergyLevel()
    {
        float netChange = ProductionRate - ConsumptionRate;
        _currentEnergy = Mathf.Clamp(_currentEnergy + netChange * Time.deltaTime, 0f, _maxEnergy);

        bool hadEnergy = _hasEnergyNet;

        if (_currentEnergy <= 0f && netChange < 0f)
        {
            _hasEnergyNet = false;
        }
        else
        {
            _hasEnergyNet = true;
        }

        if (hadEnergy != _hasEnergyNet)
        {
            NotifyConsumers(_hasEnergyNet);
        }

        OnEnergyChanged?.Invoke(_currentEnergy, _maxEnergy, ProductionRate, ConsumptionRate);
    }

    private void UpdateMaxEnergy()
    {
        float totalCap = _baseCapacity;
        for (int i = 0; i < _storages.Count; i++)
        {
            if (_storages[i] != null)
            {
                totalCap += _storages[i].Capacity;
            }
        }
        _maxEnergy = totalCap;
        _currentEnergy = Mathf.Clamp(_currentEnergy, 0f, _maxEnergy);
    }

    private void NotifyConsumers(bool hasEnergy)
    {
        for (int i = 0; i < _consumers.Count; i++)
        {
            if (_consumers[i] != null)
            {
                _consumers[i].OnEnergyStateChanged(hasEnergy);
            }
        }
    }
}
