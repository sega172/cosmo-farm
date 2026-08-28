using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TradeUI : MonoBehaviour
{
    private sealed class ProductRow
    {
        public TMP_InputField CountInput;
        public TextMeshProUGUI InfoText;
    }

    [SerializeField] private GameObject _panelRoot;

    private readonly Dictionary<string, int> _sellCart = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _buyCart = new Dictionary<string, int>();
    private readonly Dictionary<string, ProductRow> _sellRows = new Dictionary<string, ProductRow>();
    private readonly Dictionary<string, ProductRow> _buyRows = new Dictionary<string, ProductRow>();
    private TextMeshProUGUI _balanceText;
    private TextMeshProUGUI _purchaseTotalText;
    private TMP_FontAsset _uiFont;
    private Button _okButton;
    private bool _isBuilt;
    private bool _isSubscribed;

    public static TradeUI Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }
        else Destroy(gameObject);
    }

    private void OnEnable()
    {
        Subscribe();
        Warehouse.StorageChanged += RefreshUI;
    }

    private void Start()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Warehouse.StorageChanged -= RefreshUI;
        Unsubscribe();
    }

    private void Subscribe()
    {
        if (_isSubscribed) return;
        bool hasInventory = InventoryManager.Instance != null;
        bool hasTrade = TradeManager.Instance != null;

        if (hasInventory) InventoryManager.Instance.OnInventoryChanged += RefreshUI;
        if (hasTrade) TradeManager.Instance.OnTradeDataChanged += RefreshUI;

        if (hasInventory && hasTrade)
        {
            _isSubscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;
        if (InventoryManager.Instance != null) InventoryManager.Instance.OnInventoryChanged -= RefreshUI;
        if (TradeManager.Instance != null) TradeManager.Instance.OnTradeDataChanged -= RefreshUI;
        _isSubscribed = false;
    }

    public void Open()
    {
        ClearCart();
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

    public void ClearCart()
    {
        _sellCart.Clear();
        _buyCart.Clear();
        RefreshUI();
    }

    public void OnConfirmClicked()
    {
        if (TradeManager.Instance != null && TradeManager.Instance.ExecuteFlightOrder(_sellCart, _buyCart))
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
        if (_isBuilt || _panelRoot == null || TradeManager.Instance == null) return;
        _isBuilt = true;
        for (int i = _panelRoot.transform.childCount - 1; i >= 0; i--) Destroy(_panelRoot.transform.GetChild(i).gameObject);

        RectTransform panelRect = _panelRoot.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.08f, 0.08f);
        panelRect.anchorMax = new Vector2(0.92f, 0.92f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        CreateText(_panelRoot.transform, "Торговый терминал", 30, TextAlignmentOptions.Center, new Vector2(0.03f, 0.89f), new Vector2(0.97f, 0.98f));
        CreateButton(_panelRoot.transform, "×", ClosePanelRequested, new Vector2(0.94f, 0.91f), new Vector2(0.985f, 0.975f));
        RectTransform sellColumn = CreatePanel(_panelRoot.transform, "SellColumn", new Color(0.08f, 0.18f, 0.16f, 0.92f), new Vector2(0.025f, 0.20f), new Vector2(0.49f, 0.88f));
        RectTransform buyColumn = CreatePanel(_panelRoot.transform, "BuyColumn", new Color(0.10f, 0.14f, 0.22f, 0.92f), new Vector2(0.51f, 0.20f), new Vector2(0.975f, 0.88f));
        CreateText(sellColumn, "ПРОДАТЬ", 24, TextAlignmentOptions.Center, new Vector2(0f, 0.90f), Vector2.one);
        CreateText(buyColumn, "КУПИТЬ", 24, TextAlignmentOptions.Center, new Vector2(0f, 0.90f), Vector2.one);

        List<TradeProductConfig> configs = TradeManager.Instance.GetAllConfigs();
        int validCount = 0;
        for (int i = 0; i < configs.Count; i++) if (configs[i] != null) validCount++;
        float rowHeight = validCount > 0 ? Mathf.Min(0.25f, 0.82f / validCount) : 0.25f;
        int rowIndex = 0;
        for (int i = 0; i < configs.Count; i++)
        {
            TradeProductConfig config = configs[i];
            if (config == null) continue;
            float top = 0.88f - rowIndex * rowHeight;
            float bottom = top - rowHeight + 0.015f;
            _sellRows[config.ProductId] = CreateProductRow(sellColumn, config, true, bottom, top);
            _buyRows[config.ProductId] = CreateProductRow(buyColumn, config, false, bottom, top);
            rowIndex++;
        }

        _balanceText = CreateText(_panelRoot.transform, string.Empty, 15, TextAlignmentOptions.Left, new Vector2(0.04f, 0.105f), new Vector2(0.27f, 0.18f));
        _purchaseTotalText = CreateText(_panelRoot.transform, string.Empty, 15, TextAlignmentOptions.Center, new Vector2(0.27f, 0.105f), new Vector2(0.68f, 0.18f));
        CreateButton(_panelRoot.transform, "ОЧИСТИТЬ", ClearCart, new Vector2(0.69f, 0.105f), new Vector2(0.84f, 0.18f));
        _okButton = CreateButton(_panelRoot.transform, "OK", OnConfirmClicked, new Vector2(0.855f, 0.105f), new Vector2(0.96f, 0.18f));
    }

    private ProductRow CreateProductRow(Transform parent, TradeProductConfig config, bool isSell, float bottom, float top)
    {
        RectTransform row = CreatePanel(parent, config.ProductId, new Color(1f, 1f, 1f, 0.06f), new Vector2(0.025f, bottom), new Vector2(0.975f, top));
        ProductRow productRow = new ProductRow
        {
            InfoText = CreateText(row, string.Empty, 16, TextAlignmentOptions.Left, new Vector2(0.025f, 0.08f), new Vector2(0.55f, 0.92f))
        };
        CreateRepeatButton(row, "-", () => ChangeCount(config.ProductId, isSell, -1), new Vector2(0.57f, 0.16f), new Vector2(0.65f, 0.84f));
        productRow.CountInput = CreateInput(row, new Vector2(0.66f, 0.16f), new Vector2(0.76f, 0.84f));
        CreateRepeatButton(row, "+", () => ChangeCount(config.ProductId, isSell, 1), new Vector2(0.77f, 0.16f), new Vector2(0.85f, 0.84f));
        CreateButton(row, "МАКС", () => ChangeCount(config.ProductId, isSell, int.MaxValue), new Vector2(0.87f, 0.16f), new Vector2(0.975f, 0.84f));
        productRow.CountInput.onEndEdit.AddListener(value => ApplyInput(config.ProductId, isSell, value));
        return productRow;
    }

    private void ChangeCount(string productId, bool isSell, int change)
    {
        Dictionary<string, int> cart = isSell ? _sellCart : _buyCart;
        cart.TryGetValue(productId, out int current);
        int target = change == int.MaxValue ? GetMaxCount(productId, isSell) : change == 0 ? 0 : current + change;
        cart[productId] = Mathf.Clamp(target, 0, GetMaxCount(productId, isSell));
        RefreshUI();
    }

    private void ApplyInput(string productId, bool isSell, string value)
    {
        int.TryParse(value, out int count);
        (isSell ? _sellCart : _buyCart)[productId] = Mathf.Clamp(count, 0, GetMaxCount(productId, isSell));
        RefreshUI();
    }

    private int GetMaxCount(string productId, bool isSell)
    {
        TradeProductConfig config = TradeManager.Instance?.GetConfig(productId);
        if (config == null || InventoryManager.Instance == null) return 0;
        if (isSell) return TradeManager.Instance.GetAvailableCropCount(productId);
        if (!TradeManager.Instance.IsProductUnlocked(productId)) return 0;
        int availableMoney = Mathf.Max(0, InventoryManager.Instance.GetMoney() - GetPurchaseTotal(productId));
        return config.SeedBuyPrice > 0 ? availableMoney / config.SeedBuyPrice : 999;
    }

    private int GetPurchaseTotal(string excludedProductId = null)
    {
        int total = 0;
        foreach (KeyValuePair<string, int> item in _buyCart)
        {
            if (item.Key == excludedProductId) continue;
            TradeProductConfig config = TradeManager.Instance?.GetConfig(item.Key);
            if (config != null) total += item.Value * config.SeedBuyPrice;
        }
        return total;
    }

    private void RefreshUI()
    {
        if (!_isBuilt || TradeManager.Instance == null || InventoryManager.Instance == null) return;
        List<TradeProductConfig> configs = TradeManager.Instance.GetAllConfigs();
        int totalRevenue = 0;
        bool hasItems = false;
        for (int i = 0; i < configs.Count; i++)
        {
            TradeProductConfig config = configs[i];
            if (config == null) continue;
            _sellCart.TryGetValue(config.ProductId, out int sellCount);
            _buyCart.TryGetValue(config.ProductId, out int buyCount);
            sellCount = Mathf.Clamp(sellCount, 0, GetMaxCount(config.ProductId, true));
            buyCount = Mathf.Clamp(buyCount, 0, GetMaxCount(config.ProductId, false));
            _sellCart[config.ProductId] = sellCount;
            _buyCart[config.ProductId] = buyCount;
            totalRevenue += TradeManager.Instance.CalculateSaleRevenue(config.ProductId, sellCount);
            hasItems |= sellCount > 0 || buyCount > 0;

            ProductRow sellRow = _sellRows[config.ProductId];
            float saturation = MarsColonyManager.Instance != null
                ? MarsColonyManager.Instance.GetNutritionSaturation(config.ProductId) * 100f
                : 100f;
            sellRow.InfoText.text = $"<b>{config.DisplayName}</b> · {config.NutritionValue:F0} пит · "
                + $"{TradeManager.Instance.GetAvailableCropCount(config.ProductId)} шт · "
                + $"{TradeManager.Instance.GetSellUnitPrice(config.ProductId)} мон · "
                + $"{TradeManager.Instance.GetMarketStatusText(config.ProductId)} {saturation:F0}%";
            sellRow.CountInput.SetTextWithoutNotify(sellCount.ToString());
            ProductRow buyRow = _buyRows[config.ProductId];
            buyRow.InfoText.text = TradeManager.Instance.IsProductUnlocked(config.ProductId)
                ? $"<b>{config.DisplayName}</b> · {config.SeedBuyPrice} мон./шт."
                : $"<b>{config.DisplayName}</b> · откроется при {config.RequiredDevelopmentPoints:F0} развития";
            buyRow.CountInput.SetTextWithoutNotify(buyCount.ToString());
        }
        int totalPurchase = GetPurchaseTotal();
        _balanceText.text = $"Баланс: <b>{InventoryManager.Instance.GetMoney()} мон.</b>";
        _purchaseTotalText.text = $"Покупка: <color=#FFCC66><b>{totalPurchase} мон.</b></color>   Продажа: <color=#66E6A3><b>+{totalRevenue} мон.</b></color>";
        _okButton.interactable = hasItems && totalPurchase <= InventoryManager.Instance.GetMoney();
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
        text.alignment = alignment;
        text.color = Color.white;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction action, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        SetRect(buttonObject.GetComponent<RectTransform>(), anchorMin, anchorMax);
        buttonObject.GetComponent<Image>().color = new Color(0.18f, 0.42f, 0.55f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(action);
        CreateText(buttonObject.transform, label, 16, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
        return button;
    }

    private void CreateRepeatButton(Transform parent, string label, System.Action action, Vector2 anchorMin, Vector2 anchorMax)
    {
        Button button = CreateButton(parent, label, () => { }, anchorMin, anchorMax);
        button.onClick.RemoveAllListeners();
        HoldRepeatButton repeatButton = button.gameObject.AddComponent<HoldRepeatButton>();
        repeatButton.Configure(action);
    }

    private TMP_InputField CreateInput(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject inputObject = new GameObject("Count", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_InputField));
        inputObject.transform.SetParent(parent, false);
        SetRect(inputObject.GetComponent<RectTransform>(), anchorMin, anchorMax);
        inputObject.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.10f, 0.95f);
        TMP_InputField input = inputObject.GetComponent<TMP_InputField>();
        input.textComponent = CreateText(inputObject.transform, "0", 20, TextAlignmentOptions.Center, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.95f));
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.characterLimit = 4;
        return input;
    }

    private void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
