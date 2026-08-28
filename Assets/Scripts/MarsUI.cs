using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MarsUI : MonoBehaviour
{
    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private Button _openButton;

    private TextMeshProUGUI _statusText;
    private TextMeshProUGUI _populationValueText;
    private TextMeshProUGUI _populationDetailsText;
    private TextMeshProUGUI _foodValueText;
    private TextMeshProUGUI _basicFoodValueText;
    private TextMeshProUGUI _developmentTitleText;
    private TextMeshProUGUI _developmentValueText;
    private TextMeshProUGUI _developmentHintText;
    private TextMeshProUGUI _tradeValueText;
    private Image _foodFill;
    private Image _developmentFill;
    private TMP_FontAsset _uiFont;
    private bool _isBuilt;
    private bool _isSubscribed;

    public static MarsUI Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (_panelRoot != null) _panelRoot.SetActive(false);
        if (_openButton != null) _openButton.onClick.AddListener(Open);
    }

    private void OnEnable()
    {
        SubscribeToColony();
    }

    private void Start()
    {
        SubscribeToColony();
        RefreshUI();
    }

    private void OnDisable()
    {
        UnsubscribeFromColony();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Open()
    {
        BuildUI();
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.OpenPanel(_panelRoot, Close);
        }
        else
        {
            if (_panelRoot != null) _panelRoot.SetActive(true);
        }
        RefreshUI();
    }

    public void Close()
    {
        if (_panelRoot != null) _panelRoot.SetActive(false);
    }

    private void ClosePanelRequested()
    {
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.CloseActivePanel();
        }
        else
        {
            Close();
        }
    }

    private void BuildUI()
    {
        if (_isBuilt || _panelRoot == null) return;

        _isBuilt = true;
        RectTransform panelRect = _panelRoot.GetComponent<RectTransform>();
        SetRect(panelRect, new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.92f));
        Image panelImage = _panelRoot.GetComponent<Image>();
        if (panelImage != null) panelImage.color = new Color(0.035f, 0.055f, 0.085f, 0.98f);

        for (int i = _panelRoot.transform.childCount - 1; i >= 0; i--)
        {
            Destroy(_panelRoot.transform.GetChild(i).gameObject);
        }

        CreateText(_panelRoot.transform, "СОСТОЯНИЕ КОЛОНИИ", 30f, TextAlignmentOptions.Left,
            new Vector2(0.035f, 0.895f), new Vector2(0.82f, 0.975f), false, Color.white);
        CreateText(_panelRoot.transform, "Ключевые показатели снабжения и развития", 14f, TextAlignmentOptions.Left,
            new Vector2(0.037f, 0.855f), new Vector2(0.82f, 0.905f), false, new Color(0.58f, 0.70f, 0.80f));
        CreateButton(_panelRoot.transform, "X", ClosePanelRequested, new Vector2(0.91f, 0.89f), new Vector2(0.97f, 0.97f));

        RectTransform statusCard = CreatePanel(_panelRoot.transform, "Status", new Color(0.08f, 0.15f, 0.20f, 1f),
            new Vector2(0.035f, 0.745f), new Vector2(0.965f, 0.84f));
        CreateText(statusCard, "ТЕКУЩИЙ СТАТУС", 13f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.53f), new Vector2(0.38f, 0.90f), false, new Color(0.46f, 0.77f, 0.92f));
        _statusText = CreateText(statusCard, string.Empty, 19f, TextAlignmentOptions.Right,
            new Vector2(0.35f, 0.22f), new Vector2(0.975f, 0.88f), true, Color.white);

        RectTransform populationCard = CreatePanel(_panelRoot.transform, "Population", new Color(0.07f, 0.10f, 0.15f, 1f),
            new Vector2(0.035f, 0.625f), new Vector2(0.965f, 0.725f));
        CreateText(populationCard, "НАСЕЛЕНИЕ", 16f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.56f), new Vector2(0.55f, 0.92f), false, new Color(0.83f, 0.89f, 0.94f));
        _populationValueText = CreateText(populationCard, string.Empty, 19f, TextAlignmentOptions.Right,
            new Vector2(0.50f, 0.55f), new Vector2(0.975f, 0.94f), false, Color.white);
        _populationDetailsText = CreateText(populationCard, string.Empty, 12.5f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.06f), new Vector2(0.975f, 0.57f), true, new Color(0.58f, 0.67f, 0.74f));

        RectTransform foodCard = CreatePanel(_panelRoot.transform, "Food", new Color(0.06f, 0.09f, 0.14f, 1f),
            new Vector2(0.035f, 0.475f), new Vector2(0.965f, 0.605f));
        CreateMetricText(foodCard, "ЗАПАС ПИТАТЕЛЬНОСТИ", "Оценка времени, на которое обеспечен текущий рацион.", out _foodValueText);
        _foodFill = CreateProgressBar(foodCard, new Vector2(0.025f, 0.10f), new Vector2(0.975f, 0.22f), new Color(0.24f, 0.82f, 0.48f));

        RectTransform basicFoodCard = CreatePanel(_panelRoot.transform, "BasicFood", new Color(0.07f, 0.10f, 0.15f, 1f),
            new Vector2(0.035f, 0.325f), new Vector2(0.965f, 0.455f));
        CreateText(basicFoodCard, "НАСЫЩЕНИЕ ПО ОВОЩАМ", 15f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.64f), new Vector2(0.975f, 0.94f), false, new Color(0.83f, 0.89f, 0.94f));
        _basicFoodValueText = CreateText(basicFoodCard, string.Empty, 13f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.12f), new Vector2(0.975f, 0.65f), true, Color.white);

        RectTransform developmentCard = CreatePanel(_panelRoot.transform, "Development", new Color(0.06f, 0.09f, 0.14f, 1f),
            new Vector2(0.035f, 0.145f), new Vector2(0.965f, 0.305f));
        _developmentTitleText = CreateText(developmentCard, string.Empty, 17f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.64f), new Vector2(0.65f, 0.94f), false, new Color(0.95f, 0.80f, 0.34f));
        _developmentValueText = CreateText(developmentCard, string.Empty, 18f, TextAlignmentOptions.Right,
            new Vector2(0.65f, 0.64f), new Vector2(0.975f, 0.94f), false, Color.white);
        _developmentHintText = CreateText(developmentCard, string.Empty, 13f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.27f), new Vector2(0.975f, 0.62f), true, new Color(0.62f, 0.70f, 0.77f));
        _developmentFill = CreateProgressBar(developmentCard, new Vector2(0.025f, 0.09f), new Vector2(0.975f, 0.19f), new Color(0.34f, 0.67f, 0.96f));

        RectTransform tradeCard = CreatePanel(_panelRoot.transform, "Trade", new Color(0.08f, 0.15f, 0.20f, 1f),
            new Vector2(0.035f, 0.04f), new Vector2(0.965f, 0.125f));
        CreateText(tradeCard, "ТОРГОВЫЙ ПОТЕНЦИАЛ", 14f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.25f), new Vector2(0.65f, 0.80f), false, new Color(0.46f, 0.77f, 0.92f));
        _tradeValueText = CreateText(tradeCard, string.Empty, 20f, TextAlignmentOptions.Right,
            new Vector2(0.65f, 0.18f), new Vector2(0.975f, 0.85f), false, Color.white);
    }

    private void SubscribeToColony()
    {
        if (_isSubscribed || MarsColonyManager.Instance == null) return;
        MarsColonyManager.Instance.OnColonyDataChanged += RefreshUI;
        _isSubscribed = true;
    }

    private void UnsubscribeFromColony()
    {
        if (!_isSubscribed) return;
        if (MarsColonyManager.Instance != null)
        {
            MarsColonyManager.Instance.OnColonyDataChanged -= RefreshUI;
        }
        _isSubscribed = false;
    }

    private void RefreshUI()
    {
        if (!_isBuilt || MarsColonyManager.Instance == null) return;

        MarsColonyManager manager = MarsColonyManager.Instance;
        float foodRatio = Mathf.Clamp01(manager.FoodSupply / 100f);
        float developmentRatio = Mathf.Clamp01(manager.GetLevelProgressRatio());

        _statusText.text = RemoveStatusIcon(manager.GetColonyStatusText());
        _populationValueText.text = $"<b>{Mathf.RoundToInt(manager.Population)}</b> чел. · голодают {manager.HungryColonistCount}";
        _populationDetailsText.text = $"Рожд.: {manager.TotalBirths} · до следующего: {manager.BirthProgressRatio * 100f:F0}%"
            + $" · сытых взрослых: {manager.SatisfiedAdultCount}\nУмерли: старость {manager.DeathsFromOldAge}"
            + $" · голод {manager.DeathsFromHunger} · ближайшая старость: {manager.MinutesUntilNextOldAgeDeath:F1} мин.";
        _foodValueText.text = $"<b>{manager.GetFoodMinutesRemaining():F1} мин.</b>";
        _basicFoodValueText.text = manager.GetNutritionSummaryText();
        _developmentTitleText.text = $"УРОВЕНЬ {manager.GetLevel()} · {manager.GetLevelTitle().ToUpperInvariant()}";
        _developmentValueText.text = $"<b>{manager.DevelopmentPoints:F0} / {manager.DevelopmentCap:F0}</b>";
        _developmentHintText.text = string.IsNullOrEmpty(manager.LastEventText)
            ? manager.GetDevelopmentRequirementText()
            : $"{manager.GetDevelopmentRequirementText()} · {manager.LastEventText}";
        float marketMultiplier = TradeManager.Instance != null ? TradeManager.Instance.GetAveragePriceMultiplier() : 1f;
        _tradeValueText.text = $"<b>x{marketMultiplier:F1}</b> средняя цена";

        SetProgress(_foodFill, foodRatio);
        SetProgress(_developmentFill, developmentRatio, false);
    }

    private void CreateMetricText(RectTransform parent, string title, string hint, out TextMeshProUGUI valueText)
    {
        CreateText(parent, title, 16f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.56f), new Vector2(0.68f, 0.92f), false, new Color(0.83f, 0.89f, 0.94f));
        valueText = CreateText(parent, string.Empty, 19f, TextAlignmentOptions.Right,
            new Vector2(0.68f, 0.55f), new Vector2(0.975f, 0.94f), false, Color.white);
        CreateText(parent, hint, 12.5f, TextAlignmentOptions.Left,
            new Vector2(0.025f, 0.22f), new Vector2(0.975f, 0.56f), true, new Color(0.58f, 0.67f, 0.74f));
    }

    private RectTransform CreatePanel(Transform parent, string objectName, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject panel = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        SetRect(rect, anchorMin, anchorMax);
        panel.GetComponent<Image>().color = color;
        return rect;
    }

    private TextMeshProUGUI CreateText(Transform parent, string value, float size, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, bool wrap, Color color)
    {
        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (_uiFont == null) _uiFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Troubleside SDF");
        if (_uiFont != null) text.font = _uiFont;
        SetRect(text.rectTransform, anchorMin, anchorMax);
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction action,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject buttonObject = new GameObject("Close", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        SetRect(buttonObject.GetComponent<RectTransform>(), anchorMin, anchorMax);
        buttonObject.GetComponent<Image>().color = new Color(0.24f, 0.31f, 0.39f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(action);
        CreateText(buttonObject.transform, label, 30f, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, false, Color.white);
        return button;
    }

    private Image CreateProgressBar(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color fillColor)
    {
        RectTransform background = CreatePanel(parent, "Progress", new Color(0.02f, 0.035f, 0.055f, 1f), anchorMin, anchorMax);
        RectTransform fillRect = CreatePanel(background, "Fill", fillColor, Vector2.zero, Vector2.one);
        Image fill = fillRect.GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 0f;
        return fill;
    }

    private void SetProgress(Image fill, float ratio, bool useHealthColor = true)
    {
        fill.fillAmount = ratio;
        if (useHealthColor)
        {
            fill.color = Color.Lerp(new Color(0.92f, 0.25f, 0.22f), new Color(0.23f, 0.83f, 0.48f), ratio);
        }
    }

    private string RemoveStatusIcon(string status)
    {
        return status.Replace("🔴 ", string.Empty).Replace("🟡 ", string.Empty).Replace("🟢 ", string.Empty);
    }

    private void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
