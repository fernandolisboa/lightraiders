using System;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class DominionArmorTests
    {
        private const int ShotDamage = 25;

        /// <summary>A shot at a Dominion that faces up-screen, from <paramref name="degrees"/> off its facing.</summary>
        private static int Shot(double degrees, bool isCoreExposed)
        {
            float x = (float)Math.Sin(degrees * Math.PI / 180);
            float z = (float)Math.Cos(degrees * Math.PI / 180);
            return DominionArmor.Damage(ShotDamage, DominionArmor.Strike(0f, 1f, x, z, isCoreExposed));
        }

        [TestCase(0, false, 5)]
        [TestCase(0, true, 50)]
        [TestCase(44, true, 50)]
        [TestCase(46, true, 5)]
        [TestCase(-44, true, 50)]
        [TestCase(90, false, 5)]
        [TestCase(90, true, 5)]
        [TestCase(119, false, 5)]
        [TestCase(121, false, 50)]
        [TestCase(-121, false, 50)]
        [TestCase(180, false, 50)]
        [TestCase(180, true, 50)]
        public void AShot_GetsThroughByWhereItCameFrom(double degrees, bool isCoreExposed, int expected)
        {
            Assert.That(Shot(degrees, isCoreExposed), Is.EqualTo(expected));
        }

        [Test]
        public void TheLengthOfEitherDirection_DoesNotMatter()
        {
            Assert.That(DominionArmor.Strike(0f, 3f, 0f, -0.2f, false), Is.EqualTo(HitKind.WeakPoint));
            Assert.That(DominionArmor.Strike(2f, 0f, 0f, 7f, false), Is.EqualTo(HitKind.Plate));
        }
    }
}
