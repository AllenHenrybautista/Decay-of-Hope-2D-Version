using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemi : MonoBehaviour, IDamageable, IEnemyMovable
{
    [field: SerializeField] public float MaxHealth { get; set; } = 100f;
    public float CurrentHealth { get; set; }

    public Rigidbody2D Rb { get; set; }
    [field: SerializeField] public float Speed { get; set; } = 5f;

    public void Move(Vector2 velocity)
    {
        Rb.velocity = velocity;
    }

    public void CheckForLeftOrRight(Vector2 velocity)
    {
        if (velocity.x >= 0.01f)
        {
            transform.localScale = new Vector3(-1, 1, 1);
        }
        else if (velocity.x <= -0.01f)
        {
            transform.localScale = new Vector3(1, 1, 1);
        }
    }

    public void Damage(float DamageAmount)
    {
        CurrentHealth -= DamageAmount;
        if (CurrentHealth <= 0)
        {
            Die();
        }
    }

    public void Die()
    {
        Destroy(gameObject);
    }

    // Start is called before the first frame update
    void Start()
    {
        MaxHealth = 100;
        CurrentHealth = MaxHealth;
    }

    // Update is called once per frame
    void Update()
    {

    }
}
