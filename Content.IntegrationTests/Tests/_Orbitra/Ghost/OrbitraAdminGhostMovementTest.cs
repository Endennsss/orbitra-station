using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server.GameTicking;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.Friction;
using Content.Shared.Movement.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests.Tests._Orbitra.Ghost;

public sealed class OrbitraAdminGhostMovementTest : GameTest
{
    [Test]
    public async Task MovingAdminGhostCanTakeAndReleaseHelm()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ghost = SEntMan.SpawnAttachedTo(ServerGameTicker.AdminObserverPrototypeName, map.GridCoords);
            var helm = SEntMan.SpawnAttachedTo("ComputerShuttle", map.GridCoords);
            var body = SEntMan.GetComponent<PhysicsComponent>(ghost);
            var mover = SEntMan.GetComponent<InputMoverComponent>(ghost);
            var physics = Server.System<SharedPhysicsSystem>();
            var console = Server.System<ShuttleConsoleSystem>();
            try
            {
                Assert.That(body.BodyType, Is.EqualTo(BodyType.Kinematic));
                Assert.That(mover.CanMove, Is.True);
                physics.SetLinearVelocity(ghost, Vector2.UnitX, body: body);
                SEntMan.EnsureComponent<PilotComponent>(ghost);
                console.AddPilot(helm, ghost, SEntMan.GetComponent<ShuttleConsoleComponent>(helm));
                Assert.That(mover.CanMove, Is.False);

                Server.System<TileFrictionController>().UpdateBeforeSolve(false, 1f / 60f);
                Assert.That(body.LinearVelocity.Length(), Is.LessThan(1f));
                console.RemovePilot(ghost);
                Assert.That(mover.CanMove, Is.True);
                Assert.That(body.BodyType, Is.EqualTo(BodyType.Kinematic));
            }
            finally
            {
                SEntMan.DeleteEntity(ghost);
                SEntMan.DeleteEntity(helm);
            }
        });
    }
}
