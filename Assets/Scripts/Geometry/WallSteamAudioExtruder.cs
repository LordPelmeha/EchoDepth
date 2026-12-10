using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(PolygonCollider2D))]
public class WallSteamAudioExtruder : MonoBehaviour
{
    private const string ChildObjectName = "SteamAudio_3DWall";

    [Header("3D Extrusion for Steam Audio")]
    [Tooltip("Высота (толщина) звуковой стены вдоль оси Z (от -Height/2 до +Height/2), чтобы 3D-лучи SteamAudio гарантированно попадали в бортики")]
    [SerializeField] private float _wallDepthZ = 4f;
    [Tooltip("Опциональный звуковой материал камня/породы для SteamAudio (если пусто — используется Default Material из настроек SteamAudio)")]
    [SerializeField] private SteamAudio.SteamAudioMaterial _steamAudioMaterial;

    [Header("Debug Normals in Scene View")]
    [SerializeField] private bool _drawNormalGizmos = true;
    [SerializeField] private float _gizmoNormalLength = 0.45f;

    private Mesh _audioMesh;
    private MeshFilter _childMeshFilter;

    private void Awake()
    {
        RebuildAudioMesh();
    }

    private void OnEnable()
    {
        RebuildAudioMesh();
    }

#if UNITY_EDITOR
    private Vector2[] _lastPoints;
    private float _lastDepth;

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null) RebuildAudioMesh();
            };
        }
    }

    private void Update()
    {
        if (Application.isPlaying) return;

        var poly = GetComponent<PolygonCollider2D>();
        if (poly == null || poly.pathCount == 0) return;

        Vector2[] pts = poly.GetPath(0);
        if (HasChanged(pts) || !Mathf.Approximately(_lastDepth, _wallDepthZ))
        {
            RebuildAudioMesh();
        }
    }

    private bool HasChanged(Vector2[] pts)
    {
        if (_lastPoints == null || _lastPoints.Length != pts.Length) return true;
        for (int i = 0; i < pts.Length; i++)
        {
            if (_lastPoints[i] != pts[i]) return true;
        }
        return false;
    }
