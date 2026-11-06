using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Attach to the ROOT of the road prefab, then click "Snap Roads".
// It keeps the pieces where they already are and only removes the small overlaps/gaps
// between neighbouring "Road" pieces along the direction the road runs.
public class RoadSnapper : MonoBehaviour
{
    public enum Axis { Auto, X, Y, Z }

    [Tooltip("Name of the children to snap")]
    public string childName = "Road";

    [Tooltip("Auto = detect the direction the pieces are laid out in (check the Console to see what it picked)")]
    public Axis lengthAxis = Axis.Auto;

    [Tooltip("0 = perfect join. Negative = tiny overlap to hide seams")]
    public float gap = 0f;

    [Tooltip("A piece is only moved if the correction is smaller than this fraction of its length. Protects the layout from big jumps.")]
    [Range(0.01f, 1f)] public float maxFixFraction = 0.5f;

    public bool logDetails = true;

    [System.Serializable]
    public class SavedPos { public Transform t; public Vector3 localPos; }
    [SerializeField, HideInInspector] List<SavedPos> saved = new List<SavedPos>();

    [ContextMenu("Snap Roads")]
    public void SnapRoads()
    {
        Transform rootT = transform;

        // 1) collect "Road" children (top-most only, so a nested Road is never moved twice)
        var found = new List<Transform>();
        foreach (Transform t in rootT.GetComponentsInChildren<Transform>(true))
        {
            if (t == rootT) continue;
            if (t.name == childName || t.name.StartsWith(childName + " ("))
                found.Add(t);
        }
        var roads = found.Where(r => !found.Any(o => o != r && r.IsChildOf(o))).ToList();
        roads = roads.Where(r => r.GetComponentInChildren<MeshFilter>() != null).ToList();

        if (roads.Count < 2)
        {
            Debug.LogWarning($"RoadSnapper: found {roads.Count} usable '{childName}' piece(s). Need at least 2.");
            return;
        }

        // 2) bounds of each piece in the root's local space
        var bs = roads.Select(r => GetBounds(rootT, r)).ToArray();

        // 3) pick the axis
        int a;
        if (lengthAxis == Axis.Auto)
        {
            float[] spread = new float[3];
            for (int ax = 0; ax < 3; ax++)
                spread[ax] = bs.Max(b => b.center[ax]) - bs.Min(b => b.center[ax]);
            a = spread[0] >= spread[1] && spread[0] >= spread[2] ? 0 : (spread[2] >= spread[1] ? 2 : 1);
        }
        else a = (int)lengthAxis - 1;

        Vector3 axisDir = a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;
        int[] cross = a == 0 ? new[] { 2 } : a == 2 ? new[] { 0 } : new[] { 0, 2 };

        if (logDetails)
        {
            Debug.Log($"RoadSnapper: using axis {"XYZ"[a]} on {roads.Count} pieces.");
            for (int i = 0; i < roads.Count; i++)
                Debug.Log($"  {roads[i].name}: min {bs[i].min} max {bs[i].max} size {bs[i].size}");
        }

        // 4) remember original positions so they can be restored
        saved.Clear();
        foreach (var r in roads) saved.Add(new SavedPos { t = r, localPos = r.localPosition });

        // 5) walk along the road in its current order
        int[] order = Enumerable.Range(0, roads.Count).OrderBy(i => bs[i].center[a]).ToArray();

#if UNITY_EDITOR
        Undo.SetCurrentGroupName("Snap Roads");
        int group = Undo.GetCurrentGroup();
#endif
        int moved = 0;
        for (int k = 1; k < order.Length; k++)
        {
            int i = order[k];

            // find the previous piece in the SAME lane (overlapping on the cross axis) that ends furthest along
            int best = -1;
            float bestMax = float.NegativeInfinity;
            for (int m = 0; m < k; m++)
            {
                int j = order[m];
                if (!SameLane(bs[i], bs[j], cross)) continue;
                if (bs[j].max[a] > bestMax) { bestMax = bs[j].max[a]; best = j; }
            }
            if (best < 0) continue; // no neighbour in this lane, leave it alone

            float delta = (bestMax + gap) - bs[i].min[a];
            float limit = bs[i].size[a] * maxFixFraction;

            if (Mathf.Abs(delta) > limit)
            {
                if (logDetails)
                    Debug.LogWarning($"RoadSnapper: skipped '{roads[i].name}' (needs {delta:F3} shift, limit {limit:F3}). It isn't directly next to its neighbour along {"XYZ"[a]}.");
                continue;
            }
            if (Mathf.Abs(delta) < 1e-5f) continue;

            Vector3 worldDelta = rootT.TransformVector(axisDir * delta);
#if UNITY_EDITOR
            Undo.RecordObject(roads[i], "Snap Road");
#endif
            roads[i].position += worldDelta;
            var nb = bs[i]; nb.center += axisDir * delta; bs[i] = nb;
            moved++;
#if UNITY_EDITOR
            EditorUtility.SetDirty(roads[i]);
            if (PrefabUtility.IsPartOfPrefabInstance(roads[i]))
                PrefabUtility.RecordPrefabInstancePropertyModifications(roads[i]);
#endif
        }
#if UNITY_EDITOR
        Undo.CollapseUndoOperations(group);
#endif
        Debug.Log($"RoadSnapper: moved {moved} of {roads.Count} pieces along {"XYZ"[a]}.");
    }

    [ContextMenu("Restore Original Positions")]
    public void RestorePositions()
    {
        foreach (var s in saved)
        {
            if (s.t == null) continue;
#if UNITY_EDITOR
            Undo.RecordObject(s.t, "Restore Road");
#endif
            s.t.localPosition = s.localPos;
#if UNITY_EDITOR
            EditorUtility.SetDirty(s.t);
            if (PrefabUtility.IsPartOfPrefabInstance(s.t))
                PrefabUtility.RecordPrefabInstancePropertyModifications(s.t);
#endif
        }
        Debug.Log("RoadSnapper: restored positions from before the last snap.");
    }

    static bool SameLane(Bounds p, Bounds q, int[] cross)
    {
        foreach (int c in cross)
        {
            float overlap = Mathf.Min(p.max[c], q.max[c]) - Mathf.Max(p.min[c], q.min[c]);
            float minSize = Mathf.Min(p.size[c], q.size[c]);
            if (overlap <= 0f || overlap < 0.25f * minSize) return false;
        }
        return true;
    }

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

#if UNITY_EDITOR
[CustomEditor(typeof(RoadSnapper))]
public class RoadSnapperEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        GUILayout.Space(6);
        var s = (RoadSnapper)target;
        if (GUILayout.Button("Snap Roads", GUILayout.Height(28))) s.SnapRoads();
        if (GUILayout.Button("Restore Original Positions")) s.RestorePositions();
    }
}
#endif