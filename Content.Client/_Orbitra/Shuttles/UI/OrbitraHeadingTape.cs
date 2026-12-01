using System.Numerics;
using Content.Client._Orbitra.Stylesheets;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;

namespace Content.Client._Orbitra.Shuttles.UI;

/// <summary>Лента компаса показывает курс корпуса относительно карты с шагом в пять градусов.</summary>
public sealed partial class OrbitraHeadingTape : Control
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IResourceCache _cache = default!;
    private readonly SharedTransformSystem _transform;
    private readonly Font _font;
    private static readonly string[] Bearings = CreateBearings();
    internal EntityUid? Shuttle;

    public OrbitraHeadingTape()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entities.System<SharedTransformSystem>();
        _font = _cache.GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", size: 9);
        RectClipContent = true;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        handle.DrawRect(PixelSizeBox, OrbitraHelmSheetlet.RadarGlass);
        if (!_entities.TryGetComponent(Shuttle, out TransformComponent? xform))
            return;

        var degrees = (float) (-_transform.GetWorldRotation(xform)).Reduced().FlipPositive().Degrees;
        var center = PixelWidth / 2f;
        var pitch = MathF.Max(1f, PixelWidth / 120f);
        var first = (int) MathF.Ceiling((degrees - 60) / 5) * 5;
        for (var tick = first; tick <= degrees + 60; tick += 5)
        {
            var x = center + (tick - degrees) * pitch;
            var major = tick % 30 == 0;
            handle.DrawLine(new Vector2(x, 0), new Vector2(x, (major ? 8 : 4) * UIScale), OrbitraHelmSheetlet.Graticule);
            if (!major)
                continue;

            var label = Bearings[((tick % 360 + 360) % 360) / 30];
            var width = handle.GetDimensions(_font, label, UIScale).X;
            handle.DrawString(_font, new Vector2(x - width / 2, 8 * UIScale), label, UIScale, OrbitraPalettes.Secondary.Text);
        }

        handle.DrawRect(new UIBox2(center - UIScale, 0, center + UIScale, 8 * UIScale), OrbitraPalettes.Highlight.Text);
    }

    private static string[] CreateBearings()
    {
        var labels = new string[12];
        for (var i = 0; i < labels.Length; i++)
            labels[i] = (i * 30).ToString("000");
        return labels;
    }
}
