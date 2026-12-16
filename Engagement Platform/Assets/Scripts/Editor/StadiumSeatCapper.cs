using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The stadium seats (SM_StadiumSeats.fbx) come from a stadium model that was only meant to be seen from the front:
/// the underside and the back of the seat pan are open. Tumbling between the debris you look right through them.
/// On import this closes every open edge loop of those meshes with flat faces, one per plane the loop runs through.
/// The caps get the plain seat colour from the baked texture. Done here instead of in Blender so a re-export of the
/// seats (Blender/StadiumSeats_prepare.py) stays closed too.
/// </summary>
public class StadiumSeatCapper : AssetPostprocessor
{
    const string SeatsFile = "SM_StadiumSeats.fbx";
    const float PlaneTolerance = 0.001f; // metres

    // Raise this when the capping changes, so Unity re-imports the seats instead of using its cached result.
    public override uint GetVersion() => 1;

    void OnPostprocessModel(GameObject root)
    {
        if (!assetPath.EndsWith(SeatsFile)) return;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) Cap(mf.sharedMesh);
    }

    static void Cap(Mesh mesh)
    {
        var verts = new List<Vector3>(mesh.vertices);
        var normals = new List<Vector3>(mesh.normals);
        var uvs = new List<Vector2>(mesh.uv);
        var tris = new List<int>(mesh.triangles);

        // Weld by position: the importer splits vertices on UV seams and hard edges.
        var keyToId = new Dictionary<Vector3Int, int>();
        var weld = new int[verts.Count];
        var welded = new List<Vector3>();
        var weldedUv = new List<Vector2>();
        for (int i = 0; i < verts.Count; i++)
        {
            var p = verts[i];
            var key = new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
            if (!keyToId.TryGetValue(key, out int id)) { id = welded.Count; keyToId[key] = id; welded.Add(p); weldedUv.Add(Vector2.zero); }
            weld[i] = id;
        }

        // Open edges are used by only one triangle. Keep them in that triangle's direction, so the loops come out ordered,
        // and remember a UV inside that triangle (away from the island border) for the cap colour.
        var edgeUse = new Dictionary<(int, int), int>();
        var next = new Dictionary<int, int>();
        var edgeUv = new Dictionary<int, Vector2>();
        for (int t = 0; t < tris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = weld[tris[t + e]], b = weld[tris[t + (e + 1) % 3]];
                var k = a < b ? (a, b) : (b, a);
                edgeUse[k] = edgeUse.TryGetValue(k, out int c) ? c + 1 : 1;
            }
        for (int t = 0; t < tris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = weld[tris[t + e]], b = weld[tris[t + (e + 1) % 3]];
                if (edgeUse[a < b ? (a, b) : (b, a)] != 1) continue;
                next[a] = b;
                edgeUv[a] = (uvs[tris[t]] + uvs[tris[t + 1]] + uvs[tris[t + 2]]) / 3f;
            }
        if (next.Count == 0) return;

        Vector3 centre = mesh.bounds.center;
        int added = 0;
        var done = new HashSet<int>();
        foreach (int start in new List<int>(next.Keys))
        {
            if (done.Contains(start)) continue;
            var loop = new List<int>();
            for (int v = start; !done.Contains(v) && next.ContainsKey(v); v = next[v]) { done.Add(v); loop.Add(v); }
            if (loop.Count < 3) continue;
            Vector2 capUv = edgeUv[loop[0]];

            foreach (var part in SplitIntoPlanes(loop, welded))
            {
                // Fan from the first point; the parts of these seats are convex.
                Vector3 n = Vector3.Cross(welded[part[1]] - welded[part[0]], welded[part[2]] - welded[part[0]]).normalized;
                Vector3 mid = Vector3.zero;
                foreach (int v in part) mid += welded[v];
                mid /= part.Count;
                bool flip = Vector3.Dot(n, mid - centre) < 0f; // the cap faces away from the seat's middle
                if (flip) n = -n;

                int baseIndex = verts.Count;
                foreach (int v in part) { verts.Add(welded[v]); normals.Add(n); uvs.Add(capUv); }
                for (int i = 1; i < part.Count - 1; i++)
                {
                    int a = baseIndex, b = baseIndex + i, c = baseIndex + i + 1;
                    // Front face: Cross(b - a, c - a) points along the normal (as in the rest of this mesh).
                    bool facesOut = Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), n) > 0f;
                    if (facesOut) { tris.Add(a); tris.Add(b); tris.Add(c); }
                    else { tris.Add(a); tris.Add(c); tris.Add(b); }
                    added++;
                }
            }
        }
        if (added == 0) return;

        if (mesh.subMeshCount != 1)
        {
            Debug.LogWarning($"StadiumSeatCapper: {mesh.name} has {mesh.subMeshCount} submeshes, left open.");
            return;
        }
        // Other vertex channels must keep the same length as the positions.
        int oldCount = mesh.vertexCount, extra = verts.Count - oldCount;
        var colors = new List<Color>(mesh.colors);
        var uv2 = new List<Vector2>(mesh.uv2);
        if (colors.Count == oldCount) for (int i = 0; i < extra; i++) colors.Add(Color.white);
        if (uv2.Count == oldCount) for (int i = 0; i < extra; i++) uv2.Add(uv2.Count > 0 ? uv2[0] : Vector2.zero);

        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        if (colors.Count == verts.Count) mesh.SetColors(colors);
        if (uv2.Count == verts.Count) mesh.SetUVs(1, uv2);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    /// <summary>
    /// Splits an open edge loop that bends around a corner into flat parts. Consecutive parts share their end point;
    /// each part is closed by the straight line between its first and last point.
    /// </summary>
    static List<List<int>> SplitIntoPlanes(List<int> loop, List<Vector3> pos)
    {
        List<List<int>> best = null;
        for (int s = 0; s < loop.Count; s++) // try every start: starting on a corner gives the fewest parts
        {
            var parts = new List<List<int>>();
            var cur = new List<int> { loop[s] };
            for (int i = 1; i <= loop.Count; i++)
            {
                int v = loop[(s + i) % loop.Count];
                if (!OnPlane(cur, v, pos))
                {
                    parts.Add(cur);
                    cur = new List<int> { cur[cur.Count - 1] };
                }
                cur.Add(v);
            }
            parts.Add(cur);
            // Count the leftover two-point pieces too: they mean the start was not on a corner and a gap would stay open.
            if (best == null || parts.Count < best.Count) best = parts;
        }
        best.RemoveAll(p => p.Count < 3);
        return best;
    }

    static bool OnPlane(List<int> part, int v, List<Vector3> pos)
    {
        if (part.Count < 3) return true;
        Vector3 a = pos[part[0]];
        Vector3 n = Vector3.zero;
        for (int i = 2; i < part.Count && n.sqrMagnitude < 1e-12f; i++)
            n = Vector3.Cross(pos[part[1]] - a, pos[part[i]] - a);
        if (n.sqrMagnitude < 1e-12f) return true; // still a straight line
        return Mathf.Abs(Vector3.Dot(n.normalized, pos[v] - a)) < PlaneTolerance;
    }
}
