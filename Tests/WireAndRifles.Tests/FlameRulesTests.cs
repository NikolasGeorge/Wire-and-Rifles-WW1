using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class FlameRulesTests
    {
        // Our own numbers; Battlefield 1's are in Bf1GunsTests.
        [SetUp] public void Ours() => Bf1Guns.On = false;
        [TearDown] public void Theirs() => Bf1Guns.On = true;

        [Test]
        public void TheConeOpensOutToItsEnd()
        {
            Assert.That(FlameRules.RadiusAt(0f), Is.EqualTo(FlameRules.Mouth));
            Assert.That(FlameRules.RadiusAt(WeaponProfiles.FlameRange), Is.EqualTo(FlameRules.EndRadius).Within(0.001f));
            Assert.That(FlameRules.RadiusAt(99f), Is.EqualTo(FlameRules.EndRadius).Within(0.001f));

            // The tongues that hurt fly in the same cone.
            double tongues = Math.Tan(WeaponProfiles.Get(WeaponId.Flamethrower).pelletSpreadAngle * 0.5 * Math.PI / 180.0) * WeaponProfiles.FlameRange;
            Assert.That(tongues, Is.EqualTo(FlameRules.EndRadius).Within(0.1));
        }

        [Test]
        public void WhoeverIsInItIsAlight()
        {
            Assert.That(FlameRules.Licks(14f, 2f, 15f), Is.True, "far off it is wide");
            Assert.That(FlameRules.Licks(2f, 2f, 15f), Is.False, "close by it is not");
            Assert.That(FlameRules.Licks(8f, 0f, 5f), Is.False, "behind the wall it ends at");
            Assert.That(FlameRules.Licks(-1f, 0f, 15f), Is.False, "behind him");
        }

        [Test]
        public void PoolsAreLaidOneByOne()
        {
            Assert.That(FlameRules.LaysPool(1f, 99f), Is.True);
            Assert.That(FlameRules.LaysPool(0.1f, 99f), Is.False, "too soon");
            Assert.That(FlameRules.LaysPool(1f, 0.5f), Is.False, "it burns there already");
        }

        [Test]
        public void TheChargedShotHitsLikeABoltAction()
        {
            WeaponProfile rifle = WeaponProfiles.Get(WeaponId.BoltAction), lance = WeaponProfiles.Get(WeaponId.Flamethrower);
            Assert.That(FlameRules.ShotDamage, Is.EqualTo(rifle.damageClose));
            Assert.That(FlameRules.ShotRange, Is.LessThan(rifle.closeRangeEnd), "no farther than a rifle does that");
            Assert.That(lance.clipSize / FlameRules.ChargeFuel, Is.EqualTo(4));
            Assert.That(FlameRules.CanCharge(24), Is.False);
            Assert.That(FlameRules.CanCharge(25), Is.True);
            Assert.That(FlameRules.Charge(0.5f * FlameRules.ChargeSeconds), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(FlameRules.Charge(9f), Is.EqualTo(1f));
            Assert.That(FlameRules.HeldLongEnough(FlameRules.ChargeSeconds), Is.True);
            Assert.That(FlameRules.HeldLongEnough(0.3f), Is.False);
        }

        // In a second, one shooter who keeps missing, at 10 m: what a man is pinned by.
        [Test]
        public void NothingPinsLikeIt()
        {
            float Pins(WeaponId id)
            {
                WeaponProfile gun = WeaponProfiles.Get(id);
                return gun.damageMid * (gun.suppressionMultiplier > 0f ? gun.suppressionMultiplier : 1f) / gun.fireInterval;
            }

            float fire = Pins(WeaponId.Flamethrower);

            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)).Cast<WeaponId>().Where(id => id != WeaponId.Flamethrower))
                Assert.That(fire, Is.GreaterThan(Pins(id)), id.ToString());
        }

        [Test]
        public void ItHasABayonet()
        {
            Assert.That(PlayerClasses.HasBayonet(PlayerClass.Engineer, WeaponId.Flamethrower), Is.True);
            Assert.That(WeaponProfiles.HasBayonet(WeaponId.TankGewehr), Is.False);
            Assert.That(WeaponProfiles.HasBayonet(WeaponId.SawnOff), Is.False);
        }
    }
}
