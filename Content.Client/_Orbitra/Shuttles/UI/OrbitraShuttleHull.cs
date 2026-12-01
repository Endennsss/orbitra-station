using System.Numerics;
using Content.Client.Shuttles.UI;

namespace Content.Client._Orbitra.Shuttles.UI;

/// <summary>Строит заливку и внешний контур грида для навигации и стыковки.</summary>
internal sealed class OrbitraShuttleHull
{
    // Углы идут против часовой стрелки от юго-западного. Сторона i ведёт из угла i в следующий.
    private static readonly Vector2i[] Corners = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
    private static readonly Vector2i[] Neighbors = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
    private const int NoMissingCorner = 4;
    private readonly Dictionary<Vector2i, int> _tiles = new();
    private readonly HashSet<(Vector2i Start, Vector2i Step)> _edges = new();

    public void Clear() => _tiles.Clear();

    public void AddTile(Vector2i indices, byte? rotationMirroring)
    {
        var missing = NoMissingCorner;
        if (rotationMirroring is { } transform)
        {
            // У исходного спрайта срезан северо-восток. Как в рендере пола, отражаем по X после поворота.
            missing = (2 + transform) & 3;
            if ((transform & 4) != 0)
                missing ^= 1;
        }

        _tiles.Add(indices, missing);
    }

    public void Build(GridDrawData mesh, float tileSize)
    {
        var vertices = mesh.Vertices;
        vertices.Clear();
        _edges.Clear();
        foreach (var (position, missing) in _tiles)
        {
            // Вершины обеих половин идут в одном направлении, чтобы заливка совпадала с контуром.
            if (missing == NoMissingCorner)
            {
                AddTriangle(vertices, position, tileSize, 0, 1, 2);
                AddTriangle(vertices, position, tileSize, 2, 3, 0);
            }
            else
            {
                AddTriangle(vertices, position, tileSize, (missing + 1) & 3, (missing + 2) & 3, (missing + 3) & 3);
            }

            for (var i = 0; i < Corners.Length; i++)
            {
                if (i == missing)
                    continue;

                var start = position + Corners[i];
                var endIndex = (i + 1) & 3;
                if (endIndex == missing)
                    endIndex = (endIndex + 1) & 3;
                else if (_tiles.TryGetValue(position + Neighbors[i], out var neighbor))
                {
                    // Сосед скрывает общую грань, только если его материал доходит до обоих её концов.
                    if (neighbor != ((i + 2) & 3) && neighbor != ((i + 3) & 3))
                        continue;
                }

                _edges.Add((start, position + Corners[endIndex] - start));
            }
        }

        mesh.EdgeIndex = vertices.Count;
        // Выводим каждую непрерывную прямую единожды, включая диагонали из нескольких плиток.
        foreach (var (start, step) in _edges)
        {
            if (_edges.Contains((start - step, step)))
                continue;

            var end = start + step;
            while (_edges.Contains((end, step)))
                end += step;
            vertices.Add((Vector2) start * tileSize);
            vertices.Add((Vector2) end * tileSize);
        }
    }

    private static void AddTriangle(List<Vector2> vertices, Vector2i position, float size, int a, int b, int c)
    {
        vertices.Add((Vector2) (position + Corners[a]) * size);
        vertices.Add((Vector2) (position + Corners[b]) * size);
        vertices.Add((Vector2) (position + Corners[c]) * size);
    }
}
