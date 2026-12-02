using System;
using UnityEngine;

/// <summary>
/// A sailing course: a start line, buoys to round and a goal. Stored as JSON (see Assets/Levels).
/// All positions are on the water plane, in metres, as (x, z) relative to the LevelLoader's transform.
/// Seen from above: +X is right, +Z is up, as on the wind dial.
/// </summary>
[Serializable]
public class LevelData
{
    public string name = "Untitled";
    public StartLine startLine = new StartLine();
    public Buoy[] buoys = new Buoy[0];
    public Goal goal = new Goal();

    /// <summary>Two marks; the start line runs between them.</summary>
    [Serializable]
    public class StartLine
    {
        public Vector2 pinA = new Vector2(-10f, 0f);
        public Vector2 pinB = new Vector2(10f, 0f);

        public Vector2 Centre => 0.5f * (pinA + pinB);
        public float Length => Vector2.Distance(pinA, pinB);
    }

    [Serializable]
    public class Buoy
    {
        public Vector2 position;
    }

    /// <summary>Finish point with the radius around it that counts as reaching it.</summary>
    [Serializable]
    public class Goal
    {
        public Vector2 position = new Vector2(0f, 100f);
        [Min(0.1f)] public float radius = 5f;
    }

    public static LevelData FromJson(string json)
    {
        var level = JsonUtility.FromJson<LevelData>(json);
        if (level == null) throw new ArgumentException("Level JSON is empty or invalid.");
        // JsonUtility leaves missing objects null; keep the rest of the code free of null checks
        level.startLine ??= new StartLine();
        level.goal ??= new Goal();
        level.buoys ??= new Buoy[0];
        return level;
    }

    public string ToJson() => JsonUtility.ToJson(this, true);
}