#endif

    private void OnDestroy()
    {
        if (_audioMesh != null)
        {
            if (Application.isPlaying)
                Destroy(_audioMesh);
            else
                DestroyImmediate(_audioMesh);
            _audioMesh = null;
        }
    }

    [ContextMenu("Rebuild SteamAudio 3D Mesh")]
    public void RebuildAudioMesh()
    {
        var poly = GetComponent<PolygonCollider2D>();
        if (poly == null || poly.pathCount == 0) return;

        Vector2[] rawPoints = poly.GetPath(0);
        int n = rawPoints.Length;
        if (n < 3) return;

#if UNITY_EDITOR
        _lastPoints = (Vector2[])rawPoints.Clone();
        _lastDepth = _wallDepthZ;
#endif

        EnsureChildObject();
        if (_childMeshFilter == null) return;

        // 1. Вычисляем знаковую площадь, чтобы гарантировать обход против часовой стрелки (CCW).
        // При обходе CCW вектор направо от ребра (dy, -dx) ВСЕГДА смотрит строго НАРУЖУ из полигона стены (в коридор)!
        float signedArea = ComputeSignedArea(rawPoints);
        Vector2[] ccw = new Vector2[n];
        if (signedArea >= 0f)
        {
            for (int i = 0; i < n; i++) ccw[i] = rawPoints[i];
        }
        else
        {
            for (int i = 0; i < n; i++) ccw[i] = rawPoints[(n - 1) - i];
        }

        float halfZ = Mathf.Max(0.1f, _wallDepthZ * 0.5f);

        // 2. Строим вертикальные боковые грани (по 4 раздельные вершины на каждое ребро для идеальных плоских нормалей)
        Vector3[] vertices = new Vector3[n * 4];
        Vector3[] normals = new Vector3[n * 4];
        int[] triangles = new int[n * 6];

        for (int i = 0; i < n; i++)
        {
            Vector2 a = ccw[i];
            Vector2 b = ccw[(i + 1) % n];

            Vector2 edge = b - a;
            // Внешняя нормаль в плоскости XY (смотрит из белой стены в коридор!)
            Vector2 outward2D = new Vector2(edge.y, -edge.x).normalized;
            Vector3 outward = new Vector3(outward2D.x, outward2D.y, 0f);

            int v = i * 4;
            vertices[v + 0] = new Vector3(a.x, a.y, -halfZ);
            vertices[v + 1] = new Vector3(b.x, b.y, -halfZ);
            vertices[v + 2] = new Vector3(b.x, b.y, halfZ);
            vertices[v + 3] = new Vector3(a.x, a.y, halfZ);

            normals[v + 0] = outward;
            normals[v + 1] = outward;
            normals[v + 2] = outward;
            normals[v + 3] = outward;

            int t = i * 6;
            triangles[t + 0] = v + 0;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;

            triangles[t + 3] = v + 0;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }

        string expectedName = $"SteamAudioWallMesh_{GetInstanceID()}";
        if (_audioMesh == null || _childMeshFilter.sharedMesh != _audioMesh || _audioMesh.name != expectedName)
        {
            _audioMesh = new Mesh
            {
                name = expectedName,
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            _childMeshFilter.sharedMesh = _audioMesh;
        }
        else
        {
            _audioMesh.Clear();
        }

        _audioMesh.vertices = vertices;
        _audioMesh.triangles = triangles;
        _audioMesh.normals = normals;
        _audioMesh.RecalculateBounds();
    }

    private void EnsureChildObject()
    {
        Transform child = transform.Find(ChildObjectName);
        if (child == null)
        {
            GameObject go = new GameObject(ChildObjectName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            child = go.transform;
        }

        _childMeshFilter = child.GetComponent<MeshFilter>();
        if (_childMeshFilter == null)
            _childMeshFilter = child.gameObject.AddComponent<MeshFilter>();

        var saGeom = child.GetComponent<SteamAudio.SteamAudioGeometry>();
        if (saGeom == null)
            saGeom = child.gameObject.AddComponent<SteamAudio.SteamAudioGeometry>();

        if (_steamAudioMaterial != null)
            saGeom.material = _steamAudioMaterial;
    }

    private static float ComputeSignedArea(Vector2[] pts)
    {
        float area = 0f;
        int n = pts.Length;
        for (int p = n - 1, q = 0; q < n; p = q++)
        {
            area += (pts[p].x * pts[q].y - pts[q].x * pts[p].y) * 0.5f;
        }
        return area;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!_drawNormalGizmos) return;

        var poly = GetComponent<PolygonCollider2D>();
        if (poly == null || poly.pathCount == 0) return;

        Vector2[] rawPoints = poly.GetPath(0);
        int n = rawPoints.Length;
        if (n < 3) return;

        float signedArea = ComputeSignedArea(rawPoints);
        Vector2[] ccw = new Vector2[n];
        if (signedArea >= 0f)
            for (int i = 0; i < n; i++) ccw[i] = rawPoints[i];
        else
            for (int i = 0; i < n; i++) ccw[i] = rawPoints[(n - 1) - i];

        Gizmos.color = Color.cyan;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = transform.TransformPoint(ccw[i]);
            Vector2 b = transform.TransformPoint(ccw[(i + 1) % n]);
            Vector2 mid = (a + b) * 0.5f;
            Vector2 edge = b - a;
            Vector2 outward = new Vector2(edge.y, -edge.x).normalized;

            Vector3 start = new Vector3(mid.x, mid.y, 0f);
            Vector3 end = start + new Vector3(outward.x, outward.y, 0f) * _gizmoNormalLength;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.04f);
        }
    }
#endif
}