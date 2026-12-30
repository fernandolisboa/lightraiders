using System.Collections.Generic;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class PowerBrainTests
    {
        private const int TicksPerSecond = 30;
        private const uint WindUpTicks = 15;
        private const uint AttackPeriodTicks = 60;

        private static readonly PerceivedRaider[] Nobody = new PerceivedRaider[0];

        private static PerceivedRaider Visible(float x, float z, int id = 1) => new PerceivedRaider(id, x, z, true);

        private static PerceivedRaider Hidden(float x, float z, int id = 1) => new PerceivedRaider(id, x, z, false);

        private static PowerBrain NewBrain() => new PowerBrain(TicksPerSecond, new ChoirGroup());

        private static PowerActionKind FirstDecision(params PerceivedRaider[] raiders) => NewBrain().Next(100, raiders).Kind;

        [Test]
        public void Tuning_IsTheOneOfThePrd()
        {
            Assert.That(PowerTuning.MaxHealth, Is.EqualTo(100));
            Assert.That(PowerTuning.BoltDamage, Is.EqualTo(20));
            Assert.That(PowerTuning.SpeedMetersPerSecond, Is.EqualTo(3f));
            Assert.That(PowerBrain.WindUpTicks(TicksPerSecond), Is.EqualTo(WindUpTicks));
        }

        [Test]
        public void Attack_WindsUpForHalfASecond_ThenCastsOneBolt_EveryTwoSeconds()
        {
            var brain = NewBrain();
            var windUps = new List<uint>();
            var bolts = new List<uint>();

            for (uint tick = 100; tick < 100 + 3 * AttackPeriodTicks; tick++)
            {
                PowerActionKind action = brain.Next(tick, new[] { Visible(5, 0) }).Kind;
                if (action == PowerActionKind.BeginWindUp)
                    windUps.Add(tick);
                else if (action == PowerActionKind.CastBolt)
                    bolts.Add(tick);
            }

            Assert.That(windUps, Is.EqualTo(new uint[] { 100, 160, 220 }));
            Assert.That(bolts, Is.EqualTo(new uint[] { 115, 175, 235 }));
        }

        [Test]
        public void State_AndItsStartTick_FollowTheWindUp()
        {
            var brain = NewBrain();
            Assert.That(brain.State, Is.EqualTo(PowerState.Ready));

            brain.Next(100, new[] { Visible(5, 0) });
            brain.Next(107, Nobody);
            Assert.That(brain.State, Is.EqualTo(PowerState.WindingUp));
            Assert.That(brain.StateStartTick, Is.EqualTo(100));

            brain.Next(115, Nobody);
            Assert.That(brain.State, Is.EqualTo(PowerState.Ready));
            Assert.That(brain.StateStartTick, Is.EqualTo(115));
        }

        [Test]
        public void Aim_IsFixedWhenTheWindUpBegins()
        {
            var brain = NewBrain();

            PowerAction begin = brain.Next(100, new[] { Visible(5, 3) });
            Assert.That(new[] { begin.TargetX, begin.TargetZ }, Is.EqualTo(new[] { 5f, 3f }));

            for (uint tick = 101; tick < 115; tick++)
                Assert.That(brain.Next(tick, new[] { Visible(5, -3) }).Kind, Is.EqualTo(PowerActionKind.None));

            PowerAction cast = brain.Next(115, new[] { Visible(5, -3) });
            Assert.That(cast.Kind, Is.EqualTo(PowerActionKind.CastBolt));
            Assert.That(new[] { cast.TargetX, cast.TargetZ }, Is.EqualTo(new[] { 0f, 0f }), "The cast must not aim again.");
        }

        [Test]
        public void WindUp_EndsInABolt_EvenWhenTheTargetIsGone()
        {
            var brain = NewBrain();

            brain.Next(100, new[] { Visible(5, 0) });

            Assert.That(brain.Next(115, Nobody).Kind, Is.EqualTo(PowerActionKind.CastBolt));
        }

        [Test]
        public void Attack_BeginsAsSoonAsARaiderCanBeAttacked()
        {
            var brain = NewBrain();

            Assert.That(brain.Next(100, Nobody).Kind, Is.EqualTo(PowerActionKind.Patrol));
            Assert.That(brain.Next(101, new[] { Visible(5, 0) }).Kind, Is.EqualTo(PowerActionKind.BeginWindUp));
        }

        [Test]
        public void NobodyNoticed_Patrols()
        {
            Assert.That(FirstDecision(), Is.EqualTo(PowerActionKind.Patrol));
            Assert.That(FirstDecision(Hidden(5, 0)), Is.EqualTo(PowerActionKind.Patrol));
        }

        [Test]
        public void NoLineOfSight_ApproachesInsteadOfAttacking()
        {
            PowerAction action = NewBrain().Next(100, new[] { new PerceivedRaider(1, 5, -2, false, hasFired: true) });

            Assert.That(action.Kind, Is.EqualTo(PowerActionKind.Approach));
            Assert.That(new[] { action.TargetX, action.TargetZ }, Is.EqualTo(new[] { 5f, -2f }));
        }

        [Test]
        public void BetweenAttacks_StandsStill_ButFollowsATargetItCannotAttack()
        {
            var brain = NewBrain();
            brain.Next(100, new[] { Visible(5, 0) });
            brain.Next(115, new[] { Visible(5, 0) });

            Assert.That(brain.Next(116, new[] { Visible(5, 0) }).Kind, Is.EqualTo(PowerActionKind.None));
            Assert.That(brain.Next(117, new[] { Hidden(5, 0) }).Kind, Is.EqualTo(PowerActionKind.Approach));
        }

        [Test]
        public void AShotHeardDuringTheWindUp_IsRemembered()
        {
            var brain = NewBrain();
            brain.Next(100, new[] { Visible(5, 0) });
            brain.Next(107, new[] { new PerceivedRaider(2, 0, 9, false, hasFired: true) });
            brain.Next(115, Nobody);

            Assert.That(brain.Next(116, new[] { Hidden(0, 9, id: 2) }).Kind, Is.EqualTo(PowerActionKind.Approach));
        }

        // The offsets are the Raider's, so a Power up-screen of its target has the Raider below it.
        [TestCase(0, -14, 0, -14.5f, TestName = "OffScreen_ApproachesInsteadOfAttacking_PowerUpScreen")]
        [TestCase(0, 6, 0, 7, TestName = "OffScreen_ApproachesInsteadOfAttacking_PowerDownScreen")]
        [TestCase(-13, 0, -14, 0, TestName = "OffScreen_ApproachesInsteadOfAttacking_PowerToTheRight")]
        [TestCase(13, 0, 14, 0, TestName = "OffScreen_ApproachesInsteadOfAttacking_PowerToTheLeft")]
        public void OffScreen_ApproachesInsteadOfAttacking(float insideX, float insideZ, float outsideX, float outsideZ)
        {
            Assert.That(FirstDecision(Visible(insideX, insideZ)), Is.EqualTo(PowerActionKind.BeginWindUp));
            Assert.That(FirstDecision(Visible(outsideX, outsideZ)), Is.EqualTo(PowerActionKind.Approach));
        }

        [Test]
        public void OutOfBoltRange_ApproachesInsteadOfAttacking_EvenOnScreen()
        {
            PerceivedRaider corner = new PerceivedRaider(1, -18, -12, true, hasHurtUnit: true);

            Assert.That(corner.HasUnitOnScreen, Is.True);
            Assert.That(FirstDecision(corner), Is.EqualTo(PowerActionKind.Approach));
        }

        [Test]
        public void Target_IsTheNearestRaiderThatCanBeAttacked()
        {
            var brain = NewBrain();

            PowerAction action = brain.Next(100, new[]
            {
                Visible(0, -12, id: 1),
                new PerceivedRaider(2, 2, 0, false, hasFired: true),
                Visible(0, 7, id: 3),
                Visible(8, 0, id: 4),
                Visible(9, 0, id: 5)
            });

            Assert.That(new[] { action.TargetX, action.TargetZ }, Is.EqualTo(new[] { 8f, 0f }));
        }

        [Test]
        public void ATargetWhoTookADoor_IsFollowedThroughIt()
        {
            var brain = NewBrain();
            brain.Next(100, new[] { Visible(5, 0) });
            brain.Next(115, Nobody);

            PowerAction action = brain.Next(116, new[] { PerceivedRaider.Gone(1, 3, -2, canFollow: true) });

            Assert.That(action.Kind, Is.EqualTo(PowerActionKind.Follow));
            Assert.That(new[] { action.TargetX, action.TargetZ }, Is.EqualTo(new[] { 3f, -2f }));
        }

        [Test]
        public void ATargetInRefuge_IsKeptAwayFrom_ThenWaitedOut()
        {
            var brain = NewBrain();
            brain.Next(100, new[] { Visible(5, 0) });
            brain.Next(115, Nobody);

            Assert.That(brain.Next(116, new[] { PerceivedRaider.Gone(1, 5, 0, canFollow: false) }).Kind,
                Is.EqualTo(PowerActionKind.Retreat));
            Assert.That(brain.Refuges.Count, Is.EqualTo(1));

            // Far enough: it neither retreats nor goes back to a route that might pass the door.
            for (uint tick = 117; tick < 500; tick++)
            {
                Assert.That(brain.Next(tick, new[] { PerceivedRaider.Gone(1, 16, 0, canFollow: false) }).Kind,
                    Is.EqualTo(PowerActionKind.None));
            }
        }
    }
}
