using Content.Server.Shuttles.Systems;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.Station.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Server._Orbitra.Expeditions;

/// <summary>Выдаёт станции экспедиционный борт у выделенного шлюза карго.</summary>
public sealed partial class OrbitraExpeditionBerthSystem : EntitySystem
{
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private ILocalizationManager _loc = default!;
    [Dependency] private OrbitraExpeditionSurveySystem _survey = default!;

    private static readonly ResPath ShipPath = new("/Maps/_Orbitra/Expeditions/expedition.yml");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationPostInitEvent>(OnStationInit, after: [typeof(ShuttleSystem)]);
    }

    private void OnStationInit(ref StationPostInitEvent args)
    {
        if (_station.GetLargestGrid(args.Station.Owner) is {} grid &&
            !TryInitializeStation(args.Station, grid) && HasComp<StationJobsComponent>(args.Station.Owner))
            _survey.RegisterStation(args.Station, grid, EntityUid.Invalid);
    }

    public bool TryInitializeStation(EntityUid station, EntityUid grid)
    {
        if (TryComp<OrbitraSurveyStationComponent>(station, out var survey) && Exists(survey.Ship))
            return true;

        var berths = _docking.GetDocks(grid);
        berths.RemoveAll(d => !HasComp<OrbitraExpeditionBerthComponent>(d));
        if (berths.Count == 0)
            return false;
        // На старых картах есть только прежний шахтёрский причал.
        berths.Sort((a, b) => Comp<OrbitraExpeditionBerthComponent>(a).Fallback.CompareTo(Comp<OrbitraExpeditionBerthComponent>(b).Fallback));

        _map.CreateMap(out var staging);
        try
        {
            if (!_loader.TryLoadGrid(staging, ShipPath, out var loaded) ||
                !TryComp<OrbitraExpeditionShipComponent>(loaded, out var ship))
                return false;

            var ports = _docking.GetDocks(loaded.Value);
            foreach (var berth in berths)
            {
                foreach (var port in ports)
                {
                    if (_docking.GetDockingConfig(loaded.Value, grid, port, port.Comp, berth, berth.Comp) is not {} config)
                        continue;

                    _shuttle.FTLDock((loaded.Value, Transform(loaded.Value)), config);
                    ship.Station = station;
                    _survey.RegisterStation(station, grid, loaded.Value);
                    _meta.SetEntityName(loaded.Value, _loc.GetString("orbitra-expedition-ship-name"));
                    return true;
                }
            }
            Log.Warning($"Свободный причал для экспедиционного шаттла на гриде {ToPrettyString(grid)} не найден.");
            return false;
        }
        finally
        {
            _map.DeleteMap(staging);
        }
    }
}

/// <summary>Шлюз станции для экспедиционного шаттла. Случайные шаттлы сюда автоматически не назначаются.</summary>
[RegisterComponent]
public sealed partial class OrbitraExpeditionBerthComponent : Component
{
    [DataField] public bool Fallback;
}
