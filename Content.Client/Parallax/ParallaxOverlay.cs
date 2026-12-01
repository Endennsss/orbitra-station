using System.Numerics;
using Content.Client._Orbitra.Parallax; // Orbitra-Edit
using Content.Client.Parallax.Managers;
using Content.Shared.CCVar;
using Content.Shared.Parallax.Biomes;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Parallax;

public sealed partial class ParallaxOverlay : Overlay
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IParallaxManager _manager = default!;
    private readonly SharedMapSystem _mapSystem;
    private readonly ParallaxSystem _parallax;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public ParallaxOverlay()
    {
        ZIndex = ParallaxSystem.ParallaxZIndex;
        IoCManager.InjectDependencies(this);
        _mapSystem = _entManager.System<SharedMapSystem>();
        _parallax = _entManager.System<ParallaxSystem>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace || _entManager.HasComponent<BiomeComponent>(_mapSystem.GetMapOrInvalid(args.MapId)))
            return false;

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace)
            return;

        DrawWorldSky(args); // Orbitra-Edit
    }

    // Orbitra edit start
    internal void DrawMapSky(DrawingHandleWorld worldHandle, in OrbitraSkyView view, string parallax,
        OrbitraSkyRenderer renderer, (float Speed, float Distance)? warp = null)
    {
        if (!_configurationManager.GetCVar(CCVars.ParallaxEnabled))
            return;

        if ((parallax == "Default" || warp != null) &&
            renderer.TryDrawWorld(worldHandle, view, _manager.ParallaxAnchor, OrbitraSkyLayer.Full,
                warp?.Speed ?? 0f, warp?.Distance ?? 0f))
            return;

        var position = view.Position;
        var worldAabb = view.Bounds.CalcBoundingBox();
        var layers = _manager.GetParallaxLayers(parallax);
        // Orbitra edit end
        var realTime = (float) _timing.RealTime.TotalSeconds;
        OrbitraSkyLayer? orbitraLayerDrawn = null; // Orbitra-Edit

        foreach (var layer in layers)
        {
            // Orbitra added start - сохраняем порядок авторских слоёв при замене звёзд.
            if (layer.Config.OrbitraSky is { } sky && sky != OrbitraSkyLayer.Accents &&
                (orbitraLayerDrawn == sky || renderer.TryDrawWorld(worldHandle, view, _manager.ParallaxAnchor, sky)))
            {
                orbitraLayerDrawn = sky;
                continue;
            }
            // Orbitra added end

            ShaderInstance? shader;

            if (!string.IsNullOrEmpty(layer.Config.Shader))
                shader = _prototypeManager.Index<ShaderPrototype>(layer.Config.Shader).Instance();
            else
                shader = null;

            worldHandle.UseShader(shader);
            var tex = layer.Texture;

            // Size of the texture in world units.
            var size = (tex.Size / (float) EyeManager.PixelsPerMeter) * layer.Config.Scale;

            // The "home" position is the effective origin of this layer.
            // Parallax shifting is relative to the home, and shifts away from the home and towards the Eye centre.
            // The effects of this are such that a slowness of 1 anchors the layer to the centre of the screen, while a slowness of 0 anchors the layer to the world.
            // (For values 0.0 to 1.0 this is in effect a lerp, but it's deliberately unclamped.)
            // The ParallaxAnchor adapts the parallax for station positioning and possibly map-specific tweaks.
            var home = layer.Config.WorldHomePosition + _manager.ParallaxAnchor;
            var scrolled = layer.Config.Scrolling * realTime;

            // Origin - start with the parallax shift itself.
            var originBL = (position - home) * layer.Config.Slowness + scrolled;

            // Place at the home.
            originBL += home;

            // Adjust.
            originBL += layer.Config.WorldAdjustPosition;

            // Centre the image.
            originBL -= size / 2;

            if (layer.Config.Tiled)
            {
                // Remove offset so we can floor.
                var flooredBL = worldAabb.BottomLeft - originBL;

                // Floor to background size.
                flooredBL = (flooredBL / size).Floored() * size;

                // Re-offset.
                flooredBL += originBL;

                for (var x = flooredBL.X; x < worldAabb.Right; x += size.X)
                {
                    for (var y = flooredBL.Y; y < worldAabb.Top; y += size.Y)
                    {
                        worldHandle.DrawTextureRect(tex, Box2.FromDimensions(new Vector2(x, y), size));
                    }
                }
            }
            else
            {
                worldHandle.DrawTextureRect(tex, Box2.FromDimensions(originBL, size));
            }

            // Orbitra added start
            if (layer.Config.OrbitraSky == OrbitraSkyLayer.Accents)
                renderer.TryDrawWorld(worldHandle, view, _manager.ParallaxAnchor, OrbitraSkyLayer.Accents);
            // Orbitra added end
        }
    }
}

