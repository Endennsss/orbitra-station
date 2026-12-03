using Content.Shared._Orbitra.Particles;
using Content.Shared.GameTicking;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;
using Robust.Shared.Containers;
using Robust.Client.Player;
using Robust.Shared.Map;

namespace Content.Client._Orbitra.Particles;

/// <summary>Управляет одним импульсом света на оружие.</summary>
public sealed partial class OrbitraGunEffectsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IPlayerManager _player = default!;

    private readonly Dictionary<EntityUid, ShotState> _shots = new();
    private readonly List<EntityUid> _expired = new();
    private EntityUid? _viewerMap;

    public override void Initialize()
    {
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(_ => Clear());
    }

    /// <summary>Вызывается один раз из штатной ветки вспышки для локального или удалённого выстрела.</summary>
    public void ObserveShot(EntityUid gun, EntityUid source, Angle angle, string flash)
    {
        if (TerminatingOrDeleted(gun) || TerminatingOrDeleted(source) || HasComp<PointLightComponent>(gun))
            return;
        if (source == gun && _container.TryGetContainingContainer(gun, out var container))
            source = container.Owner;
        if (!_shots.TryGetValue(gun, out var shot))
        {
            if (_shots.Count >= 128)
                return;
            shot = new ShotState();
            _shots.Add(gun, shot);
        }
        // Вспышка живёт на клиентской сущности. Сетевой состав оружия задаёт сервер.
        if (shot.Lamp is not {} lamp || TerminatingOrDeleted(lamp))
            shot.Lamp = lamp = Spawn(null, new EntityCoordinates(source, default));
        else if (shot.Source != source)
            _transform.SetCoordinates(lamp, new EntityCoordinates(source, default));

        TryComp<OrbitraGunEffectsComponent>(gun, out var profile);
        var now = _timing.RealTime;
        shot.Last = now;
        shot.Source = source;
        shot.Energy = Math.Clamp(profile?.Energy ?? 3f, 0, 8);
        var light = EnsureComp<PointLightComponent>(lamp);
        _light.SetColor(lamp, flash == "MuzzleFlashEffect" ? profile?.Color ?? FlashColor(flash) : FlashColor(flash), light);
        _light.SetRadius(lamp, Math.Clamp(profile?.Radius ?? 1.5f, 0.1f, 3f), light);
        _light.SetEnergy(lamp, shot.Energy, light);
        _light.SetEnabled(lamp, true, light);
    }

    public static Color FlashColor(string flash) => flash switch
    {
        "MuzzleFlashEffectOmnilaser" => Color.FromHex("#AAE8FF"),
        "MuzzleFlashEffectHeavyLaser" => Color.FromHex("#FF7060"),
        _ => Color.FromHex("#FFE3A0"),
    };

    public override void FrameUpdate(float frameTime)
    {
        EntityUid? map = _player.LocalEntity is { } viewer && TryComp(viewer, out TransformComponent? viewerTransform)
            ? viewerTransform.MapUid : null;
        if (map != _viewerMap)
        {
            Clear();
            _viewerMap = map;
        }
        _expired.Clear();
        foreach (var (gun, shot) in _shots)
        {
            var elapsed = (_timing.RealTime - shot.Last).TotalSeconds;
            if (TerminatingOrDeleted(gun) || TerminatingOrDeleted(shot.Source) || elapsed > 1.5)
            {
                _expired.Add(gun);
                continue;
            }
            if (shot.Lamp is {} lamp && TryComp<PointLightComponent>(lamp, out var light) && light.Enabled)
            {
                _light.SetEnergy(lamp, shot.Energy * Math.Max(0, 1f - (float) elapsed / 0.1f), light);
                _light.SetEnabled(lamp, elapsed < 0.1, light);
            }

        }
        foreach (var gun in _expired)
        {
            RemoveLight(_shots[gun]);
            _shots.Remove(gun);
        }
    }

    private void RemoveLight(ShotState shot)
    {
        if (shot.Lamp is {} lamp && !TerminatingOrDeleted(lamp))
            QueueDel(lamp);
    }

    private void Clear()
    {
        foreach (var shot in _shots.Values)
            RemoveLight(shot);
        _shots.Clear();
    }

    public override void Shutdown()
    {
        Clear();
        base.Shutdown();
    }

    private sealed class ShotState
    {
        public EntityUid? Lamp;
        public EntityUid Source;
        public TimeSpan Last;
        public float Energy;
    }
}
