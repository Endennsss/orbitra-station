using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Orbitra.Shuttles.UI;
using Content.Client.Shuttles.UI;
using NUnit.Framework;
using Robust.Shared.Maths;

namespace Content.Tests.Client._Orbitra.Graphics;

[TestFixture]
public sealed class OrbitraShuttleHullTest
{
    [TestCase(0, 0, 0)]
    [TestCase(1, 1, 0)]
    [TestCase(2, 1, 1)]
    [TestCase(3, 0, 1)]
    [TestCase(4, 1, 0)]
    [TestCase(5, 0, 0)]
    [TestCase(6, 0, 1)]
    [TestCase(7, 1, 1)]
    public void RotatedAndMirroredCornersMatchTheFloor(int transform, int rightAngleX, int rightAngleY)
    {
        var hull = new OrbitraShuttleHull();
        hull.AddTile(Vector2i.Zero, (byte) transform);
        var mesh = new GridDrawData();
        hull.Build(mesh, 1);
        var rightAngle = new Vector2(rightAngleX, rightAngleY);
        var horizontal = new Vector2(1 - rightAngleX, rightAngleY);
        var vertical = new Vector2(rightAngleX, 1 - rightAngleY);
        Assert.That(mesh.EdgeIndex, Is.EqualTo(3));
        Assert.That(mesh.Vertices.Take(3), Is.EquivalentTo(new[] { rightAngle, horizontal, vertical }));
        var edges = Edges(mesh);
        Assert.That(edges.Count, Is.EqualTo(3));
        Assert.That(edges, Does.Contain((horizontal, vertical)).Or.Contain((vertical, horizontal)));
    }

    [TestCase(0, false)]
    [TestCase(1, true)]
    public void SquareOnlyHidesAnEdgeSharedWithSolidMaterial(int transform, bool exposed)
    {
        var hull = new OrbitraShuttleHull();
        hull.AddTile(Vector2i.Zero, null);
        hull.AddTile(new Vector2i(1, 0), (byte) transform);
        var mesh = new GridDrawData();
        hull.Build(mesh, 1);
        Assert.That(mesh.EdgeIndex, Is.EqualTo(9));
        var edge = (new Vector2(1, 0), new Vector2(1, 1));
        Assert.That(Edges(mesh).Contains(edge), Is.EqualTo(exposed));
    }

    [Test]
    public void LongDiagonalHasOneContinuousEdgeAndRebuildReplacesOldGeometry()
    {
        var hull = new OrbitraShuttleHull();
        hull.AddTile(new Vector2i(10, -5), 0);
        hull.AddTile(new Vector2i(11, -6), 0);
        hull.AddTile(new Vector2i(10, -6), null);
        var mesh = new GridDrawData();
        hull.Build(mesh, 2);
        Assert.That(Edges(mesh), Does.Contain((new Vector2(24, -12), new Vector2(20, -8))));
        Assert.That(Edges(mesh).Count, Is.EqualTo(3));

        hull.Clear();
        hull.AddTile(Vector2i.Zero, null);
        hull.Build(mesh, 1);
        Assert.That(mesh.EdgeIndex, Is.EqualTo(6));
        Assert.That(Edges(mesh).Count, Is.EqualTo(4));
    }

    private static HashSet<(Vector2, Vector2)> Edges(GridDrawData mesh)
    {
        var result = new HashSet<(Vector2, Vector2)>();
        for (var i = mesh.EdgeIndex; i < mesh.Vertices.Count; i += 2)
            result.Add((mesh.Vertices[i], mesh.Vertices[i + 1]));
        return result;
    }
}
