using UnityEngine;

/// <summary>Force so far in the step, after BoatMassModel (-100), before HullBuoyancy (-50).</summary>
[DefaultExecutionOrder(-60)]
public class HelmTapAfterMass : HelmTap { }
