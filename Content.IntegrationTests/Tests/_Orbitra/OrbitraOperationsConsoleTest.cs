// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.CloningConsole.UI;
using Content.Client.Communications.UI;
using Content.Client.Communications.UI.Widgets;
using Content.Client.TextScreen;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Cloning.CloningConsole;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra;

public sealed class OrbitraOperationsConsoleTest : GameTest
{
    [Test]
    public async Task BroadcastScreenRendersRussianAndLatinInTheSameLayer()
    {
        await Client.WaitAssertion(() =>
        {
            var uid = CEntMan.Spawn("Screen");
            try
            {
                var system = CEntMan.System<TextScreenSystem>();
                var sprites = CEntMan.System<SpriteSystem>();
                var screen = CEntMan.GetComponent<TextScreenVisualsComponent>(uid);
                foreach (var character in "AБ ВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯаZ")
                {
                    system.SetTextToDisplay(uid, character.ToString());
                    system.Update(0f);
                    var (key, state) = screen.RowData[0].Layers[0];
                    if (character == ' ')
                    {
                        Assert.That(state, Is.Null);
                        continue;
                    }
                    Assert.That(state, Is.Not.Null, character.ToString());
                    Assert.That(state, Is.EqualTo(TextScreenSystem.GetStateFromChar(char.ToLowerInvariant(character))));
                    Assert.That(sprites.LayerMapTryGet(uid, key, out var index, false), Is.True);
                    Assert.That(sprites.TryGetLayer(uid, index, out var layer, false), Is.True);
                    Assert.That(layer!.State.ToString(), Is.EqualTo(state));
                    Assert.That(layer.ActualRsi!.TryGetState(state, out _), Is.True, character.ToString());
                }
            }
            finally
            {
                CEntMan.DeleteEntity(uid);
            }
        });
    }

    [Test]
    public async Task ScannerOutOfRangeStillUpdatesThePod()
    {
        await Client.WaitAssertion(() =>
        {
            using var window = new CloningConsoleWindow();
            var occupant = window.FindControl<RichTextLabel>("ClonerInfoLabel");
            var brain = window.FindControl<RichTextLabel>("ClonerBrainActivity");
            var scan = window.FindControl<RichTextLabel>("CloningActivity");

            window.Populate(new CloningConsoleBoundUserInterfaceState("Patient", "First", false,
                ClonerStatus.Ready, true, true, true, true));
            Assert.That(window.CloneButton.Disabled, Is.False);
            window.Populate(new CloningConsoleBoundUserInterfaceState("Patient", "Second", true,
                ClonerStatus.ClonerOccupied, true, false, true, true));
            Assert.That(occupant.Text, Does.Contain("Second"));
            Assert.That(brain.Visible, Is.True);
            Assert.That(scan.Visible, Is.False);
            Assert.That(window.CloneButton.Disabled, Is.True);

            window.Populate(new CloningConsoleBoundUserInterfaceState("Patient", null, false,
                ClonerStatus.Ready, true, true, true, false));
            Assert.That(scan.Visible, Is.True);
            Assert.That(brain.Visible, Is.False);
            Assert.That(window.CloneButton.Disabled, Is.True);
        });
    }

    [TestCase(360, 300)]
    [TestCase(800, 470)]
    public async Task ScreenPreviewAndCountersHaveTheirOwnSpace(int width, int height)
    {
        await Client.WaitAssertion(() =>
        {
            using var window = new CommunicationsConsoleMenu();
            var tabs = window.FindControl<MessagingControls>("MessagingControls");
            var broadcast = tabs.FindControl<Button>("BroadcastButton");
            var radio = tabs.FindControl<Button>("AnnounceButton");
            tabs.CanRadioAnnounce = false;
            tabs.CanScreenBroadcast = true;
            Assert.That(radio.Disabled, Is.True);
            Assert.That(broadcast.Disabled, Is.False);

            tabs.CurrentTab = 1;
            window.SetSize = new Vector2(width, height);
            window.Measure(window.SetSize);
            window.Arrange(UIBox2.FromDimensions(Vector2.Zero, window.SetSize));
            var preview = tabs.FindControl<SpriteView>("BroadcastEntityDisplay");
            var input = tabs.FindControl<TextEdit>("ScreenMessageInput");
            var count = tabs.FindControl<Label>("BroadcastBottomCharLimitLabel");
            Assert.That(preview.Height, Is.GreaterThan(0));
            Assert.That(input.GlobalPosition.Y, Is.GreaterThanOrEqualTo(preview.GlobalPosition.Y + preview.Height));
            Assert.That(count.GlobalPosition.Y, Is.GreaterThanOrEqualTo(input.GlobalPosition.Y + input.Height));
            Assert.That(broadcast.GlobalPosition.Y, Is.GreaterThanOrEqualTo(count.GlobalPosition.Y + count.Height));
            Assert.That(broadcast.GlobalPosition.X + broadcast.Width, Is.LessThanOrEqualTo(width));
        });
    }
}
