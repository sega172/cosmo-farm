using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BuildingSystem : MonoBehaviour
{
    private enum BuildCategory
    {
        None,
        Farming,
        Energy
    }

    public static BuildingSystem Instance { get; private set; }

    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _platform;
    [SerializeField] private Canvas _canvas;
    [SerializeField] private GameObject _plotPrefab;
    [SerializeField] private GameObject _solarPanelPrefab;
    [SerializeField] private GameObject _batteryPrefab;
    [SerializeField] private float _cellSize = 10f;
    [SerializeField] private int _gridSize = 5;

    private readonly Dictionary<Vector2Int, GameObject> _occupiedCells = new Dictionary<Vector2Int, GameObject>();
    private RectTransform _panelRect;
    private RectTransform _contentRoot;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _placementHintText;
    private TMP_FontAsset _uiFont;
    private GameObject _preview;
    private Vector2Int _previewCell;
    private bool _previewValid;
    private BuildCategory _selectedCategory;
    private Coroutine _panelAnimation;
    private bool _panelVisible;
    private bool _placementInputActive;
    private bool _pointerOverCancellationZone;
    private int _placementBlockingMask;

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
        RegisterSceneBuildings();
    }

    private void Start()
    {
        BuildUI();
    }

    private void Update()
    {
        if (!_placementInputActive || _preview == null) return;

        Vector2 pointerPosition = Input.mousePosition;
        UpdatePlacement(pointerPosition);
        UpdateCancellationHint(pointerPosition);
        if (Input.GetMouseButtonUp(0)) EndPlacement(pointerPosition);
    }

    private void OnDisable()
    {
        CancelPlacement();
    }

    public void OpenBuildingPanel()
    {
        if (_panelRect == null) return;
        _selectedCategory = BuildCategory.None;
        ShowCategories();
        AnimatePanel(true);
    }

    public void CloseBuildingPanel()
    {
        CancelPlacement();
        AnimatePanel(false);
    }

    public void ReturnToCategories()
    {
        CancelPlacement();
        _selectedCategory = BuildCategory.None;
        ShowCategories();
    }

    public void BeginPlacement(GameObject prefab, Vector2 pointerPosition)
    {
        if (prefab == null) return;
        CancelPlacement();
        _preview = Instantiate(prefab);
        _preview.name = $"{prefab.name} Preview";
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

        GameObject placedBuilding = _preview;
        _preview = null;
        placedBuilding.name = placedBuilding.name.Replace(" Preview", string.Empty);
        SetPreviewMode(placedBuilding, false);
        _occupiedCells[_previewCell] = placedBuilding;
        ShowSelectedCategory();
    }

    public void RegisterSceneBuildings()
    {
        _occupiedCells.Clear();
        RegisterComponents(FindObjectsByType<Plot>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        RegisterComponents(FindObjectsByType<SolarPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        RegisterComponents(FindObjectsByType<Battery>(FindObjectsInactive.Include, FindObjectsSortMode.None));
    }

    private void RegisterComponents<T>(T[] components) where T : Component
    {
        int buildingsLayer = LayerMask.NameToLayer("Buildings");
        for (int i = 0; i < components.Length; i++)
        {
            if (buildingsLayer >= 0) components[i].gameObject.layer = buildingsLayer;
            Vector2Int cell = WorldToCell(components[i].transform.position);
            if (IsCellInside(cell)) _occupiedCells[cell] = components[i].gameObject;
        }
    }

    private void BuildUI()
    {
        if (_canvas == null) _canvas = FindFirstObjectByType<Canvas>();
        if (_canvas == null) return;

        Button buildButton = CreateButton(_canvas.transform, "СТРОИТЬ", OpenBuildingPanel, new Vector2(0.42f, 0.015f), new Vector2(0.58f, 0.075f));
        buildButton.gameObject.name = "BuildButton";

        _panelRect = CreatePanel(_canvas.transform, "BuildingPanel", new Color(0.055f, 0.085f, 0.13f, 0.97f), new Vector2(0f, 0f), new Vector2(1f, 0.34f));
        _panelRect.anchoredPosition = new Vector2(0f, -Screen.height * 0.36f);
        _titleText = CreateText(_panelRect, "СТРОИТЕЛЬСТВО", 26, TextAlignmentOptions.Left, new Vector2(0.03f, 0.78f), new Vector2(0.55f, 0.96f));
        CreateButton(_panelRect, "×", CloseBuildingPanel, new Vector2(0.945f, 0.80f), new Vector2(0.985f, 0.95f));
        _contentRoot = CreatePanel(_panelRect, "Content", new Color(1f, 1f, 1f, 0.035f), new Vector2(0.02f, 0.08f), new Vector2(0.98f, 0.75f));
        _panelRect.gameObject.SetActive(false);
    }

    private void ShowCategories()
    {
        ClearContent();
        _titleText.text = "СТРОИТЕЛЬСТВО · ВЫБЕРИТЕ КАТЕГОРИЮ";
        CreateButton(_contentRoot, "ФЕРМЕРСТВО", () => SelectCategory(BuildCategory.Farming), new Vector2(0.05f, 0.18f), new Vector2(0.34f, 0.82f));
        CreateButton(_contentRoot, "ЭЛЕКТРОЭНЕРГИЯ", () => SelectCategory(BuildCategory.Energy), new Vector2(0.37f, 0.18f), new Vector2(0.72f, 0.82f));
    }

    private void SelectCategory(BuildCategory category)
    {
        _selectedCategory = category;
        ShowSelectedCategory();
    }

    private void ShowSelectedCategory()
    {
        if (_selectedCategory == BuildCategory.None)
        {
            ShowCategories();
            return;
        }

        ClearContent();
        string categoryName = _selectedCategory == BuildCategory.Farming ? "ФЕРМЕРСТВО" : "ЭЛЕКТРОЭНЕРГИЯ";
        _titleText.text = $"СТРОИТЕЛЬСТВО · {categoryName}";
        CreateButton(_contentRoot, "← КАТЕГОРИИ", ReturnToCategories, new Vector2(0.02f, 0.18f), new Vector2(0.19f, 0.82f));

        if (_selectedCategory == BuildCategory.Farming)
        {
            CreateBuildingButton("ГРЯДКА", _plotPrefab, 0.22f);
        }
        else
        {
            CreateBuildingButton("СОЛНЕЧНАЯ ПАНЕЛЬ", _solarPanelPrefab, 0.22f);
            CreateBuildingButton("АККУМУЛЯТОР", _batteryPrefab, 0.48f);
        }
    }

    private void CreateBuildingButton(string label, GameObject prefab, float left)
    {
        Button button = CreateButton(_contentRoot, label, () => { }, new Vector2(left, 0.15f), new Vector2(left + 0.23f, 0.85f));
        button.onClick.RemoveAllListeners();
        BuildingDragSource dragSource = button.gameObject.AddComponent<BuildingDragSource>();
        dragSource.Configure(this, prefab);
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
        return cell.x >= 0 && cell.x < _gridSize && cell.y >= 0 && cell.y < _gridSize;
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
            if (candidate == _platform.gameObject || candidate.transform.IsChildOf(_platform)) continue;
            return false;
        }
        return true;
    }

    private void SetPreviewMode(GameObject target, bool previewMode)
    {
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = !previewMode;
        MonoBehaviour[] behaviours = target.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is Plot || behaviours[i] is SolarPanel || behaviours[i] is Battery) behaviours[i].enabled = !previewMode;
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
