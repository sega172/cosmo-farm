using TMPro;
using UnityEngine;

public class EnergyUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _energyText;

    private void OnEnable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.OnEnergyChanged += UpdateUI;
        }
    }

    private void OnDisable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.OnEnergyChanged -= UpdateUI;
        }
    }

    private void Start()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.OnEnergyChanged += UpdateUI;
            UpdateUI(
                EnergyManager.Instance.CurrentEnergy, 
                EnergyManager.Instance.MaxEnergy, 
                EnergyManager.Instance.ProductionRate, 
                EnergyManager.Instance.ConsumptionRate
            );
        }
    }

    private void UpdateUI(float current, float max, float production, float consumption)
    {
        if (_energyText == null) return;

        float netChange = production - consumption;
        string balanceSign = netChange > 0f ? "+" : "";
        string balanceText = $"{balanceSign}{netChange:F1} ед/с";

        string colorTag = "<color=#FFFFFF>"; // Белый по умолчанию
        if (current <= 0f && netChange < 0f)
        {
            colorTag = "<color=#FF3B30>"; // Красный при дефиците
        }
        else if (netChange > 0f && current < max)
        {
            colorTag = "<color=#34C759>"; // Зелёный при накоплении
        }

        _energyText.text = $"Энергосеть: {colorTag}{Mathf.RoundToInt(current)}</color> / {Mathf.RoundToInt(max)} ед.\nБаланс: {colorTag}{balanceText}</color>";
    }
}
