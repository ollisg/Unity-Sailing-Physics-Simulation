using UnityEngine;

/// <summary>RigidbodyCheck: reads the boat's velocity at the start of a step, before anything changes it.</summary>
[DefaultExecutionOrder(-1000)]
public class RigidbodyCheckStart : MonoBehaviour
{
    RigidbodyCheck _check;
    void FixedUpdate()
    {
        if (_check == null) _check = GetComponent<RigidbodyCheck>();
        if (_check != null && _check.isActiveAndEnabled) _check.After();
    }
}
