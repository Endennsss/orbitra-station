using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Mobs.Components;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server._Orbitra.Expeditions;

public sealed partial class OrbitraExpeditionTravelSystem
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private EntityQuery<TransformComponent> _xforms = default!;
    private readonly HashSet<EntityUid> _occupiedMaps = new();
    private TimeSpan _nextPresenceCheck;

    private void InitializeSurfaceActivity()
    {
        SubscribeLocalEvent<PlayerAttachedEvent>(_ => SchedulePresenceCheck());
        SubscribeLocalEvent<PlayerDetachedEvent>(_ => SchedulePresenceCheck());
        SubscribeLocalEvent<ViewSubscriberAddedEvent>(_ => SchedulePresenceCheck());
        SubscribeLocalEvent<ViewSubscriberRemovedEvent>(_ => SchedulePresenceCheck());
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>((_, _, _) => SchedulePresenceCheck());
        SubscribeLocalEvent<EntParentChangedMessage>(OnParentChanged);
    }

    private void SchedulePresenceCheck() => _nextPresenceCheck = TimeSpan.Zero;

    private void OnParentChanged(ref EntParentChangedMessage ev)
    {
        if (_surfaces.Count == 0 || ev.Transform.MapUid == ev.OldMapId)
            return;

        // Перенос целого грида или контейнера меняет карту его пассажиров без смены их собственного родителя.
        if (ev.OldMapId == null && ev.Transform.ChildCount == 0 && !HasComp<ActorComponent>(ev.Entity) &&
            !HasComp<ShuttleComponent>(ev.Entity) && (!TryComp<MindContainerComponent>(ev.Entity, out var mind) || !mind.HasMind))
            return;

        foreach (var (map, _) in _surfaces.Values)
        {
            if (map != ev.OldMapId && map != ev.Transform.MapUid)
                continue;
            SchedulePresenceCheck();
            return;
        }
    }

    private void UpdateSurfaceActivity()
    {
        if (_surfaces.Count == 0 || _timing.CurTime < _nextPresenceCheck)
            return;

        // Страхует удаление тел и прекращение наблюдения без отдельного события от подсистемы PVS.
        _nextPresenceCheck = _timing.CurTime + TimeSpan.FromSeconds(4);
        _occupiedMaps.Clear();
        foreach (var session in _players.NetworkedSessions)
        {
            IncludeViewer(session.AttachedEntity);
            foreach (var eye in session.ViewSubscriptions)
                IncludeViewer(eye);
        }

        // Разумы хранятся отдельно от тел. У отключившегося человека может не быть активной сессии.
        var minds = AllEntityQuery<MindComponent>();
        while (minds.MoveNext(out var mind))
        {
            if (mind.OwnedEntity is {} body && TryComp<MobStateComponent>(body, out var state) &&
                !HasComp<GhostComponent>(body) && !_mobState.IsDead(body, state))
                IncludeViewer(body);
        }

        var ships = AllEntityQuery<ShuttleComponent, TransformComponent>();
        while (ships.MoveNext(out var ship, out _, out var xform))
        {
            if (xform.MapUid is {} map && map != ship)
                _occupiedMaps.Add(map);
        }

        foreach (var (uid, _) in _surfaces.Values)
        {
            if (TryComp<MapComponent>(uid, out var map))
                _maps.SetPaused((uid, map), !_occupiedMaps.Contains(uid));
        }
    }

    private void IncludeViewer(EntityUid? entity)
    {
        if (_xforms.TryComp(entity, out var xform) && xform.MapUid is {} map)
            _occupiedMaps.Add(map);
    }
}
