using System;
using System.Collections.Generic;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class DominionBrainTests
    {
        private const int TicksPerSecond = 30;
        private const uint ChargeTicks = 45;
        private const uint BeamTicks = 60;
        private const uint AttackPeriodTicks = 180;

        private static readonly PerceivedRaider[] Nobody = new PerceivedRaider[0];

        private static PerceivedRaider Visible(float x, float z, int id = 1) => new PerceivedRaider(id, x, z, true);

        private static PerceivedRaider Hidden(float x, float z, int id = 1) => new PerceivedRaider(id, x, z, false);

        private static DominionBrain NewBrain() => new DominionBrain(TicksPerSecond, new ChoirGroup());

        /// <summary>One decision of a Dominion that faces up-screen.</summary>
        private static DominionAction Next(DominionBrain brain, uint tick, params PerceivedRaider[] raiders) =>
            brain.Next(tick, 0f, 1f, raiders);

        private static DominionActionKind FirstDecision(params PerceivedRaider[] raiders) => Next(NewBrain(), 100, raiders).Kind;

        [Test]
        public void Tuning_IsTheOneOfThePrd()
        {
            Assert.That(DominionTuning.MaxHealth, Is.EqualTo(600));
            Assert.That(DominionTuning.SpeedMetersPerSecond, Is.EqualTo(1.5f));
            Assert.That(DominionTuning.TurnDegreesPerSecond, Is.EqualTo(40f));
            Assert.That(DominionTuning.BeamDamage, Is.EqualTo(30));
            Assert.That(DominionTuning.BeamPulseSeconds, Is.EqualTo(0.25));
            Assert.That(DominionTuning.BeamLengthMeters, Is.EqualTo(14f));
            Assert.That(DominionBrain.ChargeTicks(TicksPerSecond), Is.EqualTo(ChargeTicks));
            Assert.That(DominionBrain.BeamTicks(TicksPerSecond), Is.EqualTo(BeamTicks));
        }

        [Test]
        public void Attack_ChargesForASecondAndAHalf_ThenPulsesForTwoSeconds_EverySixSeconds()
        {
            var brain = NewBrain();
            var charges = new List<uint>();
            var pulses = new List<uint>();

            for (uint tick = 100; tick < 100 + 2 * AttackPeriodTicks; tick++)
            {
                DominionActionKind action = Next(brain, tick, Visible(0, 5)).Kind;
                if (action == DominionActionKind.BeginCharge)
                    charges.Add(tick);
                else if (action == DominionActionKind.Pulse && tick < 100 + AttackPeriodTicks)
                    pulses.Add(tick);
            }

            Assert.That(charges, Is.EqualTo(new uint[] { 100, 280 }));
            Assert.That(pulses, Is.EqualTo(new uint[] { 145, 153, 161, 169, 177, 185, 193, 201 }));
        }

        [Test]
        public void State_AndItsStartTick_FollowTheAttack()
        {
            var brain = NewBrain();
            Assert.That(brain.State, Is.EqualTo(DominionState.Ready));

            Next(brain, 100, Visible(0, 5));
            Next(brain, 144, Visible(0, 5));
            Assert.That(brain.State, Is.EqualTo(DominionState.Charging));
            Assert.That(brain.StateStartTick, Is.EqualTo(100));

            Next(brain, 145, Visible(0, 5));
            Assert.That(brain.State, Is.EqualTo(DominionState.Firing));
            Assert.That(brain.StateStartTick, Is.EqualTo(145));

            Next(brain, 204, Visible(0, 5));
            Assert.That(brain.State, Is.EqualTo(DominionState.Firing));
            Next(brain, 205, Visible(0, 5));
            Assert.That(brain.State, Is.EqualTo(DominionState.Ready));
            Assert.That(brain.StateStartTick, Is.EqualTo(205));
        }

        [Test]
        public void ChargeAndBeam_FollowTheRaider_EvenOffToTheSide_UntilTheyTakeCover()
        {
            var brain = NewBrain();
            Next(brain, 100, Visible(0, 5));

            DominionAction charging = Next(brain, 120, Visible(5, 0));
            Assert.That(charging.Kind, Is.EqualTo(DominionActionKind.Turn));
            Assert.That(new[] { charging.TargetX, charging.TargetZ }, Is.EqualTo(new[] { 5f, 0f }));

            DominionAction firing = Next(brain, 145, Visible(0, -5));
            Assert.That(firing.Kind, Is.EqualTo(DominionActionKind.Pulse));
            Assert.That(new[] { firing.TargetX, firing.TargetZ }, Is.EqualTo(new[] { 0f, -5f }));

            DominionAction hidden = Next(brain, 153, Hidden(5, 0));
            Assert.That(hidden.Kind, Is.EqualTo(DominionActionKind.Pulse));
            Assert.That(new[] { hidden.TargetX, hidden.TargetZ }, Is.EqualTo(new[] { 0f, 0f }), "It followed a Raider through cover.");
        }

        [Test]
        public void Beam_StaysWithTheRaiderItChargedAt_WhenANearerOneAppears()
        {
            var brain = NewBrain();
            Next(brain, 100, Visible(0, 6, id: 1));

            DominionAction action = Next(brain, 145, Visible(0, 2, id: 2), Visible(0, 6, id: 1));

            Assert.That(action.TargetZ, Is.EqualTo(6f));
        }

        [Test]
        public void ARaiderBehind_IsTurnedToward_BeforeAnyCharge()
        {
            var brain = NewBrain();

            DominionAction action = Next(brain, 100, Visible(0, -5));

            Assert.That(action.Kind, Is.EqualTo(DominionActionKind.Turn));
            Assert.That(action.TargetZ, Is.EqualTo(-5f));
            Assert.That(brain.State, Is.EqualTo(DominionState.Ready));
        }

        /* The charge can turn it 60 degrees. */
        [TestCase(58, DominionActionKind.BeginCharge)]
        [TestCase(62, DominionActionKind.Turn)]
        public void Charge_StartsOnlyOnARaiderItCanLineUpOnInTime(double degrees, DominionActionKind expected)
        {
            float x = (float)(5 * Math.Sin(degrees * Math.PI / 180));
            float z = (float)(5 * Math.Cos(degrees * Math.PI / 180));

            Assert.That(FirstDecision(Visible(x, z)), Is.EqualTo(expected));
        }

        [Test]
        public void NoCharge_WithoutLineOfSight_OffScreen_OrOutOfReach()
        {
            // Offsets are of the Raider from the unit, so a Raider up-screen sees the unit below them.
            Assert.That(FirstDecision(Visible(0, 6.5f)), Is.EqualTo(DominionActionKind.BeginCharge));
            Assert.That(FirstDecision(Visible(0, 6.7f)), Is.EqualTo(DominionActionKind.Approach), "Off-screen.");
            Assert.That(FirstDecision(Visible(11.9f, 0.5f)), Is.Not.EqualTo(DominionActionKind.Approach));
            Assert.That(FirstDecision(Visible(12.1f, 0.5f)), Is.EqualTo(DominionActionKind.Approach), "Out of reach.");
            Assert.That(FirstDecision(Hidden(0, 5)), Is.EqualTo(DominionActionKind.Patrol), "Never noticed.");
        }

        [Test]
        public void Nobody_MeansPatrol_AndAnAttackUnderWayFiresRegardless()
        {
            var brain = NewBrain();
            Assert.That(Next(brain, 100, Nobody).Kind, Is.EqualTo(DominionActionKind.Patrol));

            Next(brain, 101, Visible(0, 5));
            Assert.That(Next(brain, 146, Nobody).Kind, Is.EqualTo(DominionActionKind.Pulse));
        }

        [Test]
        public void ATargetWhoTookADoor_IsFollowedThroughIt()
        {
            var brain = NewBrain();
            Next(brain, 100, Visible(0, -5));

            Assert.That(Next(brain, 101, PerceivedRaider.Gone(1, 0, 3, canFollow: true)).Kind, Is.EqualTo(DominionActionKind.Follow));
        }

        [Test]
        public void ATargetInRefuge_IsKeptAwayFrom()
        {
            var brain = NewBrain();
            Next(brain, 100, Visible(0, -5));

            Assert.That(Next(brain, 101, PerceivedRaider.Gone(1, 0, 3, canFollow: false)).Kind, Is.EqualTo(DominionActionKind.Retreat));
            Assert.That(Next(brain, 102, PerceivedRaider.Gone(1, 0, 16, canFollow: false)).Kind, Is.EqualTo(DominionActionKind.None));
        }
    }
}
