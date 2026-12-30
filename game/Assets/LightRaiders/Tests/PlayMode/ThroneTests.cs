using System.Collections;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for the Throne (#63). When it casts, at whom, and whom it hunts is decided and tested in the core
    /// (ThroneBrainTests, HunterTests, DoorRuleTests); these cover real damage, cover, doors, speed, and what clients
    /// draw.
    /// </summary>
    public sealed class ThroneTests : ChoirPlayModeTests
    {
        private const string ThronePrefabPath = "Assets/LightRaiders/Prefabs/Throne.prefab";
        private const string DummyTargetPrefabPath = "Assets/LightRaiders/Prefabs/DummyTarget.prefab";
        private const int ShotDamage = 25;

        [UnityTest]
        public IEnumerator Circles_StrikeARaiderWhoStandsStillBehindCover_AndMissOneWhoKeepsMoving()
        {
            NetworkManager server = StartServer(new Vector3(6f, 1f, 0f), new Vector3(-6f, 1f, 0f));
            RaiderHandle still = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, still);
            RaiderHandle mover = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, mover);
            CreateBox("Wall", new Vector3(3f, 1.5f, 0f), new Vector3(1f, 3f, 8f));
            mover.Scripted.Intent = new RaiderIntent { Move = Vector2.left };
            yield return _harness.WaitUntil(
                () => mover.Server.transform.position.x < -6.2f, "The second Raider never moved.");

            Throne throne = SpawnThrone(server, Vector3.zero);
            yield return _harness.WaitUntil(() => throne.Circles.Count > 0, "The Throne never cast.");
            Assert.That(throne.Circles.Count, Is.EqualTo(2), "Each Raider nearby gets a circle.");
            yield return _harness.WaitUntil(
                () => View(still.Client, throne) != null && View(still.Client, throne).DrawnCircles == 2, "The circles were never drawn.");
            Assert.That(Lost(still), Is.EqualTo(0), "It struck during the wind-up.");

            yield return _harness.WaitUntil(() => throne.Circles.Count == 0, "The cast never landed.");
            Assert.That(Lost(still), Is.EqualTo(ThroneTuning.CircleDamage), "Cover must not help.");
            Assert.That(Lost(mover), Is.EqualTo(0), "Moving must help.");
            yield return _harness.WaitUntil(() => View(still.Client, throne).DrawnCircles == 0, "The circles stayed on the floor.");
        }

        [UnityTest]
        public IEnumerator ARaiderWhoRunsStraight_GetsAwayUnhurt()
        {
            NetworkManager server = StartServer(new Vector3(-29f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            raider.Scripted.Intent = new RaiderIntent { Move = Vector2.right };

            Vector3 start = new Vector3(-35f, 0f, 0f);
            Throne throne = SpawnThrone(server, start);
            bool cast = false;
            yield return _harness.WaitUntil(() =>
            {
                cast |= throne.Circles.Count > 0;
                return raider.Server.transform.position.x > 30f;
            }, "The Raider never crossed the floor.", 25f);

            Assert.That(cast, "It was never close enough to cast.");
            Assert.That(throne.transform.position.x, Is.GreaterThan(start.x + 20f), "It did not give chase.");
            Assert.That(NetworkSessionHarness.PlanarDistance(throne.transform.position, raider.Server.transform.position),
                Is.GreaterThan(12f), "The Raider did not get away.");
            Assert.That(Lost(raider), Is.EqualTo(0));
        }

        /* An open Layer that is not the Surface is an Undercroft. */
        private static readonly LayerSize[] EnteredLayers = { LayerSize.Large, LayerSize.Open };

        [UnityTest]
        public IEnumerator Hunt_FollowsARaiderItNeverSaw_IntoALargeInteriorOrTheUndercroft_AndBackOut(
            [ValueSource(nameof(EnteredLayers))] LayerSize size)
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Door inside = CreateDoorToRoom(size).Linked;
            MakeWalkable(server);
            yield return TakeDoor(raider);

            Throne throne = SpawnThrone(server, new Vector3(0f, 0f, 20f));
            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(throne) == RoomLayer, "The Throne never followed the Raider in.", 20f);

            raider.Scripted.Intent = new RaiderIntent { Move = Vector2.down };
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.PlanarDistance(raider.Server.transform.position, inside.transform.position) < 1.2f,
                "The Raider never reached the door.");
            raider.Scripted.Intent = new RaiderIntent { Interact = true };
            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(raider.Server) == LayerMember.Surface, "The Raider never came back out.");
            raider.Scripted.Intent = new RaiderIntent();

            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(throne) == LayerMember.Surface, "The Throne never followed the Raider out.", 20f);
        }

        [UnityTest]
        public IEnumerator Hunt_NeverEntersASmallInterior_AndKeepsAwayFromItsDoor()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Door door = CreateDoorToRoom(LayerSize.Small);
            MakeWalkable(server);
            yield return TakeDoor(raider);

            Throne throne = SpawnThrone(server, new Vector3(0f, 0f, 5f));
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(LayerMember.ServerLayerOf(throne), Is.EqualTo(LayerMember.Surface), "A Throne entered a Small interior.");
                return NetworkSessionHarness.PlanarDistance(throne.transform.position, door.transform.position) >= ChoirTuning.RefugeMeters;
            }, "The Throne never cleared the doorstep.", 20f);

            uint end = server.TimeManager.Tick + (uint)(2 * ChoirTuning.MemorySeconds * server.TimeManager.TickRate);
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(NetworkSessionHarness.PlanarDistance(throne.transform.position, door.transform.position),
                    Is.GreaterThanOrEqualTo(ChoirTuning.RefugeMeters), "The Throne came back to the doorstep.");
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.", 30f);
        }

        [UnityTest]
        public IEnumerator Hunt_IsNotKeptOut_ByThoseWhoCrowdTheFarSideOfTheDoor()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Door inside = CreateDoorToRoom(LayerSize.Large).Linked;
            MakeWalkable(server);
            yield return TakeDoor(raider);
            // The Raider stands on the exit point, which leaves only the two corners behind them.
            Spawn(server, DummyTargetPrefabPath, inside.ExitPosition + new Vector3(ArrivalSlots.Spacing, 0f, ArrivalSlots.Spacing));
            Spawn(server, DummyTargetPrefabPath, inside.ExitPosition + new Vector3(-ArrivalSlots.Spacing, 0f, ArrivalSlots.Spacing));
            Physics.SyncTransforms();

            Throne throne = SpawnThrone(server, new Vector3(0f, 0f, 10f));
            Assert.That(inside.TryFindArrivalPosition(ChoirTuning.BodyRadiusMeters(ChoirRank.Throne), 2f, throne.NetworkObject, out _), Is.False,
                "Precondition: no slot should be free.");
            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(throne) == RoomLayer, "The Throne waited at the door.", 20f);
        }

        [UnityTest]
        public IEnumerator AFlatShot_HitsTheThrone_ThoughItLooksAirborne()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, -8f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Throne throne = SpawnThrone(server, Vector3.zero);
            Health health = throne.GetComponent<Health>();

            raider.Scripted.Intent = new RaiderIntent { AimPoint = Vector3.zero, FirePressed = true };

            yield return _harness.WaitUntil(() => health.CurrentHealth < health.MaxHealth, "No shot hit the Throne.");
            Assert.That((health.MaxHealth - health.CurrentHealth) % ShotDamage, Is.EqualTo(0));
        }

        // ----- helpers -----

        private static Throne SpawnThrone(NetworkManager server, Vector3 position)
            => Spawn(server, ThronePrefabPath, position).GetComponent<Throne>();

        private static Throne View(NetworkManager client, Throne throne)
        {
            NetworkObject view = NetworkSessionHarness.FindOnView(client.ClientManager.Objects.Spawned, throne.ObjectId);
            return view != null ? view.GetComponent<Throne>() : null;
        }

        /// <summary>How much of its bars a Raider has lost.</summary>
        private static int Lost(RaiderHandle raider)
        {
            Health health = raider.ServerHealth;
            return health.MaxShield - health.Shield + health.MaxHealth - health.CurrentHealth;
        }
    }
}
