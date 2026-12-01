using System.Numerics;

namespace Content.Client.UserInterface.Controls;

public partial class MapGridControl
{
    protected bool OrbitraHelm { get; private set; }

    /// <summary>Пилотский дисплей занимает всю рамку. Радиус дальности отсчитывается по её длинной стороне.</summary>
    internal void EnableOrbitraHelm()
    {
        OrbitraHelm = true;
        SetSize = new Vector2(float.NaN);
        MinSize = Vector2.Zero;
    }

    private int HelmRadius => Math.Max(1, Math.Max(PixelWidth, PixelHeight) / 2 - (int) (MinimapMargin * UIScale));
}
