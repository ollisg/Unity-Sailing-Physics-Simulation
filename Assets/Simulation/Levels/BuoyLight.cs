using System;
using UnityEngine;

/// <summary>
/// The lamp on top of a buoy. Each Status has its own colour and light pattern (steady, pulse,
/// blink or flicker); changing the status fades the colour over to the new one. Edit the styles in
/// the inspector, or set the status from code with SetStatus (the course logic will use this to
/// show which mark is next, which are rounded, and so on).
///
/// Drives a lamp renderer (emission) and an optional point Light. Both are optional.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Buoy Light")]
public class BuoyLight : MonoBehaviour
{
    public enum Status { Off, Idle, Next, Passed, Warning }
    public enum Pattern { Steady, Pulse, Blink, Flicker }

    [Serializable]
    public struct Style
    {
        public Color color;
        public Pattern pattern;
        [Tooltip("Cycles per second (Flicker: speed of the random flicker).")]
        [Min(0.1f)] public float rate;
        [Tooltip("Brightness at the dark point of the pattern (0 = fully off, 1 = no change).")]
        [Range(0f, 1f)] public float minBrightness;
    }

    public Status status = Status.Idle;

    [Header("Look")]
    [Tooltip("One entry per Status, in enum order. Missing entries get defaults.")]
    public Style[] styles;
    [Tooltip("Seconds to fade to the colour of a new status (0 = instant).")]
    [Min(0f)] public float fadeTime = 0.25f;

    [Header("Parts")]
    public Renderer lampRenderer;
    [Tooltip("Which material slot of the lamp renderer is the glowing one. -1 = find it: a material with " +
             "'light' or 'lamp' in its name, else one with emission switched on, else slot 0.")]
    public int lampMaterialIndex = -1;
    [Tooltip("Optional. Colour follows the lamp; the intensity set on the Light itself is its brightness at 100 %.")]
    public Light pointLight;
    [Tooltip("Emission strength of the lamp at full brightness (HDR multiplier). Bloom only picks up what is " +
             "brighter than its Threshold, so a high value here (10-30) makes the lamp glow without raising the " +
             "scene-wide bloom.")]
    [Min(0f)] public float emissionIntensity = 15f;

    [Header("Halo (glow that stays visible from far away)")]
    [Tooltip("Camera-facing additive glow at the lamp. Bloom alone cannot make a small lamp glow, " +
             "because it only works on the few pixels the lamp covers.")]
    public bool halo = true;
    [Tooltip("Halo radius at the lamp itself (m).")]
    [Min(0f)] public float haloSize = 0.4f;
    [Tooltip("Extra halo radius per metre of camera distance: keeps it visible from afar. 0.02 = 2 m radius at 100 m.")]
    [Min(0f)] public float haloScreenSize = 0.02f;
    [Tooltip("Moves the halo this far toward the camera, so the lamp model does not hide the middle of it " +
             "(set it to about the lamp's radius).")]
    [Min(0f)] public float haloPull = 0.3f;
    [Tooltip("Closer than this the halo dims (down to 25 %), so it does not fill the screen when you sail past.")]
    [Min(0.1f)] public float haloNearFade = 6f;
    [Tooltip("HDR strength of the halo at full brightness.")]
    [Min(0f)] public float haloIntensity = 1.5f;
    [Tooltip("Higher = tighter glow around the lamp.")]
    [Range(1f, 8f)] public float haloFalloff = 3f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit
    static readonly int ColorId = Shader.PropertyToID("_Color");         // built-in
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    static readonly int HaloColorId = Shader.PropertyToID("_Color");
    static readonly int HaloSizeId = Shader.PropertyToID("_Size");
    static readonly int HaloScreenSizeId = Shader.PropertyToID("_DistScale");
    static readonly int HaloFalloffId = Shader.PropertyToID("_Falloff");
    static readonly int HaloPullId = Shader.PropertyToID("_Pull");
    static readonly int HaloNearFadeId = Shader.PropertyToID("_NearFade");
    static Mesh _quad;

    Material _mat;      // our own instance of the lamp material
    Material _haloMat;
    MeshRenderer _haloRenderer;
    float _baseLightIntensity; // intensity authored on the Light = its brightness at 100 %
    bool _haveBaseLight;
    Color _shown;       // colour currently faded to (before the pattern brightness)
    float _phase, _seed; // per-buoy offsets so a row of buoys does not blink in step

    public void SetStatus(Status s) => status = s;

    public static Style DefaultStyle(Status s)
    {
        switch (s)
        {
            case Status.Idle:    return new Style { color = new Color(1f, 0.85f, 0.5f), pattern = Pattern.Steady, rate = 1f,  minBrightness = 0.35f };
            case Status.Next:    return new Style { color = new Color(0.2f, 1f, 0.3f),  pattern = Pattern.Pulse,  rate = 1f,  minBrightness = 0.15f };
            case Status.Passed:  return new Style { color = new Color(0.2f, 0.5f, 1f),  pattern = Pattern.Steady, rate = 1f,  minBrightness = 0.4f };
            case Status.Warning: return new Style { color = new Color(1f, 0.1f, 0.05f), pattern = Pattern.Blink,  rate = 4f,  minBrightness = 0f };
            default:             return new Style { color = Color.black,                pattern = Pattern.Steady, rate = 1f,  minBrightness = 0f };
        }
    }

    void Reset() => EnsureStyles();

