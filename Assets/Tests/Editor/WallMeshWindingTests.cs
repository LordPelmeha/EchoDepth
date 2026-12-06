using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WallMeshWindingTests
{
    [Test]
    public void TriangleNormalZ_ReturnsPositive_ForCounterClockwiseTriangle()
    {
        float z = WallMeshFromCollider.TriangleNormalZ(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f));
        Assert.Greater(z, 0f);
    }

    [Test]
    public void TriangleNormalZ_ReturnsNegative_ForClockwiseTriangle()
    {
        float z = WallMeshFromCollider.TriangleNormalZ(new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f));
        Assert.Less(z, 0f);
    }

    [Test]
    public void Triangulate_AllTrianglesHaveNegativeNormalZ()
    {
        Vector2[] points = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(4f, 0f),
            new Vector2(4f, 4f),
            new Vector2(0f, 4f)
        };

        int[] indices = WallMeshFromCollider.Triangulate(points);

        Assert.AreEqual((points.Length - 2) * 3, indices.Length);
        for (int i = 0; i < indices.Length; i += 3)
        {
            float z = WallMeshFromCollider.TriangleNormalZ(points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
            Assert.Less(z, 0f);
        }
    }

    [Test]
    public void Triangulate_IndexValidityAndNonDegenerateTriangles()
    {
        Vector2[] points = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(4f, 0f),
            new Vector2(4f, 4f),
            new Vector2(0f, 4f)
        };

        int[] indices = WallMeshFromCollider.Triangulate(points);

        Assert.AreEqual((points.Length - 2) * 3, indices.Length);

        bool[] used = new bool[points.Length];
        for (int i = 0; i < indices.Length; i++)
        {
            Assert.GreaterOrEqual(indices[i], 0);
            Assert.Less(indices[i], points.Length);
            used[indices[i]] = true;
        }
        for (int i = 0; i < points.Length; i++)
            Assert.IsTrue(used[i]);

        for (int i = 0; i < indices.Length; i += 3)
        {
            float area2 = Mathf.Abs(WallMeshFromCollider.TriangleNormalZ(
                points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]));
            Assert.Greater(area2, 0f);
        }
    }

    [Test]
    public void Triangulate_ClockwiseInputAlsoProducesNegativeNormals()
    {
        Vector2[] points = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(0f, 4f),
            new Vector2(4f, 4f),
            new Vector2(4f, 0f)
        };

        int[] indices = WallMeshFromCollider.Triangulate(points);

        Assert.AreEqual((points.Length - 2) * 3, indices.Length);
        for (int i = 0; i < indices.Length; i += 3)
        {
            float z = WallMeshFromCollider.TriangleNormalZ(points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
            Assert.Less(z, 0f);
        }
    }
}
