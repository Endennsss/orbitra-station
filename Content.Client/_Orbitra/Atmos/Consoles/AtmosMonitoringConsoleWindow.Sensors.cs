using Content.Shared.Atmos.Components;

namespace Content.Client.Atmos.Consoles;

public sealed partial class AtmosMonitoringConsoleWindow
{
    private AtmosMonitoringEntryContainer CreateSensorRow(AtmosMonitoringConsoleEntry entry)
    {
        var row = new AtmosMonitoringEntryContainer(entry);
        row.FocusButton.OnPressed += _ =>
        {
            if (_focusEntity == row.Data.NetEntity)
                ClearFocus();
            else
            {
                SetFocus(row.Data.NetEntity, row.Data.NetId);
                NavMap.CenterToCoordinates(_entManager.GetCoordinates(row.Data.Coordinates));
            }
        };
        return row;
    }

    private void FilterSensors()
    {
        var query = SensorSearch.Text.Trim();
        var any = false;
        foreach (AtmosMonitoringEntryContainer row in AtmosNetworksTable.Children)
        {
            row.Visible = row.Data.NetEntity == _focusEntity || row.FocusButton.ToolTip?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
            any |= row.Visible;
        }
        NoSensors.Visible = !any;
    }
}
