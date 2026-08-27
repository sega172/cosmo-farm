using UnityEngine;
using UnityEngine.UI;

public class PanelManager : MonoBehaviour
{
    public static PanelManager Instance { get; private set; }

    [SerializeField] private RectTransform _staticGroup;
    [SerializeField] private RectTransform _overlayGroup;

    private GameObject _clickBlocker;
    private GameObject _currentActivePanel;
    private System.Action _currentCloseAction;

    public RectTransform StaticGroup => _staticGroup;
    public RectTransform OverlayGroup => _overlayGroup;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            InitializeHierarchy();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void OpenPanel(GameObject panel, System.Action closeAction)
    {
        if (panel == null) return;
        if (_currentActivePanel == panel) return;

        CloseActivePanel();

        _currentActivePanel = panel;
        _currentCloseAction = closeAction;

        panel.SetActive(true);
        panel.transform.SetParent(_overlayGroup, false);
        
        _clickBlocker.SetActive(true);
        _clickBlocker.transform.SetAsLastSibling();
        panel.transform.SetAsLastSibling();

        var tooltip = _overlayGroup.Find("PlotTooltip");
        if (tooltip != null)
        {
            tooltip.SetAsLastSibling();
        }
    }

    public void CloseActivePanel()
    {
        if (_currentActivePanel == null) return;

        var closeAction = _currentCloseAction;
        
        _currentActivePanel = null;
        _currentCloseAction = null;
        _clickBlocker.SetActive(false);

        closeAction?.Invoke();
    }

    public bool IsAnyPanelOpen()
    {
        return _currentActivePanel != null;
    }

    private void InitializeHierarchy()
    {
        var canvasGO = GameObject.Find("Canvas");
        if (canvasGO == null)
        {
            return;
        }

        if (_staticGroup == null)
        {
            var staticGO = GameObject.Find("StaticUI");
            if (staticGO == null)
            {
                staticGO = new GameObject("StaticUI", typeof(RectTransform));
                staticGO.transform.SetParent(canvasGO.transform, false);
                Stretch(staticGO.GetComponent<RectTransform>());
            }
            _staticGroup = staticGO.GetComponent<RectTransform>();
        }

        if (_overlayGroup == null)
        {
            var overlayGO = GameObject.Find("OverlayUI");
            if (overlayGO == null)
            {
                overlayGO = new GameObject("OverlayUI", typeof(RectTransform));
                overlayGO.transform.SetParent(canvasGO.transform, false);
                Stretch(overlayGO.GetComponent<RectTransform>());
            }
            _overlayGroup = overlayGO.GetComponent<RectTransform>();
        }

        _staticGroup.SetAsFirstSibling();
        _overlayGroup.SetAsLastSibling();

        var blockerGO = new GameObject("ClickBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        blockerGO.transform.SetParent(_overlayGroup, false);
        var blockerRect = blockerGO.GetComponent<RectTransform>();
        Stretch(blockerRect);

        var blockerImage = blockerGO.GetComponent<Image>();
        blockerImage.color = new Color(0f, 0f, 0f, 0.2f);
        
        var blockerButton = blockerGO.GetComponent<Button>();
        blockerButton.onClick.AddListener(CloseActivePanel);

        _clickBlocker = blockerGO;
        _clickBlocker.SetActive(false);

        MovePanelsToGroups(canvasGO);
    }

    private void MovePanelsToGroups(GameObject canvasGO)
    {
        var staticNames = new System.Collections.Generic.HashSet<string> {
            "CameraControlsPanel",
            "EnergyPanel",
            "MoneyPanel",
            "MarsButton",
            "OpenRobotButton",
            "WarehouseButton",
            "DebugResetButton",
            "EventPanel"
        };

        var overlayNames = new System.Collections.Generic.HashSet<string> {
            "WarehousePanel",
            "TradePanel",
            "RobotPanel",
            "MarsPanel"
        };

        var children = new System.Collections.Generic.List<Transform>();
        foreach (Transform child in canvasGO.transform)
        {
            children.Add(child);
        }

        foreach (Transform child in children)
        {
            if (staticNames.Contains(child.name))
            {
                child.SetParent(_staticGroup, false);
            }
            else if (overlayNames.Contains(child.name))
            {
                child.SetParent(_overlayGroup, false);
            }
            else if (child.name == "PlotTooltip")
            {
                child.SetParent(_overlayGroup, false);
                child.SetAsLastSibling();
            }
        }
    }

    private void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
