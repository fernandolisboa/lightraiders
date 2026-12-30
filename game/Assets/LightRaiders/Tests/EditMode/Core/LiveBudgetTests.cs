using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class LiveBudgetTests
    {
        [TestCase(0f, 6)]
        [TestCase(50f, 23)]
        [TestCase(100f, 40)]
        public void SoloBudget_RisesEvenlyFrom6To40(float escalation, int points)
        {
            Assert.That(LiveBudget.Points(escalation, 1), Is.EqualTo(points));
        }

        [TestCase(0f, 2, 9)]
        [TestCase(0f, 3, 12)]
        [TestCase(100f, 2, 60)]
        [TestCase(100f, 3, 80)]
        public void SquadMultiplier_IsOneAndAHalfForTwoAndDoubleForThree(float escalation, int raiders, int points)
        {
            Assert.That(LiveBudget.Points(escalation, raiders), Is.EqualTo(points));
        }

        [Test]
        public void Budget_RoundsDown()
        {
            // (6 + 34 * 0.8) * 1.5 = 49.8
            Assert.That(LiveBudget.Points(80f, 2), Is.EqualTo(49));
        }

        [Test]
        public void Budget_IsZeroWithoutRaiders()
        {
            Assert.That(LiveBudget.Points(100f, 0), Is.EqualTo(0));
        }

        [Test]
        public void Budget_CountsAtMostThreeRaiders()
        {
            Assert.That(LiveBudget.Points(100f, 4), Is.EqualTo(80));
        }

        [TestCase(-10f, 6)]
        [TestCase(150f, 40)]
        public void Budget_ClampsEscalation(float escalation, int points)
        {
            Assert.That(LiveBudget.Points(escalation, 1), Is.EqualTo(points));
        }
    }
}
