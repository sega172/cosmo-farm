using UnityEngine;

public class PlatformSector : MonoBehaviour
{
    private Vector2Int _coordinates;

    public Vector2Int Coordinates => _coordinates;

    public void Configure(Vector2Int coordinates)
    {
        _coordinates = coordinates;
    }
}
