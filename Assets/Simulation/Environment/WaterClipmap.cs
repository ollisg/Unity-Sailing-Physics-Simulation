using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// An endless ocean surface that moves with the camera: nested square rings of coarse mesh around the
/// camera, each ring twice as coarse as the one inside it ("geometry clipmap").
///
/// Put it on the Ocean object (the one with the water MeshRenderer). In Play mode it hides that
/// renderer and draws the rings with the same material instead.
///
/// Why this works well together with the water shader:
///  - The waves are calculated from world position, so rings that move in whole grid steps never
///    make the waves slide.
///  - The shader already tessellates every triangle edge to a screen-size target (Target Triangle
///    Edge). The rings only supply sensible base triangles: small near the camera, huge far away, so
///    the final detail stays roughly the same size on screen all the way to the horizon.
///  - Where two rings meet, the coarser ring has an extra vertex in the middle of every edge that
///    touches the finer ring, so both sides share exactly the same edges: no cracks.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Water Clipmap")]
public class WaterClipmap : MonoBehaviour
{
    [Tooltip("The rings follow this transform on X/Z. Empty = the main camera.")]
    public Transform follow;
    [Tooltip("Cell size (m) of the finest ring. The shader tessellates further, so this can be coarse.")]
    [Min(0.25f)] public float baseCell = 2f;
    [Tooltip("Cells along one side of a ring. Must be a multiple of 4.")]
    [Min(8)] public int cellsPerSide = 32;
    [Tooltip("Number of rings. Each is twice as coarse and twice as wide as the one inside it.")]
    [Range(1, 12)] public int levels = 8;
    [Tooltip("Vertical extent for culling; keep it larger than the wave height.")]
    public float boundsHeight = 60f;
    [Tooltip("Hide the original water renderer while the clipmap is active.")]
    public bool hideOriginal = true;

    [Header("Read-only")]
    [SerializeField] float reachMetres;
    [SerializeField] int triangleCount;

    class Level
    {
        public Transform t;
        public Mesh mesh;
        public float cell;
        public int hx = int.MinValue, hz = int.MinValue;   // current hole offset (cells), for the index swap
    }

