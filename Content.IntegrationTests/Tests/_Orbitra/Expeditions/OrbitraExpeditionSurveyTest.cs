using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Orbitra.Expeditions;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.GameTicking;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Orbitra.Expeditions;

[TestFixture]
public sealed class OrbitraExpeditionSurveyTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    [Test]
    public async Task ScheduleChartsNearbyPlanetsInJournalAndSky()
    {
        var map = await Pair.CreateTestMap();
        EntityUid station = default, ship = default;
        try
        {
            await Server.WaitAssertion(() =>
            {
                var cfg = Server.Resolve<IConfigurationManager>();
                var clock = Server.Resolve<IGameTiming>();
                cfg.SetCVar(OrbitraExpeditionCVars.Chance, 0f);
                cfg.SetCVar(OrbitraExpeditionCVars.Limit, 2);
                var maps = SEntMan.System<SharedMapSystem>();
                var moves = SEntMan.System<SharedTransformSystem>();
                var home = maps.CreateGridEntity(map.MapId);
                var tile = new Vector2i(700, -330);
                maps.SetTile(home, tile, map.Tile.Tile);
                moves.SetWorldPosition(home, new Vector2(1300, 1700));
                moves.SetWorldRotation(home, Angle.FromDegrees(75));
                var bounds = moves.GetWorldMatrix(home).TransformBox(home.Comp.LocalAABB);
                station = SEntMan.Spawn(null, MapCoordinates.Nullspace);
                ship = SEntMan.SpawnAttachedTo(null, new EntityCoordinates(home, tile + new Vector2(.5f)));
                var hull = SEntMan.EnsureComponent<OrbitraExpeditionShipComponent>(ship);
                hull.Station = station;
                var system = SEntMan.System<OrbitraExpeditionSurveySystem>();
                system.RegisterStation(station, home, ship);
                var state = SEntMan.GetComponent<OrbitraSurveyStationComponent>(station);

                var lavaland = hull.Contacts.Single();
                Assert.That(lavaland.Id, Is.EqualTo(OrbitraSurveyContact.LavalandId));
                Assert.That(Vector2.Distance(bounds.ClosestPoint(lavaland.Position), lavaland.Position), Is.InRange(299f, 381f));
                Assert.That(lavaland.Biome, Is.EqualTo("Lava"));
                Assert.That(lavaland.HasAir, Is.True);
                var sky = SEntMan.GetComponent<OrbitraExpeditionSkyComponent>(map.MapUid);
                Assert.That(sky.Planets.Single(), Is.EqualTo(lavaland));
                system.RegisterStation(station, home, ship);
                Assert.That(hull.Contacts.Single(), Is.EqualTo(lavaland));
                system.CheckSchedule((station, state));
                Assert.That(state.NextCheck - clock.CurTime, Is.InRange(TimeSpan.FromMinutes(12), TimeSpan.FromMinutes(18)));
                state.NextCheck = clock.CurTime;
                system.CheckSchedule((station, state));
                Assert.That(hull.Contacts.Single(), Is.EqualTo(lavaland));
                Assert.That(state.NextCheck - clock.CurTime, Is.InRange(TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(25)));

                cfg.SetCVar(OrbitraExpeditionCVars.Chance, 1f);
                for (var i = 0; i < 4; i++)
                {
                    state.NextCheck = clock.CurTime;
                    system.CheckSchedule((station, state));
                }
                Assert.That(hull.Contacts, Has.Count.EqualTo(3));
                Assert.That(sky.Planets, Is.EqualTo(hull.Contacts));
                Assert.That(hull.Contacts.Select(p => p.Id), Is.EqualTo(new[] { 0, 1, 2 }));
                Assert.That(hull.Contacts.Select(p => p.Seed), Is.Unique);
                foreach (var planet in hull.Contacts)
                {
                    Assert.That(planet.Name, Is.Not.Empty);
                    Assert.That(planet.Biome, Is.Not.Empty);
                    Assert.That(planet.Map, Is.EqualTo(map.MapId));
                    Assert.That(planet.Position, Is.EqualTo(planet.Position.Rounded()));
                    var hullPoint = Vector2.Clamp(planet.Position, bounds.BottomLeft, bounds.TopRight);
                    Assert.That(Vector2.Distance(planet.Position, hullPoint), Is.InRange(299f, 541f));
                    foreach (var other in hull.Contacts.Where(p => p.Id < planet.Id))
                    {
                        Assert.That(Vector2.Distance(planet.Position, other.Position),
                            Is.GreaterThan(2 * OrbitraSurveyNavigation.LandingRadius));
                    }
                }
                cfg.SetCVar(OrbitraExpeditionCVars.Limit, 3);
                hull.Station = null;
                Assert.That(system.TryChartPlanet((station, state)), Is.False);
                Assert.That(hull.Contacts, Has.Count.EqualTo(3));
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        }
        await Pair.RunTicksSync(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<OrbitraSurveyStationComponent>(station), Is.False);
            Assert.That(SEntMan.HasComponent<OrbitraExpeditionSkyComponent>(map.MapUid), Is.False);
            Assert.That(SEntMan.GetComponent<OrbitraExpeditionShipComponent>(ship).Contacts, Is.Empty);
        });
    }

    [Test]
    public async Task ObstructedOrbitsStayOffChartUntilSpaceClears()
    {
        var map = await Pair.CreateTestMap();
        var maps = SEntMan.System<SharedMapSystem>();
        var survey = SEntMan.System<OrbitraExpeditionSurveySystem>();
        try
        {
            await Server.WaitAssertion(() =>
            {
                var station = SEntMan.Spawn();
                var ship = SEntMan.SpawnAttachedTo(null, map.GridCoords);
                var hull = SEntMan.EnsureComponent<OrbitraExpeditionShipComponent>(ship);
                hull.Station = station;

                var blockers = new List<EntityUid>();
                var moves = SEntMan.System<SharedTransformSystem>();
                for (var x = -600; x <= 600; x += 200)
                {
                    for (var y = -600; y <= 600; y += 200)
                    {
                        var obstacle = maps.CreateGridEntity(map.MapId);
                        maps.SetTile(obstacle, Vector2i.Zero, map.Tile.Tile);
                        moves.SetWorldPosition(obstacle, new Vector2(x, y));
                        blockers.Add(obstacle);
                    }
                }

                survey.RegisterStation(station, map.Grid, ship);
                var state = SEntMan.GetComponent<OrbitraSurveyStationComponent>(station);
                var sky = SEntMan.GetComponent<OrbitraExpeditionSkyComponent>(map.MapUid);
                Assert.That(hull.Contacts, Is.Empty);
                Assert.That(survey.TryChartPlanet((station, state)), Is.False);
                Assert.That(sky.Planets, Is.Empty);

                foreach (var obstacle in blockers)
                    SEntMan.DeleteEntity(obstacle);
                state.NextLavalandCheck = SGameTiming.CurTime;
                survey.CheckSchedule((station, state));
                Assert.That(hull.Contacts.Single().Id, Is.EqualTo(OrbitraSurveyContact.LavalandId));
                Assert.That(survey.TryChartPlanet((station, state)), Is.True);
                Assert.That(sky.Planets, Is.EqualTo(hull.Contacts));
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        }
    }
}
