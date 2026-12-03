using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.Shuttles.UI;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Systems;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra.Shuttles;

public sealed class OrbitraSectorLandingUiTest : GameTest
{
    [Test]
    public async Task OrdinaryHelmSelectsExactMarkerBeforeLandingAndConfirmsCurrentVisit()
    {
        ShuttleConsoleWindow window = null!;
        ShuttleMapControl radar = null!;
        Button command = null!;
        Button plotFtl = null!;
        EntityUid orbit = default, surface = default, ship = default;
        MapId orbitId = default, surfaceId = default;
        OrbitraSurveyContact planet = null!;
        var orders = new List<OrbitraSurveyMessage>();
        var jumps = 0;
        await Client.WaitPost(() =>
        {
            var maps = Client.System<SharedMapSystem>();
            orbit = maps.CreateMap(out orbitId);
            surface = maps.CreateMap(out surfaceId);
            var grid = maps.CreateGridEntity(orbit);
            maps.SetTile(grid, Vector2i.Zero, new Tile(1));
            ship = grid.Owner;
            planet = new OrbitraSurveyContact(1, orbitId, Vector2.Zero, "A", 10, "", false);
            var sky = CEntMan.EnsureComponent<OrbitraExpeditionSkyComponent>(orbit);
            sky.Planets.Add(planet with { Position = new Vector2(70, 0), Seed = 20 });
            sky.Planets.Add(planet);
            CEntMan.EnsureComponent<OrbitraExpeditionSkyComponent>(surface).Planets.Add(planet with { Map = surfaceId });

            window = new ShuttleConsoleWindow();
            window.OpenCentered();
            var map = window.MapContainer;
            radar = map.FindControl<ShuttleMapControl>("MapRadar");
            plotFtl = map.FindControl<Button>("MapFTLButton");
            command = map.Survey.FindControl<Button>("Command");
            map.Survey.Requested += orders.Add;
            map.RequestFTL += (_, _) => jumps++;
            map.SetShuttle(ship);
            map.UpdateState(new ShuttleMapInterfaceState(FTLState.Available, default, [], []));
            window.SwitchMode(ShuttleConsoleWindow.ShuttleConsoleMode.Map);
            map.SetMap(orbitId, planet.Position);
        });
        try
        {
            await Pair.RunTicksSync(3);
            var center = (Vector2) radar.PixelSize / 2f;
            Assert.That(command.VisibleInTree, Is.False);
            await Press(radar, BoundKeyState.Down, center + new Vector2(25, 0));
            await Press(radar, BoundKeyState.Up, center);
            Assert.That(radar.SelectedPlanet, Is.Null);

            // Край диска планеты тоже выбирает её, даже если центр не был нажат.
            await Click(radar, center - new Vector2(12f * radar.UIScale, 0));
            Assert.That(radar.SelectedPlanet, Is.EqualTo(planet));
            Assert.That(command.Disabled, Is.False);
            Assert.That(orders, Is.Empty);
            await Click(command);
            Assert.That(orders.Single().Seed, Is.EqualTo(planet.Seed));
            Assert.That(orders.Single().Action, Is.EqualTo(OrbitraSurveyAction.Land));

            await Click(plotFtl);
            await Click(radar, center);
            Assert.That(jumps, Is.EqualTo(1));
            Assert.That(radar.SelectedPlanet, Is.Null);
            Assert.That(orders, Has.Count.EqualTo(1));
            await Click(plotFtl);

            await Client.WaitPost(() => window.MapContainer.SetMap(surfaceId, Vector2.Zero));
            await Click(radar, center);
            Assert.That(radar.SelectedPlanet?.Map, Is.EqualTo(surfaceId));
            Assert.That(command.Disabled, Is.True);

            await Client.WaitPost(() =>
            {
                window.MapContainer.SetMap(orbitId, Vector2.Zero);
                var hull = CEntMan.EnsureComponent<OrbitraExpeditionShipComponent>(ship);
                hull.Visiting = true;
                hull.SurfaceContact = planet;
                hull.SurfaceSeed = planet.Seed;
                hull.SurfaceVisit = 3;
                Client.System<SharedTransformSystem>().SetCoordinates(ship, new EntityCoordinates(surface, Vector2.Zero));
                Frame();
            });
            Assert.That(radar.ViewingMap, Is.EqualTo(surfaceId));
            Assert.That(plotFtl.Disabled, Is.True);
            await Click(command);
            Assert.That(orders[^1].Action, Is.EqualTo(OrbitraSurveyAction.TakeOff));
            Assert.That(orders[^1].ConfirmedVisit, Is.Null);
            await Client.WaitPost(() => window.MapContainer.Survey.ShowWarning(new OrbitraSurveyAshoreMessage(1, 20, 3)));
            await Click(command);
            Assert.That(orders[^1].ConfirmedVisit, Is.Null);
            await Client.WaitPost(() => window.MapContainer.Survey.ShowWarning(new OrbitraSurveyAshoreMessage(1, planet.Seed, 3)));
            await Click(command);
            Assert.That(orders[^1].ConfirmedVisit, Is.EqualTo(3));

            await Client.WaitPost(() =>
            {
                var hull = CEntMan.GetComponent<OrbitraExpeditionShipComponent>(ship);
                hull.SurfaceSeed = null;
                hull.SurfaceContact = null;
                Client.System<SharedTransformSystem>().SetCoordinates(ship, new EntityCoordinates(orbit, Vector2.Zero));
                Frame();
            });
            Assert.That(radar.ViewingMap, Is.EqualTo(orbitId));
            Assert.That(plotFtl.Disabled, Is.False);
            Assert.That(command.VisibleInTree, Is.False);
        }
        finally
        {
            await Client.WaitPost(() =>
            {
                window.Dispose();
                CEntMan.DeleteEntity(orbit);
                CEntMan.DeleteEntity(surface);
            });
        }
    }

    private void Frame() => OrbitraWindowLifecycleTest.Frame(Client.Resolve<IUserInterfaceManager>(), 0.3f);

    private async Task Click(Control control, Vector2? local = null)
    {
        var point = local ?? (Vector2) control.PixelSize / 2f;
        await Press(control, BoundKeyState.Down, point);
        await Press(control, BoundKeyState.Up, point);
    }

    private Task Press(Control control, BoundKeyState state, Vector2 point)
    {
        var screen = new ScreenCoordinates(control.GlobalPixelPosition + point, control.Window!.Id);
        return Client.DoGuiEvent(control, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick, state,
            screen, false, point / control.UIScale, point));
    }
}
