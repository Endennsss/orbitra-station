#nullable enable
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Orbitra.Expeditions;
using Content.Server._Orbitra.Lavaland;
using Content.Server.Shuttles.Systems;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.GameTicking;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra.Expeditions;

[TestFixture]
public sealed class OrbitraExpeditionLavalandTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    [Test]
    public async Task MedicalAndSalvageShuttlesCanShareAPlanetAndReturnIndependently()
    {
        var home = await Pair.CreateTestMap();
        var surveys = SEntMan.System<OrbitraExpeditionSurveySystem>();
        var moves = SEntMan.System<SharedTransformSystem>();
        var shuttles = SEntMan.System<ShuttleSystem>();
        var loader = SEntMan.System<MapLoaderSystem>();
        EntityUid station = default, zevs = default, chisel = default;
        OrbitraSurveyContact planet = default!;

        void Request(EntityUid ship, OrbitraSurveyAction action)
        {
            var message = new OrbitraSurveyMessage(planet.Id, planet.Seed, action);
            Assert.That(surveys.TryResolveContact(ship, message, out var owner, out var found), Is.True);
            Assert.That(owner, Is.EqualTo(station));
            Assert.That(surveys.Act(ship, owner, found!, action), Is.Null);
        }

        try
        {
            await Server.WaitAssertion(() =>
            {
                Assert.That(loader.TryLoadGrid(home.MapId, new ResPath("/Maps/_Orbitra/Expeditions/expedition.yml"), out var salvage), Is.True);
                Assert.That(loader.TryLoadGrid(home.MapId, new ResPath("/Maps/_Orbitra/Shuttles/zevs.yml"), out var medical), Is.True);
                chisel = salvage!.Value.Owner;
                zevs = medical!.Value.Owner;
                station = SEntMan.Spawn();
                var journal = SEntMan.GetComponent<OrbitraExpeditionShipComponent>(chisel);
                journal.Station = station;
                surveys.RegisterStation(station, home.Grid, chisel);
                planet = journal.Contacts.Single();
                moves.SetWorldPosition(chisel, planet.Position + new Vector2(30, 0));
                moves.SetWorldPosition(zevs, planet.Position - new Vector2(30, 0));
                Assert.That(SEntMan.HasComponent<OrbitraExpeditionShipComponent>(zevs), Is.False);
                Assert.That(shuttles.CanFTL(zevs, out _), Is.True);
                Assert.That(surveys.TryResolveContact(zevs, new(planet.Id, 123, OrbitraSurveyAction.Land), out _, out _), Is.False);
                Request(chisel, OrbitraSurveyAction.Land);
                Request(zevs, OrbitraSurveyAction.Land);
                Assert.That(shuttles.CanFTL(zevs, out _), Is.False);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LandingDuration.TotalSeconds + 0.3f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(moves.GetMapId(zevs), Is.Not.EqualTo(home.MapId));
                Assert.That(moves.GetMapId(zevs), Is.EqualTo(moves.GetMapId(chisel)));
                Assert.That(Vector2.Distance(moves.GetWorldPosition(zevs), moves.GetWorldPosition(chisel)), Is.GreaterThan(8f));
                var hull = SEntMan.GetComponent<OrbitraExpeditionShipComponent>(zevs);
                Assert.That(hull.Visiting, Is.True);
                Assert.That(hull.SurfaceContact, Is.EqualTo(planet));
                Assert.That(shuttles.CanFTL(zevs, out _), Is.False);
                Assert.That(surveys.TryResolveContact(zevs, new(planet.Id, planet.Seed, OrbitraSurveyAction.Land), out _, out _), Is.False);
                Assert.That(surveys.TryResolveContact(zevs, new(1, 123, OrbitraSurveyAction.TakeOff), out _, out _), Is.False);
                Request(zevs, OrbitraSurveyAction.TakeOff);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LaunchDuration.TotalSeconds + 0.3f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(moves.GetMapId(zevs), Is.EqualTo(home.MapId));
                Assert.That(moves.GetMapId(chisel), Is.Not.EqualTo(home.MapId));
                Assert.That(SEntMan.GetComponent<OrbitraExpeditionShipComponent>(zevs).SurfaceContact, Is.Null);
                Assert.That(shuttles.CanFTL(zevs, out _), Is.True);
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        }
    }

    [Test]
    public async Task KnownOrbitReturnsToTheSameMiningOutpostWithTheSameShuttle()
    {
        var home = await Pair.CreateTestMap();
        var surveys = SEntMan.System<OrbitraExpeditionSurveySystem>();
        var mining = SEntMan.System<OrbitraLavalandFerrySystem>();
        var moves = SEntMan.System<SharedTransformSystem>();
        EntityUid station = default, ship = default, planet = default, cargo = default;
        OrbitraSurveyContact lavaland = default!;
        OrbitraExpeditionShipComponent hull = default!;
        string? Order(OrbitraSurveyAction action) => surveys.Act(ship, station, lavaland, action);

        try
        {
            await Server.WaitAssertion(() =>
            {
                var loader = SEntMan.System<MapLoaderSystem>();
                Assert.That(loader.TryLoadGrid(home.MapId, new ResPath("/Maps/_Orbitra/Expeditions/expedition.yml"), out var loaded), Is.True);
                ship = loaded!.Value.Owner;
                station = SEntMan.Spawn();
                hull = SEntMan.GetComponent<OrbitraExpeditionShipComponent>(ship);
                hull.Station = station;
                surveys.RegisterStation(station, home.Grid, ship);
                lavaland = hull.Contacts.Single();
                Assert.That(lavaland.Id, Is.EqualTo(OrbitraSurveyContact.LavalandId));
                Assert.That(Order(OrbitraSurveyAction.Land), Is.Not.Null);
                Assert.That(mining.TryGetLandingSurface(station, out _, out _), Is.False);
                moves.SetWorldPosition(ship, lavaland.Position);
                moves.SetWorldRotation(ship, Angle.FromDegrees(37));
                cargo = SEntMan.SpawnAttachedTo("Crowbar", new EntityCoordinates(ship, Vector2.One * 0.5f));
                Assert.That(Order(OrbitraSurveyAction.Land), Is.Null);
                Assert.That(Order(OrbitraSurveyAction.Land), Is.Not.Null);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LandingDuration.TotalSeconds + 0.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(mining.TryGetLandingSurface(station, out planet, out var pad), Is.True);
                Assert.That(SEntMan.GetComponent<TransformComponent>(ship).MapUid, Is.EqualTo(planet));
                Assert.That(hull.SurfaceSeed, Is.EqualTo(lavaland.Seed));
                Assert.That(SEntMan.GetComponent<TransformComponent>(cargo).GridUid, Is.EqualTo(ship));
                var secondStation = SEntMan.Spawn();
                var secondShip = SEntMan.SpawnAttachedTo(null, home.GridCoords);
                SEntMan.EnsureComponent<OrbitraExpeditionShipComponent>(secondShip).Station = secondStation;
                surveys.RegisterStation(secondStation, home.Grid, secondShip);
                Assert.That(mining.TryGetLandingSurface(secondStation, out var samePlanet, out _, create: true), Is.True);
                Assert.That(samePlanet, Is.EqualTo(planet));
                moves.SetCoordinates(cargo, new EntityCoordinates(planet, pad.TopRight + Vector2.One));
                Assert.That(Order(OrbitraSurveyAction.TakeOff), Is.Null);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LaunchDuration.TotalSeconds + 0.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(moves.GetMapId(ship), Is.EqualTo(home.MapId));
                Assert.That(hull.SurfaceSeed, Is.Null);
                Assert.That(moves.GetMapId(cargo), Is.Not.EqualTo(home.MapId));
                Assert.That(Order(OrbitraSurveyAction.Land), Is.Null);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LandingDuration.TotalSeconds + 0.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SEntMan.GetComponent<TransformComponent>(ship).MapUid, Is.EqualTo(planet));
                Assert.That(SEntMan.GetComponent<TransformComponent>(cargo).MapUid, Is.EqualTo(planet));
                Assert.That(hull.SurfaceVisit, Is.EqualTo(2));
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        }
        await RunTicksSync(3);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(planet), Is.False));
    }
}
