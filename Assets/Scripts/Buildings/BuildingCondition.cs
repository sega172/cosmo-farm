using System;
using System.Collections.Generic;
using UnityEngine;

public enum BuildingConditionState
{
    Operational,
    Damaged,
    Broken,
    Repairing
}

public class BuildingCondition : MonoBehaviour, IBuildingContextActionProvider, IBuildingStatePersistence
{
    private BuildingDurabilityConfig _config;
    private IBuildingDurabilityModifierProvider _modifierProvider;
    private BuildingConditionState _state = BuildingConditionState.Operational;
    private BuildingConditionState _stateBeforeRepair = BuildingConditionState.Damaged;
    private float _health = 1f;
    private float _checkTimer;
    private GameObject _stateIndicator;
    private Renderer _stateIndicatorRenderer;

    public BuildingConditionState State => _state;
    public float Health => _health;
    public bool NeedsRepair => _state == BuildingConditionState.Damaged || _state == BuildingConditionState.Broken;
    public bool CanOperate => _state == BuildingConditionState.Operational || _state == BuildingConditionState.Damaged;
    public float EfficiencyMultiplier => _state switch
    {
        BuildingConditionState.Operational => 1f,
        BuildingConditionState.Damaged => _config != null ? _config.DamagedEfficiencyMultiplier : 0.5f,
        _ => 0f
    };
    public float RepairDuration
    {
        get
        {
            if (_config == null) return 2f;
            IBuildingDurabilityModifierProvider modifierProvider = GetModifierProvider();
            float repairMultiplier = modifierProvider != null
                ? Mathf.Max(0.1f, modifierProvider.GetRepairDurationMultiplier(GetComponent<BuildingInstance>()))
                : 1f;
            return _config.RepairDuration * repairMultiplier;
        }
    }
    public string PersistenceKey => "condition";

    private void Start()
    {
        EnsureStateIndicator();
        UpdateStateIndicator();
    }

    private void Update()
    {
        if (_config == null || _state == BuildingConditionState.Broken || _state == BuildingConditionState.Repairing) return;

        _checkTimer -= Time.deltaTime;
        if (_checkTimer > 0f) return;

        PerformDamageCheck();
        ResetCheckTimer();
        SaveBuildingState();
    }

    private void OnDestroy()
    {
        if (_stateIndicator != null) Destroy(_stateIndicator);
    }

    public void Configure(BuildingDurabilityConfig config, IBuildingDurabilityModifierProvider modifierProvider = null)
    {
        _config = config;
        _modifierProvider = modifierProvider;
        if (_checkTimer <= 0f) ResetCheckTimer();
    }

    public void SetModifierProvider(IBuildingDurabilityModifierProvider modifierProvider)
    {
        _modifierProvider = modifierProvider;
    }

    public bool TryBeginRepair()
    {
        if (!NeedsRepair) return false;

        _stateBeforeRepair = _state;
        _state = BuildingConditionState.Repairing;
        UpdateStateIndicator();
        SaveBuildingState();
        return true;
    }

    public void CancelRepair()
    {
        if (_state != BuildingConditionState.Repairing) return;

        _state = _stateBeforeRepair;
        UpdateStateIndicator();
        SaveBuildingState();
    }

    public bool CompleteRepair()
    {
        if (_state != BuildingConditionState.Repairing) return false;

        _state = BuildingConditionState.Operational;
        _health = 1f;
        ResetCheckTimer();
        UpdateStateIndicator();
        SaveBuildingState();
        return true;
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;
        actions.Add(new BuildingContextAction($"СОСТОЯНИЕ: {GetStateName()}", null, false));
    }

    public string CaptureBuildingState()
    {
        BuildingConditionSaveState state = new BuildingConditionSaveState
        {
            state = (int)_state,
            stateBeforeRepair = (int)_stateBeforeRepair,
            health = _health,
            checkTimeRemaining = Mathf.Max(0f, _checkTimer)
        };
        return JsonUtility.ToJson(state);
    }

    public void RestoreBuildingState(string json)
    {
        if (string.IsNullOrEmpty(json)) return;

        BuildingConditionSaveState state = JsonUtility.FromJson<BuildingConditionSaveState>(json);
        _state = Enum.IsDefined(typeof(BuildingConditionState), state.state)
            ? (BuildingConditionState)state.state
            : BuildingConditionState.Operational;
        _stateBeforeRepair = Enum.IsDefined(typeof(BuildingConditionState), state.stateBeforeRepair)
            ? (BuildingConditionState)state.stateBeforeRepair
            : BuildingConditionState.Damaged;
        _health = Mathf.Clamp01(state.health);
        _checkTimer = Mathf.Max(0f, state.checkTimeRemaining);
        UpdateStateIndicator();
    }

