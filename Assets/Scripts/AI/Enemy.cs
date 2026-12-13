using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

[CreateAssetMenu(fileName = "EnemyAI", menuName = "AI/EnemyAI")]
public class Enemy : EnemyAI
{
    public string TargetTag;
    public float Speed = 0.8f;
    public int Health = 100;
    public int CurrentHealth = 0;
    public string Name;

    public override void think(EnemyLogic logic)
    {
        if (logic.TryGetComponent(out EnemyHandler handler) && handler.isActiveAndEnabled)
            handler.TickChase(TargetTag);
    }

    // Damage logic
    public void TakeDamage(int damage)
    {
        CurrentHealth -= damage;
        if (CurrentHealth <= 0)
        {
            Die();
        }
    }

    public void Die()
    {
        Destroy(this);
    }
}

