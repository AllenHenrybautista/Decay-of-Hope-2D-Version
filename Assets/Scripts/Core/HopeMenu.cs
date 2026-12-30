using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class HopeMenu : MonoBehaviour
{
    public Button play, settings, quit, resume, load;
    public TMP_Text first, second, third, caption;
    public Camera view;
    public CanvasGroup menuGroup;
    public Image fade;
    public string level = "Hunter Street 2.5D";
    public float parallax = .17f;
    bool options, busy;
    float focus, elapsed;
    Vector2 offset;
    Vector3 origin;
    const string VolumeKey = "Hope.MasterVolume";

    void Awake()
    {
        Time.timeScale = 1;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
        origin = view.transform.position;
        play.onClick.AddListener(Play);
        settings.onClick.AddListener(Options);
        quit.onClick.AddListener(Back);
    }

    void Start() { Refresh(); play.Select(); }

    void Update()
    {
        var k = Keyboard.current;
        if (busy) return;
        if (options && k != null && k.escapeKey.wasPressedThisFrame) Back();
        if (EventSystem.current && !EventSystem.current.currentSelectedGameObject &&
            k != null && (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame)) play.Select();
        Highlight(play, first);
        Highlight(settings, second);
        Highlight(quit, third);
    }

    static void Highlight(Button b, TMP_Text label)
    {
        bool selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == b.gameObject;
        b.image.color = selected ? Color.white : Color.clear;
        label.color = selected ? new Color32(27,18,11,255) : new Color32(245,220,181,255);
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;
        var mouse = Mouse.current;
        Vector2 p = mouse == null ? Vector2.zero : (Vector2)view.ScreenToViewportPoint(mouse.position.ReadValue()) * 2 - Vector2.one;
        offset = Vector2.Lerp(offset, Vector2.ClampMagnitude(p,1), 1-Mathf.Exp(-4*dt));
        focus = Mathf.Lerp(focus,options ? 1 : 0,1-Mathf.Exp(-5*dt));
        float ratio = Mathf.Min(1,view.aspect/(16f/9));
        float zoom = 0;
        if (busy)
        {
            elapsed += dt;
            zoom = Mathf.SmoothStep(0,1,elapsed/1.25f);
            menuGroup.alpha = 1-Mathf.Clamp01(elapsed*2);
            fade.color = new Color(0,0,0,Mathf.SmoothStep(0,1,(elapsed-.65f)/.6f));
            if (elapsed >= 1.25f) { enabled=false; SceneManager.LoadSceneAsync(level); }
        }
        view.fieldOfView = 2*Mathf.Rad2Deg*Mathf.Atan(.5f/ratio);
        view.transform.position = origin + new Vector3(
            offset.x*parallax+.065f*Mathf.Sin(t*.42f)+.6f*zoom,
            offset.y*parallax*.55f+.035f*Mathf.Sin(t*.72f)+.77f*focus-1.24f*zoom,
            1.28f*focus+3.5f*zoom);
    }

    public void Play()
    {
        if (busy) return;
        if (options)
        {
            int step = Mathf.RoundToInt(AudioListener.volume * 4);
            AudioListener.volume = step == 0 ? 1 : (step - 1)/4f;
            PlayerPrefs.SetFloat(VolumeKey,AudioListener.volume);
            Refresh();
            return;
        }
        busy = true;
        menuGroup.interactable = false;
    }

    void Options()
    {
        if (busy) return;
        if (options)
        {
            bool full = !Screen.fullScreen;
            Screen.fullScreen = full;
            second.text = full ? "FULLSCREEN" : "WINDOWED";
            return;
        }
        options=true;
        Refresh();
        play.Select();
    }

    void Back()
    {
        if (busy) return;
        if (!options) { Application.Quit(); return; }
        options=false;
        PlayerPrefs.Save();
        Refresh();
        settings.Select();
    }

    void Refresh()
    {
        caption.gameObject.SetActive(options);
        resume.gameObject.SetActive(!options);
        load.gameObject.SetActive(!options);
        first.text = options ? "VOLUME " + Mathf.RoundToInt(AudioListener.volume*100) + "%" : "NEW GAME";
        second.text = options ? (Screen.fullScreen ? "FULLSCREEN" : "WINDOWED") : "SETTINGS";
        third.text = options ? "BACK" : "QUIT";
    }
}