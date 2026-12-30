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

    [Header("Melee timing")]
    [SerializeField, Min(1)] private int meleeStaminaCost = 10;
    [SerializeField, Min(0f)] private float recoverySeconds = 0.2f;
    [SerializeField, Range(0f, 1f)] private float movementMultiplier = 0.5f;

    private readonly HashSet<EnemyHandler> hitThisSwing = new HashSet<EnemyHandler>();
    private readonly List<Collider2D> candidates = new List<Collider2D>(8);
    private readonly List<RaycastHit2D> blockers = new List<RaycastHit2D>(8);
    private static readonly int AttackState = Animator.StringToHash("AttackStates");
    private PlayerStats stats;
    private CapsuleCollider2D body;
    private Vector2 facing = Vector2.down;
    private Vector2 swingDirection;
    private Transform pendingPoint;
    private bool swinging;
    private bool enteredAttack;
    private float startedAt;
    private float readyAt;

    public bool IsAttacking => swinging || Time.time < readyAt;
    public float MovementMultiplier => IsAttacking ? movementMultiplier : 1f;

    private void Awake()
    {
        body = GetComponent<CapsuleCollider2D>();
        stats = GetComponent<PlayerStats>();
    }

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
        if (!isActiveAndEnabled || Time.timeScale <= 0f || IsAttacking || !body ||
            !_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController ||
            _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == AttackState) return;

        swingDirection = facing;
        Transform point = facing.x < 0 ? attackPointLeft : facing.x > 0 ? attackPointRight :
            facing.y > 0 ? attackPointUp : attackPointDown;
        // Charge once on commitment, before any animation, noise or hit queries.
        if (!point || !stats || !stats.TrySpendStamina(meleeStaminaCost)) return;
        pendingPoint = point;

        swinging = true;
        enteredAttack = false;
        startedAt = Time.time;
        _animator.SetFloat("AttackHorizontal", swingDirection.x);
        _animator.SetFloat("AttackVertical", swingDirection.y);
        _animator.SetTrigger("Attack");
        PlayerControls.ReportNoise(body.bounds.center, 4f);
        audioManager?.PlaySoundEffect("Slash");
    }

    private void LateUpdate()
    {
        if (!swinging || Time.timeScale <= 0f) return;
        if (!_animator || !_animator.isActiveAndEnabled || !_animator.runtimeAnimatorController)
        {
            FinishSwing();
            return;
        }

        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != AttackState)
        {
            // A missing transition must not leave movement and input locked.
            if (enteredAttack || Time.time - startedAt >= 0.25f) FinishSwing();
            return;
        }

        enteredAttack = true;
        // All four clips start their second sprite at one third of the swing.
        if (pendingPoint && state.normalizedTime >= 1f / 3f)
        {
            Transform point = pendingPoint;
            pendingPoint = null;
            CheckHits(point);
        }
        if (state.normalizedTime >= 1f) FinishSwing();
    }

    private void FinishSwing()
    {
        if (_animator && _animator.runtimeAnimatorController) _animator.ResetTrigger("Attack");
        swinging = false;
        pendingPoint = null;
        readyAt = Time.time + recoverySeconds;
    }

    private void OnDisable()
    {
        if (swinging) FinishSwing();
    }

    private void CheckHits(Transform attackPoint)
    {
        hitThisSwing.Clear();
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(enemyLayers);
        Physics2D.OverlapCircle(attackPoint.position, attackRange, filter, candidates);
        Vector2 origin = body.bounds.center;
        foreach (var collider in candidates)
        {
            if (!collider.TryGetComponent(out EnemyHandler enemy) || !enemy.isActiveAndEnabled) continue;
            Vector2 offset = (Vector2)collider.bounds.center - origin;
            if (Vector2.Dot(offset, swingDirection) <= 0f || hitThisSwing.Contains(enemy)) continue;
            if (IsBlocked(origin, collider)) continue;

            hitThisSwing.Add(enemy);
            enemy.TakeDamage(attackDamage, offset);
            audioManager?.PlaySoundEffect("Hit");
        }
    }

    private bool IsBlocked(Vector2 origin, Collider2D target)
    {
        // Stop at the target surface. Other zombies can share the swing.
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.Linecast(origin, target.ClosestPoint(origin), filter, blockers);
        foreach (var hit in blockers)
        {
            if (hit.collider == body || hit.collider == target ||
                hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<EnemyHandler>()) continue;
            return true;
        }
        return false;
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
