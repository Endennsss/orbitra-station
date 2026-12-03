// SPDX-License-Identifier: MIT

using Content.Client.Message;
using Content.Shared.Cloning.CloningConsole;
using Robust.Shared.Utility;

namespace Content.Client.CloningConsole.UI;

public sealed partial class CloningConsoleWindow
{
    private void UpdateInstruments(CloningConsoleBoundUserInterfaceState state)
    {
        var scannerAvailable = state.ScannerConnected && state.ScannerInRange;
        var podAvailable = state.ClonerConnected && state.ClonerInRange;
        CloningActivity.Visible = scannerAvailable;
        ClonerBrainActivity.Visible = podAvailable;
        CloneButton.Disabled = !scannerAvailable || !podAvailable || state.CloningStatus != ClonerStatus.Ready;

        if (scannerAvailable)
        {
            ScannerInfoLabel.SetMarkup(state.ScannerBodyInfo is { } name
                ? Loc.GetString("cloning-console-window-scanner-id", ("scannerOccupantName", FormattedMessage.EscapeText(name)))
                : Loc.GetString("cloning-console-window-no-patient-data-text"));
            CloningActivity.Text = Loc.GetString(state.CloningStatus switch
            {
                ClonerStatus.Ready => "cloning-console-component-msg-ready",
                ClonerStatus.ClonerOccupied => "cloning-console-component-msg-occupied",
                ClonerStatus.ScannerEmpty => "cloning-console-component-msg-empty",
                ClonerStatus.ScannerOccupantAlive => "cloning-console-component-msg-scanner-occupant-alive",
                ClonerStatus.OccupantMetaphyiscal => "cloning-console-component-msg-already-alive",
                ClonerStatus.NoMindDetected => "cloning-console-component-msg-no-mind",
                _ => "cloning-console-component-msg-no-cloner",
            });
        }
        else
        {
            ScannerInfoLabel.Text = Loc.GetString(state.ScannerConnected
                ? "cloning-console-window-scanner-far-label"
                : "cloning-console-window-no-scanner-detected-label");
        }

        if (podAvailable)
        {
            ClonerInfoLabel.SetMarkup(state.ClonerBodyInfo is { } name
                ? Loc.GetString("cloning-console-window-pod-id", ("podOccupantName", FormattedMessage.EscapeText(name)))
                : Loc.GetString("cloning-console-window-no-patient-data-text"));
            ClonerBrainActivity.SetMarkup(Loc.GetString(state.MindPresent
                ? "cloning-console-mind-present-text"
                : "cloning-console-no-mind-activity-text"));
        }
        else
        {
            ClonerInfoLabel.Text = Loc.GetString(state.ClonerConnected
                ? "cloning-console-window-clone-pod-far-label"
                : "cloning-console-window-no-clone-pod-detected-label");
        }
    }
}
