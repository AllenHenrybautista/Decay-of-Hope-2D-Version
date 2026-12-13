using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private List<Transform> spawnPoints;
    [SerializeField] private GameObject _enemyPrefab;
    [SerializeField, Min(0f)] private float _minimumSpawnTime;
    [SerializeField, Min(0f)] private float _maximumSpawnTime;
    [SerializeField, Min(0)] private int _spawnLimit;

    [Tooltip("Clear radius around the zombie's body, in world units.")]
    [SerializeField, Min(0f)] private float _clearanceRadius = 1f;
    [SerializeField] private bool _allowRespawn;
    [Tooltip("Seconds after a spawned zombie is removed before its slot can refill.")]
    [SerializeField, Min(0f)] private float _respawnDelay = 15f;

    private readonly List<GameObject> active = new List<GameObject>();
    private readonly Queue<float> replacements = new Queue<float>();
    private readonly List<Transform> rotation = new List<Transform>();
    private readonly Collider2D[] overlap = new Collider2D[1];
    private Vector2 centerOffset;
    private float clearance;
    private float nextSpawn;
    private int initialSpawns;

    private void Awake()
    {
        if (_enemyPrefab == null || spawnPoints == null || spawnPoints.Count == 0)
        {
            Debug.LogWarning("EnemySpawner needs a prefab and spawn points.", this);
            enabled = false;
            return;
        }

        // Randomize the first pass, then rotate successful points to the back.
        foreach (Transform point in spawnPoints)
        {
            if (point != null && !rotation.Contains(point))
                rotation.Insert(Random.Range(0, rotation.Count + 1), point);
        }

        clearance = _clearanceRadius;
        if (_enemyPrefab.TryGetComponent(out CapsuleCollider2D capsule))
        {
            Vector2 scale = capsule.transform.lossyScale;
            centerOffset = Vector2.Scale(capsule.offset, scale);
            Vector2 size = Vector2.Scale(capsule.size, scale);
            clearance = Mathf.Max(clearance, 0.5f * Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y)));
        }
        ScheduleAttempt();
    }

    private void Update()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i] != null && active[i].activeInHierarchy) continue;
            active.RemoveAt(i);
            if (_allowRespawn) replacements.Enqueue(Time.time + _respawnDelay);
        }

        if (active.Count >= _spawnLimit || Time.time < nextSpawn) return;
        bool replacing = initialSpawns >= _spawnLimit;
        if (replacing && (!_allowRespawn || replacements.Count == 0 || Time.time < replacements.Peek()))
            return;

        ScheduleAttempt();
        var filter = new ContactFilter2D { useTriggers = false };
        for (int i = 0; i < rotation.Count; i++)
        {
            Transform point = rotation[i];
            if (point == null || !point.gameObject.activeInHierarchy) continue;
            Vector2 center = (Vector2)point.position + centerOffset;
            if (Physics2D.OverlapCircle(center, clearance, filter, overlap) != 0) continue;

            active.Add(Instantiate(_enemyPrefab, point.position, Quaternion.identity));
            rotation.RemoveAt(i);
            rotation.Add(point);
            if (replacing) replacements.Dequeue();
            else initialSpawns++;
            return;
        }
    }

    private void ScheduleAttempt()
    {
        float minimum = Mathf.Max(0f, _minimumSpawnTime);
        nextSpawn = Time.time + Random.Range(minimum, Mathf.Max(minimum, _maximumSpawnTime));
    }
}