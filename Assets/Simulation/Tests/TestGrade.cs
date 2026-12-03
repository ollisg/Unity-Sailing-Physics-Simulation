using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// How every test check is graded, in per cent.
///
/// A check with a target value and an allowed error: 100 % exactly on target, falling linearly to 75 % at the edge of the
/// allowed error and to 0 % at four times the allowed error. So under 75 % means outside the limit.
/// A requirement without a target value (something must happen, a floor, a ceiling, a time limit): 100 % if met, else 0 %.
///
/// A grade says how much of the allowed error a check uses up. The limits were chosen by hand and most references are the
/// data a model was built or fitted from, so a high grade is not a validation.
/// </summary>
public static class TestGrade
{
    /// <summary>Errors allowed for, as a multiple of the limit, before the grade reaches zero.</summary>
    const float ZeroAt = 4f;

    /// <summary>Grade (0..1) for a distance from the target, with the largest distance that is still within the limit.</summary>
    public static float FromError(float error, float limit)
        => float.IsNaN(error) || float.IsInfinity(error) || limit <= 0f ? 0f : Mathf.Clamp01(1f - Mathf.Abs(error) / (ZeroAt * limit));

    /// <summary>Grade (0..1) for a requirement.</summary>
    public static float Met(bool ok) => ok ? 1f : 0f;

    /// <summary>The start of a report line: the grade, and a note when the check is outside its limit.</summary>
    public static string Tag(float grade, bool within) => $"{grade * 100f,4:F0} %  {(within ? "             " : "OUTSIDE LIMIT")}";

    public static string Percent(float grade) => float.IsNaN(grade) ? "-" : (grade * 100f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " %";

    /// <summary>Appends a row to a history file. A file with an older, shorter header gets the new columns, empty in the old rows.</summary>
    public static void AppendHistory(string path, string header, string row)
    {
        if (!File.Exists(path)) File.WriteAllText(path, header + "\n");
        else
        {
            var lines = new List<string>(File.ReadAllLines(path));
            if (lines.Count > 0 && lines[0] != header)
            {
                int added = Mathf.Max(0, header.Split(',').Length - lines[0].Split(',').Length);
                for (int i = 1; i < lines.Count; i++) lines[i] += new string(',', added);
                lines[0] = header;
                File.WriteAllLines(path, lines);
            }
        }
        File.AppendAllText(path, row + "\n");
    }
}
