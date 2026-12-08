using UnityEngine;

/// <summary>Reads the Rigidbody's torque accumulated so far in this physics step (world, about the centre of mass); the
/// HelmTap* subclasses sit between the force scripts by execution order. Used by HelmProbe, TackTest, HeldBoatTest, BuoyancyTest and HandTackLogger.</summary>
public abstract class HelmTap : MonoBehaviour
{
    public float Yaw { get; private set; }   // N·m about world up
    public Vector3 Force { get; private set; } // force so far in the step (N, world; gravity not included)
    public Vector3 Com { get; private set; } // centre of mass the step's forces act about (world, before the step)
    Rigidbody _rb;
    protected void FixedUpdate()
    {
        if (_rb == null) _rb = GetComponent<Rigidbody>();
        Yaw = _rb.GetAccumulatedTorque(Time.fixedDeltaTime).y;
        Com = _rb.worldCenterOfMass;
        Force = _rb.GetAccumulatedForce(Time.fixedDeltaTime);
    }
}
