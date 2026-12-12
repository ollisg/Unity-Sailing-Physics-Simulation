using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Writes a boat prefab's hierarchy (names, local and world positions, scales, mesh bounds, components) to
/// TestResults/prefab_dump_&lt;name&gt;.txt, to see what a boat is made of before building another from its parts.</summary>
public static class PrefabDump
{
    [MenuItem("Tools/Boat/Boats/Dump ILCA 7 Prefab")]
    static void DumpIlca() => Dump("Assets/Resources/Boats/ILCA 7.prefab");

    static void Dump(string path)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        var sb = new StringBuilder(path + "\n");
        Walk(root.transform, root.transform, 0, sb);
        PrefabUtility.UnloadPrefabContents(root);
        string file = Path.Combine(ProjectPaths.Results, "prefab_dump_" + Path.GetFileNameWithoutExtension(path).Replace(' ', '_') + ".txt");
        File.WriteAllText(file, sb.ToString());
        Debug.Log("PrefabDump: wrote " + file);
    }

    static void Walk(Transform t, Transform root, int depth, StringBuilder sb)
    {
        var comps = new StringBuilder();
        foreach (var c in t.GetComponents<Component>()) if (c != null && !(c is Transform)) comps.Append(c.GetType().Name).Append(' ');
        string mesh = "";
        var mf = t.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            mesh = $" mesh {mf.sharedMesh.name} bounds centre {b.center.ToString("F3")} size {b.size.ToString("F3")} readable {mf.sharedMesh.isReadable}";
            var r = t.GetComponent<Renderer>();
            if (r != null) mesh += $" world bounds min {(root.InverseTransformPoint(r.bounds.min)).ToString("F3")} max {(root.InverseTransformPoint(r.bounds.max)).ToString("F3")}";
        }
        sb.Append(new string(' ', depth * 2)).Append(t.name).Append("  local pos ").Append(t.localPosition.ToString("F3"))
          .Append(" rot ").Append(t.localEulerAngles.ToString("F1")).Append(" scale ").Append(t.localScale.ToString("F3"))
          .Append("  [").Append(comps.ToString().Trim()).Append(']').Append(mesh).Append('\n');
        foreach (Transform c in t) Walk(c, root, depth + 1, sb);
    }
}
