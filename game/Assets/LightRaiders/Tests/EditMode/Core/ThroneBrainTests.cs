using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class ThroneBrainTests
    {
        private const int TicksPerSecond = 30;
        private const uint WindUpTicks = 36;
        private const uint PeriodTicks = 4 * TicksPerSecond;
        private const float RaiderSpeed = 5f;

        private static ThroneBrain NewBrain() => new ThroneBrain(TicksPerSecond, new ChoirGroup());

        private static PerceivedRaider Here(int id, float x, float z, bool inLineOfSight = true) =>
            new PerceivedRaider(id, x, z, inLineOfSight);

        private static ThroneActionKind Kind(uint tick, ThroneBrain brain, params PerceivedRaider[] raiders) => brain.Next(tick, raiders).Kind;

        [Test]
        public void Attack_IsAsTuned()
        {
            Assert.That(ThroneBrain.WindUpTicks(TicksPerSecond), Is.EqualTo(WindUpTicks));
            Assert.That(ThroneTuning.CircleDamage, Is.EqualTo(60));
            Assert.That(ThroneTuning.MaxHealth, Is.EqualTo(3000));
        }

        [Test]
        public void Throne_HuntsARaiderItHasNeverNoticed_HoweverFar()
        {
            ThroneAction action = NewBrain().Next(1, new[] { Here(1, 70f, 20f, inLineOfSight: false) });

            Assert.That(action.Kind, Is.EqualTo(ThroneActionKind.Approach));
            Assert.That((action.TargetX, action.TargetZ), Is.EqualTo((70f, 20f)));
        }

        [Test]
        public void Throne_FollowsARaiderItHasNeverMet_ThroughTheirDoor()
        {
            ThroneAction action = NewBrain().Next(1, new[] { PerceivedRaider.Gone(1, 9f, -3f, canFollow: true) });

            Assert.That(action.Kind, Is.EqualTo(ThroneActionKind.Follow));
            Assert.That((action.TargetX, action.TargetZ), Is.EqualTo((9f, -3f)));
        }

        [Test]
        public void ARaiderInRefuge_IsKeptAwayFrom_AndLeftForOneWhoIsNot()
        {
            PerceivedRaider hidden = PerceivedRaider.Gone(1, 5f, 0f, canFollow: false);
            PerceivedRaider hiddenFar = PerceivedRaider.Gone(1, 15.1f, 0f, canFollow: false);

            Assert.That(Kind(1, NewBrain(), hidden), Is.EqualTo(ThroneActionKind.Retreat));
            Assert.That(Kind(1, NewBrain(), hiddenFar), Is.EqualTo(ThroneActionKind.None));
            Assert.That(Kind(1, NewBrain(), hidden, Here(2, 40f, 0f)), Is.EqualTo(ThroneActionKind.Approach));
        }

        [Test]
        public void WithNobodyToHunt_ItPatrols()
        {
            Assert.That(Kind(1, NewBrain()), Is.EqualTo(ThroneActionKind.Patrol));
        }

        [Test]
        public void Cast_IsUnderEveryRaiderNearby_BehindCoverOrNot_AndNobodyElse()
        {
            ThroneBrain brain = NewBrain();
            PerceivedRaider[] raiders =
            {
                Here(1, 6f, 0f),
                Here(2, 0f, -8f, inLineOfSight: false),
                Here(3, 12.1f, 0f), // beyond its range
                Here(4, 0f, 8f), // the Throne is down-screen, off their screen
                PerceivedRaider.Gone(5, 2f, 0f, canFollow: true)
            };

            Assert.That(Kind(1, brain, raiders), Is.EqualTo(ThroneActionKind.BeginCast));
            Assert.That(brain.CastAt.Select(raider => raider.Id), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void Cast_LandsAfterTheWindUp_AndTheNextBeginsFourSecondsAfterTheLast()
        {
            ThroneBrain brain = NewBrain();
            var events = new List<(uint Tick, ThroneActionKind Kind)>();
            for (uint tick = 1; tick <= 1 + PeriodTicks; tick++)
            {
                ThroneActionKind kind = Kind(tick, brain, Here(1, 3f, 0f));
                if (kind != ThroneActionKind.None)
                    events.Add((tick, kind));
            }

            Assert.That(events, Is.EqualTo(new[]
            {
                (1u, ThroneActionKind.BeginCast), (1u + WindUpTicks, ThroneActionKind.Strike), (1u + PeriodTicks, ThroneActionKind.BeginCast)
            }));
        }

        [Test]
        public void Cast_LandsEvenIfItsRaiderLeavesTheLayer()
        {
            ThroneBrain brain = NewBrain();
            Kind(1, brain, Here(1, 3f, 0f));

            Assert.That(Kind(2, brain), Is.EqualTo(ThroneActionKind.None));
            Assert.That(Kind(1 + WindUpTicks, brain), Is.EqualTo(ThroneActionKind.Strike));
        }

        [Test]
        public void BetweenCasts_ItKeepsComing_ButNotOntoTheRaider()
        {
            ThroneBrain brain = NewBrain();
            Kind(1, brain, Here(1, 8f, 0f));
            Kind(1 + WindUpTicks, brain, Here(1, 8f, 0f));

            Assert.That(Kind(2 + WindUpTicks, brain, Here(1, 8f, 0f)), Is.EqualTo(ThroneActionKind.Approach));
            Assert.That(Kind(3 + WindUpTicks, brain, Here(1, 3.9f, 0f)), Is.EqualTo(ThroneActionKind.None));
        }

        [Test]
        public void Circle_ReachesThreeMeters()
        {
            Assert.That(ThroneBrain.CircleCovers(0f, 0f), Is.True);
            Assert.That(ThroneBrain.CircleCovers(-3f, 0f), Is.True);
            Assert.That(ThroneBrain.CircleCovers(2.2f, 2.2f), Is.False);
        }

        [Test]
        public void ARaiderWhoStandsStill_IsStruckByEveryCast()
        {
            (int casts, int hits, _) = Hunt(seconds: 20, (x, z) => (0f, 0f));

            Assert.That(casts, Is.GreaterThanOrEqualTo(4));
            Assert.That(hits, Is.EqualTo(casts));
        }

        [Test]
        public void ARaiderWhoRunsStraight_IsNeverStruck_AndGetsAway([Values(0, 45, 90, 180, 270)] int degrees)
        {
            double radians = degrees * Math.PI / 180;
            (_, int hits, float distance) = Hunt(seconds: 20, (x, z) => ((float)Math.Cos(radians), (float)Math.Sin(radians)));

            Assert.That(hits, Is.EqualTo(0));
            Assert.That(distance, Is.GreaterThan(20f));
        }

        [Test]
        public void ARaiderWhoCirclesTheThrone_IsNeverStruck()
        {
            (int casts, int hits, _) = Hunt(seconds: 30, (x, z) =>
            {
                float length = (float)Math.Sqrt(x * x + z * z);
                return (-z / length, x / length);
            });

            Assert.That(casts, Is.GreaterThan(3), "it must have been in reach");
            Assert.That(hits, Is.EqualTo(0));
        }

        /// <summary>A Throne after one Raider on open ground, who starts 6 m from it.</summary>
        /// <param name="direction">The unit vector the Raider moves along, given their offset from the Throne.</param>
        private static (int Casts, int Hits, float Distance) Hunt(int seconds, Func<float, float, (float X, float Z)> direction)
        {
            ThroneBrain brain = NewBrain();
            float throneX = 0f, throneZ = 0f, raiderX = 6f, raiderZ = 0f, circleX = 0f, circleZ = 0f;
            int casts = 0, hits = 0;
            for (uint tick = 1; tick <= seconds * TicksPerSecond; tick++)
            {
                float x = raiderX - throneX;
                float z = raiderZ - throneZ;
                switch (Kind(tick, brain, Here(1, x, z)))
                {
                    case ThroneActionKind.Approach:
                        float step = ThroneTuning.SpeedMetersPerSecond / TicksPerSecond / (float)Math.Sqrt(x * x + z * z);
                        throneX += x * step;
                        throneZ += z * step;
                        break;
                    case ThroneActionKind.BeginCast:
                        circleX = raiderX;
                        circleZ = raiderZ;
                        break;
                    case ThroneActionKind.Strike:
                        casts++;
                        if (ThroneBrain.CircleCovers(raiderX - circleX, raiderZ - circleZ))
                            hits++;
                        break;
                }

                (float moveX, float moveZ) = direction(raiderX - throneX, raiderZ - throneZ);
                raiderX += moveX * RaiderSpeed / TicksPerSecond;
                raiderZ += moveZ * RaiderSpeed / TicksPerSecond;
            }

            return (casts, hits, (float)Math.Sqrt(Math.Pow(raiderX - throneX, 2) + Math.Pow(raiderZ - throneZ, 2)));
        }
    }
}
