// SPDX-License-Identifier: MIT

using System.Linq;
using System.Numerics;
using Content.Client._Orbitra.UserInterface;
using Content.Shared.DeviceNetwork;
using Content.Shared.Robotics.Components;

namespace Content.Client.Robotics.UI;

public sealed partial class RoboticsConsoleWindow
{
    private readonly Dictionary<LocDeviceAddress, OrbitraButton> _rows = new();
    private bool _receivedRoster;

    private void UpdateRoster()
    {
        foreach (var address in _rows.Keys.Where(address => !_cyborgs.ContainsKey(address)).ToArray())
        {
            Cyborgs.RemoveChild(_rows[address]);
            _rows.Remove(address);
        }
        if (_selected is { } selected && !_cyborgs.ContainsKey(selected))
        {
            _selected = null;
            Pages.ShowList();
        }

        if (!_receivedRoster && _cyborgs.Count == 0)
            SetSize = new Vector2(460, 260);
        _receivedRoster = true;
        NoCyborgs.Visible = _cyborgs.Count == 0;
        Pages.Visible = _cyborgs.Count > 0;
        RosterTitle.Text = Loc.GetString("orbitra-robotics-roster-count", ("count", _cyborgs.Count));
        foreach (var (address, borg) in _cyborgs)
        {
            if (!_rows.TryGetValue(address, out var row))
            {
                row = new OrbitraButton { ToggleMode = true, ClipText = true };
                row.AddStyleClass("OrbitraConsoleRow");
                row.OnPressed += _ =>
                {
                    _selected = address;
                    UpdateSelection();
                    Pages.ShowDetails();
                };
                _rows.Add(address, row);
                Cyborgs.AddChild(row);
            }
            row.Text = borg.Name;
            row.ToolTip = borg.Name;
        }
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        foreach (var (address, row) in _rows)
            row.Pressed = _selected == address;

        Pages.DetailsAvailable = _selected != null;
        SelectCyborg.Visible = _selected == null && _cyborgs.Count > 0;
        BorgContainer.Visible = _selected != null;
        if (_selected is not { } selected)
            return;

        var borg = _cyborgs[selected];
        BorgSprite.Texture = borg.ChassisSprite is { } sprite ? _sprite.Frame0(sprite) : null;
        BorgName.SetMessage(borg.Name);
        BorgModel.SetMessage(borg.ChassisName);
        Battery.Value = borg.Charge;
        Integrity.Value = borg.HpPercent;
        BatteryLabel.Text = Loc.GetString("orbitra-robotics-battery", ("percent", (int) (borg.Charge * 100)));
        IntegrityLabel.Text = Loc.GetString("orbitra-robotics-integrity", ("percent", (int) (borg.HpPercent * 100)));
        BorgInfo.Text = Loc.GetString("robotics-console-brain", ("brain", borg.HasBrain)) + "\n" +
                        Loc.GetString("robotics-console-modules", ("count", borg.ModuleCount));
        UpdateCommands();
    }

    private void UpdateCommands()
    {
        if (_selected is not { } address || !_cyborgs.TryGetValue(address, out var borg))
            return;

        var locked = _lock.IsLocked(Entity);
        var canControl = _allowBorgControl && !locked;
        DangerZone.Visible = canControl;
        LockedMessage.Visible = _allowBorgControl && locked;
        DisableButton.Disabled = !canControl || !borg.HasBrain || !borg.CanDisable;
        DestroyButton.Disabled = !canControl ||
                                 !_entMan.TryGetComponent(Entity, out RoboticsConsoleComponent? console) ||
                                 _timing.CurTime < console.NextDestroy;
    }
}
