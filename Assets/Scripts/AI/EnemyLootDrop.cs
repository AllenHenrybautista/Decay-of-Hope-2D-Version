using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyHandler))]
public sealed class EnemyLootDrop : MonoBehaviour
{
    [SerializeField] private WorldPickup pickupPrefab;
    [SerializeField] private SurvivalItemData food;
    [SerializeField] private SurvivalItemData medical;
    [SerializeField, Range(0, 100)] private int foodPercent = 30;
    [SerializeField, Range(0, 100)] private int medicalPercent = 20;

    private EnemyHandler enemy;
    private bool rolled;

    private void OnValidate()
    {
        medicalPercent = Mathf.Min(medicalPercent, 100 - foodPercent);
    }

    private void OnEnable()
    {
        enemy = GetComponent<EnemyHandler>();
        enemy.Died += Drop;
    }

    private void OnDisable()
    {
        if (enemy) enemy.Died -= Drop;
    }

    private void Drop(EnemyHandler source)
    {
        if (rolled || !pickupPrefab) return;
        rolled = true;

        int roll = Random.Range(0, 100);
        if (roll >= foodPercent + medicalPercent) return;
        var item = roll < foodPercent ? food : medical;
        if (!item) return;

        // The body is no longer simulated, so use its local offset, not bounds.
        Vector3 position = source.transform.position;
        if (source.TryGetComponent(out CapsuleCollider2D body))
            position = source.transform.TransformPoint(body.offset);

        var pickup = Instantiate(pickupPrefab, position, Quaternion.identity);
        pickup.Initialize(item, 1);
    }
}