using Content.Shared.Maps;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra.Shuttles;

[TestFixture]
public sealed class OrbitraShuttleCornerTileTest
{
    [Test]
    public async Task SavedCornersKeepTheirOrientationAndLattice()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var source = await pair.CreateTestMap(initialized: false);
        var maps = server.System<SharedMapSystem>();
        var tiles = server.ResolveDependency<ITileDefinitionManager>();
        var loader = server.System<MapLoaderSystem>();
        var floors = server.System<TileSystem>();
        string[] ids = ["OrbitraShuttleFloorCorner", "OrbitraReinforcedFloorCorner", "OrbitraPlatingCorner", "OrbitraLatticeCorner"];

        await server.WaitAssertion(() =>
        {
            for (var material = 0; material < ids.Length; material++)
            {
                var definition = (ContentTileDefinition) tiles[ids[material]];
                Assert.That(definition.AllowRotationMirror && definition.OrbitraDiagonalHull && !definition.EditorHidden);
                Assert.That(definition.MapAtmosphere, Is.EqualTo(material == 3));
                for (byte orientation = 0; orientation < 8; orientation++)
                {
                    var indices = new Vector2i(orientation, material);
                    maps.SetTile(source.Grid, indices, new Tile(definition.TileId, rotationMirroring: orientation));
                    Assert.That(maps.GetTileRef(source.Grid, indices).Tile.RotationMirroring, Is.EqualTo(orientation));
                }
            }

            var path = new ResPath("/orbitra-test-shuttle-corners.yml");
            Assert.That(loader.TrySaveGrid(source.Grid, path));
            maps.CreateMap(out var copyMap, runMapInit: false);
            try
            {
                Assert.That(loader.TryLoadGrid(copyMap, path, out var copy));
                var grid = copy!.Value;
                for (var material = 0; material < ids.Length; material++)
                {
                    for (byte orientation = 0; orientation < 8; orientation++)
                    {
                        var indices = new Vector2i(orientation, material);
                        string[] layers = material switch
                        {
                            0 or 1 => [ids[material], ids[2], ids[3]],
                            2 => [ids[2], ids[3]],
                            _ => [ids[3]],
                        };
                        foreach (var layer in layers)
                        {
                            var tile = maps.GetTileRef(grid, indices);
                            Assert.That(tiles[tile.Tile.TypeId].ID, Is.EqualTo(layer));
                            Assert.That(tile.Tile.RotationMirroring, Is.EqualTo(orientation), $"{ids[material]}, слой {layer}, клетка {indices}");
                            Assert.That(floors.DeconstructTile(tile, spawnItem: false));
                        }
                        Assert.That(maps.GetTileRef(grid, indices).Tile.IsEmpty);
                    }
                }
            }
            finally
            {
                maps.DeleteMap(copyMap);
            }
        });
        await pair.CleanReturnAsync();
    }
}
