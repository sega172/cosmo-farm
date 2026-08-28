using System;
using System.Collections.Generic;
using UnityEngine;

public class Processor : MonoBehaviour, IEnergyConsumer, IBuildingContextActionProvider,
    IBuildingStatePersistence, IBuildingLogisticsEndpoint
{
    [SerializeField] private ProcessorConfig _config;

    private readonly List<ProcessorQueueEntry> _queue = new List<ProcessorQueueEntry>();
    private BuildingCondition _condition;
    private bool _hasPower = true;
    private int _selectedRecipeIndex;
    private int _selectedBatchCount = 1;
    private float _processingProgress;
    private float _saveTimer;
    private bool _isDirty;

    public float ConsumptionRate
    {
        get
        {
            float technologyMultiplier = TechnologyManager.Instance != null
                ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.EnergyConsumption)
                : 1f;
            return _config != null ? _config.EnergyConsumptionRate * technologyMultiplier : 0f;
        }
    }
    public bool IsConsuming => isActiveAndEnabled && _queue.Count > 0
        && (_condition == null || _condition.CanOperate);
    public string PersistenceKey => "processor";
    public Vector3 LogisticsPosition => transform.position;
    public int QueueBatchCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _queue.Count; i++) count += Mathf.Max(0, _queue[i].batches);
            return count;
        }
    }
    public float CurrentProgressNormalized
    {
        get
        {
            ProcessingRecipeDefinition recipe = GetCurrentRecipe();
            return recipe != null ? Mathf.Clamp01(_processingProgress / recipe.ProcessingDuration) : 0f;
        }
    }

    private void OnEnable()
    {
        EnergyManager.Instance?.RegisterConsumer(this);
    }

    private void Start()
    {
        _condition = GetComponent<BuildingCondition>();
        EnergyManager.Instance?.RegisterConsumer(this);
    }

    private void Update()
    {
        if (_queue.Count > 0 && _hasPower && (_condition == null || _condition.CanOperate))
        {
            ProcessingRecipeDefinition recipe = GetCurrentRecipe();
            if (recipe == null)
            {
                _queue.RemoveAt(0);
                _processingProgress = 0f;
                MarkDirty();
            }
            else
            {
                float technologyMultiplier = TechnologyManager.Instance != null
                    ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.ProductionSpeed)
                    : 1f;
                float conditionMultiplier = _condition != null ? _condition.EfficiencyMultiplier : 1f;
                _processingProgress += Time.deltaTime * technologyMultiplier * conditionMultiplier;
                if (_processingProgress >= recipe.ProcessingDuration) CompleteCurrentBatch(recipe);
                else _isDirty = true;
            }
        }

        _saveTimer -= Time.deltaTime;
        if (_isDirty && _saveTimer <= 0f)
        {
            SaveBuildingState();
            _saveTimer = 1f;
        }
    }

    private void OnDisable()
    {
        EnergyManager.Instance?.UnregisterConsumer(this);
    }

    public void OnEnergyStateChanged(bool hasEnergy)
    {
        _hasPower = hasEnergy;
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;

        actions.Add(new BuildingContextAction(GetStatusLabel(), null, false));
        IReadOnlyList<ProcessingRecipeDefinition> recipes = _config != null ? _config.Recipes : null;
        if (recipes == null || recipes.Count == 0) return;

        _selectedRecipeIndex = Mathf.Clamp(_selectedRecipeIndex, 0, recipes.Count - 1);
        ProcessingRecipeDefinition selectedRecipe = recipes[_selectedRecipeIndex];
        actions.Add(new BuildingContextAction($"РЕЦЕПТ: {selectedRecipe.DisplayName}", CycleRecipe, true, false));
        actions.Add(new BuildingContextAction($"КОЛИЧЕСТВО: {_selectedBatchCount} · −", DecreaseSelectedBatchCount,
            _selectedBatchCount > 1, false));
        actions.Add(new BuildingContextAction("КОЛИЧЕСТВО · +", IncreaseSelectedBatchCount,
            _selectedBatchCount < CalculateMaxBatches(selectedRecipe), false));
        actions.Add(new BuildingContextAction("КОЛИЧЕСТВО · МАКС", SetMaximumBatchCount,
            CalculateMaxBatches(selectedRecipe) > 0, false));
        actions.Add(new BuildingContextAction($"ДОБАВИТЬ В ОЧЕРЕДЬ · {_selectedBatchCount}", QueueSelectedRecipe,
            CanQueue(selectedRecipe, _selectedBatchCount)));
    }

    public bool QueueRecipe(ProcessingRecipeDefinition recipe, int batches)
    {
        if (recipe == null || batches <= 0 || !CanQueue(recipe, batches)) return false;
        int inputAmount = recipe.InputAmount * batches;
        bool removed = recipe.InputType == ProcessingInputType.Crop
            ? LogisticsNetwork.TryConsumeAvailable(LogisticsResourceType.Crop, recipe.CropId, inputAmount)
            : LogisticsNetwork.TryConsumeAvailable(LogisticsResourceType.Seed, recipe.CropId, inputAmount);
        if (!removed) return false;

        _queue.Add(new ProcessorQueueEntry { recipeId = recipe.RecipeId, batches = batches });
        MarkDirty();
        SaveBuildingState();
        return true;
    }

    public bool CanAcceptResource(LogisticsResourceType resourceType, string resourceId)
    {
        if (_config == null) return false;
        for (int i = 0; i < _config.Recipes.Count; i++)
        {
            ProcessingRecipeDefinition recipe = _config.Recipes[i];
            if (recipe == null || recipe.CropId != resourceId) continue;
            if (resourceType == LogisticsResourceType.Crop && recipe.InputType == ProcessingInputType.Crop) return true;
            if (resourceType == LogisticsResourceType.Seed && recipe.InputType == ProcessingInputType.Seed) return true;
        }
        return false;
    }

    public bool CanProvideResource(LogisticsResourceType resourceType, string resourceId)
    {
        return resourceType == LogisticsResourceType.Biofuel && InventoryManager.Instance != null
            && InventoryManager.Instance.GetBiofuelCount() > 0;
    }

    public string CaptureBuildingState()
    {
        ProcessorSaveData data = new ProcessorSaveData
        {
            selectedRecipeIndex = _selectedRecipeIndex,
            selectedBatchCount = _selectedBatchCount,
            processingProgress = _processingProgress,
            queue = new List<ProcessorQueueEntry>(_queue)
        };
        return JsonUtility.ToJson(data);
    }

    public void RestoreBuildingState(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            ProcessorSaveData data = JsonUtility.FromJson<ProcessorSaveData>(json);
            if (data == null) return;
            _selectedRecipeIndex = Mathf.Max(0, data.selectedRecipeIndex);
            _selectedBatchCount = Mathf.Max(1, data.selectedBatchCount);
            _processingProgress = Mathf.Max(0f, data.processingProgress);
            _queue.Clear();
            if (data.queue != null)
            {
                for (int i = 0; i < data.queue.Count; i++)
                {
                    if (data.queue[i] != null && data.queue[i].batches > 0
                        && GetRecipe(data.queue[i].recipeId) != null) _queue.Add(data.queue[i]);
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Не удалось восстановить переработчик: {exception.Message}");
        }
        _isDirty = false;
    }

    private void CompleteCurrentBatch(ProcessingRecipeDefinition recipe)
    {
        _processingProgress = Mathf.Max(0f, _processingProgress - recipe.ProcessingDuration);
        InventoryManager.Instance?.AddBiofuel(recipe.BiofuelOutput);
        ProcessorQueueEntry entry = _queue[0];
        entry.batches--;
        if (entry.batches <= 0) _queue.RemoveAt(0);
        MarkDirty();
        SaveBuildingState();
    }

    private ProcessingRecipeDefinition GetCurrentRecipe()
    {
        return _queue.Count > 0 ? GetRecipe(_queue[0].recipeId) : null;
    }

    private ProcessingRecipeDefinition GetRecipe(string recipeId)
    {
        if (_config == null) return null;
        for (int i = 0; i < _config.Recipes.Count; i++)
        {
            ProcessingRecipeDefinition recipe = _config.Recipes[i];
            if (recipe != null && recipe.RecipeId == recipeId) return recipe;
        }
        return null;
    }

    private int CalculateMaxBatches(ProcessingRecipeDefinition recipe)
    {
        if (recipe == null || InventoryManager.Instance == null) return 0;
        int amount = recipe.InputType == ProcessingInputType.Crop
            ? LogisticsNetwork.GetConsumableAmount(LogisticsResourceType.Crop, recipe.CropId)
            : LogisticsNetwork.GetConsumableAmount(LogisticsResourceType.Seed, recipe.CropId);
        return amount / recipe.InputAmount;
    }

    private bool CanQueue(ProcessingRecipeDefinition recipe, int batches)
    {
        return InventoryManager.Instance != null && recipe != null && batches > 0
            && CalculateMaxBatches(recipe) >= batches;
    }

    private string GetStatusLabel()
    {
        if (_queue.Count == 0) return "ОЧЕРЕДЬ ПУСТА";
        ProcessingRecipeDefinition recipe = GetCurrentRecipe();
        if (recipe == null) return "ОШИБКА РЕЦЕПТА";
        string state = !_hasPower ? "НЕТ ЭНЕРГИИ" : $"{CurrentProgressNormalized * 100f:F0}%";
        return $"{recipe.DisplayName} · {state} · В ОЧЕРЕДИ {QueueBatchCount}";
    }

    private void CycleRecipe()
    {
        if (_config == null || _config.Recipes.Count == 0) return;
        _selectedRecipeIndex = (_selectedRecipeIndex + 1) % _config.Recipes.Count;
        _selectedBatchCount = 1;
    }

    private void DecreaseSelectedBatchCount()
    {
        _selectedBatchCount = Mathf.Max(1, _selectedBatchCount - 1);
    }

    private void IncreaseSelectedBatchCount()
    {
        ProcessingRecipeDefinition recipe = _config.Recipes[_selectedRecipeIndex];
        _selectedBatchCount = Mathf.Min(Mathf.Max(1, CalculateMaxBatches(recipe)), _selectedBatchCount + 1);
    }

    private void SetMaximumBatchCount()
    {
        ProcessingRecipeDefinition recipe = _config.Recipes[_selectedRecipeIndex];
        _selectedBatchCount = Mathf.Max(1, CalculateMaxBatches(recipe));
    }

    private void QueueSelectedRecipe()
    {
        ProcessingRecipeDefinition recipe = _config.Recipes[_selectedRecipeIndex];
        if (QueueRecipe(recipe, _selectedBatchCount)) _selectedBatchCount = 1;
    }

    private void MarkDirty()
    {
        _isDirty = true;
    }

    private void SaveBuildingState()
    {
        if (!_isDirty || GetComponent<BuildingInstance>() == null) return;
        BuildingSystem.Instance?.SaveBuildings();
        _isDirty = false;
    }

    [Serializable]
    private class ProcessorQueueEntry
    {
        public string recipeId;
        public int batches;
    }

    [Serializable]
    private class ProcessorSaveData
    {
        public int selectedRecipeIndex;
        public int selectedBatchCount = 1;
        public float processingProgress;
        public List<ProcessorQueueEntry> queue = new List<ProcessorQueueEntry>();
    }
}