    readonly List<Level> _levels = new List<Level>();
    Vector2[] _centres;
    int[][] _indexSets;          // [(oz + 1) * 3 + (ox + 1)] for rings that have a hole
    int[] _fullIndices;          // for the finest ring (no hole)
    Transform _root;
    MeshRenderer _original;
    Material _material;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        _original = GetComponent<MeshRenderer>();
        if (_original != null) _material = _original.sharedMaterial;
        if (_material == null) { Debug.LogError("WaterClipmap: no material on this object's MeshRenderer.", this); return; }
        if (cellsPerSide % 4 != 0) cellsPerSide = (cellsPerSide / 4 + 1) * 4;
        if (follow == null && Camera.main != null) follow = Camera.main.transform;
        Build();
        if (hideOriginal && _original != null) _original.enabled = false;
    }

    void OnDisable()
    {
        if (_root != null) Destroy(_root.gameObject);
        foreach (var l in _levels) if (l.mesh != null) Destroy(l.mesh);
        _levels.Clear();
        if (_original != null) _original.enabled = true;
    }

    void Build()
    {
        int n = cellsPerSide;
        _root = new GameObject("Water Clipmap").transform;
        _root.hideFlags = HideFlags.DontSave;

        // vertex layout (same for every ring, scaled by the ring's cell size):
        //   grid vertices (n+1)^2, then the midpoints of every horizontal and vertical cell edge
        int gridCount = (n + 1) * (n + 1);
        int hBase = gridCount;                      // horizontal edge (i,j)-(i+1,j): hBase + j*n + i
        int vBase = hBase + n * (n + 1);            // vertical edge (i,j)-(i,j+1):   vBase + j*(n+1) + i
        int vertexCount = vBase + n * (n + 1);
        var unit = new Vector3[vertexCount];
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
                unit[j * (n + 1) + i] = new Vector3(i - n * 0.5f, 0f, j - n * 0.5f);
        for (int j = 0; j <= n; j++)
            for (int i = 0; i < n; i++)
                unit[hBase + j * n + i] = new Vector3(i + 0.5f - n * 0.5f, 0f, j - n * 0.5f);
        for (int j = 0; j < n; j++)
            for (int i = 0; i <= n; i++)
                unit[vBase + j * (n + 1) + i] = new Vector3(i - n * 0.5f, 0f, j + 0.5f - n * 0.5f);

        _fullIndices = BuildIndices(n, -1, -1, hBase, vBase);
        _indexSets = new int[9][];
        for (int oz = -1; oz <= 1; oz++)
            for (int ox = -1; ox <= 1; ox++)
                _indexSets[(oz + 1) * 3 + (ox + 1)] = BuildIndices(n, n / 4 + ox, n / 4 + oz, hBase, vBase);

        triangleCount = _fullIndices.Length / 3 + (levels - 1) * (_indexSets[4].Length / 3);

        for (int k = 0; k < levels; k++)
        {
            var go = new GameObject("Ring " + k);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(_root, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _material;
            if (_original != null)
            {
                mr.shadowCastingMode = _original.shadowCastingMode;
                mr.receiveShadows = _original.receiveShadows;
            }

            float cell = baseCell * Mathf.Pow(2f, k);
            var verts = new Vector3[vertexCount];
            for (int i = 0; i < vertexCount; i++) verts[i] = unit[i] * cell;
            var mesh = new Mesh { name = "Water Ring " + k, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.SetIndices(k == 0 ? _fullIndices : _indexSets[4], MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(n * cell, boundsHeight, n * cell));
            mf.sharedMesh = mesh;
            _levels.Add(new Level { t = go.transform, mesh = mesh, cell = cell, hx = k == 0 ? 0 : 0, hz = 0 });
        }
        reachMetres = 0.5f * n * baseCell * Mathf.Pow(2f, levels - 1);
        LateUpdate();
    }

    // Triangles of an n x n cell grid. Cells inside the hole [hx, hx + n/2) x [hz, hz + n/2) are left out
    // (hx < 0 means no hole). A cell that touches the hole along one side gets the midpoint of that
    // side as an extra vertex, so it lines up with the finer ring's vertices exactly.
    static int[] BuildIndices(int n, int hx, int hz, int hBase, int vBase)
    {
        bool hasHole = hx >= 0;
        int half = n / 2;
        bool InHole(int i, int j) => hasHole && i >= hx && i < hx + half && j >= hz && j < hz + half;
        var list = new List<int>(n * n * 6);
        int G(int i, int j) => j * (n + 1) + i;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (InHole(i, j)) continue;
                int v00 = G(i, j), v01 = G(i, j + 1), v11 = G(i + 1, j + 1), v10 = G(i + 1, j);
                int mid = -1, side = -1;
                if (InHole(i - 1, j)) { mid = vBase + j * (n + 1) + i; side = 0; }              // left edge  v00-v01
                else if (InHole(i, j + 1)) { mid = hBase + (j + 1) * n + i; side = 1; }          // top edge   v01-v11
                else if (InHole(i + 1, j)) { mid = vBase + j * (n + 1) + (i + 1); side = 2; }    // right edge v11-v10
                else if (InHole(i, j - 1)) { mid = hBase + j * n + i; side = 3; }                // bottom edge v10-v00
                if (mid < 0)
                {
                    list.Add(v00); list.Add(v01); list.Add(v10);
                    list.Add(v10); list.Add(v01); list.Add(v11);
                    continue;
                }
                // polygon in the same winding as the plain cell, with the midpoint inserted on its side
                int[] p;
                switch (side)
                {
                    case 0: p = new[] { v00, mid, v01, v11, v10 }; break;
                    case 1: p = new[] { v00, v01, mid, v11, v10 }; break;
                    case 2: p = new[] { v00, v01, v11, mid, v10 }; break;
                    default: p = new[] { v00, v01, v11, v10, mid }; break;
                }
                int m = System.Array.IndexOf(p, mid);
                int a = (m + 2) % 5;                       // fan apex: not on the edge that carries the midpoint
                for (int k = 1; k <= 3; k++)
                {
                    list.Add(p[a]); list.Add(p[(a + k) % 5]); list.Add(p[(a + k + 1) % 5]);
                }
            }
        return list.ToArray();
    }

    void LateUpdate() { using (PerfMarkers.ClipmapLate.Auto()) FollowStep(); }

    void FollowStep()
    {
        if (_levels.Count == 0) return;
        if (follow == null) { if (Camera.main != null) follow = Camera.main.transform; else return; }
        Vector3 cam = follow.position;
        float y = transform.position.y;

        // ring k is centred on the camera snapped to the grid of the NEXT coarser ring (twice its own cell),
        // which keeps every ring's edges on the grid of the ring around it
        if (_centres == null || _centres.Length != _levels.Count) _centres = new Vector2[_levels.Count];   // reused every frame
        var centres = _centres;
        for (int k = 0; k < _levels.Count; k++)
        {
            float s = _levels[k].cell * 2f;
            centres[k] = new Vector2(Mathf.Round(cam.x / s) * s, Mathf.Round(cam.z / s) * s);
            _levels[k].t.position = new Vector3(centres[k].x, y, centres[k].y);
        }
        for (int k = 1; k < _levels.Count; k++)
        {
            var l = _levels[k];
            int ox = Mathf.Clamp(Mathf.RoundToInt((centres[k - 1].x - centres[k].x) / l.cell), -1, 1);
            int oz = Mathf.Clamp(Mathf.RoundToInt((centres[k - 1].y - centres[k].y) / l.cell), -1, 1);
            if (ox == l.hx && oz == l.hz) continue;
            l.hx = ox; l.hz = oz;
            l.mesh.SetIndices(_indexSets[(oz + 1) * 3 + (ox + 1)], MeshTopology.Triangles, 0, false);
        }
    }
}
