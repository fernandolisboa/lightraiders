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
    /// The Chorister pack (#56). Whom it hunts, when it strikes and how members push apart are decided and tested in
    /// the core (ChoristerBrainTests, PackSpacingTests); these cover what the core cannot see: the run over the
    /// NavMesh, real damage, replication and bodies.
    /// </summary>
    [TestFixture]
    public sealed class ChoristerTests : ChoirPlayModeTests
    {
        /* Duplicated from SessionAssetPaths: this assembly cannot reference the editor-only asmdef. */
        private const string ChoristerPrefabPath = "Assets/LightRaiders/Prefabs/Chorister.prefab";

        [UnityTest]
        public IEnumerator Pack_ReachesARaider_AndStrikesAfterTheWindUp_SeenByTheClient()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            Chorister chorister = SpawnPack(server, new Vector3(0f, 0f, 8f))[0];
            uint windUpStart = 0;
            bool clientSawGlow = false;
            bool ClientSeesGlow()
            {
                Chorister view = ViewOf(raider.Client, chorister);
                return view != null && view.IsWindingUp && view.IsGlowing;
            }
            yield return _harness.WaitUntil(() =>
            {
                if (windUpStart == 0 && chorister.IsWindingUp)
                    windUpStart = chorister.StateStartTick;
                clientSawGlow |= ClientSeesGlow();
                return raider.ServerHealth.Shield < raider.ServerHealth.MaxShield;
            }, "The Chorister never struck.");

            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield - ChoristerTuning.MeleeDamage));
            Assert.That(raider.ServerHealth.LastDamageTick - windUpStart,
                Is.EqualTo(ChoristerBrain.WindUpTicks(server.TimeManager.TickRate)), "The blow must follow the full wind-up.");
            yield return _harness.WaitUntil(() => clientSawGlow || ClientSeesGlow(), "The client never saw the wind-up.");
        }

        [UnityTest]
        public IEnumerator SteppingOutOfReachDuringTheWindUp_TakesNoDamage()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            MakeWalkable(server);

            Chorister chorister = SpawnPack(server, new Vector3(-1.15f, 0f, 0f))[0];
            yield return _harness.WaitUntil(() => chorister.IsWindingUp, "The Chorister never attacked.");

            // Placed rather than walked: input takes a few of the wind-up's ticks to reach the server.
            CharacterController body = raider.Server.GetComponent<CharacterController>();
            body.enabled = false;
            raider.Server.transform.position += new Vector3(0f, 0f, 2.5f);
            body.enabled = true;
            yield return _harness.WaitUntil(() => !chorister.IsWindingUp, "The wind-up never ended.");

            Assert.That(NetworkSessionHarness.PlanarDistance(raider.Server.transform.position, chorister.transform.position),
                Is.GreaterThan(ChoristerTuning.ReachMeters), "The Raider was not out of reach.");
            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield), "A Raider out of reach took damage.");
        }

        [UnityTest]
        public IEnumerator ARaiderWhoRunsStraightAway_IsStillCaughtAndHit()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            SpawnPack(server, new Vector3(-3f, 0f, 0f));
            raider.Scripted.Intent = new RaiderIntent { Move = new Vector2(1f, 0f), AimPoint = new Vector3(40f, 0f, 0f) };

            yield return _harness.WaitUntil(
                () => raider.ServerHealth.Shield < raider.ServerHealth.MaxShield, "A fleeing Raider was never hit.");
            Assert.That(raider.Server.transform.position.x, Is.GreaterThan(3f), "The Raider was hit without having fled.");
        }

        [UnityTest]
        public IEnumerator TwoHits_KillAChorister()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, -5f));
            RaiderHandle shooter = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, shooter);

            Chorister chorister = SpawnPack(server, Vector3.zero)[0];
            int id = chorister.ObjectId;
            Health health = chorister.GetComponent<Health>();
            Assert.That(health.Shield, Is.EqualTo(0), "Choir units have no Shield.");

            // Real shots, which also proves that a flat shot strikes its low body.
            shooter.Scripted.Intent = new RaiderIntent { AimPoint = Vector3.zero, FirePressed = true };
            yield return _harness.WaitUntil(() => health.CurrentHealth < health.MaxHealth, "The first shot never hit.");
            Assert.That(health.CurrentHealth, Is.EqualTo(ChoristerTuning.MaxHealth / 2));
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOnView(server.ServerManager.Objects.Spawned, id) == null,
                "The second shot never killed the Chorister.");
        }

        [UnityTest]
        public IEnumerator Pack_DoesNotStackOnOnePoint()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            Vector3 start = new Vector3(0f, 0f, 8f);
            Chorister[] pack = SpawnPack(server, Enumerable.Repeat(start, ChoristerTuning.MaxPackSize).ToArray());
            // By position, not by strikes: a full pack downs a Raider before the last member need swing.
            yield return _harness.WaitUntil(
                () => pack.All(member => NetworkSessionHarness.PlanarDistance(member.transform.position, Vector3.zero) < 2f),
                "The pack never arrived.", 20f);
            yield return _harness.WaitForServerTicks(server, server.TimeManager.TickRate);

            for (int i = 0; i < pack.Length; i++)
            {
                for (int j = i + 1; j < pack.Length; j++)
                {
                    float apart = NetworkSessionHarness.PlanarDistance(pack[i].transform.position, pack[j].transform.position);
                    Assert.That(apart, Is.GreaterThan(ChoristerTuning.SpacingMeters * 0.5f), "Members " + i + " and " + j + " are stacked.");
                }
            }
        }

        [UnityTest]
        public IEnumerator Raider_WalksOutThroughAPackThatSurroundsThem()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            // No NavMesh, so the ring stays closed around the Raider.
            Vector3[] ring = Enumerable.Range(0, 8)
                .Select(i => Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 0f, 1f)).ToArray();
            SpawnPack(server, ring);

            raider.Scripted.Intent = new RaiderIntent { Move = new Vector2(1f, 0f), AimPoint = new Vector3(30f, 0f, 0f) };
            yield return _harness.WaitUntil(() => raider.Server.transform.position.x > 3f, "The pack blocked the Raider.");
            Assert.That(Mathf.Abs(raider.Server.transform.position.z), Is.LessThan(0.1f), "The Raider slid around a body.");
        }

        private Chorister[] SpawnPack(NetworkManager server, params Vector3[] positions)
        {
            ChoirGroup group = new ChoirGroup();
            return positions
                .Select(position => Spawn(server, ChoristerPrefabPath, position, nob => nob.GetComponent<ChoirUnit>().ServerAssign(group))
                    .GetComponent<Chorister>())
                .ToArray();
        }

        private static Chorister ViewOf(NetworkManager client, Chorister chorister)
        {
            NetworkObject view = NetworkSessionHarness.FindOnView(client.ClientManager.Objects.Spawned, chorister.ObjectId);
            return view != null ? view.GetComponent<Chorister>() : null;
        }
    }
}
