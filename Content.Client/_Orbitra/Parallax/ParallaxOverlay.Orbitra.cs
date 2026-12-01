using System.Numerics;
using Content.Client._Orbitra.Parallax;
using Content.Shared.Shuttles.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;

// Расширение находится в папке Orbitra, чтобы не разносить интеграцию по апстриму.
#pragma warning disable IDE0130
namespace Content.Client.Parallax;

public sealed partial class ParallaxOverlay
{
    private readonly IEyeManager _orbitraEye = IoCManager.Resolve<IEyeManager>();
    private readonly IPlayerManager _orbitraPlayer = IoCManager.Resolve<IPlayerManager>();
    private OrbitraSkyRenderer? _orbitraSky;
    private OrbitraSkyRenderer OrbitraSky => _orbitraSky ??= new OrbitraSkyRenderer();

    private void DrawWorldSky(in OverlayDrawArgs args)
    {
        var eye = args.Viewport.Eye;
        var view = new OrbitraSkyView(args.Viewport.Size, args.MapId, eye?.Position.Position ?? Vector2.Zero,
            eye?.Offset ?? Vector2.Zero, eye?.Rotation ?? Angle.Zero, args.WorldBounds);
        var warp = _entManager.HasComponent<FTLMapComponent>(args.MapUid)
            ? OrbitraWarpMotion.Sample(GetOrbitraFlight(args), _timing.CurTime)
            : ((float Speed, float Distance)?) null;
        DrawMapSky(args.WorldHandle, view, _parallax.GetParallax(args.MapUid), OrbitraSky, warp);
    }

    private FTLComponent? GetOrbitraFlight(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye != _orbitraEye.CurrentEye ||
            !_entManager.TryGetComponent<TransformComponent>(_orbitraPlayer.LocalEntity, out var viewer) ||
            viewer.MapUid != args.MapUid || viewer.GridUid is not { } grid ||
            !_entManager.TryGetComponent<FTLComponent>(grid, out var flight))
        {
            return null;
        }

        return flight;
    }

    protected override void DisposeBehavior()
    {
        _orbitraSky?.Dispose();
        base.DisposeBehavior();
    }
}
