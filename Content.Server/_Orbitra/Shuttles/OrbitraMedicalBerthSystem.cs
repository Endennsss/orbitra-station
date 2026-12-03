using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared.Station.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Server._Orbitra.Shuttles;

/// <summary>Ставит медицинский шаттл к выделенному шлюзу при создании станции.</summary>
public sealed partial class OrbitraMedicalBerthSystem : EntitySystem
{
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private ServerStationSystem _station = default!;

    private static readonly ResPath ShuttlePath = new("/Maps/_Orbitra/Shuttles/zevs.yml");

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationPostInitEvent>(OnStationInit, after: [typeof(ShuttleSystem)]);
    }

    private void OnStationInit(ref StationPostInitEvent args)
    {
        TryInitializeStation(args.Station);
    }

    public bool TryInitializeStation(Entity<StationDataComponent> station)
    {
        foreach (var grid in station.Comp.Grids)
        {
            if (HasComp<OrbitraMedicalShuttleComponent>(grid))
                return true;
        }

        foreach (var grid in station.Comp.Grids)
        {
            foreach (var berth in _docking.GetDocks(grid))
            {
                if (!HasComp<OrbitraMedicalBerthComponent>(berth) || berth.Comp.Docked)
                    continue;

                if (TryDockShuttle(station, grid, berth))
                    return true;

                Log.Warning($"Could not dock {ShuttlePath} at {ToPrettyString(berth)} on {ToPrettyString(grid)}.");
            }
        }

        return false;
    }

    private bool TryDockShuttle(Entity<StationDataComponent> station, EntityUid grid, Entity<DockingComponent> berth)
    {
        _map.CreateMap(out var staging);
        try
        {
            if (!_loader.TryLoadGrid(staging, ShuttlePath, out var ship))
                return false;

            foreach (var port in _docking.GetDocks(ship.Value))
            {
                if (_docking.GetDockingConfig(ship.Value, grid, port, port.Comp, berth, berth.Comp) is not {} config)
                    continue;

                _shuttle.FTLDock((ship.Value, Transform(ship.Value)), config);
                _station.AddGridToStation(station, ship.Value, stationData: station.Comp);
                return true;
            }

            return false;
        }
        finally
        {
            _map.DeleteMap(staging);
        }
    }
}

/// <summary>Зарезервированный стыковочный шлюз медотдела.</summary>
[RegisterComponent]
public sealed partial class OrbitraMedicalBerthComponent : Component;

/// <summary>Медицинский шаттл, уже приписанный к станции.</summary>
[RegisterComponent]
public sealed partial class OrbitraMedicalShuttleComponent : Component;
