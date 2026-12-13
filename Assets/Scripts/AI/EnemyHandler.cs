using System.Collections.Generic;
using UnityEngine;

public class EnemyHandler : MonoBehaviour
{
    [SerializeField] private AudioManager audioManager;
    [SerializeField] private Animator _anim;
    [SerializeField] private ParticleSystem bloodVfx;
    [SerializeField] private RangeTrigger rangeTrigger;
    [SerializeField] private float moveSpeed = 0.8f;
    [SerializeField] private float roamSpeed = 0.5f;

    [SerializeField] private float roamPoint1X = 0;
    [SerializeField] private float roamPoint1Y = 0;
    [SerializeField] private float roamPoint2X = 0;
    [SerializeField] private float roamPoint2Y = 0;

    [Header("Melee")]
    [SerializeField, Min(0)] private int attackDamage = 10;
    [SerializeField, Min(0.01f)] private float attackCooldown = 1.5f;
    [SerializeField, Min(0)] private float attackWindup = 0.4f;
    [SerializeField, Min(0.01f)] private float attackReach = 0.18f;

    public int maxHealth = 100;
    private int currentHealth;
    [SerializeField] private bool isRoaming;
    public bool isNear;

    private Rigidbody2D body;
    private CapsuleCollider2D hurtbox;
    private PlayerStats player;
    private CapsuleCollider2D playerBody;
    private Vector2 home, currentRoamTarget;
    private Vector2 facing = Vector2.down;
    private float nextRoam, nextAttack, hitAt;
    private bool windingUp;
    private readonly RaycastHit2D[] obstacles = new RaycastHit2D[4];

