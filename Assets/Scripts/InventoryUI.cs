using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _moneyText;
    [SerializeField] private GameObject _warehousePanel;
    [SerializeField] private TextMeshProUGUI _warehouseContentText;
    [SerializeField] private Button _openWarehouseButton;
    [SerializeField] private Button _closeWarehouseButton;
    [SerializeField] private Button _seedsTabButton;
    [SerializeField] private Button _cropsTabButton;

    private bool _showSeeds = true;
    private bool _isSubscribed;

    private void OnEnable()
    {
        Subscribe();
        Warehouse.StorageChanged += UpdateUI;
        AddButtonListeners();
        UpdateUI();
    }

    private void Start()
    {
        Subscribe();
        if (_warehousePanel != null)
        {
            _warehousePanel.SetActive(false);
            var img = _warehousePanel.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                img.raycastTarget = false;
            }
        }

        UpdateUI();
    }

    private void OnDisable()
    {
        Warehouse.StorageChanged -= UpdateUI;
        Unsubscribe();
        RemoveButtonListeners();
    }

    private void Subscribe()
    {
        if (_isSubscribed || InventoryManager.Instance == null) return;
        InventoryManager.Instance.OnInventoryChanged += UpdateUI;
        _isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged -= UpdateUI;
        }
        _isSubscribed = false;
    }

    public void OpenWarehouse()
    {
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.OpenPanel(_warehousePanel, CloseWarehouse);
        }
        else
        {
            _warehousePanel?.SetActive(true);
        }
        ShowSeeds();
    }

    public void CloseWarehouse()
    {
        _warehousePanel?.SetActive(false);
    }

    private void ClosePanelRequested()
    {
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.CloseActivePanel();
        }
        else
        {
            CloseWarehouse();
        }
    }

    public void ShowSeeds()
    {
        _showSeeds = true;
        UpdateUI();
    }

    public void ShowCrops()
    {
        _showSeeds = false;
        UpdateUI();
    }

    private void AddButtonListeners()
    {
        _openWarehouseButton?.onClick.AddListener(OpenWarehouse);
        _closeWarehouseButton?.onClick.AddListener(ClosePanelRequested);
        _seedsTabButton?.onClick.AddListener(ShowSeeds);
        _cropsTabButton?.onClick.AddListener(ShowCrops);
    }

    private void RemoveButtonListeners()
    {
        _openWarehouseButton?.onClick.RemoveListener(OpenWarehouse);
        _closeWarehouseButton?.onClick.RemoveListener(ClosePanelRequested);
        _seedsTabButton?.onClick.RemoveListener(ShowSeeds);
        _cropsTabButton?.onClick.RemoveListener(ShowCrops);
    }

    private void UpdateUI()
    {
        if (InventoryManager.Instance == null) return;

        if (_moneyText != null)
        {
            _moneyText.text = $"Монеты: <color=#FFD65A>{InventoryManager.Instance.GetMoney()}</color>";
        }

        if (_warehouseContentText == null) return;

        List<TradeProductConfig> configs = TradeManager.Instance?.GetAllConfigs();
        if (configs == null) return;

        var content = new StringBuilder();
        for (int i = 0; i < configs.Count; i++)
        {
            TradeProductConfig config = configs[i];
            if (config == null) continue;

            int amount = _showSeeds
                ? LogisticsNetwork.GetTotalAmount(LogisticsResourceType.Seed, config.ProductId)
                    + InventoryManager.Instance.GetSeedCount(config.ProductId)
                : LogisticsNetwork.GetTotalAmount(LogisticsResourceType.Crop, config.ProductId);

            content.Append(config.DisplayName);
            content.Append("  <color=#A9D8B2>");
            content.Append(amount);
            content.AppendLine(" шт.</color>");
        }

        if (!_showSeeds)
        {
            content.Append("Биотопливо  <color=#7EE8A2>");
            content.Append(InventoryManager.Instance.GetBiofuelCount());
            content.AppendLine(" ед.</color>");
        }

        _warehouseContentText.text = content.ToString().TrimEnd();
        SetTabVisuals();
    }

    private void SetTabVisuals()
    {
        SetButtonColor(_seedsTabButton, _showSeeds);
        SetButtonColor(_cropsTabButton, !_showSeeds);
    }

    private void SetButtonColor(Button button, bool selected)
    {
        if (button == null) return;

        ColorBlock colors = button.colors;
        colors.normalColor = selected
            ? new Color(0.25f, 0.55f, 0.35f, 1f)
            : new Color(0.18f, 0.24f, 0.22f, 1f);
        button.colors = colors;
    }


}
