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
    /// PlayMode tests for the Dominion (#61). Its timing, targets, armor arcs and beam footprint are decided and
    /// tested in the core (DominionBrainTests, DominionArmorTests, DominionBeamTests); these cover real shots, cover,
    /// turning, and what each client draws. Without a NavMesh, as here, a Dominion turns where it stands. A new one
    /// faces up-screen (+Z).
    /// </summary>
    public sealed class DominionTests : ChoirPlayModeTests
    {
        private const string DominionPrefabPath = "Assets/LightRaiders/Prefabs/Dominion.prefab";
        private const int PlateHit = 5;
        private const int WeakPointHit = 50;

        /// <summary>Beyond the Dominion's reach, so that it never charges, and within a bolt's.</summary>
        private const float OutOfReachMeters = 13f;

        [UnityTest]
        public IEnumerator Shot_FromBehind_StrikesTheSpine_AndOnlyTheShooterSeesAWeakPointHit()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, -5f), new Vector3(-30f, 1f, -30f));
            RaiderHandle shooter = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, shooter);
            RaiderHandle observer = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, observer);
            yield return Aim(server, shooter, Vector3.zero);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(
                () => View(shooter.Client, dominion) != null && View(observer.Client, dominion) != null, "A client never saw the Dominion.");
            yield return FireOnce(shooter, Vector3.zero);

            yield return _harness.WaitUntil(() => View(shooter.Client, dominion).IsShowingWeakPointHit, "The shooter saw no weak point hit.");
            Assert.That(View(shooter.Client, dominion).IsShowingPlateHit, Is.False);
            Assert.That(View(observer.Client, dominion).IsShowingWeakPointHit, Is.False, "Someone else's hit was shown.");
            Assert.That(Lost(dominion), Is.EqualTo(WeakPointHit));
        }

        [UnityTest]
        public IEnumerator Shot_FromTheFront_OutOfChargeAndBeam_BouncesOffPlate()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, OutOfReachMeters));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            yield return Aim(server, raider, Vector3.zero);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(() => View(raider.Client, dominion) != null, "The client never saw the Dominion.");
            yield return FireOnce(raider, Vector3.zero);

            yield return _harness.WaitUntil(() => View(raider.Client, dominion).IsShowingPlateHit, "The shooter saw no plate hit.");
            Assert.That(View(raider.Client, dominion).IsShowingWeakPointHit, Is.False);
            Assert.That(dominion.State, Is.EqualTo(DominionState.Ready));
            Assert.That(Lost(dominion), Is.EqualTo(PlateHit));
        }

        private static readonly DominionState[] AttackStates = { DominionState.Charging, DominionState.Firing };

        [UnityTest]
        public IEnumerator Shot_FromTheFront_StrikesTheCore_DuringChargeAndBeam([ValueSource(nameof(AttackStates))] DominionState state)
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 5f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            yield return Aim(server, raider, Vector3.zero);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(() => dominion.State == state, "The Dominion never reached " + state + ".");
            yield return FireOnce(raider, Vector3.zero);

            yield return _harness.WaitUntil(() => Lost(dominion) > 0, "The shot never landed.");
            Assert.That(Lost(dominion), Is.EqualTo(WeakPointHit));
        }

        [UnityTest]
        public IEnumerator Beam_WearsDownARaiderWhoStaysInIt_AfterAChargeEveryClientSees()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 5f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(
                () => View(raider.Client, dominion) != null && View(raider.Client, dominion).IsGlowing, "The charge was never drawn.");
            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield), "It struck during the charge.");

            yield return _harness.WaitUntil(() => View(raider.Client, dominion).DrawnBeamMeters > 0f, "The beam was never drawn.");
            Assert.That(View(raider.Client, dominion).DrawnBeamMeters, Is.EqualTo(DominionTuning.BeamLengthMeters));

            // Two pulses take the whole Shield and reach Health.
            yield return _harness.WaitUntil(
                () => raider.ServerHealth.CurrentHealth < raider.ServerHealth.MaxHealth, "The beam did not keep striking.");
            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Beam_StopsAtCover()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 6f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(() => dominion.State == DominionState.Charging, "The Dominion never charged.");
            CreateBox("Wall", new Vector3(0f, 1f, 3.5f), new Vector3(6f, 2f, 1f));

            float drawn = 0f;
            yield return _harness.WaitUntil(() =>
            {
                Dominion view = View(raider.Client, dominion);
                if (view != null)
                    drawn = Mathf.Max(drawn, view.DrawnBeamMeters);
                return dominion.State == DominionState.Ready;
            }, "The beam never ended.");

            Assert.That(drawn, Is.GreaterThan(0f).And.LessThan(3.5f), "The beam was drawn through the wall.");
            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield), "Cover must stop the beam.");
        }

        [UnityTest]
        public IEnumerator ARaiderCirclingAtFiveMeters_GetsBehindIt_AndStaysClearOfTheBeam()
        {
            const float radius = 5f;
            NetworkManager server = StartServer(new Vector3(0f, 1f, radius));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(() =>
            {
                Vector3 out_ = raider.Owned.transform.position - dominion.transform.position;
                out_.y = 0f;
                Vector3 around = new Vector3(out_.z, 0f, -out_.x).normalized;
                // Steer back onto the circle while going around it.
                Vector3 move = (around + out_.normalized * (radius - out_.magnitude)).normalized;
                raider.Scripted.Intent = new RaiderIntent { Move = new Vector2(move.x, move.z), AimPoint = Vector3.zero };

                float offFacing = NetworkSessionHarness.PlanarAngle(
                    dominion.transform.forward, raider.Server.transform.position - dominion.transform.position);
                return offFacing > 180f - DominionTuning.SpineHalfAngleDegrees;
            }, "The Raider never got behind it.", 20f);

            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield), "The beam caught a circling Raider.");
        }

        [UnityTest]
        public IEnumerator Turning_IsFortyDegreesASecond()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, -5f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Dominion dominion = SpawnDominion(server, Vector3.zero);
            yield return _harness.WaitUntil(() => Quaternion.Angle(dominion.transform.rotation, Quaternion.identity) > 1f, "It never turned.");
            uint startTick = server.TimeManager.Tick;
            float startYaw = dominion.transform.eulerAngles.y;

            yield return _harness.WaitForServerTicks(server, server.TimeManager.TickRate);

            float seconds = (float)((server.TimeManager.Tick - startTick) * server.TimeManager.TickDelta);
            float turned = Mathf.Abs(Mathf.DeltaAngle(startYaw, dominion.transform.eulerAngles.y));
            Assert.That(turned, Is.EqualTo(DominionTuning.TurnDegreesPerSecond * seconds).Within(3f));
        }

        private static readonly float[] InsideOffsets = { 0f, 0.4f, -0.4f };

        /// <summary>Raiders walk through Choir bodies, and this one is broad enough to hold a whole Raider.</summary>
        [UnityTest]
        public IEnumerator Dominion_CanBeShotFromInside([ValueSource(nameof(InsideOffsets))] float offset)
        {
            NetworkManager server = StartServer(new Vector3(offset, 1f, offset));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Vector3 aim = new Vector3(30f, 0f, offset);
            yield return Aim(server, raider, aim);
            Dominion dominion = SpawnDominion(server, Vector3.zero);

            yield return FireOnce(raider, aim);

            yield return _harness.WaitUntil(() => Lost(dominion) > 0, "The shot passed out of the body unnoticed.");
            Assert.That(Lost(dominion), Is.EqualTo(PlateHit), "A shot from the side must meet plate, once.");
        }

        // ----- helpers -----

        private Dominion SpawnDominion(NetworkManager server, Vector3 position)
            => Spawn(server, DominionPrefabPath, position).GetComponent<Dominion>();

        private static Dominion View(NetworkManager client, Dominion dominion)
        {
            NetworkObject view = NetworkSessionHarness.FindOnView(client.ClientManager.Objects.Spawned, dominion.ObjectId);
            return view != null ? view.GetComponent<Dominion>() : null;
        }

        private static int Lost(Dominion dominion)
        {
            Health health = dominion.GetComponent<Health>();
            return health.MaxHealth - health.CurrentHealth;
        }

        /// <summary>Turns first: a shot follows the facing of its tick.</summary>
        private IEnumerator Aim(NetworkManager server, RaiderHandle raider, Vector3 aim)
        {
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };
            yield return _harness.WaitForServerTicks(server, 10);
        }

        /// <summary>Pulls the trigger until one shot leaves.</summary>
        private IEnumerator FireOnce(RaiderHandle raider, Vector3 aim)
        {
            RaiderWeapon weapon = raider.Server.GetComponent<RaiderWeapon>();
            uint before = weapon.LastShotTick;
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim, FirePressed = true };
            yield return _harness.WaitUntil(() => weapon.LastShotTick != before, "The Raider never fired.");
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };
        }
    }
}
