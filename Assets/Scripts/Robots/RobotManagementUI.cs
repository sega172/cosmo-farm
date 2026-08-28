using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RobotManagementUI : MonoBehaviour
{
    public static RobotManagementUI Instance { get; private set; }

    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private TextMeshProUGUI _buyRobotCostText;
    [SerializeField] private Button _buyRobotButton;
    [SerializeField] private Button _openButton;
    [SerializeField] private Button _closeButton;

    [SerializeField] private TextMeshProUGUI _totalRobotsText;
    [SerializeField] private TextMeshProUGUI _universalCountText;
    [SerializeField] private TextMeshProUGUI _cleanerCountText;
    [SerializeField] private TextMeshProUGUI _farmerCountText;
    [SerializeField] private TextMeshProUGUI _engineerCountText;
    [SerializeField] private TextMeshProUGUI _carrierCountText;

    [SerializeField] private Button _cleanerMinusButton;
    [SerializeField] private Button _cleanerPlusButton;
    [SerializeField] private Button _farmerMinusButton;
    [SerializeField] private Button _farmerPlusButton;
    [SerializeField] private Button _engineerMinusButton;
    [SerializeField] private Button _engineerPlusButton;
    [SerializeField] private Button _carrierMinusButton;
    [SerializeField] private Button _carrierPlusButton;

    private bool _isSubscribed;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            SetupListeners();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        Subscribe();
        RefreshUI();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    public void Open()
    {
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

    public void RefreshUI()
    {
        if (RobotManager.Instance == null) return;

        var robots = RobotManager.Instance.Robots;
        int totalCount = robots.Count;

        if (_totalRobotsText != null)
        {
            _totalRobotsText.text = $"Всего ботов: <color=#5AC8FA>{totalCount}</color> шт.";
        }

        Dictionary<RobotRole, int> counts = new Dictionary<RobotRole, int>
        {
            { RobotRole.Universal, 0 },
            { RobotRole.Cleaner, 0 },
            { RobotRole.Farmer, 0 },
            { RobotRole.Engineer, 0 },
            { RobotRole.Carrier, 0 }
        };

        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] != null)
            {
                counts[robots[i].CurrentRole]++;
            }
        }

        if (_universalCountText != null) _universalCountText.text = $"<b>{counts[RobotRole.Universal]}</b>";
        if (_cleanerCountText != null) _cleanerCountText.text = counts[RobotRole.Cleaner].ToString();
        if (_farmerCountText != null) _farmerCountText.text = counts[RobotRole.Farmer].ToString();
        if (_engineerCountText != null) _engineerCountText.text = counts[RobotRole.Engineer].ToString();
        if (_carrierCountText != null) _carrierCountText.text = counts[RobotRole.Carrier].ToString();

        int cost = RobotManager.Instance.GetNextRobotCost();
        int money = InventoryManager.Instance != null ? InventoryManager.Instance.GetMoney() : 0;

        if (_buyRobotCostText != null)
        {
            _buyRobotCostText.text = $"Купить бота: <color=#FFD700>{cost} монет</color>";
        }

        if (_buyRobotButton != null)
        {
            _buyRobotButton.interactable = money >= cost;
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

    private void BuyRobotClicked()
    {
        if (RobotManager.Instance != null)
        {
            bool bought = RobotManager.Instance.BuyNewRobot(RobotRole.Universal);
            if (bought)
            {
                RefreshUI();
            }
        }
    }

    private void MoveUniversalToRole(RobotRole targetRole)
    {
        if (RobotManager.Instance == null) return;
        var robots = RobotManager.Instance.Robots;

        Robot universalRobot = null;
        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] != null && robots[i].CurrentRole == RobotRole.Universal)
            {
                universalRobot = robots[i];
                break;
            }
        }

        if (universalRobot != null)
        {
            universalRobot.SetRole(targetRole);
            RefreshUI();
        }
    }

    private void MoveRoleToUniversal(RobotRole currentRole)
    {
        if (RobotManager.Instance == null) return;
        var robots = RobotManager.Instance.Robots;

        Robot targetRobot = null;
        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] != null && robots[i].CurrentRole == currentRole)
            {
                targetRobot = robots[i];
                break;
            }
        }

        if (targetRobot != null)
        {
            targetRobot.SetRole(RobotRole.Universal);
            RefreshUI();
        }
    }

    private void SetupListeners()
    {
        if (_openButton != null) _openButton.onClick.AddListener(Open);
        if (_closeButton != null) _closeButton.onClick.AddListener(ClosePanelRequested);
        if (_buyRobotButton != null) _buyRobotButton.onClick.AddListener(BuyRobotClicked);

        if (_cleanerMinusButton != null) _cleanerMinusButton.onClick.AddListener(() => MoveRoleToUniversal(RobotRole.Cleaner));
        if (_cleanerPlusButton != null) _cleanerPlusButton.onClick.AddListener(() => MoveUniversalToRole(RobotRole.Cleaner));

        if (_farmerMinusButton != null) _farmerMinusButton.onClick.AddListener(() => MoveRoleToUniversal(RobotRole.Farmer));
        if (_farmerPlusButton != null) _farmerPlusButton.onClick.AddListener(() => MoveUniversalToRole(RobotRole.Farmer));

        if (_engineerMinusButton != null) _engineerMinusButton.onClick.AddListener(() => MoveRoleToUniversal(RobotRole.Engineer));
        if (_engineerPlusButton != null) _engineerPlusButton.onClick.AddListener(() => MoveUniversalToRole(RobotRole.Engineer));

        if (_carrierMinusButton != null) _carrierMinusButton.onClick.AddListener(() => MoveRoleToUniversal(RobotRole.Carrier));
        if (_carrierPlusButton != null) _carrierPlusButton.onClick.AddListener(() => MoveUniversalToRole(RobotRole.Carrier));
    }

    private void Subscribe()
    {
        if (_isSubscribed || RobotManager.Instance == null || InventoryManager.Instance == null) return;

        RobotManager.Instance.OnRobotsUpdated += RefreshUI;
        InventoryManager.Instance.OnInventoryChanged += RefreshUI;
        _isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed) return;

        if (RobotManager.Instance != null)
        {
            RobotManager.Instance.OnRobotsUpdated -= RefreshUI;
        }
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged -= RefreshUI;
        }
        _isSubscribed = false;
    }
}
