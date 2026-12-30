using System;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class PackSpacingTests
    {
        private const float Step = 0.1f;

        [Test]
        public void ANeighborFarEnough_DoesNotPush()
        {
            (float x, float z) = PackSpacing.Push(1, new[] { (ChoristerTuning.SpacingMeters, 0f) }, Step);

            Assert.That(new[] { x, z }, Is.EqualTo(new[] { 0f, 0f }));
        }

        [Test]
        public void ACloseNeighbor_PushesTheOtherWay_AtMostOneStep()
        {
            (float x, float z) = PackSpacing.Push(1, new[] { (0.1f, 0f) }, Step);

            Assert.That(x, Is.EqualTo(-Step).Within(1e-5f));
            Assert.That(z, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void JustTooClose_MovesOnlyHalfOfWhatIsMissing()
        {
            (float x, _) = PackSpacing.Push(1, new[] { (ChoristerTuning.SpacingMeters - 0.1f, 0f) }, 1f);

            Assert.That(x, Is.EqualTo(-0.05f).Within(1e-5f));
        }

        [Test]
        public void MembersOnTheSamePoint_PartInDifferentDirections()
        {
            var onTop = new[] { (0f, 0f) };

            (float firstX, float firstZ) = PackSpacing.Push(1, onTop, Step);
            (float secondX, float secondZ) = PackSpacing.Push(2, onTop, Step);

            Assert.That(Math.Sqrt(firstX * firstX + firstZ * firstZ), Is.EqualTo(Step).Within(1e-5));
            float apartX = firstX - secondX;
            float apartZ = firstZ - secondZ;
            Assert.That(Math.Sqrt(apartX * apartX + apartZ * apartZ), Is.GreaterThan(Step));
        }
    }
}
