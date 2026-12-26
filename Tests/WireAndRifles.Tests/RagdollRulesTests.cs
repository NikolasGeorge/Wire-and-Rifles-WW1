using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class RagdollRulesTests
    {
        // Our own numbers; Battlefield 1's are in Bf1GunsTests.
        [SetUp] public void Ours() => Bf1Guns.On = false;
        [TearDown] public void Theirs() => Bf1Guns.On = true;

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
        public void TheMoreDamageTheFurtherHeIsThrown()
        {
            foreach (RagdollCause cause in new[] { RagdollCause.Bullet, RagdollCause.Headshot })
            {
                float By(WeaponId gun) => Speed(cause, RagdollRules.ShotStrength(WeaponProfiles.Get(gun).damageClose));
                Assert.That(By(WeaponId.SemiAutoRifle), Is.InRange(Speed(cause) * 0.7f, Speed(cause)), "about as they all did before");
                Assert.That(By(WeaponId.BoltAction), Is.GreaterThan(By(WeaponId.SemiAutoRifle) * 1.1f));
                Assert.That(By(WeaponId.TankGewehr), Is.GreaterThan(By(WeaponId.BoltAction) * 1.15f), "the most of all");
                Assert.That(By(WeaponId.Mp18), Is.LessThan(By(WeaponId.Pistol)));
                Assert.That(By(WeaponId.TankGewehr), Is.LessThan(Speed(RagdollCause.Blast)), "but no gun like a shell");
            }

            Assert.That(RagdollRules.BuckshotStrength(20f), Is.LessThan(RagdollRules.BuckshotStrength(110f)));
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
