using System.Numerics;
using System.Threading;
using Content.Server._Orbitra.Lavaland;
using Content.Server.Parallax;
using Content.Server.Salvage;
using Content.Shared.GameTicking;
using Robust.Shared.CPUJob.JobQueues;
using Robust.Shared.CPUJob.JobQueues.Queues;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._Orbitra.Expeditions;

public sealed partial class OrbitraExpeditionTravelSystem
{
    [Dependency] private SalvageSystem _salvage = default!;
    [Dependency] private BiomeSystem _biome = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    [Dependency] private OrbitraLavalandFerrySystem _lavaland = default!;

    private readonly JobQueue _queue = new();
    private readonly Dictionary<(EntityUid Station, int Seed), int> _retryLayouts = new();
    private readonly Dictionary<(EntityUid Station, int Seed), (SpawnSalvageMissionJob Job, CancellationTokenSource Token)> _jobs = new();
    private readonly Dictionary<(EntityUid Station, int Seed), (EntityUid Map, Box2 Pad)> _surfaces = new();
    private static readonly Vector2[] PadDirections = [Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY];

    /// <summary>Ставит одну задачу на открытый сигнал. Повторный запрос использует уже созданную карту.</summary>
    public void Prepare(EntityUid station, int seed)
    {
        if (seed == OrbitraExpeditionSurveySystem.LavalandSeed)
        {
            _lavaland.TryGetLandingSurface(station, out _, out _, create: true);
            return;
        }

        var key = (station, seed);
        if (!Exists(station) || _jobs.ContainsKey(key) ||
            _surfaces.TryGetValue(key, out var surface) && Exists(surface.Map))
            return;

        var token = new CancellationTokenSource();
        var job = _salvage.CreateExpeditionSurfaceJob(station, seed, _retryLayouts.GetValueOrDefault(key, seed), token.Token);
        _jobs.Add(key, (job, token));
        _queue.EnqueueJob(job);
    }

    private bool TryGetSurface(EntityUid station, int seed, out (EntityUid Map, Box2 Pad) surface)
    {
        if (seed != OrbitraExpeditionSurveySystem.LavalandSeed)
            return _surfaces.TryGetValue((station, seed), out surface) && Exists(surface.Map);

        var ready = _lavaland.TryGetLandingSurface(station, out var map, out var pad);
        surface = (map, pad);
        return ready;
    }

    private void UpdateSurfaces()
    {
        _queue.Process();
        foreach (var (key, pending) in _jobs)
        {
            if (pending.Job.Status != JobStatus.Finished)
                continue;

            _jobs.Remove(key);
            pending.Token.Dispose();
            var map = pending.Job.GeneratedMap;
            try
            {
                if (pending.Job.Result && map is {} uid && TryComp<MapGridComponent>(uid, out var grid) &&
                    TryPreparePad(uid, grid, out var pad))
                {
                    _surfaces[key] = (uid, pad);
                    SchedulePresenceCheck();
                    _retryLayouts.Remove(key);
                    continue;
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to prepare expedition landing pad for seed {key.Seed}: {ex}");
            }

            Log.Warning($"Discarding incomplete expedition surface for seed {key.Seed}.");
            QueueDel(map);
            // Участок ещё никому не доступен. Следующая попытка сохранит характеристики планеты и изменит план руин.
            _retryLayouts[key] = unchecked(pending.Job.OrbitraLayoutSeed!.Value + 1);
        }
    }

    private bool TryPreparePad(EntityUid map, MapGridComponent grid, out Box2 pad)
    {
        const int halfSize = 24;
        var originPad = new Box2(-halfSize, -halfSize, halfSize, halfSize);
        // У некоторых шаблонов руины доходят до начала координат. Ищем незастроенный участок рядом.
        for (var distance = 0; distance <= 4 * halfSize; distance += halfSize)
        {
            foreach (var direction in PadDirections)
            {
                pad = originPad.Translated(direction * distance);
                if (_maps.GetLocalTilesIntersecting(map, grid, pad).MoveNext() ||
                    !AreaClear(Transform(map).MapID, pad))
                    continue;

                var fallback = new Tile(_tiles["FloorAsteroidSand"].TileId);
                var tiles = new List<(Vector2i, Tile)>();
                foreach (var tile in _maps.GetLocalTilesIntersecting(map, grid, pad, false))
                {
                    _biome.TryGetBiomeTile(map, grid, tile.GridIndices, out var ground);
                    tiles.Add((tile.GridIndices, ground ?? fallback));
                }
                _maps.SetTiles(map, grid, tiles);
                tiles.Clear();
                // Резервируем готовый грунт до входа игроков, чтобы биом не вырастил скалу под бортом.
                _biome.ReserveTiles(map, pad, tiles);
                return true;
            }
        }

        pad = default;
        return false;
    }

    private void OnRoundCleanup(RoundRestartCleanupEvent ev)
    {
        foreach (var (job, token) in _jobs.Values)
        {
            token.Cancel();
            token.Dispose();
            QueueDel(job.GeneratedMap);
        }

        foreach (var (map, _) in _surfaces.Values)
            QueueDel(map);

        _jobs.Clear();
        _surfaces.Clear();
        _retryLayouts.Clear();
        _transfers.Clear();
        _occupiedMaps.Clear();
        SchedulePresenceCheck();
    }
}
