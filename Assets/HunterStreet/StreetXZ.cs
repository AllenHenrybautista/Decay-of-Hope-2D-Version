using UnityEngine;

// The map is authored in metres on XZ. Convert once before gameplay scripts start.
[DefaultExecutionOrder(-10000)]
public sealed class StreetXZ : MonoBehaviour
{
    public static readonly Quaternion ToEditor =
        Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 0, 45);
    public Transform cameraRig, playerShadow;
    public Transform[] spawns;
    public Material preview, gameplay;
    public Transform[] cars, relays;
    public Renderer rainfall;

    void Awake()
    {
        Quaternion toGame = Quaternion.Inverse(ToEditor);
        transform.rotation = toGame;
        playerShadow.rotation = toGame * playerShadow.rotation;
        cameraRig.rotation = toGame * cameraRig.rotation;
        foreach (var spawn in spawns)
            if (spawn) spawn.position = toGame * spawn.position;
        foreach (var surface in GetComponentsInChildren<MeshRenderer>(true))
            if (surface.sharedMaterial == preview) surface.sharedMaterial = gameplay;
        rainfall.enabled = true;
        Physics2D.SyncTransforms();
    }

    public bool InReach(Vector3 player, int index)
    {
        var car = cars[index];
        if (!car) return false;
        Vector3 local = car.InverseTransformPoint(player);
        float x = Mathf.Max(0, Mathf.Abs(local.x) - 1.85f);
        float z = Mathf.Max(0, Mathf.Abs(local.z) - .86f);
        return x*x + z*z < 1.65f;
    }
}