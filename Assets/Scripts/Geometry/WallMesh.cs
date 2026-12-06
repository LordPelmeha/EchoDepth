using UnityEngine;

[RequireComponent(typeof(PolygonCollider2D))]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WallMeshFromCollider : MonoBehaviour
{
    private void Awake()
    {
        RebuildMesh();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying)
            RebuildMesh();
    }
#endif

    [ContextMenu("Rebuild Mesh")]
    public void RebuildMesh()
    {
        var poly = GetComponent<PolygonCollider2D>();
        var mf = GetComponent<MeshFilter>();
        if (poly == null || mf == null || poly.pathCount == 0) return;

        Vector2[] points = poly.GetPath(0);
        if (points.Length < 3) return;

        // Триангуляция простого 2D-полигона (метод отсечения ушей)
        int[] indices = Triangulate(points);
        if (indices == null || indices.Length == 0) return;

        Vector3[] vertices = new Vector3[points.Length];
        Vector2[] uvs = new Vector2[points.Length];

        // Нормализуем UV в 0..1 по bounding box, чтобы потом легко легла любая текстура
        Bounds bounds = poly.bounds;
        float w = Mathf.Max(0.0001f, bounds.size.x);
        float h = Mathf.Max(0.0001f, bounds.size.y);

        for (int i = 0; i < points.Length; i++)
        {
            vertices[i] = new Vector3(points[i].x, points[i].y, 0f);
            Vector3 worldPt = transform.TransformPoint(points[i]);
            uvs[i] = new Vector2(
                Mathf.Clamp01((worldPt.x - bounds.min.x) / w),
                Mathf.Clamp01((worldPt.y - bounds.min.y) / h)
            );
        }

        Mesh mesh = mf.sharedMesh;
        if (mesh == null)
        {
            mesh = new Mesh();
            mesh.name = "WallPolygonMesh";
            mf.sharedMesh = mesh;
        }
        else
        {
            mesh.Clear();
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = indices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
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