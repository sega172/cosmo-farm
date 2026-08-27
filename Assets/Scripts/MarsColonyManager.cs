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
    private float _basicFoodSupply;
    private float _developmentCap = 100f;

    public float Population => _population;
    public float FoodSupply => _foodSupply;
    public float DevelopmentPoints => _developmentPoints;
    public float BasicFoodSupply => _basicFoodSupply;
    public float DevelopmentCap => _developmentCap;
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

    public void OnCropsDelivered(string productId, int amount)
    {
        if (amount <= 0) return;

        TradeProductConfig config = TradeManager.Instance?.GetConfig(productId);
        if (config == null) return;

        bool isBasicFood = productId == "redis";
        bool canDevelop = isBasicFood || _basicFoodSupply > 0f;

        _foodSupply = Mathf.Clamp(_foodSupply + amount * config.FoodValue, 0f, 100f);
        if (isBasicFood)
        {
            _basicFoodSupply = Mathf.Clamp(_basicFoodSupply + amount * 20f, 0f, 100f);
        }

        if (canDevelop)
        {
            _developmentCap = Mathf.Max(_developmentCap, config.DevelopmentCap);
            if (_developmentPoints < _developmentCap)
            {
                _developmentPoints = Mathf.Min(_developmentCap, _developmentPoints + amount * config.DevelopmentValue);
            }
        }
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
        if (_developmentPoints < 1500f) return 5;
        return 6;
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
            6 => "Самодостаточная Цивилизация",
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
            5 => Mathf.Clamp01((_developmentPoints - 1000f) / 500f),
            6 => 1f,
            _ => 1f
        };
    }

    public string GetColonyStatusText()
    {
        if (_basicFoodSupply <= 0f)
        {
            return "<color=#FF3B30>Нет редиса — развитие остановлено</color>";
        }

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

    public string GetDevelopmentRequirementText()
    {
        if (_basicFoodSupply <= 0f) return "Требуется базовое снабжение: редис";
        if (_developmentCap < 300f) return "Для дальнейшего развития нужен картофель";
        if (_developmentCap < 600f) return "Для дальнейшего развития нужны томаты";
        if (_developmentCap < 1000f) return "Для дальнейшего развития нужна пшеница";
        if (_developmentCap < 1500f) return "Для дальнейшего развития нужна соя";
        return "Все потребности развития обеспечены";
    }

    private void SimulateColony()
    {
        // 1. Потребление еды населением
        if (_foodSupply > 0f)
        {
            float eventMult = EventManager.Instance != null ? EventManager.Instance.GetTotalFoodConsumptionMultiplier() : 1f;
            float consumptionRate = (_population / 100f) * 0.8f * eventMult * Time.deltaTime;
            _foodSupply = Mathf.Max(0f, _foodSupply - consumptionRate);
            float basicConsumptionRate = (_population / 100f) * 0.5f * Time.deltaTime;
            _basicFoodSupply = Mathf.Max(0f, _basicFoodSupply - basicConsumptionRate);
            _starvationTimer = 0f;

            // Рост населения при хорошем питании (> 50%)
            if (_foodSupply >= 50f && _basicFoodSupply > 0f)
            {
                float growthRate = (_population * 0.015f) * (_foodSupply / 100f) * Time.deltaTime;
                _population += growthRate;
            }

            // Пассивное развитие при процветании (> 70%)
            if (_foodSupply >= 70f && _basicFoodSupply > 0f && _developmentPoints < _developmentCap)
            {
                _developmentPoints = Mathf.Min(_developmentCap, _developmentPoints + 0.5f * Time.deltaTime);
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
            _basicFoodSupply = _defaultStartingFood;
            _developmentCap = 100f;

            PlayerPrefs.SetInt("Mars_Initialized", 1);
            SaveColonyData();
        }
        else
        {
            _population = PlayerPrefs.GetFloat("Mars_Population", _defaultStartingPopulation);
            _foodSupply = PlayerPrefs.GetFloat("Mars_FoodSupply", _defaultStartingFood);
            _developmentPoints = PlayerPrefs.GetFloat("Mars_DevelopmentPoints", 0f);
            _starvationTimer = PlayerPrefs.GetFloat("Mars_StarvationTimer", 0f);
            _basicFoodSupply = PlayerPrefs.GetFloat("Mars_BasicFoodSupply", _defaultStartingFood);
            _developmentCap = PlayerPrefs.GetFloat("Mars_DevelopmentCap", Mathf.Max(100f, _developmentPoints));
        }
    }

    private void SaveColonyData()
    {
        PlayerPrefs.SetFloat("Mars_Population", _population);
        PlayerPrefs.SetFloat("Mars_FoodSupply", _foodSupply);
        PlayerPrefs.SetFloat("Mars_DevelopmentPoints", _developmentPoints);
        PlayerPrefs.SetFloat("Mars_StarvationTimer", _starvationTimer);
        PlayerPrefs.SetFloat("Mars_BasicFoodSupply", _basicFoodSupply);
        PlayerPrefs.SetFloat("Mars_DevelopmentCap", _developmentCap);
    }
}
