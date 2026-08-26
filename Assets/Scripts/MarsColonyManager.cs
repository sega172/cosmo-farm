using System;
using UnityEngine;

public class MarsColonyManager : MonoBehaviour
{
    public event Action OnColonyDataChanged;

    public static MarsColonyManager Instance { get; private set; }

    [SerializeField] private float _defaultStartingPopulation = 100f;
    [SerializeField] private float _defaultStartingFood = 50f;
    [SerializeField] private float _starvationThresholdTime = 15f;

    private float _population;
    private float _foodSupply;
    private float _developmentPoints;
    private float _starvationTimer;

    public float Population => _population;
    public float FoodSupply => _foodSupply;
    public float DevelopmentPoints => _developmentPoints;
    public bool IsStarving => _foodSupply <= 0f && _starvationTimer >= _starvationThresholdTime;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            LoadColonyData();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        SimulateColony();
    }

    public void OnCropsDelivered(int amount)
    {
        if (amount <= 0) return;

        _foodSupply = Mathf.Clamp(_foodSupply + amount * 15f, 0f, 100f);
        _developmentPoints += amount * 25f;
        _starvationTimer = 0f;

        SaveColonyData();
        OnColonyDataChanged?.Invoke();
    }

    public float GetDemandMultiplier()
    {
        float levelMult = 1f + (GetLevel() - 1) * 0.5f;
        float popMult = Mathf.Max(0.5f, _population / 100f);
        return levelMult * popMult;
    }

    public int GetLevel()
    {
        if (_developmentPoints < 100f) return 1;
        if (_developmentPoints < 300f) return 2;
        if (_developmentPoints < 600f) return 3;
        if (_developmentPoints < 1000f) return 4;
        return 5;
    }

    public string GetLevelTitle()
    {
        return GetLevel() switch
        {
            1 => "Аванпост",
            2 => "Поселение",
            3 => "Колония",
            4 => "Купольный Город",
            5 => "Марсианский Мегаполис",
            _ => "Колония"
        };
    }

    public float GetLevelProgressRatio()
    {
        int level = GetLevel();
        return level switch
        {
            1 => Mathf.Clamp01(_developmentPoints / 100f),
            2 => Mathf.Clamp01((_developmentPoints - 100f) / 200f),
            3 => Mathf.Clamp01((_developmentPoints - 300f) / 300f),
            4 => Mathf.Clamp01((_developmentPoints - 600f) / 400f),
            5 => 1f,
            _ => 1f
        };
    }

    public string GetColonyStatusText()
    {
        if (_foodSupply <= 0f)
        {
            return IsStarving ? "<color=#FF3B30>🔴 Кризис и деградация</color>" : "<color=#FF9500>🟡 Нехватка продовольствия</color>";
        }
        if (_foodSupply >= 70f)
        {
            return "<color=#34C759>🟢 Процветание и рост</color>";
        }
        return "<color=#FFD700>🟡 Стабильное состояние</color>";
    }

    private void SimulateColony()
    {
        // 1. Потребление еды населением
        if (_foodSupply > 0f)
        {
            float consumptionRate = (_population / 100f) * 0.8f * Time.deltaTime;
            _foodSupply = Mathf.Max(0f, _foodSupply - consumptionRate);
            _starvationTimer = 0f;

            // Рост населения при хорошем питании (> 50%)
            if (_foodSupply >= 50f)
            {
                float growthRate = (_population * 0.015f) * (_foodSupply / 100f) * Time.deltaTime;
                _population += growthRate;
            }

            // Пассивное развитие при процветании (> 70%)
            if (_foodSupply >= 70f)
            {
                _developmentPoints += 0.5f * Time.deltaTime;
            }
        }
        else
        {
            // Голод и деградация
            _starvationTimer += Time.deltaTime;
            if (_starvationTimer >= _starvationThresholdTime)
            {
                // Снижение развития при затяжном дефиците
                _developmentPoints = Mathf.Max(0f, _developmentPoints - 1.5f * Time.deltaTime);

                // Сокращение населения
                _population = Mathf.Max(20f, _population - 0.5f * Time.deltaTime);
            }
        }

        SaveColonyData();
        OnColonyDataChanged?.Invoke();
    }

    private void LoadColonyData()
    {
        if (!PlayerPrefs.HasKey("Mars_Initialized"))
        {
            _population = _defaultStartingPopulation;
            _foodSupply = _defaultStartingFood;
            _developmentPoints = 0f;
            _starvationTimer = 0f;

            PlayerPrefs.SetInt("Mars_Initialized", 1);
            SaveColonyData();
        }
        else
        {
            _population = PlayerPrefs.GetFloat("Mars_Population", _defaultStartingPopulation);
            _foodSupply = PlayerPrefs.GetFloat("Mars_FoodSupply", _defaultStartingFood);
            _developmentPoints = PlayerPrefs.GetFloat("Mars_DevelopmentPoints", 0f);
            _starvationTimer = PlayerPrefs.GetFloat("Mars_StarvationTimer", 0f);
        }
    }

    private void SaveColonyData()
    {
        PlayerPrefs.SetFloat("Mars_Population", _population);
        PlayerPrefs.SetFloat("Mars_FoodSupply", _foodSupply);
        PlayerPrefs.SetFloat("Mars_DevelopmentPoints", _developmentPoints);
        PlayerPrefs.SetFloat("Mars_StarvationTimer", _starvationTimer);
    }
}
