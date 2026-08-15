using DG.Tweening;
using UnityEngine;

public class Shuttle : MonoBehaviour
{
    [SerializeField] private Transform door;
    [SerializeField] private Vector3 doorOpenedEuler;
    [SerializeField] private Vector3 doorClosedEuler;

    [SerializeField] private Transform plasma;
    [SerializeField] private float plasmaEnabledZ;

    private Sequence animation;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) ReadyForFly();
        if (Input.GetKeyDown(KeyCode.Alpha2)) Stand();
    }


    public void ReadyForFly()
    {
        if(animation != null) 
            animation.Kill();

        animation = DOTween.Sequence();

        //seq.Append(door.DOLocalRotate(doorClosedEuler, 0.5f).SetEase(Ease.InQuad).From(doorOpenedEuler));
        animation.Append(door.DOLocalRotate(doorClosedEuler, 0.5f).SetEase(Ease.InQuad));

        animation.Append(plasma.DOScaleZ(plasmaEnabledZ, 3).SetEase(Ease.InBounce));

        animation.PlayForward();
    }

    public void Stand()
    {
        if (animation != null)
            animation.Kill();

        animation = DOTween.Sequence();

        animation.Append(plasma.DOScaleZ(0, 1).SetEase(Ease.InQuad));
        animation.Append(door.DOLocalRotate(doorOpenedEuler, 1, RotateMode.Fast).SetEase(Ease.OutBounce));
        //seq.Append(door.DOLocalRotate(doorOpenedEuler, 1, RotateMode.Fast).SetEase(Ease.OutBounce).From(doorClosedEuler));

        animation.PlayForward();
    }
}
