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

    [Header("Awareness")]
    [SerializeField, Min(0f)] private float sightRadius = 5f;
    [SerializeField, Min(0f)] private float loseRadius = 7f;
    [SerializeField, Min(0f)] private float memorySeconds = 5f;
    [SerializeField, Min(0f)] private float searchSeconds = 4f;
    [SerializeField, Min(0f)] private float investigateSpeed = 1.4f;
    [SerializeField, Min(0.1f)] private float roamRadius = 3f;
    [SerializeField, Min(0.1f)] private float stuckSeconds = 1.5f;

    public enum Behavior { Idle, Roam, Investigate, Chase, Search, Attack, Stagger, Dead }
    public Behavior State => IsDead ? Behavior.Dead : IsStaggered ? Behavior.Stagger :
        windingUp ? Behavior.Attack : behavior;
    private Behavior behavior;
    private bool pursuing, investigating, roaming, secondPoint, trackingProgress;
    private float investigateUntil, searchUntil, progressAt;
    private Vector2 lastKnown, progressPoint;
    private readonly Collider2D[] neighbors = new Collider2D[12];

    [Header("Melee")]
    [SerializeField, Min(0)] private int attackDamage = 10;
    [SerializeField, Min(0.01f)] private float attackCooldown = 1.5f;
    [SerializeField, Min(0)] private float attackWindup = 0.4f;
    [SerializeField, Min(0.01f)] private float attackReach = 0.18f;

    [Header("Health and reactions")]
    [Min(1)] public int maxHealth = 100;
    [SerializeField, Min(0f)] private float staggerDuration = 0.25f;
    [SerializeField, Min(0f)] private float staggerImmunity = 0.75f;
    [SerializeField, Min(0f)] private float knockbackDistance = 0.2f;
    [SerializeField, Min(0f)] private float flashDuration = 0.1f;
    [SerializeField, Min(0.7f)] private float corpseLifetime = 5f;

    public int CurrentHealth { get; private set; }
    public bool IsDead => CurrentHealth <= 0;
    public bool IsStaggered => !IsDead && Time.time < staggerUntil;
    public event System.Action<EnemyHandler> Died;

    private float staggerUntil, nextStagger, flashUntil;
    private Vector2 pushDirection;
    private float pushRemaining;
    private SpriteRenderer sprite;
    private Color originalColor;
    private bool flashing;

    [Header("Roaming")]
    [Tooltip("Use the two patrol points instead of random roaming. Set roam speed to zero for a sentry.")]
    [SerializeField, InspectorName("Patrol Between Points")] private bool isRoaming;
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
    private readonly List<Vector2Int> frontier = new List<Vector2Int>();
    private readonly Dictionary<Vector2Int, Vector2Int> parents = new Dictionary<Vector2Int, Vector2Int>();
    private readonly Stack<Vector2> route = new Stack<Vector2>();
    private readonly RaycastHit2D[] sweepHits = new RaycastHit2D[16];
    private Vector2 origin, destination;
    private float retryAt;

    [Tooltip("Story pursuers recover from lethal damage instead of dropping loot.")]
    [SerializeField] private bool recurringPursuer;

    private void Awake()
    {
        CurrentHealth = Mathf.Max(1, maxHealth);
        sprite = GetComponent<SpriteRenderer>();
        body = GetComponent<Rigidbody2D>();
        hurtbox = GetComponent<CapsuleCollider2D>();
        _anim = GetComponent<Animator>();
        if (!audioManager) audioManager = FindObjectOfType<AudioManager>();
        home = body.position;
        nextRoam = Time.time + Random.Range(1f, 3f);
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

    private void OnEnable() => PlayerControls.Noise += Hear;

    private void Hear(Vector2 source, float radius)
    {
        if (IsDead || Time.timeScale <= 0f || pursuing || radius <= 0f) return;
        // A sprint or melee strike can bring the Hunter back after a lost chase.
        // Walking retains the standard short detection range.
        if (recurringPursuer && radius >= 4f) radius *= 4f;
        if (((Vector2)hurtbox.bounds.center - source).sqrMagnitude > radius * radius) return;
        // Remember the sound location only. A sound never grants sight or attack permission.
        Remember(source);
    }

    private void Remember(Vector2 point)
    {
        lastKnown = point;
        investigateUntil = Time.time + memorySeconds;
        searchUntil = 0f;
        investigating = true;
        roaming = false;
    }

    private bool CanSee(string targetTag)
    {
        if (!isNear && !pursuing) return false;
        if (!player)
        {
            var target = GameObject.FindGameObjectWithTag(targetTag);
            if (!target) return false;
            player = target.GetComponent<PlayerStats>();
            playerBody = target.GetComponent<CapsuleCollider2D>();
        }
        if (!player || player.IsDead || !playerBody || !playerBody.isActiveAndEnabled) return false;

        Vector2 center = hurtbox.bounds.center;
        Vector2 goal = playerBody.bounds.center;
        float radius = pursuing ? Mathf.Max(sightRadius, loseRadius) : sightRadius;
        if ((goal - center).sqrMagnitude > radius * radius) return false;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.Linecast(center, goal, filter, sweepHits);
        for (int i = 0; i < count; i++)
        {
            var other = sweepHits[i].collider;
            if (other == playerBody || other == hurtbox || other.GetComponentInParent<EnemyHandler>()) continue;
            return false;
        }
        return count < sweepHits.Length;
    }

    public void TickChase(string targetTag)
    {
        if (IsDead || IsStaggered) return;
        bool visible = CanSee(targetTag);
        if (pursuing != visible)
        {
            ResetRoute();
            trackingProgress = false;
            pursuing = visible;
        }
        if (!visible)
        {
            if (windingUp)
            {
                windingUp = false;
                nextAttack = Time.fixedTime + attackCooldown;
                _anim.ResetTrigger("Attack");
                _anim.Play("Base Layer.IdleStates", 0, 0f);
            }
            if (player && player.IsDead) investigating = false;
            if (investigating) Investigate();
            else Roam();
            return;
        }

        Remember(playerBody.bounds.center);
        behavior = Behavior.Chase;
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
            Navigate(lastKnown, moveSpeed, 0.55f);
            return;
        }

        trackingProgress = false;
        if (direction != Vector2.zero) facing = direction;
        StopMoving();
        if (Time.fixedTime < nextAttack) return;
        windingUp = true;
        hitAt = Time.fixedTime + attackWindup;
        _anim.SetFloat("AttackHorizontal", facing.x);
        _anim.SetFloat("AttackVertical", facing.y);
        _anim.SetTrigger("Attack");
    }

    private void Investigate()
    {
        Vector2 center = hurtbox.bounds.center;
        if (searchUntil == 0f)
        {
            if (Time.time < investigateUntil && (lastKnown - center).sqrMagnitude > 0.09f)
            {
                behavior = Behavior.Investigate;
                Navigate(lastKnown, investigateSpeed, 0f);
                return;
            }
            searchUntil = Time.time + searchSeconds;
            nextRoam = 0f;
            ResetRoute();
            trackingProgress = false;
        }

        if (Time.time >= searchUntil)
        {
            investigating = false;
            BeginIdle();
            return;
        }

        behavior = Behavior.Search;
        if (Time.time >= nextRoam)
        {
            nextRoam = Time.time + Random.Range(1f, 2f);
            if (!TryDestination(center, 1.4f, out currentRoamTarget)) currentRoamTarget = center;
        }
        if ((currentRoamTarget - center).sqrMagnitude < 0.04f) StopMoving();
        else Navigate(currentRoamTarget, roamSpeed, 0f);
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

    private void BeginIdle()
    {
        roaming = false;
        trackingProgress = false;
        nextRoam = Time.time + Random.Range(1f, 3f);
        behavior = Behavior.Idle;
        ResetRoute();
        StopMoving();
    }

    private bool TryDestination(Vector2 around, float radius, out Vector2 point)
    {
        Vector2 center = hurtbox.bounds.center;
        for (int i = 0; i < 8; i++)
        {
            point = around + Random.insideUnitCircle * radius;
            if ((point - center).sqrMagnitude > 0.16f && ClearSweep(center, point)) return true;
        }
        point = center;
        return false;
    }

    public void Roam()
    {
        if (IsDead || IsStaggered) return;
        Vector2 center = hurtbox.bounds.center;
        Vector2 offset = center - body.position;
        if (!roaming)
        {
            behavior = Behavior.Idle;
            if (Time.time < nextRoam || roamSpeed <= 0f)
            {
                StopMoving();
                return;
            }

            if (isRoaming && (roamPoint1X != roamPoint2X || roamPoint1Y != roamPoint2Y))
            {
                currentRoamTarget = offset + (secondPoint ? new Vector2(roamPoint2X, roamPoint2Y)
                                                         : new Vector2(roamPoint1X, roamPoint1Y));
                secondPoint = !secondPoint;
            }
            else if ((body.position - home).sqrMagnitude > roamRadius * roamRadius)
                currentRoamTarget = home + offset;
            else if (!TryDestination(home + offset, roamRadius, out currentRoamTarget))
            {
                BeginIdle();
                return;
            }
            roaming = true;
            trackingProgress = false;
            ResetRoute();
        }
        if ((currentRoamTarget - center).sqrMagnitude < 0.0225f)
        {
            BeginIdle();
            return;
        }
        behavior = Behavior.Roam;
        Navigate(currentRoamTarget, roamSpeed, 0f);
    }

    public void MoveTowardsTarget(Vector2 targetPosition)
    {
        if (!IsDead && !IsStaggered) Move((targetPosition - body.position).normalized, moveSpeed);
    }

    private bool ClearSweep(Vector2 from, Vector2 to, float stopShort = 0f, float margin = 0f)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude - stopShort;
        if (distance <= 0f) return true;
        var filter = new ContactFilter2D { useTriggers = false };
        Vector2 size = (Vector2)hurtbox.bounds.size + Vector2.one * (2f * margin);
        // Check the entire swept body bounds so diagonal shortcuts clear square corners.
        int count = Physics2D.BoxCast(from, size, 0f,
            delta.normalized, filter, sweepHits, distance);
        for (int i = 0; i < count; i++)
        {
            var hit = sweepHits[i];
            if (hit.collider == hurtbox || hit.collider == playerBody ||
                hit.collider.GetComponentInParent<EnemyHandler>() || hit.collider.GetComponentInParent<PlayerStats>()) continue;
            if (hit.distance <= 0f && Vector2.Dot(hit.normal, delta) >= 0f) continue;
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
        if (!trackingProgress || (center - progressPoint).sqrMagnitude >= 0.01f)
        {
            trackingProgress = true;
            progressAt = Time.fixedTime;
            progressPoint = center;
        }
        else if (Time.fixedTime - progressAt >= stuckSeconds)
        {
            trackingProgress = false;
            ResetRoute();
            if (behavior == Behavior.Roam) { BeginIdle(); return; }
            if (behavior == Behavior.Search) nextRoam = 0f;
            if (behavior == Behavior.Investigate) investigateUntil = 0f;
            // Sidestep a jam before requesting a fresh route.
            Vector2 side = Vector2.Perpendicular((goal - center).normalized) * Step;
            if (!ClearSweep(center, center + side)) side = -side;
            if (ClearSweep(center, center + side))
            {
                Move(side.normalized, speed);
                return;
            }
        }
        if (ClearSweep(center, goal, stopShort, route.Count > 0 ? 0.08f : 0f))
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
            frontier.Add(Vector2Int.zero);
        }

        if (frontier.Count > 0) SearchRoute(stopShort);
        if (route.Count == 0)
        {
            StopMoving();
            return;
        }

        // Skip unnecessary corners only when the entire body fits.
        Vector2 next = route.Pop();
        // Leave room for the next physics step when cutting a corner.
        while (route.Count > 0 && ClearSweep(center, route.Peek(), margin: 0.08f)) next = route.Pop();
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
            // Expand toward the goal first, retaining alternate paths around concave walls.
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int j = 0; j < frontier.Count; j++)
            {
                float distance = (origin + (Vector2)frontier[j] * Step - destination).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = j;
            }
            var cell = frontier[best];
            frontier.RemoveAt(best);
            Vector2 point = origin + (Vector2)cell * Step;
            if (cell != Vector2Int.zero && bestDistance <= 1f && ClearSweep(point, destination, stopShort))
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
                frontier.Add(neighbor);
            }
        }
        if (frontier.Count == 0) retryAt = Time.fixedTime + 0.75f;
    }

    private Vector2 SteerAroundNeighbors(Vector2 forward)
    {
        Vector2 center = hurtbox.bounds.center;
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(1 << gameObject.layer);
        int count = Physics2D.OverlapCircle(center, 1.2f, filter, neighbors);
        float turn = 0f;
        Vector2 side = Vector2.Perpendicular(forward);
        for (int i = 0; i < count; i++)
        {
            var other = neighbors[i];
            if (other == hurtbox || !other.TryGetComponent(out EnemyHandler neighbor) || neighbor.IsDead) continue;
            Vector2 delta = (Vector2)other.bounds.center - center;
            float distance = delta.magnitude;
            if (distance > 1.35f || Vector2.Dot(delta, forward) < -0.1f) continue;
            float lateral = Vector2.Dot(delta, side);
            if (Mathf.Abs(lateral) > 1f) continue;
            turn -= Mathf.Sign(lateral) * (1.35f - distance) * 2f;
        }
        if (Mathf.Abs(turn) < 0.01f) return forward;
        Vector2 adjusted = (forward + side * Mathf.Clamp(turn, -1f, 1f)).normalized;
        return ClearSweep(center, center + adjusted * 0.25f) ? adjusted : forward;
    }

    private void Move(Vector2 direction, float speed)
    {
        if (direction != Vector2.zero)
        {
            direction = SteerAroundNeighbors(direction);
            facing = direction;
        }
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

    public void TakeDamage(int damage) => TakeDamage(damage, -facing);

    public void TakeDamage(int damage, Vector2 impactDirection)
    {
        if (damage <= 0 || IsDead) return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
        bool downed = recurringPursuer && IsDead;
        if (downed) CurrentHealth = Mathf.Max(1, maxHealth);
        if (bloodVfx != null)
        {
            bloodVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            bloodVfx.Play();
        }

        if (IsDead)
        {
            Die();
            return;
        }

        if (sprite && flashDuration > 0f)
        {
            if (!flashing) originalColor = sprite.color;
            flashing = true;
            flashUntil = Time.time + flashDuration;
            sprite.color = new Color(1f, 0.35f, 0.35f, originalColor.a);
        }

        // Immunity prevents repeated interruptions, never damage.
        if (!downed && (Time.time < nextStagger || staggerDuration <= 0f)) return;
        staggerUntil = Time.time + (downed ? 5f : staggerDuration);
        nextStagger = staggerUntil + staggerImmunity;
        windingUp = false;
        ResetRoute();
        StopMoving();
        _anim.ResetTrigger("Attack");
        if (_anim.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Attack"))
            _anim.Play("Base Layer.IdleStates", 0, 0f);

        pushDirection = impactDirection.normalized;
        pushRemaining = knockbackDistance;
    }

    private void FixedUpdate()
    {
        if (!IsStaggered || pushRemaining <= 0f) return;
        // Sweep the solid capsule only. The proximity triggers are much larger.
        const float pushSeconds = 0.1f;
        float step = Mathf.Min(pushRemaining, knockbackDistance * Time.fixedDeltaTime / pushSeconds);
        float skin = Physics2D.defaultContactOffset;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = hurtbox.Cast(pushDirection, filter, sweepHits, step + skin);
        for (int i = 0; i < count; i++)
        {
            if (Vector2.Dot(sweepHits[i].normal, pushDirection) >= 0f) continue;
            step = Mathf.Min(step, Mathf.Max(0f, sweepHits[i].distance - skin));
            pushRemaining = 0f;
        }

        if (step <= 0f) return;
        body.MovePosition(body.position + pushDirection * step);
        pushRemaining = Mathf.Max(0f, pushRemaining - step);
    }

    private void LateUpdate()
    {
        if (flashing && Time.time >= flashUntil) RestoreColor();
    }

    private void RestoreColor()
    {
        if (flashing && sprite) sprite.color = originalColor;
        flashing = false;
    }

    private void OnDisable()
    {
        PlayerControls.Noise -= Hear;
        RestoreColor();
    }

    private void Die()
    {
        windingUp = false;
        isNear = false;
        pushRemaining = 0f;
        RestoreColor();
        ResetRoute();
        StopMoving();
        body.simulated = false;
        _anim.ResetTrigger("Attack");
        Vector2 direction = Mathf.Abs(facing.x) >= Mathf.Abs(facing.y)
            ? Vector2.right * Mathf.Sign(facing.x)
            : Vector2.up * Mathf.Sign(facing.y);
        _anim.SetFloat("DeathHorizontal", direction.x);
        _anim.SetFloat("DeathVertical", direction.y);
        _anim.SetTrigger("Die");
        if (audioManager != null) audioManager.PlaySoundEffect("ZombieDeath");
        Destroy(gameObject, Mathf.Max(0.7f, corpseLifetime));
        Died?.Invoke(this);
    }

    private void OnPlayerEnterRange()
    {
        if (IsDead) return;
        ResetRoute();
        isNear = true;
    }

    private void OnPlayerExitRange()
    {
        isNear = false;
    }
}
