using System.Numerics;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Parallax;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Audio.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Orbitra.Expeditions;

/// <summary>Перевозит существующий грид между орбитой станции и постоянной поверхностью сигнала.</summary>
public sealed partial class OrbitraExpeditionTravelSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ILocalizationManager _loc = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<EntityUid, Transfer> _transfers = new();
    private sealed record Transfer(EntityUid Station, OrbitraSurveyContact Planet, bool Takeoff, TimeSpan End, bool PeopleAshore)
    {
        public EntityUid? TargetMap;
        public Vector2? Center;
        public Box2 Bounds;
    }

    public override void Initialize()
    {
        base.Initialize();
        InitializeSurfaceActivity();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundCleanup);
        SubscribeLocalEvent<ConsoleFTLAttemptEvent>(OnConsoleFTL);
    }

    /// <summary>Проверяет фактическую карту борта независимо от открытого окна и состояния пилота.</summary>
    public bool IsOnSurface(EntityUid ship, EntityUid station, int seed)
    {
        return TryGetSurface(station, seed, out var surface) &&
               Exists(ship) && Transform(ship).MapUid == surface.Map;
    }

    /// <summary>Учитывает живых и критических членов экспедиции, включая отключившихся игроков.</summary>
    public bool HasPeopleAshore(EntityUid ship, EntityUid station, int seed)
    {
        if (!IsOnSurface(ship, station, seed))
            return false;

        var map = Transform(ship).MapUid;
        var crew = EntityQueryEnumerator<MindContainerComponent, MobStateComponent, TransformComponent>();
        while (crew.MoveNext(out var uid, out var mind, out var state, out var xform))
        {
            if (mind.HasMind && xform.MapUid == map && xform.GridUid != ship &&
                !HasComp<GhostComponent>(uid) && !_mobState.IsDead(uid, state))
                return true;
        }

        return false;
    }

    /// <summary>Начинает рейс между орбитой и поверхностью. Свободное место и параметры полёта проверяются повторно перед переносом.</summary>
    public bool TryTravel(EntityUid ship, EntityUid station, OrbitraSurveyContact planet, bool takeoff, out string reason)
    {
        if (_transfers.ContainsKey(ship))
        {
            reason = _loc.GetString("orbitra-expedition-travel-busy");
            return false;
        }

        if (!takeoff)
            Prepare(station, planet.Seed);

        var parallax = CompOrNull<ParallaxComponent>(_maps.GetMapOrInvalid(planet.Map))?.Parallax ?? "Default";
        var scene = new OrbitraExpeditionSceneEvent(GetNetEntity(ship), planet.Name, !takeoff, _timing.CurTime, parallax, planet);
        var transfer = new Transfer(station, planet, takeoff, scene.Start + scene.Duration,
            takeoff && HasPeopleAshore(ship, station, planet.Seed));
        if (!CanTravel(ship, transfer, out _, out reason))
            return false;

        _transfers.Add(ship, transfer);
        RaiseNetworkEvent(scene, Filter.BroadcastGrid(ship), false);
        return true;
    }

    private bool CanTravel(EntityUid ship, Transfer transfer, out EntityCoordinates destination, out string reason)
    {
        destination = default;
        reason = _loc.GetString("orbitra-expedition-travel-unavailable");
        if (!TryComp<ShuttleComponent>(ship, out var shuttle) || !shuttle.Enabled ||
            !TryComp<MapGridComponent>(ship, out var grid) || grid.ChunkCount == 0 ||
            !TryComp<PhysicsComponent>(ship, out var physics) || HasComp<FTLComponent>(ship) ||
            !_maps.TryGetMap(transfer.Planet.Map, out var orbitMap))
            return false;

        if (!TryGetSurface(transfer.Station, transfer.Planet.Seed, out var surface))
        {
            reason = _loc.GetString("orbitra-expedition-travel-preparing");
            return false;
        }

        var xform = Transform(ship);
        var takeoff = transfer.Takeoff;
        if (xform.MapUid != (takeoff ? surface.Map : orbitMap.Value))
            return false;

        if (takeoff && (!TryComp<OrbitraExpeditionShipComponent>(ship, out var landed) ||
            landed.SurfaceStation != transfer.Station || landed.SurfaceContact != transfer.Planet))
            return false;

        if (takeoff && !transfer.PeopleAshore && HasPeopleAshore(ship, transfer.Station, transfer.Planet.Seed))
        {
            reason = _loc.GetString("orbitra-expedition-travel-disembarked");
            return false;
        }

        if (!takeoff && Vector2.DistanceSquared(_transform.GetWorldPosition(xform), transfer.Planet.Position) >
            OrbitraSurveyNavigation.LandingRadius * OrbitraSurveyNavigation.LandingRadius)
        {
            reason = _loc.GetString("orbitra-expedition-travel-range");
            return false;
        }

        if (physics.LinearVelocity.LengthSquared() > OrbitraSurveyNavigation.LandingSpeed * OrbitraSurveyNavigation.LandingSpeed)
        {
            reason = _loc.GetString("orbitra-expedition-travel-speed");
            return false;
        }

        foreach (var dock in _docking.GetDocks(ship))
        {
            if (!dock.Comp.Docked)
                continue;

            reason = _loc.GetString("orbitra-expedition-travel-docked");
            return false;
        }

        var target = takeoff ? orbitMap.Value : surface.Map;
        var heading = _transform.GetWorldRotation(xform);
        var footprint = Box2.CenteredAround(Vector2.Zero, grid.LocalAABB.Size).Enlarged(0.25f);
        var bounds = new Box2Rotated(footprint, heading, Vector2.Zero).CalcBoundingBox();
        var area = takeoff
            ? Box2.CenteredAround(transfer.Planet.Position, new Vector2(OrbitraSurveyNavigation.LandingRadius))
            : surface.Pad;
        if (!TryChooseSite(target, transfer, area, bounds, out var center))
        {
            reason = _loc.GetString("orbitra-expedition-travel-obstructed");
            return false;
        }

        destination = new EntityCoordinates(target, center - heading.RotateVec(grid.LocalAABB.Center));
        reason = string.Empty;
        return true;
    }

    private bool TryChooseSite(EntityUid map, Transfer transfer, Box2 area, Box2 footprint, out Vector2 center)
    {
        center = transfer.Center ?? area.Center;
        if (!CanUseSite(map, transfer, area, footprint.Translated(center), out var shipInTheWay))
        {
            // После начала манёвра экипаж садится строго на зарезервированное место.
            if (transfer.Center != null || !shipInTheWay)
                return false;

            var space = (area.Size - footprint.Size) / 2f;
            if (space.X < 0 || space.Y < 0)
                return false;
            space = Vector2.Max(Vector2.Zero, space - new Vector2(0.05f));

            var found = false;
            for (var y = -1; y <= 1 && !found; y++)
            for (var x = -1; x <= 1 && !found; x++)
            {
                if (x == 0 && y == 0)
                    continue;
                center = area.Center + new Vector2(x, y) * space;
                found = CanUseSite(map, transfer, area, footprint.Translated(center), out _);
            }
            if (!found)
                return false;
        }

        transfer.Center = center;
        transfer.TargetMap = map;
        transfer.Bounds = footprint.Translated(center);
        return true;
    }

    private bool CanUseSite(EntityUid map, Transfer transfer, Box2 area, Box2 bounds, out bool shipInTheWay)
    {
        shipInTheWay = false;
        if (!transfer.Takeoff && !area.Contains(bounds))
            return false;

        foreach (var other in _transfers.Values)
        {
            if (!ReferenceEquals(other, transfer) && other.TargetMap == map && other.Bounds.Intersects(bounds))
            {
                shipInTheWay = true;
                return false;
            }
        }
        return AreaClear(Transform(map).MapID, bounds, out shipInTheWay) &&
               (transfer.Takeoff || GroundIntact(map, bounds));
    }

    private bool GroundIntact(EntityUid map, Box2 bounds)
    {
        if (!TryComp<MapGridComponent>(map, out var grid))
            return false;

        foreach (var tile in _maps.GetLocalTilesIntersecting(map, grid, bounds, false))
        {
            if (tile.Tile.IsEmpty)
                return false;
        }
        return true;
    }

    private bool AreaClear(MapId mapId, Box2 bounds) => AreaClear(mapId, bounds, out _);

    private bool AreaClear(MapId mapId, Box2 bounds, out bool gridInTheWay)
    {
        var grids = new List<Entity<MapGridComponent>>();
        _maps.FindGridsIntersecting(mapId, bounds, ref grids, includeMap: false);
        gridInTheWay = grids.Count != 0;
        if (gridInTheWay)
            return false;

        // Зрители и звуковые источники не занимают физическое место на площадке.
        foreach (var uid in _lookup.GetEntitiesIntersecting(mapId, bounds, LookupFlags.Uncontained))
        {
            if (!HasComp<GhostComponent>(uid) && !HasComp<AudioComponent>(uid))
                return false;
        }
        return true;
    }

    private void OnConsoleFTL(ref ConsoleFTLAttemptEvent ev)
    {
        if (!_transfers.ContainsKey(ev.Uid) &&
            (!TryComp<OrbitraExpeditionShipComponent>(ev.Uid, out var ship) || ship.Visiting && ship.SurfaceSeed == null))
            return;

        ev.Cancelled = true;
        ev.Reason = _loc.GetString("orbitra-expedition-travel-use-pilot");
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateSurfaces();
        foreach (var (ship, transfer) in _transfers)
        {
            if (_timing.CurTime < transfer.End)
                continue;

            _transfers.Remove(ship);
            if (!CanTravel(ship, transfer, out var destination, out var reason))
            {
                if (Exists(ship))
                {
                    var crew = Filter.BroadcastGrid(ship);
                    RaiseNetworkEvent(new OrbitraExpeditionSceneEndEvent(GetNetEntity(ship)), crew, false);
                    _popup.PopupCursor(reason, crew, false);
                }
                continue;
            }

            // Дочерние сущности, контейнеры и крепления пересекают границу карт вместе с гридом.
            if (!transfer.Takeoff)
                _maps.SetPaused(destination.EntityId, false);
            _physics.SetLinearVelocity(ship, Vector2.Zero);
            _physics.SetAngularVelocity(ship, 0f);
            _transform.SetCoordinates(ship, destination);
            if (transfer.Takeoff)
                _shuttle.Enable(ship);
            else
                _shuttle.Disable(ship);

            var expedition = EnsureComp<OrbitraExpeditionShipComponent>(ship);
            expedition.Visiting = expedition.Station == null;
            expedition.SurfaceContact = transfer.Takeoff ? null : transfer.Planet;
            expedition.SurfaceStation = transfer.Takeoff ? null : transfer.Station;
            expedition.SurfaceSeed = expedition.SurfaceContact?.Seed;
            if (!transfer.Takeoff)
                expedition.SurfaceVisit++;
            Dirty(ship, expedition);
            SchedulePresenceCheck();
        }
        UpdateSurfaceActivity();
    }
}
