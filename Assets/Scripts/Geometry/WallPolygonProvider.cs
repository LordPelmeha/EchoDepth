using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Снимок стен-полигонов уровня для кольца эха (источник A): рёбра всех путей
/// активных PolygonCollider2D в мировых координатах + AABB коллайдеров и рёбер.
/// Снимается один раз при старте сцены и при загрузке новой сцены (см. вызовы
/// из EchoSystem): стены статичны внутри сцены, появившиеся после снимка
/// стены в кольцо не попадут до перезагрузки сцены.
/// </summary>
public static class WallPolygonProvider
{
    // Игнорируем пересечения на t не больше этого (вблизи источника волны):
    // та же эпсилон-логика, что в шейдере заливки (tmin > 0.001).
    public const float SourceEpsilon = 0.001f;

    private static float[] _edges = new float[0];
    private static float[] _edgeAabbs = new float[0];
    private static float[] _colliderAabbs = new float[0];
    private static int[] _colliderEdgeStarts = new int[] { 0 };

    public static int EdgeCount => _edges.Length / 4;
    public static int ColliderCount => _colliderAabbs.Length / 4;
    public static float[] Edges => _edges;
    public static float[] EdgeAabbs => _edgeAabbs;
    public static float[] ColliderAabbs => _colliderAabbs;
    public static int[] ColliderEdgeStarts => _colliderEdgeStarts;

    public static void Capture()
    {
        var edges = new List<float>();
        var edgeAabbs = new List<float>();
        var colliderAabbs = new List<float>();
        var colliderEdgeStarts = new List<int> { 0 };

        var colliders = Object.FindObjectsByType<PolygonCollider2D>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int c = 0; c < colliders.Length; c++)
        {
            var col = colliders[c];
            if (col == null || !col.gameObject.activeInHierarchy) continue;

            int edgesBefore = edges.Count / 4;
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;

            for (int p = 0; p < col.pathCount; p++)
            {
                Vector2[] path = col.GetPath(p);
                if (path == null || path.Length < 2) continue;

                for (int i = 0; i < path.Length; i++)
                {
                    Vector2 a = col.transform.TransformPoint(path[i]);
                    Vector2 b = col.transform.TransformPoint(path[(i + 1) % path.Length]);

                    edges.Add(a.x); edges.Add(a.y);
                    edges.Add(b.x); edges.Add(b.y);

                    float eMinX = Mathf.Min(a.x, b.x);
                    float eMaxX = Mathf.Max(a.x, b.x);
                    float eMinY = Mathf.Min(a.y, b.y);
                    float eMaxY = Mathf.Max(a.y, b.y);
                    edgeAabbs.Add(eMinX); edgeAabbs.Add(eMinY);
                    edgeAabbs.Add(eMaxX); edgeAabbs.Add(eMaxY);

                    if (eMinX < minX) minX = eMinX;
                    if (eMinY < minY) minY = eMinY;
                    if (eMaxX > maxX) maxX = eMaxX;
                    if (eMaxY > maxY) maxY = eMaxY;
                }
            }

            if (edges.Count / 4 == edgesBefore) continue;

            colliderAabbs.Add(minX); colliderAabbs.Add(minY);
            colliderAabbs.Add(maxX); colliderAabbs.Add(maxY);
            colliderEdgeStarts.Add(edges.Count / 4);
        }

