using UnityEngine;

[CreateAssetMenu(fileName = "BatteryConfig", menuName = "CosmoFarm/BatteryConfig")]
public class BatteryConfig : ScriptableObject
{
    [SerializeField] private float _capacity = 500f;

    public float Capacity => _capacity;
}
