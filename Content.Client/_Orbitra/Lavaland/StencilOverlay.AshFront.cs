using System.Numerics;
using Content.Shared._Orbitra.Lavaland;
using Content.Shared.CCVar;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Weather;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Client.Overlays;

public sealed partial class StencilOverlay
{
    [Dependency] private IConfigurationManager _configuration = default!;
    private static readonly ProtoId<ShaderPrototype> AshFrontShader = "OrbitraAshFront";
    private ShaderInstance? _ashShader;

    private bool HasWeatherInView(Box2 view, HashSet<Entity<WeatherStatusEffectComponent, StatusEffectComponent>> weathers)
    {
        foreach (var (uid, _, status) in weathers)
        {
            if (!_entManager.TryGetComponent(uid, out OrbitraAshBandComponent? ash) ||
                GetFootprint(ash, status).Bounds.Intersects(view))
                return true;
        }

        return false;
    }

    private OrbitraAshFootprint GetFootprint(OrbitraAshBandComponent ash, StatusEffectComponent effect) =>
        ash.Footprint(OrbitraAshFootprint.Progress(_timing.CurTime, effect.StartEffectTime, effect.Duration));

    /// <summary>Рисует пепел только в видимой части фронта через общую маску крыш.</summary>
    private bool DrawAshFront(DrawingHandleWorld world, EntityUid weather, StatusEffectComponent effect, Box2 view, float alpha)
    {
        if (!_entManager.TryGetComponent(weather, out OrbitraAshBandComponent? ash))
            return false;

        var band = GetFootprint(ash, effect);
        var area = band.Bounds;
        if (alpha <= 0f || !area.Intersects(view))
            return true;

        var shader = _ashShader ??= _protoManager.Index(AshFrontShader).InstanceUnique();
        var reduced = _configuration.GetCVar(CCVars.ReducedMotion);
        shader.SetParameter("wind", band.Travel);
        shader.SetParameter("center", band.Center);
        shader.SetParameter("band_shape", new Vector3(
            OrbitraAshFootprint.HalfWidth, OrbitraAshFootprint.HalfLength, OrbitraAshFootprint.Feather));
        shader.SetParameter("storm_time", reduced ? 0f : (float) (_timing.CurTime - effect.StartEffectTime).TotalSeconds);
        shader.SetParameter("storm_alpha", alpha);
        shader.SetParameter("reduced_motion", reduced);
        world.UseShader(shader);
        world.DrawRect(area.Intersect(view), Color.White);
        world.UseShader(null);
        return true;
    }
}
