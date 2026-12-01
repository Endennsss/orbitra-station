using System.Numerics;
using Content.Client.Parallax;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared._Orbitra.Graphics;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Orbitra.Expeditions;

/// <summary>Проецирует открытые планеты поверх звёзд, до тайлов грида и спрайтов.</summary>
internal sealed partial class OrbitraPlanetOverlay : Overlay
{
    private const float Horizon = 750f;
    private static readonly ProtoId<ShaderPrototype> Shader = "OrbitraExpeditionPlanet";
    private static readonly Vector4 OrbitRegion = new(-1.12f, -1.12f, 1.12f, 1.12f);
    private static readonly Vector2[] Disc = MakeDisc();
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    private readonly List<ShaderInstance> _shaders = new();
    private readonly DrawVertexUV2DColor[] _band = new DrawVertexUV2DColor[Disc.Length * 2];
    [Dependency] private IGameTiming _timing = default!;
    private ShaderInstance? _terrain;
    private ShaderInstance? _veil;
    private bool _shaderFailed;

    public OrbitraPlanetOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = ParallaxSystem.ParallaxZIndex + 1;
    }

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye is not { } eye || !_entities.TryGetComponent<OrbitraExpeditionSkyComponent>(args.MapUid, out var sky))
            return;

        var camera = eye.Position.Position + eye.Offset;
        var slot = 0;
        foreach (var planet in sky.Planets)
        {
            if (planet.Map != args.MapId ||
                !TryProject(camera, planet.Position, args.WorldBounds.Box.Size, eye.Zoom.Y, out var center, out var radius, out var alpha))
                continue;

            var extent = new Vector2(radius * OrbitRegion.Z);
            var bounds = new Box2(center - extent, center + extent);
            if (!bounds.Intersects(args.WorldAABB))
                continue;

            var shader = GetShader(slot++);
            if (shader == null)
            {
                DrawFallback(args.WorldHandle, center, radius, alpha, planet);
                continue;
            }

            SetPlanetParameters(shader, planet, OrbitRegion, alpha, 0f, false);
            args.WorldHandle.UseShader(shader);
            args.WorldHandle.DrawRect(bounds, Color.White);
            args.WorldHandle.UseShader(null);
        }
    }

    /// <summary>Сохраняет направление на точку карты. Далёкий диск смещается медленнее ближнего корпуса.</summary>
    internal static bool TryProject(Vector2 camera, Vector2 planet, Vector2 viewport, float zoom,
        out Vector2 center, out float radius, out float alpha)
    {
        var delta = planet - camera;
        var distance = delta.Length();
        center = camera + delta * (0.028f * zoom);
        radius = DiscRadius(viewport);
        alpha = Math.Clamp((Horizon - distance) / 65f, 0f, 1f);
        return distance < Horizon;
    }

    // В мире размеры даны в метрах видимой области, в посадочной сцене в пикселях экрана.
    internal static float DiscRadius(Vector2 viewport) => MathF.Min(viewport.X, viewport.Y) * 0.27f;

    internal void DrawDescent(DrawingHandleScreen handle, Vector2 viewport, OrbitraExpeditionFlight flight,
        OrbitraSurveyContact planet, bool foreground)
    {
        if (foreground && (!planet.HasAir || flight.Depth <= 0.3f))
            return;

        ref var pass = ref (foreground ? ref _veil : ref _terrain);
        if (ShadersEnabled)
            pass ??= CreateShader();
        if (!ShadersEnabled || pass == null)
        {
            if (!foreground)
                DrawFallback(handle, flight.Planet, flight.Radius, 1f, planet);
            return;
        }

        var lo = Vector2.Zero;
        var hi = viewport;
        if (foreground)
        {
            // Повторно считаем облака только там, где они могут закрывать корпус и сопла.
            var extent = new Vector2(flight.Size * 1.4f);
            lo = Vector2.Max(lo, flight.Ship - extent);
            hi = Vector2.Min(hi, flight.Ship + extent);
        }
        var topLeft = (lo - flight.Planet) / flight.Radius;
        var bottomRight = (hi - flight.Planet) / flight.Radius;
        var region = new Vector4(topLeft.X, -bottomRight.Y, bottomRight.X, -topLeft.Y);
        // Облака перед корпусом слегка затеняют его, пока он различим на фоне поверхности.
        SetPlanetParameters(pass, planet, region, foreground ? 0.35f : 1f, flight.Depth, foreground);
        handle.UseShader(pass);
        handle.DrawRect(new UIBox2(lo, hi), Color.White);
        handle.UseShader(null);
    }

    private static int BiomeIndex(OrbitraSurveyContact planet) =>
        planet.Biome switch { "Grasslands" => 1, "Snow" => 2, "Lava" => 3, _ => 0 };

    private void SetPlanetParameters(ShaderInstance shader, OrbitraSurveyContact planet, Vector4 region,
        float opacity, float depth, bool foreground)
    {
        var bits = unchecked((uint) planet.Seed);
        shader.SetParameter("seed", new Vector2(bits & 0xffff, bits >> 16) / 65535f);
        shader.SetParameter("biome", BiomeIndex(planet));
        shader.SetParameter("has_air", planet.HasAir);
        shader.SetParameter("region", region);
        shader.SetParameter("opacity", opacity);
        shader.SetParameter("depth", depth);
        shader.SetParameter("foreground", foreground);
        var phase = _config.GetCVar(CCVars.ReducedMotion) ? 0f : (float) ((_timing.CurTime.TotalSeconds * 0.016) % (Math.Tau * 10));
        shader.SetParameter("phase", phase);
    }

    private bool ShadersEnabled => !_shaderFailed && !_config.GetCVar(CCVars.ParallaxLowQuality) &&
        _config.GetCVar(OrbitraParallaxCVars.ProceduralParallax);

    private ShaderInstance? GetShader(int slot)
    {
        if (!ShadersEnabled)
            return null;
        if (slot < _shaders.Count)
            return _shaders[slot];
        var shader = CreateShader();
        if (shader != null)
            _shaders.Add(shader);
        return shader;
    }

    private ShaderInstance? CreateShader()
    {
        if (!_prototypes.TryIndex(Shader, out var prototype))
        {
            _shaderFailed = true;
            return null;
        }
        try
        {
            // Clyde откладывает команды отрисовки, поэтому видимые одновременно планеты не делят параметры.
            return prototype.InstanceUnique();
        }
        catch (Exception e)
        {
            _shaderFailed = true;
            Logger.GetSawmill("orbitra.expedition").Warning($"Не удалось загрузить шейдер планеты: {e.Message}");
            return null;
        }
    }

    private void DrawFallback(DrawingHandleBase handle, Vector2 center, float radius, float alpha, OrbitraSurveyContact planet)
    {
        var day = Color.FromSrgb(BiomeIndex(planet) switch
            { 1 => Color.SeaGreen, 2 => Color.LightSteelBlue, 3 => Color.Sienna, _ => Color.SlateGray });
        var night = day * Color.FromSrgb(Color.DimGray);
        var yAxis = handle is DrawingHandleScreen ? -1f : 1f;
        var sun = Vector3.Normalize(new Vector3(0.87f, 0.32f, 0.36f));
        // Полосы образуют общую сферу и дают плавный терминатор даже без процедурного шейдера.
        for (var ring = 0; ring < 8; ring++)
        {
            for (var side = 0; side < 2; side++)
            {
                var angle = (ring + side) * (MathF.PI / 16f);
                var r = MathF.Sin(angle);
                var z = MathF.Cos(angle);
                for (var i = 0; i < Disc.Length; i++)
                {
                    var xy = Disc[i] * r;
                    var diffuse = MathF.Max(0f, Vector3.Dot(new Vector3(xy, z), sun));
                    var color = Color.InterpolateBetween(night, day, diffuse).WithAlpha(alpha);
                    _band[2 * i + side] = new(center + new Vector2(xy.X, xy.Y * yAxis) * radius, Vector2.Zero, color);
                }
            }
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, _band);
        }
    }

    private static Vector2[] MakeDisc()
    {
        var vertices = new Vector2[49];
        for (var i = 0; i < vertices.Length; i++)
        {
            var angle = MathF.Tau * i / (vertices.Length - 1);
            vertices[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
        return vertices;
    }

    protected override void DisposeBehavior()
    {
        _terrain?.Dispose();
        _veil?.Dispose();
        foreach (var shader in _shaders)
            shader.Dispose();
        base.DisposeBehavior();
    }
}
