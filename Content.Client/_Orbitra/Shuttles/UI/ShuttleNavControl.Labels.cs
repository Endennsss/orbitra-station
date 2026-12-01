using System.Numerics;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    private readonly List<UIBox2> _helmLabels = new();

    // У границы экрана несколько транспондеров могут оказаться почти на одном направлении.
    private bool PlaceHelmLabel(ref Vector2 label, ref Vector2 coords, Vector2 nameSize, Vector2 coordsSize)
    {
        var size = new Vector2(MathF.Max(nameSize.X, coordsSize.X), nameSize.Y + coordsSize.Y);
        var left = Math.Clamp(label.X + (nameSize.X - size.X) / 2f, 0, MathF.Max(0, PixelWidth - size.X));
        var step = size.Y + 2 * UIScale;
        var maxY = MathF.Max(0, PixelHeight - size.Y);
        for (var i = 0; i < 9; i++)
        {
            var row = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
            var top = Math.Clamp(label.Y + row * step, 0, maxY);
            var candidate = UIBox2.FromDimensions(new Vector2(left, top), size);
            var occupied = false;
            foreach (var other in _helmLabels)
            {
                if (!candidate.Intersects(other))
                    continue;
                occupied = true;
                break;
            }

            if (occupied)
                continue;

            _helmLabels.Add(candidate);
            label = new Vector2(left + (size.X - nameSize.X) / 2f, top);
            coords = new Vector2(left + (size.X - coordsSize.X) / 2f, top + nameSize.Y);
            return true;
        }
        return false;
    }
}
