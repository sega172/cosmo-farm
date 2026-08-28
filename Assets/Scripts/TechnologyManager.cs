using System;
using System.Collections.Generic;
using UnityEngine;

public class TechnologyManager : MonoBehaviour, IBuildingDurabilityModifierProvider
{
    public event Action OnTechnologyChanged;

    [SerializeField] private List<TechnologyDefinition> _technologyDefinitions = new List<TechnologyDefinition>();
    [SerializeField] private float _saveInterval = 1f;
    [SerializeField] private float _uiUpdateInterval = 0.2f;

    private const string _pointsSaveKey = "Technology_Points";
    private const string _unlockedSaveKey = "Technology_Unlocked";

    private readonly List<ResearchStation> _researchStations = new List<ResearchStation>();
    private readonly HashSet<string> _unlockedTechnologyIds = new HashSet<string>();
    private float _technologyPoints;
    private float _saveTimer;
    private float _uiUpdateTimer;
    private bool _isDirty;

    public static TechnologyManager Instance { get; private set; }
    public float TechnologyPoints => _technologyPoints;
    public float CurrentResearchRate
    {
        get
        {
            float rate = 0f;
            for (int i = _researchStations.Count - 1; i >= 0; i--)
            {
                ResearchStation station = _researchStations[i];
                if (station == null)
                {
                    _researchStations.RemoveAt(i);
                    continue;
                }
                rate += station.CurrentResearchRate;
            }
            return rate;
        }
    }
    public IReadOnlyList<TechnologyDefinition> TechnologyDefinitions => _technologyDefinitions;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            LoadTechnologyProgress();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        float researchRate = CurrentResearchRate;
        if (researchRate > 0f)
        {
            _technologyPoints += researchRate * Time.deltaTime;
            _isDirty = true;
        }

        _saveTimer -= Time.deltaTime;
        if (_isDirty && _saveTimer <= 0f)
        {
            SaveTechnologyProgress();
            _saveTimer = Mathf.Max(0.1f, _saveInterval);
        }

        _uiUpdateTimer -= Time.deltaTime;
        if (_uiUpdateTimer <= 0f)
        {
            _uiUpdateTimer = Mathf.Max(0.05f, _uiUpdateInterval);
            OnTechnologyChanged?.Invoke();
        }
    }

    private void OnDisable()
    {
        SaveTechnologyProgress();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void RegisterResearchStation(ResearchStation station)
    {
        if (station == null || _researchStations.Contains(station)) return;
        _researchStations.Add(station);
        OnTechnologyChanged?.Invoke();
    }

    public void UnregisterResearchStation(ResearchStation station)
    {
        if (station == null || !_researchStations.Remove(station)) return;
        OnTechnologyChanged?.Invoke();
    }

    public void AddTechnologyPoints(float amount)
    {
        if (amount <= 0f) return;
        _technologyPoints += amount;
        _isDirty = true;
        OnTechnologyChanged?.Invoke();
    }

    public bool TryUnlockTechnology(string technologyId)
    {
        TechnologyDefinition definition = GetTechnologyDefinition(technologyId);
        if (definition == null || IsTechnologyUnlocked(technologyId) || _technologyPoints < definition.Cost) return false;

        _technologyPoints -= definition.Cost;
        _unlockedTechnologyIds.Add(technologyId);
        _isDirty = true;
        ApplyDurabilityProviderToBuildings();
        SaveTechnologyProgress();
        OnTechnologyChanged?.Invoke();
        return true;
    }

    public bool IsTechnologyUnlocked(string technologyId)
    {
        return !string.IsNullOrEmpty(technologyId) && _unlockedTechnologyIds.Contains(technologyId);
    }

    public float GetModifier(TechnologyModifierType modifierType)
    {
        float multiplier = 1f;
        for (int i = 0; i < _technologyDefinitions.Count; i++)
        {
            TechnologyDefinition definition = _technologyDefinitions[i];
            if (definition == null || !IsTechnologyUnlocked(definition.TechnologyId)) continue;

            IReadOnlyList<TechnologyModifier> modifiers = definition.Modifiers;
            for (int modifierIndex = 0; modifierIndex < modifiers.Count; modifierIndex++)
            {
                TechnologyModifier modifier = modifiers[modifierIndex];
                if (modifier != null && modifier.modifierType == modifierType)
                {
                    multiplier *= Mathf.Max(0f, modifier.multiplier);
                }
            }
        }
        return multiplier;
    }

    public float GetBreakdownChanceMultiplier(BuildingInstance building)
    {
        return GetModifier(TechnologyModifierType.BreakdownChance);
    }

    public float GetCheckIntervalMultiplier(BuildingInstance building)
    {
        return GetModifier(TechnologyModifierType.DurabilityCheckInterval);
    }

    public float GetRepairDurationMultiplier(BuildingInstance building)
    {
        return GetModifier(TechnologyModifierType.RepairDuration);
    }

    private TechnologyDefinition GetTechnologyDefinition(string technologyId)
    {
        for (int i = 0; i < _technologyDefinitions.Count; i++)
        {
            TechnologyDefinition definition = _technologyDefinitions[i];
            if (definition != null && definition.TechnologyId == technologyId) return definition;
        }
        return null;
    }

    private void LoadTechnologyProgress()
    {
        _technologyPoints = Mathf.Max(0f, PlayerPrefs.GetFloat(_pointsSaveKey, 0f));
        _unlockedTechnologyIds.Clear();
        string json = PlayerPrefs.GetString(_unlockedSaveKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                TechnologyUnlockSaveData data = JsonUtility.FromJson<TechnologyUnlockSaveData>(json);
                if (data != null && data.technologyIds != null)
                {
                    for (int i = 0; i < data.technologyIds.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(data.technologyIds[i])) _unlockedTechnologyIds.Add(data.technologyIds[i]);
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Не удалось прочитать сохранение технологий: {exception.Message}");
            }
        }
    }

    private void SaveTechnologyProgress()
    {
        if (GameSessionReset.IsSaveBlockedFor(this)) return;
        if (!_isDirty && PlayerPrefs.HasKey(_pointsSaveKey)) return;

        TechnologyUnlockSaveData data = new TechnologyUnlockSaveData();
        foreach (string technologyId in _unlockedTechnologyIds) data.technologyIds.Add(technologyId);
        PlayerPrefs.SetFloat(_pointsSaveKey, _technologyPoints);
        PlayerPrefs.SetString(_unlockedSaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        _isDirty = false;
    }

    private void ApplyDurabilityProviderToBuildings()
    {
        BuildingCondition[] conditions = FindObjectsByType<BuildingCondition>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < conditions.Length; i++) conditions[i].SetModifierProvider(this);
    }

    [Serializable]
    private class TechnologyUnlockSaveData
    {
        public List<string> technologyIds = new List<string>();
    }
}
