using Robust.Shared.Map;

namespace Content.Server._Orbitra.Lavaland;

/// <summary>Планета принадлежит смене и переживает потерю корабля, станции и терминалов.</summary>
[RegisterComponent]
public sealed partial class OrbitraLavalandRouteComponent : Component
{
    internal readonly Dictionary<EntityUid, OrbitraLavalandHome> Homes = new();
    public EntityUid? Planet;
    public EntityUid? Outpost;
    public EntityUid? OutpostTerminal;
    public EntityCoordinates OutpostTerminalPosition;
    public int Seed;
}

internal sealed record OrbitraLavalandHome(EntityUid Grid, EntityUid Ship,
    EntityUid? Terminal, EntityCoordinates? TerminalPosition);

/// <summary>Этот шлюз можно занять вручную, но он зарезервирован при автоматическом подборе причала.</summary>
[RegisterComponent]
public sealed partial class OrbitraLavalandReservedDockComponent : Component;
