using System.Numerics;
using Robust.Shared.Timing;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleConsoleWindow
{
    private Vector2 _helmViewport;

    private void FitHelmToViewport()
    {
        var viewport = UserInterfaceManager.WindowRoot.Size;
        if (viewport == _helmViewport || viewport.X <= 0 || viewport.Y <= 0)
            return;

        var available = Vector2.Max(Vector2.One, viewport - new Vector2(16));
        MinSize = Vector2.Min(new Vector2(440, 380), available);
        MaxSize = available;
        SetSize = Vector2.Clamp(SetSize, MinSize, MaxSize);
        _helmViewport = viewport;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        FitHelmToViewport();
    }
}
