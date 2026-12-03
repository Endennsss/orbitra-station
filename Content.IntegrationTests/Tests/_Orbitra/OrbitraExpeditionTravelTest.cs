using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Orbitra.Expeditions;
using Content.Server.Mind;
using Content.Server.Salvage.Expeditions;
using Content.Server.Shuttles.Systems;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.CCVar;
using Content.Shared.Damage.Components;
using Content.Shared.GameTicking;
using Content.Shared.Parallax.Biomes;
using Content.Shared.Shuttles.Components;
using Content.Shared.Trigger.Components.Triggers;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra;

[TestFixture]
public sealed class OrbitraExpeditionTravelTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, Connected = true };

    [Test]
    public async Task IdleFlasherSurvivesSurfaceSleepAndDeletion()
    {
        var map = await Pair.CreateTestMap();
        var maps = SEntMan.System<SharedMapSystem>();
        EntityUid flasher = default;
        TimeSpan pending = default;
        await Server.WaitPost(() => flasher = SEntMan.SpawnAttachedTo("PortableFlasher", map.GridCoords));
        await RunTicksSync(3);
        await Server.WaitPost(() => maps.SetPaused(map.MapId, true));
        await RunTicksSync(4);
        await Server.WaitAssertion(() =>
        {
            maps.SetPaused(map.MapId, false);
            pending = SGameTiming.CurTime + TimeSpan.FromSeconds(1);
            SEntMan.GetComponent<TriggerOnProximityComponent>(flasher).NextVisualUpdate = pending;
            maps.SetPaused(map.MapId, true);
        });
        await RunTicksSync(3);
        await Server.WaitAssertion(() =>
        {
            maps.SetPaused(map.MapId, false);
            Assert.That(SEntMan.GetComponent<TriggerOnProximityComponent>(flasher).NextVisualUpdate, Is.GreaterThan(pending));
        });
        await RunSeconds(1.2f);
        await Server.WaitPost(() => maps.SetPaused(map.MapId, true));
        await RunTicksSync(3);
        await Server.WaitAssertion(() =>
        {
            maps.DeleteMap(map.MapId);
            Assert.That(SEntMan.EntityExists(flasher), Is.False);
        });
    }

    [Test]
    public async Task RepeatedFlightKeepsSurfaceAndCargoAndRechecksObstructions()
    {
        const int seed = 1729;
        var oldDuration = TimeSpan.FromSeconds(3);
        await OverrideCVar(Side.Server, CCVars.SalvageExpeditionDuration, (float) oldDuration.TotalSeconds);
        var home = await Pair.CreateTestMap();
        var maps = SEntMan.System<SharedMapSystem>();
        var moves = SEntMan.System<SharedTransformSystem>();
        var travel = SEntMan.System<OrbitraExpeditionTravelSystem>();
        var shuttles = SEntMan.System<ShuttleSystem>();
        var orbit = new MapCoordinates(100, 50, home.MapId);
        EntityUid station = default, ship = default, cargo = default, person = default;
        EntityUid planet = default, sample = default, obstruction = default, observer = default;
        EntityCoordinates landing = default;
        var firstArrival = TimeSpan.Zero;
        var reason = string.Empty;

        var contact = new OrbitraSurveyContact(1, home.MapId, orbit.Position, "Rigel", seed, "Lava", true);
        bool Request(bool takeoff) => travel.TryTravel(ship, station, contact, takeoff, out reason);

        try
        {
            await Server.WaitAssertion(() =>
            {
                station = SEntMan.Spawn(null, MapCoordinates.Nullspace);
                var grid = maps.CreateGridEntity(home.MapId);
                ship = grid.Owner;
                maps.SetTile(grid, Vector2i.Zero, home.Tile.Tile);
                moves.SetWorldPosition(ship, orbit.Position + new Vector2(8, 0));
                moves.SetWorldRotation(ship, Angle.FromDegrees(30));
                SEntMan.EnsureComponent<OrbitraExpeditionShipComponent>(ship).Station = station;
                Assert.That(shuttles.CanFTL(ship, out _), Is.False);
                cargo = SEntMan.SpawnAttachedTo("Crowbar", new EntityCoordinates(ship, .5f, .5f));
                travel.Prepare(station, seed);
                travel.Prepare(station, seed);
            });

            // Генератор отдаёт управление очереди между этапами. Длительность зависит от загрузки машины.
            var started = false;
            for (var i = 0; i < 80 && !started; i++)
            {
                await RunTicksSync(16);
                await Server.WaitPost(() => started = Request(false));
            }
            Assert.That(started, Is.True, reason);
            await Server.WaitAssertion(() =>
            {
                Assert.That(Request(false), Is.False);
                Assert.That(shuttles.CanFTL(ship, out _), Is.False);
                var planets = SEntMan.AllEntityQueryEnumerator<BiomeComponent>();
                while (planets.MoveNext(out var uid, out var biome))
                {
                    if (biome.Seed == seed)
                        planet = uid;
                }
                Assert.That(planet.Valid, Is.True);
                Assert.That(maps.IsPaused(planet), Is.True);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LandingDuration.TotalSeconds - 1f);
            await Server.WaitAssertion(() => Assert.That(moves.GetMapId(ship), Is.EqualTo(home.MapId)));
            await RunSeconds(1.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(travel.IsOnSurface(ship, station, seed), Is.True);
                Assert.That(SEntMan.GetComponent<OrbitraExpeditionShipComponent>(ship).SurfaceVisit, Is.EqualTo(1));
                firstArrival = SGameTiming.CurTime;
                Assert.That(SEntMan.GetComponent<TransformComponent>(ship).MapUid, Is.EqualTo(planet));
                Assert.That(maps.IsPaused(planet), Is.False);
                var biome = SEntMan.GetComponent<BiomeComponent>(planet);
                Assert.That(biome.Seed, Is.EqualTo(seed));
                Assert.That(biome.MarkerLayers, Is.Not.Empty);
                Assert.That(maps.GetFilledTileCount((planet, SEntMan.GetComponent<MapGridComponent>(planet))),
                    Is.GreaterThan(48 * 48));
                var planets = SEntMan.AllEntityQueryEnumerator<BiomeComponent>();
                var matching = 0;
                while (planets.MoveNext(out var candidate))
                {
                    if (candidate.Seed == seed)
                        matching++;
                }
                Assert.That(matching, Is.EqualTo(1));
                Assert.That(SEntMan.HasComponent<SalvageExpeditionComponent>(planet), Is.False);
                Assert.That(SEntMan.HasComponent<FTLDestinationComponent>(planet), Is.False);
                Assert.That(SEntMan.GetComponent<TransformComponent>(cargo).GridUid, Is.EqualTo(ship));
                Assert.That(shuttles.CanFTL(ship, out _), Is.False);

                Assert.That(moves.GetWorldRotation(ship).Degrees, Is.EqualTo(30).Within(0.01));
                landing = new EntityCoordinates(planet,
                    moves.GetWorldPosition(ship) + moves.GetWorldRotation(ship).RotateVec(new Vector2(.5f)));
                var shore = landing.Offset(new Vector2(6, 0));
                sample = SEntMan.SpawnAttachedTo("Wrench", shore);
                person = SEntMan.SpawnAttachedTo("MobHuman", shore.Offset(Vector2.UnitY));
                SEntMan.EnsureComponent<GodmodeComponent>(person);
                var minds = SEntMan.System<MindSystem>();
                minds.TransferTo(minds.CreateMind(null), person);
                Assert.That(travel.HasPeopleAshore(ship, station, seed), Is.True);
                Assert.That(Request(true), Is.True, reason);

                // После начала манёвра свободный участок орбиты занимает другой грид.
                var blocker = maps.CreateGridEntity(home.MapId);
                obstruction = blocker.Owner;
                maps.SetTile(blocker, Vector2i.Zero, home.Tile.Tile);
                moves.SetWorldPosition(blocker, orbit.Position);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LaunchDuration.TotalSeconds + 0.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(travel.IsOnSurface(ship, station, seed), Is.True);
                Assert.That(SEntMan.EntityExists(obstruction), Is.True);
                SEntMan.DeleteEntity(obstruction);
                Assert.That(Request(true), Is.True, reason);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LaunchDuration.TotalSeconds + 0.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(moves.GetMapId(ship), Is.EqualTo(home.MapId));
                Assert.That(SEntMan.GetComponent<TransformComponent>(cargo).GridUid, Is.EqualTo(ship));
                Assert.That(SEntMan.GetComponent<TransformComponent>(person).MapUid, Is.EqualTo(planet));

                Assert.That(maps.IsPaused(planet), Is.False);
                SEntMan.DeleteEntity(person);
            });
            await RunSeconds(4.5f);
            var views = SEntMan.System<ViewSubscriberSystem>();
            await Server.WaitAssertion(() =>
            {
                Assert.That(maps.IsPaused(planet), Is.True);
                views.AddViewSubscriber(sample, ServerSession!);
            });
            await RunTicksSync(2);
            await Server.WaitAssertion(() =>
            {
                Assert.That(maps.IsPaused(planet), Is.False);
                views.RemoveViewSubscriber(sample, ServerSession!);
            });
            await RunTicksSync(2);
            await Server.WaitAssertion(() =>
            {
                Assert.That(maps.IsPaused(planet), Is.True);
                observer = SEntMan.SpawnAttachedTo("MobObserver", home.GridCoords);
                Server.PlayerMan.SetAttachedEntity(ServerSession!, observer);
                moves.SetCoordinates(observer, landing);
            });
            await RunTicksSync(2);
            await Server.WaitAssertion(() =>
            {
                Assert.That(maps.IsPaused(planet), Is.False);
                moves.SetCoordinates(observer, home.GridCoords);
            });
            await RunTicksSync(2);
            await Server.WaitAssertion(() =>
            {
                Assert.That(maps.IsPaused(planet), Is.True);
                travel.Prepare(station, seed);
                obstruction = SEntMan.SpawnAttachedTo("Crowbar", landing);
                Assert.That(Request(false), Is.False);
                Assert.That(SEntMan.EntityExists(obstruction), Is.True);
                SEntMan.DeleteEntity(obstruction);
                var terrain = SEntMan.GetComponent<MapGridComponent>(planet);
                var ground = maps.GetTileRef(planet, terrain, landing);
                maps.SetTile(planet, terrain, ground.GridIndices, Tile.Empty);
                Assert.That(Request(false), Is.False);
                Assert.That(maps.GetTileRef(planet, terrain, landing).Tile.IsEmpty, Is.True);
                maps.SetTile(planet, terrain, ground.GridIndices, ground.Tile);
                SEntMan.SpawnAttachedTo("MobObserver", landing);
                Assert.That(Request(false), Is.True, reason);
            });
            await RunSeconds((float) OrbitraExpeditionSceneEvent.LandingDuration.TotalSeconds + 0.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SGameTiming.CurTime - firstArrival, Is.GreaterThan(oldDuration));
                Assert.That(maps.IsPaused(planet), Is.False);
                Assert.That(SEntMan.GetComponent<OrbitraExpeditionShipComponent>(ship).SurfaceVisit, Is.EqualTo(2));
                Assert.That(SEntMan.GetComponent<TransformComponent>(ship).MapUid, Is.EqualTo(planet));
                Assert.That(SEntMan.GetComponent<TransformComponent>(sample).MapUid, Is.EqualTo(planet));
            });
        }
        finally
        {
            await Server.WaitPost(() => SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        }
    }
}
