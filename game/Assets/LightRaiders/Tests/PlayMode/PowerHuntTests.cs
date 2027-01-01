using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// The Power on the move (#55). Whom it notices and hunts is decided and tested in the core (HunterTests,
    /// PowerBrainTests); these cover the NavMesh, the real shots, Layers and replication.
    /// </summary>
    public partial class PowerTests
    {
        [UnityTest]
        public IEnumerator Patrol_FollowsItsRoute_OnWalkableGround_AndEveryClientSeesIt()
        {
            NetworkManager server = StartServer(new Vector3(-30f, 1f, -30f), new Vector3(30f, 1f, -30f));
            RaiderHandle first = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, first);
            RaiderHandle second = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, second);

            // Across the straight line between the first two waypoints.
            CreateBox("Wall", new Vector3(3f, 1f, 0f), new Vector3(1f, 2f, 4f));
            MakeWalkable(server);
            Vector3[] loop = { Vector3.zero, new Vector3(6f, 0f, 0f), new Vector3(3f, 0f, 5f), Vector3.zero };
            Power power = SpawnPower(server, loop[0], new ChoirGroup(), new Patrol(CreateRoute(loop.Take(3).ToArray())));

            NetworkManager[] clients = { first.Client, second.Client };
            foreach (NetworkManager client in clients)
                yield return _harness.WaitUntil(() => PowerOnView(client, power.ObjectId) != null, "A client never saw the Power.");
            Transform[] views = { power.transform, PowerOnView(clients[0], power.ObjectId).transform, PowerOnView(clients[1], power.ObjectId).transform };

            // A slow frame can hold several ticks, so what is sampled here may lie a few steps apart.
            const float tolerance = 1f;
            int[] visited = new int[views.Length];
            List<Vector3> trail = new List<Vector3> { loop[0], power.transform.position };
            yield return _harness.WaitUntil(() =>
            {
                Vector3 position = power.transform.position;
                Assert.That(NavMesh.SamplePosition(position, out NavMeshHit ground, 1f, NavMesh.AllAreas)
                    && NetworkSessionHarness.PlanarDistance(ground.position, position) < 0.1f, Is.True, "The Power left the walkable area at " + position + ".");
                if (NetworkSessionHarness.PlanarDistance(position, trail[trail.Count - 1]) > 0.1f)
                    trail.Add(position);

                for (int i = 0; i < views.Length; i++)
                {
                    Vector3 seen = views[i].position;
                    Assert.That(trail.Min(point => NetworkSessionHarness.PlanarDistance(point, seen)), Is.LessThan(tolerance), "A client saw the Power off its path, at " + seen + ".");
                    if (visited[i] < loop.Length && NetworkSessionHarness.PlanarDistance(seen, loop[visited[i]]) < tolerance)
                        visited[i]++;
                }

                return visited.All(count => count == loop.Length);
            }, () => "Waypoints passed on the server and each client: " + string.Join(", ", visited) + ".", 30f);

            Assert.That(power.StateStartTick, Is.EqualTo(0), "The Power attacked with nobody around.");
        }

        [UnityTest]
        public IEnumerator PatrolSpawner_PutsOneGroupOnARoute_SideBySide_InItsLayer()
        {
            NetworkManager server = StartServer(new Vector3(-30f, 1f, -30f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            PatrolRoute route = CreateRoute(Vector3.zero, new Vector3(0f, 0f, 10f));
            route.gameObject.AddComponent<LayerInfo>().Configure(OtherLayer, "Test", LayerSize.Large);

            PatrolSpawner spawner = server.gameObject.AddComponent<PatrolSpawner>();
            spawner.Configure(LoadPrefab(PowerPrefabPath), new[] { route }, unitsPerRoute: 2);
            spawner.SetNetworkManager(server);

            Power[] powers = server.ServerManager.Objects.Spawned.Values
                .Select(nob => nob.GetComponent<Power>()).Where(power => power != null).ToArray();
            Assert.That(powers.Length, Is.EqualTo(2));
            Assert.That(powers.Select(LayerMember.ServerLayerOf), Is.All.EqualTo(OtherLayer));
            Assert.That(powers[0].GetComponent<ChoirUnit>().Group, Is.SameAs(powers[1].GetComponent<ChoirUnit>().Group));

            yield return _harness.WaitUntil(() => powers.All(power => power.transform.position.z > 5f), "The group never walked its route.");
            Assert.That(NetworkSessionHarness.PlanarDistance(powers[0].transform.position, powers[1].transform.position),
                Is.EqualTo(GroupFormation.SpacingMeters).Within(0.3f), "The group did not walk side by side.");
        }

        [UnityTest]
        public IEnumerator Patrol_AMemberWhoFellBehind_HeadsForTheGroupsWaypoint()
        {
            NetworkManager server = StartServer(new Vector3(-30f, 1f, -30f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            ChoirGroup group = new ChoirGroup();
            Patrol patrol = new Patrol(CreateRoute(Vector3.zero, new Vector3(0f, 0f, 10f), new Vector3(10f, 0f, 10f)));
            SpawnPower(server, Vector3.zero, group, patrol);
            Power straggler = SpawnPower(server, new Vector3(6f, 0f, 0f), group, patrol);

            float closestToTheFirst = float.PositiveInfinity;
            yield return _harness.WaitUntil(() =>
            {
                closestToTheFirst = Mathf.Min(closestToTheFirst, NetworkSessionHarness.PlanarDistance(straggler.transform.position, Vector3.zero));
                return straggler.transform.position.z > 5f;
            }, "The straggler never followed its group.");
            Assert.That(closestToTheFirst, Is.GreaterThan(4f), "The straggler went to a waypoint the group had already passed.");
        }

        [UnityTest]
        public IEnumerator OffScreen_ThePowerClosesIn_AndAttacksOnceOnScreen()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            // Down-screen, where a Raider sees the least.
            Power power = SpawnPower(server, new Vector3(0f, 0f, -12f));
            yield return ExpectAttack(power, "The Power never came close enough to attack.");

            Vector3 offset = power.transform.position - raider.Server.transform.position;
            Assert.That(ViewRectangle.Contains(offset.x, offset.z), Is.True, "It attacked from off-screen, at " + offset + ".");
            Assert.That(offset.z, Is.LessThan(-ViewRectangle.Down + 0.5f), "It came closer than it had to.");
        }

        [UnityTest]
        public IEnumerator Sight_DoesNotCrossLayers()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            LayerService layers = server.GetComponent<LayerService>();
            layers.ServerMove(raider.Server, OtherLayer);

            Power power = SpawnPower(server, new Vector3(0f, 0f, -12f));
            yield return ExpectNoStep(server, power, "The Power saw a Raider in another Layer.");

            layers.ServerMove(raider.Server, LayerMember.Surface);
            yield return ExpectStepToward(power, raider, "The Power never saw the Raider in its own Layer.");
        }

        [UnityTest]
        public IEnumerator Shot_IsHeardThroughCover_ButNotFromAnotherLayer()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            CreateBox("Wall", new Vector3(4f, 1f, 0f), new Vector3(1f, 2f, 6f));
            MakeWalkable(server);
            LayerService layers = server.GetComponent<LayerService>();
            Power power = SpawnPower(server, Vector3.zero);
            Vector3 away = new Vector3(30f, 0f, 0f);

            layers.ServerMove(raider.Server, OtherLayer);
            yield return FireOnce(server, raider, away);
            yield return ExpectNoStep(server, power, "The Power heard a shot in another Layer.");

            layers.ServerMove(raider.Server, LayerMember.Surface);
            yield return ExpectNoStep(server, power, "The Power noticed a silent Raider through a wall.");

            yield return FireOnce(server, raider, away);
            yield return ExpectAttack(power, "The Power never came around the cover to attack.");
        }

        [UnityTest]
        public IEnumerator Damage_GivesTheShooterAway_ButNotFromAnotherLayer()
        {
            // Farther than the Power sees or hears, but within reach of a shot.
            NetworkManager server = StartServer(new Vector3(0f, 1f, -17.5f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            LayerService layers = server.GetComponent<LayerService>();
            Power power = SpawnPower(server, Vector3.zero);
            Health health = power.GetComponent<Health>();

            layers.ServerMove(raider.Server, OtherLayer);
            yield return FireOnce(server, raider, Vector3.zero);
            Assert.That(health.CurrentHealth, Is.LessThan(health.MaxHealth), "The shot never hit.");
            yield return ExpectNoStep(server, power, "The Power went after a Raider in another Layer.");

            layers.ServerMove(raider.Server, LayerMember.Surface);
            yield return ExpectNoStep(server, power, "The Power noticed the Raider before the shot.");

            yield return FireOnce(server, raider, Vector3.zero);
            yield return ExpectStepToward(power, raider, "The Power never went after the Raider who shot it.");
        }

        [UnityTest]
        public IEnumerator TheSilenceRelic_KeepsAShotFromBeingHeard()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            CreateBox("Wall", new Vector3(4f, 1f, 0f), new Vector3(1f, 2f, 6f));
            MakeWalkable(server);
            Power power = SpawnPower(server, Vector3.zero);
            Vector3 away = new Vector3(30f, 0f, 0f);

            NetworkSessionHarness.Wear(raider.Server, ItemId.SilenceRelic);
            yield return FireOnce(server, raider, away);
            yield return ExpectNoStep(server, power, "The Power heard a silent shot.");

            // Positive control: the Relic was the only thing in the way.
            NetworkSessionHarness.Wear(raider.Server, ItemId.WaygateRelic);
            yield return FireOnce(server, raider, away);
            yield return ExpectAttack(power, "The Power never heard the shot.");
        }

        [UnityTest]
        public IEnumerator TheSilenceRelic_DoesNotHideAShotThatHits()
        {
            // Farther than the Power sees or hears, but within reach of a shot.
            NetworkManager server = StartServer(new Vector3(0f, 1f, -17.5f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            Power power = SpawnPower(server, Vector3.zero);
            NetworkSessionHarness.Wear(raider.Server, ItemId.SilenceRelic);

            yield return FireOnce(server, raider, Vector3.zero);
            yield return ExpectStepToward(power, raider, "The Power never went after the Raider who shot it.");
        }

        [UnityTest]
        public IEnumerator Noticing_AlertsTheGroup_AndNobodyElse()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            // Both are too far away to notice the Raider by themselves.
            ChoirGroup group = new ChoirGroup();
            Power member = SpawnPower(server, new Vector3(0f, 0f, -20f), group);
            Power stranger = SpawnPower(server, new Vector3(4f, 0f, -20f), new ChoirGroup());
            yield return ExpectNoStep(server, member, "The Power noticed the Raider alone.");

            SpawnPower(server, Vector3.zero, group);
            yield return ExpectStepToward(member, raider, "The group was never alerted.");
            Assert.That(stranger.transform.position, Is.EqualTo(new Vector3(4f, 0f, -20f)), "A Power outside the group was alerted.");
        }

        [UnityTest]
        public IEnumerator LosingEveryone_SendsThePowerBackToItsRoute()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 12f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            Vector3 end = new Vector3(-6f, 0f, 0f);

            Power power = SpawnPower(server, Vector3.zero, new ChoirGroup(), new Patrol(CreateRoute(Vector3.zero, end)));
            yield return ExpectAttack(power, "The Power never hunted the Raider.");
            Assert.That(power.transform.position.z, Is.GreaterThan(3f), "The hunt never led it off its route.");

            server.GetComponent<LayerService>().ServerMove(raider.Server, OtherLayer);
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.PlanarDistance(power.transform.position, end) < 0.5f,
                "The Power never went back to its route.", 20f);
        }

        // ----- helpers -----

        private Power SpawnPower(NetworkManager server, Vector3 position, ChoirGroup group, Patrol patrol = null)
            => Spawn(server, PowerPrefabPath, position, nob => nob.GetComponent<ChoirUnit>().ServerAssign(group, patrol)).GetComponent<Power>();

        /// <summary>Pulls the trigger until a shot leaves, and waits until every shot has landed.</summary>
        private IEnumerator FireOnce(NetworkManager server, RaiderHandle raider, Vector3 aim)
        {
            // Turn first: a shot follows the facing of its tick.
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };
            yield return _harness.WaitForServerTicks(server, 10);

            RaiderWeapon weapon = raider.Server.GetComponent<RaiderWeapon>();
            uint before = weapon.LastShotTick;
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim, FirePressed = true };
            yield return _harness.WaitUntil(() => weapon.LastShotTick != before, "The Raider never fired.");
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };

            yield return _harness.WaitForServerTicks(server, 10);
            yield return _harness.WaitUntil(() => FindBolt(server) == null, "The shot never landed.");
        }

        private IEnumerator ExpectNoStep(NetworkManager server, Power power, string failure)
        {
            Vector3 start = power.transform.position;
            uint end = server.TimeManager.Tick + server.TimeManager.TickRate;
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(power.transform.position, Is.EqualTo(start), failure);
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.");
        }

        private IEnumerator ExpectStepToward(Power power, RaiderHandle raider, string failure)
        {
            float start = NetworkSessionHarness.PlanarDistance(power.transform.position, raider.Server.transform.position);
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.PlanarDistance(power.transform.position, raider.Server.transform.position) < start - 1f,
                failure);
        }
    }
}
