using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using Content.Server._Orbitra.Lavaland;
using Content.Server.Radio.EntitySystems;
using Content.Server.Salvage;
using Content.Server.Shuttles.Components;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.ActionBlocker;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Salvage.Expeditions.Modifiers;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Orbitra.Expeditions;

[RegisterComponent]
public sealed partial class OrbitraSurveyStationComponent : Component
{
    public EntityUid HomeGrid;
    public EntityUid Ship;
    public TimeSpan? NextCheck;
    internal TimeSpan NextLavalandCheck;
    internal OrbitraSurveyContact? Lavaland;
    internal readonly List<OrbitraSurveyContact> Planets = new();
}

/// <summary>Наносит ближайшие планеты на небо и в журнал экспедиционного шаттла.</summary>
public sealed partial class OrbitraExpeditionSurveySystem : EntitySystem
{
    // У случайных планет неотрицательные seed и номера маршрутов от единицы.
    internal const int LavalandSeed = -1;
    private const float OrbitClearance = OrbitraSurveyNavigation.LandingRadius + 24f;
    [Dependency] private OrbitraLavalandFerrySystem _lavaland = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPrototypeManager _protos = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SalvageSystem _salvage = default!;
    [Dependency] private OrbitraExpeditionTravelSystem _travel = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private ActionBlockerSystem _actions = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => ClearSky());
        Subs.BuiEvents<ShuttleConsoleComponent>(ShuttleConsoleUiKey.Key,
            subs => subs.Event<OrbitraSurveyMessage>(OnRequest));
    }

    public void RegisterStation(EntityUid station, EntityUid homeGrid, EntityUid ship)
    {
        var survey = EnsureComp<OrbitraSurveyStationComponent>(station);
        survey.HomeGrid = homeGrid;
        survey.Ship = ship;
        _lavaland.RegisterExpedition(station, homeGrid, ship);
        ChartLavaland(survey);
        Publish(survey);
    }

    private void ChartLavaland(OrbitraSurveyStationComponent survey)
    {
        survey.NextLavalandCheck = _timing.CurTime + TimeSpan.FromSeconds(15);
        if (!TryComp(survey.HomeGrid, out TransformComponent? home) || home.MapUid is not {} map)
            return;

        var sky = EnsureComp<OrbitraExpeditionSkyComponent>(map);
        var contact = sky.Planets.Find(p => p.Id == OrbitraSurveyContact.LavalandId);
        if (contact == null)
        {
            if (!TryFindOrbit(survey.HomeGrid, map, sky, out var target))
                return;

            contact = new OrbitraSurveyContact(OrbitraSurveyContact.LavalandId, home.MapID, target,
                Loc.GetString("orbitra-lavaland-surface-name"), LavalandSeed, "Lava", true);
            sky.Planets.Add(contact);
            Dirty(map, sky);
        }

        survey.Lavaland = contact;
    }

    private bool TryFindOrbit(EntityUid homeGrid, EntityUid map, OrbitraExpeditionSkyComponent sky, out Vector2 position)
    {
        position = default;
        if (!TryComp<MapGridComponent>(homeGrid, out var grid))
            return false;

        var bounds = _transform.GetWorldMatrix(homeGrid).TransformBox(grid.LocalAABB);
        var startAngle = _random.NextFloat(0f, MathF.Tau);
        var nearby = new List<Entity<MapGridComponent>>();
        const int directions = 16;
        const float spacing = OrbitClearance * 2f;
        var firstRadius = _random.NextFloat(300f, 380f);
        for (var ring = 0; ring < 3; ring++)
        {
            var margin = firstRadius + ring * 80f;
            var halfSize = bounds.Size / 2f + new Vector2(margin);
            for (var i = 0; i < directions; i++)
            {
                var (sin, cos) = MathF.SinCos(startAngle + MathF.Tau * i / directions);
                var offset = new Vector2(cos, sin) * halfSize / MathF.Max(MathF.Abs(cos), MathF.Abs(sin));
                // Расстояние отсчитывается от ближайшего края корпуса, в том числе на диагоналях.
                var candidate = bounds.Center + offset;
                var edge = bounds.ClosestPoint(candidate);
                var target = (edge + Vector2.Normalize(candidate - edge) * margin).Rounded();
                if (sky.Planets.Exists(p => Vector2.DistanceSquared(p.Position, target) < spacing * spacing))
                    continue;

                nearby.Clear();
                _maps.FindGridsIntersecting(map, Box2.CenteredAround(target, new Vector2(spacing)),
                    ref nearby, approx: true, includeMap: false);
                if (nearby.Count != 0)
                    continue;

                position = target;
                return true;
            }
        }

        return false;
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextUpdate || _ticker.RunLevel != GameRunLevel.InRound)
            return;

        _nextUpdate = _timing.CurTime + TimeSpan.FromSeconds(1);
        var query = EntityQueryEnumerator<OrbitraSurveyStationComponent>();
        while (query.MoveNext(out var uid, out var survey))
            CheckSchedule((uid, survey));
    }

    internal void CheckSchedule(Entity<OrbitraSurveyStationComponent> station)
    {
        var survey = station.Comp;
        if (survey.Lavaland == null && _timing.CurTime >= survey.NextLavalandCheck)
        {
            ChartLavaland(survey);
            if (survey.Lavaland != null)
                Publish(survey);
        }

        if (survey.Planets.Count >= _config.GetCVar(OrbitraExpeditionCVars.Limit))
            return;

        survey.NextCheck ??= _timing.CurTime + Interval(OrbitraExpeditionCVars.FirstMin, OrbitraExpeditionCVars.FirstMax);
        if (_timing.CurTime < survey.NextCheck)
            return;

        survey.NextCheck = _timing.CurTime + Interval(OrbitraExpeditionCVars.IntervalMin, OrbitraExpeditionCVars.IntervalMax);
        if (_random.Prob(Math.Clamp(_config.GetCVar(OrbitraExpeditionCVars.Chance), 0f, 1f)))
            TryChartPlanet(station);
    }

    private TimeSpan Interval(CVarDef<int> min, CVarDef<int> max)
    {
        var low = Math.Max(1, _config.GetCVar(min));
        return TimeSpan.FromSeconds(_random.NextFloat(low, Math.Max(low, _config.GetCVar(max))));
    }

    internal bool TryChartPlanet(Entity<OrbitraSurveyStationComponent> station)
    {
        var survey = station.Comp;
        if (survey.Planets.Count >= _config.GetCVar(OrbitraExpeditionCVars.Limit) ||
            !TryComp(survey.HomeGrid, out TransformComponent? home) || home.MapUid is not {} map)
            return false;

        var sky = EnsureComp<OrbitraExpeditionSkyComponent>(map);
        if (!TryFindOrbit(survey.HomeGrid, map, sky, out var target))
            return false;

        var seed = _random.Next();
        while (sky.Planets.Exists(p => p.Seed == seed))
            seed = _random.Next();

        var mission = _salvage.GetMission(_protos.Index(SalvageSystem.SurveyDifficulty), seed);
        var air = _protos.Index<SalvageAirMod>(mission.Air);
        var name = _salvage.GetFTLName(_protos.Index(SalvageSystem.PlanetNames), seed);
        var contact = new OrbitraSurveyContact(survey.Planets.Count + 1, home.MapID, target, name, seed,
            mission.Biome, !air.Space && Array.Exists(air.Gases, m => m > 0f));
        survey.Planets.Add(contact);
        sky.Planets.Add(contact);
        Dirty(map, sky);
        Publish(survey);
        _travel.Prepare(station, seed);
        _radio.SendRadioMessage(survey.HomeGrid, Loc.GetString("orbitra-survey-radio", ("name", name),
            ("x", (int) target.X), ("y", (int) target.Y)), "Supply", survey.HomeGrid);
        return true;
    }

    private void OnRequest(Entity<ShuttleConsoleComponent> ent, ref OrbitraSurveyMessage args)
    {
        var xform = Transform(ent);
        if (xform.GridUid is not {} ship || !xform.Anchored || !_power.IsPowered(ent.Owner) ||
            !TryComp<PilotComponent>(args.Actor, out var pilot) || pilot.Console != ent.Owner ||
            HasComp<GhostComponent>(args.Actor) || !_actions.CanInteract(args.Actor, ent.Owner) ||
            !TryResolveContact(ship, args, out var station, out var contact))
            return;

        if (args.Action == OrbitraSurveyAction.TakeOff && TryComp<OrbitraExpeditionShipComponent>(ship, out var hull) &&
            args.ConfirmedVisit != hull.SurfaceVisit && _travel.HasPeopleAshore(ship, station, contact.Seed))
        {
            _ui.ServerSendUiMessage(ent.Owner, ShuttleConsoleUiKey.Key, new OrbitraSurveyAshoreMessage(args.Id, args.Seed, hull.SurfaceVisit), args.Actor);
            return;
        }

        var feedback = Act(ship, station, contact, args.Action);
        if (feedback != null)
            _popup.PopupEntity(feedback, ent, args.Actor);
    }

    /// <summary>Сверяет выбор пилота с каталогом на фактической орбите либо с местом предыдущей посадки этого борта.</summary>
    internal bool TryResolveContact(EntityUid ship, OrbitraSurveyMessage request, out EntityUid station,
        [NotNullWhen(true)] out OrbitraSurveyContact? contact)
    {
        station = default;
        contact = null;
        if (request.Action == OrbitraSurveyAction.TakeOff)
        {
            if (!TryComp<OrbitraExpeditionShipComponent>(ship, out var hull) || hull.SurfaceStation is not {} home ||
                hull.SurfaceContact is not {} landed || landed.Id != request.Id || landed.Seed != request.Seed ||
                !_travel.IsOnSurface(ship, home, landed.Seed))
                return false;

            station = home;
            contact = landed;
            return true;
        }

        if (request.Action != OrbitraSurveyAction.Land || request.Id < 0 ||
            !TryComp<ShuttleComponent>(ship, out var shuttle) || !shuttle.Enabled)
            return false;

        var map = Transform(ship).MapID;
        var surveys = EntityQueryEnumerator<OrbitraSurveyStationComponent>();
        while (surveys.MoveNext(out var owner, out var survey))
        {
            var candidate = request.Id == OrbitraSurveyContact.LavalandId
                ? survey.Lavaland
                : request.Id <= survey.Planets.Count ? survey.Planets[request.Id - 1] : null;
            if (candidate == null || candidate.Map != map || candidate.Seed != request.Seed)
                continue;

            station = owner;
            contact = candidate;
            return true;
        }
        return false;
    }

    internal string? Act(EntityUid ship, EntityUid station, OrbitraSurveyContact contact, OrbitraSurveyAction action)
    {
        var current = _transform.GetMapCoordinates(ship);
        if (action == OrbitraSurveyAction.Land)
        {
            if (current.MapId != contact.Map ||
                Vector2.Distance(current.Position, contact.Position) > OrbitraSurveyNavigation.LandingRadius)
                return Loc.GetString("orbitra-survey-outside-orbit");
            if (!TryComp<PhysicsComponent>(ship, out var body) ||
                body.LinearVelocity.Length() > OrbitraSurveyNavigation.LandingSpeed)
                return Loc.GetString("orbitra-survey-too-fast");
        }
        else if (action != OrbitraSurveyAction.TakeOff || !_travel.IsOnSurface(ship, station, contact.Seed))
            return Loc.GetString("orbitra-survey-wrong-map");

        return _travel.TryTravel(ship, station, contact, action == OrbitraSurveyAction.TakeOff, out var reason) ? null : reason;
    }

    private void ClearSky()
    {
        var maps = AllEntityQuery<OrbitraExpeditionSkyComponent>();
        while (maps.MoveNext(out var uid, out _))
            RemCompDeferred<OrbitraExpeditionSkyComponent>(uid);
        var stations = AllEntityQuery<OrbitraSurveyStationComponent>();
        while (stations.MoveNext(out var uid, out var survey))
        {
            survey.Planets.Clear();
            survey.Lavaland = null;
            Publish(survey);
            RemCompDeferred<OrbitraSurveyStationComponent>(uid);
        }
        _nextUpdate = TimeSpan.Zero;
    }

    private void Publish(OrbitraSurveyStationComponent survey)
    {
        if (!TryComp<OrbitraExpeditionShipComponent>(survey.Ship, out var ship))
            return;

        ship.Contacts = new List<OrbitraSurveyContact>(survey.Planets);
        if (survey.Lavaland is {} lavaland)
            ship.Contacts.Insert(0, lavaland);
        Dirty(survey.Ship, ship);
    }
}
