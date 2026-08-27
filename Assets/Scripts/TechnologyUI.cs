using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TechnologyUI : MonoBehaviour
{
    [SerializeField] private Canvas _canvas;

    private RectTransform _panel;
    private TextMeshProUGUI _statusText;
    private Button _technologyButton;
    private TextMeshProUGUI _technologyButtonText;
    private TMP_FontAsset _uiFont;

    private void OnEnable()
    {
        if (TechnologyManager.Instance != null) TechnologyManager.Instance.OnTechnologyChanged += Refresh;
    }

    private void Start()
    {
        BuildUI();
        if (TechnologyManager.Instance != null) TechnologyManager.Instance.OnTechnologyChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (TechnologyManager.Instance != null) TechnologyManager.Instance.OnTechnologyChanged -= Refresh;
    }

    public void Refresh()
    {
        if (_statusText == null || TechnologyManager.Instance == null) return;

        TechnologyManager manager = TechnologyManager.Instance;
        _statusText.text = $"НАУКА: {manager.TechnologyPoints:F1} ОТ\nСКОРОСТЬ: +{manager.CurrentResearchRate:F1} ОТ/С";

        if (_technologyButton == null || manager.TechnologyDefinitions.Count == 0) return;
        TechnologyDefinition definition = manager.TechnologyDefinitions[0];
        if (definition == null) return;
        bool unlocked = manager.IsTechnologyUnlocked(definition.TechnologyId);
        _technologyButton.interactable = !unlocked && manager.TechnologyPoints >= definition.Cost;
        _technologyButtonText.text = unlocked
            ? $"{definition.DisplayName.ToUpperInvariant()} ✓"
            : $"{definition.DisplayName.ToUpperInvariant()} · {definition.Cost:F0} ОТ";
    }

    private void BuildUI()
    {
        if (_panel != null) return;
        if (_canvas == null) _canvas = FindFirstObjectByType<Canvas>();
        if (_canvas == null) return;

        Transform staticParent = PanelManager.Instance != null ? PanelManager.Instance.StaticGroup : _canvas.transform;
        _panel = CreatePanel(staticParent, "TechnologyPanel", new Color(0.08f, 0.12f, 0.18f, 0.94f),
            new Vector2(0.77f, 0.78f), new Vector2(0.99f, 0.90f));
        _statusText = CreateText(_panel, string.Empty, 16f, TextAlignmentOptions.Left,
            new Vector2(0.05f, 0.48f), new Vector2(0.95f, 0.95f));
        _technologyButton = CreateButton(_panel, string.Empty, UnlockFirstTechnology,
            new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.43f));
        _technologyButtonText = _technologyButton.GetComponentInChildren<TextMeshProUGUI>();
    }

    private void UnlockFirstTechnology()
    {
        if (TechnologyManager.Instance == null || TechnologyManager.Instance.TechnologyDefinitions.Count == 0) return;
        TechnologyDefinition definition = TechnologyManager.Instance.TechnologyDefinitions[0];
        if (definition != null) TechnologyManager.Instance.TryUnlockTechnology(definition.TechnologyId);
    }

    private RectTransform CreatePanel(Transform parent, string objectName, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject panelObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(parent, false);
        RectTransform rect = panelObject.GetComponent<RectTransform>();
        SetRect(rect, anchorMin, anchorMax);
        panelObject.GetComponent<Image>().color = color;
        return rect;
    }

    private TextMeshProUGUI CreateText(Transform parent, string value, float size, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (_uiFont == null) _uiFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Troubleside SDF");
        if (_uiFont != null) text.font = _uiFont;
        SetRect(text.rectTransform, anchorMin, anchorMax);
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction action,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject buttonObject = new GameObject("TechnologyButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        SetRect(buttonObject.GetComponent<RectTransform>(), anchorMin, anchorMax);
        buttonObject.GetComponent<Image>().color = new Color(0.22f, 0.48f, 0.62f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(action);
        CreateText(buttonObject.transform, label, 15f, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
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
