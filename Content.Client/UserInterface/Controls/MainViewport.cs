using Content.Client.Viewport;
using Content.Client.UserInterface.Systems.Viewport; // Orbitra-Edit
using Content.Shared.CCVar;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;

namespace Content.Client.UserInterface.Controls
{
    /// <summary>
    ///     Wrapper for <see cref="ScalingViewport"/> that listens to configuration variables.
    /// </summary>
    public sealed partial class MainViewport : UIWidget
    {
        [Dependency] private IConfigurationManager _cfg = default!;
        [Dependency] private ViewportManager _vpManager = default!;

        public ScalingViewport Viewport { get; }

        public MainViewport()
        {
            IoCManager.InjectDependencies(this);

            Viewport = new ScalingViewport
            {
                // Orbitra added start
                FitWorldToControl = true,
                ViewportSize = ViewportUIController.ViewportSize,
                // Orbitra added end
                AlwaysRender = true,
                RenderScaleMode = ScalingViewportRenderScaleMode.CeilInt,
                MouseFilter = MouseFilterMode.Stop
            };

            AddChild(Viewport);

            UpdateCfg(); // Orbitra-Edit
        }

        protected override void EnteredTree()
        {
            base.EnteredTree();

            _vpManager.AddViewport(this);
        }

        protected override void ExitedTree()
        {
            base.ExitedTree();

            _vpManager.RemoveViewport(this);
        }

        public void UpdateCfg()
        {
            // Orbitra edit start - качество текстуры меняется независимо от видимой площади карты.
            var filter = _cfg.GetCVar(CCVars.ViewportScalingFilterMode) == "bilinear"
                ? ScalingViewportStretchMode.Bilinear
                : ScalingViewportStretchMode.Nearest;
            var resolution = _cfg.GetCVar(CCVars.ViewportScaleRender)
                ? ScalingViewportRenderScaleMode.CeilInt
                : ScalingViewportRenderScaleMode.Fixed;

            if (Viewport.StretchMode != filter)
                Viewport.StretchMode = filter;
            if (Viewport.RenderScaleMode != resolution)
                Viewport.RenderScaleMode = resolution;
            // Orbitra edit end
        }
    }
}