    private void PerformDamageCheck()
    {
        float eventChance = EventManager.Instance != null
            ? EventManager.Instance.GetTotalEquipmentDamageChance()
            : 0f;
        IBuildingDurabilityModifierProvider modifierProvider = GetModifierProvider();
        float chanceMultiplier = modifierProvider != null
            ? Mathf.Max(0f, modifierProvider.GetBreakdownChanceMultiplier(GetComponent<BuildingInstance>()))
            : 1f;
        float chance = Mathf.Clamp01((_config.BaseBreakdownChance + eventChance) * chanceMultiplier);
        if (UnityEngine.Random.value > chance) return;

        if (_state == BuildingConditionState.Operational)
        {
            _state = BuildingConditionState.Damaged;
            _health = 0.5f;
        }
        else if (_state == BuildingConditionState.Damaged)
        {
            _state = BuildingConditionState.Broken;
            _health = 0f;
        }

        UpdateStateIndicator();
    }

    private void ResetCheckTimer()
    {
        if (_config == null)
        {
            _checkTimer = 0f;
            return;
        }

        IBuildingDurabilityModifierProvider modifierProvider = GetModifierProvider();
        float intervalMultiplier = modifierProvider != null
            ? Mathf.Max(0.1f, modifierProvider.GetCheckIntervalMultiplier(GetComponent<BuildingInstance>()))
            : 1f;
        _checkTimer = _config.CheckInterval * intervalMultiplier;
    }

    private void EnsureStateIndicator()
    {
        if (_stateIndicator != null) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        Bounds bounds = new Bounds(transform.position, Vector3.one);
        bool hasBounds = false;
        Material sharedMaterial = null;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!hasBounds)
            {
                bounds = renderers[i].bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            if (sharedMaterial == null) sharedMaterial = renderers[i].sharedMaterial;
        }

        _stateIndicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _stateIndicator.name = "ConditionIndicator";
        _stateIndicator.layer = gameObject.layer;
        Collider indicatorCollider = _stateIndicator.GetComponent<Collider>();
        if (indicatorCollider != null) indicatorCollider.enabled = false;
        _stateIndicator.transform.SetParent(transform, true);
        Vector3 worldPosition = hasBounds
            ? new Vector3(bounds.center.x, bounds.max.y + 0.7f, bounds.center.z)
            : transform.position + Vector3.up * 2f;
        _stateIndicator.transform.position = worldPosition;
        Vector3 scale = transform.lossyScale;
        _stateIndicator.transform.localScale = new Vector3(
            0.65f / Mathf.Max(0.01f, Mathf.Abs(scale.x)),
            0.65f / Mathf.Max(0.01f, Mathf.Abs(scale.y)),
            0.65f / Mathf.Max(0.01f, Mathf.Abs(scale.z)));
        _stateIndicatorRenderer = _stateIndicator.GetComponent<Renderer>();
        if (_stateIndicatorRenderer != null && sharedMaterial != null) _stateIndicatorRenderer.sharedMaterial = sharedMaterial;
    }

    private void UpdateStateIndicator()
    {
        EnsureStateIndicator();
        if (_stateIndicator == null) return;

        _stateIndicator.SetActive(_state != BuildingConditionState.Operational);
        if (_stateIndicatorRenderer == null) return;

        Color color = _state switch
        {
            BuildingConditionState.Damaged => new Color(1f, 0.65f, 0.1f, 1f),
            BuildingConditionState.Broken => new Color(0.9f, 0.12f, 0.1f, 1f),
            BuildingConditionState.Repairing => new Color(0.1f, 0.75f, 1f, 1f),
            _ => Color.white
        };
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        _stateIndicatorRenderer.SetPropertyBlock(block);
    }

    private void SaveBuildingState()
    {
        BuildingSystem.Instance?.SaveBuildings();
    }

    private IBuildingDurabilityModifierProvider GetModifierProvider()
    {
        return _modifierProvider ?? TechnologyManager.Instance;
    }

    private string GetStateName()
    {
        return _state switch
        {
            BuildingConditionState.Operational => "ИСПРАВНО",
            BuildingConditionState.Damaged => "ПОВРЕЖДЕНО · ТРЕБУЕТ РЕМОНТА",
            BuildingConditionState.Broken => "СЛОМАНО · ТРЕБУЕТ РЕМОНТА",
            BuildingConditionState.Repairing => "РЕМОНТИРУЕТСЯ",
            _ => "НЕИЗВЕСТНО"
        };
    }

    [Serializable]
    private class BuildingConditionSaveState
    {
        public int state;
        public int stateBeforeRepair;
        public float health = 1f;
        public float checkTimeRemaining;
    }
}
