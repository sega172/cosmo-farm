using System.Collections.Generic;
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

    private TextMeshProUGUI _totalRobotsText;
    private Dictionary<RobotRole, TextMeshProUGUI> _roleCountTexts = new Dictionary<RobotRole, TextMeshProUGUI>();
    private TMP_FontAsset _uiFont;
    private bool _isSubscribed;
    private bool _isBuilt;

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

    private void BuildUI()
    {
        if (_isBuilt) return;

        if (_robotListText != null)
        {
            _uiFont = _robotListText.font;
            _robotListText.gameObject.SetActive(false);
        }
        if (_cycleRoleButton != null) _cycleRoleButton.gameObject.SetActive(false);
        if (_selectNextRobotButton != null) _selectNextRobotButton.gameObject.SetActive(false);

        if (_closeButton != null)
        {
            RectTransform closeRect = _closeButton.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.88f, 0.88f);
            closeRect.anchorMax = new Vector2(0.96f, 0.96f);
            closeRect.offsetMin = Vector2.zero;
            closeRect.offsetMax = Vector2.zero;
        }

        if (_buyRobotCostText != null)
        {
            RectTransform costRect = _buyRobotCostText.GetComponent<RectTransform>();
            costRect.anchorMin = new Vector2(0.05f, 0.18f);
            costRect.anchorMax = new Vector2(0.95f, 0.25f);
            costRect.offsetMin = Vector2.zero;
            costRect.offsetMax = Vector2.zero;
            _buyRobotCostText.alignment = TextAlignmentOptions.Center;
        }
        if (_buyRobotButton != null)
        {
            RectTransform buyRect = _buyRobotButton.GetComponent<RectTransform>();
            buyRect.anchorMin = new Vector2(0.05f, 0.05f);
            buyRect.anchorMax = new Vector2(0.95f, 0.15f);
            buyRect.offsetMin = Vector2.zero;
            buyRect.offsetMax = Vector2.zero;
        }

        CreateText(_panelRoot.transform, "УПРАВЛЕНИЕ РОБОТАМИ", 22f, TextAlignmentOptions.Left, new Vector2(0.05f, 0.88f), new Vector2(0.85f, 0.96f));

        _totalRobotsText = CreateText(_panelRoot.transform, "Всего ботов: 0 шт.", 16f, TextAlignmentOptions.Left, new Vector2(0.05f, 0.80f), new Vector2(0.95f, 0.87f));

        CreateRoleRow(RobotRole.Universal, "Универсалы", 0.65f, 0.73f);
        CreateRoleRow(RobotRole.Cleaner, "Очистители", 0.54f, 0.62f);
        CreateRoleRow(RobotRole.Farmer, "Фермеры", 0.43f, 0.51f);
        CreateRoleRow(RobotRole.Engineer, "Инженеры", 0.32f, 0.40f);

        _isBuilt = true;
    }

    private void CreateRoleRow(RobotRole role, string displayName, float yMin, float yMax)
    {
        CreateText(_panelRoot.transform, displayName, 16f, TextAlignmentOptions.Left, new Vector2(0.05f, yMin), new Vector2(0.45f, yMax));

        if (role != RobotRole.Universal)
        {
            CreateButton(_panelRoot.transform, "-", () => MoveRoleToUniversal(role), new Vector2(0.50f, yMin), new Vector2(0.60f, yMax));

            var countText = CreateText(_panelRoot.transform, "0", 16f, TextAlignmentOptions.Center, new Vector2(0.62f, yMin), new Vector2(0.78f, yMax));
            _roleCountTexts[role] = countText;

            CreateButton(_panelRoot.transform, "+", () => MoveUniversalToRole(role), new Vector2(0.80f, yMin), new Vector2(0.90f, yMax));
        }
        else
        {
            var countText = CreateText(_panelRoot.transform, "0", 16f, TextAlignmentOptions.Center, new Vector2(0.62f, yMin), new Vector2(0.78f, yMax));
            _roleCountTexts[role] = countText;
        }
    }

    private RectTransform CreatePanel(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private TextMeshProUGUI CreateText(Transform parent, string text, float fontSize, TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.color = Color.white;
        if (_uiFont != null) tmp.font = _uiFont;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return tmp;
    }

    private Button CreateButton(Transform parent, string label, System.Action onClick, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = new Color(0.18f, 0.24f, 0.32f, 0.9f);
        Button btn = go.GetComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        CreateText(go.transform, label, 14f, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return btn;
    }

    private void RefreshUI()
    {
        if (RobotManager.Instance == null) return;

        BuildUI();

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
            { RobotRole.Engineer, 0 }
        };

        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] != null)
            {
                counts[robots[i].CurrentRole]++;
            }
        }

        foreach (var pair in _roleCountTexts)
        {
            if (pair.Value != null)
            {
                pair.Value.text = pair.Key == RobotRole.Universal
                    ? $"<b>{counts[pair.Key]}</b>"
                    : counts[pair.Key].ToString();
            }
        }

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
}
