using System;
using System.Collections.Generic;
using UnityEngine;

public class RobotChargingStation : MonoBehaviour, IEnergyConsumer, IBuildingContextActionProvider,
    IBuildingStatePersistence, IRobotChargingPoint
{
    [SerializeField] private float _energyCostPerRobotPerSec = 2f;
    [SerializeField] private float _chargeSpeedPerSec = 20f;
    [SerializeField] private float _slotSpacing = 2.2f;
    [SerializeField] private Material _idleMaterial;
    [SerializeField] private Material _chargingMaterial;

    private readonly Robot[] _slots = new Robot[9];
    private readonly Renderer[] _slotRenderers = new Renderer[9];
    private bool _hasPower = true;
    private BuildingCondition _condition;

    public float ConsumptionRate => ActiveChargingCount * _energyCostPerRobotPerSec;
    public bool IsConsuming => ActiveChargingCount > 0 && HasPower;
    public bool HasPower => _hasPower && (_condition == null || _condition.CanOperate);
    public bool IsChargingAvailable => HasPower;
    public float ChargeSpeedPerSec => Mathf.Max(0.01f, _chargeSpeedPerSec);
    public int TotalSlots => 9;

    public int OccupiedSlotsCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null) count++;
            }
            return count;
        }
    }

    public int ActiveChargingCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && _slots[i].CurrentBattery < _slots[i].MaxBattery) count++;
            }
            return count;
        }
    }

    public string PersistenceKey => "charging_station";

    private void Awake()
    {
        _condition = GetComponent<BuildingCondition>();
        InitializeSlotRenderers();
    }

    private void OnEnable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterConsumer(this);
        }
    }

    private void Start()
    {
        if (_condition == null) _condition = GetComponent<BuildingCondition>();
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.RegisterConsumer(this);
        }
        UpdateSlotMaterials();
    }

    private void Update()
    {
        if (HasPower)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                Robot robot = _slots[i];
                if (robot == null) continue;

                if (robot.State == RobotState.Discharged)
                {
                    _slots[i] = null;
                    continue;
                }

                if (robot.State == RobotState.Charging)
                {
                    robot.AddBattery(ChargeSpeedPerSec * Time.deltaTime);

                    if (robot.CurrentBattery >= robot.MaxBattery)
                    {
                        robot.CompleteCharging();
                        _slots[i] = null;
                    }
                }
            }
        }

        UpdateSlotMaterials();
    }

    private void OnDisable()
    {
        if (EnergyManager.Instance != null)
        {
            EnergyManager.Instance.UnregisterConsumer(this);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] != null)
            {
                if (_slots[i].State == RobotState.Charging)
                {
                    _slots[i].CancelTask();
                }
                _slots[i] = null;
            }
        }
    }

    public void OnEnergyStateChanged(bool hasEnergy)
    {
        _hasPower = hasEnergy;
    }

    public bool HasFreeSlot()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] == null) return true;
        }
        return false;
    }

    public bool TryReserveSlot(Robot robot, out int slotIndex, out Vector3 worldPos)
    {
        slotIndex = -1;
        worldPos = transform.position;

        if (robot == null) return false;

        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] == robot)
            {
                slotIndex = i;
                worldPos = GetSlotWorldPosition(i);
                return true;
            }
        }

        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] == null)
            {
                _slots[i] = robot;
                slotIndex = i;
                worldPos = GetSlotWorldPosition(i);
                return true;
            }
        }

        return false;
    }

    public void ReleaseSlot(Robot robot)
    {
        if (robot == null) return;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] == robot)
            {
                _slots[i] = null;
            }
        }
        UpdateSlotMaterials();
    }

    public bool IsSlotReservedBy(Robot robot)
    {
        if (robot == null) return false;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] == robot) return true;
        }
        return false;
    }

    public Vector3 GetSlotWorldPosition(int slotIndex)
    {
        int col = (slotIndex % 3) - 1;
        int row = (slotIndex / 3) - 1;
        Vector3 localOffset = new Vector3(col * _slotSpacing, 0.1f, row * _slotSpacing);
        return transform.TransformPoint(localOffset);
    }

    public void CollectContextActions(List<BuildingContextAction> actions)
    {
        if (actions == null) return;
        actions.Add(new BuildingContextAction($"СЛОТЫ: {OccupiedSlotsCount}/9 ЗАНЯТО", null, false));
        actions.Add(new BuildingContextAction($"ПОТРЕБЛЕНИЕ: {ConsumptionRate:F1} ЕД/С", null, false));
    }

    public string CaptureBuildingState()
    {
        return JsonUtility.ToJson(new ChargingStationSaveData { occupiedCount = OccupiedSlotsCount });
    }

    public void RestoreBuildingState(string json)
    {
    }

    private void InitializeSlotRenderers()
    {
        for (int row = -1; row <= 1; row++)
        {
            for (int col = -1; col <= 1; col++)
            {
                int index = (row + 1) * 3 + (col + 1);
                Transform pad = transform.Find($"SlotPad_{col + 1}_{row + 1}");
                if (pad != null)
                {
                    _slotRenderers[index] = pad.GetComponent<Renderer>();
                }
            }
        }
    }

    private void UpdateSlotMaterials()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slotRenderers[i] == null) continue;

            bool isCharging = _slots[i] != null && _slots[i].State == RobotState.Charging;
            Material targetMat = isCharging ? _chargingMaterial : _idleMaterial;

            if (targetMat != null && _slotRenderers[i].sharedMaterial != targetMat)
            {
                _slotRenderers[i].sharedMaterial = targetMat;
            }
        }
    }

    [Serializable]
    private class ChargingStationSaveData
    {
        public int occupiedCount;
    }
}
