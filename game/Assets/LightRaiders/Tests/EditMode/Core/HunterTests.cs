using System.Collections.Generic;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    /// <summary>How the Choir notices Raiders, shares what it knows and spreads out. The hunters here can attack within 5 m.</summary>
    public sealed class HunterTests
    {
        private const int TicksPerSecond = 30;
        private const uint MemoryTicks = 150;
        private const int Nobody = 0;

        private static Hunter NewHunter(ChoirGroup group) => new Hunter(group, TicksPerSecond, raider => raider.IsWithin(5));

        private static PerceivedRaider Seen(int id, float x) => new PerceivedRaider(id, x, 0, true);

        private static PerceivedRaider Hidden(int id, float x) => new PerceivedRaider(id, x, 0, false);

        /// <summary>One tick of one hunter.</summary>
        /// <returns>Its target's id.</returns>
        private static int Look(Hunter hunter, uint tick, params PerceivedRaider[] raiders)
        {
            hunter.Notice(tick, raiders);
            return hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out _) ? target.Id : Nobody;
        }

        private static bool Notices(PerceivedRaider raider) => Look(NewHunter(new ChoirGroup()), 100, raider) == raider.Id;

        [Test]
        public void Sight_NoticesWithin16Meters_WithoutCover()
        {
            Assert.That(Notices(Seen(1, 16)), Is.True);
            Assert.That(Notices(Seen(1, 16.1f)), Is.False);
            Assert.That(Notices(Hidden(1, 2)), Is.False);
        }

        [Test]
        public void Shot_IsNoticedWithin12Meters_ThroughCover()
        {
            Assert.That(Notices(new PerceivedRaider(1, 12, 0, false, hasFired: true)), Is.True);
            Assert.That(Notices(new PerceivedRaider(1, 12.1f, 0, false, hasFired: true)), Is.False);
        }

        [Test]
        public void Damage_IsNoticed_FromAnyDistance_ThroughCover()
        {
            Assert.That(Notices(new PerceivedRaider(1, 19, 0, false, hasHurtUnit: true)), Is.True);
        }

        [Test]
        public void NoticingAlertsTheRestOfTheGroup_AndNobodyElse()
        {
            var group = new ChoirGroup();
            Look(NewHunter(group), 100, Seen(1, 10));

            Assert.That(Look(NewHunter(group), 100, Hidden(1, 30)), Is.EqualTo(1));
            Assert.That(Look(NewHunter(new ChoirGroup()), 100, Hidden(1, 30)), Is.EqualTo(Nobody));
        }

        [Test]
        public void ARaiderNobodyNoticesAnyMore_IsForgottenAfterFiveSeconds()
        {
            var hunter = NewHunter(new ChoirGroup());
            Look(hunter, 100, Seen(1, 10));

            Assert.That(Look(hunter, 100 + MemoryTicks, Hidden(1, 10)), Is.EqualTo(1));
            Assert.That(Look(hunter, 101 + MemoryTicks, Hidden(1, 10)), Is.EqualTo(Nobody));
        }

        [Test]
        public void ARaiderWhoLeftTheLayer_IsNoTarget()
        {
            var hunter = NewHunter(new ChoirGroup());
            Look(hunter, 100, Seen(1, 10));

            Assert.That(Look(hunter, 101), Is.EqualTo(Nobody));
        }

        [Test]
        public void Targets_AreSpreadAcrossTheSquad_AndStaySo()
        {
            var group = new ChoirGroup();
            Hunter[] hunters = { NewHunter(group), NewHunter(group), NewHunter(group) };
            PerceivedRaider[] squad = { Seen(1, 8), Seen(2, 9), Seen(3, 10) };

            for (uint tick = 100; tick < 110; tick++)
            {
                var targets = new List<int>();
                foreach (Hunter hunter in hunters)
                    targets.Add(Look(hunter, tick, squad));

                Assert.That(targets, Is.EqualTo(new[] { 1, 2, 3 }));
            }
        }

        [Test]
        public void ARaiderInReach_ComesBeforeAFreeOneOutOfReach()
        {
            var group = new ChoirGroup();
            PerceivedRaider[] squad = { Seen(1, 4), Seen(2, 9) };

            Assert.That(Look(NewHunter(group), 100, squad), Is.EqualTo(1));
            Assert.That(Look(NewHunter(group), 100, squad), Is.EqualTo(1));
        }

        [Test]
        public void AHunterThatLeft_NoLongerCounts()
        {
            var group = new ChoirGroup();
            PerceivedRaider[] squad = { Seen(1, 8), Seen(2, 9) };
            Hunter first = NewHunter(group);
            Look(first, 100, squad);

            first.Leave();

            Assert.That(Look(NewHunter(group), 101, squad), Is.EqualTo(1));
        }
    }
}
