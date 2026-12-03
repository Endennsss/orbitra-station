using Content.Client.Power;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Power;
using Content.Shared.Solar;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra;

public sealed class OrbitraEngineeringConsoleTest : GameTest
{
    [Test]
    public async Task PowerRefreshKeepsSelectionAndRejectsStaleDeviceAndGroup()
    {
        await Client.WaitAssertion(() =>
        {
            var owner = CEntMan.SpawnEntity(null, MapCoordinates.Nullspace);
            try
            {
                var console = CEntMan.EnsureComponent<PowerMonitoringConsoleComponent>(owner);
                using var window = new PowerMonitoringWindow();
                window.SetEntity(owner);
                var first = new PowerMonitoringConsoleEntry(new NetEntity(1), PowerMonitoringConsoleGroup.Generator);
                var second = new PowerMonitoringConsoleEntry(new NetEntity(2), PowerMonitoringConsoleGroup.Generator);
                var devices = console.PowerMonitoringDeviceMetaData;
                var coordinates = CEntMan.GetNetCoordinates(new EntityCoordinates(owner, default));
                devices[first.NetEntity] = new PowerMonitoringDeviceMetaData("A", coordinates, first.Group, "", "");
                devices[second.NetEntity] = new PowerMonitoringDeviceMetaData("B", coordinates, second.Group, "", "");
                var readings = new PowerMonitoringConsoleBoundInterfaceState(100, 0, 50, [second], [], []);
                window.UpdateReadings(readings, null);
                var rows = window.FindControl<BoxContainer>("SourcesList");
                var original = (PowerMonitoringWindowEntry) rows.GetChild(0);

                readings.AllEntries = [second, first];
                window.UpdateReadings(readings, null);
                Assert.That(rows.GetChild(1), Is.SameAs(original));

                window.Measure(window.SetSize);
                window.Arrange(UIBox2.FromDimensions(default, window.SetSize));
                NetEntity? requested = null;
                window.SendPowerMonitoringConsoleMessageAction += (device, _) => requested = device;
                var button = original.Button;
                var pointer = new ScreenCoordinates(button.GlobalPixelPosition + button.PixelSize / 2, default);
                foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
                {
                    button.KeyboardActivate(new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick, state, pointer, false,
                        pointer.Position / button.UIScale - button.GlobalPosition, pointer.Position - button.GlobalPixelPosition));
                }
                Assert.That(requested, Is.EqualTo(second.NetEntity));

                readings.FocusDevice = first.NetEntity;
                readings.FocusLoads = [first];
                window.UpdateReadings(readings, null);
                Assert.That(original.LoadsContainer.ChildCount, Is.Zero);
                readings.FocusDevice = second.NetEntity;
                window.UpdateReadings(readings, null);
                Assert.That(original.LoadsContainer.ChildCount, Is.EqualTo(1));

                readings.AllEntries = [];
                readings.Group = PowerMonitoringConsoleGroup.APC;
                window.UpdateReadings(readings, null);
                Assert.That(rows.ChildCount, Is.EqualTo(2));

                readings.Group = PowerMonitoringConsoleGroup.Generator;
                window.UpdateReadings(readings, null);
                Assert.That(rows.ChildCount, Is.Zero);
            }
            finally
            {
                CEntMan.DeleteEntity(owner);
            }
        });
    }

    [Test]
    public async Task SolarPollingPreservesDraftAndValidatesConfirmation()
    {
        await Client.WaitAssertion(() =>
        {
            using var window = new SolarControlWindow();
            using var computer = new SolarControlConsoleBoundUserInterface(EntityUid.Invalid, SolarControlConsoleUiKey.Key);
            window.SetupComputerWindow(computer);
            window.UpdateState(new SolarControlConsoleBoundInterfaceState(0, 0, 4000, 0));
            var angle = window.FindControl<LineEdit>("PanelRotation");
            var velocity = window.FindControl<LineEdit>("PanelVelocity");
            var apply = window.FindControl<Button>("Apply");

            angle.SetText("91.5", true);
            velocity.SetText("61", true);
            Assert.That(apply.Disabled, Is.True);
            window.UpdateState(new SolarControlConsoleBoundInterfaceState(Angle.FromDegrees(30), 0, 4500, 0));
            Assert.That(angle.Text, Is.EqualTo("91.5"));
            Assert.That(velocity.Text, Is.EqualTo("61"));

            velocity.SetText("-3", true);
            Assert.That(apply.Disabled, Is.False);
            velocity.ForceSubmitText();
            Assert.That(apply.Disabled, Is.True);
            Assert.That(window.FindControl<SolarControlNotARadar>("NotARadar").PredictedPanelRotation.Degrees,
                Is.EqualTo(91.5).Within(0.001));
        });
    }
}
