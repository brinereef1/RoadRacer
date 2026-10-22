using System.Collections.Generic;
using UnityEngine;

/// <summary>Triangle grid for one mesh (built once, shared by every ground instance using that mesh).</summary>
public class GroundMeshData
{
    private Vector3[] verts;
    private int[] tris;
    private List<int>[] cells;
    private float minX, minZ, cellW, cellH;
    private int cellsX, cellsZ;

    public static GroundMeshData Build(Mesh mesh)
    {
        if (mesh == null) return null;
        if (!mesh.isReadable)
        {
            Debug.LogError($"GroundMeshData: mesh '{mesh.name}' is not readable. " +
                           "Select the model asset and enable Read/Write in its Import Settings.");
            return null;
        }

        var d = new GroundMeshData { verts = mesh.vertices, tris = mesh.triangles };
        int triCount = d.tris.Length / 3;
        if (triCount == 0) return null;

        Bounds b = mesh.bounds;
        d.minX = b.min.x;
        d.minZ = b.min.z;

        // ~4 triangles per cell.
        float area = Mathf.Max(1e-6f, b.size.x * b.size.z);
        float cell = Mathf.Sqrt(area * 4f / triCount);
        d.cellsX = Mathf.Clamp(Mathf.CeilToInt(b.size.x / cell), 1, 1024);
        d.cellsZ = Mathf.Clamp(Mathf.CeilToInt(b.size.z / cell), 1, 1024);
        d.cellW = Mathf.Max(1e-6f, b.size.x / d.cellsX);
        d.cellH = Mathf.Max(1e-6f, b.size.z / d.cellsZ);
        d.cells = new List<int>[d.cellsX * d.cellsZ];

        for (int t = 0; t < triCount; t++)
        {
            Vector3 a = d.verts[d.tris[t * 3]];
            Vector3 bb = d.verts[d.tris[t * 3 + 1]];
            Vector3 c = d.verts[d.tris[t * 3 + 2]];

            int x0 = d.CellX(Mathf.Min(a.x, bb.x, c.x));
            int x1 = d.CellX(Mathf.Max(a.x, bb.x, c.x));
            int z0 = d.CellZ(Mathf.Min(a.z, bb.z, c.z));
            int z1 = d.CellZ(Mathf.Max(a.z, bb.z, c.z));

            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int i = cz * d.cellsX + cx;
                    if (d.cells[i] == null) d.cells[i] = new List<int>(8);
                    d.cells[i].Add(t);
                }
        }
        return d;
    }

    private int CellX(float x) => Mathf.Clamp(Mathf.FloorToInt((x - minX) / cellW), 0, cellsX - 1);
    private int CellZ(float z) => Mathf.Clamp(Mathf.FloorToInt((z - minZ) / cellH), 0, cellsZ - 1);

    /// <summary>Highest surface point straight above/below (lx, lz) in the mesh's local space.</summary>
    public bool TryQuery(float lx, float lz, out float ly, out Vector3 normal)
    {
        ly = 0f;
        normal = Vector3.up;

        if (lx < minX || lz < minZ || lx > minX + cellW * cellsX || lz > minZ + cellH * cellsZ)
            return false;

        List<int> list = cells[CellZ(lz) * cellsX + CellX(lx)];
        if (list == null) return false;

        bool found = false;
        float bestY = float.NegativeInfinity;

        for (int k = 0; k < list.Count; k++)
        {
            int t = list[k] * 3;
            Vector3 a = verts[tris[t]];
            Vector3 b = verts[tris[t + 1]];
            Vector3 c = verts[tris[t + 2]];

            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) continue; // vertical or degenerate

            float u = ((b.z - c.z) * (lx - c.x) + (c.x - b.x) * (lz - c.z)) / d;
            float v = ((c.z - a.z) * (lx - c.x) + (a.x - c.x) * (lz - c.z)) / d;
            float w = 1f - u - v;
            const float eps = -1e-4f;
            if (u < eps || v < eps || w < eps) continue;

            float y = u * a.y + v * b.y + w * c.y;
            if (y <= bestY) continue;

            bestY = y;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            normal = n.y < 0f ? -n : n;
            found = true;
        }

        ly = bestY;
        return found;
    }
}

/// <summary>One ground renderer instance: a mesh grid plus the transform it currently sits at.</summary>
public class GroundMeshPart
{
    public Renderer renderer;
    public Transform tf;
    public GroundMeshData data;

    public bool TrySample(float x, float z, out Vector3 point, out Vector3 normal)
    {
        point = default;
        normal = Vector3.up;

        Bounds wb = renderer.bounds; // follows the transform when the segment is moved
        if (x < wb.min.x || x > wb.max.x || z < wb.min.z || z > wb.max.z) return false;

        Vector3 local = tf.InverseTransformPoint(new Vector3(x, tf.position.y, z));
        if (!data.TryQuery(local.x, local.z, out float ly, out Vector3 ln)) return false;

        point = tf.TransformPoint(new Vector3(local.x, ly, local.z));
        normal = tf.TransformDirection(ln).normalized;
        if (normal.y < 0f) normal = -normal;
        return true;
    }
}