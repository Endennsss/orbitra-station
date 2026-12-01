using System.Linq;
using Content.Client._Orbitra.Expeditions;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Orbitra.Expeditions;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Orbitra.Expeditions;

[TestFixture]
public sealed class OrbitraExpeditionSceneTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, Connected = true };

    [Test]
    public async Task ReconnectDuringDescentClearsExteriorView()
    {
        var testMap = await Pair.CreateTestMap();
        var ship = testMap.Grid.Owner;
        var ui = Client.Resolve<IUserInterfaceManager>();
        EntityUid passenger = default;
        await Server.WaitPost(() =>
        {
            passenger = SEntMan.SpawnAttachedTo("MobHuman", new EntityCoordinates(ship, .5f, .5f));
            Server.PlayerMan.SetAttachedEntity(ServerSession!, passenger);
        });
        await Pair.RunTicksSync(16);
        await Server.WaitPost(() => Server.Resolve<IEntityNetworkManager>().SendSystemNetworkMessage(
            new OrbitraExpeditionSceneEvent(SEntMan.GetNetEntity(ship), "Vega", true, Server.Resolve<IGameTiming>().CurTime),
            ServerSession!.Channel));
        await Pair.RunTicksSync(4);
        await Client.WaitAssertion(() =>
            Assert.That(ui.PopupRoot.Children.OfType<OrbitraExpeditionSceneView>().Count(), Is.EqualTo(1)));
        await Pair.Disconnect();
        await Pair.Connect();
        await Pair.RunTicksSync(5);
        await Client.WaitAssertion(() =>
            Assert.That(ui.PopupRoot.Children.OfType<OrbitraExpeditionSceneView>(), Is.Empty));
    }
}
