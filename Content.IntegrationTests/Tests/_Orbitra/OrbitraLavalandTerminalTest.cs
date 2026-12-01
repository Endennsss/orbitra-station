using Content.Client._Orbitra.Lavaland;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Orbitra.Lavaland;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Orbitra;

public sealed class OrbitraLavalandTerminalTest : GameTest
{
    [Test]
    public async Task DispatchShowsHomeCoordinatesAndPickupAvailability()
    {
        await Client.WaitAssertion(() =>
        {
            using var window = new OrbitraLavalandWindow();
            window.Display(new LavalandConsoleState(LavalandShipLocation.Unknown, null, null, false), LavalandSide.Station);
            Assert.That(window.RequestButton.Disabled, Is.True);
            Assert.That(window.Home.Visible, Is.False);

            window.Display(new LavalandConsoleState(LavalandShipLocation.Lavaland, new Vector2i(123, 456),
                new Vector2i(9, 28), true), LavalandSide.Outpost);
            Assert.That(window.RequestButton.Disabled, Is.False);
            Assert.That(window.Home.Visible, Is.True);
            Assert.That(window.Home.Text, Does.Contain("123").And.Contain("456"));
        });
    }
}
