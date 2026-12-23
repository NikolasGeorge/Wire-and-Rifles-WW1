using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class RagdollRulesTests
    {
        private static float Speed(RagdollCause cause, float strength = 1f)
        {
            RagdollRules.Push(cause, strength, out float along, out float up);
            return (float)Math.Sqrt(along * along + up * up);
        }

        [Test]
        public void AHeadshotThrowsHimAndOtherBulletsDoNot()
        {
            Assert.That(Speed(RagdollCause.Headshot), Is.GreaterThan(7f), "well off his feet");
            Assert.That(Speed(RagdollCause.Bullet), Is.LessThan(Speed(RagdollCause.Headshot) * 0.4f));
            Assert.That(Speed(RagdollCause.Slump), Is.Zero);
        }

        [Test]
        public void ShellsThrowMenFurthest()
        {
            foreach (RagdollCause cause in Enum.GetValues(typeof(RagdollCause)))
            {
                Assert.That(Speed(cause), Is.LessThanOrEqualTo(Speed(RagdollCause.Blast)), cause.ToString());
            }

            float shell = RagdollRules.BlastStrength(3f, 12f, true), grenade = RagdollRules.BlastStrength(0f, 8f, false);
            Assert.That(shell, Is.GreaterThan(grenade));
            Assert.That(RagdollRules.BlastStrength(0f, 12f, true), Is.EqualTo(1f));
            Assert.That(RagdollRules.BlastStrength(20f, 12f, false), Is.Zero);

            // Through the air, but not off the map: v squared over g at most.
            RagdollRules.Push(RagdollCause.Blast, 1f, out float along, out float up);
            Assert.That(2f * along * up / 9.81f, Is.InRange(14f, 22f));
            Assert.That(up * up / (2f * 9.81f), Is.LessThan(6f), "not over the rooftops");
        }

        [Test]
        public void ABlastThrowsTheDeadToo()
        {
            Assert.That(RagdollRules.Toss(0f, 14f), Is.InRange(9f, 12f), "he flies");
            Assert.That(RagdollRules.Toss(3f, 14f), Is.LessThan(RagdollRules.Toss(1f, 14f)));
            Assert.That(RagdollRules.Toss(3f, 14f), Is.GreaterThan(0f));
            Assert.That(RagdollRules.Toss(RagdollRules.TossReach, 14f), Is.EqualTo(0f), "not everyone the grenade can hurt");
            Assert.That(RagdollRules.Toss(5f, 4f), Is.EqualTo(0f));
            Assert.That(RagdollRules.Toss(0f, 0f), Is.EqualTo(0f));
        }

        [Test]
        public void ABulletJerksTheLimbMoreThanTheMan()
        {
            RagdollRules.Shot(1f, out float limb, out float body);
            Assert.That(limb, Is.GreaterThan(body * 3f));
            Assert.That(body, Is.GreaterThan(0f).And.LessThan(Speed(RagdollCause.Bullet)), "it does not carry him off");
            RagdollRules.Shot(0f, out limb, out body);
            Assert.That(limb + body, Is.Zero);
        }
    }
}
