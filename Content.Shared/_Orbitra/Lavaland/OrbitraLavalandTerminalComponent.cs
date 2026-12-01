using Robust.Shared.GameStates;

namespace Content.Shared._Orbitra.Lavaland;

/// <summary>Терминал для связи с экипажем экспедиции по каналу снабжения.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OrbitraLavalandTerminalComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public LavalandSide Side;

    [ViewVariables] public TimeSpan NextRequest;
}
