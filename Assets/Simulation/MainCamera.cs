using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Follow camera that looks at a weighted average of several points at once.
///
/// How it works
///  - Main Target (a Rigidbody, the boat) decides where the camera sits: it stays "horizontalDefault"
///    behind the target (along the camera's own flat forward direction) and "verticalDefault" above it,
///    and it glides there (Camera Position Speed).
///  - What the camera LOOKS at is a weighted mean of all secondary targets. One of them is always a hidden
///    "projected position" that runs ahead of the boat (position + velocity * 0.5 s), so the view leads the
///    motion. You can add more (a buoy, another boat, the sail ...) with AddToSecondary(). Each has a weight;
///    weights fade in and out smoothly (Projected Weight Speed), so adding or removing a target pans the view
///    instead of jumping.
///  - The look point itself is smoothed (Target Point Speed) and the rotation is smoothed too (Camera Rotation Speed).
///  - When the boat is slow the camera moves in closer (Relax Zoom, speed measured against Full Speed).
///
/// Changes from the original (from another project): removed the missing CaptainClanker namespace,
/// Enums.Layers.Ground raycast and PlayerView.VelocityOfMax, gave every setting a usable default,
/// runs in LateUpdate, and guards against targets that were destroyed.
/// </summary>
[AddComponentMenu("Sailing/Main Camera")]
[RequireComponent(typeof(Camera))]
public class MainCamera : MonoBehaviour
{
    public static MainCamera instance;

    [Header("What to follow")]
    [Tooltip("The boat's Rigidbody. Found automatically (the hull with HullBuoyancy) if left empty.")]
    [SerializeField] private Rigidbody mainTarget;
    [Tooltip("How much the camera looks at the boat itself, compared with the other points (their weight is Extra Target Weight). " +
             "Example: boat 2, extras 1 gives the boat twice the pull. Can be changed while playing.")]
    [SerializeField] [Min(0f)] private float mainTargetWeight = 2f;
    [Tooltip("Extra points to look at (e.g. the top of the mast). More can be added from code with AddToSecondary(). " +
             "If the boat's own transform is in this list it still uses Main Target Weight.")]
    [SerializeField] private Transform[] extraTargets;
    [Tooltip("Weight of each extra target. Can be changed while playing.")]
    [SerializeField] [Min(0f)] private float extraTargetWeight = 1f;
    [Tooltip("How far ahead of the boat (seconds of travel) the view leads.")]
    [SerializeField] [Min(0f)] private float lookAheadSeconds = 0.5f;

    [Header("Smoothing (higher = snappier)")]
    [SerializeField] [Range(0.5f, 10f)] private float projectedLerpSpeed = 2f;
    [SerializeField] [Range(0.5f, 10f)] private float projectedWeightSpeed = 3f;
    [SerializeField] [Range(0.5f, 10f)] private float targetPointSpeed = 3f;
    [SerializeField] [Range(0.5f, 10f)] private float cameraPositionSpeed = 2f;
    [SerializeField] [Range(0.5f, 10f)] private float cameraRotationSpeed = 3f;

    [Header("Distance")]
    [SerializeField] private float horizontalDefault = 9f;
    [SerializeField] private float verticalDefault = 3.5f;
    [Tooltip("0 = never zoom in, 1 = camera sits right on the boat when it is standing still.")]
    [SerializeField] [Range(0f, 1f)] private float relaxZoom = 0.3f;
    [Tooltip("Boat speed (m/s) at which the zoom-in has fully relaxed.")]
    [SerializeField] [Min(0.1f)] private float fullSpeed = 4f;
    [Tooltip("Multiplier for the distances when EnterBoat() is called.")]
    [SerializeField] [Range(1f, 3f)] private float boatMultiplier = 1f;

    private readonly List<Target> _secondaryTargets = new List<Target>();
    private Transform _cameraLookerAngler;
    private Vector3 _lastTargetPoint;
    private Transform _projectedPosition;

    public Camera Camera { get; private set; }

