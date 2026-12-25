using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BoostRulesTests
    {
        [Test]
        public void TheQuickerOneCounts()
        {
            Assert.That(BoostRules.Speed(false, false), Is.EqualTo(1f));
            Assert.That(BoostRules.Speed(true, false), Is.EqualTo(BoostRules.WhistleSpeed));
            Assert.That(BoostRules.Speed(false, true), Is.EqualTo(BoostRules.MorphineSpeed));
            Assert.That(BoostRules.Speed(true, true), Is.EqualTo(BoostRules.WhistleSpeed), "not both");
        }

        // A body shot of 100 no longer drops a fresh man, a headshot (x2) still does.
        [Test]
        public void MorphineSavesFromTheBodyShotOnly()
        {
            Assert.That(BoostRules.Damage(100f, true), Is.LessThan(100f));
            Assert.That(BoostRules.Damage(200f, true), Is.GreaterThan(100f));
            Assert.That(BoostRules.Damage(100f, false), Is.EqualTo(100f));
        }

        [Test]
        public void MoreOfficersBlowLessOften()
        {
            Assert.That(BoostRules.WhistleWait(1), Is.EqualTo(90f));
            Assert.That(BoostRules.WhistleWait(2), Is.EqualTo(135f));

            // Together they never keep a side running the whole time.
            for (int officers = 1; officers < 10; officers++)
            {
                Assert.That(officers * BoostRules.Seconds / BoostRules.WhistleWait(officers), Is.LessThan(0.7f));
            }
        }

        [Test]
        public void MorphineIsNotWasted()
        {
            Assert.That(BoostRules.CanInject(true, 1, 0f), Is.True);
            Assert.That(BoostRules.CanInject(true, 1, 20f), Is.False, "still working");
            Assert.That(BoostRules.CanInject(true, 1, 3f), Is.True);
            Assert.That(BoostRules.CanInject(true, 0, 0f), Is.False);
            Assert.That(BoostRules.CanInject(false, 1, 0f), Is.False);
            Assert.That(BoostRules.HeldLongEnough(0.5f, true), Is.False);
            Assert.That(BoostRules.HeldLongEnough(0.95f, true), Is.True);
        }

        [Test]
        public void MorphineAndPeriscopeCompeteForTheTwoSlots()
        {
            Assert.That(LoadoutData.GetEquipmentPool(PlayerClass.Medic), Does.Contain(EquipmentType.Morphine));
            Assert.That(LoadoutData.GetEquipmentPool(PlayerClass.Scout), Does.Contain(EquipmentType.Periscope));
            Assert.That(SoldierPoseRules.HeldSlot(SoldierPoseRules.Pack(false, false, false, 0f, 6)), Is.EqualTo(6));
        }
    }
}
