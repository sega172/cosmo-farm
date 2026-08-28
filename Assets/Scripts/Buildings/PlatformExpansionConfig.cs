using UnityEngine;

[CreateAssetMenu(fileName = "PlatformExpansionConfig", menuName = "CosmoFarm/PlatformExpansionConfig")]
public class PlatformExpansionConfig : ScriptableObject
{
    [SerializeField] private int _baseSectorCost = 1400;
    [SerializeField] private float _costGrowthMultiplier = 1.6f;

    public int BaseSectorCost => Mathf.Max(0, _baseSectorCost);
    public float CostGrowthMultiplier => Mathf.Max(1f, _costGrowthMultiplier);

    public int GetSectorCost(int purchasedSectorCount)
    {
        return Mathf.RoundToInt(BaseSectorCost * Mathf.Pow(CostGrowthMultiplier, Mathf.Max(0, purchasedSectorCount)));
    }
}
