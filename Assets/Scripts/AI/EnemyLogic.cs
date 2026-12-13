using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyLogic : MonoBehaviour
{
   public EnemyAI enemyAI;

    private void FixedUpdate()
    {
        if (enemyAI != null) enemyAI.think(this);
    }

}

