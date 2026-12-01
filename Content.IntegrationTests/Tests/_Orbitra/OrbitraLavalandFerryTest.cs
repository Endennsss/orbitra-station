using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Power.Components;
using Content.Server.Shuttles.Components;
using Content.Shared.Atmos;
using Content.Shared.Cargo.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Light.Components;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Shuttles.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Orbitra;

[TestFixture]
public sealed class OrbitraLavalandFerryTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task WrenchOnlyUnfastensTheOrdinaryGenerator()
    {
        var map = await Pair.CreateTestMap();
        var installed = new List<EntityUid>();
        EntityUid ordinary = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<MapLoaderSystem>().TryLoadGrid(map.MapId,
                new ResPath("/Maps/_Orbitra/Lavaland/mining.yml"), out var ferry, offset: new Vector2(30, 30)), Is.True);
            var children = SEntMan.GetComponent<TransformComponent>(ferry!.Value).ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                if (SEntMan.GetComponent<MetaDataComponent>(child).EntityPrototype?.ID
                    is "GeneratorBasic" or "GeneratorBasic15kW" or "GravityGeneratorMini")
                    installed.Add(child);
            }

            Assert.That(installed, Has.Count.EqualTo(3));
            ordinary = SEntMan.SpawnAttachedTo("GeneratorBasic", map.GridCoords);
            SEntMan.System<SharedMapSystem>().SetTile(map.Grid, map.Tile.GridIndices + new Vector2i(0, 1), map.Tile.Tile);
            foreach (var generator in installed.Append(ordinary))
            {
                var transform = SEntMan.GetComponent<TransformComponent>(generator);
                Assert.That(transform.Anchored, Is.True);
                var standing = generator == ordinary
                    ? map.GridCoords.Offset(Vector2.UnitY)
                    : new EntityCoordinates(ferry.Value, -2.5f, -5.5f);
                var user = SEntMan.SpawnAttachedTo("MobHuman", standing);
                var wrench = SEntMan.SpawnAttachedTo("Wrench", standing);
                Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(user, wrench), Is.True);
                Assert.That(SEntMan.System<SharedInteractionSystem>().InteractUsing(user, wrench, generator, transform.Coordinates), Is.True);
                Assert.That(SEntMan.HasComponent<ActiveDoAfterComponent>(user), Is.EqualTo(generator == ordinary));
            }
        });

        await Pair.RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<TransformComponent>(ordinary).Anchored, Is.False);
            foreach (var generator in installed)
                Assert.That(SEntMan.GetComponent<TransformComponent>(generator).Anchored, Is.True);
        });
    }

    [TestCase("/Maps/_Orbitra/Lavaland/mining.yml", false)]
    [TestCase("/Maps/_Orbitra/Expeditions/expedition.yml", true)]
    public async Task FerryGeneratorsRestoreLightsAndRadarWithoutShorePower(string shipPath, bool expedition)
    {
        var map = await Pair.CreateTestMap();
        var batteries = SEntMan.System<SharedBatterySystem>();
        var devices = new List<EntityUid>();
        await Server.WaitAssertion(() =>
        {
            var loader = SEntMan.System<MapLoaderSystem>();
            Assert.That(loader.TryLoadGrid(map.MapId, new ResPath(shipPath),
                out var ferry, offset: new Vector2(30, 30)), Is.True);
            var children = SEntMan.GetComponent<TransformComponent>(ferry!.Value).ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                devices.Add(child);
                if (SEntMan.HasComponent<PowerNetworkBatteryComponent>(child))
                    batteries.SetCharge(child, 0);
            }
        });
        await Pair.RunSeconds(45);
        await Server.WaitAssertion(() =>
        {
            var apcs = devices.Where(SEntMan.HasComponent<ApcComponent>).ToArray();
            Assert.That(apcs, Is.Not.Empty);
            foreach (var apc in apcs)
                Assert.That(batteries.GetCharge(apc).Charge, Is.Positive);
            var lights = devices.Where(SEntMan.HasComponent<PoweredLightComponent>).ToArray();
            Assert.That(lights, Is.Not.Empty);
            foreach (var light in lights)
                Assert.That(SEntMan.GetComponent<PoweredLightComponent>(light).CurrentLit, Is.True);
            var radar = devices.Single(uid => SEntMan.HasComponent<RadarConsoleComponent>(uid) &&
                                              SEntMan.HasComponent<ApcPowerReceiverComponent>(uid));
            var charger = devices.Single(SEntMan.HasComponent<ChargerComponent>);
            var power = SEntMan.System<SharedPowerReceiverSystem>();
            Assert.That(power.IsPowered(radar), Is.True);
            Assert.That(power.IsPowered(charger), Is.True);
            Assert.That(devices.Any(SEntMan.HasComponent<CargoOrderConsoleComponent>), Is.False);

            if (!expedition)
                return;

            var directions = new HashSet<Direction>();
            var gyroscopes = 0;
            foreach (var device in devices)
            {
                if (!SEntMan.TryGetComponent<ThrusterComponent>(device, out var thruster))
                    continue;

                Assert.That(thruster.IsOn, Is.True, $"Двигатель {SEntMan.ToPrettyString(device)} выключен.");
                if (thruster.Type == ThrusterType.Angular)
                    gyroscopes++;
                else
                    directions.Add(SEntMan.GetComponent<TransformComponent>(device).LocalRotation.GetCardinalDir());
            }

            Assert.That(directions, Is.EquivalentTo(new[] { Direction.North, Direction.East, Direction.South, Direction.West }));
            Assert.That(gyroscopes, Is.Positive);
            var cabin = SEntMan.System<AtmosphereSystem>().GetTileMixture(radar);
            Assert.That(cabin, Is.Not.Null);
            Assert.That(cabin!.Pressure, Is.InRange(90f, 115f));
            Assert.That(cabin.GetMoles(Gas.Oxygen) / cabin.TotalMoles, Is.InRange(0.19f, 0.23f));
        });
    }
}
