using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Placement;
using Robust.Client.ResourceManagement;
using Robust.Shared.Map;

namespace Content.Client._Orbitra.Mapping;

/// <summary>Показывает выбранный тайл в штатной кисти редактора, в том числе при рисовании линий и прямоугольников.</summary>
public sealed partial class OrbitraTilePreviewSystem : EntitySystem
{
    [Dependency] private IPlacementManager _placement = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private SpriteSystem _sprites = default!;

    private EntityUid? _preview;
    private Direction _direction;
    private bool _mirrored;

    public override void FrameUpdate(float frameTime)
    {
        if (!_placement.IsActive || _placement.CurrentPermission is not { IsTile: true, UseEditorContext: true, TileType: > 0 } permission ||
            _placement.CurrentMode is not {} mode || mode.pManager.Hijack != null ||
            mode.pManager.CurrentPlacementOverlayEntity is not {} uid)
            return;

        var direction = _placement.Direction;
        var mirrored = _placement.Mirrored;
        if (_preview == uid && _direction == direction && _mirrored == mirrored)
            return;

        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        var definition = _tiles[permission.TileType];
        if (_preview != uid && definition.Sprite is {} path)
        {
            var texture = _resources.GetResource<TextureResource>(path).Texture;
            // Редактор ставит нулевой вариант, занимающий первый квадрат в полосе текстур.
            if (definition.Variants > 1)
                texture = new AtlasTexture(texture, new UIBox2(0, 0, EyeManager.PixelsPerMeter, EyeManager.PixelsPerMeter));

            _sprites.LayerSetTexture((uid, sprite), 0, texture);
            mode.ValidPlaceColor = new Color(158, 232, 255, 215);
        }

        _preview = uid;
        _direction = direction;
        _mirrored = mirrored;
        if (definition.Sprite == null)
            return;

        var turns = definition.AllowRotationMirror ? Tile.DirectionToByte(direction) : 0;
        // Кисть уже поворачивает спрайт вместе с гридом и выбранным направлением.
        _sprites.SetRotation((uid, sprite), Angle.FromDegrees(turns * 90) - direction.ToAngle());
        // Отражение тайла в рендерере пола горизонтально относительно грида после поворота.
        var scale = Vector2.One;
        if (mirrored && definition.AllowRotationMirror)
            scale = turns % 2 == 0 ? new Vector2(-1, 1) : new Vector2(1, -1);
        _sprites.SetScale((uid, sprite), scale);
    }
}
