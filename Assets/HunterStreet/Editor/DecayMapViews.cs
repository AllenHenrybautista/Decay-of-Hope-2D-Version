using UnityEditor;
using UnityEngine.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class DecayMapViews
{
    const string XZ = "Assets/Scenes/Hunter Street XZ.unity";
    static bool IsXZ => SceneManager.GetActiveScene().path == XZ;
    const string Map = "Assets/Scenes/Hunter Street 2.5D.unity";
    const string Overhead = "Tools/Decay of Hope/Map Editing View &#1";
    const string Isometric = "Tools/Decay of Hope/Isometric View &#2";
    static string ResetKey => "DecayOfHope.MapView.Initialized." + Application.dataPath;

    static bool CanUse()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode &&
               (IsXZ || SceneManager.GetActiveScene().path == Map) &&
               PrefabStageUtility.GetCurrentPrefabStage() == null;
    }

    [InitializeOnLoadMethod]
    static void Install()
    {
        RenderPipelineManager.beginCameraRendering += (context, camera) =>
            Shader.SetGlobalFloat("_DecaySceneView", camera.cameraType == CameraType.SceneView ? 1f : 0f);
        RenderPipelineManager.endCameraRendering += (context, camera) =>
            Shader.SetGlobalFloat("_DecaySceneView", 0f);
        if (!Application.isBatchMode)
            SceneView.duringSceneGui += FirstView;
    }

    static void FirstView(SceneView view)
    {
        if (!CanUse() || Event.current.type != EventType.Repaint) return;
        string key = ResetKey + (IsXZ ? ".XZ" : "");
        if (EditorPrefs.GetBool(key)) return;
        SceneView.duringSceneGui -= FirstView;
        EditorApplication.delayCall += () =>
        {
            if (!view || !CanUse()) return;
            Apply(view, false, true);
            EditorPrefs.SetBool(key, true);
        };
    }

    [MenuItem(Overhead, true)]
    [MenuItem(Isometric, true)]
    static bool Validate() => CanUse();

    [MenuItem(Overhead)]
    static void EditMap() => Apply(SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>(), false, false);

    [MenuItem(Isometric)]
    static void Preview() => Apply(SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>(), true, false);

    internal static void Apply(SceneView view, bool preview, bool initial)
    {
        // The map axes are rotated clockwise in XY. Negative Z is above ground.
        Quaternion angle = IsXZ ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, -45);
        if (preview)
        {
            var street = Object.FindObjectOfType<HunterStreet>();
            if (!street || !street.isometric)
            {
                Debug.LogWarning("The map needs its Isometric camera reference for preview.");
                return;
            }
            angle = street.isometric.rotation;
        }

        Vector3 point = initial ? Vector3.zero : view.pivot;
        var selected = Selection.activeTransform;
        if (selected && selected.gameObject.scene == SceneManager.GetActiveScene() &&
            !(selected is RectTransform))
            point = selected.position;
        if (IsXZ) point.y = 0;
        else point.z = 0;
        float size = initial ? 24f : Mathf.Clamp(view.size, 3f, 145f);
        bool locked = view.isRotationLocked;
        view.isRotationLocked = false;
        view.in2DMode = false;
        view.LookAt(point, angle, size, true, true);
        view.isRotationLocked = locked;
        view.Repaint();
    }
}

