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

        private static PerceivedRaider Followable(int id, float x) => PerceivedRaider.Gone(id, x, 0, canFollow: true);

        private static PerceivedRaider Refuge(int id, float x) => PerceivedRaider.Gone(id, x, 0, canFollow: false);

        [Test]
        public void ADoorTaken_ByARaiderNobodyNoticed_LeadsNowhere()
        {
            Assert.That(Look(NewHunter(new ChoirGroup()), 100, Followable(1, 3)), Is.EqualTo(Nobody));
        }

        [Test]
        public void ARaiderBehindADoor_StaysKnown_ForAsLongAsTheyAreThere_ThenFiveSecondsMore()
        {
            var hunter = NewHunter(new ChoirGroup());
            Look(hunter, 100, Seen(1, 10));

            for (uint tick = 101; tick <= 101 + 2 * MemoryTicks; tick++)
                Assert.That(Look(hunter, tick, Followable(1, 10)), Is.EqualTo(1));

            uint left = 101 + 2 * MemoryTicks;
            Assert.That(Look(hunter, left + MemoryTicks, Hidden(1, 10)), Is.EqualTo(1));
            Assert.That(Look(hunter, left + MemoryTicks + 1, Hidden(1, 10)), Is.EqualTo(Nobody));
        }

        [Test]
        public void ARaiderBehindADoor_IsNeverAttackable_HoweverCloseTheDoor()
        {
            var hunter = NewHunter(new ChoirGroup());
            Look(hunter, 100, Seen(1, 1));
            PerceivedRaider[] behind = { Followable(1, 1) };

            hunter.Notice(101, behind);
            Assert.That(hunter.TryPickTarget(101, behind, out _, out bool canAttack), Is.True);
            Assert.That(canAttack, Is.False);
        }

        [Test]
        public void ARaiderInThisLayer_ComesBeforeOneBehindADoor_EvenFartherAndAlreadyHunted()
        {
            var group = new ChoirGroup();
            Look(NewHunter(group), 100, Seen(2, 9));
            var hunter = NewHunter(group);
            Look(hunter, 100, Seen(1, 8));

            Assert.That(Look(hunter, 101, Followable(1, 2), Seen(2, 9)), Is.EqualTo(2));
        }

        [Test]
        public void ARaiderInRefuge_IsNobodysTarget()
        {
            var hunter = NewHunter(new ChoirGroup());
            Look(hunter, 100, Seen(1, 4), Seen(2, 9));

            Assert.That(Look(hunter, 101, Refuge(1, 4), Seen(2, 9)), Is.EqualTo(2));
            Assert.That(Look(hunter, 102, Refuge(1, 4)), Is.EqualTo(Nobody));
        }

        [Test]
        public void Refuges_AreTheDoorsOfRaidersTheGroupKnows_AndTooCloseWithin15Meters()
        {
            var hunter = NewHunter(new ChoirGroup());
            Look(hunter, 100, Seen(1, 4));
            PerceivedRaider[] doors = { Refuge(1, 15), Refuge(2, 3) };

            Assert.That(hunter.TryFindRefuges(101, doors, out bool isTooClose), Is.True);
            Assert.That(isTooClose, Is.True);
            Assert.That(hunter.Refuges.Count, Is.EqualTo(1), "A door taken by a stranger is nothing to avoid.");

            Assert.That(hunter.TryFindRefuges(101, new[] { Refuge(1, 15.1f) }, out isTooClose), Is.True);
            Assert.That(isTooClose, Is.False);
        }
    }
}
