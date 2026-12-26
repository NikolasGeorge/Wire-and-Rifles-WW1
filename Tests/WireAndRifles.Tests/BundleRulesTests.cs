using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BundleRulesTests
    {
        [Test]
        public void ItBringsDownTheTrenchWallItLiesAtButNotTheNextOne()
        {
            const float wall = 6000f, lengthOfOne = 2.2f;
            Assert.That(BundleRules.ToStructures(1f), Is.GreaterThan(wall));
            Assert.That(BundleRules.ToStructures(lengthOfOne), Is.LessThan(wall));
            Assert.That(BundleRules.ToStructures(BundleRules.StructureRadius + 1f), Is.Zero);
        }

        [Test]
        public void OnlyItIsThrownLessFar()
        {
            foreach (GrenadeType grenade in System.Enum.GetValues(typeof(GrenadeType)))
            {
                Assert.That(BundleRules.Fastest(grenade, 26f), grenade == GrenadeType.Bundle ? Is.LessThan(20f) : Is.EqualTo(26f), grenade.ToString());
            }
        }

        [Test]
        public void OnlyTheEngineerMayPickItAndHasOneFewerOfIt()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            {
                LoadoutSelection ask = LoadoutData.GetDefault(playerClass);
                ask.grenade = GrenadeType.Bundle;
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, ask);
                Assert.That(kit.grenade == GrenadeType.Bundle, Is.EqualTo(playerClass == PlayerClass.Engineer), playerClass.ToString());
                Assert.That(LoadoutData.MaxGrenades(2, kit, 2), Is.EqualTo(playerClass == PlayerClass.Engineer ? 1 : 2), playerClass.ToString());
                Assert.That(LoadoutData.MaxGrenades(2, kit, 3), Is.EqualTo(playerClass == PlayerClass.Engineer ? 2 : 3), playerClass.ToString());
            }

            Assert.That(LoadoutData.GetDefault(PlayerClass.Engineer).grenade, Is.EqualTo(GrenadeType.Incendiary));
        }

        [Test]
        public void OneAtATimeOutOfASatchel()
        {
            int one = BundleRules.Taken(GrenadeType.Bundle);
            Assert.That(BundleRules.Taken(GrenadeType.Frag), Is.EqualTo(FieldKitRules.GrenadesTaken));
            Assert.That((FieldKitRules.GrenadesAfterTaking(0, 1, one), FieldKitRules.GrenadesAfterTaking(1, 1, one), FieldKitRules.GrenadesAfterTaking(2, 1, one)), Is.EqualTo((1, 2, 2)));
        }

        [Test]
        public void ItBlowsUpADugoutItIsThrownInto()
        {
            Assert.That(DugoutRules.IsBlownUpBy(GrenadeType.Bundle, 0f, -DugoutRules.Down, 4.5f), Is.True);
            Assert.That(DugoutRules.IsBlownUpBy(GrenadeType.Bundle, 0f, 0f, -3f), Is.False);
        }
    }
}
