using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    [SerializeField] private AudioManager audioManager;

    public float attackRange = 0.5f;
    public LayerMask enemyLayers;
    public int attackDamage = 100;

    [Header("AttackPoints")]
    public Transform attackPointLeft;
    public Transform attackPointRight;
    public Transform attackPointUp;
    public Transform attackPointDown;

    private readonly HashSet<EnemyHandler> hitThisSwing = new HashSet<EnemyHandler>();
    private static readonly int AttackState = Animator.StringToHash("AttackStates");
    private Vector2 facing = Vector2.down;
    private Vector2 swingDirection;
    private Transform pendingPoint;
    private bool enteredAttack;

    public void UpdateDirection(float lastHorizontal, float lastVertical)
    {
        if (lastHorizontal == 0f && lastVertical == 0f) return;
        facing = Mathf.Abs(lastHorizontal) >= Mathf.Abs(lastVertical)
            ? Vector2.right * Mathf.Sign(lastHorizontal)
            : Vector2.up * Mathf.Sign(lastVertical);
    }

    public void Attack(InputAction.CallbackContext context)
    {
        if (context.performed) BeginSwing();
    }

    private void BeginSwing()
    {
        if (!isActiveAndEnabled || pendingPoint != null || !_animator.isActiveAndEnabled ||
            _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == AttackState) return;

        swingDirection = facing;
        pendingPoint = facing.x < 0 ? attackPointLeft : facing.x > 0 ? attackPointRight :
            facing.y > 0 ? attackPointUp : attackPointDown;
        if (pendingPoint == null) return;

        enteredAttack = false;
        _animator.SetFloat("AttackHorizontal", swingDirection.x);
        _animator.SetFloat("AttackVertical", swingDirection.y);
        _animator.SetTrigger("Attack");
        audioManager?.PlaySoundEffect("Slash");
    }

    private void LateUpdate()
    {
        if (pendingPoint == null) return;
        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != AttackState)
        {
            if (enteredAttack) pendingPoint = null;
            return;
        }

        enteredAttack = true;
        // All four attack clips start their second sprite at one third of the swing.
        if (state.normalizedTime < 1f / 3f) return;
        Transform point = pendingPoint;
        pendingPoint = null;
        CheckHits(point);
    }

    private void OnDisable()
    {
        pendingPoint = null;
    }

    private void CheckHits(Transform attackPoint)
    {
        hitThisSwing.Clear();
        foreach (Collider2D collider in Physics2D.OverlapCircleAll(attackPoint.position, attackRange, enemyLayers))
        {
            // Both the root proximity box and child detection circle are triggers.
            if (collider.isTrigger || !collider.TryGetComponent(out EnemyHandler enemy)) continue;
            Vector2 offset = enemy.transform.position - transform.position;
            if (Vector2.Dot(offset, swingDirection) <= 0f || !hitThisSwing.Add(enemy)) continue;

            audioManager?.PlaySoundEffect("Hit");
            enemy.TakeDamage(attackDamage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPointLeft == null)
            return;

        Gizmos.DrawWireSphere(attackPointLeft.position, attackRange);
        Gizmos.DrawWireSphere(attackPointRight.position, attackRange);
        Gizmos.DrawWireSphere(attackPointUp.position, attackRange);
        Gizmos.DrawWireSphere(attackPointDown.position, attackRange);
    }

    public void TakeDamage(int damage)
    {
        GetComponent<PlayerStats>().TakeDamage(damage);
    }
}
