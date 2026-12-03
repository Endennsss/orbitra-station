using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Orbitra.UserInterface;

/// <summary>Две панели одного пульта. В узком окне переключает видимость, сохраняя карту, выбор и прокрутку.</summary>
public sealed class OrbitraConsolePages : BoxContainer
{
    private readonly Button _navigation = new OrbitraButton { HorizontalAlignment = HAlignment.Left, Visible = false };
    private readonly string _back = Loc.GetString("orbitra-console-back");
    private bool _details;
    private bool _compact;

    public bool IsCompact => _compact;
    public float Breakpoint { get; set; } = 720;
    public bool DetailsFirstWide { get; set; }
    public string DetailLabel { get; set; } = Loc.GetString("orbitra-console-details");
    public bool DetailsAvailable
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            if (!value)
                _details = false;
            InvalidateMeasure();
            InvalidateArrange();
        }
    } = true;

    public OrbitraConsolePages()
    {
        Orientation = LayoutOrientation.Vertical;
        AddChild(_navigation);
        _navigation.OnPressed += _ => SelectPage(!_details);
        HorizontalExpand = VerticalExpand = true;
        SeparationOverride = 8;
    }

    public void ShowList() => SelectPage(false);
    public void ShowDetails() => SelectPage(true);

    private void SelectPage(bool details)
    {
        _details = details && DetailsAvailable;
        // После сжатия родителем измерение уже может быть в очереди, а раскладка ещё считается действительной.
        InvalidateMeasure();
        InvalidateArrange();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (ChildCount != 3)
            return base.MeasureOverride(availableSize);

        _compact = availableSize.X < Breakpoint;
        var list = GetChild(1);
        var detail = GetChild(2);
        list.Visible = !_compact || !_details;
        detail.Visible = DetailsAvailable && (!_compact || _details);
        _navigation.Visible = _compact && DetailsAvailable;
        _navigation.Text = _details ? _back : DetailLabel;

        if (_compact || !DetailsAvailable)
            return base.MeasureOverride(availableSize);

        var gap = SeparationOverride ?? 0;
        var listWidth = ListWidth(availableSize.X);
        list.Measure(new Vector2(listWidth, availableSize.Y));
        detail.Measure(new Vector2(float.IsFinite(availableSize.X)
            ? Math.Max(0, availableSize.X - gap - listWidth)
            : float.PositiveInfinity, availableSize.Y));
        return new Vector2(list.DesiredSize.X + gap + detail.DesiredSize.X, Math.Max(list.DesiredSize.Y, detail.DesiredSize.Y));
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        // Родитель может измерить с запасом, а выделить более узкую область.
        if (ChildCount == 3 && _compact != (finalSize.X < Breakpoint))
            MeasureOverride(finalSize);

        if (ChildCount != 3 || _compact || !DetailsAvailable)
            return base.ArrangeOverride(finalSize);

        var gap = SeparationOverride ?? 0;
        var listWidth = ListWidth(finalSize.X);
        var detailWidth = Math.Max(0, finalSize.X - gap - listWidth);
        GetChild(1).Arrange(UIBox2.FromDimensions(DetailsFirstWide ? detailWidth + gap : 0, 0, listWidth, finalSize.Y));
        GetChild(2).Arrange(UIBox2.FromDimensions(DetailsFirstWide ? 0 : listWidth + gap, 0, detailWidth, finalSize.Y));
        return finalSize;
    }

    private float ListWidth(float width)
    {
        var listRatio = GetChild(1).SizeFlagsStretchRatio;
        var totalRatio = listRatio + GetChild(2).SizeFlagsStretchRatio;
        return MathF.Floor(Math.Max(0, width - (SeparationOverride ?? 0)) * listRatio / totalRatio);
    }
}
