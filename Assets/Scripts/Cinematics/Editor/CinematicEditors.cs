using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditorInternal;
using System.Collections.Generic;
using Kind = CinematicAction.Kind;

[CustomEditor(typeof(CinematicSequence))]
public sealed class CinematicSequenceEditor : Editor
{
    private ReorderableList list;
    private SerializedProperty actions;
    private CinematicSequence Sequence => (CinematicSequence)target;

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    private void OnEnable()
    {
        actions = serializedObject.FindProperty("actions");
        list = new ReorderableList(serializedObject, actions, true, true, true, true);
        list.drawHeaderCallback = r => EditorGUI.LabelField(r, "Actions     /     Drag to reorder");
        list.drawElementCallback = (r, i, active, focus) =>
        {
            if (i >= actions.arraySize) return;
            var p = actions.GetArrayElementAtIndex(i);
            var type = (Kind)p.FindPropertyRelative("type").enumValueIndex;
            string title = p.FindPropertyRelative("label").stringValue;
            string mode = p.FindPropertyRelative("parallel").boolValue ? "  +  " : "      ";
            EditorGUI.LabelField(r, (i+1).ToString("00") + mode + type + "    " + title);
        };
        list.onAddDropdownCallback = (rect, _) =>
        {
            var menu = new GenericMenu();
            foreach (Kind kind in System.Enum.GetValues(typeof(Kind)))
                menu.AddItem(new GUIContent(kind.ToString()), false, () =>
                {
                    Undo.RecordObject(Sequence, "Add cinematic action");
                    Sequence.actions.Add(new CinematicAction { type = kind });
                    PrefabUtility.RecordPrefabInstancePropertyModifications(Sequence);
                    EditorUtility.SetDirty(Sequence);
                    serializedObject.Update();
                    list.index = Sequence.actions.Count - 1;
                    Repaint();
                });
            menu.DropDown(rect);
        };
        list.index = actions.arraySize == 0 ? -1 : 0;
    }

    private static void Fields(SerializedProperty p, params string[] names)
    {
        foreach (var field in names) EditorGUILayout.PropertyField(p.FindPropertyRelative(field), true);
    }

    private static void States(AnimatorStateMachine sm, string prefix, List<string> names)
    {
        foreach (var state in sm.states) names.Add(prefix + state.state.name);
        foreach (var child in sm.stateMachines)
            States(child.stateMachine, prefix + child.stateMachine.name + ".", names);
    }

    private void AnimationPicker(SerializedProperty p)
    {
        var actor = p.FindPropertyRelative("actor").objectReferenceValue as CinematicActor;
        var animator = actor ? actor.GetComponent<Animator>() : null;
        var runtime = animator ? animator.runtimeAnimatorController : null;
        if (runtime is AnimatorOverrideController over) runtime = over.runtimeAnimatorController;
        if (!(runtime is UnityEditor.Animations.AnimatorController controller) || controller.layers.Length == 0)
        {
            Fields(p,"state");
            EditorGUILayout.HelpBox("Assign an actor with an Animator Controller.", MessageType.Warning);
            return;
        }
        var names = new List<string> { "Select state" };
        var layer = controller.layers[0];
        States(layer.stateMachine, "", names);
        var state = p.FindPropertyRelative("state");
        string prefix = layer.name + ".";
        string value = state.stringValue;
        var index = names.IndexOf(value.StartsWith(prefix) ? value.Substring(prefix.Length) : value);
        int selected = EditorGUILayout.Popup("Animation", Mathf.Max(0,index), names.ToArray());
        if (selected != Mathf.Max(0,index))
            state.stringValue = selected == 0 ? "" : names[selected].Contains(".") ?
                layer.name + "." + names[selected] : names[selected];
        if (index < 0 && state.stringValue.Length > 0 && !names.Contains(state.stringValue.Replace(layer.name + ".", "")))
            EditorGUILayout.HelpBox("Missing state " + state.stringValue, MessageType.Warning);
    }

    private void Details(SerializedProperty p)
    {
        EditorGUILayout.Space();
        Fields(p, "label","type","delay","parallel");
        var type = (Kind)p.FindPropertyRelative("type").enumValueIndex;
        switch (type)
        {
            case Kind.Camera:
                Fields(p,"target","offset","zoom","duration","easing");
                EditorGUILayout.HelpBox("Leave Target empty to pan from the current camera position. Offset is in world units.",MessageType.None);
                break;
            case Kind.Move:
                Fields(p,"actor","path","speed","run","snapToFirst","facing");
                var path = p.FindPropertyRelative("path").objectReferenceValue;
                if (path && GUILayout.Button("Edit waypoints in Scene view")) Selection.activeObject = ((CinematicWaypointPath)path).gameObject;
                break;
            case Kind.Face: Fields(p,"actor","facing"); break;
            case Kind.Animation:
                Fields(p,"actor"); AnimationPicker(p);
                Fields(p,"facing","playbackSpeed","loop");
                if (p.FindPropertyRelative("loop").boolValue) Fields(p,"duration");
                break;
            case Kind.Dialogue: Fields(p,"speaker","line","charactersPerSecond","autoAdvance"); break;
            case Kind.Shake: Fields(p,"duration","strength"); break;
            case Kind.Fade: Fields(p,"duration","opacity"); break;
            case Kind.Sound: Fields(p,"clip","volume"); break;
            case Kind.Wait: Fields(p,"duration"); break;
            case Kind.Join: EditorGUILayout.HelpBox("Wait for all earlier actions to finish.",MessageType.Info); break;
        }
        Fields(p,"onStart","onComplete");
    }

