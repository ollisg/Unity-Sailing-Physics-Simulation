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
    /// <summary>
    /// Two kinds of check (2026-12-17, the author's split, replacing the earlier prediction / construction):
    /// ASSERTIVE: the expected answer is known from a spec, a definition, a symmetry or two ways of computing one thing
    ///   (the mass is what was set, a symmetric boat heels the same both ways, Unity adds no force). It should score about
    ///   100 % with a tight tolerance; a fail means a bug or a changed asset. Not a measure of the physics.
    /// DERIVATIVE: the expected answer comes from nature (a tank, a tunnel, a study, a race), and the sim's answer comes
    ///   through a chain of modelled steps. Whatever it scores is how good the physics is. Whether the data was used while
    ///   building the model is not a category but a note on the check: untouched, iterated against, tuned to, replays.
    /// The two kinds are never averaged together. What holds by definition and could not fail (displaced volume = mass /
    /// density) is not tested.
    /// </summary>
    public const string Untouched = "untouched", Iterated = "iterated against", Tuned = "tuned to", Replays = "replays";

    /// <summary>A comparison that is printed but counts in no grade: its reference is too weak, not like for like, or already counted by
    /// another check (2026-12-22, docs/evidence-ledger.md, "Is each reference good enough for its limit?").</summary>
    public const string Shown = "shown, not graded";

    /// <summary>The two kinds of check, with the derivative ones also sorted by their note.</summary>
    public class Book
    {
        public readonly Tally assertive = new Tally(), derivative = new Tally();
        public readonly SortedDictionary<string, Tally> notes = new SortedDictionary<string, Tally>();
        /// <summary>Assertive checks are pass or fail (100 % or 0 %): the tolerance is the spec's, there is no sliding scale.</summary>
        public void Assert(bool ok, float w = 1f) => assertive.Add(ok ? 1f : 0f, ok, w);
        public void Derive(float grade, bool ok, string note, float w = 1f)
        {
            derivative.Add(grade, ok, w);
            if (!notes.TryGetValue(note, out var t)) notes[note] = t = new Tally();
            t.Add(grade, ok, w);
        }
        public void Clear() { assertive.Clear(); derivative.Clear(); notes.Clear(); }
        public void Merge(Book o)
        {
            assertive.Merge(o.assertive); derivative.Merge(o.derivative);
            foreach (var kv in o.notes) { if (!notes.TryGetValue(kv.Key, out var t)) notes[kv.Key] = t = new Tally(); t.Merge(kv.Value); }
        }
        /// <summary>"untouched 3/4 82 %, tuned to 20/26 91 %": the derivative checks by note.</summary>
        public string NoteText()
        {
            var parts = new List<string>();
            foreach (var kv in notes) parts.Add($"{kv.Key} {kv.Value.within}/{kv.Value.n} {Percent(kv.Value.Grade)}");
            return string.Join(", ", parts);
        }
    }

    public class Tally
    {
        public int n, within; public float sum, weight;
        public void Add(float grade, bool ok, float w = 1f) { n++; if (ok) within++; sum += grade * w; weight += w; }
        public float Grade => weight > 0f ? sum / weight : float.NaN;
        public bool Any => n > 0;
        public void Clear() { n = within = 0; sum = weight = 0f; }
        public void Merge(Tally o) { n += o.n; within += o.within; sum += o.sum; weight += o.weight; }
    }

    /// <summary>The limit of every derivative check: 5 % of the reference value (the author's rule, 2026-12-17; before it each check had
    /// its own, chosen by hand: 3 to 15 %, or an absolute number). Checks in degrees use
    /// DerivativeLimitDegrees instead. Assertive checks keep their own tolerances.</summary>
    public const float DerivativeLimit = 0.05f;

    /// <summary>The limit of a derivative check measured in degrees (trim, helm): 1° either way (the author's rule, 2026-12-22). The
    /// references are 0 to 3.3°, so 5 % of them was only 0.03 to 0.17°.</summary>
    public const float DerivativeLimitDegrees = 1f;

    /// <summary>Errors allowed for, as a multiple of the limit, before the grade reaches zero.</summary>
    const float ZeroAt = 4f;

    /// <summary>Grade (0..1) for a distance from the target, with the largest distance that is still within the limit.</summary>
    public static float FromError(float error, float limit)
        => float.IsNaN(error) || float.IsInfinity(error) || limit <= 0f ? 0f : Mathf.Clamp01(1f - Mathf.Abs(error) / (ZeroAt * limit));

    /// <summary>Grade (0..1) for a requirement.</summary>
    public static float Met(bool ok) => ok ? 1f : 0f;

    /// <summary>The start of a report line: the grade, and a note when the check is outside its limit.</summary>
    public static string Tag(float grade, bool within) => $"{grade * 100f,4:F0} %  {(within ? "             " : "OUTSIDE LIMIT")}";

    /// <summary>The start of a report line for a check that is only shown.</summary>
    public const string ShownTag = "   -    not graded   ";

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
