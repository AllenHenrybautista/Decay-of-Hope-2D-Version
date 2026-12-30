using UnityEngine;

public sealed class StreetHouse : MonoBehaviour
{
    [Tooltip("Double-click to edit the shared layout in Prefab Mode.")]
    public StreetRoom interior;
    [Tooltip("Floor 2 first. The ground floor is Interior above.")]
    public StreetRoom[] upperFloors;
    public int FloorCount => 1 + (upperFloors?.Length ?? 0);
    public StreetRoom GetFloor(int floor) => floor == 0 ? interior :
        floor > 0 && floor < FloorCount ? upperFloors[floor-1] : null;
    public Vector2 doorOffset = new Vector2(-.707107f,-.707107f);
    public Transform entrance;
    public Vector3 Door => entrance ? entrance.position : transform.TransformPoint(doorOffset);
}

