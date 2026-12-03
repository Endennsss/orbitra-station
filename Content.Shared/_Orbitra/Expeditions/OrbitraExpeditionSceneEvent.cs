using Robust.Shared.Serialization;

namespace Content.Shared._Orbitra.Expeditions;

/// <summary>Начало общей для экипажа сцены. Сервер перемещает грид под затемнением в конце манёвра.</summary>
[Serializable, NetSerializable]
public sealed class OrbitraExpeditionSceneEvent(NetEntity ship, string planetName, bool landing, TimeSpan start,
    string orbitParallax = "Default", OrbitraSurveyContact? planet = null) : EntityEventArgs
{
    public static readonly TimeSpan LandingDuration = TimeSpan.FromSeconds(7);
    public static readonly TimeSpan LaunchDuration = TimeSpan.FromSeconds(5);
    public TimeSpan Duration => Landing ? LandingDuration : LaunchDuration;
    public readonly NetEntity Ship = ship;
    public readonly string PlanetName = planetName;
    public readonly OrbitraSurveyContact? Planet = planet;
    public readonly string OrbitParallax = orbitParallax;
    public readonly bool Landing = landing;
    public readonly TimeSpan Start = start;
}

/// <summary>Прерывает сцену при отмене сервером перемещения грида.</summary>
[Serializable, NetSerializable]
public sealed class OrbitraExpeditionSceneEndEvent(NetEntity ship) : EntityEventArgs
{
    public readonly NetEntity Ship = ship;
}
