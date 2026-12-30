using System.Collections;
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
    /// The Herald (#60). When it sings, what breaks a song and where it stands are decided and tested in the core
    /// (HeraldBrainTests); these cover what a song does to the raid, what hits it and what clients see.
    /// </summary>
    [TestFixture]
    public sealed class HeraldTests : ChoirPlayModeTests
    {
        /* Duplicated from SessionAssetPaths: this assembly cannot reference the editor-only asmdef. */
        private const string HeraldPrefabPath = "Assets/LightRaiders/Prefabs/Herald.prefab";
        private const string PowerPrefabPath = "Assets/LightRaiders/Prefabs/Power.prefab";
        private const string ChoristerPrefabPath = "Assets/LightRaiders/Prefabs/Chorister.prefab";
        private const float SongTimeoutSeconds = (float)HeraldTuning.SongSeconds + 6f;

        /* To the Raider's side, at the distance it keeps: on their screen. */
        private static readonly Vector3 InPlace = new Vector3(-HeraldTuning.KeepMeters, 0f, 0f);
        private static readonly Vector3 OffScreen = new Vector3(30f, 0f, -30f);

        [UnityTest]
        public IEnumerator AnUnbrokenSong_RaisesEscalationOnce_AndBringsReinforcements()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            AddDirector(server, OffScreen, new[] { PowerPrefabPath, ChoristerPrefabPath }, OffScreen);
            RaidService raid = server.GetComponent<RaidService>();

            Herald herald = SpawnHerald(server, InPlace);
            yield return _harness.WaitUntil(() => View(raider.Client, herald) != null && View(raider.Client, herald).IsGlowing,
                "The client never saw the song.");
            float before = raid.Escalation;

            yield return _harness.WaitUntil(() => herald.State == HeraldState.Silent, "The song never ended.", SongTimeoutSeconds);

            ChoirUnit[] brought = Units(server).Where(unit => unit.IsReinforcement).ToArray();
            Assert.That(brought.Count(unit => unit.Rank == ChoirRank.Power), Is.EqualTo(HeraldTuning.SongPowers));
            Assert.That(brought.Count(unit => unit.Rank == ChoirRank.Chorister), Is.EqualTo(HeraldTuning.SongChoristers));
            Assert.That(brought.Select(unit => unit.IsManifesting), Is.All.True);

            yield return _harness.WaitForServerTicks(server, 30);
            // Time alone adds less than a point over a song.
            Assert.That(raid.Escalation - before, Is.InRange(ChoirTuning.HeraldSongStep, ChoirTuning.HeraldSongStep + 2f));
        }

        [UnityTest]
        public IEnumerator Damage_BreaksTheSong_AndNothingIsSummoned()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);
            AddDirector(server, OffScreen, new[] { PowerPrefabPath, ChoristerPrefabPath }, OffScreen);
            RaidService raid = server.GetComponent<RaidService>();

            Herald herald = SpawnHerald(server, InPlace);
            yield return _harness.WaitUntil(() => herald.State == HeraldState.Singing, "It never sang.");
            float before = raid.Escalation;

            herald.GetComponent<Health>().ApplyDamageOnServer(1);

            Assert.That(herald.State, Is.EqualTo(HeraldState.Silent));
            uint end = server.TimeManager.Tick + (uint)((HeraldTuning.SongSeconds + 1) * server.TimeManager.TickRate);
            yield return _harness.WaitUntil(() =>
            {
                Assert.That(herald.State, Is.EqualTo(HeraldState.Silent), "It sang again too soon.");
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.", SongTimeoutSeconds);
            Assert.That(Units(server).Where(unit => unit.IsReinforcement), Is.Empty);
            Assert.That(raid.Escalation - before, Is.LessThan(ChoirTuning.HeraldSongStep));
        }

        [UnityTest]
        public IEnumerator Reinforcements_AreCutToTheCapOf45()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            EscalationDirector director = AddDirector(server, OffScreen, new[] { ChoristerPrefabPath }, OffScreen);
            for (int i = 0; i < ChoirTuning.UnitCap - 3; i++)
                Spawn(server, ChoristerPrefabPath, OffScreen);
            yield return _harness.WaitForServerTicks(server, 5);
            int before = Units(server).Count;

            int came = director.ServerReinforce(ChoirRank.Chorister, ChoirTuning.UnitCap, Vector3.zero);

            Assert.That(came, Is.EqualTo(ChoirTuning.UnitCap - before));
            Assert.That(Units(server).Count, Is.EqualTo(ChoirTuning.UnitCap));
        }

        [UnityTest]
        public IEnumerator ARaiderWhoApproaches_IsBackedAwayFrom_AndNeverAttacked()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            MakeWalkable(server);

            Herald herald = SpawnHerald(server, new Vector3(-5f, 0f, 0f));

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.PlanarDistance(herald.transform.position, raider.Server.transform.position)
                    >= HeraldTuning.KeepMeters - HeraldTuning.KeepSlackMeters,
                "It never backed away.");
            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield));
        }

        [UnityTest]
        public IEnumerator ANormalShot_HitsIt()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 5f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            raider.Scripted.Intent = new RaiderIntent { AimPoint = Vector3.zero };
            yield return _harness.WaitForServerTicks(server, 10);

            // Without walkable ground it stays where it is.
            Health herald = SpawnHerald(server, Vector3.zero).GetComponent<Health>();
            raider.Scripted.Intent = new RaiderIntent { AimPoint = Vector3.zero, FirePressed = true };

            yield return _harness.WaitUntil(() => herald.CurrentHealth < herald.MaxHealth, "No shot landed.");
        }

        private static Herald SpawnHerald(NetworkManager server, Vector3 position) =>
            Spawn(server, HeraldPrefabPath, position).GetComponent<Herald>();

        private static Herald View(NetworkManager client, Herald herald)
        {
            NetworkObject view = NetworkSessionHarness.FindOnView(client.ClientManager.Objects.Spawned, herald.ObjectId);
            return view != null ? view.GetComponent<Herald>() : null;
        }
    }
}
