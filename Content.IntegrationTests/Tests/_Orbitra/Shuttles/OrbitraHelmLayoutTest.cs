using System.Numerics;
using Content.Client.Shuttles.UI;
using Content.Client.UserInterface.Controls;
using Content.IntegrationTests.Fixtures;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra.Shuttles;

public sealed class OrbitraHelmLayoutTest : GameTest
{
    [Test]
    public async Task ResizedHelmKeepsAllThreePlotsUsableAndCentersNavigation()
    {
        ShuttleConsoleWindow window = null!;
        (ShuttleConsoleWindow.ShuttleConsoleMode Mode, Control Screen, MapGridControl Radar)[] modes = [];
        var origin = new EntityCoordinates(new EntityUid(1), new Vector2(12, -9));
        await Client.WaitPost(() =>
        {
            window = new ShuttleConsoleWindow();
            window.OpenCentered();
            var nav = window.NavContainer;
            var map = window.FindControl<MapScreen>("MapContainer");
            var dock = window.FindControl<DockingScreen>("DockContainer");
            var navigation = nav.FindControl<ShuttleNavControl>("NavRadar");
            navigation.SetMatrix(origin, Angle.Zero);
            modes =
            [
                (ShuttleConsoleWindow.ShuttleConsoleMode.Nav, nav, navigation),
                (ShuttleConsoleWindow.ShuttleConsoleMode.Map, map, map.FindControl<ShuttleMapControl>("MapRadar")),
                (ShuttleConsoleWindow.ShuttleConsoleMode.Dock, dock, dock.FindControl<ShuttleDockControl>("DockingControl")),
            ];
        });
        try
        {
            foreach (var size in new[] { new Vector2(1020, 694), new Vector2(500, 650), new Vector2(440, 380) })
            {
                foreach (var (mode, screen, radar) in modes)
                {
                    await Client.WaitPost(() =>
                    {
                        window.SetSize = size;
                        window.SwitchMode(mode);
                    });
                    // После переключения видимости менеджер UI раскладывает новое дерево в очереди кадров.
                    await Pair.RunTicksSync(3);
                    await Client.WaitAssertion(() =>
                    {
                        Assert.That(window.Size, Is.EqualTo(size), $"{mode} / {size}");
                        Assert.That(screen.VisibleInTree, Is.True, $"{mode} / {size}");
                        Assert.That(radar.Width, Is.GreaterThan(120), $"{mode} / {size}");
                        Assert.That(radar.Height, Is.GreaterThan(65), $"{mode} / {size}");
                        var rail = screen.GetChild(1);
                        var plot = screen.GetChild(0);
                        Assert.That(rail.Height, Is.GreaterThan(50), $"{mode} / {size}");
                        Assert.That(rail.Position.X >= plot.Position.X + plot.Width ||
                                    rail.Position.Y >= plot.Position.Y + plot.Height, Is.True, $"{mode} / {size}");

                        if (radar is not ShuttleNavControl navigation)
                            return;
                        var center = navigation.GlobalPixelPosition + (Vector2) navigation.PixelSize / 2f;
                        var point = navigation.GetMouseCoordinates(new ScreenCoordinates(center, navigation.Window!.Id));
                        Assert.That(Vector2.Distance(point.Position, origin.Position), Is.LessThan(0.01f));
                    });
                }
            }
        }
        finally
        {
            await Client.WaitPost(window.Dispose);
        }
    }
}