    // Local detours for the settlement's one-unit tiles. Search incrementally
    // so an unreachable target cannot cause a large single-frame physics spike.
    private const float Step = 0.5f;
    private const int SearchLimit = 512;
    private static readonly Vector2Int[] Directions =
        { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
    private readonly Queue<Vector2Int> frontier = new Queue<Vector2Int>();
    private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
    private readonly Stack<Vector2> route = new Stack<Vector2>();
    private readonly RaycastHit2D[] sweepHits = new RaycastHit2D[16];
    private Vector2 origin, destination;
    private float retryAt;

    private void Start()
    {
        currentHealth = maxHealth;
        body = GetComponent<Rigidbody2D>();
        hurtbox = GetComponent<CapsuleCollider2D>();
        _anim = GetComponent<Animator>();
        audioManager = FindObjectOfType<AudioManager>();
        home = currentRoamTarget = body.position;
        if (rangeTrigger != null)
        {
            rangeTrigger.OnPlayerEnterTrigger += OnPlayerEnterRange;
            rangeTrigger.OnPlayerExitTrigger += OnPlayerExitRange;
        }
    }

    private void OnDestroy()
    {
        if (rangeTrigger == null) return;
        rangeTrigger.OnPlayerEnterTrigger -= OnPlayerEnterRange;
        rangeTrigger.OnPlayerExitTrigger -= OnPlayerExitRange;
    }

    public void TickChase(string targetTag)
    {
        if (currentHealth <= 0) return;
        if (!isNear)
        {
            Roam();
            return;
        }

        if (player == null)
        {
            var target = GameObject.FindGameObjectWithTag(targetTag);
            if (target != null)
            {
                player = target.GetComponent<PlayerStats>();
                playerBody = target.GetComponent<CapsuleCollider2D>();
            }
        }

        if (player == null || player.IsDead || playerBody == null || !playerBody.isActiveAndEnabled)
        {
            OnPlayerExitRange();
            StopMoving();
            return;
        }

        Vector2 direction = (playerBody.bounds.center - hurtbox.bounds.center).normalized;
        var gap = hurtbox.Distance(playerBody);
        bool inReach = gap.isValid && gap.distance <= attackReach && ClearPath(gap);
        if (windingUp)
        {
            StopMoving();
            if (Time.fixedTime < hitAt) return;
            windingUp = false;
            nextAttack = Time.fixedTime + attackCooldown;
            if (inReach) player.TakeDamage(attackDamage);
            return;
        }

        if (!inReach)
        {
            if (gap.isValid && gap.distance <= attackReach) StopMoving();
            else Navigate(playerBody.bounds.center, moveSpeed, 0.55f);
            return;
        }

        if (direction != Vector2.zero) facing = direction;
        StopMoving();
        if (Time.fixedTime < nextAttack) return;
        windingUp = true;
        hitAt = Time.fixedTime + attackWindup;
        _anim.SetFloat("AttackHorizontal", facing.x);
        _anim.SetFloat("AttackVertical", facing.y);
        _anim.SetTrigger("Attack");
    }

    private bool ClearPath(ColliderDistance2D gap)
    {
        if (gap.isOverlapped) return true;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.Linecast(gap.pointA, gap.pointB, filter, obstacles);
        for (int i = 0; i < count; i++)
        {
            var other = obstacles[i].collider;
            if (other != hurtbox && other != playerBody) return false;
        }
        return true;
    }

    public void Roam()
    {
        if (currentHealth <= 0) return;
        if (Time.fixedTime >= nextRoam || Vector2.Distance(body.position, currentRoamTarget) < 0.1f)
        {
            Vector2 first = new Vector2(roamPoint1X, roamPoint1Y);
            Vector2 second = new Vector2(roamPoint2X, roamPoint2Y);
            if (isRoaming && first != second)
                currentRoamTarget = currentRoamTarget == first ? second : first;
            else
                currentRoamTarget = home + Random.insideUnitCircle * 2f;
            nextRoam = Time.fixedTime + 4f;
        }
        Navigate(currentRoamTarget + (Vector2)hurtbox.bounds.center - body.position, roamSpeed, 0f);
    }

    public void MoveTowardsTarget(Vector2 targetPosition)
    {
        if (currentHealth > 0) Move((targetPosition - body.position).normalized, moveSpeed);
    }

    private bool ClearSweep(Vector2 from, Vector2 to, float stopShort = 0f)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude - stopShort;
        if (distance <= 0f) return true;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.CapsuleCast(from, hurtbox.size, hurtbox.direction, 0f,
            delta.normalized, filter, sweepHits, distance);
        for (int i = 0; i < count; i++)
        {
            var hit = sweepHits[i];
            if (hit.rigidbody != null && hit.rigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
            return false;
        }
        return count < sweepHits.Length;
    }

    private void ResetRoute()
    {
        frontier.Clear();
        route.Clear();
        retryAt = 0f;
    }

    private void Navigate(Vector2 goal, float speed, float stopShort)
    {
        Vector2 center = hurtbox.bounds.center;
        if (ClearSweep(center, goal, stopShort))
        {
            ResetRoute();
            Move((goal - center).normalized, speed);
            return;
        }

        if ((goal - destination).sqrMagnitude > Step * Step) ResetRoute();
        while (route.Count > 0 && (route.Peek() - center).sqrMagnitude < 0.0025f)
            route.Pop();

        if (route.Count == 0 && frontier.Count == 0 && Time.fixedTime >= retryAt)
        {
            origin = center;
            destination = goal;
            parents.Clear();
            parents.Add(Vector2Int.zero, Vector2Int.zero);
            frontier.Enqueue(Vector2Int.zero);
        }

        if (frontier.Count > 0) SearchRoute(stopShort);
        if (route.Count == 0)
        {
            StopMoving();
            return;
        }

        // Skip unnecessary corners only when the entire body fits.
        Vector2 next = route.Pop();
        while (route.Count > 0 && ClearSweep(center, route.Peek())) next = route.Pop();
        route.Push(next);
        if (!ClearSweep(center, next))
        {
            ResetRoute();
            StopMoving();
            return;
        }
        Move((next - center).normalized, speed);
    }

    private void SearchRoute(float stopShort)
    {
        for (int i = 0; i < 12 && frontier.Count > 0; i++)
        {
            var cell = frontier.Dequeue();
            Vector2 point = origin + (Vector2)cell * Step;
            if (cell != Vector2Int.zero && ClearSweep(point, destination, stopShort))
            {
                while (cell != Vector2Int.zero)
                {
                    route.Push(origin + (Vector2)cell * Step);
                    cell = parents[cell];
                }
                frontier.Clear();
                return;
            }

            foreach (var direction in Directions)
            {
                var neighbor = cell + direction;
                if (parents.Count >= SearchLimit || parents.ContainsKey(neighbor)) continue;
                if (!ClearSweep(point, point + (Vector2)direction * Step)) continue;
                parents.Add(neighbor, cell);
                frontier.Enqueue(neighbor);
            }
        }
        if (frontier.Count == 0) retryAt = Time.fixedTime + 0.75f;
    }

    private void Move(Vector2 direction, float speed)
    {
        if (direction != Vector2.zero) facing = direction;
        body.velocity = direction * speed;
        _anim.SetFloat("Horizontal", direction.x);
        _anim.SetFloat("Vertical", direction.y);
    }

    private void StopMoving()
    {
        Move(Vector2.zero, 0f);
        _anim.SetFloat("IdleHorizontal", facing.x);
        _anim.SetFloat("IdleVertical", facing.y);
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0 || currentHealth <= 0) return;
        if (bloodVfx != null)
        {
            bloodVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            bloodVfx.Play();
        }

        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (currentHealth > 0) return;

        windingUp = false;
        StopMoving();
        body.simulated = false;
        if (audioManager != null) audioManager.PlaySoundEffect("ZombieDeath");
        _anim.ResetTrigger("Attack");
        _anim.SetFloat("DeathHorizontal", facing.x);
        _anim.SetFloat("DeathVertical", facing.y);
        _anim.SetTrigger("Die");
        Destroy(gameObject, 3f);
    }

    private void OnPlayerEnterRange()
    {
        ResetRoute();
        isNear = true;
    }

    private void OnPlayerExitRange()
    {
        ResetRoute();
        isNear = false;
        if (windingUp) nextAttack = Time.fixedTime + attackCooldown;
        windingUp = false;
    }
}

