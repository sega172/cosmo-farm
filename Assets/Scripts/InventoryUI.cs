using TMPro;
using UnityEngine;

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _inventoryText;
    [SerializeField] private string _cropId = "redis";

    private void OnEnable()
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged += UpdateUI;
        }
    }

    private void OnDisable()
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged -= UpdateUI;
        }
    }

    private void Start()
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged += UpdateUI;
        }
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (_inventoryText == null || InventoryManager.Instance == null) return;

        int money = InventoryManager.Instance.GetMoney();
        int crops = InventoryManager.Instance.GetCropCount(_cropId);
        int seeds = InventoryManager.Instance.GetSeedCount(_cropId);

        _inventoryText.text = $"<b>Склад</b>\nМонеты: <color=#FFD700>💰 {money}</color>\nРедис: <color=#34C759>{crops}</color> шт.\nСемена: <color=#FFCC00>{seeds}</color> шт.";
    }
}
