using Content.Server._Orbitra.Expeditions;
using Content.Server._Orbitra.Lavaland;
using Content.Server._Orbitra.Shuttles;
using Content.Server.Shuttles.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class DockingSystem
{
    private List<Entity<DockingComponent>> GetAutomaticDockTargets(EntityUid grid)
    {
        var docks = GetDocks(grid);
        docks.RemoveAll(dock => HasComp<OrbitraLavalandReservedDockComponent>(dock)
            || HasComp<OrbitraExpeditionBerthComponent>(dock)
            || HasComp<OrbitraMedicalBerthComponent>(dock));
        return docks;
    }
}
