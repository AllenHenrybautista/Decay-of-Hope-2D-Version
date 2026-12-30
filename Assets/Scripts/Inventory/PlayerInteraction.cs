using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInput), typeof(PlayerStats), typeof(SurvivalInventory))]
public sealed class PlayerInteraction : MonoBehaviour
{
    [SerializeField] private TMP_Text prompt;
    [SerializeField, Min(0.1f)] private float reach = 1f;

    private readonly List<Collider2D> nearby = new List<Collider2D>(8);
    private readonly List<RaycastHit2D> blockers = new List<RaycastHit2D>(4);
    private CapsuleCollider2D body;
    private SurvivalInventory inventory;
    private PlayerStats stats;
    private InputAction pickup;
    private WorldPickup shown;
    private bool full;

    private void Start()
    {
        body = GetComponent<CapsuleCollider2D>();
        inventory = GetComponent<SurvivalInventory>();
        stats = GetComponent<PlayerStats>();
        pickup = GetComponent<PlayerInput>().actions.FindAction("Movement/Pickup", true);
        Hide();
    }

    private void Update()
    {
        if (stats.IsDead || Time.timeScale <= 0 || !pickup.enabled || !inventory.isActiveAndEnabled)
        {
            Hide();
            return;
        }

        var target = NearestPickup();
        if (!target || (pickup.WasPressedThisFrame() && target.TryCollect(inventory)))
        {
            Hide();
            return;
        }

        bool blocked = !inventory.CanAdd(target.Item, target.Quantity);
        if (!prompt || (shown == target && full == blocked)) return;
        shown = target;
        full = blocked;
        prompt.text = blocked ? "Inventory full" : "[E] Pick up " + target.Item.DisplayName;
        prompt.enabled = true;
    }

    private WorldPickup NearestPickup()
    {
        Vector2 origin = transform.position;
        Physics2D.OverlapCircle(origin, reach, new ContactFilter2D { useTriggers = true }, nearby);
        WorldPickup nearest = null;
        bool bestFits = false;
        float best = float.PositiveInfinity;
        Vector2 from = body ? (Vector2)body.bounds.center : origin;
        foreach (var hit in nearby)
        {
            if (!hit.TryGetComponent(out WorldPickup candidate) || !candidate.isActiveAndEnabled ||
                !candidate.Item || candidate.Quantity < 1) continue;

            float distance = (hit.ClosestPoint(origin) - origin).sqrMagnitude;
            bool fits = inventory.CanAdd(candidate.Item, candidate.Quantity);
            if (bestFits && !fits) continue;
            if (fits == bestFits && distance >= best) continue;
            if (IsBlocked(from, hit.bounds.center)) continue;

            bestFits = fits;
            best = distance;
            nearest = candidate;
        }
        return nearest;
    }

    private bool IsBlocked(Vector2 from, Vector2 to)
    {
        // Check the center even when a pickup trigger extends through a thin wall.
        Physics2D.Linecast(from, to, new ContactFilter2D { useTriggers = false }, blockers);
        foreach (var hit in blockers)
        {
            if (hit.collider.transform.IsChildOf(transform) ||
                hit.collider.GetComponentInParent<EnemyHandler>()) continue;
            return true;
        }
        return false;
    }

    private void Hide()
    {
        shown = null;
        if (prompt && prompt.enabled) prompt.enabled = false;
    }

    private void OnDisable() => Hide();
}
