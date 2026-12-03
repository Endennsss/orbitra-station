using System.Linq;
using Content.Client._Orbitra.Stylesheets;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Medical.CrewMonitoring;

public sealed partial class CrewMonitoringWindow
{
    private static Color GetSensorColor(NetEntity sensor, NetEntity? tracked)
    {
        if (sensor == tracked)
            return OrbitraPalettes.ConsoleAccent;

        return tracked == null ? Color.LimeGreen : Color.LimeGreen * Color.DimGray;
    }

    private void FilterSensorRows()
    {
        var query = SearchLineEdit.Text.Trim();
        var matches = false;
        var groupMatches = false;
        var showSpacer = false;

        // Заголовок отдела предшествует его строкам. Обратный обход сразу даёт видимость всей группы.
        foreach (var control in SensorsTable.Children.Reverse())
        {
            if (control is CrewMonitoringButton button)
            {
                button.Visible = button.ToolTip?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
                groupMatches |= button.Visible;
                matches |= button.Visible;
            }
            else if (control is RichTextLabel)
            {
                control.Visible = showSpacer = groupMatches;
                groupMatches = false;
            }
            else
            {
                control.Visible = showSpacer;
            }
        }

        NoSensorMatches.Visible = !matches && !NoServerLabel.Visible;
    }
}
