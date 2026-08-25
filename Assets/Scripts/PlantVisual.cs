using DG.Tweening;
using UnityEngine;

public class PlantVisual : MonoBehaviour
{
    [SerializeField] private Renderer _renderer;
    [SerializeField] private Material _readyMaterial;

    private void Awake()
    {
        if (_renderer == null)
            _renderer = GetComponentInChildren<Renderer>();
    }

    private void Start()
    {
        transform.localScale = Vector3.one * 0.15f;
        transform.DOScale(Vector3.one * 0.7f, 1.5f).SetEase(Ease.OutBack);
    }

    public void SetReady()
    {
        if (_renderer != null && _readyMaterial != null)
            _renderer.material = _readyMaterial;

        transform.DOScale(Vector3.one, 0.4f).SetEase(Ease.OutBack);
    }
}
