using System.Linq;
using System.Numerics;
using Content.Shared._Orbitra.Expeditions;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Client._Orbitra.Expeditions;

/// <summary>Показывает экипажу общую фазу полёта до смены карты. Время сцены не управляет перемещением грида.</summary>
public sealed partial class OrbitraExpeditionVisualSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private ILocalizationManager _loc = default!;

    private OrbitraPlanetOverlay _planets = default!;
    private OrbitraExpeditionSceneView? _view;
    private OrbitraExpeditionSceneEvent? _scene;
    private EntityUid _viewer;
    private EntityUid _ship;
    private MapId _origin;
    private TimeSpan _timeout;
    private TimeSpan? _reveal;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<OrbitraExpeditionSceneEvent>(OnStart);
        SubscribeNetworkEvent<OrbitraExpeditionSceneEndEvent>(OnAbort);
        _planets = new OrbitraPlanetOverlay();
        _overlays.AddOverlay(_planets);
    }

    private void OnStart(OrbitraExpeditionSceneEvent args)
    {
        if (_players.LocalEntity is not { } viewer || !TryGetEntity(args.Ship, out var ship) || ship is not { } uid ||
            !TryComp(viewer, out TransformComponent? passenger) || passenger.GridUid != uid ||
            !TryComp<MapGridComponent>(uid, out var grid) || _timing.CurTime - args.Start >= args.Duration)
            return;

        CloseScene();
        _ship = uid;
        _viewer = viewer;
        _origin = passenger.MapID;
        _scene = args;
        _timeout = _timing.RealTime + args.Duration + TimeSpan.FromSeconds(2);
        OrbitraSurveyContact? destination = null;
        if (TryComp<OrbitraExpeditionShipComponent>(uid, out var hull))
        {
            var origin = _transform.GetWorldPosition(uid);
            destination = hull.Contacts.Where(c => c.Name == args.PlanetName &&
                    (args.Landing ? c.Map == passenger.MapID : c.Seed == hull.SurfaceSeed))
                .MinBy(c => Vector2.DistanceSquared(c.Position, origin));
        }

        _view = new OrbitraExpeditionSceneView(_clyde, _planets, destination, _maps, (uid, grid), args.PlanetName,
            _loc.GetString(args.Landing ? "orbitra-expedition-scene-landing" : "orbitra-expedition-scene-launch"), args.Landing, args.OrbitParallax);
        _ui.PopupRoot.AddChild(_view);
        LayoutContainer.SetAnchorPreset(_view, LayoutContainer.LayoutPreset.Wide);
        UpdateScene();
    }

    private void OnAbort(OrbitraExpeditionSceneEndEvent args)
    {
        if (_scene?.Ship == args.Ship)
            CloseScene();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        UpdateScene();
    }

    private void UpdateScene()
    {
        if (_scene == null || _view == null)
            return;
        if (_timing.RealTime >= _timeout || _players.LocalEntity != _viewer ||
            !TryComp(_viewer, out TransformComponent? passenger) || passenger.GridUid != _ship ||
            !TryComp<MapGridComponent>(_ship, out var grid) || !TryComp(_ship, out TransformComponent? shipTransform))
        {
            CloseScene();
            return;
        }

        var seconds = (float) (_timing.CurTime - _scene.Start).TotalSeconds;
        var reduced = _config.GetCVar(CCVars.ReducedMotion);
        // Смена карты приходит с сетевым состоянием грида. Задержка пакета не должна на миг показывать старую карту.
        if (shipTransform.MapID != _origin)
            _reveal ??= _timing.RealTime;
        if (_reveal is { } revealed)
        {
            var elapsed = (float) (_timing.RealTime - revealed).TotalSeconds;
            var fade = elapsed / 0.4f;
            _view.Visible = true;
            if (fade >= 1f)
                CloseScene();
            else
                _view.UpdateFade(1f, 1f, fade);
            return;
        }

        // В режиме уменьшенного движения игрок остаётся у своего экрана до короткого затемнения перед переносом.
        var duration = (float) _scene.Duration.TotalSeconds;
        if (reduced || !_view.HasDestination)
        {
            _view.Visible = seconds >= duration - 0.55f;
            _view.UpdateFade(1f, SmoothStep((seconds - duration + 0.45f) / 0.25f), 1f - SmoothStep((seconds - duration + 0.55f) / 0.3f));
            return;
        }

        _view.Visible = true;
        var (_, rotation, world) = _transform.GetWorldPositionRotationMatrix(shipTransform);
        _view.Camera.Position = new MapCoordinates(Vector2.Transform(grid.LocalAABB.Center, world), _origin);
        _view.Camera.Rotation = -rotation;
        _view.Progress = seconds / (duration - 0.48f);
        _view.UpdateFade(SmoothStep((seconds - duration + 0.46f) / 0.40f),
            SmoothStep((seconds - duration + 0.44f) / 0.35f), 0f);
    }

    private static float SmoothStep(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private void CloseScene()
    {
        _view?.Orphan();
        _view = null;
        _scene = null;
        _reveal = null;
    }

    public override void Shutdown()
    {
        CloseScene();
        _overlays.RemoveOverlay(_planets);
        _planets.Dispose();
        base.Shutdown();
    }
}
