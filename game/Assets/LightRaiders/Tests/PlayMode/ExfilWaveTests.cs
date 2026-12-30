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
    /// What an Exfil call brings down on its site (#62). The size and placing of the wave are decided and tested in
    /// the core (DirectorTests); these cover the call itself and what its units then do.
    /// </summary>
    [TestFixture]
    public sealed class ExfilWaveTests : ChoirPlayModeTests
    {
        /* Duplicated from SessionAssetPaths: this assembly cannot reference the editor-only asmdef. */
        private const string ChoristerPrefabPath = "Assets/LightRaiders/Prefabs/Chorister.prefab";
        private const string ExfilPrefabPath = "Assets/LightRaiders/Prefabs/ExfilSite.prefab";
        private const string HatchPrefabPath = "Assets/LightRaiders/Prefabs/Hatch.prefab";

        private const int LethalDamage = 10000;

        /* Out of sight and hearing of the Raider, who stands at the origin. */
        private static readonly Vector3 SitePosition = new Vector3(0f, 0f, 30f);
        private static readonly Vector3 ManifestPosition = new Vector3(30f, 0f, 30f);
        private static readonly Vector3 RouteEnd = new Vector3(30f, 0f, 10f);

        [UnityTest]
        public IEnumerator CallingAnIdleSite_RaisesEscalationOnce_AndCallingABusyOneChangesNothing()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            yield return AddNeutralRaider(server, 1, new RaiderHandle());
            RaidService raid = server.GetComponent<RaidService>();
            yield return _harness.WaitUntil(() => raid.InProgress, "No raid began.");
            ExfilSite site = Spawn(server, ExfilPrefabPath, SitePosition).GetComponent<ExfilSite>();

            float before = raid.Escalation;
            Assert.That(site.ServerCall(), Is.True);
            Assert.That(raid.Escalation - before, Is.EqualTo(ChoirTuning.ExfilCallStep).Within(0.01f));
            Assert.That(site.ServerCall(), Is.False);
            Assert.That(raid.Escalation - before, Is.EqualTo(ChoirTuning.ExfilCallStep).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator AWave_ReachesTheCalledSite_StaysUntilDeparture_ThenHeadsForTheRaider()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            yield return AddNeutralRaider(server, 1, new RaiderHandle());
            MakeWalkable(server);
            RaidService raid = server.GetComponent<RaidService>();
            yield return _harness.WaitUntil(() => raid.InProgress, "No raid began.");
            ExfilSite site = Spawn(server, ExfilPrefabPath, SitePosition).GetComponent<ExfilSite>();
            site.ServerSetCountdownSeconds(12f);
            AddDirector(server, new[] { ChoristerPrefabPath }, CreateRoute(ManifestPosition, RouteEnd), ManifestPosition);

            Assert.That(site.ServerCall(), Is.True);
            // Read at once: whatever is there now came with the call, not at the director's own pace.
            List<ChoirUnit> wave = Units(server);
            Assert.That(wave, Is.Not.Empty, "No wave manifested.");

            yield return _harness.WaitUntil(() => wave.All(unit => IsAtSite(unit)), "The wave never reached the site.", 15f);
            Assert.That(site.State, Is.EqualTo(ExfilState.Called), "The wave arrived after the departure.");

            yield return _harness.WaitUntil(() =>
            {
                if (site.State != ExfilState.Called)
                    return true;
                Assert.That(wave.All(IsAtSite), Is.True, "The wave left the site before the departure.");
                return false;
            }, "The Exfil never departed.", 15f);

            // Its route never comes this close to the Raider.
            yield return _harness.WaitUntil(
                () => wave.Any(unit => NetworkSessionHarness.PlanarDistance(unit.transform.position, Vector3.zero) < 15f),
                "The wave never headed for the Raider.", 15f);
        }

        [UnityTest]
        public IEnumerator OpeningAHatch_NeitherRaisesEscalation_NorSendsAWave()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            RaidService raid = server.GetComponent<RaidService>();
            yield return _harness.WaitUntil(() => raid.InProgress, "No raid began.");
            Hatch hatch = Spawn(server, HatchPrefabPath, Vector3.zero).GetComponent<Hatch>();
            MakeWalkable(server);
            // A wave would come on top of the director's own groups, which keep within the budget.
            AddDirector(server, new[] { ChoristerPrefabPath }, CreateRoute(ManifestPosition, RouteEnd), ManifestPosition);

            bool completed = false;
            bool sawUnits = false;
            float before = raid.Escalation;
            hatch.ServerChannelCompleted += (_, _) =>
            {
                completed = true;
                AssertQuiet();
            };
            Assert.That(hatch.ServerTryStartChannel(raider.Server), Is.True);
            yield return _harness.WaitUntil(() =>
            {
                // The Raider leaves when the channel ends, and the raid with them.
                if (!hatch.IsChannelling)
                    return true;
                sawUnits |= Units(server).Count > 0;
                AssertQuiet();
                return false;
            }, "The channel never ended.", 15f);
            Assert.That(completed, Is.True, "The channel was cancelled.");
            Assert.That(sawUnits, Is.True, "The director sent nothing, so there was nothing to measure.");

            void AssertQuiet()
            {
                // Time alone adds about 0.6 in five seconds.
                Assert.That(raid.Escalation - before, Is.LessThan(1f));
                Assert.That(Units(server).Sum(unit => ChoirTuning.Cost(unit.Rank)), Is.LessThanOrEqualTo(ChoirTuning.SoloBudgetAtStart));
            }
        }

        [UnityTest]
        public IEnumerator ACall_EndsWithItsRaid_SoTheNextOneMakesItsOwn()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            RaidService raid = server.GetComponent<RaidService>();
            yield return _harness.WaitUntil(() => raid.InProgress, "No raid began.");
            ExfilSite site = Spawn(server, ExfilPrefabPath, SitePosition).GetComponent<ExfilSite>();
            raid.ServerThroneManifested();
            Assert.That(site.ServerCall(), Is.True);

            raider.ServerHealth.ApplyDamageOnServer(LethalDamage);

            yield return _harness.WaitUntil(() => !raid.InProgress, "The raid never reset after its only Raider fell.");
            Assert.That(site.State, Is.EqualTo(ExfilState.Idle), "The next raid would find the Exfil already called.");
        }

        private static bool IsAtSite(ChoirUnit unit) =>
            NetworkSessionHarness.PlanarDistance(unit.transform.position, SitePosition) <= ExfilSite.ZoneRadius;
    }
}
