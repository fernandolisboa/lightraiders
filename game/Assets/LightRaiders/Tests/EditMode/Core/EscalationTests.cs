using System;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class EscalationTests
    {
        [Test]
        public void Escalation_StartsAtZero()
        {
            Assert.That(new Escalation().Value, Is.EqualTo(0f));
        }

        [TestCase(1)]
        [TestCase(30)]
        public void Escalation_Reaches80_AfterTheTimeRampWithNoEvents(int ticksPerSecond)
        {
            var escalation = new Escalation();

            for (int tick = 0; tick < ChoirTuning.TimeRampSeconds * ticksPerSecond; tick++)
                escalation.Advance(1.0 / ticksPerSecond);

            Assert.That(escalation.Value, Is.EqualTo(80f).Within(0.001f));
        }

        [Test]
        public void TheFirstThrone_IsDueAt20Minutes_WithNoEvents()
        {
            Assert.That(ChoirTuning.TimeRampSeconds, Is.EqualTo(20 * 60));
            Assert.That(ChoirTuning.TimeRampEscalation, Is.EqualTo(ChoirTuning.UnlocksAt(ChoirRank.Throne)));
        }

        [Test]
        public void Escalation_NeverFalls()
        {
            var escalation = new Escalation();
            var random = new Random(1);
            float previous = escalation.Value;

            for (int i = 0; i < 1000; i++)
            {
                switch (random.Next(3))
                {
                    case 0: escalation.Advance(random.NextDouble() * 5); break;
                    case 1: escalation.CallExfil(); break;
                    default: escalation.FinishSong(); break;
                }

                Assert.That(escalation.Value, Is.GreaterThanOrEqualTo(previous));
                previous = escalation.Value;
            }
        }

        [Test]
        public void ExfilCall_Adds10()
        {
            var escalation = new Escalation();

            escalation.CallExfil();

            Assert.That(escalation.Value, Is.EqualTo(10f));
        }

        [Test]
        public void FinishedHeraldSong_Adds5()
        {
            var escalation = new Escalation();

            escalation.FinishSong();

            Assert.That(escalation.Value, Is.EqualTo(5f));
        }

        [Test]
        public void Steps_NeverPass100()
        {
            var escalation = new Escalation();

            for (int i = 0; i < 9; i++)
                escalation.CallExfil();
            escalation.FinishSong();
            escalation.CallExfil();
            escalation.FinishSong();

            Assert.That(escalation.Value, Is.EqualTo(100f));
        }

        [Test]
        public void Time_NeverPasses100()
        {
            var escalation = new Escalation();

            escalation.Advance(3600);

            Assert.That(escalation.Value, Is.EqualTo(100f));
        }

        [TestCase(-1)]
        [TestCase(double.NaN)]
        public void Advance_RejectsTimeThatWouldLowerOrBreakTheValue(double seconds)
        {
            var escalation = new Escalation();

            Assert.Throws<ArgumentOutOfRangeException>(() => escalation.Advance(seconds));
        }
    }
}
