using System.Linq;
using Content.Client._Orbitra.UserInterface;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Monitor;
using Content.Shared.Pinpointer;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Atmos.Consoles;

public sealed partial class AtmosAlertsComputerWindow
{
    private bool ShowAlarmOnMap(NetEntity device, AtmosAlarmType alarm) => device == _trackedEntity || alarm switch
    {
        AtmosAlarmType.Normal => ShowNormalAlarms.Pressed,
        AtmosAlarmType.Warning => ShowWarningAlarms.Pressed,
        AtmosAlarmType.Danger => ShowDangerAlarms.Pressed,
        _ => ShowInactiveAlarms.Pressed,
    };

    private void UpdateRegions()
    {
        NavMap.RegionOverlays.Clear();
        var prioritizedRegionOverlays = new Dictionary<NavMapRegionOverlay, int>();

        if (_owner != null &&
            _entManager.TryGetComponent<TransformComponent>(_owner, out var xform) &&
            _entManager.TryGetComponent<NavMapComponent>(xform.GridUid, out var navMap))
        {
            var regionOverlays = _navMapSystem.GetNavMapRegionOverlays(_owner.Value, navMap, AtmosAlertsComputerUiKey.Key);

            foreach (var (regionOwner, regionOverlay) in regionOverlays)
            {
                var alarmState = GetAlarmState(regionOwner);

                if (!ShowAlarmOnMap(regionOwner, alarmState) || !TryGetSensorRegionColor(regionOwner, alarmState, out var regionColor))
                    continue;

                regionOverlay.Color = regionColor;

                var priority = (_trackedEntity == regionOwner) ? 999 : (int)alarmState;
                prioritizedRegionOverlays.Add(regionOverlay, priority);
            }

            var sortedOverlays = prioritizedRegionOverlays.OrderBy(x => x.Value).Select(x => x.Key).ToList();
            NavMap.RegionOverlays = sortedOverlays;
        }
    }

    private void UpdateEmptyState()
    {
        NoAlerts.Visible = MasterTabContainer.CurrentTab == 0 && _activeAlarms.Length == 0;
    }

    private void UpdateTable(BoxContainer table, AtmosAlertsComputerEntry[] entries, AtmosAlertsComputerComponent console,
        AtmosAlertsFocusDeviceData? focusData)
    {
        var silenced = console.SilencedDevices;
        OrbitraEngineeringConsole.SyncRows(table, entries, e => e.NetEntity, r => r.NetEntity, CreateAlarmRow, (row, entry) =>
        {
            row.UpdateEntry(entry, entry.NetEntity == _trackedEntity, focusData);
            row.SilenceCheckBox.Pressed = silenced.Contains(entry.NetEntity) || _deviceSilencingProgress.ContainsKey(entry.NetEntity);
            row.SilenceAlarmProgressBar.Visible = table == AlertsTable && _deviceSilencingProgress.ContainsKey(entry.NetEntity);
        });
    }

    private AtmosAlarmEntryContainer CreateAlarmRow(AtmosAlertsComputerEntry entry)
    {
        var row = new AtmosAlarmEntryContainer(entry.NetEntity, _entManager.GetCoordinates(entry.Coordinates));
        row.FocusButton.OnPressed += _ =>
        {
            _trackedEntity = _trackedEntity == row.NetEntity ? null : row.NetEntity;
            if (_trackedEntity != null && row.Coordinates is { } coordinates)
                NavMap.CenterToCoordinates(coordinates);
            SendFocusChangeMessageAction?.Invoke(_trackedEntity);
            UpdateSelection(AlertsTable);
            UpdateSelection(AirAlarmsTable);
            UpdateSelection(FireAlarmsTable);
        };
        row.SilenceCheckBox.OnToggled += args => OnSilenceAlertsToggled(row.NetEntity, args.Pressed);
        return row;
    }

    private void UpdateSelection(BoxContainer table)
    {
        foreach (AtmosAlarmEntryContainer row in table.Children)
        {
            if (row.NetEntity == _trackedEntity)
                row.SetAsFocus();
            else
                row.RemoveAsFocus();
        }
    }
}
