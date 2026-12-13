using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
//use tmpro for textmeshpro
using TMPro;

public class ZombieCounter : MonoBehaviour
{
    public Text zombieText;
    private int zombieCount = 0;
    private int initialZombieCount = 0;

    void Start()
    {
        initialZombieCount = GameObject.FindGameObjectsWithTag("Zombie").Length;
        zombieCount = initialZombieCount;
        UpdateZombieText();
    }

    void UpdateZombieText()
    {
        zombieText.text = "Zombies: " + zombieCount;
    }

    public void AddZombie()
    {
        zombieCount++;
        UpdateZombieText();
    }

    public void RemoveZombie()
    {
        zombieCount--;
        UpdateZombieText();
        if (zombieCount == 0)
        {
            EndGame();
        }
    }

    public void EndGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
