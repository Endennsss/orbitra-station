using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._Orbitra.Expeditions;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Shuttles;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared._Orbitra.Lavaland;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Roles;
using Content.Shared.Spawners.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra.Lavaland;

[TestFixture, NonParallelizable]
public sealed class OrbitraLavalandDockTest
{
    private static readonly ProtoId<JobPrototype> Salvager = "SalvageSpecialist";
    private IEntityManager _entities = default!;
    private IPrototypeManager _prototypes = default!;

    [Test]
    public async Task EveryRotationMapCanReceiveTheExpeditionShuttle()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        _entities = server.EntMan;
        _prototypes = server.ProtoMan;
        var errors = new List<string>();
        var loader = _entities.System<MapLoaderSystem>();
        var docks = _entities.System<DockingSystem>();
        var maps = _entities.System<SharedMapSystem>();
        ProtoId<GameMapPoolPrototype> defaultPool = "DefaultMapPool";
        ProtoId<GameMapPrototype> dev = "Dev";
        var pool = _prototypes.Index(defaultPool);
        foreach (var id in pool.Maps.Append(dev))
        {
            var station = _prototypes.Index(id);
            var path = station.MapPath;
            TestContext.Out.WriteLine(path);
            try
            {
                await server.WaitAssertion(() =>
                {
                    Assert.That(loader.TryLoadMap(path, out var map, out var grids), Is.True, path.ToString());
                    try
                    {
                        var dock = grids!.SelectMany(g => docks.GetDocks(g.Owner))
                            .Single(d => _entities.TryGetComponent<OrbitraExpeditionBerthComponent>(d, out var berthComp) && !berthComp.Fallback);
                        var dockTransform = _entities.GetComponent<TransformComponent>(dock);
                        var grid = dockTransform.GridUid!.Value;
                        if (id == dev)
                            DockExpedition(grid);
                        else
                        {
                            maps.CreateMap(out var staging);
                            try
                            {
                                CheckCargoBerths(station, staging, grid);
                            }
                            finally
                            {
                                maps.DeleteMap(staging);
                            }
                        }

                        var terminals = _entities.AllEntityQueryEnumerator<OrbitraLavalandTerminalComponent, TransformComponent>();
                        Vector2i? terminalTile = null;
                        while (terminals.MoveNext(out var terminal, out var transform))
                        {
                            if (terminal.Side != LavalandSide.Station || transform.GridUid != grid)
                                continue;

                            Assert.That(terminalTile, Is.Null, $"На {path} несколько терминалов экспедиции.");
                            terminalTile = transform.LocalPosition.Floored();
                        }

                        var entrance = dockTransform.LocalPosition.Floored()
                            + dockTransform.LocalRotation.RotateDir(Direction.North).ToIntVec();
                        CheckBoardingRoute(grid, entrance, terminalTile, id == dev, path);
                    }
                    finally
                    {
                        maps.DeleteMap(map!.Value.Comp.MapId);
                    }
                });
            }
            catch (Exception e)
            {
                TestContext.Out.WriteLine(e);
                errors.Add($"{path} — {e.Message}");
            }
        }

