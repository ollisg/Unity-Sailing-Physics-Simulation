using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Boat > Seabed: puts a sample sea bottom into the open scene, a Unity Terrain with a Seabed component, so the waves
/// and the boat meet shallow water. The shape is made up (chosen), not a real place:
///  - a 1.2 km square north of the start (z from 150 m to 1350 m), 40 m deep at its edges,
///  - an island 240 m across at (100, 650) with a hill, ringed by a beach that shelves gently at first and then drops
///    to 40 m within about 260 m (a curve like a sandy beach's equilibrium profile near the shore),
///  - a sand bank 0.5 m below the surface at (-220, 380), 240 m by 100 m: shallower than the centreboard.
/// The start area and the test course (z below 150 m) stay deep open sea. Edit the terrain afterwards with Unity's
/// terrain tools; the Seabed reads it again on every change. Saves the terrain data and its textures in Assets/Graphics/Terrain.
/// </summary>
public static class SeabedSetup
{
    const string Folder = "Assets/Graphics/Terrain";
    const string ObjectName = "Seabed";
    const float SizeXZ = 1200f, Bottom = -40f, Top = 20f;
    static readonly Vector3 Origin = new Vector3(-600f, Bottom, 150f);
    static readonly Vector2 Island = new Vector2(100f, 650f);
    const float IslandRadius = 120f;
    static readonly Vector2 Bank = new Vector2(-220f, 380f);
    static readonly Vector2 BankRadii = new Vector2(120f, 50f);
    const float BankDepth = 0.5f;

    [MenuItem("Tools/Boat/Seabed/Create Sample Seabed (island and sand bank)")]
    static void Create()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("SeabedSetup: stop Play first."); return; }
        var old = GameObject.Find(ObjectName);
        if (old != null && old.GetComponent<Terrain>() != null)
        {
            if (!EditorUtility.DisplayDialog("Seabed", "The scene already has a Seabed terrain. Replace it?", "Replace", "Cancel")) return;
            Undo.DestroyObjectImmediate(old);
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Graphics", "Terrain");
        // start from clean assets: writing a new TerrainData over an old one loses its alpha maps
        foreach (var path in new[] { "/SampleSeabed.asset", "/SeabedSand.terrainlayer", "/SeabedGrass.terrainlayer" })
            AssetDatabase.DeleteAsset(Folder + path);

        var sea = Object.FindAnyObjectByType<GerstnerWaveController>();
        float water = sea != null ? sea.BaseHeight : 0f;

        var data = new TerrainData { heightmapResolution = 513 };
        data.size = new Vector3(SizeXZ, Top - Bottom, SizeXZ);
        int n = data.heightmapResolution;
        var h = new float[n, n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = Origin.x + SizeXZ * i / (n - 1), z = Origin.z + SizeXZ * j / (n - 1);
            float y = water + Height(x, z);
            h[j, i] = Mathf.Clamp01((y - (water + Bottom)) / (Top - Bottom));
        }
        data.SetHeights(0, 0, h);
        // save it as an asset before the layers go in: only an asset keeps its alpha map textures
        AssetDatabase.CreateAsset(data, Folder + "/SampleSeabed.asset");
        data.alphamapResolution = 256;   // before the layers: changing it afterwards makes new (unsaved) alpha maps

        data.terrainLayers = new[]
        {
            MakeLayer("SeabedSand", new Color(0.56f, 0.49f, 0.36f), new Color(0.46f, 0.40f, 0.29f), 4f),
            MakeLayer("SeabedGrass", new Color(0.20f, 0.30f, 0.11f), new Color(0.13f, 0.21f, 0.07f), 6f),
        };
        int am = data.alphamapResolution;
        var alpha = new float[am, am, 2];
        for (int j = 0; j < am; j++)
        for (int i = 0; i < am; i++)
        {
            float x = Origin.x + SizeXZ * (i + 0.5f) / am, z = Origin.z + SizeXZ * (j + 0.5f) / am;
            float g = Mathf.Clamp01((Height(x, z) - 2.5f) / 1.5f);   // grass above the beach
            alpha[j, i, 0] = 1f - g; alpha[j, i, 1] = g;
        }
        data.SetAlphamaps(0, 0, alpha);
        foreach (var tex in data.alphamapTextures)   // the alpha maps must be stored inside the TerrainData asset
            if (tex != null && !AssetDatabase.Contains(tex)) AssetDatabase.AddObjectToAsset(tex, data);
        EditorUtility.SetDirty(data);

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = ObjectName;
        go.transform.position = new Vector3(Origin.x, water + Bottom, Origin.z);
        var terrain = go.GetComponent<Terrain>();
        terrain.drawInstanced = true;
        go.AddComponent<Seabed>();
        Undo.RegisterCreatedObjectUndo(go, "Create Sample Seabed");
        Selection.activeGameObject = go;

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveScene(go.scene);
        Debug.Log("SeabedSetup: sample seabed made (island at x 100, z 650; sand bank 0.5 m deep at x -220, z 380). Scene saved.");
    }

    /// <summary>Height of the made-up bottom relative to calm water (m), at world x, z.</summary>
    static float Height(float x, float z)
    {
        // island: hill and beach on land, then a shelving bottom: depth = 0.15 d^(2/3) + 0.0005 d^2 at d m from the shore
        float r = Vector2.Distance(new Vector2(x, z), Island);
        float island;
        if (r < IslandRadius)
        {
            float t = 1f - r / IslandRadius;
            island = 3f * Mathf.Pow(t, 0.7f) + 14f * Mathf.Exp(-(r * r) / (2f * 45f * 45f));
        }
        else
        {
            float d = r - IslandRadius;
            island = -(0.15f * Mathf.Pow(d, 2f / 3f) + 0.0005f * d * d);
        }

        // sand bank: an elliptical mound
        float ex = (x - Bank.x) / BankRadii.x, ez = (z - Bank.y) / BankRadii.y;
        float bank = -(BankDepth + (-Bottom - BankDepth) * (1f - Mathf.Exp(-1.5f * (ex * ex + ez * ez))));

        return Mathf.Clamp(Mathf.Max(island, bank), Bottom, Top);
    }

    static TerrainLayer MakeLayer(string name, Color a, Color b, float tile)
    {
        string texPath = $"{Folder}/{name}.png";
        var tex = new Texture2D(64, 64, TextureFormat.RGB24, false);
        var rnd = new System.Random(name.GetHashCode());
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float nz = 0.5f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f) + 0.5f * (float)rnd.NextDouble();
            tex.SetPixel(x, y, Color.Lerp(a, b, nz));
        }
        System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(texPath);
        var layer = new TerrainLayer
        {
            diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath),
            tileSize = new Vector2(tile, tile)
        };
        AssetDatabase.CreateAsset(layer, $"{Folder}/{name}.terrainlayer");
        return layer;
    }
}
