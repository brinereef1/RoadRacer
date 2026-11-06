#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Put this file in a folder named "Editor" inside Assets.
// Open it from: Tools > Road Snap Tool
public class RoadSnapTool : EditorWindow
{
    enum Axis { X, Y, Z }

    GameObject root;
    string childName = "Road";
    Axis lengthAxis = Axis.Z;
    float gap = 0f; // positive = leave a gap, negative = overlap on purpose

    [MenuItem("Tools/Road Snap Tool")]
    static void Open() => GetWindow<RoadSnapTool>("Road Snap Tool");

    void OnEnable()
    {
        if (Selection.activeGameObject != null) root = Selection.activeGameObject;
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Drag the road prefab root (from the scene, or open the prefab in Prefab Mode and drag the root from the Hierarchy).",
            MessageType.Info);

        root = (GameObject)EditorGUILayout.ObjectField("Road Root", root, typeof(GameObject), true);
        childName = EditorGUILayout.TextField("Child Name", childName);
        lengthAxis = (Axis)EditorGUILayout.EnumPopup("Road Length Axis", lengthAxis);
        gap = EditorGUILayout.FloatField("Gap Between Pieces", gap);

        GUILayout.Space(8);
        using (new EditorGUI.DisabledScope(root == null))
        {
            if (GUILayout.Button("Snap Roads", GUILayout.Height(30)))
                Snap();
        }
    }

    void Snap()
    {
        Transform rootT = root.transform;

        var roads = new List<Transform>();
        foreach (Transform t in rootT.GetComponentsInChildren<Transform>(true))
        {
            if (t == rootT) continue;
            if (t.name == childName || t.name.StartsWith(childName + " (")) // handles "Road (1)" etc.
                roads.Add(t);
        }

        if (roads.Count < 2)
        {
            Debug.LogWarning($"RoadSnapTool: found {roads.Count} child(ren) named '{childName}'. Need at least 2.");
            return;
        }

        int a = (int)lengthAxis;
        Vector3 axisDir = lengthAxis == Axis.X ? Vector3.right : lengthAxis == Axis.Y ? Vector3.up : Vector3.forward;

        // Sort pieces by their position along the chosen axis (in root-local space)
        roads = roads.OrderBy(r => GetBounds(rootT, r).center[a]).ToList();

        Undo.SetCurrentGroupName("Snap Roads");
        int group = Undo.GetCurrentGroup();

        float prevMax = GetBounds(rootT, roads[0]).max[a];

        for (int i = 1; i < roads.Count; i++)
        {
            Transform r = roads[i];
            Bounds b = GetBounds(rootT, r);

            float delta = (prevMax + gap) - b.min[a];
            Vector3 worldDelta = rootT.TransformVector(axisDir * delta);

            Undo.RecordObject(r, "Snap Road");
            r.position += worldDelta;
            EditorUtility.SetDirty(r);

            prevMax = b.max[a] + delta;
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log($"RoadSnapTool: snapped {roads.Count} pieces along {lengthAxis}.");
    }

    // Bounds of all meshes under 'piece', expressed in the root's local space
    static Bounds GetBounds(Transform rootT, Transform piece)
    {
        bool has = false;
        Bounds result = new Bounds();

        foreach (MeshFilter mf in piece.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;

            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(x, y, z));
                Vector3 p = rootT.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!has) { result = new Bounds(p, Vector3.zero); has = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }
}
#endif