    void EnsureStyles()
    {
        int n = Enum.GetValues(typeof(Status)).Length;
        if (styles != null && styles.Length >= n) return;
        var old = styles;
        styles = new Style[n];
        for (int i = 0; i < n; i++)
            styles[i] = old != null && i < old.Length ? old[i] : DefaultStyle((Status)i);
    }

    void Awake()
    {
        EnsureStyles();
        _phase = UnityEngine.Random.value;
        _seed = UnityEngine.Random.value * 100f;
        _shown = Color.black;
    }

    // Not in Awake: BuoyBuilder adds this component first and assigns the renderer afterwards
    void Init()
    {
        if (!_haveBaseLight && pointLight != null)
        {
            _baseLightIntensity = pointLight.intensity;
            _haveBaseLight = true;
        }

        if (halo && _haloMat == null && lampRenderer != null) CreateHalo();

        if (_mat != null || lampRenderer == null) return;

        // Clone only the glowing slot (renderer.material would take slot 0 and clone it for the renderer)
        Material[] slots = lampRenderer.sharedMaterials;
        int slot = PickSlot(slots);
        if (slot < 0) return;
        _mat = new Material(slots[slot]) { name = slots[slot].name + " (buoy lamp)" };
        _mat.EnableKeyword("_EMISSION");
        slots[slot] = _mat;
        lampRenderer.sharedMaterials = slots;
    }

    void CreateHalo()
    {
        Shader shader = Shader.Find("Custom/URP/BuoyGlow");
        if (shader == null)
        {
            Debug.LogWarning("BuoyLight: shader Custom/URP/BuoyGlow not found, halo disabled.", this);
            halo = false;
            return;
        }

        if (_quad == null)
        {
            _quad = new Mesh { name = "BuoyGlowQuad" };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
            _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            // The shader enlarges the quad with distance, so the real extent is not the mesh's: never cull it by bounds
            _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        }

        var go = new GameObject("Halo");
        go.transform.SetParent(transform, false);
        go.transform.position = lampRenderer.bounds.center; // at the lamp, whatever the model's scale
        go.AddComponent<MeshFilter>().sharedMesh = _quad;
        _haloMat = new Material(shader) { name = "Buoy halo" };
        _haloRenderer = go.AddComponent<MeshRenderer>();
        _haloRenderer.sharedMaterial = _haloMat;
        _haloRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _haloRenderer.receiveShadows = false;
        _haloRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        _haloRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    int PickSlot(Material[] slots)
    {
        if (slots.Length == 0) return -1;
        if (lampMaterialIndex >= 0) return Mathf.Min(lampMaterialIndex, slots.Length - 1);
        if (slots.Length == 1) return 0;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;
            string n = slots[i].name.ToLowerInvariant();
            if (n.Contains("light") || n.Contains("lamp")) return i;
        }
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null && slots[i].IsKeywordEnabled("_EMISSION")) return i;
        return 0;
    }

    void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
        if (_haloMat != null) Destroy(_haloMat);
    }

    void Update()
    {
        Init();
        Style s = styles[(int)status];

        float fade = fadeTime > 0f ? 1f - Mathf.Exp(-Time.deltaTime / fadeTime) : 1f;
        _shown = Color.Lerp(_shown, s.color, fade);

        float b = Brightness(s, Time.time);
        Color lit = _shown * b;

        if (_mat != null)
        {
            // Base colour too, so the lamp still reads as coloured if emission is not rendered
            Color body = _shown * (0.2f + 0.3f * b);
            body.a = 1f;
            if (_mat.HasProperty(BaseColorId)) _mat.SetColor(BaseColorId, body);
            if (_mat.HasProperty(ColorId)) _mat.SetColor(ColorId, body);
            _mat.SetColor(EmissionId, lit * emissionIntensity);
        }
        if (_haloMat != null)
        {
            Color glow = lit * haloIntensity;
            bool visible = halo && Mathf.Max(glow.r, glow.g, glow.b) > 0.01f;
            _haloRenderer.enabled = visible;
            if (visible)
            {
                _haloMat.SetColor(HaloColorId, glow);
                _haloMat.SetFloat(HaloSizeId, haloSize);
                _haloMat.SetFloat(HaloScreenSizeId, haloScreenSize);
                _haloMat.SetFloat(HaloFalloffId, haloFalloff);
                _haloMat.SetFloat(HaloPullId, haloPull);
                _haloMat.SetFloat(HaloNearFadeId, haloNearFade);
            }
        }
        if (pointLight != null)
        {
            pointLight.color = _shown;
            pointLight.intensity = _baseLightIntensity * b;
            pointLight.enabled = b * Mathf.Max(_shown.r, _shown.g, _shown.b) > 0.01f;
        }
    }

    float Brightness(Style s, float t)
    {
        float k;
        switch (s.pattern)
        {
            case Pattern.Pulse:
                k = 0.5f + 0.5f * Mathf.Sin((t * s.rate + _phase) * (2f * Mathf.PI));
                break;
            case Pattern.Blink:
                k = Mathf.Repeat(t * s.rate + _phase, 1f) < 0.5f ? 1f : 0f;
                break;
            case Pattern.Flicker:
                // Perlin noise sits mostly in 0.2..0.8; stretch it so the dips reach the minimum
                k = Mathf.SmoothStep(0.25f, 0.75f, Mathf.PerlinNoise(t * s.rate * 5f, _seed));
                break;
            default:
                return 1f;
        }
        return Mathf.Lerp(s.minBrightness, 1f, k);
    }
}
