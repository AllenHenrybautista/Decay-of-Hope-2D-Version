using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;

// Scene-scoped. The original sandbox scene has no assigned level references.
public sealed class GameManager : MonoBehaviour
{
    public enum Mode { Playing, Inventory, Paused, Cutscene, Dead, Complete, Loading }
    public PlayerStats survivor;
    public SettingsManager settings;
    public SurvivalInventoryUI pack;
    public GameObject result;
    public TMP_Text headline;
    public Mode State { get; private set; }
    public bool Playing => State == Mode.Playing;
    private bool initialized;
    private PlayerInput input;
    private InputActionMap suspended;
    private float priorScale;
    private bool priorCursor;
    private CursorLockMode priorLock;

    private void Awake()
    {
        if (!survivor) { enabled = false; return; }
        initialized = true;
        input = survivor.GetComponent<PlayerInput>();
        settings.Session = this;
        pack.Session = this;
        survivor.OnHealthChanged.AddListener(HealthChanged);
        AudioListener.volume = PlayerPrefs.GetFloat("Hope.MasterVolume", 1f);
        Time.timeScale = 1;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.None;
    }

    public bool Enter(Mode mode)
    {
        if (!Playing || mode == Mode.Playing || survivor.IsDead) return false;
        SetMode(mode);
        return true;
    }

    public void Leave(Mode mode)
    {
        if (State == mode && !survivor.IsDead &&
            (mode == Mode.Inventory || mode == Mode.Paused || mode == Mode.Cutscene))
            SetMode(Mode.Playing);
    }

    private void SetMode(Mode next)
    {
        if (Playing)
        {
            priorScale = Time.timeScale;
            priorCursor = Cursor.visible;
            priorLock = Cursor.lockState;
            var map = input.currentActionMap;
            if (map != null && map.enabled) { suspended = map; map.Disable(); }
        }
        State = next;
        Time.timeScale = Playing ? priorScale : 0;
        Cursor.visible = Playing ? priorCursor : next != Mode.Cutscene;
        Cursor.lockState = Playing ? priorLock : CursorLockMode.None;
        if (Playing)
        {
            if (suspended != null && input.currentActionMap == suspended && input.isActiveAndEnabled)
                suspended.Enable();
            suspended = null;
        }
    }

    private void HealthChanged()
    {
        if (survivor.IsDead && State != Mode.Loading) Finish(false);
    }

    public void Finish(bool escaped)
    {
        if (State == Mode.Dead || State == Mode.Complete || State == Mode.Loading) return;
        SetMode(escaped ? Mode.Complete : Mode.Dead);
        settings.SettingsUI.SetActive(false);
        settings.SettingsActive = false;
        headline.text = escaped ? "SIGNAL RECEIVED\nThe road to New Dawn is open." : "SIGNAL LOST\nYou didn't make it out.";
        result.SetActive(true);
    }

    private void Update()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if ((State == Mode.Dead || State == Mode.Complete) && k.rKey.wasPressedThisFrame) Retry();
        else if ((State == Mode.Dead || State == Mode.Complete || State == Mode.Paused) && k.mKey.wasPressedThisFrame) Menu();
    }

    public void Retry() => Load(SceneManager.GetActiveScene().name);
    public void Menu() => Load("Main Menu");
    private void Load(string scene)
    {
        if (State == Mode.Loading) return;
        SetMode(Mode.Loading);
        SceneManager.LoadSceneAsync(scene);
    }

    private void OnDestroy()
    {
        if (!initialized) return;
        if (survivor) survivor.OnHealthChanged.RemoveListener(HealthChanged);
        Time.timeScale = 1;
        Cursor.visible = true;
    }
}
