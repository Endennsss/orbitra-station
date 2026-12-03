using System.Globalization;
using Content.Client.Computer;
using Content.Shared.Solar;

namespace Content.Client.Power;

public sealed partial class SolarControlWindow
{
    private bool _rotationEdited;
    private bool _velocityEdited;
    private bool _hasReadings;

    public void SetupComputerWindow(ComputerBoundUserInterfaceBase computer)
    {
        PanelRotation.OnTextChanged += _ =>
        {
            _rotationEdited = true;
            UpdateInputStatus();
        };
        PanelVelocity.OnTextChanged += _ =>
        {
            _velocityEdited = true;
            UpdateInputStatus();
        };
        PanelRotation.OnTextEntered += _ => ApplySettings(computer);
        PanelVelocity.OnTextEntered += _ => ApplySettings(computer);
        Apply.OnPressed += _ => ApplySettings(computer);
        InputStatus.SetMessage(Loc.GetString("solar-control-window-press-enter-to-confirm"));
    }

    private void ApplySettings(ComputerBoundUserInterfaceBase computer)
    {
        if (Apply.Disabled || !TryReadSettings(out var rotation, out var velocity))
            return;

        computer.SendMessage(new SolarControlConsoleAdjustMessage { Rotation = rotation, AngularVelocity = velocity });
        _rotationEdited = _velocityEdited = false;
        UpdateState(new SolarControlConsoleBoundInterfaceState(rotation, velocity, _lastState.OutputPower, _lastState.TowardsSun));
        PanelRotation.Text = rotation.Degrees.ToString("F1");
        PanelVelocity.Text = (velocity.Degrees * 60).ToString("F1");
        Apply.Disabled = true;
        InputStatus.SetMessage(Loc.GetString("orbitra-engineering-solar-sent"));
    }

    private void UpdateInputStatus()
    {
        var valid = TryReadSettings(out _, out _);
        Apply.Disabled = !_hasReadings || !valid || !(_rotationEdited || _velocityEdited);
        InputStatus.SetMessage(valid
            ? Loc.GetString("solar-control-window-press-enter-to-confirm")
            : Loc.GetString("orbitra-engineering-solar-invalid",
                ("limit", 60 * SolarControlConsoleAdjustMessage.MaxVelocityDegreesPerSecond)));
    }

    private bool TryReadSettings(out Angle rotation, out Angle velocity)
    {
        rotation = NotARadar.PredictedPanelRotation;
        velocity = _lastState.AngularVelocity;
        if (_rotationEdited)
        {
            if (!TryReadNumber(PanelRotation.Text, out var degrees))
                return false;
            rotation = Angle.FromDegrees(degrees % 360);
        }
        if (_velocityEdited)
        {
            if (!TryReadNumber(PanelVelocity.Text, out var rate) ||
                Math.Abs(rate) > 60 * SolarControlConsoleAdjustMessage.MaxVelocityDegreesPerSecond)
                return false;
            velocity = Angle.FromDegrees(rate / 60);
        }
        return true;
    }

    private static bool TryReadNumber(string text, out double value) =>
        (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
         double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) && double.IsFinite(value);

    public void UpdateState(SolarControlConsoleBoundInterfaceState state)
    {
        _lastState = state;
        NotARadar.UpdateState(state);
        OutputPower.Text = Loc.GetString("power-monitoring-window-value", ("value", state.OutputPower));
        SunAngle.Text = Loc.GetString("orbitra-engineering-angle", ("value", state.TowardsSun.Degrees.ToString("F1")));
        var error = Math.Abs(Angle.ShortestDistance(state.Rotation, state.TowardsSun).Degrees);
        AngleError.Text = Loc.GetString("orbitra-engineering-angle", ("value", error.ToString("F1")));
        if (!_rotationEdited && !PanelRotation.HasKeyboardFocus())
            PanelRotation.Text = state.Rotation.Degrees.ToString("F1");
        if (!_velocityEdited && !PanelVelocity.HasKeyboardFocus())
            PanelVelocity.Text = (state.AngularVelocity.Degrees * 60).ToString("F1");
        if (!_hasReadings)
        {
            _hasReadings = true;
            UpdateInputStatus();
        }
    }
}
