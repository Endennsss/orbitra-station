using Robust.Shared.Configuration;

namespace Content.Shared._Orbitra.Expeditions;

[CVarDefs]
public static class OrbitraExpeditionCVars
{
    public static readonly CVarDef<int> FirstMin = CVarDef.Create("orbitra.expedition_first_min_seconds", 720, CVar.SERVERONLY);
    public static readonly CVarDef<int> FirstMax = CVarDef.Create("orbitra.expedition_first_max_seconds", 1080, CVar.SERVERONLY);
    public static readonly CVarDef<int> IntervalMin = CVarDef.Create("orbitra.expedition_interval_min_seconds", 1200, CVar.SERVERONLY);
    public static readonly CVarDef<int> IntervalMax = CVarDef.Create("orbitra.expedition_interval_max_seconds", 1500, CVar.SERVERONLY);
    public static readonly CVarDef<float> Chance = CVarDef.Create("orbitra.expedition_signal_chance", 0.6f, CVar.SERVERONLY);
    public static readonly CVarDef<int> Limit = CVarDef.Create("orbitra.expedition_planet_limit", 3, CVar.SERVERONLY);
}
