using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RobotManagementUI : MonoBehaviour
{
    public static RobotManagementUI Instance { get; private set; }

    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private TextMeshProUGUI _robotListText;
    [SerializeField] private TextMeshProUGUI _buyRobotCostText;
    [SerializeField] private Button _buyRobotButton;
    [SerializeField] private Button _openButton;
    [SerializeField] private Button _closeButton;
    [SerializeField] private Button _cycleRoleButton;
    [SerializeField] private Button _selectNextRobotButton;

    private int _selectedRobotIndex;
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

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Start()
    {
        Subscribe();
        RefreshUI();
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

    public void CycleSelectedRobotRole()
    {
        if (RobotManager.Instance == null) return;
        var robots = RobotManager.Instance.Robots;
        if (robots.Count == 0) return;

        if (_selectedRobotIndex < 0 || _selectedRobotIndex >= robots.Count)
        {
            _selectedRobotIndex = 0;
        }

        Robot robot = robots[_selectedRobotIndex];
        if (robot == null) return;

        RobotRole nextRole = robot.CurrentRole switch
        {
            RobotRole.Cleaner => RobotRole.Farmer,
            RobotRole.Farmer => RobotRole.Engineer,
            RobotRole.Engineer => RobotRole.Universal,
            RobotRole.Universal => RobotRole.Cleaner,
            _ => RobotRole.Universal
        };

        robot.SetRole(nextRole);
        RefreshUI();
    }

    public void BuyRobotClicked()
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

    public void SelectNextRobot()
    {
        if (RobotManager.Instance == null || RobotManager.Instance.Robots.Count == 0) return;

        _selectedRobotIndex = (_selectedRobotIndex + 1) % RobotManager.Instance.Robots.Count;
        RefreshUI();
    }

    private void SetupListeners()
    {
        if (_openButton != null) _openButton.onClick.AddListener(Open);
        if (_closeButton != null) _closeButton.onClick.AddListener(ClosePanelRequested);
        if (_buyRobotButton != null) _buyRobotButton.onClick.AddListener(BuyRobotClicked);
        if (_cycleRoleButton != null) _cycleRoleButton.onClick.AddListener(CycleSelectedRobotRole);
        if (_selectNextRobotButton != null) _selectNextRobotButton.onClick.AddListener(SelectNextRobot);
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

    private void RefreshUI()
    {
        if (RobotManager.Instance == null) return;

        var robots = RobotManager.Instance.Robots;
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

        if (_robotListText != null)
        {
            if (robots.Count == 0)
            {
                _robotListText.text = "Нет доступных авто-ботов.\nКупите первого робота за монеты.";
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"<b>ПАРК РОБОТОВ ({robots.Count} шт.)</b>");

            for (int i = 0; i < robots.Count; i++)
            {
                Robot robot = robots[i];
                if (robot == null) continue;

                string selectedMarker = i == _selectedRobotIndex ? "> " : "  ";
                string roleName = robot.GetRoleNameRu();
                string stateText = robot.State switch
                {
                    RobotState.Idle => "<color=#8E8E93>Ожидание</color>",
                    RobotState.MovingToTask => "<color=#5AC8FA>В пути</color>",
                    RobotState.Working => "<color=#34C759>Работает</color>",
                    _ => string.Empty
                };

                sb.AppendLine($"{selectedMarker}<b>Бот #{i + 1}</b> — Роль: <color=#FFCC00>[{roleName}]</color> ({stateText})");
            }

            _robotListText.text = sb.ToString();
        }
    }
}
