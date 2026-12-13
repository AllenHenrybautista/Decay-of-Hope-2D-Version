using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField]
    private List<Transform> spawnPoints;  // List of spawn points

    [SerializeField]
    private GameObject _enemyPrefab;

    [SerializeField]
    private float _minimumSpawnTime;

    [SerializeField]
    private float _maximumSpawnTime;

    [SerializeField]
    private int _spawnLimit;  

    private float _timeUntilSpawn;
    private int _enemiesSpawned; 

    void Awake()
    {
        SetTimeUntilSpawn();
    }

    void Update()
    {
       Checkenemy();
    }

    private void SpawnEnemy()
    {
        // Select a random spawn point from the list
        if (spawnPoints.Count > 0)
        {
            int randomIndex = Random.Range(0, spawnPoints.Count);
            Transform spawnPoint = spawnPoints[randomIndex];

            // Instantiate the enemy at the selected spawn point
            Instantiate(_enemyPrefab, spawnPoint.position, Quaternion.identity);
            _enemiesSpawned++;  // Increment the count of spawned enemies
        }
    }

    private void SetTimeUntilSpawn()
    {
        _timeUntilSpawn = Random.Range(_minimumSpawnTime, _maximumSpawnTime);
    }

    private void Checkenemy()
    {
        if (_enemiesSpawned < _spawnLimit)
        {
            _timeUntilSpawn -= Time.deltaTime;

            if (_timeUntilSpawn <= 0)
            {
                SpawnEnemy();
                SetTimeUntilSpawn();
            }
        }
    }

  
}