    private void OnSceneGUI()
    {
        if (list == null || list.index < 0 || list.index >= Sequence.actions.Count) return;
        var shot = Sequence.actions[list.index];
        if (shot.type != Kind.Camera || !shot.target || Application.isPlaying) return;
        Vector3 center = shot.target.position + (Vector3)shot.offset;
        float aspect = Sequence.director && Sequence.director.lens ? Sequence.director.lens.aspect : 16f / 9;
        using (new Handles.DrawingScope(Color.cyan))
        {
            Handles.DrawWireCube(center, new Vector3(2 * aspect * shot.zoom, 2 * shot.zoom, 0));
            Handles.Label(center, "  " + shot.label);
            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(center, Quaternion.identity);
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(Sequence, "Adjust camera framing");
            shot.offset = moved - shot.target.position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(Sequence);
            EditorUtility.SetDirty(Sequence);
            Repaint();
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject,"m_Script","actions","onStart","onComplete","onSkipped");
        var d = Sequence.director;
        bool valid = list.index >= 0 && list.index < actions.arraySize;
        using (new EditorGUI.DisabledScope(!Application.isPlaying || !d))
        {
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!d || d.Running || !d.session || !d.session.Playing || actions.arraySize == 0))
            {
                if (GUILayout.Button("Preview all")) d.Preview(Sequence);
                using (new EditorGUI.DisabledScope(!valid))
                    if (GUILayout.Button("Test selected")) d.Preview(Sequence, list.index);
            }
            using (new EditorGUI.DisabledScope(!d || !d.Previewing))
                if (GUILayout.Button("Stop")) d.StopPreview();
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.HelpBox("Test in Play Mode during normal gameplay. Tests restore positions and suppress UnityEvents. + means parallel.", MessageType.Info);
        using (new EditorGUI.DisabledScope(d && d.Running))
        {
            list.DoLayoutList();
            if (list.index >= 0 && list.index < actions.arraySize)
                Details(actions.GetArrayElementAtIndex(list.index));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Sequence events",EditorStyles.boldLabel);
            foreach (var key in new[]{"onStart","onSkipped","onComplete"})
                EditorGUILayout.PropertyField(serializedObject.FindProperty(key),true);
        }
        serializedObject.ApplyModifiedProperties();
        for (int i=0; i<Sequence.actions.Count; i++)
        {
            string issue = Sequence.actions[i].Problem();
            if (issue != null) EditorGUILayout.HelpBox("Action "+(i+1)+"  "+issue, MessageType.Warning);
        }
    }
}

[CustomEditor(typeof(CinematicWaypointPath))]
public sealed class CinematicWaypointPathEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var path = (CinematicWaypointPath)target;
        var owner = path.GetComponentInParent<CinematicSequence>();
        if (owner && GUILayout.Button("Back to sequence")) Selection.activeGameObject = owner.gameObject;
        if (GUILayout.Button("Add waypoint"))
        {
            Undo.RecordObject(path,"Add waypoint");
            int n = path.points.Count;
            path.points.Add(new CinematicWaypointPath.Point {
                position = n == 0 ? (Vector2)path.transform.position : path.points[n-1].position + Vector2.right
            });
            PrefabUtility.RecordPrefabInstancePropertyModifications(path);
            EditorUtility.SetDirty(path);
            SceneView.RepaintAll();
        }
    }

    private void OnSceneGUI()
    {
        var path = (CinematicWaypointPath)target;
        for (int i=0;i<path.points.Count;i++)
        {
            var point = path.points[i];
            Vector3 pos = point.position;
            float size = HandleUtility.GetHandleSize(pos);
            Handles.Label(pos + Vector3.up * size * .18f, (i+1).ToString() +
                (point.wait > 0 ? "  " + point.wait.ToString("0.##") + "s" : ""));
            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(pos,Quaternion.identity);
            if (!EditorGUI.EndChangeCheck()) continue;
            Undo.RecordObject(path,"Move waypoint");
            point.position = moved;
            PrefabUtility.RecordPrefabInstancePropertyModifications(path);
            EditorUtility.SetDirty(path);
        }
    }
}
