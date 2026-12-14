using UnityEngine;

/// <summary>
/// Says which BoatSettings a boat is (on the root of each boat prefab) and puts that asset's settings over the boat's
/// own values: sailor mass, clothing mass, sail area. Applied in Awake, after HullBuoyancy's (-50) has applied
/// Simulation Settings, and again when the start menu picks a settings asset for this boat. A setting left off gives
/// back the boat's own value, as it was before any settings asset touched it.
/// </summary>
[DefaultExecutionOrder(-45)]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Boat Identity")]
public class BoatIdentity : MonoBehaviour
{
    [Tooltip("The asset that names this boat and holds its stats and settings.")]
    public BoatSettings settings;

    HullBuoyancy _hull;
    TextAsset _ownTable;
    SailorMassModel _sailor;
    BoomRig _rig;
    float _body, _clothing, _sail;     // the boat's own values
    bool _read;

    void Awake() => Apply(settings);

    void Read()
    {
        if (_read) return;
        _read = true;
        _sailor = GetComponentInChildren<SailorMassModel>(true);
        _rig = GetComponentInChildren<BoomRig>(true);
        _hull = GetComponent<HullBuoyancy>();
        if (_hull != null) _ownTable = _hull.hullForceTable;
        if (_sailor != null) { _body = _sailor.bodyMass; _clothing = _sailor.clothingMass; }
        if (_rig != null) _sail = _rig.sailArea;
    }

    /// <summary>Makes <paramref name="s"/> this boat's settings and applies them; null gives back the boat's own values.</summary>
    public void Apply(BoatSettings s)
    {
        Read();
        settings = s;
        var set = s;
        if (_sailor != null)
        {
            _sailor.bodyMass = set != null ? set.sailorMass.Or(_body) : _body;
            _sailor.clothingMass = set != null ? set.clothingMass.Or(_clothing) : _clothing;
        }
        if (_rig != null) _rig.sailArea = set != null ? set.sailArea.Or(_sail) : _sail;
        if (_hull != null)   // read when the hull starts
            _hull.hullForceTable = set != null && !set.useHullForceTable ? null
                                 : set != null && set.hullForceTable != null ? set.hullForceTable : _ownTable;
    }
}