        await pair.CleanReturnAsync();
        Assert.That(errors, Is.Empty);
    }

    private void DockExpedition(EntityUid grid)
    {
        var station = _entities.SpawnAttachedTo(null, new EntityCoordinates(grid, Vector2.Zero));
        var system = _entities.System<OrbitraExpeditionBerthSystem>();
        Assert.That(system.TryInitializeStation(station, grid), Is.True);
        var survey = _entities.GetComponent<OrbitraSurveyStationComponent>(station);
        Assert.That(_entities.GetComponent<OrbitraExpeditionShipComponent>(survey.Ship).Station, Is.EqualTo(station));
        var docks = _entities.System<DockingSystem>();
        var port = docks.GetDocks(survey.Ship).Single(p => p.Comp.Docked);
        var berth = docks.GetDocks(grid).Single(d => _entities.TryGetComponent<OrbitraExpeditionBerthComponent>(d, out var berthComp) && !berthComp.Fallback);
        Assert.That(port.Comp.DockedWith, Is.EqualTo(berth.Owner));
        Assert.That(berth.Comp.DockedWith, Is.EqualTo(port.Owner));
        Assert.That(system.TryInitializeStation(station, grid), Is.True);
        Assert.That(survey.Ship, Is.EqualTo(_entities.GetComponent<TransformComponent>(port).GridUid));

        var consoles = new HashSet<Entity<OrbitraExpeditionConsoleComponent>>();
        _entities.System<EntityLookupSystem>().GetChildEntities(survey.Ship, consoles);
        Assert.That(consoles, Has.Count.EqualTo(1));
    }

    private void CheckCargoBerths(GameMapPrototype station, MapId staging, EntityUid grid)
    {
        var config = station.Stations.Values.Single();
        var path = config.StationComponentOverrides.TryGetComponent("StationCargoShuttle", out var component)
            ? ((StationCargoShuttleComponent) component).Path
            : new ResPath("/Maps/Shuttles/cargo.yml");
        var loader = _entities.System<MapLoaderSystem>();
        var docks = _entities.System<DockingSystem>();
        var shuttles = _entities.System<ShuttleSystem>();
        Assert.That(loader.TryLoadGrid(staging, path, out var cargo), Is.True, path.ToString());
        var ship = cargo!.Value.Owner;
        var transform = _entities.GetComponent<TransformComponent>(ship);
        var stagingPosition = transform.Coordinates;
        var stagingRotation = transform.LocalRotation;
        var ports = docks.GetDocks(grid).Where(port =>
            _entities.GetComponent<MetaDataComponent>(port).EntityPrototype?.ID == "AirlockExternalGlassShuttleCargo");
        var positions = ports.SelectMany(port => docks.GetDocks(ship).Select(shipPort =>
                docks.GetDockingConfig(ship, grid, shipPort, shipPort.Comp, port, port.Comp)))
            .OfType<DockingConfig>()
            .DistinctBy(candidate => (candidate.Coordinates, candidate.Angle))
            .ToArray();
        Assert.That(positions, Is.Not.Empty, $"На {station.ID} потерян штатный грузовой причал.");

        // На Box грузовой и экспедиционный шаттлы пользуются одним пространством по очереди.
        var sharedApproach = station.ID == "OrbitraBox";
        if (!sharedApproach)
            DockExpedition(grid);

        foreach (var position in positions)
        {
            var (mobile, target, mobileDock, targetDock) = position.Docks.Single();
            var available = docks.GetDockingConfig(ship, grid, mobile, mobileDock, target, targetDock);
            Assert.That(available, Is.Not.Null,
                $"На {station.ID} экспедиционный борт перекрыл грузовой причал {target} в {position.Coordinates.Position} (порт {mobile} корабля на {transform.MapID}).");
            shuttles.FTLDock((ship, transform), available!);
            Assert.That(mobileDock.DockedWith, Is.EqualTo(target));
            docks.Undock((mobile, mobileDock));
            _entities.System<SharedTransformSystem>().SetCoordinates(ship, transform, stagingPosition, stagingRotation);
        }

        if (sharedApproach)
            DockExpedition(grid);
    }

    private static readonly Vector2i[] Steps = [new(0, 1), new(1, 0), new(0, -1), new(-1, 0)];

    private void CheckBoardingRoute(EntityUid grid, Vector2i entrance, Vector2i? terminal, bool dev, ResPath path)
    {
        var targets = new HashSet<Vector2i>();
        if (dev)
        {
            var consoles = _entities.AllEntityQueryEnumerator<CargoOrderConsoleComponent, TransformComponent>();
            while (consoles.MoveNext(out _, out var transform))
            {
                if (transform.GridUid == grid)
                    targets.UnionWith(Steps.Select(step => transform.LocalPosition.Floored() + step));
            }
        }
        else
        {
            var spawns = _entities.AllEntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
            while (spawns.MoveNext(out var spawn, out var transform))
            {
                if (transform.GridUid == grid && spawn.Job == Salvager)
                    targets.Add(transform.LocalPosition.Floored());
            }
        }

        var mapGrid = _entities.GetComponent<MapGridComponent>(grid);
        var atmos = _entities.System<AtmosphereSystem>();
        var map = _entities.GetComponent<TransformComponent>(grid).MapUid;
        var maps = _entities.System<SharedMapSystem>();
        var exteriorEntrance = _entities.System<TurfSystem>().IsSpace(maps.GetTileRef(grid, mapGrid, entrance));
        var access = _entities.System<AccessReaderSystem>();
        var tags = _prototypes.Index(Salvager).Access.ToArray();
        var visited = new HashSet<Vector2>();
        var queue = new Queue<(Vector2 From, Vector2 To)>();
        var start = (Vector2) entrance + new Vector2(0.5f);
        queue.Enqueue((start, start));
        var canUseTerminal = terminal == null;
        var canReachCargo = false;
        while (queue.TryDequeue(out var move))
        {
            var tile = move.To.Floored();
            if (visited.Contains(move.To) || tile == terminal)
                continue;

            var floor = maps.GetTileRef(grid, mapGrid, tile);
            if (floor.Tile.IsEmpty)
                continue;

            var sweep = new Box2(Vector2.Min(move.From, move.To), Vector2.Max(move.From, move.To)).Enlarged(0.35f);
            if (Obstructed(sweep, tile, out var door))
                continue;

            // С открытого причала утилизатор идёт в скафандре до герметичного карго.
            var pressurized = atmos.GetTileMixture(grid, map, tile)?.Pressure > 60f;
            if (!exteriorEntrance && !door && !pressurized)
                continue;

            visited.Add(move.To);
            canUseTerminal = canUseTerminal || Steps.Any(delta => tile + delta == terminal);
            canReachCargo |= pressurized && targets.Contains(tile);
            if (canUseTerminal && canReachCargo)
                return;

            // Полшага позволяет огибать перила по свободной половине настила.
            foreach (var delta in Steps)
                queue.Enqueue((move.To, move.To + (Vector2) delta * 0.5f));
        }

        Assert.That(canReachCargo, Is.True, $"На {path} от {entrance} нет прохода к карго.");
        Assert.That(canUseTerminal, Is.True, $"На {path} от {entrance} нет прохода к терминалу {terminal}.");

        bool Obstructed(Box2 sweep, Vector2i destination, out bool hasDoor)
        {
            hasDoor = false;
            foreach (var uid in maps.GetLocalAnchoredEntities(grid, mapGrid, sweep))
            {
                if (_entities.TryGetComponent<DoorComponent>(uid, out var door))
                {
                    if (door.State != DoorState.Open && _entities.TryGetComponent<AccessReaderComponent>(uid, out var reader)
                        && !access.IsAllowed(tags, [], uid, reader))
                    {
                        return true;
                    }

                    hasDoor |= _entities.GetComponent<TransformComponent>(uid).LocalPosition.Floored() == destination;
                    continue;
                }

                if (!_entities.TryGetComponent<PhysicsComponent>(uid, out var body) || !body.CanCollide
                    || !_entities.TryGetComponent<FixturesComponent>(uid, out var fixtures))
                    continue;

                var transform = _entities.GetComponent<TransformComponent>(uid);
                var pose = new Transform(transform.LocalPosition, transform.LocalRotation);
                foreach (var fixture in fixtures.Fixtures.Values)
                {
                    if (fixture.Hard && (fixture.CollisionLayer & (int) CollisionGroup.MobMask) != 0
                        && fixture.Shape.ComputeAABB(pose, 0).Intersects(sweep))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
