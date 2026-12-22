using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Trees on a level's land (docs/level-nagu.md). A picture only: no colliders, and nothing in the simulation reads them, so
/// the wind, the water and the boat are as without them.
///
/// Placing (Plant): one place every Spacing metres, moved at random, the same for the same seed. Only on land at least
/// Shore Gap from the water and Lowest Ground above it, in woods with clearings between them (smooth noise: which land really has
/// trees is not known here). Pine and some birch near the shore, spruce and pine inland.
///
/// Drawing, by distance from the camera: near mesh, mid mesh, then an upright card with the tree's picture; the steps are
/// dithered. The far trees are thinned with distance, each a little wider, and end at Far End. Cells outside the view are
/// skipped. All trees are in one buffer on the graphics card; the far ones are one draw, the near ones one draw per shape and step.
/// </summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(1100)] // LateUpdate after the camera has moved
public class LevelTrees : MonoBehaviour
{
    [Header("Drawing (distances in metres)")]
    [Tooltip("Where the near mesh gives way to the mid one.")]
    [Min(5f)] public float nearEnd = 70f;
    [Tooltip("Where the mid mesh gives way to the card.")]
    [Min(10f)] public float midEnd = 230f;
    [Tooltip("Width of a change, as a share of its distance.")]
    [Range(0.02f, 0.5f)] public float changeWidth = 0.15f;
    [Tooltip("No trees are drawn beyond this.")]
    [Min(100f)] public float farEnd = 7000f;
    [Tooltip("From this distance on only a share of the trees is drawn: this over the distance.")]
    [Min(50f)] public float thinFrom = 900f;
    [Tooltip("The smallest share drawn.")]
    [Range(0.05f, 1f)] public float thinTo = 0.2f;
    [Tooltip("How far the twigs move (m). For looks: it does not follow the wind's strength.")]
    [Min(0f)] public float sway = 0.12f;

    /// <summary>How many trees there are, and how many were handed to the graphics card in the last frame, by step.</summary>
    public int Count { get; private set; }
    public int DrawnNear { get; private set; }
    public int DrawnMid { get; private set; }
    public int DrawnFar { get; private set; }

    /// <summary>The land the trees stand on, square.</summary>
    public struct Ground
    {
        public Vector2 corner;                          // world x, z of the south-west corner
        public float size;                              // m
        public float water;                             // world height of the water
        public Func<float, float, float> height;        // world height at world x, z
        public Func<float, float, float> toWater;       // distance to the nearest water at world x, z (m, 0 at sea)
    }

    // the same layout as Tree in LevelTrees.hlsl
    [StructLayout(LayoutKind.Sequential)]
    struct Tree { public Vector3 pos; public float scale, yaw, shape, tint, rank; }

    struct Cell { public int first, count; public Vector3 min, max; }

    const float Spacing = 8.5f, ShoreGap = 15f, LowestGround = 0.8f;   // m (chosen)
    const float Inland = 160f, InlandShare = 0.4f;                       // farther in than this only this share is planted: seen only over the shore's trees
    const int CellsAcross = 50, Chunk = 64, PictureHeight = 512;
    const float TallestTree = 26f;

    Tree[] _trees;
    Cell[] _cells;
    TreeModels.Shape[] _shapes;
    Texture2D _leaves;
    RenderTexture _pictures;
    Material _meshMat, _farMat;
    GraphicsBuffer _treeBuffer, _visibleBuffer, _chunkBuffer, _shapeBuffer;
    MaterialPropertyBlock[] _blocks;
    int[][] _lists; int[] _counts; int[] _visible;
    Vector2Int[] _chunks;
    int[] _order; float[] _orderKey;
    readonly Plane[] _planes = new Plane[6];

