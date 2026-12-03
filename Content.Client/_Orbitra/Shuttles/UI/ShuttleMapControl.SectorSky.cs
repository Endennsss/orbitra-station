using System.Numerics;
using System.Runtime.InteropServices;
using Robust.Client.Graphics;
using Robust.Shared.Map;

#pragma warning disable IDE0130
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleMapControl
{
    private static readonly Color SkyUpperLeft = Color.FromHex("#152330");
    private static readonly Color SkyUpperRight = Color.FromHex("#0B131D");
    private static readonly Color SkyLowerLeft = Color.FromHex("#101923");
    private static readonly Color SkyLowerRight = Color.FromHex("#111B23");
    private static readonly Color DistantStar = Color.FromHex("#8CA5B6");
    private static readonly Color NearStar = Color.FromHex("#C3CED1");
    private static readonly Color WarmStar = Color.FromHex("#C1B8A7");

    private readonly List<DrawVertexUV2DColor> _sectorSky = new();
    private (MapId Map, Vector2i Size, Vector2 Offset, float Scale, float UiScale, Color Modulate)? _sectorSkyView;

    private void DrawSectorSky(DrawingHandleScreen handle)
    {
        var view = (ViewingMap, PixelSize, Offset, MinimapScale, UIScale, handle.Modulate);
        if (_sectorSkyView != view)
        {
            _sectorSkyView = view;
            _sectorSky.Clear();
            var tint = handle.Modulate;
            var upperLeft = new DrawVertexUV2DColor(Vector2.Zero, Vector2.Zero, SkyUpperLeft * tint);
            var upperRight = new DrawVertexUV2DColor(new Vector2(PixelWidth, 0), Vector2.Zero, SkyUpperRight * tint);
            var lowerLeft = new DrawVertexUV2DColor(new Vector2(0, PixelHeight), Vector2.Zero, SkyLowerLeft * tint);
            var lowerRight = new DrawVertexUV2DColor(PixelSize, Vector2.Zero, SkyLowerRight * tint);
            AddSkyTriangle(upperLeft, upperRight, lowerLeft);
            AddSkyTriangle(lowerLeft, upperRight, lowerRight);

            AddSectorDust(tint);
            AddSectorStars(spacing: 34f, depth: 0.13f, distant: true, tint);
            AddSectorStars(spacing: 73f, depth: 0.38f, distant: false, tint);
        }

        // Размер одного пакета Clyde ограничен и на очень больших мониторах поле может его превысить.
        var vertices = CollectionsMarshal.AsSpan(_sectorSky);
        while (!vertices.IsEmpty)
        {
            var count = Math.Min(8190, vertices.Length);
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, vertices[..count]);
            vertices = vertices[count..];
        }
    }

    // Дальняя полоса пыли рисуется вместе со звёздами и плавно смещается при прокрутке.
    private void AddSectorDust(Color tint)
    {
        if (PixelWidth == 0 || PixelHeight == 0)
            return;

        var dust = new Color(81, 103, 137) * tint;
        var shift = Offset * (MinimapScale * 0.045f);
        var phase = (float) (int) ViewingMap * 1.37f;
        const int strips = 16;
        var step = PixelWidth / (float) strips;
        var width = MathF.Max(70f * UIScale, PixelHeight * 0.24f);
        Vector2 Axis(float x)
        {
            var t = (x + shift.X) / MathF.Max(PixelHeight, 1);
            return new Vector2(x, PixelHeight * (0.50f + 0.24f * MathF.Sin(t * 2.4f + phase)
                + 0.04f * MathF.Sin(t * 5.2f - phase)) + shift.Y);
        }
        var previous = Axis(0);
        for (var i = 1; i <= strips; i++)
        {
            var current = Axis(i * step);
            for (var band = -2; band < 2; band++)
            {
                var low = Vector2.UnitY * (width * band / 2);
                var high = low + Vector2.UnitY * (width / 2);
                var a = dust.WithAlpha((2 - Math.Abs(band)) * 0.048f * tint.A);
                var b = dust.WithAlpha((2 - Math.Abs(band + 1)) * 0.048f * tint.A);
                var v0 = new DrawVertexUV2DColor(previous + low, Vector2.Zero, a);
                var v1 = new DrawVertexUV2DColor(current + low, Vector2.Zero, a);
                var v2 = new DrawVertexUV2DColor(previous + high, Vector2.Zero, b);
                var v3 = new DrawVertexUV2DColor(current + high, Vector2.Zero, b);
                AddSkyTriangle(v0, v1, v2);
                AddSkyTriangle(v2, v1, v3);
            }
            previous = current;
        }
    }

    private void AddSectorStars(float spacing, float depth, bool distant, Color tint)
    {
        // Камера сдвигает ближний слой сильнее дальнего. Размеры звёзд остаются экранными при любом зуме.
        var zoom = WorldMaxRange / WorldRange;
        var cell = spacing * UIScale * (1f + (zoom - 1f) * depth);
        var origin = MidPointVector + new Vector2(-Offset.X, Offset.Y) * (MinimapScale * depth);
        var min = ((-origin - new Vector2(3f * UIScale)) / cell).Floored();
        var max = (((Vector2) PixelSize - origin + new Vector2(3f * UIScale)) / cell).Floored();
        var salt = unchecked((uint) (int) ViewingMap * 0x85ebca6bu) ^ (distant ? 0x632be59bu : 0x9e3779b9u);
        for (var y = min.Y; y <= max.Y; y++)
        {
            for (var x = min.X; x <= max.X; x++)
            {
                var hash = StarHash(x, y, salt);
                if ((hash & 3) == 0)
                    continue;

                var offset = new Vector2((hash >> 2) & 1023, (hash >> 12) & 1023) / 1024f;
                var center = origin + (new Vector2(x, y) + offset) * cell;
                var light = ((hash >> 22) & 255) / 255f;
                var radius = (distant ? 1f + 0.55f * light : 1.55f + 0.85f * light) * UIScale;
                var opacity = distant ? 0.12f + light * 0.22f : 0.25f + light * 0.44f;
                var color = distant ? DistantStar : (hash >> 30) == 0 ? WarmStar : NearStar;
                AddSectorStar(center, radius, color.WithAlpha(opacity) * tint);
            }
        }
    }

    // Целочисленный хеш закрепляет звёзды за координатами сектора, включая отрицательные.
    private static uint StarHash(int x, int y, uint salt)
    {
        var bits = unchecked((uint) x * 0x8da6b343u ^ (uint) y * 0xd8163841u ^ salt);
        bits ^= bits >> 16;
        bits = unchecked(bits * 0x7feb352du);
        bits ^= bits >> 15;
        bits = unchecked(bits * 0x846ca68bu);
        return bits ^ (bits >> 16);
    }

    private void AddSectorStar(Vector2 center, float radius, Color color)
    {
        var edge = color.WithAlpha(0f);
        var core = new DrawVertexUV2DColor(center, Vector2.Zero, color);
        var top = new DrawVertexUV2DColor(center - Vector2.UnitY * radius, Vector2.Zero, edge);
        var right = new DrawVertexUV2DColor(center + Vector2.UnitX * radius, Vector2.Zero, edge);
        var bottom = new DrawVertexUV2DColor(center + Vector2.UnitY * radius, Vector2.Zero, edge);
        var left = new DrawVertexUV2DColor(center - Vector2.UnitX * radius, Vector2.Zero, edge);
        AddSkyTriangle(core, top, right);
        AddSkyTriangle(core, right, bottom);
        AddSkyTriangle(core, bottom, left);
        AddSkyTriangle(core, left, top);
    }

    private void AddSkyTriangle(DrawVertexUV2DColor a, DrawVertexUV2DColor b, DrawVertexUV2DColor c)
    {
        _sectorSky.Add(a);
        _sectorSky.Add(b);
        _sectorSky.Add(c);
    }
}
