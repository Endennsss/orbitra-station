using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Client.Viewport;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra;

[TestFixture]
public sealed class OrbitraMainViewportTest
{
    [Test]
    public async Task ResizingFillsThePlayableAreaWithinTheSameWorldLimits()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            var viewport = new MainViewport().Viewport;
            viewport.ViewportSize = new Vector2i(21 * 32, 15 * 32);
            (Vector2i Screen, Vector2i World)[] cases =
            [
                ((1280, 720), (672, 378)),
                ((3840, 2160), (672, 378)),
                ((3440, 1440), (672, 281)),
                ((5120, 1440), (672, 189)),
                ((1024, 768), (640, 480)),
                ((600, 800), (360, 480)),
            ];

            var origin = new Vector2i(300, 20);
            foreach (var (screen, expected) in cases)
            {
                viewport.Measure(screen);
                viewport.ArrangePixel(UIBox2i.FromDimensions(origin, screen));
                Assert.That(viewport.ViewportSize, Is.EqualTo(expected), screen.ToString());
                foreach (var quality in new[] { ScalingViewportRenderScaleMode.Fixed, ScalingViewportRenderScaleMode.CeilInt })
                {
                    viewport.RenderScaleMode = quality;
                    var matrix = viewport.GetLocalToScreenMatrix();
                    var texture = (Vector2) expected * viewport.CurrentRenderScale;
                    Assert.That(Vector2.Transform(Vector2.Zero, matrix), Is.EqualTo((Vector2) origin));
                    var corner = Vector2.Transform(texture, matrix);
                    Assert.That(Vector2.Distance(corner, origin + screen), Is.LessThan(0.01f));
                    Assert.That(Matrix3x2.Invert(matrix, out var inverse), Is.True);
                    var center = Vector2.Transform(origin + (Vector2) screen / 2, inverse);
                    Assert.That(Vector2.Distance(center, texture / 2), Is.LessThan(0.01f));
                }
            }
        });
        await pair.CleanReturnAsync();
    }
}