    static readonly int TreesId = Shader.PropertyToID("_Trees"), VisibleId = Shader.PropertyToID("_Visible"), ChunksId = Shader.PropertyToID("_Chunks"),
        ShapesId = Shader.PropertyToID("_Shapes"), LeavesId = Shader.PropertyToID("_Leaves"), CardsId = Shader.PropertyToID("_Cards"),
        EyeId = Shader.PropertyToID("_TreeEye"), StepsId = Shader.PropertyToID("_TreeSteps"), ThinId = Shader.PropertyToID("_TreeThin"),
        WindId = Shader.PropertyToID("_TreeWind"), FirstId = Shader.PropertyToID("_TreeFirst"), LodId = Shader.PropertyToID("_TreeLod"),
        ShapeCountId = Shader.PropertyToID("_TreeShapes"), PictureVpId = Shader.PropertyToID("_PictureVP");

    /// <summary>Plants and shows the trees. Without a graphics card (headless) or the shaders there are none: returns null.</summary>
    public static LevelTrees Plant(Transform parent, Ground ground, int seed)
    {
        var near = Resources.Load<Shader>("LevelTrees");
        var far = Resources.Load<Shader>("LevelTreesFar");
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders) return null;
        if (near == null || far == null || !near.isSupported || !far.isSupported)
        {
            Debug.LogWarning("LevelTrees: no trees, Resources/LevelTrees.shader or LevelTreesFar.shader is missing or not supported here.");
            return null;
        }
        var trees = new GameObject("Trees").AddComponent<LevelTrees>();
        trees.transform.SetParent(parent, false);
        trees.Place(ground, seed);
        trees.Prepare(near, far);
        return trees;
    }

    // ---------------------------------------------------------------- placing

    void Place(Ground g, int seed)
    {
        var r = new System.Random(seed);
        float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
        // noise from a table of our own: 0-1, smooth, "wave" metres from hill to hill
        float ox = R(0f, 500f), oz = R(0f, 500f);
        float Noise(float x, float z, float wave, float shift) => Mathf.PerlinNoise((x - g.corner.x) / wave + ox + shift, (z - g.corner.y) / wave + oz + shift);

        float cell = g.size / CellsAcross;
        int per = Mathf.RoundToInt(cell / Spacing);
        float step = cell / per;
        _cells = new Cell[CellsAcross * CellsAcross];
        var all = new System.Collections.Generic.List<Tree>(400000);
        var here = new System.Collections.Generic.List<Tree>(per * per);
        int used = 0;
        for (int cz = 0; cz < CellsAcross; cz++)
        for (int cx = 0; cx < CellsAcross; cx++)
        {
            here.Clear();
            for (int j = 0; j < per; j++)
            for (int i = 0; i < per; i++)
            {
                float x = g.corner.x + cx * cell + (i + R(0.05f, 0.95f)) * step;
                float z = g.corner.y + cz * cell + (j + R(0.05f, 0.95f)) * step;
                float inland = g.toWater(x, z);
                if (inland < ShoreGap) continue;
                if (inland > Inland && R(0f, 1f) > InlandShare) continue;
                // woods and clearings; the shore's edge of a wood is thinner
                float wood = 0.7f * Noise(x, z, 330f, 0f) + 0.3f * Noise(x, z, 75f, 37f);
                float edge = Mathf.Clamp01((inland - ShoreGap) / 35f);
                if (wood < 0.40f + R(-0.05f, 0.05f) || R(0f, 1f) > Mathf.Lerp(0.45f, 1f, edge)) continue;
                float y = g.height(x, z);
                if (y < g.water + LowestGround) continue;

                float damp = Noise(x, z, 240f, 91f) - 0.5f;         // spruce in some places, pine in others
                float birch = Mathf.Lerp(0.27f, 0.2f, edge) + 0.5f * Mathf.Max(0f, Noise(x, z, 130f, 143f) - 0.62f);
                float spruce = Mathf.Lerp(0.03f, 0.42f, Mathf.Clamp01((inland - 25f) / 90f)) + 1.1f * damp * edge;
                float pick = R(0f, 1f);
                int species = pick < birch ? (int)TreeModels.Species.Birch
                            : pick < birch + (1f - birch) * Mathf.Clamp01(spruce) ? (int)TreeModels.Species.Spruce : (int)TreeModels.Species.Pine;
                float scale = Mathf.Lerp(0.62f, 1f, Mathf.Clamp01((inland - ShoreGap) / 70f)) * R(0.72f, 1.22f);
                if (R(0f, 1f) < 0.12f) scale *= 0.5f;               // young ones
                here.Add(new Tree
                {
                    pos = new Vector3(x, y, z), scale = scale, yaw = R(0f, 2f * Mathf.PI),
                    shape = species * TreeModels.Variants + r.Next(TreeModels.Variants), tint = R(0f, 1f)
                });
            }
            if (here.Count == 0) continue;
            // in random order, so the first part of a cell is an even sample of it
            for (int i = here.Count - 1; i > 0; i--)
            {
                int k = r.Next(i + 1);
                (here[i], here[k]) = (here[k], here[i]);
            }
            var c = new Cell { first = all.Count, count = here.Count, min = here[0].pos, max = here[0].pos };
            for (int i = 0; i < here.Count; i++)
            {
                var t = here[i];
                t.rank = (i + 0.5f) / here.Count;
                c.min = Vector3.Min(c.min, t.pos); c.max = Vector3.Max(c.max, t.pos);
                all.Add(t);
            }
            c.min -= new Vector3(8f, 1f, 8f); c.max += new Vector3(8f, TallestTree, 8f);
            _cells[used++] = c;
        }
        Array.Resize(ref _cells, used);
        _trees = all.ToArray();
        Count = _trees.Length;
    }

    // ---------------------------------------------------------------- the graphics card's side

    void Prepare(Shader near, Shader far)
    {
        if (Count == 0) { enabled = false; return; }
        _shapes = TreeModels.Make();
        _leaves = TreeModels.MakeTexture();
        _meshMat = new Material(near) { hideFlags = HideFlags.DontSave };
        _farMat = new Material(far) { hideFlags = HideFlags.DontSave };
        _meshMat.SetTexture(LeavesId, _leaves);
        TakePictures();

        _treeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Count, Marshal.SizeOf<Tree>());
        _treeBuffer.SetData(_trees);
        int chunks = 0;
        foreach (var c in _cells) chunks += (c.count + Chunk - 1) / Chunk;
        _chunks = new Vector2Int[chunks];
        _chunkBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, chunks, 8);
        var shapes = new Vector4[_shapes.Length];
        for (int i = 0; i < shapes.Length; i++) shapes[i] = CardSize(_shapes[i]);
        _shapeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, shapes.Length, 16);
        _shapeBuffer.SetData(shapes);

        int kinds = 2 * _shapes.Length;
        _lists = new int[kinds][]; _counts = new int[kinds]; _blocks = new MaterialPropertyBlock[kinds];
        for (int i = 0; i < kinds; i++) { _lists[i] = new int[256]; _blocks[i] = new MaterialPropertyBlock(); }
        Room(4096);
        _order = new int[_cells.Length]; _orderKey = new float[_cells.Length];

        foreach (var m in new[] { _meshMat, _farMat })
        {
            m.SetBuffer(TreesId, _treeBuffer);
            m.SetFloat(ShapeCountId, _shapes.Length);
        }
        _farMat.SetBuffer(ChunksId, _chunkBuffer);
        _farMat.SetBuffer(ShapesId, _shapeBuffer);
    }

    void Room(int trees)
    {
        if (_visible != null && _visible.Length >= trees) return;
        _visible = new int[Mathf.NextPowerOfTwo(trees)];
        _visibleBuffer?.Dispose();
        _visibleBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _visible.Length, 4);
        _meshMat.SetBuffer(VisibleId, _visibleBuffer);
    }

    /// <summary>Height and width (m) of the card that holds a shape: twice as high as wide, from 0.25 m under the ground.</summary>
    static Vector4 CardSize(TreeModels.Shape s)
    {
        Bounds b = s.near.bounds;
        float wide = 2f * Mathf.Max(Mathf.Max(-b.min.x, b.max.x), Mathf.Max(-b.min.z, b.max.z));
        float high = Mathf.Max(b.max.y + 0.3f, 2f * wide);
        return new Vector4(high, 0.5f * high, 0f, 0f);
    }

    // Each shape from the side, without light, next to each other in one texture.
    void TakePictures()
    {
        if (_pictures == null)
        {
            _pictures = new RenderTexture(PictureHeight / 2 * _shapes.Length, PictureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Tree pictures", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 2, hideFlags = HideFlags.DontSave
            };
        }
        var cb = new CommandBuffer { name = "Tree pictures" };
        cb.SetRenderTarget(_pictures);
        cb.ClearRenderTarget(true, true, new Color(0.17f, 0.24f, 0.13f, 0f).linear);    // the colour the edges blend to
        for (int i = 0; i < _shapes.Length; i++)
        {
            Vector4 size = CardSize(_shapes[i]);
            var view = Matrix4x4.TRS(new Vector3(0f, 0f, -20f), Quaternion.identity, new Vector3(1f, 1f, -1f)).inverse;
            var proj = Matrix4x4.Ortho(-0.5f * size.y, 0.5f * size.y, -0.25f, size.x - 0.25f, 0.1f, 40f);
            cb.SetViewport(new Rect(i * PictureHeight / 2, 0, PictureHeight / 2, PictureHeight));
            cb.SetGlobalMatrix(PictureVpId, GL.GetGPUProjectionMatrix(proj, true) * view);
            cb.DrawMesh(_shapes[i].near, Matrix4x4.identity, _meshMat, 0, _meshMat.FindPass("Picture"));
        }
        cb.GenerateMips(_pictures);
        Graphics.ExecuteCommandBuffer(cb);
        cb.Dispose();
        _farMat.SetTexture(CardsId, _pictures);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || _treeBuffer == null) return;
        if (!_pictures.IsCreated()) TakePictures();       // lost with the graphics device
        Vector3 eye = cam.transform.position;
        GeometryUtility.CalculateFrustumPlanes(cam, _planes);

        // the cells in view, the nearest first (less is drawn over)
        int cells = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            ref Cell c = ref _cells[i];
            float dx = Mathf.Max(0f, Mathf.Max(c.min.x - eye.x, eye.x - c.max.x)), dz = Mathf.Max(0f, Mathf.Max(c.min.z - eye.z, eye.z - c.max.z));
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > farEnd) continue;
            // near ones are kept even out of view: their shadows may be in it
            if (d > 60f && !InView(c.min, c.max)) continue;
            _order[cells] = i; _orderKey[cells++] = d;
        }
        Array.Sort(_orderKey, _order, 0, cells);

        int kinds = _lists.Length, chunks = 0, far = 0, close = 0;
        Array.Clear(_counts, 0, kinds);
        float half = 0.5f * changeWidth;
        float nearA = nearEnd * (1f - half), nearB = nearEnd * (1f + half), midA = midEnd * (1f - half), midB = midEnd * (1f + half);
        for (int n = 0; n < cells; n++)
        {
            ref Cell c = ref _cells[_order[n]];
            float d = _orderKey[n];
            if (d < midB)
            {
                for (int k = c.first; k < c.first + c.count; k++)
                {
                    ref Tree t = ref _trees[k];
                    float x = t.pos.x - eye.x, z = t.pos.z - eye.z, d2 = x * x + z * z;
                    if (d2 > midB * midB) continue;
                    if (d2 < nearB * nearB) { Add((int)t.shape, k); close++; }
                    if (d2 > nearA * nearA) { Add(_shapes.Length + (int)t.shape, k); close++; }
                }
            }
            Vector3 span = Vector3.Max(eye - c.min, c.max - eye); span.y = 0f;
            if (span.magnitude < midA) continue;           // the whole cell is nearer than the cards
            int count = Mathf.Min(c.count, Mathf.CeilToInt(c.count * Mathf.Clamp(thinFrom / Mathf.Max(d, 1f), thinTo, 1f)));
            far += count;
            for (int k = 0; k < count; k += Chunk) _chunks[chunks++] = new Vector2Int(c.first + k, Mathf.Min(Chunk, count - k));
        }

        var steps = new Vector4(nearEnd, midEnd, changeWidth, farEnd);
        var at = new Vector4(eye.x, eye.y, eye.z, Time.time);
        foreach (var m in _both ??= new[] { _meshMat, _farMat })
        {
            m.SetVector(EyeId, at);
            m.SetVector(StepsId, steps);
        }
        _farMat.SetVector(ThinId, new Vector4(thinFrom, thinTo, 0f, 0f));
        _meshMat.SetVector(WindId, new Vector4(0.8f, 0.6f, sway, 0f));

        // Not limited to this camera: with RenderParams.camera set nothing was drawn in the Editor's Play mode (a built player did, 2026-12-22)
        if (chunks > 0)
        {
            _chunkBuffer.SetData(_chunks, 0, 0, chunks);
            Graphics.RenderPrimitives(new RenderParams(_farMat) { worldBounds = Everywhere(eye), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false },
                                      MeshTopology.Triangles, chunks * Chunk * 6);
        }
        int near = 0, mid = 0;
        if (close > 0)
        {
            Room(close);
            int first = 0;
            for (int i = 0; i < kinds; i++)
            {
                Array.Copy(_lists[i], 0, _visible, first, _counts[i]);
                _blocks[i].SetFloat(FirstId, first);
                _blocks[i].SetFloat(LodId, i < _shapes.Length ? 0f : 1f);
                first += _counts[i];
            }
            _visibleBuffer.SetData(_visible, 0, 0, close);
            for (int i = 0; i < kinds; i++)
            {
                if (_counts[i] == 0) continue;
                bool isNear = i < _shapes.Length;
                var shape = _shapes[i % _shapes.Length];
                if (isNear) near += _counts[i]; else mid += _counts[i];
                Graphics.RenderMeshPrimitives(new RenderParams(_meshMat)
                {
                    worldBounds = Everywhere(eye), matProps = _blocks[i], receiveShadows = false,
                    shadowCastingMode = isNear ? ShadowCastingMode.On : ShadowCastingMode.Off
                }, isNear ? shape.near : shape.mid, 0, _counts[i]);
            }
        }
        DrawnNear = near; DrawnMid = mid; DrawnFar = far;
    }

    Material[] _both;

    // the cells are sorted out here, so Unity need not test again
    static Bounds Everywhere(Vector3 eye) => new Bounds(eye, new Vector3(20000f, 2000f, 20000f));

    void Add(int kind, int tree)
    {
        if (_counts[kind] == _lists[kind].Length) Array.Resize(ref _lists[kind], 2 * _counts[kind]);
        _lists[kind][_counts[kind]++] = tree;
    }

    bool InView(Vector3 min, Vector3 max)
    {
        for (int i = 0; i < 4; i++)      // the sides; near and far do not matter
        {
            Vector3 n = _planes[i].normal;
            var p = new Vector3(n.x > 0f ? max.x : min.x, n.y > 0f ? max.y : min.y, n.z > 0f ? max.z : min.z);
            if (_planes[i].GetDistanceToPoint(p) < 0f) return false;
        }
        return true;
    }

    void OnDestroy()
    {
        _treeBuffer?.Dispose(); _visibleBuffer?.Dispose(); _chunkBuffer?.Dispose(); _shapeBuffer?.Dispose();
        if (_shapes != null) foreach (var s in _shapes) { Destroy(s.near); Destroy(s.mid); }
        if (_leaves != null) Destroy(_leaves);
        if (_pictures != null) { _pictures.Release(); Destroy(_pictures); }
        if (_meshMat != null) Destroy(_meshMat);
        if (_farMat != null) Destroy(_farMat);
    }
}
