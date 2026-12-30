using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// How the Escalation director populates a map (#58). What manifests, when and where is decided and tested in the
    /// core (DirectorTests); these cover the raid it follows, the units it spawns and what clients see.
    /// </summary>
    [TestFixture]
    public sealed class EscalationDirectorTests : ChoirPlayModeTests
    {
        /* Duplicated from SessionAssetPaths: this assembly cannot reference the editor-only asmdef. */
        private const string PowerPrefabPath = "Assets/LightRaiders/Prefabs/Power.prefab";
        private const string ChoristerPrefabPath = "Assets/LightRaiders/Prefabs/Chorister.prefab";
        private const string DominionPrefabPath = "Assets/LightRaiders/Prefabs/Dominion.prefab";
        private const string ThronePrefabPath = "Assets/LightRaiders/Prefabs/Throne.prefab";
        private const int OtherLayer = 7;
        private const int LethalDamage = 10000;
        private const int StartingBudget = ChoirTuning.SoloBudgetAtStart;

        private static readonly Vector3 OffScreen = new Vector3(30f, 0f, -30f);

        [UnityTest]
        public IEnumerator ANewRaid_ManifestsOffScreen_WithinTheBudget_AndGroupsPatrolOnceTheirGlowEnds()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            AddDirector(server, new[] { PowerPrefabPath, ChoristerPrefabPath }, new Vector3(0f, 0f, 16f), OffScreen);

            yield return _harness.WaitUntil(() => Units(server).Count > 0, "Nothing manifested.");
            List<ChoirUnit> first = Units(server);
            Vector3[] starts = first.Select(unit => unit.transform.position).ToArray();
            Assert.That(starts.Select(start => NetworkSessionHarness.PlanarDistance(start, OffScreen)),
                Is.All.LessThan(GroupFormation.RadiusMeters), "A unit manifested away from the only off-screen point.");

            bool clientSawGlow = false;
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(Units(server).Sum(unit => ChoirTuning.Cost(unit.Rank)), Is.LessThanOrEqualTo(StartingBudget));
                NetworkObject view = NetworkSessionHarness.FindOnView(raider.Client.ClientManager.Objects.Spawned, first[0].ObjectId);
                clientSawGlow |= view != null && view.GetComponent<ChoirUnit>().IsGlowing;
                return first.Select((unit, i) => NetworkSessionHarness.PlanarDistance(unit.transform.position, starts[i])).All(walked => walked > 3f);
            }, "The group never walked its route.", 15f);
            Assert.That(clientSawGlow, "The client never saw the unit appear.");
        }

        [UnityTest]
        public IEnumerator AManifestingUnit_NeitherMovesNorAttacks_UntilTheGlowEnds()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            // Each one where it would act at once.
            uint end = server.TimeManager.Tick + Director.ManifestTicks(server.TimeManager.TickRate);
            Vector3[] starts = { new Vector3(4f, 0f, 4f), new Vector3(-1.1f, 0f, 0f), new Vector3(0f, 0f, -5f) };
            NetworkObject[] units = new[] { PowerPrefabPath, ChoristerPrefabPath, DominionPrefabPath }
                .Select((path, i) => Spawn(server, path, starts[i], nob => nob.GetComponent<ChoirUnit>().ServerManifest())).ToArray();
            uint[] AttackTicks() => new[]
            {
                units[0].GetComponent<Power>().StateStartTick,
                units[1].GetComponent<Chorister>().StateStartTick,
                units[2].GetComponent<Dominion>().StateStartTick
            };

            yield return _harness.WaitUntil(() =>
            {
                if (server.TimeManager.Tick >= end)
                    return true;
                Assert.That(units.Select(unit => unit.transform.position), Is.EqualTo(starts), "A unit moved while it was manifesting.");
                Assert.That(units.Select(unit => unit.GetComponent<ChoirUnit>().IsManifesting), Is.All.True);
                return false;
            }, "Server ticks never advanced.");

            uint[] firstAttacks = new uint[units.Length];
            yield return _harness.WaitUntil(() =>
            {
                uint[] ticks = AttackTicks();
                for (int i = 0; i < ticks.Length; i++)
                    firstAttacks[i] = firstAttacks[i] == 0 ? ticks[i] : firstAttacks[i];
                return firstAttacks.All(tick => tick != 0);
            }, "A unit never attacked after its glow.");
            Assert.That(firstAttacks, Is.All.GreaterThanOrEqualTo(end), "A unit attacked while it was manifesting.");
        }

        [UnityTest]
        public IEnumerator AKilledPack_IsNotReplacedAtOnce_AndANewRaidOwesNothingToTheLast()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            // Choristers alone: what a pack leaves of the budget never buys another.
            AddDirector(server, new[] { ChoristerPrefabPath }, OffScreen);
            yield return _harness.WaitUntil(() => Units(server).Count > 0, "Nothing manifested.");

            foreach (ChoirUnit unit in Units(server))
                unit.GetComponent<Health>().ApplyDamageOnServer(LethalDamage);
            Assert.That(Units(server), Is.Empty);

            uint twoPeriods = (uint)(2 * ChoirTuning.GroupPeriodSeconds * server.TimeManager.TickRate);
            uint end = server.TimeManager.Tick + twoPeriods;
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(Units(server), Is.Empty, "The pack was replaced at once.");
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.");

            raider.Client.ClientManager.StopConnection();
            yield return _harness.WaitUntil(() => !server.GetComponent<RaidService>().InProgress, "The raid never reset.");
            yield return AddNeutralRaider(server, 1, new RaiderHandle());
            uint soon = server.TimeManager.Tick + twoPeriods;
            yield return _harness.WaitUntil(() => Units(server).Count > 0, "Nothing manifested in the new raid.");
            Assert.That(server.TimeManager.Tick, Is.LessThanOrEqualTo(soon), "The new raid waited for the kills of the last one.");
        }

        [UnityTest]
        public IEnumerator AGroupThatSeeksRaiders_HeadsForOneItCannotNotice_AndPatrolsWhenThereIsNone()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 30f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            Vector3 start = new Vector3(0f, 0f, -20f);
            Vector3 waypoint = new Vector3(6f, 0f, -20f);

            ChoirSpawner.SpawnGroup(server, LoadPrefab(PowerPrefabPath), 1, start, LayerMember.Surface,
                CreateRoute(waypoint), seeksRaiders: true);
            Transform power = Units(server).Single().transform;
            yield return _harness.WaitUntil(() => power.position.z > start.z + 3f, "It never headed for the Raider.");

            server.GetComponent<LayerService>().ServerMove(raider.Server, OtherLayer);
            yield return _harness.WaitUntil(() => NetworkSessionHarness.PlanarDistance(power.position, waypoint) < 0.5f,
                "It never went back to its route.");
        }

        [UnityTest]
        public IEnumerator AThrone_ManifestsOnceAt80_EveryClientHearsOfIt_AndDeathBecomesFinal()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f), new Vector3(3f, 1f, 0f));
            RaiderHandle outside = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, outside);
            RaiderHandle inside = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, inside);
            RaidAnnouncements[] heard = { AddAnnouncements(outside.Client), AddAnnouncements(inside.Client) };
            server.GetComponent<LayerService>().ServerMove(inside.Server, OtherLayer);
            RaidService raid = server.GetComponent<RaidService>();
            MakeWalkable(server);
            AddDirector(server, new[] { ThronePrefabPath }, OffScreen);

            while (raid.Escalation < 70f)
                yield return Jump(raid, outside.Client);
            uint twoPeriods = (uint)(2 * ChoirTuning.GroupPeriodSeconds * server.TimeManager.TickRate);
            yield return _harness.WaitForServerTicks(server, twoPeriods);
            Assert.That(Units(server), Is.Empty, "A Throne manifested below 80.");
            Assert.That(raid.DeathIsFinal, Is.False);

            yield return Jump(raid, outside.Client);
            yield return _harness.WaitUntil(() => Units(server).Count > 0, "No Throne manifested at 80.");
            Assert.That(raid.DeathIsFinal, Is.True);
            yield return _harness.WaitUntil(() => heard.All(client => client.LastRank == ChoirRank.Throne), "A client never heard of the Throne.");

            uint end = server.TimeManager.Tick + twoPeriods;
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(Units(server).Count, Is.EqualTo(1), "Only one Throne may be alive.");
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.");
        }

        // ----- helpers -----

        private RaidAnnouncements AddAnnouncements(NetworkManager client)
        {
            GameObject go = new GameObject("TestAnnouncements");
            _sceneObjects.Add(go);
            RaidAnnouncements announcements = go.AddComponent<RaidAnnouncements>();
            announcements.SetNetworkManager(client);
            return announcements;
        }

        private IEnumerator Jump(RaidService raid, NetworkManager client)
        {
            float target = raid.Escalation + ChoirTuning.DebugJumpStep;
            client.ClientManager.Broadcast(new EscalationJumpBroadcast());
            yield return _harness.WaitUntil(() => raid.Escalation >= target, "The server never applied the debug jump.");
        }

        private void AddDirector(NetworkManager server, string[] prefabPaths, params Vector3[] positions)
        {
            PatrolRoute route = CreateRoute(OffScreen, OffScreen + new Vector3(0f, 0f, 20f));
            ManifestPoint[] points = positions.Select(position =>
            {
                GameObject point = new GameObject("TestManifestPoint");
                _sceneObjects.Add(point);
                point.transform.position = position;
                point.AddComponent<LayerInfo>();
                ManifestPoint manifestPoint = point.AddComponent<ManifestPoint>();
                manifestPoint.Configure(route);
                return manifestPoint;
            }).ToArray();

            EscalationDirector director = server.gameObject.AddComponent<EscalationDirector>();
            director.Configure(prefabPaths.Select(LoadPrefab).ToArray(), points);
            director.SetNetworkManager(server);
        }

        private static List<ChoirUnit> Units(NetworkManager server) =>
            server.GetComponent<RaidService>().Spawned<ChoirUnit>().Select(nob => nob.GetComponent<ChoirUnit>()).ToList();
    }
}
