using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class ClimbPoseRulesTests
    {
        private const float Length = 2.51f;

        [Test]
        public void SomethingAlwaysHoldsOnAndNothingJumps()
        {
            foreach (float highest in new[] { ClimbPoseRules.HandHighest, ClimbPoseRules.FootHighest })
            {
                float before = -1f, other = -1f;

                for (float above = 0f; above < 2.2f; above += 0.01f)
                {
                    float first = ClimbPoseRules.LimbAt(above, highest, false, Length, out float off), second = ClimbPoseRules.LimbAt(above, highest, true, Length, out float offToo);
                    Assert.That(Math.Min(off, offToo), Is.LessThan(0.01f), "one of the two is on a rung");
                    Assert.That(first, Is.InRange(0f, Length));

                    if (before >= 0f)
                    {
                        Assert.That(Math.Abs(first - before), Is.LessThan(0.07f));
                        Assert.That(Math.Abs(second - other), Is.LessThan(0.07f));
                        Assert.That(first, Is.GreaterThanOrEqualTo(before - 0.001f));
                    }

                    before = first;
                    other = second;
                }
            }
        }

        [Test]
        public void HandsAreWithinReach()
        {
            for (float above = 0.2f; above < 1.1f; above += 0.02f)
            {
                foreach (bool second in new[] { false, true })
                {
                    Assert.That(ClimbPoseRules.LimbAt(above, ClimbPoseRules.HandHighest, second, Length, out _) - above, Is.InRange(0.95f, 2.0f));
                }
            }
        }

        [Test]
        public void PastTheLastRungItIsTheTop()
        {
            Assert.That(ClimbPoseRules.Rung(4f, Length), Is.EqualTo(Length - 0.06f).Within(0.001f));
            Assert.That(ClimbPoseRules.Rung(0f, Length), Is.EqualTo(ClimbPoseRules.Rungs[0]));
        }
    }
}
