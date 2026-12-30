using UnityEngine;

[DisallowMultipleComponent]
public sealed class CinematicTrigger : MonoBehaviour
{
    public enum When { Manual, SceneStart, PlayerEnter, Pickup }
    public When trigger;
    public CinematicSequence sequence;
    public WorldPickup pickup;
    private bool pending;

    public void Fire() => pending = true;

    private void OnEnable()
    {
        if (trigger == When.Pickup && pickup) pickup.Collected += Fire;
    }
    private void Start()
    {
        if (trigger == When.SceneStart) Fire();
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (trigger == When.PlayerEnter && other.GetComponentInParent<PlayerStats>()) Fire();
    }
    private void Update()
    {
        if (!pending || !sequence || !sequence.director || !sequence.director.session.Playing) return;
        pending = false;
        sequence.TryPlay();
    }
    private void OnDisable()
    {
        if (pickup) pickup.Collected -= Fire;
        pending = false;
    }
}
