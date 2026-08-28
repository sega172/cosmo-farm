using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BuildingSystem : MonoBehaviour
{
    public static BuildingSystem Instance { get; private set; }

    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _platform;
    [SerializeField] private Canvas _canvas;
    [SerializeField] private List<BuildingDefinition> _buildingDefinitions = new List<BuildingDefinition>();
    [SerializeField] private PlatformExpansionConfig _platformExpansionConfig;
    [SerializeField] private float _cellSize = 10f;
    [SerializeField] private int _gridSize = 5;

    private const string _saveKey = "Buildings_Save";
    private const string _platformSaveKey = "PlatformExpansion_Save";
    private const int _saveVersion = 1;
    private const string _plotTypeId = "plot";
    private const string _solarPanelTypeId = "solar_panel";
    private const string _batteryTypeId = "battery";
    private const string _researchStationTypeId = "research_station";
    private const string _processorTypeId = "processor";
    private const string _biofuelGeneratorTypeId = "biofuel_generator";
    private const string _warehouseTypeId = "warehouse";
    private const string _chargingStationTypeId = "charging_station";

    private readonly Dictionary<Vector2Int, GameObject> _occupiedCells = new Dictionary<Vector2Int, GameObject>();
    private readonly Dictionary<Vector2Int, GameObject> _platformSegments = new Dictionary<Vector2Int, GameObject>();
    private readonly HashSet<Vector2Int> _unlockedSectors = new HashSet<Vector2Int>();
    private RectTransform _panelRect;
    private RectTransform _contentRoot;
    private RectTransform _contextMenuRect;
    private RectTransform _contextMenuContentRoot;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _placementHintText;
    private TextMeshProUGUI _contextMenuTitleText;
    private TMP_FontAsset _uiFont;
    private GameObject _preview;
    private BuildingDefinition _previewDefinition;
    private BuildingInstance _selectedBuilding;
    private Vector2Int _previewCell;
    private bool _previewValid;
    private BuildingCategory _selectedCategory;
    private Coroutine _panelAnimation;
    private bool _panelVisible;
    private bool _placementInputActive;
    private bool _pointerOverCancellationZone;
    private int _placementBlockingMask;
    private bool _isRestoring;
    private Vector2 _contextMenuPointerPosition;

    public int RegisteredBuildingCount => _occupiedCells.Count;
    public bool IsPlacing => _preview != null;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        if (_camera == null) _camera = Camera.main;
        _placementBlockingMask = LayerMask.GetMask("Default", "Buildings");
        RestoreOrInitializePlatform();
        RegisterSceneBuildings();
        RestoreOrInitializeBuildings();
    }

    private void Start()
    {
        BuildUI();
    }

    private void Update()
    {
        if (_placementInputActive && _preview != null)
        {
            Vector2 pointerPosition = Input.mousePosition;
            UpdatePlacement(pointerPosition);
            UpdateCancellationHint(pointerPosition);
            if (Input.GetMouseButtonUp(0)) EndPlacement(pointerPosition);
            return;
        }

        HandleContextMenuInput();
    }

    private void OnDisable()
    {
        CancelPlacement();
        HideContextMenu();
    }

    public void OpenBuildingPanel()
    {
        if (_panelRect == null) return;
        _selectedCategory = BuildingCategory.None;
        ShowCategories();
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.OpenPanel(_panelRect.gameObject, CloseBuildingPanel);
        }
        AnimatePanel(true);
    }

    public void CloseBuildingPanel()
    {
        CancelPlacement();
        AnimatePanel(false);
    }

    private void ClosePanelRequested()
    {
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.CloseActivePanel();
        }
        else
        {
            CloseBuildingPanel();
        }
    }

    public void ReturnToCategories()
    {
        CancelPlacement();
        _selectedCategory = BuildingCategory.None;
        ShowCategories();
    }

    public void BeginPlacement(BuildingDefinition definition, Vector2 pointerPosition)
    {
        if (definition == null || definition.Prefab == null) return;
        int constructionCost = GetConstructionCost(definition);
        if (InventoryManager.Instance == null || InventoryManager.Instance.GetMoney() < constructionCost)
        {
            PlotTooltip.Instance?.Show($"Недостаточно монет. Требуется: {constructionCost}");
            return;
        }

        CancelPlacement();
        _previewDefinition = definition;
        _preview = Instantiate(definition.Prefab);
        _preview.name = $"{definition.Prefab.name} Preview";
        SetPreviewMode(_preview, true);
        _placementInputActive = true;
        ShowCancellationState();
        UpdatePlacement(pointerPosition);
        UpdateCancellationHint(pointerPosition);
    }

    public void UpdatePlacement(Vector2 pointerPosition)
    {
        if (_preview == null || _camera == null || _platform == null) return;
        Ray ray = _camera.ScreenPointToRay(pointerPosition);
        Plane placementPlane = new Plane(Vector3.up, new Vector3(0f, _platform.position.y + 0.5f, 0f));
        if (!placementPlane.Raycast(ray, out float distance)) return;

        Vector3 worldPoint = ray.GetPoint(distance);
        _previewCell = WorldToCell(worldPoint);
        Vector3 snappedPosition = CellToWorld(_previewCell);
        _preview.transform.position = snappedPosition;
        _previewValid = IsCellInside(_previewCell) && IsCellFree(_previewCell, _preview);
        SetPreviewColor(_preview, _previewValid ? new Color(0.25f, 1f, 0.45f, 0.65f) : new Color(1f, 0.2f, 0.2f, 0.65f));
    }

    public void EndPlacement(Vector2 pointerPosition)
    {
        if (_preview == null) return;
        _placementInputActive = false;
        bool releasedOverPanel = RectTransformUtility.RectangleContainsScreenPoint(_panelRect, pointerPosition, _canvas != null ? _canvas.worldCamera : null);
        if (releasedOverPanel || !_previewValid)
        {
            CancelPlacement();
            ShowSelectedCategory();
            return;
        }

        if (_previewDefinition == null || InventoryManager.Instance == null
            || !InventoryManager.Instance.RemoveMoney(GetConstructionCost(_previewDefinition)))
        {
            CancelPlacement();
            ShowSelectedCategory();
            PlotTooltip.Instance?.Show("Строительство отменено: недостаточно монет.");
            return;
        }

        BuildingDefinition placedDefinition = _previewDefinition;
        GameObject placedBuilding = _preview;
        _preview = null;
        _previewDefinition = null;
        placedBuilding.name = placedBuilding.name.Replace(" Preview", string.Empty);
        SetPreviewMode(placedBuilding, false);
        RegisterBuilding(placedBuilding, _previewCell, placedDefinition.BuildingTypeId, null);
        SaveBuildings();
        ShowSelectedCategory();
    }

    public void RegisterSceneBuildings()
    {
        _occupiedCells.Clear();
        RegisterComponents(FindObjectsByType<Plot>(FindObjectsInactive.Include, FindObjectsSortMode.None), _plotTypeId);
        RegisterComponents(FindObjectsByType<SolarPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None), _solarPanelTypeId);
        RegisterComponents(FindObjectsByType<Battery>(FindObjectsInactive.Include, FindObjectsSortMode.None), _batteryTypeId);
        RegisterComponents(FindObjectsByType<ResearchStation>(FindObjectsInactive.Include, FindObjectsSortMode.None), _researchStationTypeId);
        RegisterComponents(FindObjectsByType<Processor>(FindObjectsInactive.Include, FindObjectsSortMode.None), _processorTypeId);
        RegisterComponents(FindObjectsByType<BiofuelGenerator>(FindObjectsInactive.Include, FindObjectsSortMode.None), _biofuelGeneratorTypeId);
        RegisterComponents(FindObjectsByType<Warehouse>(FindObjectsInactive.Include, FindObjectsSortMode.None), _warehouseTypeId);
        RegisterComponents(FindObjectsByType<RobotChargingStation>(FindObjectsInactive.Include, FindObjectsSortMode.None), _chargingStationTypeId);
    }

    public void SaveBuildings()
    {
        if (_isRestoring || GameSessionReset.IsSaveBlockedFor(this)) return;

        BuildingSaveCollection collection = new BuildingSaveCollection
        {
            version = _saveVersion
        };

        List<Vector2Int> staleCells = new List<Vector2Int>();
        foreach (KeyValuePair<Vector2Int, GameObject> pair in _occupiedCells)
        {
            if (pair.Value == null)
            {
                staleCells.Add(pair.Key);
                continue;
            }

            BuildingInstance instance = pair.Value.GetComponent<BuildingInstance>();
            if (instance == null) continue;

            BuildingSaveRecord record = new BuildingSaveRecord
            {
                persistentId = instance.PersistentId,
                buildingTypeId = instance.BuildingTypeId,
                cellX = pair.Key.x,
                cellY = pair.Key.y,
                rotationY = pair.Value.transform.eulerAngles.y
            };
            CaptureComponentStates(pair.Value, record);
            collection.buildings.Add(record);
        }

        for (int i = 0; i < staleCells.Count; i++) _occupiedCells.Remove(staleCells[i]);
        PlayerPrefs.SetString(_saveKey, JsonUtility.ToJson(collection));
        PlayerPrefs.Save();
    }

    public BuildingDefinition GetDefinition(string buildingTypeId)
    {
        for (int i = 0; i < _buildingDefinitions.Count; i++)
        {
            BuildingDefinition definition = _buildingDefinitions[i];
            if (definition != null && definition.BuildingTypeId == buildingTypeId) return definition;
        }
        return null;
    }

    public int GetConstructionCost(BuildingDefinition definition)
    {
        if (definition == null) return 0;
        float multiplier = TechnologyManager.Instance != null
            ? TechnologyManager.Instance.GetModifier(TechnologyModifierType.ConstructionCost)
            : 1f;
        return Mathf.Max(0, Mathf.RoundToInt(definition.ConstructionCost * multiplier));
    }

    public bool DemolishBuilding(BuildingInstance building)
    {
        if (building == null) return false;
        if (!_occupiedCells.TryGetValue(building.Cell, out GameObject registeredBuilding)
            || registeredBuilding != building.gameObject) return false;

        CancelRobotTasksForBuilding(building.gameObject);
        _occupiedCells.Remove(building.Cell);

        BuildingDefinition definition = building.Definition != null
            ? building.Definition
            : GetDefinition(building.BuildingTypeId);
        int refund = definition != null ? definition.DemolitionRefund : 0;
        if (refund > 0 && InventoryManager.Instance != null) InventoryManager.Instance.AddMoney(refund);

        HideContextMenu();
        Destroy(building.gameObject);
        SaveBuildings();
        return true;
    }

    public int GetNextSectorCost()
    {
        int purchasedSectorCount = Mathf.Max(0, _unlockedSectors.Count - 1);
        return _platformExpansionConfig != null
            ? _platformExpansionConfig.GetSectorCost(purchasedSectorCount)
            : 1500;
    }

    public bool TryPurchaseSector(Vector2Int sector)
    {
        if (_unlockedSectors.Contains(sector) || !HasUnlockedNeighbour(sector)) return false;
        if (InventoryManager.Instance == null || !InventoryManager.Instance.RemoveMoney(GetNextSectorCost())) return false;

        _unlockedSectors.Add(sector);
        CreatePlatformSegment(sector);
        SavePlatformSectors();
        HideContextMenu();
        return true;
    }

    private void RegisterComponents<T>(T[] components, string buildingTypeId) where T : Component
    {
        for (int i = 0; i < components.Length; i++)
        {
            Vector2Int cell = WorldToCell(components[i].transform.position);
            if (IsCellInside(cell)) RegisterBuilding(components[i].gameObject, cell, buildingTypeId, null);
        }
    }

    private void RestoreOrInitializeBuildings()
    {
        if (!PlayerPrefs.HasKey(_saveKey))
        {
            SaveBuildings();
            return;
        }

        string json = PlayerPrefs.GetString(_saveKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            SaveBuildings();
            return;
        }

        BuildingSaveCollection collection;
        try
        {
            collection = JsonUtility.FromJson<BuildingSaveCollection>(json);
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"Не удалось прочитать сохранение построек: {exception.Message}");
            return;
        }

        if (collection == null || collection.buildings == null)
        {
            Debug.LogWarning("Сохранение построек имеет неизвестный формат.");
            return;
        }

        if (collection.version > _saveVersion)
        {
            Debug.LogWarning($"Версия сохранения построек {collection.version} новее поддерживаемой версии {_saveVersion}.");
            return;
        }

        _isRestoring = true;
        Dictionary<Vector2Int, GameObject> sceneBuildings = new Dictionary<Vector2Int, GameObject>(_occupiedCells);
        _occupiedCells.Clear();

        for (int i = 0; i < collection.buildings.Count; i++)
        {
            BuildingSaveRecord record = collection.buildings[i];
            Vector2Int cell = new Vector2Int(record.cellX, record.cellY);
            if (!IsCellInside(cell) || _occupiedCells.ContainsKey(cell)) continue;

            GameObject prefab = GetPrefabForBuildingTypeId(record.buildingTypeId);
            if (prefab == null)
            {
                Debug.LogWarning($"Пропущена постройка неизвестного типа: {record.buildingTypeId}");
                continue;
            }

            sceneBuildings.TryGetValue(cell, out GameObject building);
            if (building != null && GetBuildingTypeId(building) != record.buildingTypeId)
            {
                Destroy(building);
                building = null;
            }
            sceneBuildings.Remove(cell);

            if (building == null)
            {
                building = Instantiate(prefab, CellToWorld(cell), Quaternion.Euler(0f, record.rotationY, 0f));
                building.name = prefab.name;
            }
            else
            {
                building.transform.position = CellToWorld(cell);
                building.transform.rotation = Quaternion.Euler(0f, record.rotationY, 0f);
            }

            RegisterBuilding(building, cell, record.buildingTypeId, record.persistentId);
            RestoreComponentStates(building, record);
        }

        foreach (KeyValuePair<Vector2Int, GameObject> pair in sceneBuildings)
        {
            if (pair.Value != null) Destroy(pair.Value);
        }

        _isRestoring = false;
        SaveBuildings();
    }

    private void RegisterBuilding(GameObject building, Vector2Int cell, string buildingTypeId, string persistentId)
    {
        if (building == null || string.IsNullOrEmpty(buildingTypeId)) return;

        int buildingsLayer = LayerMask.NameToLayer("Buildings");
        if (buildingsLayer >= 0) building.layer = buildingsLayer;

        BuildingInstance instance = building.GetComponent<BuildingInstance>();
        if (instance == null) instance = building.AddComponent<BuildingInstance>();
        BuildingDefinition definition = GetDefinition(buildingTypeId);
        instance.Configure(persistentId, definition, buildingTypeId, cell);
        BuildingCondition condition = building.GetComponent<BuildingCondition>();
        if (condition == null) condition = building.AddComponent<BuildingCondition>();
        condition.Configure(definition != null ? definition.DurabilityConfig : null);
        _occupiedCells[cell] = building;
    }

    private void CaptureComponentStates(GameObject building, BuildingSaveRecord record)
    {
        MonoBehaviour[] behaviours = building.GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is not IBuildingStatePersistence persistence) continue;
            record.componentStates.Add(new BuildingComponentSaveData
            {
                persistenceKey = persistence.PersistenceKey,
                json = persistence.CaptureBuildingState()
            });
        }
    }

    private void RestoreComponentStates(GameObject building, BuildingSaveRecord record)
    {
        if (record.componentStates == null || record.componentStates.Count == 0) return;

        MonoBehaviour[] behaviours = building.GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is not IBuildingStatePersistence persistence) continue;
            for (int stateIndex = 0; stateIndex < record.componentStates.Count; stateIndex++)
            {
                BuildingComponentSaveData state = record.componentStates[stateIndex];
                if (state.persistenceKey != persistence.PersistenceKey) continue;
                persistence.RestoreBuildingState(state.json);
                break;
            }
        }
    }

    private string GetBuildingTypeId(GameObject building)
    {
        if (building == null) return string.Empty;

        BuildingInstance instance = building.GetComponent<BuildingInstance>();
        if (instance != null && !string.IsNullOrEmpty(instance.BuildingTypeId)) return instance.BuildingTypeId;
        if (building.GetComponent<Plot>() != null) return _plotTypeId;
        if (building.GetComponent<SolarPanel>() != null) return _solarPanelTypeId;
        if (building.GetComponent<Battery>() != null) return _batteryTypeId;
        if (building.GetComponent<ResearchStation>() != null) return _researchStationTypeId;
        if (building.GetComponent<Processor>() != null) return _processorTypeId;
        if (building.GetComponent<BiofuelGenerator>() != null) return _biofuelGeneratorTypeId;
        if (building.GetComponent<Warehouse>() != null) return _warehouseTypeId;
        if (building.GetComponent<RobotChargingStation>() != null) return _chargingStationTypeId;
        return string.Empty;
    }

    private GameObject GetPrefabForBuildingTypeId(string buildingTypeId)
    {
        BuildingDefinition definition = GetDefinition(buildingTypeId);
        return definition != null ? definition.Prefab : null;
    }

    private void HandleContextMenuInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HideContextMenu();
            return;
        }

        if (Input.GetMouseButtonDown(1))
        {
            if (UIInputBlocker.IsPointerOverUI()) return;
            if (TryGetBuildingUnderPointer(Input.mousePosition, out BuildingInstance building))
            {
                ShowBuildingContextMenu(building, Input.mousePosition);
            }
            else if (TryGetPlatformExpansionTarget(Input.mousePosition, out Vector2Int sector))
            {
                ShowPlatformExpansionConfirmation(sector, Input.mousePosition);
            }
            else
            {
                HideContextMenu();
            }
            return;
        }

        if (_contextMenuRect != null && _contextMenuRect.gameObject.activeSelf && Input.GetMouseButtonDown(0))
        {
            Camera uiCamera = _canvas != null ? _canvas.worldCamera : null;
            if (!RectTransformUtility.RectangleContainsScreenPoint(_contextMenuRect, Input.mousePosition, uiCamera))
            {
                HideContextMenu();
            }
        }
    }

    private bool TryGetBuildingUnderPointer(Vector2 pointerPosition, out BuildingInstance building)
    {
        building = null;
        if (_camera == null) return false;

        Ray ray = _camera.ScreenPointToRay(pointerPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        building = hit.collider.GetComponentInParent<BuildingInstance>();
        return building != null;
    }

    private bool TryGetPlatformExpansionTarget(Vector2 pointerPosition, out Vector2Int targetSector)
    {
        targetSector = Vector2Int.zero;
        if (_camera == null) return false;

        Ray ray = _camera.ScreenPointToRay(pointerPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        PlatformSector sector = hit.collider.GetComponentInParent<PlatformSector>();
        if (sector == null) return false;

        Vector3 offset = hit.point - sector.transform.position;
        float horizontal = Vector3.Dot(offset, _platform.right);
        float vertical = Vector3.Dot(offset, _platform.forward);
        Vector2Int direction = Mathf.Abs(horizontal) >= Mathf.Abs(vertical)
            ? new Vector2Int(horizontal >= 0f ? 1 : -1, 0)
            : new Vector2Int(0, vertical >= 0f ? 1 : -1);
        targetSector = sector.Coordinates + direction;
        return !_unlockedSectors.Contains(targetSector);
    }

    private void ShowBuildingContextMenu(BuildingInstance building, Vector2 pointerPosition)
    {
        if (_contextMenuRect == null || building == null) return;

        _selectedBuilding = building;
        _contextMenuPointerPosition = pointerPosition;
        ClearContextMenuContent();
        BuildingDefinition definition = building.Definition != null
            ? building.Definition
            : GetDefinition(building.BuildingTypeId);
        _contextMenuTitleText.text = definition != null ? definition.DisplayName : building.BuildingTypeId;

        List<BuildingContextAction> actions = new List<BuildingContextAction>();
        MonoBehaviour[] behaviours = building.GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IBuildingContextActionProvider provider) provider.CollectContextActions(actions);
        }

        for (int i = 0; i < actions.Count; i++)
        {
            BuildingContextAction action = actions[i];
            CreateContextMenuButton(action.Label, () =>
            {
                action.Action?.Invoke();
                if (action.CloseMenuAfterAction) HideContextMenu();
                else if (_selectedBuilding != null) ShowBuildingContextMenu(_selectedBuilding, _contextMenuPointerPosition);
            }, action.Interactable, i, actions.Count + 1);
        }

        int refund = definition != null ? definition.DemolitionRefund : 0;
        string demolitionLabel = refund > 0 ? $"ДЕМОНТИРОВАТЬ · +{refund} МОН." : "ДЕМОНТИРОВАТЬ";
        CreateContextMenuButton(demolitionLabel, () => ShowDemolitionConfirmation(building), true, actions.Count, actions.Count + 1);

        _contextMenuRect.sizeDelta = new Vector2(400f, Mathf.Clamp(110f + (actions.Count + 1) * 52f, 210f, 430f));
        PositionContextMenu(pointerPosition);
        _contextMenuRect.gameObject.SetActive(true);
        _contextMenuRect.SetAsLastSibling();
    }

    private void ShowDemolitionConfirmation(BuildingInstance building)
    {
        if (building == null)
        {
            HideContextMenu();
            return;
        }

        BuildingDefinition definition = building.Definition != null
            ? building.Definition
            : GetDefinition(building.BuildingTypeId);
        int refund = definition != null ? definition.DemolitionRefund : 0;
        _contextMenuTitleText.text = "ПОДТВЕРДИТЕ ДЕМОНТАЖ";
        ClearContextMenuContent();
        CreateText(_contextMenuContentRoot, $"Возврат: {refund} мон.", 16f, TextAlignmentOptions.Center,
            new Vector2(0.04f, 0.58f), new Vector2(0.96f, 0.96f));
        Button confirmButton = CreateButton(_contextMenuContentRoot, "ДЕМОНТИРОВАТЬ", () => DemolishBuilding(building),
            new Vector2(0.04f, 0.08f), new Vector2(0.58f, 0.50f));
        confirmButton.GetComponent<Image>().color = new Color(0.65f, 0.18f, 0.16f, 1f);
        CreateButton(_contextMenuContentRoot, "ОТМЕНА", HideContextMenu,
            new Vector2(0.62f, 0.08f), new Vector2(0.96f, 0.50f));
    }

    private void ShowPlatformExpansionConfirmation(Vector2Int sector, Vector2 pointerPosition)
    {
        if (_contextMenuRect == null) return;

        _selectedBuilding = null;
        _contextMenuRect.sizeDelta = new Vector2(420f, 240f);
        _contextMenuTitleText.text = "РАСШИРЕНИЕ ПЛАТФОРМЫ";
        ClearContextMenuContent();
        int cost = GetNextSectorCost();
        string direction = GetSectorDirectionName(sector);
        CreateText(_contextMenuContentRoot, $"Новый сектор: {direction}\nСтоимость: {cost} мон.", 18f,
            TextAlignmentOptions.Center, new Vector2(0.04f, 0.52f), new Vector2(0.96f, 0.96f));
        Button confirmButton = CreateButton(_contextMenuContentRoot, "КУПИТЬ СЕКТОР",
            () => TryPurchaseSector(sector), new Vector2(0.04f, 0.08f), new Vector2(0.60f, 0.46f));
        confirmButton.interactable = InventoryManager.Instance != null && InventoryManager.Instance.GetMoney() >= cost;
        CreateButton(_contextMenuContentRoot, "ОТМЕНА", HideContextMenu,
            new Vector2(0.64f, 0.08f), new Vector2(0.96f, 0.46f));
        PositionContextMenu(pointerPosition);
        _contextMenuRect.gameObject.SetActive(true);
        _contextMenuRect.SetAsLastSibling();
    }

    private void CreateContextMenuButton(string label, UnityEngine.Events.UnityAction action, bool interactable,
        int index, int count)
    {
        float availableHeight = 0.92f;
        float rowHeight = availableHeight / Mathf.Max(1, count);
        float top = 0.96f - index * rowHeight;
        float bottom = top - rowHeight + 0.04f;
        Button button = CreateButton(_contextMenuContentRoot, label, action,
            new Vector2(0.04f, bottom), new Vector2(0.96f, top));
        button.interactable = interactable;
    }

    private void PositionContextMenu(Vector2 pointerPosition)
    {
        if (_canvas == null || _contextMenuRect == null) return;
        RectTransform canvasRect = _canvas.transform as RectTransform;
        Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pointerPosition, uiCamera, out Vector2 localPoint)) return;

        Vector2 halfCanvas = canvasRect.rect.size * 0.5f;
        Vector2 halfMenu = _contextMenuRect.sizeDelta * 0.5f;
        localPoint.x = Mathf.Clamp(localPoint.x, -halfCanvas.x + halfMenu.x, halfCanvas.x - halfMenu.x);
        localPoint.y = Mathf.Clamp(localPoint.y, -halfCanvas.y + halfMenu.y, halfCanvas.y - halfMenu.y);
        _contextMenuRect.anchoredPosition = localPoint;
    }

    private void HideContextMenu()
    {
        _selectedBuilding = null;
        if (_contextMenuRect != null) _contextMenuRect.gameObject.SetActive(false);
    }

    private void ClearContextMenuContent()
    {
        if (_contextMenuContentRoot == null) return;
        for (int i = _contextMenuContentRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(_contextMenuContentRoot.GetChild(i).gameObject);
        }
    }

    private void CancelRobotTasksForBuilding(GameObject building)
    {
        if (building == null || RobotManager.Instance == null) return;
        IReadOnlyList<Robot> robots = RobotManager.Instance.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || robot.CurrentTask == null || robot.CurrentTask.TargetComponent == null) continue;
            Transform target = robot.CurrentTask.TargetComponent.transform;
            if (target == building.transform || target.IsChildOf(building.transform)) robot.CancelTask();
        }
    }

    private void RestoreOrInitializePlatform()
    {
        _unlockedSectors.Clear();
        _platformSegments.Clear();
        _unlockedSectors.Add(Vector2Int.zero);

        if (_platform != null)
        {
            PlatformSector origin = _platform.GetComponent<PlatformSector>();
            if (origin == null) origin = _platform.gameObject.AddComponent<PlatformSector>();
            origin.Configure(Vector2Int.zero);
            _platformSegments[Vector2Int.zero] = _platform.gameObject;
        }

        if (PlayerPrefs.HasKey(_platformSaveKey))
        {
            string json = PlayerPrefs.GetString(_platformSaveKey, string.Empty);
            PlatformExpansionSaveData saveData = null;
            try
            {
                if (!string.IsNullOrEmpty(json)) saveData = JsonUtility.FromJson<PlatformExpansionSaveData>(json);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"Не удалось прочитать сохранение расширения платформы: {exception.Message}");
            }
            if (saveData != null && saveData.sectors != null)
            {
                for (int i = 0; i < saveData.sectors.Count; i++)
                {
                    Vector2Int sector = new Vector2Int(saveData.sectors[i].x, saveData.sectors[i].y);
                    if (sector == Vector2Int.zero || _unlockedSectors.Contains(sector)) continue;
                    _unlockedSectors.Add(sector);
                    CreatePlatformSegment(sector);
                }
            }
        }

        SavePlatformSectors();
    }

    private void SavePlatformSectors()
    {
        if (GameSessionReset.IsSaveBlockedFor(this)) return;

        PlatformExpansionSaveData saveData = new PlatformExpansionSaveData();
        foreach (Vector2Int sector in _unlockedSectors)
        {
            saveData.sectors.Add(new PlatformSectorSaveData { x = sector.x, y = sector.y });
        }
        PlayerPrefs.SetString(_platformSaveKey, JsonUtility.ToJson(saveData));
        PlayerPrefs.Save();
    }

    private void CreatePlatformSegment(Vector2Int sector)
    {
        if (_platform == null || sector == Vector2Int.zero || _platformSegments.ContainsKey(sector)) return;

        GameObject segment = Instantiate(_platform.gameObject);
        segment.name = $"Platform Sector {sector.x} {sector.y}";
        segment.transform.position = _platform.position
            + _platform.right * (sector.x * _gridSize * _cellSize)
            + _platform.forward * (sector.y * _gridSize * _cellSize);
        PlatformSector marker = segment.GetComponent<PlatformSector>();
        if (marker == null) marker = segment.AddComponent<PlatformSector>();
        marker.Configure(sector);
        _platformSegments[sector] = segment;
    }

    private bool HasUnlockedNeighbour(Vector2Int sector)
    {
        return _unlockedSectors.Contains(sector + Vector2Int.left)
            || _unlockedSectors.Contains(sector + Vector2Int.right)
            || _unlockedSectors.Contains(sector + Vector2Int.up)
            || _unlockedSectors.Contains(sector + Vector2Int.down);
    }

    private string GetSectorDirectionName(Vector2Int sector)
    {
        if (sector.x > 0 && sector.y > 0) return "СЕВЕРО-ВОСТОК";
        if (sector.x < 0 && sector.y > 0) return "СЕВЕРО-ЗАПАД";
        if (sector.x > 0 && sector.y < 0) return "ЮГО-ВОСТОК";
        if (sector.x < 0 && sector.y < 0) return "ЮГО-ЗАПАД";
        if (sector.x > 0 && Mathf.Abs(sector.x) >= Mathf.Abs(sector.y)) return "ВОСТОК";
        if (sector.x < 0 && Mathf.Abs(sector.x) >= Mathf.Abs(sector.y)) return "ЗАПАД";
        if (sector.y > 0) return "СЕВЕР";
        if (sector.y < 0) return "ЮГ";
        return $"{sector.x}:{sector.y}";
    }

    private void BuildUI()
    {
        if (_canvas == null) _canvas = FindFirstObjectByType<Canvas>();
        if (_canvas == null) return;

        Transform staticParent = PanelManager.Instance != null ? PanelManager.Instance.StaticGroup : _canvas.transform;
        Transform overlayParent = PanelManager.Instance != null ? PanelManager.Instance.OverlayGroup : _canvas.transform;

        Button buildButton = CreateButton(staticParent, "СТРОИТЬ", OpenBuildingPanel, new Vector2(0.42f, 0.015f), new Vector2(0.58f, 0.075f));
        buildButton.gameObject.name = "BuildButton";

        _panelRect = CreatePanel(overlayParent, "BuildingPanel", new Color(0.055f, 0.085f, 0.13f, 0.97f), new Vector2(0f, 0f), new Vector2(1f, 0.34f));
        _panelRect.anchoredPosition = new Vector2(0f, -Screen.height * 0.36f);
        _titleText = CreateText(_panelRect, "СТРОИТЕЛЬСТВО", 26, TextAlignmentOptions.Left, new Vector2(0.03f, 0.78f), new Vector2(0.55f, 0.96f));
        CreateButton(_panelRect, "X", ClosePanelRequested, new Vector2(0.945f, 0.80f), new Vector2(0.985f, 0.95f));
        _contentRoot = CreatePanel(_panelRect, "Content", new Color(1f, 1f, 1f, 0.035f), new Vector2(0.02f, 0.08f), new Vector2(0.98f, 0.75f));
        _panelRect.gameObject.SetActive(false);

        _contextMenuRect = CreatePanel(overlayParent, "BuildingContextMenu", new Color(0.045f, 0.07f, 0.11f, 0.98f), Vector2.zero, Vector2.zero);
        _contextMenuRect.anchorMin = new Vector2(0.5f, 0.5f);
        _contextMenuRect.anchorMax = new Vector2(0.5f, 0.5f);
        _contextMenuRect.pivot = new Vector2(0.5f, 0.5f);
        _contextMenuRect.sizeDelta = new Vector2(360f, 210f);
        _contextMenuTitleText = CreateText(_contextMenuRect, string.Empty, 20f, TextAlignmentOptions.Center,
            new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.96f));
        _contextMenuContentRoot = CreatePanel(_contextMenuRect, "ContextActions", new Color(1f, 1f, 1f, 0.025f),
            new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.72f));
        _contextMenuRect.gameObject.SetActive(false);
    }

    private void ShowCategories()
    {
        ClearContent();
        _titleText.text = "СТРОИТЕЛЬСТВО · ВЫБЕРИТЕ КАТЕГОРИЮ";
        CreateButton(_contentRoot, "ФЕРМЕРСТВО", () => SelectCategory(BuildingCategory.Farming), new Vector2(0.015f, 0.18f), new Vector2(0.195f, 0.82f));
        CreateButton(_contentRoot, "ЭЛЕКТРОЭНЕРГИЯ", () => SelectCategory(BuildingCategory.Energy), new Vector2(0.205f, 0.18f), new Vector2(0.395f, 0.82f));
        CreateButton(_contentRoot, "НАУКА", () => SelectCategory(BuildingCategory.Science), new Vector2(0.405f, 0.18f), new Vector2(0.585f, 0.82f));
        CreateButton(_contentRoot, "ПЕРЕРАБОТКА", () => SelectCategory(BuildingCategory.Processing), new Vector2(0.595f, 0.18f), new Vector2(0.785f, 0.82f));
        CreateButton(_contentRoot, "ЛОГИСТИКА", () => SelectCategory(BuildingCategory.Logistics), new Vector2(0.795f, 0.18f), new Vector2(0.985f, 0.82f));
    }

    private void SelectCategory(BuildingCategory category)
    {
        _selectedCategory = category;
        ShowSelectedCategory();
    }

    private void ShowSelectedCategory()
    {
        if (_selectedCategory == BuildingCategory.None)
        {
            ShowCategories();
            return;
        }

        ClearContent();
        string categoryName = _selectedCategory switch
        {
            BuildingCategory.Farming => "ФЕРМЕРСТВО",
            BuildingCategory.Energy => "ЭЛЕКТРОЭНЕРГИЯ",
            BuildingCategory.Science => "НАУКА",
            BuildingCategory.Processing => "ПЕРЕРАБОТКА",
            BuildingCategory.Logistics => "ЛОГИСТИКА",
            _ => "КАТЕГОРИЯ"
        };
        _titleText.text = $"СТРОИТЕЛЬСТВО · {categoryName}";
        CreateButton(_contentRoot, "КАТЕГОРИИ", ReturnToCategories, new Vector2(0.02f, 0.18f), new Vector2(0.19f, 0.82f));

        float left = 0.22f;
        for (int i = 0; i < _buildingDefinitions.Count; i++)
        {
            BuildingDefinition definition = _buildingDefinitions[i];
            if (definition == null || definition.Category != _selectedCategory) continue;
            CreateBuildingButton(definition, left);
            left += 0.26f;
        }
    }

    private void CreateBuildingButton(BuildingDefinition definition, float left)
    {
        int constructionCost = GetConstructionCost(definition);
        string label = $"{definition.DisplayName}\n{constructionCost} МОН.";
        Button button = CreateButton(_contentRoot, label, () => { }, new Vector2(left, 0.15f), new Vector2(left + 0.23f, 0.85f));
        button.interactable = InventoryManager.Instance != null && InventoryManager.Instance.GetMoney() >= constructionCost;
        button.onClick.RemoveAllListeners();
        BuildingDragSource dragSource = button.gameObject.AddComponent<BuildingDragSource>();
        dragSource.Configure(this, definition);
    }

    private void ShowCancellationState()
    {
        ClearContent();
        _titleText.text = "РАЗМЕЩЕНИЕ ЗДАНИЯ";
        _pointerOverCancellationZone = false;
        _placementHintText = CreateText(_contentRoot, "ПЕРЕМЕЩАЙТЕ ЗДАНИЕ ПО ПЛАТФОРМЕ И ОТПУСТИТЕ НА СВОБОДНОЙ КЛЕТКЕ", 24, TextAlignmentOptions.Center, new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.88f));
        _placementHintText.color = new Color(0.72f, 0.9f, 1f);
        _contentRoot.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.035f);
    }

    private void UpdateCancellationHint(Vector2 pointerPosition)
    {
        if (_placementHintText == null || _panelRect == null) return;
        bool pointerOverPanel = RectTransformUtility.RectangleContainsScreenPoint(_panelRect, pointerPosition, _canvas != null ? _canvas.worldCamera : null);
        if (_pointerOverCancellationZone == pointerOverPanel) return;

        _pointerOverCancellationZone = pointerOverPanel;
        Image contentImage = _contentRoot.GetComponent<Image>();
        if (pointerOverPanel)
        {
            _titleText.text = "ОТМЕНА СТРОИТЕЛЬСТВА";
            _placementHintText.text = "ОТПУСТИТЕ СЕЙЧАС — СТРОИТЕЛЬСТВО БУДЕТ ОТМЕНЕНО";
            _placementHintText.color = new Color(1f, 0.88f, 0.55f);
            contentImage.color = new Color(0.65f, 0.22f, 0.08f, 0.7f);
        }
        else
        {
            _titleText.text = "РАЗМЕЩЕНИЕ ЗДАНИЯ";
            _placementHintText.text = "ПЕРЕМЕЩАЙТЕ ЗДАНИЕ ПО ПЛАТФОРМЕ И ОТПУСТИТЕ НА СВОБОДНОЙ КЛЕТКЕ";
            _placementHintText.color = new Color(0.72f, 0.9f, 1f);
            contentImage.color = new Color(1f, 1f, 1f, 0.035f);
        }
    }

    private void CancelPlacement()
    {
        if (_preview != null) Destroy(_preview);
        _preview = null;
        _previewDefinition = null;
        _previewValid = false;
        _placementInputActive = false;
        _pointerOverCancellationZone = false;
        _placementHintText = null;
    }

    private void AnimatePanel(bool show)
    {
        if (_panelAnimation != null) StopCoroutine(_panelAnimation);
        _panelVisible = show;
        _panelRect.gameObject.SetActive(true);
        _panelAnimation = StartCoroutine(AnimatePanelRoutine(show));
    }

    private IEnumerator AnimatePanelRoutine(bool show)
    {
        Vector2 start = _panelRect.anchoredPosition;
        Vector2 target = show ? Vector2.zero : new Vector2(0f, -Screen.height * 0.36f);
        float elapsed = 0f;
        const float duration = 0.24f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            _panelRect.anchoredPosition = Vector2.Lerp(start, target, t);
            yield return null;
        }
        _panelRect.anchoredPosition = target;
        if (!_panelVisible) _panelRect.gameObject.SetActive(false);
        _panelAnimation = null;
    }

    private Vector2Int WorldToCell(Vector3 worldPosition)
    {
        Vector3 local = _platform != null ? _platform.InverseTransformPoint(worldPosition) : worldPosition;
        float scaledCellSize = _platform != null ? _cellSize / _platform.lossyScale.x : _cellSize;
        int half = _gridSize / 2;
        int x = Mathf.RoundToInt(local.x / scaledCellSize) + half;
        int y = Mathf.RoundToInt(local.z / scaledCellSize) + half;
        return new Vector2Int(x, y);
    }

    private Vector3 CellToWorld(Vector2Int cell)
    {
        int half = _gridSize / 2;
        Vector3 local = new Vector3((cell.x - half) * _cellSize / _platform.lossyScale.x, 0.5f / _platform.lossyScale.y, (cell.y - half) * _cellSize / _platform.lossyScale.z);
        Vector3 world = _platform.TransformPoint(local);
        world.y = 0f;
        return world;
    }

    private bool IsCellInside(Vector2Int cell)
    {
        return _unlockedSectors.Contains(CellToSector(cell));
    }

    private bool IsCellFree(Vector2Int cell, GameObject ignoredObject)
    {
        if (_occupiedCells.TryGetValue(cell, out GameObject occupied) && occupied != null) return false;
        Vector3 center = CellToWorld(cell) + Vector3.up * 2.5f;
        Collider[] overlaps = Physics.OverlapBox(center, new Vector3(_cellSize * 0.42f, 2.4f, _cellSize * 0.42f), Quaternion.identity, _placementBlockingMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
        {
            GameObject candidate = overlaps[i].gameObject;
            if (candidate == ignoredObject || candidate.transform.IsChildOf(ignoredObject.transform)) continue;
            if (candidate.GetComponentInParent<PlatformSector>() != null) continue;
            return false;
        }
        return true;
    }

    private Vector2Int CellToSector(Vector2Int cell)
    {
        return new Vector2Int(
            Mathf.FloorToInt((float)cell.x / _gridSize),
            Mathf.FloorToInt((float)cell.y / _gridSize));
    }

    private void SetPreviewMode(GameObject target, bool previewMode)
    {
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = !previewMode;
        MonoBehaviour[] behaviours = target.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is Plot || behaviours[i] is SolarPanel || behaviours[i] is Battery
                || behaviours[i] is ResearchStation || behaviours[i] is Processor
                || behaviours[i] is BiofuelGenerator || behaviours[i] is Warehouse
                || behaviours[i] is RobotChargingStation) behaviours[i].enabled = !previewMode;
        }
        if (!previewMode) ClearPreviewColor(target);
    }

    private void SetPreviewColor(GameObject target, Color color)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        for (int i = 0; i < renderers.Length; i++) renderers[i].SetPropertyBlock(block);
    }

    private void ClearPreviewColor(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++) renderers[i].SetPropertyBlock(null);
    }

    private void ClearContent()
    {
        for (int i = _contentRoot.childCount - 1; i >= 0; i--) Destroy(_contentRoot.GetChild(i).gameObject);
    }

    private RectTransform CreatePanel(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        SetRect(rect, anchorMin, anchorMax);
        panel.GetComponent<Image>().color = color;
        return rect;
    }

    private TextMeshProUGUI CreateText(Transform parent, string value, float size, TextAlignmentOptions alignment, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (_uiFont == null) _uiFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Troubleside SDF");
        if (_uiFont != null) text.font = _uiFont;
        SetRect(text.rectTransform, anchorMin, anchorMax);
        text.text = value;
        text.fontSize = size;
        text.fontSizeMin = 11f;
        text.enableAutoSizing = true;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction action, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        SetRect(buttonObject.GetComponent<RectTransform>(), anchorMin, anchorMax);
        buttonObject.GetComponent<Image>().color = new Color(0.16f, 0.44f, 0.57f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(action);
        CreateText(buttonObject.transform, label, 20, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
        return button;
    }

    private void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
