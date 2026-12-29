using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class RingVisibilityTests
{
    private static float[] Square(float minX, float minY, float maxX, float maxY)
    {
        return new float[]
        {
            minX, minY, maxX, minY,
            maxX, minY, maxX, maxY,
            maxX, maxY, minX, maxY,
            minX, maxY, minX, minY
        };
    }

    private static float[] Aabb(float minX, float minY, float maxX, float maxY)
    {
        return new float[] { minX, minY, maxX, maxY };
    }

    private static bool RadialBlocked(Vector2 source, Vector2 target,
        float[] edges, float[] colliderAabb)
    {
        return WallPolygonProvider.IsRadialSegmentBlocked(source, target,
            edges, WallPolygonProvider.BuildEdgeAabbs(edges), colliderAabb,
            new int[] { 0, edges.Length / 4 }, 1);
    }

    private static bool ChordBlocked(Vector2 source, Vector2 a, Vector2 b,
        float[] edges, float[] colliderAabb)
    {
        return WallPolygonProvider.IsChordBlocked(source, a, b,
            edges, WallPolygonProvider.BuildEdgeAabbs(edges), colliderAabb,
            new int[] { 0, edges.Length / 4 }, 1);
    }

    // --- Источник A: радиальная видимость по сегментам ---

    [Test]
    public void Radial_PointBehindSquarePolygon_IsBlocked()
    {
        float[] edges = Square(1f, -1f, 2f, 1f);
        Assert.IsTrue(RadialBlocked(new Vector2(0f, 0f), new Vector2(3f, 0f),
            edges, Aabb(1f, -1f, 2f, 1f)));
    }

    [Test]
    public void Radial_PointBeforePolygon_IsVisible()
    {
        float[] edges = Square(1f, -1f, 2f, 1f);
        Assert.IsFalse(RadialBlocked(new Vector2(0f, 0f), new Vector2(0.5f, 0f),
            edges, Aabb(1f, -1f, 2f, 1f)));
    }

    [Test]
    public void Radial_PolygonInOppositeDirection_IsVisible()
    {
        float[] edges = Square(1f, -1f, 2f, 1f);
        Assert.IsFalse(RadialBlocked(new Vector2(0f, 0f), new Vector2(-3f, 0f),
            edges, Aabb(1f, -1f, 2f, 1f)));
    }

    [Test]
    public void Radial_PointInsideWall_IsBlockedByEntryEdge()
    {
        // Отдельный point-in-polygon для точки кольца не нужен: отрезок
        // источник→точка пересекает входное ребро раньше точки внутри стены.
        float[] edges = Square(1f, -1f, 2f, 1f);
        Assert.IsTrue(RadialBlocked(new Vector2(0f, 0f), new Vector2(1.5f, 0f),
            edges, Aabb(1f, -1f, 2f, 1f)));
    }

    [Test]
    public void Radial_SourceInsidePolygon_DoesNotHideRing()
    {
        // «Пол»: источник внутри коллайдера — коллайдер пропускается целиком.
        float[] edges = Square(-1f, -1f, 1f, 1f);
        Assert.IsFalse(RadialBlocked(new Vector2(0f, 0f), new Vector2(3f, 0f),
            edges, Aabb(-1f, -1f, 1f, 1f)));
    }

    [Test]
    public void Chord_SourceInsidePolygon_DoesNotHideRing()
    {
        float[] edges = Square(-1f, -1f, 1f, 1f);
        Assert.IsFalse(ChordBlocked(new Vector2(0f, 0f),
            new Vector2(-3f, 0f), new Vector2(3f, 0f),
            edges, Aabb(-1f, -1f, 1f, 1f)));
    }

    // --- Источник внутри коллайдера: дыры (even-odd по всем путям) ---

    private static float[] HoledColliderEdges()
    {
        var edges = new List<float>();
        edges.AddRange(Square(0f, 0f, 4f, 4f));
        edges.AddRange(Square(1f, 1f, 3f, 3f));
        return edges.ToArray();
    }

    [Test]
    public void SourceInside_SourceInHole_IsOutsideCollider()
    {
        float[] edges = HoledColliderEdges();
        Assert.IsFalse(WallPolygonProvider.SourceInsideCollider(
            new Vector2(2f, 2f), edges, 0, edges.Length / 4));
    }

    [Test]
    public void SourceInside_SourceBetweenOuterAndHole_IsInsideCollider()
    {
        float[] edges = HoledColliderEdges();
        Assert.IsTrue(WallPolygonProvider.SourceInsideCollider(
            new Vector2(0.5f, 2f), edges, 0, edges.Length / 4));
        Assert.IsTrue(WallPolygonProvider.SourceInsideCollider(
            new Vector2(2f, 0.5f), edges, 0, edges.Length / 4));
    }

    [Test]
    public void SourceInside_SourceOutsideCollider_IsOutside()
    {
        float[] edges = HoledColliderEdges();
        Assert.IsFalse(WallPolygonProvider.SourceInsideCollider(
            new Vector2(-1f, 2f), edges, 0, edges.Length / 4));
    }

    // --- Источник B: спрайтовые AABB (slab-тест) ---

    private static float[] SpriteAabb(float centerX, float centerY, float halfX, float halfY)
    {
        return new float[] { centerX, centerY, halfX, halfY };
    }

    [Test]
    public void SpriteAabb_PointInsideAabb_IsBlockedBySlabEntry()
    {
        // Отдельный тест точки внутри — по источнику B: скрыта slab-входом.
        float[] data = SpriteAabb(2f, 0f, 1f, 1f);
        Assert.IsTrue(EchoSystem.IsSegmentBlockedBySpriteAabbs(
            new Vector2(0f, 0f), new Vector2(2.5f, 0f), data, 1));
    }

    [Test]
    public void SpriteAabb_PointBeforeAabb_IsVisible()
    {
        float[] data = SpriteAabb(2f, 0f, 1f, 1f);
        Assert.IsFalse(EchoSystem.IsSegmentBlockedBySpriteAabbs(
            new Vector2(0f, 0f), new Vector2(0.5f, 0f), data, 1));
    }

    [Test]
    public void SpriteAabb_SourceInsideAabb_DoesNotHideRing()
    {
        float[] data = SpriteAabb(0f, 0f, 2f, 2f);
        Assert.IsFalse(EchoSystem.IsSegmentBlockedBySpriteAabbs(
            new Vector2(0f, 0f), new Vector2(5f, 0f), data, 1));
    }

    [Test]
    public void SpriteAabb_DegenerateRadiusZero_IsNotBlocked()
    {
        float[] data = SpriteAabb(2f, 0f, 1f, 1f);
        Assert.IsFalse(EchoSystem.IsSegmentBlockedBySpriteAabbs(
            new Vector2(0f, 0f), new Vector2(0f, 0f), data, 1));
    }

    // --- Хорды по источнику A ---

    [Test]
    public void Chord_WallCornerBetweenRays_BlocksChordWhileEndpointsVisible()
    {
        var source = new Vector2(0f, 0f);
        float rad = 20f * Mathf.Deg2Rad;
        var a = new Vector2(Mathf.Cos(-rad), Mathf.Sin(-rad)) * 3f;
        var b = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * 3f;

        float[] edges = Square(a.x - 0.3f, -0.3f, a.x + 0.3f, 0.3f);
        float[] aabb = Aabb(a.x - 0.3f, -0.3f, a.x + 0.3f, 0.3f);

        Assert.IsFalse(RadialBlocked(source, a, edges, aabb));
        Assert.IsFalse(RadialBlocked(source, b, edges, aabb));
        // Хорда пересекает угол стены между двумя радиусами: пара скрывается
        // целиком (вызывающий код гасит обе точки пары).
        Assert.IsTrue(ChordBlocked(source, a, b, edges, aabb));
    }

    [Test]
    public void Chord_WithoutWallCrossing_BothVisible()
    {
        var source = new Vector2(0f, 0f);
        float rad = 20f * Mathf.Deg2Rad;
        var a = new Vector2(Mathf.Cos(-rad), Mathf.Sin(-rad)) * 3f;
        var b = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * 3f;

        float[] edges = Square(1.7f, -0.3f, 2.3f, 0.3f);
        float[] aabb = Aabb(1.7f, -0.3f, 2.3f, 0.3f);

        Assert.IsFalse(RadialBlocked(source, a, edges, aabb));
        Assert.IsFalse(RadialBlocked(source, b, edges, aabb));
        Assert.IsFalse(ChordBlocked(source, a, b, edges, aabb));
    }

    // --- Контракт разбиения на дуги ---

    private static void AssertRuns(bool[] visible, int[] expectedStarts, int[] expectedLengths)
    {
        var starts = new int[visible.Length];
        var lengths = new int[visible.Length];
        int runs = EchoSystem.BuildVisibleRuns(visible, visible.Length, starts, lengths);

        Assert.AreEqual(expectedStarts.Length, runs);
        for (int i = 0; i < runs; i++)
        {
            Assert.AreEqual(expectedStarts[i], starts[i], "start[" + i + "]");
            Assert.AreEqual(expectedLengths[i], lengths[i], "length[" + i + "]");
        }
    }

    [Test]
    public void BuildVisibleRuns_WrapAtEnd_SingleRunStart3Length3()
    {
        AssertRuns(new bool[] { true, true, false, true },
            new int[] { 3 }, new int[] { 3 });
    }

    [Test]
    public void BuildVisibleRuns_WrapAtEnd_SingleRunStart2Length3()
    {
        AssertRuns(new bool[] { true, false, true, true },
            new int[] { 2 }, new int[] { 3 });
    }

    [Test]
    public void BuildVisibleRuns_Alternating_TwoRunsLength1()
    {
        AssertRuns(new bool[] { true, false, true, false },
            new int[] { 0, 2 }, new int[] { 1, 1 });
    }

    [Test]
    public void BuildVisibleRuns_AllVisible_SingleFullRun()
    {
        AssertRuns(new bool[] { true, true, true, true },
            new int[] { 0 }, new int[] { 4 });
    }

    [Test]
    public void BuildVisibleRuns_NoneVisible_ZeroRuns()
    {
        AssertRuns(new bool[] { false, false, false, false },
            new int[0], new int[0]);
    }
}
