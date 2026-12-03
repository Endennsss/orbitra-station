using System.Numerics;

namespace Content.Client.UserInterface.Controls;

public partial class MapGridControl
{
    protected bool OrbitraHelm { get; private set; }

    /// <summary>Пилотский дисплей занимает всю рамку. Радиус дальности отсчитывается по её длинной стороне.</summary>
    internal void EnableOrbitraHelm()
    {
        OrbitraHelm = true;
        FitOrbitraViewport = true;
        MinSize = Vector2.Zero;
    }

    protected bool FitOrbitraViewport
    {
        get;
        set
        {
            field = value;
            SetSize = value ? new Vector2(float.NaN) : new Vector2(SizeFull);
        }
    }

    private int ViewportRadius => Math.Max(1, Math.Max(PixelWidth, PixelHeight) / 2 - (int) (MinimapMargin * UIScale));
}
