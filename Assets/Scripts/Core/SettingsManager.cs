using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class SettingsManager : MonoBehaviour
{
    public GameManager Session { get; set; }
    AudioManager audioManager;

    public GameObject SettingsUI;
    public GameObject BGMToggle;
    public GameObject SFXToggle;
    public GameObject Resume;
    public GameObject Exit;
    public bool SettingsActive;
    public AudioSource audioSource;


    private void Awake()
    {
        audioManager = GameObject.FindGameObjectWithTag("Audio").GetComponent<AudioManager>();
        SettingsUI.SetActive(false);
    }

    private void Update()
    {
        OpenSettings();
    }

    public void OpenSettings()
    {
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.pKey.wasPressedThisFrame || (Session && keys.escapeKey.wasPressedThisFrame &&
            (Session.Playing || Session.State == GameManager.Mode.Paused)))
        {
            if (!SettingsActive)
            {
                Pause();
            }
            else
            {
                ResumeClicked();
                SettingsActive = false;
            }
        }
    }

    public void Pause()
    {
        if (Session && !Session.Enter(GameManager.Mode.Paused)) return;
        audioManager.PlaySFX(audioManager.select);
        SettingsUI.SetActive(true);
        SettingsActive = true;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        if (!Session) Time.timeScale = 0;
    }

    public void BGMToggleClicked()
    {
        bool isBGMOn = BGMToggle.GetComponent<Toggle>().isOn;
        audioManager.PlaySFX(audioManager.select);
        audioManager.ToggleBGM(isBGMOn);
    }

    public void SFXToggleClicked()
    {
        bool isSFXOn = SFXToggle.GetComponent<Toggle>().isOn;
        audioManager.PlaySFX(audioManager.select);
        audioManager.ToggleSFX(isSFXOn);
    }

    public void ResumeClicked()
    {
        SettingsUI.SetActive(false);
        SettingsActive = false;
        audioManager.PlaySFX(audioManager.select);
        if (Session) Session.Leave(GameManager.Mode.Paused);
        else Time.timeScale = 1;
    }

    public void ExitClicked()
    {
        if (Session) { Session.Menu(); return; }
        Application.Quit();
    }
}
