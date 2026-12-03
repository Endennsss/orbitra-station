using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Orbitra.Expeditions;

/// <summary>Известная орбита планеты и её данные для штурвала и звёздного неба.</summary>
[Serializable, NetSerializable]
public sealed record OrbitraSurveyContact(
    int Id, MapId Map, Vector2 Position, string Name, int Seed, string Biome, bool HasAir)
{
    // Новые планеты нумеруются с единицы. Нулевой маршрут известен с начала смены.
    public const int LavalandId = 0;
}

[Serializable, NetSerializable]
public enum OrbitraSurveyAction : byte { Land = 1, TakeOff = 2 }

[Serializable, NetSerializable]
public sealed class OrbitraSurveyMessage(int id, int seed, OrbitraSurveyAction action, int? confirmedVisit = null)
    : BoundUserInterfaceMessage
{
    public readonly int Id = id;
    public readonly int Seed = seed;
    public readonly OrbitraSurveyAction Action = action;
    public readonly int? ConfirmedVisit = confirmedVisit;
}

[Serializable, NetSerializable]
public sealed class OrbitraSurveyAshoreMessage(int id, int seed, int visit) : BoundUserInterfaceMessage
{
    public readonly int Id = id;
    public readonly int Seed = seed;
    public readonly int Visit = visit;
}