    private void Awake()
    {
        instance = this;
        Camera = GetComponent<Camera>();

        // Graphics: the PC renderer has MSAA off and the camera AA was None, so thin rigging and sail edges
        // aliased. SMAA is a cheap post-process AA that works with the post-processing stack.
        var urpData = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (urpData != null)
        {
            urpData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpData.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
        }

        if (mainTarget == null)
        {
            var hull = FindAnyObjectByType<HullBuoyancy>();
            if (hull != null) mainTarget = hull.GetComponent<Rigidbody>();
        }
        if (mainTarget == null)
        {
            Debug.LogError("MainCamera: no Main Target (Rigidbody) set and no boat found.", this);
            enabled = false;
            return;
        }

        _projectedPosition = new GameObject("CameraTargetProjectedPosition").transform;
        _cameraLookerAngler = new GameObject("CameraLooker").transform;
        _projectedPosition.position = mainTarget.position;

        // starting position: behind the boat, in the camera's own direction if it already has one
        Vector3 back = -Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (back.sqrMagnitude < 1e-4f) back = -mainTarget.transform.forward;
        transform.position = mainTarget.position + back.normalized * horizontalDefault + Vector3.up * verticalDefault;

        AddToSecondary(_projectedPosition, 1f, 1f);
        AddToSecondary(mainTarget.transform, mainTargetWeight, mainTargetWeight);
        if (extraTargets != null)
            foreach (var t in extraTargets)
                if (t != null && t != mainTarget.transform) AddToSecondary(t, extraTargetWeight, extraTargetWeight);
        _lastTargetPoint = mainTarget.position;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;

        // weights set in the Inspector (live): the boat, and the extra targets given there
        foreach (var s in _secondaryTargets)
        {
            if (s.destroyed) continue;
            if (s.transform == mainTarget.transform) s.SetWeight(mainTargetWeight);
            else if (extraTargets != null && System.Array.IndexOf(extraTargets, s.transform) >= 0) s.SetWeight(extraTargetWeight);
        }

        // fade the weights of the secondary targets in / out
        foreach (var s in _secondaryTargets)
            if (s.delay > 0f) s.delay -= dt;
            else s.weight = Mathf.Lerp(s.weight, s.targetWeight, dt * (s.destroyed ? projectedWeightSpeed : projectedWeightSpeed * 0.2f));
        _secondaryTargets.RemoveAll(a => a.transform == null || (a.destroyed && a.weight < 0.01f));

        // a hidden point that runs ahead of the boat; the view leans towards it
        Vector3 projectedRaw = mainTarget.position + mainTarget.linearVelocity * lookAheadSeconds;
        projectedRaw.y = mainTarget.position.y;
        _projectedPosition.position = Vector3.Lerp(_projectedPosition.position, projectedRaw, dt * projectedLerpSpeed);
        Debug.DrawLine(mainTarget.position, _projectedPosition.position, Color.red);

        // where to look: the weighted mean of everything, smoothed
        Vector3 targetPoint = Vector3.Lerp(_lastTargetPoint, GetPointedTarget(), dt * targetPointSpeed);
        _cameraLookerAngler.position = transform.position;
        _cameraLookerAngler.LookAt(targetPoint);
        transform.rotation = Quaternion.Slerp(transform.rotation, _cameraLookerAngler.rotation, dt * cameraRotationSpeed);

        // where to sit: behind and above the boat; closer when the boat is slow
        Vector3 forwardFlat = transform.forward; forwardFlat.y = 0f;
        if (forwardFlat.sqrMagnitude < 1e-4f) forwardFlat = mainTarget.transform.forward;
        forwardFlat.Normalize();
        float speed01 = Mathf.Clamp01(mainTarget.linearVelocity.magnitude / fullSpeed);
        float zoom = 1f - relaxZoom * (1f - speed01);
        Vector3 wanted = mainTarget.position - forwardFlat * (horizontalDefault * zoom) + Vector3.up * (verticalDefault * zoom);
        transform.position = Vector3.Lerp(transform.position, wanted, dt * cameraPositionSpeed);

        _lastTargetPoint = targetPoint;
    }

    private Vector3 GetPointedTarget()
    {
        float total = 0f;
        foreach (var s in _secondaryTargets) total += s.weight;
        if (_secondaryTargets.Count == 0 || total < 1e-5f) return mainTarget.position;   // the original returned (0,0,0) here
        Vector3 sum = Vector3.zero;
        foreach (var s in _secondaryTargets) sum += s.transform.position * (s.weight / total);
        return sum;
    }

    /// <summary>Start looking at this transform too. If it is already there (e.g. fading out) it fades back in.</summary>
    public void AddToSecondary(Transform target, float weight, float targetWeight)
    {
        var existing = _secondaryTargets.FirstOrDefault(a => a.transform == target);
        if (existing != null) existing.CancelDestroy();
        else _secondaryTargets.Add(new Target(target, weight, targetWeight));
    }

    /// <summary>Stop looking at it: its weight fades to 0. Pass true if the object is about to be destroyed,
    /// then the camera keeps looking at where it was for 2 s while the weight fades.</summary>
    public void RemoveFromSecondary(Transform target, bool underlyingTransformDisappearing = false)
    {
        foreach (var s in _secondaryTargets)
            if (s.transform == target) { s.SetDestroyed(underlyingTransformDisappearing ? 2f : 0f); return; }
    }

    /// <summary>Camera pulls back by the boat multiplier and also looks at the given point (e.g. the mast top).</summary>
    public void EnterBoat(Transform mastTarget)
    {
        horizontalDefault *= boatMultiplier;
        verticalDefault *= boatMultiplier;
        AddToSecondary(mastTarget, 1f, 1f);
    }

    [Serializable]
    private class Target
    {
        public Transform transform;
        public float weight;
        public float targetWeight;
        public float delay;
        public bool destroyed;
        private float _initialTargetWeight;

        public Target(Transform t, float w, float tw)
        {
            transform = t; weight = w; targetWeight = tw; _initialTargetWeight = tw;
        }

        public void SetDestroyed(float dummyCopyDelay)
        {
            destroyed = true;
            targetWeight = 0f;
            if (dummyCopyDelay > 0f)
            {
                // the real object is going away: keep a marker at its last position while the weight fades
                delay = dummyCopyDelay;
                var go = new GameObject("CameraTargetDummy");
                go.transform.position = transform.position;
                transform = go.transform;
            }
        }

        public void SetWeight(float w) { targetWeight = w; _initialTargetWeight = w; }

        public void CancelDestroy()
        {
            destroyed = false;
            targetWeight = _initialTargetWeight;
        }
    }
}
