using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MarsUI : MonoBehaviour
{
    public static MarsUI Instance { get; private set; }

    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private TextMeshProUGUI _populationText;
    [SerializeField] private TextMeshProUGUI _foodSupplyText;
    [SerializeField] private Image _foodSupplyFill;
    [SerializeField] private TextMeshProUGUI _developmentLevelText;
    [SerializeField] private TextMeshProUGUI _developmentProgressText;
    [SerializeField] private Image _developmentProgressFill;
    [SerializeField] private TextMeshProUGUI _demandMultiplierText;
    [SerializeField] private TextMeshProUGUI _colonyStatusText;
    [SerializeField] private Button _closeButton;
    [SerializeField] private Button _openButton;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            if (_closeButton != null) _closeButton.onClick.AddListener(Close);
            if (_openButton != null) _openButton.onClick.AddListener(Open);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        if (MarsColonyManager.Instance != null)
        {
            MarsColonyManager.Instance.OnColonyDataChanged += RefreshUI;
        }
    }

    private void OnDisable()
    {
        if (MarsColonyManager.Instance != null)
        {
            MarsColonyManager.Instance.OnColonyDataChanged -= RefreshUI;
        }
    }

    private void Start()
    {
        if (MarsColonyManager.Instance != null)
        {
            MarsColonyManager.Instance.OnColonyDataChanged += RefreshUI;
        }
        RefreshUI();
    }

    public void Open()
    {
        TradeUI.Instance?.Close();
        RobotManagementUI.Instance?.Close();
        if (_panelRoot != null) _panelRoot.SetActive(true);
        RefreshUI();
    }

    public void Close()
    {
        if (_panelRoot != null) _panelRoot.SetActive(false);
    }

    private void RefreshUI()
    {
        if (MarsColonyManager.Instance == null) return;

        var manager = MarsColonyManager.Instance;

        if (_populationText != null)
        {
            _populationText.text = $"Население: <b><color=#4CD964>👥 {Mathf.RoundToInt(manager.Population)} чел.</color></b>";
        }

        if (_foodSupplyText != null)
        {
            _foodSupplyText.text = $"Еда: <b>{Mathf.RoundToInt(manager.FoodSupply)}%</b> · Редис: <b>{Mathf.RoundToInt(manager.BasicFoodSupply)}%</b>";
        }

        if (_foodSupplyFill != null)
        {
            _foodSupplyFill.fillAmount = manager.FoodSupply / 100f;
            _foodSupplyFill.color = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(0.2f, 0.9f, 0.3f), manager.FoodSupply / 100f);
        }

        if (_developmentLevelText != null)
        {
            _developmentLevelText.text = $"Уровень колонии: <b><color=#FFCC00>{manager.GetLevel()} ({manager.GetLevelTitle()})</color></b>";
        }

        if (_developmentProgressText != null)
        {
            _developmentProgressText.text = $"Развитие: {manager.DevelopmentPoints:F0} / {manager.DevelopmentCap:F0}\n{manager.GetDevelopmentRequirementText()}";
        }

        if (_developmentProgressFill != null)
        {
            _developmentProgressFill.fillAmount = manager.GetLevelProgressRatio();
        }

        if (_demandMultiplierText != null)
        {
            _demandMultiplierText.text = $"Множитель объема торговли: <b><color=#5AC8FA>x{manager.GetDemandMultiplier():F1}</color></b>";
        }

        if (_colonyStatusText != null)
        {
            _colonyStatusText.text = $"Статус: {manager.GetColonyStatusText()}";
        }
    }
}
