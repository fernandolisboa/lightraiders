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

        private static PerceivedRaider Visible(float x, float z) => new PerceivedRaider(x, z, true);

        private static PowerActionKind FirstDecision(params PerceivedRaider[] raiders) =>
            new PowerBrain(TicksPerSecond).Next(100, raiders).Kind;

        [Test]
        public void Tuning_IsTheOneOfThePrd()
        {
            Assert.That(PowerTuning.MaxHealth, Is.EqualTo(100));
            Assert.That(PowerTuning.BoltDamage, Is.EqualTo(20));
            Assert.That(PowerBrain.WindUpTicks(TicksPerSecond), Is.EqualTo(WindUpTicks));
        }

        [Test]
        public void Attack_WindsUpForHalfASecond_ThenCastsOneBolt_EveryTwoSeconds()
        {
            var brain = new PowerBrain(TicksPerSecond);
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
            var brain = new PowerBrain(TicksPerSecond);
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
            var brain = new PowerBrain(TicksPerSecond);

            PowerAction begin = brain.Next(100, new[] { Visible(5, 3) });
            Assert.That(new[] { begin.AimX, begin.AimZ }, Is.EqualTo(new[] { 5f, 3f }));

            for (uint tick = 101; tick < 115; tick++)
                Assert.That(brain.Next(tick, new[] { Visible(5, -3) }).Kind, Is.EqualTo(PowerActionKind.None));

            PowerAction cast = brain.Next(115, new[] { Visible(5, -3) });
            Assert.That(cast.Kind, Is.EqualTo(PowerActionKind.CastBolt));
            Assert.That(new[] { cast.AimX, cast.AimZ }, Is.EqualTo(new[] { 0f, 0f }), "The cast must not aim again.");
        }

        [Test]
        public void WindUp_EndsInABolt_EvenWhenTheTargetIsGone()
        {
            var brain = new PowerBrain(TicksPerSecond);

            brain.Next(100, new[] { Visible(5, 0) });

            Assert.That(brain.Next(115, Nobody).Kind, Is.EqualTo(PowerActionKind.CastBolt));
        }

        [Test]
        public void Attack_BeginsAsSoonAsARaiderCanBeAttacked()
        {
            var brain = new PowerBrain(TicksPerSecond);

            Assert.That(brain.Next(100, Nobody).Kind, Is.EqualTo(PowerActionKind.None));
            Assert.That(brain.Next(101, new[] { Visible(5, 0) }).Kind, Is.EqualTo(PowerActionKind.BeginWindUp));
        }

        [Test]
        public void NoLineOfSight_NoAttack()
        {
            Assert.That(FirstDecision(new PerceivedRaider(5, 0, false)), Is.EqualTo(PowerActionKind.None));
        }

        // The offsets are the Raider's, so a Power up-screen of its target has the Raider below it.
        [TestCase(0, -14, 0, -14.5f, TestName = "OffScreen_NoAttack_PowerUpScreen")]
        [TestCase(0, 6, 0, 7, TestName = "OffScreen_NoAttack_PowerDownScreen")]
        [TestCase(-13, 0, -14, 0, TestName = "OffScreen_NoAttack_PowerToTheRight")]
        [TestCase(13, 0, 14, 0, TestName = "OffScreen_NoAttack_PowerToTheLeft")]
        public void OffScreen_NoAttack(float insideX, float insideZ, float outsideX, float outsideZ)
        {
            Assert.That(FirstDecision(Visible(insideX, insideZ)), Is.EqualTo(PowerActionKind.BeginWindUp));
            Assert.That(FirstDecision(Visible(outsideX, outsideZ)), Is.EqualTo(PowerActionKind.None));
        }

        [Test]
        public void OutOfBoltRange_NoAttack_EvenOnScreen()
        {
            PerceivedRaider corner = Visible(-18, -12);

            Assert.That(corner.HasUnitOnScreen, Is.True);
            Assert.That(FirstDecision(corner), Is.EqualTo(PowerActionKind.None));
        }

        [Test]
        public void Target_IsTheNearestRaiderThatCanBeAttacked()
        {
            var brain = new PowerBrain(TicksPerSecond);

            PowerAction action = brain.Next(100, new[]
            {
                Visible(0, -12),
                new PerceivedRaider(2, 0, false),
                Visible(0, 7),
                Visible(8, 0),
                Visible(9, 0)
            });

            Assert.That(new[] { action.AimX, action.AimZ }, Is.EqualTo(new[] { 8f, 0f }));
        }
    }
}
