using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(PolygonCollider2D))]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WallMeshFromCollider : MonoBehaviour
{
    [Header("UV Settings")]
    [Tooltip("Масштаб текстуры в мировых координатах (меньше = крупнее рисунок). Также можно крутить Tiling на самом Mat_Walls.")]
    [SerializeField] private float _uvScale = 0.25f;

    private Mesh _ownedMesh;

    private void Awake()
    {
        RebuildMesh();
    }

    private void OnEnable()
    {
        RebuildMesh();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += SafeRebuildInEditor;
        }
    }

    private void SafeRebuildInEditor()
    {
        if (this == null) return;
        RebuildMesh();
    }

    private Vector2[] _lastEditorPoints;
    private Matrix4x4 _lastLocalToWorld;
    private float _lastUvScale;

    private void Update()
    {
        if (Application.isPlaying) return;

        var poly = GetComponent<PolygonCollider2D>();
        if (poly == null || poly.pathCount == 0) return;

        Vector2[] pts = poly.GetPath(0);
        if (HasPointsChanged(pts) || _lastLocalToWorld != transform.localToWorldMatrix || !Mathf.Approximately(_lastUvScale, _uvScale))
        {
            RebuildMesh();
        }
    }

    private bool HasPointsChanged(Vector2[] current)
    {
        if (_lastEditorPoints == null || _lastEditorPoints.Length != current.Length)
            return true;

        for (int i = 0; i < current.Length; i++)
        {
            if (_lastEditorPoints[i] != current[i])
                return true;
        }
        return false;
    }
#endif

    private void OnDestroy()
    {
        if (_ownedMesh != null)
        {
            if (Application.isPlaying)
                Destroy(_ownedMesh);
            else
                DestroyImmediate(_ownedMesh);

            _ownedMesh = null;
        }
    }

    [ContextMenu("Rebuild Mesh")]
    public void RebuildMesh()
    {
        var poly = GetComponent<PolygonCollider2D>();
        var mf = GetComponent<MeshFilter>();
        if (poly == null || mf == null || poly.pathCount == 0) return;

        Vector2[] points = poly.GetPath(0);
        if (points.Length < 3) return;

#if UNITY_EDITOR
        _lastEditorPoints = (Vector2[])points.Clone();
        _lastLocalToWorld = transform.localToWorldMatrix;
        _lastUvScale = _uvScale;
#endif

        // Триангуляция простого 2D-полигона (метод отсечения ушей)
        int[] indices = Triangulate(points);
        if (indices == null || indices.Length == 0) return;

        Vector3[] vertices = new Vector3[points.Length];
        Vector2[] uvs = new Vector2[points.Length];

        float scale = Mathf.Max(0.0001f, _uvScale);

        // World-space UV: текстура ложится равномерно по всей карте без растяжений и швов на стыках сегментов
        for (int i = 0; i < points.Length; i++)
        {
            vertices[i] = new Vector3(points[i].x, points[i].y, 0f);
            Vector3 worldPt = transform.TransformPoint(points[i]);
            uvs[i] = new Vector2(worldPt.x * scale, worldPt.y * scale);
        }

        string expectedMeshName = $"WallPolygonMesh_{GetInstanceID()}";

        if (_ownedMesh == null || mf.sharedMesh != _ownedMesh || _ownedMesh.name != expectedMeshName)
        {
            _ownedMesh = new Mesh
            {
                name = expectedMeshName,
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            mf.sharedMesh = _ownedMesh;
        }
        else
        {
            _ownedMesh.Clear();
        }

        _ownedMesh.vertices = vertices;
        _ownedMesh.uv = uvs;
        _ownedMesh.triangles = indices;
        _ownedMesh.RecalculateNormals();
        _ownedMesh.RecalculateBounds();
    }

    public static int[] Triangulate(Vector2[] pts)
    {
        int n = pts.Length;
        int[] v = new int[n];

        float area = 0f;
        for (int p = n - 1, q = 0; q < n; p = q++)
            area += pts[p].x * pts[q].y - pts[q].x * pts[p].y;

        if (area > 0f)
            for (int i = 0; i < n; i++) v[i] = i;
        else
            for (int i = 0; i < n; i++) v[i] = (n - 1) - i;

        int[] result = new int[(n - 2) * 3];
        int resIdx = 0;
        int nv = n;
        int count = 2 * nv;

        for (int m = 0, u = nv - 1; nv > 2;)
        {
            if (count-- <= 0) return null;

            int w = u; if (nv <= w) w = 0;
            u = w + 1; if (nv <= u) u = 0;
            int z = u + 1; if (nv <= z) z = 0;

            if (Snip(pts, w, u, z, nv, v))
            {
                result[resIdx++] = v[z];
                result[resIdx++] = v[u];
                result[resIdx++] = v[w];

                for (int s = u, t = u + 1; t < nv; s++, t++)
                    v[s] = v[t];
                nv--;
                count = 2 * nv;
            }
        }

        return result;
    }

    private static bool Snip(Vector2[] pts, int u, int v, int w, int n, int[] V)
    {
        Vector2 A = pts[V[u]];
        Vector2 B = pts[V[v]];
        Vector2 C = pts[V[w]];

        if (Mathf.Epsilon > (((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x))))
            return false;

        for (int p = 0; p < n; p++)
        {
            if ((p == u) || (p == v) || (p == w)) continue;
            Vector2 P = pts[V[p]];
            if (InsideTriangle(A, B, C, P)) return false;
        }
        return true;
    }

    private static bool InsideTriangle(Vector2 A, Vector2 B, Vector2 C, Vector2 P)
    {
        float ax = C.x - B.x, ay = C.y - B.y;
        float bx = A.x - C.x, by = A.y - C.y;
        float cx = B.x - A.x, cy = B.y - A.y;
        float apx = P.x - A.x, apy = P.y - A.y;
        float bpx = P.x - B.x, bpy = P.y - B.y;
        float cpx = P.x - C.x, cpy = P.y - C.y;

        float aCROSSbp = ax * bpy - ay * bpx;
        float cCROSSap = cx * apy - cy * apx;
        float bCROSScp = bx * cpy - by * cpx;

        return (aCROSSbp >= 0f) && (bCROSScp >= 0f) && (cCROSSap >= 0f);
    }

    public static float TriangleNormalZ(Vector2 a, Vector2 b, Vector2 c)
    {
        return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
    }
}