using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class WindRulesTests
    {
        private static double Hard(float x, float z) => Math.Sqrt(x * x + z * z);

        [Test]
        public void ItAlwaysBlowsAndMoreOrLessTheWayTheSmokeGoes()
        {
            for (float a = 0f; a <= 1f; a += 0.1f)
            for (float b = 0f; b <= 1f; b += 0.1f)
            {
                WindRules.Blow(a, b, out float x, out float z);
                Assert.That(Hard(x, z), Is.InRange(WindRules.Weakest - 0.001, 1.001));
                Assert.That(Math.Atan2(z, x) * 180 / Math.PI, Is.EqualTo(WindRules.Prevails).Within(WindRules.Swings + 0.01));
            }
        }

        // The point of it: what the table says is not enough, by more than a direct hit and often by more than the burst.
        [Test]
        public void ATableAloneDoesNotHit()
        {
            for (float metres = MortarRules.MinRange; metres <= MortarRules.MaxRange; metres += 20f)
            {
                float most = WindRules.Drift(MortarRules.Flight(metres));
                Assert.That(most * WindRules.Weakest, Is.GreaterThan(1f), metres + " m");
                Assert.That(most, Is.InRange(MortarRules.BlastRadius, 15f), metres + " m");
            }
        }

        // One bomb corrects the next: a gust is little beside the wind.
        [Test]
        public void AGustDoesNotSpoilACorrection()
        {
            foreach (float a in new[] { 0f, 0.5f, 1f })
            foreach (float b in new[] { 0f, 0.5f, 1f })
            {
                WindRules.Blow(0.8f, 1f, out float x, out float z);
                float wasX = x, wasZ = z;
                WindRules.Gust(ref x, ref z, a, b);
                Assert.That(Hard(x - wasX, z - wasZ) * WindRules.Drift(MortarRules.Flight(144f)), Is.LessThan(2.5));
            }

            Assert.That(WindRules.HoldsLeast, Is.GreaterThan(2f * (MortarRules.RefillSeconds + MortarRules.Flight(MortarRules.MinRange))));
        }

        [Test]
        public void TheFlagTellsHowHardItBlows()
        {
            for (float wind = 0f; wind < 1f; wind += 0.1f)
            {
                Assert.That(FlagRules.Droop(wind), Is.GreaterThan(FlagRules.Droop(wind + 0.1f)));
            }

            Assert.That(FlagRules.Droop(1f), Is.LessThan(5f));
            Assert.That(FlagRules.Droop(0f), Is.InRange(50f, 80f));
        }
    }
}
