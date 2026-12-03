using System.Numerics;
using Content.Client._Orbitra.Mapping;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Placement;
using Robust.Client.Placement.Modes;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra.Mapping;

[TestFixture]
public sealed class OrbitraTilePreviewTest
{
    [Test]
    public async Task BrushShowsThePlacedVariantAndOrientation()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var placement = client.ResolveDependency<IPlacementManager>();
        var tiles = client.ResolveDependency<ITileDefinitionManager>();
        var resources = client.ResolveDependency<IResourceCache>();
        var preview = client.System<OrbitraTilePreviewSystem>();
        var sprites = client.System<SpriteSystem>();

        await client.WaitAssertion(() =>
        {
            var oldDirection = placement.Direction;
            var oldMirrored = placement.Mirrored;
            try
            {
                var tile = tiles["OrbitraLatticeCorner"];
                var sprite = SelectTile(tile);
                Assert.That(sprites.TryGetLayer(sprite.AsNullable(), 0, out var layer, true), Is.True);
                Assert.That(layer!.Texture, Is.TypeOf<AtlasTexture>());
                var atlas = (AtlasTexture) layer.Texture!;
                Assert.That(atlas.SourceTexture, Is.SameAs(resources.GetResource<TextureResource>(tile.Sprite!.Value).Texture));
                Assert.That(atlas.SubRegion, Is.EqualTo(new UIBox2(0, 0, 32, 32)));

                // Точка вне осей и диагоналей различает все восемь ориентаций.
                var point = new Vector2(1, 2);
                (Direction Direction, Vector2 Expected)[] rotations =
                [
                    (Direction.South, point),
                    (Direction.East, new Vector2(-2, 1)),
                    (Direction.North, -point),
                    (Direction.West, new Vector2(2, -1)),
                ];
                foreach (var (direction, rotated) in rotations)
                {
                    placement.Direction = direction;
                    foreach (var mirror in new[] { false, true })
                    {
                        placement.Mirrored = mirror;
                        preview.FrameUpdate(0);
                        var expected = mirror ? new Vector2(-rotated.X, rotated.Y) : rotated;
                        CheckPoint(sprite.Comp, point, expected);
                        Assert.That(layer.Texture, Is.SameAs(atlas));
                    }
                }

                var floor = tiles["FloorSteel"];
                var fixedSprite = SelectTile(floor);
                CheckPoint(fixedSprite.Comp, point, point);
                Assert.That(sprites.TryGetLayer(fixedSprite.AsNullable(), 0, out var fixedLayer, true), Is.True);
                Assert.That(fixedLayer!.Texture, Is.SameAs(resources.GetResource<TextureResource>(floor.Sprite!.Value).Texture));
            }
            finally
            {
                placement.Clear();
                placement.Direction = oldDirection;
                placement.Mirrored = oldMirrored;
            }
        });
        await pair.CleanReturnAsync();

        Entity<SpriteComponent> SelectTile(ITileDefinition tile)
        {
            placement.BeginPlacing(new PlacementInformation
            {
                IsTile = true,
                TileType = tile.TileId,
                PlacementOption = nameof(AlignTileAny),
            });
            preview.FrameUpdate(0);
            var uid = placement.CurrentMode!.pManager.CurrentPlacementOverlayEntity!.Value;
            return (uid, client.EntMan.GetComponent<SpriteComponent>(uid));
        }

        void CheckPoint(SpriteComponent sprite, Vector2 point, Vector2 expected)
        {
            var brush = Matrix3Helpers.CreateTransform(Vector2.Zero, placement.Direction.ToAngle());
            var actual = Vector2.Transform(point, sprite.LocalMatrix * brush);
            Assert.That(Vector2.Distance(actual, expected), Is.LessThan(0.001f),
                $"{placement.Direction}, mirror={placement.Mirrored}, {actual} != {expected}");
        }
    }
}
