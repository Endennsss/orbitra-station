using Content.Client._Orbitra.Stylesheets;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Fonts;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client._Orbitra.Shuttles.UI;

/// <summary>Оформление корпуса, приборов и клавиш пульта пилота.</summary>
[CommonSheetlet]
public sealed class OrbitraHelmSheetlet : Sheetlet<PalettedStylesheet>
{
    public const string Key = "OrbitraHelmKey";
    internal static readonly Color RadarGlass = OrbitraPalettes.PanelInset;
    internal static readonly Color Graticule = OrbitraPalettes.PanelBorder;
    internal static readonly Color RangeRing = Color.ToSrgb(Graticule);

    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var mono = ResCache.GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", size: 15);
        var rules = new List<StyleRule>
        {
            E<PanelContainer>().Class("OrbitraHelmCase").Panel(new StyleBoxFlat(OrbitraPalettes.PanelBackground)),
            E<PanelContainer>().Class("OrbitraHelmRail").Panel(Plate(OrbitraPalettes.Primary.Background, OrbitraPalettes.PanelBorder, new Thickness(1))),
            E<PanelContainer>().Class("OrbitraHelmBezel").Panel(Plate(OrbitraPalettes.PanelHighlight, OrbitraPalettes.PanelBorder, new Thickness(1, 1, 1, 3))),
            E<PanelContainer>().Class("OrbitraHelmGauge").Panel(Plate(OrbitraPalettes.PanelInset, OrbitraPalettes.PanelBorder, new Thickness(0, 1, 0, 0))),
            E<PanelContainer>().Class("OrbitraHelmHeader").Panel(Plate(OrbitraPalettes.PanelHighlight, OrbitraPalettes.PanelBorder, new Thickness(0, 0, 0, 2))),
            E<Label>().Class("OrbitraHelmSection").Font(sheet.BaseFont.GetFont(13, FontKind.Bold)).FontColor(OrbitraPalettes.Highlight.Text),
            E<Label>().Class("OrbitraHelmCaption").Font(sheet.BaseFont.GetFont(10, FontKind.Bold)).FontColor(OrbitraPalettes.Secondary.Text),
            E<Label>().Class("OrbitraHelmReading").Font(mono).FontColor(OrbitraPalettes.Highlight.Text),
        };

        var key = E<ContainerButton>().Class(ContainerButton.StyleClassButton, Key);
        rules.Add(key.PseudoNormal().Box(Keycap(OrbitraPalettes.ButtonSurface, OrbitraPalettes.PanelBorder)).Modulate(Color.White));
        rules.Add(E<ContainerButton>().Class(ContainerButton.StyleClassButton, Key).PseudoHovered()
            .Box(Keycap(OrbitraPalettes.ButtonHovered, OrbitraPalettes.IconNormal)).Modulate(Color.White));
        rules.Add(E<ContainerButton>().Class(ContainerButton.StyleClassButton, Key).PseudoPressed()
            .Box(Keycap(OrbitraPalettes.ButtonPressed, OrbitraPalettes.IconHovered)).Modulate(Color.White));
        rules.Add(E<ContainerButton>().Class(ContainerButton.StyleClassButton, Key).PseudoDisabled()
            .Box(Keycap(OrbitraPalettes.ButtonDisabled, OrbitraPalettes.PanelBorder)).Modulate(Color.White));
        return rules.ToArray();
    }

    private static StyleBoxFlat Plate(Color fill, Color edge, Thickness border) => new(fill)
    {
        BorderColor = edge,
        BorderThickness = border,
    };

    private static StyleBoxFlat Keycap(Color fill, Color edge)
    {
        var box = Plate(fill, edge, new Thickness(1, 1, 1, 3));
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 6);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);
        return box;
    }
}
