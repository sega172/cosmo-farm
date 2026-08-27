using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TradeUI : MonoBehaviour
{
    public static TradeUI Instance { get; private set; }

    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private TextMeshProUGUI _cropInfoText;
    [SerializeField] private TextMeshProUGUI _demandText;
    [SerializeField] private TextMeshProUGUI _sellCountText;
    [SerializeField] private TextMeshProUGUI _sellTotalPriceText;
    [SerializeField] private TextMeshProUGUI _seedCountText;
    [SerializeField] private TextMeshProUGUI _seedTotalPriceText;
    [SerializeField] private TextMeshProUGUI _seedTitleText;
    [SerializeField] private TextMeshProUGUI _summaryProfitText;
    [SerializeField] private Button _launchButton;
    [SerializeField] private Button _closeButton;

    [SerializeField] private Button _sellMinusBtn;
    [SerializeField] private Button _sellPlusBtn;
    [SerializeField] private Button _sellMaxBtn;
    [SerializeField] private Button _seedMinusBtn;
    [SerializeField] private Button _seedPlusBtn;
    [SerializeField] private Button _nextProductButton;

    private string _productId = "redis";
    private int _cropsToSell = 0;
    private int _seedsToBuy = 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            SetupButtonListeners();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged += RefreshUI;
        }
        if (TradeManager.Instance != null)
        {
            TradeManager.Instance.OnTradeDataChanged += RefreshUI;
        }
    }

    private void OnDisable()
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged -= RefreshUI;
        }
        if (TradeManager.Instance != null)
        {
            TradeManager.Instance.OnTradeDataChanged -= RefreshUI;
        }
    }

    public void Open()
    {
        MarsUI.Instance?.Close();
        RobotManagementUI.Instance?.Close();
        _cropsToSell = 0;
        _seedsToBuy = 0;
        if (_panelRoot != null) _panelRoot.SetActive(true);
        RefreshUI();
    }

    public void Close()
    {
        if (_panelRoot != null) _panelRoot.SetActive(false);
    }

    public void ChangeSellCount(int delta)
    {
        var config = TradeManager.Instance?.GetConfig(_productId);
        if (config == null || InventoryManager.Instance == null) return;

        int availableCrops = InventoryManager.Instance.GetCropCount(_productId);
        int currentDemand = TradeManager.Instance.GetDemand(_productId);
        int maxAllowed = Mathf.Min(availableCrops, currentDemand);

        _cropsToSell = Mathf.Clamp(_cropsToSell + delta, 0, maxAllowed);
        RefreshUI();
    }

    public void SetMaxSellCount()
    {
        var config = TradeManager.Instance?.GetConfig(_productId);
        if (config == null || InventoryManager.Instance == null) return;

        int availableCrops = InventoryManager.Instance.GetCropCount(_productId);
        int currentDemand = TradeManager.Instance.GetDemand(_productId);
        _cropsToSell = Mathf.Min(availableCrops, currentDemand);
        RefreshUI();
    }

    public void ChangeBuySeedsCount(int delta)
    {
        var config = TradeManager.Instance?.GetConfig(_productId);
        if (config == null || InventoryManager.Instance == null) return;

        int playerMoney = InventoryManager.Instance.GetMoney();
        int maxAffordable = config.SeedBuyPrice > 0 ? playerMoney / config.SeedBuyPrice : 99;

        _seedsToBuy = Mathf.Clamp(_seedsToBuy + delta, 0, maxAffordable);
        RefreshUI();
    }

    public void OnLaunchClicked()
    {
        if (TradeManager.Instance != null)
        {
            bool success = TradeManager.Instance.ExecuteFlightOrder(_productId, _cropsToSell, _seedsToBuy);
            if (success)
            {
                Close();
            }
        }
    }

    public void SelectNextProduct()
    {
        var configs = TradeManager.Instance?.GetAllConfigs();
        if (configs == null || configs.Count == 0) return;

        int currentIndex = configs.FindIndex(config => config != null && config.ProductId == _productId);
        for (int offset = 1; offset <= configs.Count; offset++)
        {
            int nextIndex = (Mathf.Max(0, currentIndex) + offset) % configs.Count;
            if (configs[nextIndex] == null) continue;

            _productId = configs[nextIndex].ProductId;
            _cropsToSell = 0;
            _seedsToBuy = 0;
            RefreshUI();
            return;
        }
    }

    private void SetupButtonListeners()
    {
        if (_closeButton != null) _closeButton.onClick.AddListener(Close);
        if (_launchButton != null) _launchButton.onClick.AddListener(OnLaunchClicked);

        if (_sellMinusBtn != null) _sellMinusBtn.onClick.AddListener(() => ChangeSellCount(-1));
        if (_sellPlusBtn != null) _sellPlusBtn.onClick.AddListener(() => ChangeSellCount(1));
        if (_sellMaxBtn != null) _sellMaxBtn.onClick.AddListener(SetMaxSellCount);

        if (_seedMinusBtn != null) _seedMinusBtn.onClick.AddListener(() => ChangeBuySeedsCount(-1));
        if (_seedPlusBtn != null) _seedPlusBtn.onClick.AddListener(() => ChangeBuySeedsCount(1));
        if (_nextProductButton != null) _nextProductButton.onClick.AddListener(SelectNextProduct);
    }

    private void RefreshUI()
    {
        if (TradeManager.Instance == null || InventoryManager.Instance == null) return;

        var config = TradeManager.Instance.GetConfig(_productId);
        if (config == null) return;

        int availableCrops = InventoryManager.Instance.GetCropCount(_productId);
        int currentDemand = TradeManager.Instance.GetDemand(_productId);
        int playerMoney = InventoryManager.Instance.GetMoney();

        int maxAllowedSell = Mathf.Min(availableCrops, currentDemand);
        _cropsToSell = Mathf.Clamp(_cropsToSell, 0, maxAllowedSell);

        int maxAffordableSeeds = config.SeedBuyPrice > 0 ? playerMoney / config.SeedBuyPrice : 99;
        _seedsToBuy = Mathf.Clamp(_seedsToBuy, 0, maxAffordableSeeds);

        int sellRevenue = _cropsToSell * config.BaseSellPrice;
        int seedCost = _seedsToBuy * config.SeedBuyPrice;
        int netBalance = sellRevenue - seedCost;

        if (_cropInfoText != null)
        {
            _cropInfoText.text = $"Товар: <b>{config.DisplayName}</b> (На складе: {availableCrops} шт., Цена: {config.BaseSellPrice} 💰)";
        }

        if (_demandText != null)
        {
            _demandText.text = $"Потребность Марса: <color=#FF9500><b>{currentDemand} шт.</b></color>";
        }

        if (_sellCountText != null)
        {
            _sellCountText.text = $"{_cropsToSell} шт.";
        }

        if (_sellTotalPriceText != null)
        {
            _sellTotalPriceText.text = $"+{sellRevenue} 💰";
        }

        if (_seedCountText != null)
        {
            _seedCountText.text = $"{_seedsToBuy} шт.";
        }

        if (_seedTitleText != null)
        {
            _seedTitleText.text = $"Семена: {config.DisplayName} · {config.SeedBuyPrice} мон./шт. · доставка шаттлом";
        }

        if (_seedTotalPriceText != null)
        {
            _seedTotalPriceText.text = $"-{seedCost} 💰";
        }

        if (_summaryProfitText != null)
        {
            string sign = netBalance >= 0 ? "+" : "";
            string colorHex = netBalance >= 0 ? "#34C759" : "#FF3B30";
            _summaryProfitText.text = $"Выручка рейса: <color={colorHex}><b>{sign}{netBalance} 💰</b></color>";
        }

        if (_launchButton != null)
        {
            bool canLaunch = (_cropsToSell > 0 || _seedsToBuy > 0) && (seedCost <= playerMoney);
            _launchButton.interactable = canLaunch;
        }
    }
}
