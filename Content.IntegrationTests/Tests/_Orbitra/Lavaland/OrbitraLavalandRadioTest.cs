using System.Linq;
using System.Numerics;
using Content.Client.UserInterface.Systems.Chat;
using Content.IntegrationTests.Fixtures;
using Content.Server._Orbitra.Lavaland;
using Content.Server.Power.Components;
using Content.Shared._Orbitra.Lavaland;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Radio;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Orbitra.Lavaland;

public sealed class OrbitraLavalandRadioTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task PickupRequestsAndCrewReachSupplyHeadsetsOnBothMapsOnce()
    {
        var home = await Pair.CreateTestMap();
        var session = ServerSession!;
        var previous = session.AttachedEntity;
        var historyStart = 0;
        var pickup = string.Empty;
        var sender = string.Empty;
        var channel = string.Empty;
        var rescue = string.Empty;
        const string OutpostDownlink = "Station to outpost";
        const string SameMap = "Both terminals on station";
        const string Passenger = "Passenger headset";
        const string CrewUplink = "Miner calling station";
        const string CrewDownlink = "Cargo calling miners";
        const string SurfaceLocal = "Miners on the surface";
        const string Common = "Common channel from station";
        const string Offline = "Cargo with relay removed";
        var terminalCoords = new EntityCoordinates(home.Grid, .5f, 1.5f);
        EntityUid station = default, outpost = default, listener = default;
        try
        {
            await Client.WaitPost(() => historyStart = Client.Resolve<IUserInterfaceManager>().GetUIController<ChatUIController>().History.Count);
            await Server.WaitAssertion(() =>
            {
                var maps = Server.System<SharedMapSystem>();
                var xform = Server.System<SharedTransformSystem>();
                var inventory = Server.System<InventorySystem>();
                var ferry = Server.System<OrbitraLavalandFerrySystem>();
                var radio = Server.System<OrbitraLavalandRadioSystem>();
                var loc = Server.Resolve<ILocalizationManager>();
                maps.SetTile(home.Grid, new Vector2i(0, 1), new Tile(1));
                maps.SetTile(home.Grid, new Vector2i(1, 1), new Tile(1));
                var telecom = SEntMan.SpawnAttachedTo("TelecomServerFilled", new EntityCoordinates(home.Grid, 1.5f, 1.5f));
                SComp<ApcPowerReceiverComponent>(telecom).NeedsPower = false;
                station = SEntMan.SpawnAttachedTo("OrbitraLavalandStationTerminal", terminalCoords);
                listener = SSpawnAtPosition("MobHuman", terminalCoords);
                Server.PlayerMan.SetAttachedEntity(session, listener);
                var headset = SSpawnAtPosition("ClothingHeadsetCargo", terminalCoords);
                Assert.That(inventory.TryEquip(listener, headset, "ears", force: true), Is.True);
                var ship = maps.CreateGridEntity(home.MapId);
                maps.SetTile(ship, Vector2i.Zero, home.Tile.Tile);
                xform.SetWorldPosition(ship, new Vector2(100, 100));
                ferry.RegisterExpedition(home.Grid, home.Grid, ship);
                var dispatch = (station, SComp<OrbitraLavalandTerminalComponent>(station));
                var state = ferry.GetState(dispatch);
                Assert.That(state.Location, Is.EqualTo(LavalandShipLocation.StationSpace));
                Assert.That(state.ShipPosition, Is.EqualTo(new Vector2i(100, 100)));
                var homePosition = xform.GetWorldPosition(station).Floored();
                Assert.That(state.HomePosition, Is.EqualTo(homePosition));
                var duplicate = SEntMan.SpawnAttachedTo("OrbitraLavalandStationTerminal", terminalCoords);
                Assert.That(ferry.TryRequestPickup((duplicate, SComp<OrbitraLavalandTerminalComponent>(duplicate)), listener), Is.False);
                Assert.That(ferry.TryRequestPickup(dispatch, listener), Is.True);
                Assert.That(ferry.TryRequestPickup(dispatch, listener), Is.False);
                Assert.That(ferry.TryGetLandingSurface(home.Grid, out _, out _), Is.False);
                Assert.That(ferry.TryGetLandingSurface(home.Grid, out _, out _, create: true), Is.True);
                Assert.That(ferry.TryGetRoute(out var route), Is.True);
                outpost = route!.OutpostTerminal!.Value;
                var outpostCoords = SComp<TransformComponent>(outpost).Coordinates;
                Assert.That(SComp<TransformComponent>(outpost).MapID, Is.Not.EqualTo(home.MapId));
                pickup = loc.GetString("orbitra-lavaland-pickup-station", ("x", homePosition.X), ("y", homePosition.Y));
                sender = SComp<MetaDataComponent>(station).EntityName;
                channel = loc.GetString("chat-radio-supply");

                var stranded = SSpawnAtPosition("MobHuman", outpostCoords);
                Assert.That(ferry.TryRequestPickup((outpost, SComp<OrbitraLavalandTerminalComponent>(outpost)), stranded), Is.True);
                rescue = loc.GetString("orbitra-lavaland-pickup-outpost", ("x", 9), ("y", 28));
                xform.SetCoordinates(listener, outpostCoords);
                radio.Broadcast(station, OutpostDownlink);
            });

            await Pair.RunSeconds(5);
            await Server.WaitAssertion(() =>
            {
                var xform = Server.System<SharedTransformSystem>();
                var inventory = Server.System<InventorySystem>();
                var radio = Server.System<OrbitraLavalandRadioSystem>();
                var surfaceCoords = SComp<TransformComponent>(outpost).Coordinates;
                var speaker = SSpawnAtPosition("MobHuman", surfaceCoords);
                var headset = SSpawnAtPosition("ClothingHeadsetCargo", surfaceCoords);
                Assert.That(inventory.TryEquip(speaker, headset, "ears", force: true), Is.True);
                var prototypes = Server.Resolve<IPrototypeManager>();
                void Speak(string text, string frequency = "Supply")
                {
                    var speech = new EntitySpokeEvent(speaker, text, prototypes.Index<RadioChannelPrototype>(frequency), null);
                    SEntMan.EventBus.RaiseLocalEvent(speaker, speech);
                    Assert.That(speech.Channel, Is.Null, text);
                }

                Speak(SurfaceLocal);
                xform.SetCoordinates(listener, terminalCoords);
                Speak(CrewUplink);
                xform.SetCoordinates(speaker, terminalCoords);
                xform.SetCoordinates(listener, surfaceCoords);
                Speak(CrewDownlink);
                Speak(Common, "Common");
                xform.Unanchor(outpost);
                Speak(Offline);
                xform.SetCoordinates(listener, terminalCoords);
                xform.SetCoordinates(outpost, terminalCoords);
                Assert.That(xform.AnchorEntity(outpost), Is.True);
                radio.Broadcast(station, SameMap);

                Assert.That(inventory.TryUnequip(listener, "ears", force: true), Is.True);
                var grey = SSpawnAtPosition("ClothingHeadsetGrey", terminalCoords);
                Assert.That(inventory.TryEquip(listener, grey, "ears", force: true), Is.True);
                radio.Broadcast(station, Passenger);
            });
            await Pair.RunTicksSync(5);
            await Client.WaitAssertion(() =>
            {
                var history = Client.Resolve<IUserInterfaceManager>().GetUIController<ChatUIController>().History;
                var messages = history.Skip(historyStart).Select(entry => entry.Msg).ToArray();
                foreach (var text in new[] { pickup, rescue, OutpostDownlink, SameMap })
                {
                    var received = messages.Where(msg => msg.Message == text).ToArray();
                    Assert.That(received, Has.Length.EqualTo(1), text);
                    Assert.That(received[0].Channel, Is.EqualTo(ChatChannel.Radio));
                    Assert.That(received[0].WrappedMessage, Does.Contain(sender).And.Contain(channel));
                }
                foreach (var text in new[] { CrewUplink, CrewDownlink, SurfaceLocal })
                {
                    var received = messages.Where(msg => msg.Message == text).ToArray();
                    Assert.That(received, Has.Length.EqualTo(1), text);
                    Assert.That(received[0].Channel, Is.EqualTo(ChatChannel.Radio));
                    Assert.That(received[0].WrappedMessage, Does.Contain(channel));
                }
                Assert.That(messages.Select(msg => msg.Message), Has.None.EqualTo(Passenger));
                Assert.That(messages.Select(msg => msg.Message), Has.None.EqualTo(Common));
                Assert.That(messages.Select(msg => msg.Message), Has.None.EqualTo(Offline));
            });
        }
        finally
        {
            await Server.WaitPost(() =>
            {
                Server.PlayerMan.SetAttachedEntity(session, previous);
                // Маршрут и поверхность живут до конца смены, дольше тестовой карты.
                SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent());
            });
            await Pair.RunTicksSync(2);
        }
    }
}
