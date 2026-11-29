using Content.Client.Message;
using Content.Shared._Orbitra.Surgery;
using Content.Shared.Atmos;
using Content.Shared.Mobs;
using Robust.Client.Player;
using Robust.Shared.Utility;

namespace Content.Client._Orbitra.Surgery;

public sealed partial class OrbitraSurgeryWindow
{
    [Dependency] private IPlayerManager _players = default!;

    internal NetEntity? MonitorTable;
    private OrbitraSurgeryReading? _reading;

    private void UpdateMonitor()
    {
        OrbitraSurgeryReading? reading = null;
        if (MonitorTable is { } table && _state?.Patient is { } patient &&
            _entity.TryGetComponent<OrbitraSurgeryMonitorComponent>(_players.LocalEntity, out var monitor) &&
            monitor.Readings.TryGetValue(table, out var sample) && sample.Patient == patient)
            reading = sample;

        if (_reading == reading)
            return;

        _reading = reading;
        PatientMonitor.Visible = reading.HasValue;
        MonitorPanel.Visible = !_collapsed && reading.HasValue;
        if (reading is not { } current)
        {
            PatientMonitor.SetMessage(string.Empty);
            return;
        }

        var (status, stateColor) = current.State switch
        {
            MobState.Alive => ("health-analyzer-window-entity-alive-text", SurgeryNotice.Good),
            MobState.Critical => ("health-analyzer-window-entity-critical-text", SurgeryNotice.Danger),
            MobState.Dead => ("health-analyzer-window-entity-dead-text", SurgeryNotice.Danger),
            _ => ("health-analyzer-window-entity-unknown-text", SurgeryNotice.None),
        };
        var (trend, trendColor) = current.Trend switch
        {
            OrbitraBloodTrend.Falling => ("orbitra-surgery-monitor-falling", SurgeryNotice.Warning),
            OrbitraBloodTrend.Rising => ("orbitra-surgery-monitor-rising", SurgeryNotice.Good),
            OrbitraBloodTrend.Stable => ("orbitra-surgery-monitor-stable", SurgeryNotice.None),
            _ => ("orbitra-surgery-monitor-first", SurgeryNotice.None),
        };
        var unknown = _loc.GetString("health-analyzer-window-entity-unknown-value-text");
        var temperature = current.Temperature is { } kelvin ? $"{kelvin - Atmospherics.T0C:F1} °C" : unknown;
        var blood = current.BloodLevel is { } level ? $"{level * 100:F1} %" : unknown;
        PatientMonitor.SetMarkup(_loc.GetString("orbitra-surgery-monitor",
            ("state", MonitorValue(status, stateColor)), ("temperature", temperature), ("blood", blood), ("trend", MonitorValue(trend, trendColor))));
    }

    private string MonitorValue(string key, SurgeryNotice notice)
    {
        var text = FormattedMessage.EscapeText(_loc.GetString(key));
        return OrbitraSurgerySheetlet.NoticeColor(notice) is { } color ? $"[color={color.ToHex()}]{text}[/color]" : text;
    }
}
