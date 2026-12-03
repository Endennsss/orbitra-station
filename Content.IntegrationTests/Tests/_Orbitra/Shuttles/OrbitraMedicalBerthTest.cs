using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Orbitra.Shuttles;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Power.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station;
using Content.Shared.Station.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra.Shuttles;

public sealed class OrbitraMedicalBerthTest : GameTest
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task StationReceivesOneOperableShuttle(bool obstructed)
    {
        var home = await Pair.CreateTestMap();
        var maps = Server.System<SharedMapSystem>();
        var berths = Server.System<OrbitraMedicalBerthSystem>();
        var docking = Server.System<DockingSystem>();
        EntityUid station = default, ship = default, helm = default;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var berth = SEntMan.SpawnAttachedTo("OrbitraMedicalStationDock", new EntityCoordinates(home.Grid, 0.5f, 0.5f));
                var obstacle = new Vector2i(0, -1);
                if (obstructed)
                    maps.SetTile(home.Grid, obstacle, home.Tile.Tile);

                var mapCount = maps.GetAllMapIds().Count;
                var config = new StationConfig { StationPrototype = "TestStation", StationComponentOverrides = new() };
                station = Server.System<ServerStationSystem>().InitializeNewStation(config, [home.Grid.Owner]);
                var data = SComp<StationDataComponent>(station);
                var dock = SComp<DockingComponent>(berth);
                if (obstructed)
                {
                    Assert.That(data.Grids, Is.EquivalentTo(new[] { home.Grid.Owner }));
                    Assert.That(dock.Docked, Is.False);
                    Assert.That(maps.GetAllMapIds().Count, Is.EqualTo(mapCount));
                    maps.SetTile(home.Grid, obstacle, Tile.Empty);
                    Assert.That(berths.TryInitializeStation((station, data)), Is.True);
                }

                ship = data.Grids.Single(grid => SEntMan.HasComponent<OrbitraMedicalShuttleComponent>(grid));
                Assert.That(SComp<MetaDataComponent>(ship).EntityName, Is.EqualTo("MED - Зевс"));
                var port = docking.GetDocks(ship).Single();
                Assert.That(port.Comp.DockedWith, Is.EqualTo(berth));
                Assert.That(dock.DockedWith, Is.EqualTo(port.Owner));
                Assert.That(dock.DockJoint, Is.Not.Null);
                Assert.That(Server.System<AccessReaderSystem>().IsAllowed(["Medical"], [], berth, SComp<AccessReaderComponent>(berth)), Is.True);
                var consoles = new HashSet<Entity<ShuttleConsoleComponent>>();
                Server.System<EntityLookupSystem>().GetChildEntities(ship, consoles);
                helm = consoles.Single().Owner;

                docking.Undock(port);
                Server.System<SharedTransformSystem>().SetWorldPosition(ship, new Vector2(100, 100));
                var returnConfig = docking.GetDockingConfig(ship, home.Grid, port, port.Comp, berth, dock);
                Assert.That(returnConfig, Is.Not.Null);
                Assert.That(docking.GetDockingConfig(ship, home.Grid), Is.Null);
                Assert.That(docking.GetDockingConfigAt(ship, home.Grid, returnConfig!.Coordinates, returnConfig.Angle), Is.Null);
                Assert.That(berths.TryInitializeStation((station, data)), Is.True);
                Assert.That(data.Grids, Is.EquivalentTo(new[] { home.Grid.Owner, ship }));
                Assert.That(dock.Docked, Is.False);
            });

            await Pair.RunSeconds(5);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SComp<ApcPowerReceiverComponent>(helm).Powered, Is.True);
                var shuttle = SComp<ShuttleComponent>(ship);
                Assert.That(shuttle.AngularThrust, Is.Positive);
                Assert.That(shuttle.LinearThrust, Is.All.GreaterThan(0f));
                var air = Server.System<AtmosphereSystem>().GetTileMixture(helm);
                Assert.That(air?.Pressure, Is.GreaterThan(80f));
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.DeleteEntity(station));
        }
    }
}
