using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BodyPoseRulesTests
    {
        private static float[] Turn(Random random)
        {
            var turn = new float[4];
            double length;

            do
            {
                length = 0;

                for (int i = 0; i < 4; i++)
                {
                    turn[i] = (float)(random.NextDouble() * 2 - 1);
                    length += turn[i] * turn[i];
                }
            }
            while (length < 0.01 || length > 1);

            for (int i = 0; i < 4; i++) turn[i] /= (float)Math.Sqrt(length);
            return turn;
        }

        private static double DegreesApart(float[] a, int at, float[] b, int bt)
        {
            double dot = 0;
            for (int i = 0; i < 4; i++) dot += a[at + i] * b[bt + i];
            return 2 * Math.Acos(Math.Min(1, Math.Abs(dot))) * 180 / Math.PI;
        }

        [Test]
        public void ATurnComesOutAsItWentIn()
        {
            var random = new Random(5);

            for (int i = 0; i < 2000; i++)
            {
                float[] turn = Turn(random), back = new float[4];
                BodyPoseRules.UnpackTurn(BodyPoseRules.PackTurn(turn, 0), back, 0);
                Assert.That(DegreesApart(turn, 0, back, 0), Is.LessThan(0.35));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AWholeBodyComesOutAsItWentIn(bool gun)
        {
            var random = new Random(9);
            var pose = new BodyPoseRules.Pose { SentAt = 1234.567f, Last = true, HasGun = gun };

            for (int i = 0; i < 3; i++)
            {
                pose.At[i] = -250.25f + i * 170.5f;
                pose.GunAt[i] = pose.At[i] + 1.23f - i;
            }

            for (int i = 0; i <= BodyPoseRules.Limbs; i++) Turn(random).CopyTo(pose.Turns, i * 4);

            byte[] bytes = BodyPoseRules.Write(pose);
            Assert.That(bytes.Length, Is.LessThanOrEqualTo(72));
            Assert.That(BodyPoseRules.TryRead(bytes, out BodyPoseRules.Pose read));
            Assert.That(read.SentAt, Is.EqualTo(pose.SentAt));
            Assert.That(read.Last);
            Assert.That(read.HasGun, Is.EqualTo(gun));

            for (int i = 0; i < 3; i++)
            {
                Assert.That(read.At[i], Is.EqualTo(pose.At[i]));
                if (gun) Assert.That(read.GunAt[i], Is.EqualTo(pose.GunAt[i]).Within(0.006f));
            }

            for (int i = 0; i < BodyPoseRules.Limbs + (gun ? 1 : 0); i++)
            {
                Assert.That(DegreesApart(pose.Turns, i * 4, read.Turns, i * 4), Is.LessThan(0.35));
            }
        }

        [Test]
        public void NonsenseIsTurnedAway()
        {
            Assert.That(BodyPoseRules.TryRead(null, out _), Is.False);
            Assert.That(BodyPoseRules.TryRead(new byte[3], out _), Is.False);
            Assert.That(BodyPoseRules.TryRead(new byte[BodyPoseRules.MostBytes], out _), Is.False, "says it has no gun, and is as long as if");
            byte[] bytes = new byte[BodyPoseRules.LeastBytes];
            Assert.That(BodyPoseRules.TryRead(bytes, out _));
            BitConverter.GetBytes(float.NaN).CopyTo(bytes, 9);
            Assert.That(BodyPoseRules.TryRead(bytes, out _), Is.False);
        }

        [Test]
        public void EasingNeverPullsHimBack()
        {
            // Half as fast at the most, for one flying at 14 m/s and 0.2 s behind.
            float behind = 14f * 0.2f;
            Assert.That(behind / BodyPoseRules.EaseSeconds(behind), Is.LessThan(14f * 0.5f));
            Assert.That(BodyPoseRules.EaseSeconds(0f), Is.GreaterThan(0.1f));
            Assert.That(BodyPoseRules.EaseSeconds(100f), Is.LessThan(1f));
        }
    }
}
