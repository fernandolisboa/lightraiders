using System.Collections;
using FishNet.Managing;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// The Choir through doors (#59). Which units a door admits and when a hunter follows or keeps away is decided
    /// and tested in the core (DoorRuleTests, HunterTests, PowerBrainTests); these cover the walk to a real door, the
    /// move between Layers, where the unit lands and who sees it.
    /// </summary>
    public partial class PowerTests
    {
        private const int RoomLayer = 3;
        private static readonly Vector3 RoomOrigin = new Vector3(300f, 0f, 300f);

        [UnityTest]
        public IEnumerator Door_ALargeInterior_IsEnteredBehindTheRaider_AndSeenOnlyFromInside()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f), new Vector3(-35f, 1f, -35f));
            RaiderHandle runner = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, runner);
            RaiderHandle outsider = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, outsider);
            Door door = CreateDoorToRoom(LayerSize.Large);
            MakeWalkable(server);

            Power power = SpawnPower(server, new Vector3(0f, 0f, 10f));
            int id = power.ObjectId;
            yield return ExpectAttack(power, "The Power never noticed the Raider.");
            yield return _harness.WaitUntil(() => PowerOnView(outsider.Client, id) != null, "The client outside never saw the Power.");

            yield return TakeDoor(runner);
            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(power) == RoomLayer, "The Power never followed into the Large interior.", 20f);

            Assert.That(NetworkSessionHarness.PlanarDistance(power.transform.position, door.Linked.ExitPosition), Is.LessThan(2f),
                "The Power did not arrive at the door.");
            // The Raider still stands on the exit point.
            Assert.That(NetworkSessionHarness.PlanarDistance(power.transform.position, runner.Server.transform.position),
                Is.GreaterThan(0.9f), "The Power landed inside the Raider.");

            yield return _harness.WaitUntil(
                () => PowerOnView(runner.Client, id) != null
                    && NetworkSessionHarness.PlanarDistance(PowerOnView(runner.Client, id).transform.position, power.transform.position) < 1f,
                "The client inside never saw the Power arrive.");
            yield return _harness.WaitUntil(() => PowerOnView(outsider.Client, id) == null, "The client outside still sees the Power.");
        }

        [UnityTest]
        public IEnumerator Door_ASmallInterior_IsNeverEntered_AndTheHunterKeepsAway()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Door door = CreateDoorToRoom(LayerSize.Small);
            MakeWalkable(server);

            Power power = SpawnPower(server, new Vector3(0f, 0f, 5f));
            yield return ExpectAttack(power, "The Power never noticed the Raider.");
            yield return TakeDoor(raider);

            yield return _harness.WaitUntil(() =>
            {
                Assert.That(LayerMember.ServerLayerOf(power), Is.EqualTo(LayerMember.Surface), "A unit entered a Small interior.");
                return NetworkSessionHarness.PlanarDistance(power.transform.position, door.transform.position) >= ChoirTuning.RefugeMeters;
            }, "The hunter never cleared the doorstep.", 20f);

            // Past the group's memory: it is still waiting, not wandering back.
            uint end = server.TimeManager.Tick + (uint)(2 * ChoirTuning.MemorySeconds * server.TimeManager.TickRate);
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(NetworkSessionHarness.PlanarDistance(power.transform.position, door.transform.position),
                    Is.GreaterThanOrEqualTo(ChoirTuning.RefugeMeters), "The hunter came back to the doorstep.");
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.", 30f);
        }

        [UnityTest]
        public IEnumerator Door_WhenTheTargetHides_TheHunterTurnsToAnotherRaider()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f), new Vector3(12f, 1f, 0f));
            RaiderHandle hider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, hider);
            RaiderHandle other = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, other);
            CreateDoorToRoom(LayerSize.Small);
            MakeWalkable(server);

            Power power = SpawnPower(server, new Vector3(0f, 0f, 5f));
            yield return ExpectAttack(power, "The Power never noticed anyone.");
            yield return TakeDoor(hider);

            yield return _harness.WaitUntil(
                () => other.ServerHealth.Shield < other.ServerHealth.MaxShield, "The Power never turned to the other Raider.", 20f);
            Assert.That(LayerMember.ServerLayerOf(power), Is.EqualTo(LayerMember.Surface));
        }

        [UnityTest]
        public IEnumerator Door_AfterTheHunt_TheUnitGoesBackToItsRoute()
        {
            // The second Raider keeps the raid going once the first is gone.
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f), new Vector3(-35f, 1f, -35f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            RaiderHandle bystander = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, bystander);
            CreateDoorToRoom(LayerSize.Large);
            MakeWalkable(server);
            Vector3 start = new Vector3(0f, 0f, 10f);
            Vector3 end = new Vector3(10f, 0f, 10f);

            Power power = SpawnPower(server, start, new ChoirGroup(), new Patrol(CreateRoute(start, end)));
            yield return ExpectAttack(power, "The Power never noticed the Raider.");
            yield return TakeDoor(raider);
            yield return _harness.WaitUntil(() => LayerMember.ServerLayerOf(power) == RoomLayer, "The Power never followed.", 20f);

            server.ServerManager.Despawn(raider.Server);

            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(power) == LayerMember.Surface
                    && NetworkSessionHarness.PlanarDistance(power.transform.position, end) < 0.5f,
                "The Power never went back to its route.", 30f);
        }

        /// <summary>
        /// A door on the Surface at the origin, linked to one in a room of its own far away (ADR-0008).
        /// </summary>
        private Door CreateDoorToRoom(LayerSize size)
        {
            CreateBox("RoomFloor", RoomOrigin + new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f));

            GameObject room = new GameObject("TestRoom");
            _sceneObjects.Add(room);
            room.AddComponent<LayerInfo>().Configure(RoomLayer, "Test room", size);

            Door outside = CreateDoor(Vector3.zero, Vector3.back, LayerMember.Surface);
            Door inside = CreateDoor(RoomOrigin + new Vector3(0f, 0f, -10f), Vector3.forward, RoomLayer);
            Door.Link(outside, inside);
            return outside;
        }

        private Door CreateDoor(Vector3 position, Vector3 facing, int layer)
        {
            GameObject go = new GameObject("TestDoor");
            _sceneObjects.Add(go);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            Door door = go.AddComponent<Door>();
            door.Configure(layer, null, null);
            return door;
        }

        private IEnumerator TakeDoor(RaiderHandle raider)
        {
            raider.Scripted.Intent = new RaiderIntent { Interact = true };
            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(raider.Server) == RoomLayer, "The Raider never took the door.");
            raider.Scripted.Intent = new RaiderIntent();
        }
    }
}
