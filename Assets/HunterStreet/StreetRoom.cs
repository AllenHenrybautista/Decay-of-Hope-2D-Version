using UnityEngine;

// Room authoring uses local XY in metres. The anchor supplies the street angle.
public sealed class StreetRoom : MonoBehaviour
{
    public string label;
    public Transform stairs;
    public Transform arrival;
    public Transform exit;
    public Transform search;
    public bool Ready => arrival && exit && search;
}
