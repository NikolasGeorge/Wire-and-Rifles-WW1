using NUnit.Framework;
using Vec = System.Numerics.Vector3;

namespace WireAndRifles.Tests
{
    public class HitboxRulesTests
    {
        private static readonly Vec Foot = new Vec(0f, 0f, 10f), Knee = new Vec(0f, 0.4f, 10f);

        [Test]
        public void ARoundAtTheShinStrikesItsFront()
        {
            Assert.That(HitboxRules.RayCapsule(new Vec(0f, 0.2f, 0f), Vec.UnitZ, Foot, Knee, 0.07f, out float at), Is.True);
            Assert.That(at, Is.EqualTo(9.93f).Within(1e-3));
        }

        [Test]
        public void BesideItAndBehindTheShooterItMisses()
        {
            Assert.That(HitboxRules.RayCapsule(new Vec(0.08f, 0.2f, 0f), Vec.UnitZ, Foot, Knee, 0.07f, out _), Is.False);
            Assert.That(HitboxRules.RayCapsule(new Vec(0f, 0.2f, 0f), -Vec.UnitZ, Foot, Knee, 0.07f, out _), Is.False);
            Assert.That(HitboxRules.RayCapsule(new Vec(0f, 0.48f, 0f), Vec.UnitZ, Foot, Knee, 0.07f, out _), Is.False);
        }

        [Test]
        public void TheRoundEndsCount()
        {
            Assert.That(HitboxRules.RayCapsule(new Vec(0f, 0.45f, 0f), Vec.UnitZ, Foot, Knee, 0.07f, out float at), Is.True);
            Assert.That(at, Is.EqualTo(10f - 0.04899f).Within(1e-3));
        }

        [Test]
        public void AlongALimbItStrikesTheEnd()
        {
            Assert.That(HitboxRules.RayCapsule(new Vec(0f, 5f, 10f), -Vec.UnitY, Foot, Knee, 0.07f, out float at), Is.True);
            Assert.That(at, Is.EqualTo(5f - 0.47f).Within(1e-3));
        }

        [Test]
        public void AcrossTheWholeMapItIsStillExact()
        {
            var far = new Vec(0f, 0f, 700f);
            Assert.That(HitboxRules.RayCapsule(new Vec(0.045f, 0.2f, 0f), Vec.UnitZ, far, far + new Vec(0f, 0.4f, 0f), 0.05f, out float at), Is.True);
            Assert.That(at, Is.EqualTo(700f).Within(0.05));
            Assert.That(HitboxRules.RayCapsule(new Vec(0.055f, 0.2f, 0f), Vec.UnitZ, far, far + new Vec(0f, 0.4f, 0f), 0.05f, out _), Is.False);
        }

        [Test]
        public void WithTheMuzzleAgainstHimItIsZero()
        {
            Assert.That(HitboxRules.RayCapsule(new Vec(0f, 0.2f, 10.02f), Vec.UnitZ, Foot, Knee, 0.07f, out float at), Is.True);
            Assert.That(at, Is.EqualTo(0f));
        }

        [Test]
        public void WhatAnEliteWearsIsStruckFromEitherSide()
        {
            Vec a = new Vec(-1f, 0f, 5f), b = new Vec(1f, 0f, 5f), c = new Vec(0f, 2f, 5f);
            Assert.That(HitboxRules.RayTriangle(new Vec(0f, 0.5f, 0f), Vec.UnitZ, a, b, c, out float at), Is.True);
            Assert.That(at, Is.EqualTo(5f).Within(1e-4));
            Assert.That(HitboxRules.RayTriangle(new Vec(0f, 0.5f, 9f), -Vec.UnitZ, a, b, c, out at), Is.True);
            Assert.That(at, Is.EqualTo(4f).Within(1e-4));
            Assert.That(HitboxRules.RayTriangle(new Vec(1f, 1f, 0f), Vec.UnitZ, a, b, c, out _), Is.False);
            Assert.That(HitboxRules.RayTriangle(new Vec(0f, 0.5f, 6f), Vec.UnitZ, a, b, c, out _), Is.False, "behind him");
            Assert.That(HitboxRules.RayTriangle(new Vec(0f, 0.5f, 0f), Vec.UnitX, a, b, c, out _), Is.False, "along it");
        }

        [Test]
        public void ALimbTakesThreeQuarters()
        {
            Assert.That(HitboxRules.LimbDamage, Is.EqualTo(0.75f));
        }
    }
}
