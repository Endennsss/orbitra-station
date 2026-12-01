using System.Diagnostics.CodeAnalysis;
using Content.Server.Shuttles.Systems;
using Content.Shared._Orbitra.Lavaland;
using Content.Shared.ActionBlocker;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Radio;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Orbitra.Lavaland;

/// <summary>Связывает домашние причалы экспедиций с общим аванпостом и его каналом снабжения.</summary>
public sealed partial class OrbitraLavalandFerrySystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private ActionBlockerSystem _actions = default!;
    [Dependency] private OrbitraLavalandSurfaceSystem _surface = default!;
    [Dependency] private OrbitraLavalandRadioSystem _radio = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;

    private EntityUid? _routeEntity;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundCleanup);
        SubscribeLocalEvent<RadioSendAttemptEvent>(OnRadioSendAttempt);
    }

    public void RegisterExpedition(EntityUid station, EntityUid homeGrid, EntityUid ship)
    {
        if (!TryGetRoute(out var route))
        {
            _routeEntity = Spawn(null, MapCoordinates.Nullspace);
            route = EnsureComp<OrbitraLavalandRouteComponent>(_routeEntity.Value);
            route.Seed = _random.Next();
        }

        if (route.Homes.TryGetValue(station, out var registered) && registered.Grid == homeGrid && registered.Ship == ship)
            return;

        var terminal = FindTerminal(homeGrid, LavalandSide.Station);
        route.Homes[station] = new(homeGrid, ship, terminal, terminal is {} uid ? Transform(uid).Coordinates : null);
    }

    public bool TryGetRoute([NotNullWhen(true)] out OrbitraLavalandRouteComponent? route) =>
        TryComp(_routeEntity, out route);

    /// <summary>Обычная проверка доступности не создаёт планету. Её впервые запрашивает пилот при посадке.</summary>
    public bool TryGetLandingSurface(EntityUid station, out EntityUid map, out Box2 pad, bool create = false)
    {
        map = default;
        pad = default;
        if (!TryGetRoute(out var route) || !route.Homes.ContainsKey(station))
            return false;

        if (route.Planet is not {} planet)
        {
            if (!create || !_surface.TryCreate(route.Seed, out planet, out var outpost))
                return false;

            route.Planet = planet;
            route.Outpost = outpost;
            route.OutpostTerminal = FindTerminal(outpost, LavalandSide.Outpost);
            if (route.OutpostTerminal is {} terminal)
                route.OutpostTerminalPosition = Transform(terminal).Coordinates;
        }

        if (TerminatingOrDeleted(planet))
            return false;

        map = planet;
        pad = OrbitraLavalandSurfaceSystem.LandingPad;
        return true;
    }

    private EntityUid? FindTerminal(EntityUid grid, LavalandSide side)
    {
        var terminals = new HashSet<Entity<OrbitraLavalandTerminalComponent>>();
        _lookup.GetChildEntities(grid, terminals);
        foreach (var terminal in terminals)
        {
            var xform = Transform(terminal);
            if (terminal.Comp.Side == side && xform.Anchored && xform.ParentUid == grid)
                return terminal.Owner;
        }
        return null;
    }

    private bool Installed(EntityUid? uid, EntityCoordinates? position) =>
        position is {} expected && TryComp(uid, out TransformComponent? xform) &&
        xform.Anchored && xform.Coordinates == expected;

    private OrbitraLavalandHome? RelayHome(OrbitraLavalandRouteComponent route, bool allowOffline = false)
    {
        OrbitraLavalandHome? first = null;
        foreach (var home in route.Homes.Values)
        {
            if (Installed(home.Terminal, home.TerminalPosition))
                return home;
            first ??= home;
        }
        return allowOffline ? first : null;
    }

    private void OnRadioSendAttempt(ref RadioSendAttemptEvent args)
    {
        if (args.Channel.ID != OrbitraLavalandRadioSystem.Supply.Id || !TryGetRoute(out var route) ||
            !Installed(route.OutpostTerminal, route.OutpostTerminalPosition) || RelayHome(route) is not {} home)
            return;

        var source = Transform(args.RadioSource).MapID;
        var stationMap = Transform(home.Grid).MapID;
        var outpostMap = Transform(route.Outpost!.Value).MapID;
        if (source == stationMap)
            args.RelayMap = outpostMap;
        else if (source == outpostMap)
            args.RelayMap = stationMap;
    }

    private bool TryGetTerminalHome(EntityUid terminal, [NotNullWhen(true)] out OrbitraLavalandRouteComponent? route,
        [NotNullWhen(true)] out OrbitraLavalandHome? home)
    {
        home = null;
        if (!TryGetRoute(out route))
            return false;

        if (terminal == route.OutpostTerminal && Installed(terminal, route.OutpostTerminalPosition))
        {
            // Если станция разрушена, на аванпосте всё ещё можно передать местный запрос помощи.
            home = RelayHome(route, allowOffline: true);
            return home != null;
        }

        foreach (var registered in route.Homes.Values)
        {
            if (registered.Terminal != terminal || !Installed(terminal, registered.TerminalPosition))
                continue;
            home = registered;
            return true;
        }

        return false;
    }

    public LavalandConsoleState GetState(Entity<OrbitraLavalandTerminalComponent> terminal)
    {
        if (!TryGetTerminalHome(terminal, out var route, out var home))
            return new(LavalandShipLocation.Unknown, null, null, false);

        Vector2i? homePosition = null;
        if (TryComp(home.Grid, out TransformComponent? grid) && home.TerminalPosition is {} dispatch)
            homePosition = _transform.ToMapCoordinates(dispatch).Position.Floored();

        Vector2i? shipPosition = null;
        var location = LavalandShipLocation.Unknown;
        if (TryComp(home.Ship, out TransformComponent? ship) && ship.MapUid != null)
        {
            shipPosition = _transform.GetWorldPosition(ship).Floored();
            if (route.Planet == ship.MapUid)
                location = LavalandShipLocation.Lavaland;
            else if (grid != null && ship.MapUid == grid.MapUid)
            {
                location = LavalandShipLocation.StationSpace;
                foreach (var dock in _docking.GetDocks(home.Ship))
                {
                    if (dock.Comp.DockedWith is {} partner && Transform(partner).GridUid == home.Grid)
                    {
                        location = LavalandShipLocation.CargoDock;
                        break;
                    }
                }
            }
            else
                location = LavalandShipLocation.Away;
        }

        return new(location, homePosition, shipPosition, _timing.CurTime >= terminal.Comp.NextRequest);
    }

    public bool TryRequestPickup(Entity<OrbitraLavalandTerminalComponent> terminal, EntityUid user)
    {
        if (!CanRequestPickup(terminal, user))
            return false;

        terminal.Comp.NextRequest = _timing.CurTime + TimeSpan.FromSeconds(15);
        var position = terminal.Comp.Side == LavalandSide.Station
            ? _transform.GetWorldPosition(terminal).Floored()
            : OrbitraLavalandSurfaceSystem.LandingPad.Center.Floored();
        var key = terminal.Comp.Side == LavalandSide.Station
            ? "orbitra-lavaland-pickup-station"
            : "orbitra-lavaland-pickup-outpost";
        _radio.Broadcast(terminal, Loc.GetString(key, ("x", position.X), ("y", position.Y)));
        return true;
    }

    private bool CanRequestPickup(Entity<OrbitraLavalandTerminalComponent> terminal, EntityUid user) =>
        Exists(user) && !HasComp<GhostComponent>(user) && _actions.CanInteract(user, terminal) &&
        _timing.CurTime >= terminal.Comp.NextRequest && TryGetTerminalHome(terminal, out _, out _);

    private void OnRoundCleanup(RoundRestartCleanupEvent ev)
    {
        if (TryGetRoute(out var route))
            QueueDel(route.Planet);

        QueueDel(_routeEntity);
        _routeEntity = null;
    }
}
