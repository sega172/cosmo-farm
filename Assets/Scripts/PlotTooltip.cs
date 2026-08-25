using TMPro;
using UnityEngine;

public class PlotTooltip : MonoBehaviour
{
    public static PlotTooltip Instance { get; private set; }

    [SerializeField] private TextMeshProUGUI _label;

    private RectTransform _rectTransform;

    private void Awake()
    {
        Instance = this;
        _rectTransform = GetComponent<RectTransform>();
        gameObject.SetActive(false);
    }

    private void Update()
    {
        _rectTransform.position = Input.mousePosition + new Vector3(15f, -15f, 0f);
    }

    public void Show(string text)
    {
        _label.text = text;
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
