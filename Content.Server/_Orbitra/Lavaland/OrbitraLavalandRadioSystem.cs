using Content.Server.Radio.EntitySystems;
using Content.Shared.Radio;
using Robust.Shared.Prototypes;

namespace Content.Server._Orbitra.Lavaland;

/// <summary>Передаёт сводки экспедиции и запросы эвакуации по каналу снабжения.</summary>
public sealed partial class OrbitraLavalandRadioSystem : EntitySystem
{
    [Dependency] private RadioSystem _radio = default!;

    internal static readonly ProtoId<RadioChannelPrototype> Supply = "Supply";

    public void Broadcast(EntityUid source, string message)
    {
        if (!TerminatingOrDeleted(source))
            _radio.SendRadioMessage(source, message, Supply, source);
    }
}