        _edges = edges.ToArray();
        _edgeAabbs = edgeAabbs.ToArray();
        _colliderAabbs = colliderAabbs.ToArray();
        _colliderEdgeStarts = colliderEdgeStarts.ToArray();
    }

    public static float[] BuildEdgeAabbs(float[] edges)
    {
        if (edges == null) return new float[0];
        var result = new float[edges.Length];
        for (int i = 0; i + 3 < edges.Length; i += 4)
        {
            result[i] = Mathf.Min(edges[i], edges[i + 2]);
            result[i + 1] = Mathf.Min(edges[i + 1], edges[i + 3]);
            result[i + 2] = Mathf.Max(edges[i], edges[i + 2]);
            result[i + 3] = Mathf.Max(edges[i + 1], edges[i + 3]);
        }
        return result;
    }

    /// <summary>
    /// Принадлежность источника коллайдеру правилом чётности по всем его рёбрам
    /// (все пути сразу): нечётное число пересечений луча +X — источник внутри
    /// материала стены, чётное — снаружи (в том числе внутри отверстия-дыры).
    /// </summary>
    public static bool SourceInsideCollider(Vector2 source, float[] edges, int edgeStart, int edgeEnd)
    {
        if (edges == null) return false;
        bool inside = false;
        for (int e = edgeStart; e < edgeEnd; e++)
        {
            int i = e * 4;
            if (i + 3 >= edges.Length) break;
            float x1 = edges[i], y1 = edges[i + 1];
            float x2 = edges[i + 2], y2 = edges[i + 3];
            if ((y1 > source.y) != (y2 > source.y))
            {
                float xIntersect = x1 + (source.y - y1) * (x2 - x1) / (y2 - y1);
                if (source.x < xIntersect) inside = !inside;
            }
        }
        return inside;
    }

    public static bool SegmentIntersectsAabb(Vector2 a, Vector2 b,
        float minX, float minY, float maxX, float maxY)
    {
        float tMin = 0f;
        float tMax = 1f;

        float dx = b.x - a.x;
        if (dx == 0f)
        {
            if (a.x < minX || a.x > maxX) return false;
        }
        else
        {
            float t1 = (minX - a.x) / dx;
            float t2 = (maxX - a.x) / dx;
            if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
            if (t1 > tMin) tMin = t1;
            if (t2 < tMax) tMax = t2;
            if (tMin > tMax) return false;
        }

        float dy = b.y - a.y;
        if (dy == 0f)
        {
            if (a.y < minY || a.y > maxY) return false;
        }
        else
        {
            float t1 = (minY - a.y) / dy;
            float t2 = (maxY - a.y) / dy;
            if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
            if (t1 > tMin) tMin = t1;
            if (t2 < tMax) tMax = t2;
            if (tMin > tMax) return false;
        }

        return true;
    }

    /// <summary>
    /// Пересечение отрезков a→b и c→d. Параметр t вдоль a→b должен лежать в
    /// (minT, 1): касание в конечной точке отрезка пересечением не считается.
    /// Параллельное/коллинеарное наложение — вырожденный случай, не пересечение.
    /// </summary>
    public static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float minT)
    {
        float rx = b.x - a.x, ry = b.y - a.y;
        float sx = d.x - c.x, sy = d.y - c.y;
        float denom = rx * sy - ry * sx;
        if (denom == 0f) return false;

        float cax = c.x - a.x, cay = c.y - a.y;
        float t = (cax * sy - cay * sx) / denom;
        float u = (cax * ry - cay * rx) / denom;
        return t > minT && t < 1f && u >= 0f && u <= 1f;
    }

    /// <summary>Радиальная проверка: точка target скрыта полигоном, если отрезок
    /// source→target пересекает ребро раньше точки (t &gt; SourceEpsilon).</summary>
    public static bool IsRadialSegmentBlocked(Vector2 source, Vector2 target,
        float[] edges, float[] edgeAabbs, float[] colliderAabbs,
        int[] colliderEdgeStarts, int colliderCount)
    {
        return IsSegmentBlockedByPolygons(source, target, source, SourceEpsilon,
            edges, edgeAabbs, colliderAabbs, colliderEdgeStarts, colliderCount, null);
    }

    /// <summary>Хордная проверка: хорда a→b пересекает ребро стены (касание в
    /// конечных точках хорды не считается). Коллайдер, содержащий source,
    /// пропускается целиком — как в радиальной проверке.</summary>
    public static bool IsChordBlocked(Vector2 source, Vector2 a, Vector2 b,
        float[] edges, float[] edgeAabbs, float[] colliderAabbs,
        int[] colliderEdgeStarts, int colliderCount)
    {
        return IsSegmentBlockedByPolygons(a, b, source, 0f,
            edges, edgeAabbs, colliderAabbs, colliderEdgeStarts, colliderCount, null);
    }

    /// <summary>
    /// Общее ядро: сегмент segA→segB против всех коллайдеров снимка.
    /// sourceInside, если передан, — кэш «источник внутри коллайдера» по волне;
    /// иначе принадлежность считается на месте для каждого коллайдера.
    /// </summary>
    public static bool IsSegmentBlockedByPolygons(Vector2 segA, Vector2 segB, Vector2 source,
        float minT, float[] edges, float[] edgeAabbs, float[] colliderAabbs,
        int[] colliderEdgeStarts, int colliderCount, bool[] sourceInside)
    {
        if (edges == null || colliderAabbs == null || colliderEdgeStarts == null) return false;
        int count = Mathf.Min(colliderCount, colliderAabbs.Length / 4);
        for (int c = 0; c < count; c++)
        {
            int start = colliderEdgeStarts[c];
            int end = (c + 1 < colliderEdgeStarts.Length) ? colliderEdgeStarts[c + 1] : start;

            bool inside = sourceInside != null && c < sourceInside.Length
                ? sourceInside[c]
                : SourceInsideCollider(source, edges, start, end);
            if (inside) continue;

            int ci = c * 4;
            if (!SegmentIntersectsAabb(segA, segB,
                    colliderAabbs[ci], colliderAabbs[ci + 1],
                    colliderAabbs[ci + 2], colliderAabbs[ci + 3]))
                continue;

            for (int e = start; e < end; e++)
            {
                int ei = e * 4;
                if (ei + 3 >= edges.Length) break;
                if (edgeAabbs != null && ei + 3 < edgeAabbs.Length &&
                    !SegmentIntersectsAabb(segA, segB,
                        edgeAabbs[ei], edgeAabbs[ei + 1],
                        edgeAabbs[ei + 2], edgeAabbs[ei + 3]))
                    continue;

                var p1 = new Vector2(edges[ei], edges[ei + 1]);
                var p2 = new Vector2(edges[ei + 2], edges[ei + 3]);
                if (SegmentsIntersect(segA, segB, p1, p2, minT)) return true;
            }
        }
        return false;
    }
}
