using System.Threading;
using Content.Shared.Procedural;
using Content.Shared.Salvage.Expeditions;
using Robust.Shared.Prototypes;

namespace Content.Server.Salvage;

public sealed partial class SalvageSystem
{
    internal static readonly ProtoId<SalvageDifficultyPrototype> SurveyDifficulty = "Moderate";

    /// <summary>Создаёт штатную задачу генерации биома, руин и добычи для постоянной планеты.</summary>
    internal SpawnSalvageMissionJob CreateExpeditionSurfaceJob(EntityUid station, int seed, int layoutSeed, CancellationToken token)
    {
        return new SpawnSalvageMissionJob(SalvageJobTime, EntityManager, _timing, LogManager, ProtoMan,
            _anchorable, _biome, _dungeon, _metaData, _mapSystem, station, null,
            new SalvageMissionParams { Seed = seed, Difficulty = SurveyDifficulty.Id }, token) { OrbitraLayoutSeed = layoutSeed };
    }
}
