using System;
using System.Numerics;
using Content.Client._Orbitra.Expeditions;
using NUnit.Framework;

namespace Content.Tests.Client._Orbitra.Graphics;

[TestFixture]
public sealed class OrbitraPlanetProjectionTest
{
    [Test]
    public void ApproachPreservesDiscSizeAndWorldBearing()
    {
        var target = new Vector2(3200, -1800);
        var nearEye = target - new Vector2(30, 40);
        var farEye = target - new Vector2(432, 576);
        var view = new Vector2(32, 24);
        Assert.That(OrbitraPlanetOverlay.TryProject(nearEye, target, view, 1, out var near, out var nearRadius, out var nearAlpha), Is.True);
        Assert.That(OrbitraPlanetOverlay.TryProject(farEye, target, view, 1, out var far, out var farRadius, out var farAlpha), Is.True);
        Assert.That(Vector2.Distance(Vector2.Normalize(near - nearEye), Vector2.Normalize(far - farEye)), Is.LessThan(0.001f));
        Assert.That(nearRadius, Is.EqualTo(farRadius));
        Assert.That(nearAlpha, Is.GreaterThan(farAlpha));
        Assert.That(OrbitraPlanetOverlay.TryProject(target - new Vector2(450, 600), target, view, 1, out _, out _, out var horizonAlpha), Is.False);
        Assert.That(horizonAlpha, Is.Zero);
    }

    [Test]
    public void WorldZoomPreservesAngularSizeOfDistantPlanet()
    {
        var target = new Vector2(100, 50);
        var view = new Vector2(32, 24);
        OrbitraPlanetOverlay.TryProject(Vector2.Zero, target, view, 1, out var normal, out var normalRadius, out _);
        OrbitraPlanetOverlay.TryProject(Vector2.Zero, target, view * 3, 3, out var cinematic, out var cinemaRadius, out _);
        Assert.That(Vector2.Distance(cinematic / 3, normal), Is.LessThan(0.0001f));
        Assert.That(cinemaRadius / 3, Is.EqualTo(normalRadius).Within(0.0001f));
    }

    [TestCase(1920, 1080)]
    [TestCase(3440, 1440)]
    [TestCase(720, 960)]
    public void LandingZoomsIntoOneSiteAndOnlyFadesTheDistantHull(int width, int height)
    {
        var viewport = new Vector2(width, height);
        var near = OrbitraExpeditionFlight.Project(viewport, 0f, true);
        var site = OrbitraExpeditionFlight.PositionAt(viewport, 1f);
        var siteOnDisc = (site - near.Planet) / near.Radius;
        var previous = near;
        var partialFrames = 0;
        for (var i = 1; i <= 50; i++)
        {
            var t = i / 50f;
            var frame = OrbitraExpeditionFlight.Project(viewport, t, true);
            Assert.That(frame.Radius, Is.GreaterThanOrEqualTo(previous.Radius));
            Assert.That(Vector2.Distance((site - frame.Planet) / frame.Radius, siteOnDisc), Is.LessThan(0.0001f));
            Assert.That(frame.ShipOpacity, Is.LessThanOrEqualTo(previous.ShipOpacity));
            if (frame.Size >= 10f)
                Assert.That(frame.ShipOpacity, Is.EqualTo(1f));
            if (frame.ShipOpacity is > 0f and < 1f)
                partialFrames++;
            var ascent = OrbitraExpeditionFlight.Project(viewport, 1f - t, false);
            Assert.That(ascent.ShipOpacity, Is.EqualTo(frame.ShipOpacity).Within(0.0001f));
            Assert.That(ascent.Radius, Is.EqualTo(frame.Radius).Within(0.001f));
            Assert.That(frame.Size, Is.LessThan(previous.Size));
            Assert.That(frame.Ship.Y, Is.GreaterThan(previous.Ship.Y));
            Assert.That(frame.Ship.X, Is.GreaterThan(previous.Ship.X));
            previous = frame;
        }
        Assert.That(Vector2.Distance(near.Ship, near.Planet), Is.GreaterThan(near.Radius));
        Assert.That(Vector2.Distance(previous.Ship, previous.Planet), Is.LessThan(previous.Radius));
        Assert.That(near.Planet.X, Is.InRange(near.Radius, width - near.Radius));
        Assert.That(near.Planet.Y, Is.InRange(near.Radius, height - near.Radius));
        Assert.That(previous.Radius / near.Radius, Is.InRange(2f, 4f));
        Assert.That(previous.Size, Is.LessThanOrEqualTo(5f));
        Assert.That(previous.ShipOpacity, Is.Zero);
        Assert.That(partialFrames, Is.GreaterThanOrEqualTo(3));
        Assert.That(previous.Heading, Is.GreaterThan(near.Heading));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void EnginesAccelerateAlongTheCourseThenBrake(bool landing)
    {
        var viewport = new Vector2(1920, 1080);
        var start = OrbitraExpeditionFlight.Project(viewport, 0f, landing);
        var burn = OrbitraExpeditionFlight.Project(viewport, 0.2f, landing);
        var brake = OrbitraExpeditionFlight.Project(viewport, 0.8f, landing);
        var end = OrbitraExpeditionFlight.Project(viewport, 1f, landing);
        Assert.That(start.LocalAcceleration, Is.EqualTo(Vector2.Zero));
        Assert.That(burn.LocalAcceleration.X, Is.Positive);
        Assert.That(brake.LocalAcceleration.X, Is.Negative);
        Assert.That(end.LocalAcceleration, Is.EqualTo(Vector2.Zero));
        Assert.That(start.NozzlePower(-Vector2.UnitX), Is.Zero);
        Assert.That(burn.NozzlePower(-Vector2.UnitX), Is.Positive);
        Assert.That(burn.NozzlePower(Vector2.UnitX), Is.Zero);
        Assert.That(brake.NozzlePower(Vector2.UnitX), Is.Positive);
        Assert.That(brake.NozzlePower(-Vector2.UnitX), Is.Zero);
        Assert.That(end.NozzlePower(Vector2.UnitX), Is.Zero);
        var reverse = OrbitraExpeditionFlight.Project(viewport, 0.8f, !landing);
        Assert.That(Vector2.Distance(burn.Ship, reverse.Ship), Is.LessThan(0.001f));
        Assert.That(MathF.Cos(burn.Heading - reverse.Heading), Is.EqualTo(-1f).Within(0.001f));
    }
}
