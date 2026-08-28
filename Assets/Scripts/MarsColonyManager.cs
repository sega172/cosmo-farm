using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class MarsColonyManager : MonoBehaviour
{
    public event Action OnColonyDataChanged;
    public event Action<int> OnAdventurersArrived;

    [SerializeField] private int _defaultStartingPopulation = 75;
    [SerializeField] private float _defaultStartingFood = 85f;
    [SerializeField] private float _nutritionPerPersonPerMinute = 1f;
    [SerializeField] private float _targetNutritionStockMinutes = 4f;
    [SerializeField] private float _simulationTickInterval = 1f;
    [SerializeField] private float _starvationDeathTime = 60f;
    [SerializeField] private float _minLifetimeMinutes = 50f;
    [SerializeField] private float _maxLifetimeMinutes = 80f;
    [SerializeField] private float _adultAgeMinutes = 3f;
    [SerializeField] private float _birthsPerSatisfiedAdultPerMinute = 0.005f;
    [SerializeField] private float _developmentPointsPerSecond = 0.2f;
    [SerializeField] private float _developmentLossPerSecond = 0.15f;
    [SerializeField] private float _minAdventurerInterval = 150f;
    [SerializeField] private float _maxAdventurerInterval = 210f;
    [SerializeField] private int _minAdventurerGroupSize = 3;
    [SerializeField] private int _maxAdventurerGroupSize = 7;
    [SerializeField] private float _saveInterval = 10f;

    private const string SaveKey = "Mars_ColonySimulationV2";
    private readonly List<ColonistData> _colonists = new List<ColonistData>();
    private readonly List<NutritionStockData> _nutritionStocks = new List<NutritionStockData>();
    private float _developmentPoints;
    private float _developmentCap = 100f;
    private float _birthProgress;
    private float _simulationAccumulator;
    private float _saveTimer;
    private float _nextAdventurerTimer;
    private int _feedingCursor;
    private int _deathsFromHunger;
    private int _deathsFromOldAge;
    private int _totalBirths;
    private string _lastEventText = string.Empty;

    public static MarsColonyManager Instance { get; private set; }
    public float Population => _colonists.Count;
    public float FoodSupply => Mathf.Clamp01(GetFoodMinutesRemaining() / Mathf.Max(0.1f,
        _targetNutritionStockMinutes)) * 100f;
    public float DevelopmentPoints => _developmentPoints;
    public float BasicFoodSupply => GetNutritionSaturation("redis") * 100f;
    public float DevelopmentCap => _developmentCap;
    public bool IsStarving => HungryColonistCount > 0;
    public int HungryColonistCount
    {
        get
        {
            int count = 0;
            float warningTime = Mathf.Max(1f, _starvationDeathTime * 0.5f);
            for (int i = 0; i < _colonists.Count; i++)
            {
                if (_colonists[i].hungerSeconds >= warningTime) count++;
            }
            return count;
        }
    }
    public int DeathsFromHunger => _deathsFromHunger;
    public int DeathsFromOldAge => _deathsFromOldAge;
    public int TotalBirths => _totalBirths;
    public float BirthProgressRatio => Mathf.Clamp01(_birthProgress);
    public int SatisfiedAdultCount
    {
        get
        {
            int count = 0;
            float adultAge = Mathf.Max(0f, _adultAgeMinutes) * 60f;
            for (int i = 0; i < _colonists.Count; i++)
            {
                ColonistData colonist = _colonists[i];
                if (colonist.hungerSeconds <= 0.0001f && colonist.ageSeconds >= adultAge) count++;
            }
            return count;
        }
    }
    public float MinutesUntilNextOldAgeDeath
    {
        get
        {
            if (_colonists.Count == 0) return 0f;
            float secondsRemaining = float.MaxValue;
            for (int i = 0; i < _colonists.Count; i++)
            {
                ColonistData colonist = _colonists[i];
                secondsRemaining = Mathf.Min(secondsRemaining,
                    Mathf.Max(0f, colonist.maxAgeSeconds - colonist.ageSeconds));
            }
            return secondsRemaining / 60f;
        }
    }
    public float SecondsUntilAdventurers => Mathf.Max(0f, _nextAdventurerTimer);
    public string LastEventText => _lastEventText;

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
        float tickInterval = Mathf.Max(0.1f, _simulationTickInterval);
        _simulationAccumulator += Time.deltaTime;
        int processedTicks = 0;
        while (_simulationAccumulator >= tickInterval && processedTicks < 10)
        {
            _simulationAccumulator -= tickInterval;
            SimulateColony(tickInterval);
            processedTicks++;
        }
        if (processedTicks >= 10) _simulationAccumulator = 0f;

        _nextAdventurerTimer -= Time.deltaTime;
        if (_nextAdventurerTimer <= 0f) TriggerAdventurerArrival();

        _saveTimer += Time.deltaTime;
        if (_saveTimer >= Mathf.Max(1f, _saveInterval))
        {
            _saveTimer = 0f;
            SaveColonyData();
        }
    }

    private void OnDisable()
    {
        if (Application.isPlaying && Instance == this) SaveColonyData();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void OnCropsDelivered(string productId, int amount)
    {
        if (amount <= 0) return;
        TradeProductConfig config = TradeManager.Instance?.GetConfig(productId);
        if (config == null) return;

        AddNutrition(productId, amount * config.NutritionValue);
        _developmentCap = Mathf.Max(_developmentCap, config.DevelopmentCap);
        if (_developmentPoints < _developmentCap)
        {
            _developmentPoints = Mathf.Min(_developmentCap,
                _developmentPoints + amount * config.DevelopmentValue);
        }

        SaveColonyData();
        OnColonyDataChanged?.Invoke();
    }

    public void AddAdventurers(int amount)
    {
        if (amount <= 0) return;
        AddColonists(amount, false);
        _lastEventText = $"Прилет новых авантюристов: +{amount} чел.";
        _nextAdventurerTimer = GetNextAdventurerInterval();
        SaveColonyData();
        OnAdventurersArrived?.Invoke(amount);
        OnColonyDataChanged?.Invoke();
    }

    public float GetNutritionStock(string productId)
    {
        NutritionStockData stock = FindNutritionStock(productId);
        return stock != null ? Mathf.Max(0f, stock.nutrition) : 0f;
    }

    public float GetNutritionTarget(string productId)
    {
        float eventMultiplier = EventManager.Instance != null
            ? EventManager.Instance.GetTotalDemandMultiplier()
            : 1f;
        return Mathf.Max(1f, _colonists.Count * Mathf.Max(0.01f, _nutritionPerPersonPerMinute)
            * Mathf.Max(0.1f, _targetNutritionStockMinutes) * eventMultiplier);
    }

    public float GetNutritionSaturation(string productId, float additionalNutrition = 0f)
    {
        return Mathf.Max(0f, GetNutritionStock(productId) + Mathf.Max(0f, additionalNutrition))
            / GetNutritionTarget(productId);
    }

    public float GetFoodMinutesRemaining()
    {
        if (_colonists.Count == 0) return 0f;
        return GetTotalNutrition() / (_colonists.Count * Mathf.Max(0.01f, _nutritionPerPersonPerMinute));
    }

    public float GetDemandMultiplier()
    {
        return Mathf.Max(0.25f, _colonists.Count / 100f);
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
        if (_colonists.Count == 0) return "<color=#FF3B30>Колония вымерла</color>";
        if (HungryColonistCount > 0)
        {
            return $"<color=#FF3B30>Голодают: {HungryColonistCount} чел.</color>";
        }
        if (GetFoodMinutesRemaining() < 1f)
        {
            return "<color=#FF9500>Запас питания меньше минуты</color>";
        }
        if (GetFoodMinutesRemaining() >= _targetNutritionStockMinutes)
        {
            return "<color=#34C759>Потребности жителей обеспечены</color>";
        }
        return "<color=#FFD700>Рацион обеспечен частично</color>";
    }

    public string GetDevelopmentRequirementText()
    {
        if (_developmentCap < 300f) return "Для дальнейшего развития нужен картофель";
        if (_developmentCap < 600f) return "Для дальнейшего развития нужны томаты";
        if (_developmentCap < 1000f) return "Для дальнейшего развития нужна пшеница";
        if (_developmentCap < 1500f) return "Для дальнейшего развития нужна соя";
        return "Все потребности развития обеспечены";
    }

    public string GetNutritionSummaryText()
    {
        if (TradeManager.Instance == null) return "Нет данных о культурах";
        List<TradeProductConfig> configs = TradeManager.Instance.GetAllConfigs();
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < configs.Count; i++)
        {
            TradeProductConfig config = configs[i];
            if (config == null) continue;
            if (builder.Length > 0) builder.Append("  ·  ");
            builder.Append(config.DisplayName);
            builder.Append(' ');
            builder.Append(Mathf.RoundToInt(GetNutritionSaturation(config.ProductId) * 100f));
            builder.Append('%');
        }
        return builder.ToString();
    }

    private void SimulateColony(float elapsedSeconds)
    {
        if (_colonists.Count == 0)
        {
            OnColonyDataChanged?.Invoke();
            return;
        }

        float eventMultiplier = EventManager.Instance != null
            ? EventManager.Instance.GetTotalFoodConsumptionMultiplier()
            : 1f;
        float requiredPerPerson = Mathf.Max(0.001f, _nutritionPerPersonPerMinute)
            * eventMultiplier * elapsedSeconds / 60f;
        int populationBeforeTick = _colonists.Count;
        int fedCount = Mathf.Min(populationBeforeTick,
            Mathf.FloorToInt((GetTotalNutrition() + 0.0001f) / requiredPerPerson));
        ConsumeNutrition(fedCount * requiredPerPerson);

        float adultAge = Mathf.Max(0f, _adultAgeMinutes) * 60f;
        for (int i = 0; i < populationBeforeTick; i++)
        {
            ColonistData colonist = _colonists[i];
            colonist.ageSeconds += elapsedSeconds;
            int relativeIndex = (i - _feedingCursor + populationBeforeTick) % populationBeforeTick;
            if (relativeIndex < fedCount)
            {
                colonist.hungerSeconds = 0f;
            }
            else
            {
                colonist.hungerSeconds += elapsedSeconds;
            }
        }

        int satisfiedAdults = 0;
        int hungerDeathsThisTick = 0;
        int oldAgeDeathsThisTick = 0;
        for (int i = _colonists.Count - 1; i >= 0; i--)
        {
            ColonistData colonist = _colonists[i];
            if (colonist.hungerSeconds >= Mathf.Max(1f, _starvationDeathTime))
            {
                _colonists.RemoveAt(i);
                _deathsFromHunger++;
                hungerDeathsThisTick++;
            }
            else if (colonist.ageSeconds >= colonist.maxAgeSeconds)
            {
                _colonists.RemoveAt(i);
                _deathsFromOldAge++;
                oldAgeDeathsThisTick++;
            }
            else if (colonist.hungerSeconds <= 0.0001f && colonist.ageSeconds >= adultAge)
            {
                satisfiedAdults++;
            }
        }

        if (_colonists.Count > 0)
        {
            _feedingCursor = (_feedingCursor + Mathf.Max(1, fedCount)) % _colonists.Count;
        }
        else
        {
            _feedingCursor = 0;
        }

        int birthsThisTick = 0;
        if (satisfiedAdults >= 2)
        {
            _birthProgress += satisfiedAdults * Mathf.Max(0f, _birthsPerSatisfiedAdultPerMinute)
                * elapsedSeconds / 60f;
            birthsThisTick = Mathf.FloorToInt(_birthProgress);
            if (birthsThisTick > 0)
            {
                _birthProgress -= birthsThisTick;
                AddColonists(birthsThisTick, true);
                _totalBirths += birthsThisTick;
            }
        }

        UpdateDemographicEventText(birthsThisTick, oldAgeDeathsThisTick, hungerDeathsThisTick);

        if (fedCount == populationBeforeTick && _developmentPoints < _developmentCap)
        {
            _developmentPoints = Mathf.Min(_developmentCap, _developmentPoints
                + Mathf.Max(0f, _developmentPointsPerSecond) * elapsedSeconds);
        }
        else if (fedCount < populationBeforeTick)
        {
            _developmentPoints = Mathf.Max(0f, _developmentPoints
                - Mathf.Max(0f, _developmentLossPerSecond) * elapsedSeconds);
        }

        OnColonyDataChanged?.Invoke();
    }

    private void TriggerAdventurerArrival()
    {
        int minGroup = Mathf.Max(1, _minAdventurerGroupSize);
        int maxGroup = Mathf.Max(minGroup, _maxAdventurerGroupSize);
        int amount = UnityEngine.Random.Range(minGroup, maxGroup + 1);
        AddAdventurers(amount);
        GameEventSO eventConfig = Resources.Load<GameEventSO>("Events/MarsAdventurersArrived");
        if (eventConfig != null) EventManager.Instance?.TriggerEvent(eventConfig);
    }

    private void AddColonists(int amount, bool newborns)
    {
        for (int i = 0; i < amount; i++)
        {
            float lifetimeSeconds = UnityEngine.Random.Range(Mathf.Max(1f, _minLifetimeMinutes),
                Mathf.Max(_minLifetimeMinutes, _maxLifetimeMinutes)) * 60f;
            float ageSeconds = newborns ? 0f : UnityEngine.Random.Range(0.08f, 0.35f) * lifetimeSeconds;
            _colonists.Add(new ColonistData
            {
                ageSeconds = ageSeconds,
                maxAgeSeconds = lifetimeSeconds,
                hungerSeconds = 0f
            });
        }
    }

    private void AddNutrition(string productId, float nutrition)
    {
        if (string.IsNullOrEmpty(productId) || nutrition <= 0f) return;
        NutritionStockData stock = FindNutritionStock(productId);
        if (stock == null)
        {
            stock = new NutritionStockData { productId = productId };
            _nutritionStocks.Add(stock);
        }
        stock.nutrition += nutrition;
    }

    private void ConsumeNutrition(float nutrition)
    {
        float remaining = Mathf.Max(0f, nutrition);
        int safety = _nutritionStocks.Count;
        while (remaining > 0.0001f && safety-- > 0)
        {
            NutritionStockData bestStock = null;
            float bestSaturation = -1f;
            for (int i = 0; i < _nutritionStocks.Count; i++)
            {
                NutritionStockData stock = _nutritionStocks[i];
                if (stock == null || stock.nutrition <= 0f) continue;
                float saturation = stock.nutrition / GetNutritionTarget(stock.productId);
                if (saturation <= bestSaturation) continue;
                bestSaturation = saturation;
                bestStock = stock;
            }
            if (bestStock == null) break;
            float consumed = Mathf.Min(remaining, bestStock.nutrition);
            bestStock.nutrition -= consumed;
            remaining -= consumed;
        }
    }

    private float GetTotalNutrition()
    {
        float total = 0f;
        for (int i = 0; i < _nutritionStocks.Count; i++)
        {
            if (_nutritionStocks[i] != null) total += Mathf.Max(0f, _nutritionStocks[i].nutrition);
        }
        return total;
    }

    private float GetNextAdventurerInterval()
    {
        float minInterval = Mathf.Max(1f, _minAdventurerInterval);
        float maxInterval = Mathf.Max(minInterval, _maxAdventurerInterval);
        return UnityEngine.Random.Range(minInterval, maxInterval);
    }

    private void UpdateDemographicEventText(int births, int oldAgeDeaths, int hungerDeaths)
    {
        if (births <= 0 && oldAgeDeaths <= 0 && hungerDeaths <= 0) return;

        StringBuilder builder = new StringBuilder();
        if (births > 0) builder.Append($"Родилось: +{births} чел.");
        if (oldAgeDeaths > 0)
        {
            if (builder.Length > 0) builder.Append(" · ");
            builder.Append($"Умерло от старости: {oldAgeDeaths} чел.");
        }
        if (hungerDeaths > 0)
        {
            if (builder.Length > 0) builder.Append(" · ");
            builder.Append($"Умерло от голода: {hungerDeaths} чел.");
        }
        _lastEventText = builder.ToString();
    }

    private NutritionStockData FindNutritionStock(string productId)
    {
        for (int i = 0; i < _nutritionStocks.Count; i++)
        {
            NutritionStockData stock = _nutritionStocks[i];
            if (stock != null && stock.productId == productId) return stock;
        }
        return null;
    }

    private void LoadColonyData()
    {
        string json = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            ColonySaveData data = JsonUtility.FromJson<ColonySaveData>(json);
            if (data != null && data.version >= 2)
            {
                _colonists.Clear();
                _nutritionStocks.Clear();
                if (data.colonists != null) _colonists.AddRange(data.colonists);
                if (data.nutritionStocks != null) _nutritionStocks.AddRange(data.nutritionStocks);
                _developmentPoints = Mathf.Max(0f, data.developmentPoints);
                _developmentCap = Mathf.Max(100f, data.developmentCap);
                _birthProgress = Mathf.Max(0f, data.birthProgress);
                _nextAdventurerTimer = data.nextAdventurerTimer > 0f
                    ? data.nextAdventurerTimer
                    : GetNextAdventurerInterval();
                _feedingCursor = Mathf.Max(0, data.feedingCursor);
                _deathsFromHunger = Mathf.Max(0, data.deathsFromHunger);
                _deathsFromOldAge = Mathf.Max(0, data.deathsFromOldAge);
                _totalBirths = Mathf.Max(0, data.totalBirths);
                _lastEventText = data.lastEventText ?? string.Empty;
                ValidateLoadedData();
                return;
            }
        }

        int startingPopulation = Mathf.Max(0, Mathf.RoundToInt(PlayerPrefs.GetFloat("Mars_Population",
            _defaultStartingPopulation)));
        AddColonists(startingPopulation, false);
        float legacyFoodPercent = Mathf.Clamp(PlayerPrefs.GetFloat("Mars_FoodSupply", _defaultStartingFood),
            0f, 100f);
        AddNutrition("redis", GetNutritionTarget("redis") * legacyFoodPercent / 100f);
        _developmentPoints = PlayerPrefs.GetFloat("Mars_DevelopmentPoints", 0f);
        _developmentCap = PlayerPrefs.GetFloat("Mars_DevelopmentCap", Mathf.Max(100f, _developmentPoints));
        _nextAdventurerTimer = GetNextAdventurerInterval();
        SaveColonyData();
    }

    private void ValidateLoadedData()
    {
        for (int i = _colonists.Count - 1; i >= 0; i--)
        {
            ColonistData colonist = _colonists[i];
            if (colonist == null || colonist.maxAgeSeconds <= 0f)
            {
                _colonists.RemoveAt(i);
                continue;
            }
            colonist.ageSeconds = Mathf.Max(0f, colonist.ageSeconds);
            colonist.hungerSeconds = Mathf.Max(0f, colonist.hungerSeconds);
        }
        for (int i = _nutritionStocks.Count - 1; i >= 0; i--)
        {
            NutritionStockData stock = _nutritionStocks[i];
            if (stock == null || string.IsNullOrEmpty(stock.productId))
            {
                _nutritionStocks.RemoveAt(i);
                continue;
            }
            stock.nutrition = Mathf.Max(0f, stock.nutrition);
        }
        if (_colonists.Count > 0) _feedingCursor %= _colonists.Count;
        else _feedingCursor = 0;
    }

    private void SaveColonyData()
    {
        if (GameSessionReset.IsSaveBlockedFor(this)) return;

        ColonySaveData data = new ColonySaveData
        {
            version = 2,
            colonists = _colonists,
            nutritionStocks = _nutritionStocks,
            developmentPoints = _developmentPoints,
            developmentCap = _developmentCap,
            birthProgress = _birthProgress,
            nextAdventurerTimer = _nextAdventurerTimer,
            feedingCursor = _feedingCursor,
            deathsFromHunger = _deathsFromHunger,
            deathsFromOldAge = _deathsFromOldAge,
            totalBirths = _totalBirths,
            lastEventText = _lastEventText
        };
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.SetInt("Mars_Initialized", 1);
        PlayerPrefs.SetFloat("Mars_Population", Population);
        PlayerPrefs.SetFloat("Mars_FoodSupply", FoodSupply);
        PlayerPrefs.SetFloat("Mars_DevelopmentPoints", _developmentPoints);
        PlayerPrefs.SetFloat("Mars_BasicFoodSupply", BasicFoodSupply);
        PlayerPrefs.SetFloat("Mars_DevelopmentCap", _developmentCap);
        PlayerPrefs.Save();
    }

    [Serializable]
    private sealed class ColonistData
    {
        public float ageSeconds;
        public float maxAgeSeconds;
        public float hungerSeconds;
    }

    [Serializable]
    private sealed class NutritionStockData
    {
        public string productId;
        public float nutrition;
    }

    [Serializable]
    private sealed class ColonySaveData
    {
        public int version;
        public List<ColonistData> colonists;
        public List<NutritionStockData> nutritionStocks;
        public float developmentPoints;
        public float developmentCap;
        public float birthProgress;
        public float nextAdventurerTimer;
        public int feedingCursor;
        public int deathsFromHunger;
        public int deathsFromOldAge;
        public int totalBirths;
        public string lastEventText;
    }
}
