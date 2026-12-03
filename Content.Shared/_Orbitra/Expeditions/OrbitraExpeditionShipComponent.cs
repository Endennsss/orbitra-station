using Robust.Shared.GameStates;

namespace Content.Shared._Orbitra.Expeditions;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OrbitraExpeditionShipComponent : Component
{
    [ViewVariables] public EntityUid? Station;
    [ViewVariables] public EntityUid? SurfaceStation;

    [AutoNetworkedField] public List<OrbitraSurveyContact> Contacts = new();
    [AutoNetworkedField] public bool Visiting;
    [AutoNetworkedField] public OrbitraSurveyContact? SurfaceContact;
    [AutoNetworkedField] public int? SurfaceSeed;
    [AutoNetworkedField] public int SurfaceVisit;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class OrbitraExpeditionConsoleComponent : Component;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OrbitraExpeditionSkyComponent : Component
{
    [AutoNetworkedField] public List<OrbitraSurveyContact> Planets = new();
}
