using Content.Client._Orbitra.Stylesheets;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Fonts;
using Content.Shared._Orbitra.Surgery;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client._Orbitra.Surgery;

internal enum SurgeryNotice : byte
{
    None, Good, Warning, Danger,
}

/// <summary>Отмечает область осмотра, выбранное действие и находки в хирургической карте.</summary>
[CommonSheetlet]
public sealed class OrbitraSurgerySheetlet : Sheetlet<PalettedStylesheet>
{
    internal static readonly Color Accent = OrbitraPalettes.Primary.Text;
    internal static readonly Color Selection = Color.FromHex("#80B4F2");
    private const string SelectedRow = "OrbitraSurgerySelected";
    internal static readonly Color Danger = Color.FromHex("#EB9891");
    internal static readonly Color Warning = Color.FromHex("#DEC07B");
    internal static readonly Color Good = Color.FromHex("#9ACAA4");
    internal static readonly Color Chart = OrbitraPalettes.PanelInset;
    internal static readonly Color Grid = OrbitraPalettes.PanelHighlight;
    private static readonly Color Border = OrbitraPalettes.PanelBorder;

    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        var rules = new List<StyleRule>
        {
            E<PanelContainer>().Class("OrbitraSurgeryPatient").Panel(new StyleBoxFlat(OrbitraPalettes.PanelHighlight)
                { BorderColor = Accent, BorderThickness = new Thickness(3, 0, 0, 0) }),
            E<PanelContainer>().Class("OrbitraSurgeryWork").Panel(new StyleBoxFlat(OrbitraPalettes.PanelBackground)
                { BorderColor = Border, BorderThickness = new Thickness(0, 1, 0, 0) }),
            E<PanelContainer>().Class("OrbitraSurgeryInset").Panel(new StyleBoxFlat(Chart)
                { BorderColor = Border, BorderThickness = new Thickness(1) }),
            E<Label>().Class("OrbitraSurgeryTitle").Font(sheet.BaseFont.GetFont(18, FontKind.Bold)).FontColor(Color.White),
            E<Label>().Class("OrbitraSurgerySection").Font(sheet.BaseFont.GetFont(14, FontKind.Bold)).FontColor(OrbitraPalettes.Highlight.Text),
            E<Label>().Class("OrbitraSurgeryCaption").Font(sheet.BaseFont.GetFont(11, FontKind.Bold)).FontColor(Accent),
            E<RichTextLabel>().Class("OrbitraSurgeryAction").Font(sheet.BaseFont.GetFont(14, FontKind.Bold)),
        };

        AddRows(rules, "OrbitraSurgeryRow", Border);
        AddRows(rules, "OrbitraSurgeryFinding", OrbitraPalettes.IconNormal);
        AddSelectionRules(rules, "OrbitraCompactRow", 4, 4);
        return rules.ToArray();
    }

    internal static void SetSelected(ContainerButton button, bool selected)
    {
        button.Pressed = selected;
        if (selected)
            button.AddStyleClass(SelectedRow);
        else
            button.RemoveStyleClass(SelectedRow);
    }

    internal static SurgeryNotice InjuryNotice(SurgeryInjury injuries)
    {
        if ((injuries & (SurgeryInjury.InternalBleeding | SurgeryInjury.Missing)) != 0)
            return SurgeryNotice.Danger;
        if ((injuries & (SurgeryInjury.Fracture | SurgeryInjury.Shrapnel)) != 0)
            return SurgeryNotice.Warning;
        if ((injuries & (SurgeryInjury.Splinted | SurgeryInjury.Bandaged)) != 0)
            return SurgeryNotice.Good;
        return SurgeryNotice.None;
    }

    internal static SurgeryNotice OrganNotice(SurgeryOrganCondition condition) => condition switch
    {
        SurgeryOrganCondition.Nonfunctional or SurgeryOrganCondition.Missing => SurgeryNotice.Danger,
        SurgeryOrganCondition.Damaged => SurgeryNotice.Warning,
        _ => SurgeryNotice.None,
    };

    internal static Color? NoticeColor(SurgeryNotice notice) => notice switch
    {
        SurgeryNotice.Danger => Danger,
        SurgeryNotice.Warning => Warning,
        SurgeryNotice.Good => Good,
        _ => null,
    };

    private static StyleBoxFlat Row(Color background, Color edge, int left = 6, int right = 5) => new(background)
    {
        BorderColor = edge,
        BorderThickness = new Thickness(2, 0, 0, 0),
        ContentMarginLeftOverride = left,
        ContentMarginRightOverride = right,
        ContentMarginTopOverride = 2,
        ContentMarginBottomOverride = 2,
    };

    private static void AddRows(List<StyleRule> rules, string style, Color accent)
    {
        var classes = new[] { style, ContainerButton.StyleClassButton };
        var normal = Row(Color.InterpolateBetween(OrbitraPalettes.PanelBackground, accent, 0.08f), accent);
        rules.Add(E<ContainerButton>().Class(classes).Box(normal).MinHeight(30));
        rules.Add(E<ContainerButton>().Class(classes).PseudoNormal().Box(normal));
        rules.Add(E<ContainerButton>().Class(classes).PseudoHovered().Box(Row(OrbitraPalettes.ButtonHovered, Accent)));
        rules.Add(E<ContainerButton>().Class(classes).PseudoPressed().Box(Row(OrbitraPalettes.ButtonPressed, Accent)));
        rules.Add(E<ContainerButton>().Class(classes).PseudoDisabled().Box(Row(OrbitraPalettes.PanelBackground, OrbitraPalettes.PanelBorder)));
        AddSelectionRules(rules, style);
    }

    private static void AddSelectionRules(List<StyleRule> rules, string style, int left = 6, int right = 5)
    {
        var classes = new[] { style, ContainerButton.StyleClassButton, SelectedRow };
        var fill = Color.InterpolateBetween(OrbitraPalettes.PanelBackground, Selection, 0.24f);
        rules.Add(E<ContainerButton>().Class(classes).PseudoPressed().Box(Row(fill, Selection, left, right)));
        rules.Add(E<ContainerButton>().Class(classes).PseudoDisabled().Box(Row(OrbitraPalettes.ButtonDisabled, Selection, left, right)));
    }
}
