using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class DominionBeamTests
    {
        /* Facing right, so that "along" is x and "across" is z. */
        private static bool Covers(float along, float across) => DominionBeam.Covers(1f, 0f, along, across);

        [TestCase(0f, 0f, true)]
        [TestCase(7f, 0.9f, true)]
        [TestCase(7f, -0.9f, true)]
        [TestCase(7f, 1.1f, false)]
        [TestCase(14f, 0f, true)]
        [TestCase(14.1f, 0f, false)]
        [TestCase(-0.9f, 0f, true)]
        [TestCase(-1.1f, 0f, false)]
        public void Beam_ReachesFourteenMetersAhead_AndARaidersBodyWide(float along, float across, bool expected)
        {
            Assert.That(Covers(along, across), Is.EqualTo(expected));
        }
    }
}
