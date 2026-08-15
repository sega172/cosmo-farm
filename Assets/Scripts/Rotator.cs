using UnityEngine;

public class Rotator : MonoBehaviour
{
    [SerializeField] private Vector3 _axis;

    void Update()
    {
        transform.Rotate(_axis *  Time.deltaTime);
    }
}
