using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class DominionBeamTests
    {
        /* Facing right, so that "along" is x and "across" is z. */
        private static bool Covers(float along, float across, float length = DominionTuning.BeamLengthMeters) =>
            DominionBeam.Covers(1f, 0f, along, across, length);

        [TestCase(0f, 0f, true)]
        [TestCase(7f, 0.9f, true)]
        [TestCase(7f, -0.9f, true)]
        [TestCase(7f, 1.1f, false)]
        [TestCase(14f, 0f, true)]
        [TestCase(14.1f, 0f, false)]
        [TestCase(-0.4f, 0f, true)]
        [TestCase(-0.6f, 0f, false)]
        public void Beam_ReachesFourteenMetersAhead_AndARaidersBodyWide(float along, float across, bool expected)
        {
            Assert.That(Covers(along, across), Is.EqualTo(expected));
        }

        /* Cover on the center line ends the whole width of the beam, as it is drawn. */
        [Test]
        public void Beam_EndsWhereCoverStopsIt()
        {
            Assert.That(Covers(3.9f, 0.9f, length: 4f), Is.True);
            Assert.That(Covers(8f, 0.9f, length: 4f), Is.False);
        }
    }
}
