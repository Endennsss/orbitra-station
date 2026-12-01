using System.Numerics;
using Robust.Client.UserInterface;

namespace Content.Client._Orbitra.Shuttles.UI;

/// <summary>Размещает приборный отсек справа от экрана или под ним в узком окне.</summary>
[Virtual]
public class OrbitraHelmLayout : Control
{
    private const float Gap = 6f;

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var width = float.IsFinite(availableSize.X) ? availableSize.X : 960f;
        var height = float.IsFinite(availableSize.Y) ? availableSize.Y : 550f;
        var (plot, rail) = GetRegions(new Vector2(width, height));
        GetChild(0).Measure(plot.Size);
        GetChild(1).Measure(rail.Size);
        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var (plot, rail) = GetRegions(finalSize);
        GetChild(0).Arrange(plot);
        GetChild(1).Arrange(rail);
        return finalSize;
    }

    private static (UIBox2 Plot, UIBox2 Rail) GetRegions(Vector2 size)
    {
        if (size.X < 620 && size.Y >= 280)
        {
            var edge = Math.Max(0, size.Y - Math.Clamp(size.Y * 0.43f, 90, 245) - Gap);
            return (new UIBox2(0, 0, size.X, edge), new UIBox2(0, Math.Min(size.Y, edge + Gap), size.X, size.Y));
        }

        // В низком окне вертикальная раскладка оставила бы под шкалой курса лишь несколько строк радара.
        var railWidth = size.X < 620 ? Math.Min(size.X * 0.49f, 235) : Math.Clamp(size.X * 0.31f, 235, 350);
        var width = Math.Max(0, size.X - railWidth - Gap);
        return (new UIBox2(0, 0, width, size.Y), new UIBox2(Math.Min(size.X, width + Gap), 0, size.X, size.Y));
    }
}
