using Content.Client._Orbitra.UserInterface;
using Content.Shared.Power;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client.Power;

public sealed partial class PowerMonitoringWindow
{
    private PowerMonitoringWindowEntry CreatePowerRow(BoxContainer container, PowerMonitoringConsoleEntry entry)
    {
        var row = new PowerMonitoringWindowEntry(entry);
        row.Button.OnPressed += _ => ButtonAction(row, container);
        return row;
    }

    private void UpdateEntrySourcesOrLoads(BoxContainer master, BoxContainer table,
        PowerMonitoringConsoleEntry[] entries, SpriteSpecifier.Texture icon)
    {
        OrbitraEngineeringConsole.SyncRows(table, entries, e => e.NetEntity, r => r.NetEntity, entry =>
        {
            var row = new PowerMonitoringWindowSubEntry(entry);
            row.Button.OnPressed += _ => ButtonAction(row, master);
            if (row.Icon != null)
                row.Icon.Texture = _spriteSystem.Frame0(icon);
            return row;
        }, (row, entry) =>
        {
            row.Entry = entry;
            UpdateWindowEntryButton(entry.NetEntity, row.Button, entry);
        });
    }

    private void SelectGroupAndRequestFocus(PowerMonitoringConsoleGroup group)
    {
        if (GetCurrentPowerMonitoringConsoleGroup() == group)
            SendPowerMonitoringConsoleMessageAction?.Invoke(_focusEntity, group);
        else
            SwitchTabsBasedOnPowerMonitoringConsoleGroup(group);
    }

    private BoxContainer CurrentDeviceList => GetCurrentPowerMonitoringConsoleGroup() switch
    {
        PowerMonitoringConsoleGroup.SMES => SMESList,
        PowerMonitoringConsoleGroup.Substation => SubstationList,
        PowerMonitoringConsoleGroup.APC => ApcList,
        _ => SourcesList,
    };

    private void FilterDevices()
    {
        var query = DeviceSearch.Text.Trim();
        var any = false;
        foreach (PowerMonitoringWindowEntry row in CurrentDeviceList.Children)
        {
            row.Visible = row.NetEntity == _focusEntity ||
                row.Button.NameLocalized.Text?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
            any |= row.Visible;
        }
        NoDevices.Visible = !any;
    }
}
