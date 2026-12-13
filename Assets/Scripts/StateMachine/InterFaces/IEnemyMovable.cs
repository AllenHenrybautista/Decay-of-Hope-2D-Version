using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public interface IEnemyMovable
{
    Rigidbody2D Rb { get; set; }

    float Speed { get; set; }

    void Move(Vector2 velocity);

    void CheckForLeftOrRight(Vector2 velocity);

}
