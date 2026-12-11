using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Reads a hull OBJ written by tools/dsyhs_hull.py into a Mesh in Unity's axes (that file negates x and reverses the
/// faces for importers that flip x). The file is read from disk, not through Unity's model importer, so it works in the
/// Editor only. Used by the DSYHS tow test (the hull it tows) and the start menu (the hull it shows).
/// </summary>
public static class ObjMesh
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The mesh at <paramref name="path"/>, every length multiplied by <paramref name="scale"/>; null if the file is missing.</summary>
    public static Mesh Read(string path, float scale, string name = null)
    {
        if (!File.Exists(path)) return null;
        var verts = new List<Vector3>(); var tris = new List<int>();
        foreach (var line in File.ReadAllLines(path))
        {
            var p = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 4) continue;
            if (p[0] == "v") verts.Add(scale * new Vector3(-float.Parse(p[1], Inv), float.Parse(p[2], Inv), float.Parse(p[3], Inv)));
            else if (p[0] == "f") { tris.Add(int.Parse(p[1]) - 1); tris.Add(int.Parse(p[3]) - 1); tris.Add(int.Parse(p[2]) - 1); }
        }
        var mesh = new Mesh { name = name ?? Path.GetFileNameWithoutExtension(path) };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}
