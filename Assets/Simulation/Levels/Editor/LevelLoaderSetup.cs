using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Level > Add Level Loader to Scene: adds a "Level" object with a LevelLoader that uses
/// the sample level. The scene is only marked dirty: save it yourself.
/// </summary>
public static class LevelLoaderSetup
{
    const string SampleLevel = "Assets/Levels/Windward Leeward.json";

    [MenuItem("Tools/Level/Add Level Loader to Scene")]
    public static void AddToScene()
    {
        var existing = Object.FindAnyObjectByType<LevelLoader>();
        if (existing != null)
        {
            Selection.activeObject = existing;
            Debug.Log("LevelLoaderSetup: the scene already has a LevelLoader.");
            return;
        }

        var go = new GameObject("Level");
        Undo.RegisterCreatedObjectUndo(go, "Add Level Loader");
        var loader = go.AddComponent<LevelLoader>();
        loader.level = AssetDatabase.LoadAssetAtPath<TextAsset>(SampleLevel);
        if (loader.level == null) Debug.LogWarning("LevelLoaderSetup: sample level not found at " + SampleLevel);

        Selection.activeObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
    }
}
