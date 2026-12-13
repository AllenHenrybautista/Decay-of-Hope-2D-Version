using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HealthPickup : MonoBehaviour
{
    public int healthAmount = 20;  // Amount of health this pickup restores

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Check if the object that entered the trigger is the player
        PlayerCombat player = other.GetComponent<PlayerCombat>();
        
        if (player != null)
        {
            player.playerHealth += healthAmount;
            if (player.playerHealth > 100)  // Assuming max health is 100
            {
                player.playerHealth = 100;
            }

            // Optionally, play a sound effect or animation here

            // Destroy the health pickup object after it has been used
            Destroy(gameObject);
        }
    }
}