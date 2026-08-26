using UnityEngine;
using UnityEngine.UI;

public class ProgressBar : MonoBehaviour
{
    [SerializeField] private Image _fillImage;

    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponentInChildren<Canvas>();
    }

    private void LateUpdate()
    {
        if (Camera.main != null)
        {
            transform.rotation = Camera.main.transform.rotation;
        }
    }

    public void SetProgress(float ratio)
    {
        if (_fillImage != null)
        {
            _fillImage.fillAmount = Mathf.Clamp01(ratio);
        }
    }

    public void SetColor(Color color)
    {
        if (_fillImage != null)
        {
            _fillImage.color = color;
        }
    }

    public void SetVisible(bool visible)
    {
        if (_canvas != null)
        {
            _canvas.gameObject.SetActive(visible);
        }
        else
        {
            gameObject.SetActive(visible);
        }
    }
}
