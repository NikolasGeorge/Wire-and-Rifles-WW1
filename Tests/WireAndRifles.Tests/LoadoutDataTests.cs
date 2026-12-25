using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class LoadoutDataTests
    {
        private static LoadoutSelection Ask(EquipmentType first, EquipmentType second, DigTool tool) =>
            new LoadoutSelection { grenade = GrenadeType.Frag, equipment1 = first, equipment2 = second, digTool = tool };

        [Test]
        public void TheEngineerHasToolboxAndSatchelUnlessHeTakesTheAxe()
        {
            LoadoutSelection kit = LoadoutData.Sanitize(PlayerClass.Engineer, Ask(EquipmentType.Wirecutters, EquipmentType.Bandages, DigTool.Shovel));
            Assert.That(kit.equipment1, Is.EqualTo(EquipmentType.Toolbox));
            Assert.That(kit.equipment2, Is.EqualTo(EquipmentType.GrenadeSatchel));
            Assert.That(LoadoutData.Sanitize(PlayerClass.Engineer, Ask(EquipmentType.Toolbox, EquipmentType.Axe, DigTool.Shovel)).equipment2, Is.EqualTo(EquipmentType.Axe));
        }

        // Everything competes for the two slots (the user's rule).
        [Test]
        public void WhateverIsAskedForEverybodyHasTwoDifferentThingsOfHisOwn()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            foreach (EquipmentType first in System.Enum.GetValues(typeof(EquipmentType)))
            foreach (EquipmentType second in System.Enum.GetValues(typeof(EquipmentType)))
            {
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, Ask(first, second, DigTool.Shovel));
                EquipmentType[] pool = LoadoutData.GetEquipmentPool(playerClass);
                Assert.That(pool, Does.Contain(kit.equipment1));
                Assert.That(pool, Does.Contain(kit.equipment2));
                if (LoadoutData.GrenadeOf(kit.equipment2) == null) Assert.That(kit.equipment2, Is.Not.EqualTo(kit.equipment1), playerClass + " " + first + " " + second);
            }
        }

        [Test]
        public void TheScoutHasNoBinoculars()
        {
            Assert.That(LoadoutData.GetEquipmentPool(PlayerClass.Scout), Does.Not.Contain(EquipmentType.Binoculars));
        }

        [Test]
        public void MatesTakeFromMedicSupportAndEngineerIfTheyHaveItWithThem()
        {
            Assert.That(LoadoutData.Offers(PlayerClass.Medic, LoadoutData.GetDefault(PlayerClass.Medic)), Is.EqualTo(EquipmentType.Bandages));
            Assert.That(LoadoutData.Offers(PlayerClass.Support, LoadoutData.GetDefault(PlayerClass.Support)), Is.EqualTo(EquipmentType.AmmoPouch));
            Assert.That(LoadoutData.Offers(PlayerClass.Engineer, LoadoutData.GetDefault(PlayerClass.Engineer)), Is.EqualTo(EquipmentType.GrenadeSatchel));
            Assert.That(LoadoutData.Offers(PlayerClass.Assault, LoadoutData.GetDefault(PlayerClass.Assault)), Is.Null);
            Assert.That(LoadoutData.Offers(PlayerClass.Medic, Ask(EquipmentType.MedicalKit, EquipmentType.Morphine, DigTool.Shovel)), Is.Null);
        }

        [Test]
        public void TheOfficerHasBinoculars()
        {
            Assert.That(LoadoutData.GetDefault(PlayerClass.Officer).equipment2, Is.EqualTo(EquipmentType.Binoculars));
        }

        [Test]
        public void OnlyTheEngineerGetsThePickaxe()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            {
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, Ask(EquipmentType.AmmoPouch, EquipmentType.Bandages, DigTool.Pickaxe));
                Assert.That(kit.digTool, Is.EqualTo(playerClass == PlayerClass.Engineer ? DigTool.Pickaxe : playerClass == PlayerClass.Officer ? DigTool.Sword : DigTool.Shovel), playerClass.ToString());
            }
        }

        [Test]
        public void OnlyTheOfficerGetsTheSword()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            {
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, Ask(EquipmentType.AmmoPouch, EquipmentType.Bandages, DigTool.Sword));
                Assert.That(kit.digTool, Is.EqualTo(playerClass == PlayerClass.Officer ? DigTool.Sword : DigTool.Shovel), playerClass.ToString());
            }

            // The elite Officer keeps his own.
            Assert.That(EliteRules.Get(EliteRules.For(PlayerClass.Officer)).Tool, Is.Null);
        }

        [Test]
        public void AToolThatDoesNotExistIsAShovel()
        {
            Assert.That(LoadoutData.Sanitize(PlayerClass.Engineer, Ask(EquipmentType.Toolbox, EquipmentType.Axe, (DigTool)9)).digTool, Is.EqualTo(DigTool.Shovel));
        }

        [Test]
        public void AssaultMayTakeTheFlareGunButNoBinoculars()
        {
            LoadoutSelection kit = LoadoutData.Sanitize(PlayerClass.Assault, Ask(EquipmentType.FlareGun, EquipmentType.Binoculars, DigTool.Shovel));
            Assert.That(kit.equipment1, Is.EqualTo(EquipmentType.FlareGun));
            Assert.That(kit.equipment2, Is.EqualTo(EquipmentType.Bandages));
        }

        [Test]
        public void NobodyCarriesWirecutters()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            {
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, Ask(EquipmentType.Wirecutters, EquipmentType.Wirecutters, DigTool.Shovel));
                Assert.That(kit.equipment1, Is.Not.EqualTo(EquipmentType.Wirecutters), playerClass.ToString());
                Assert.That(kit.equipment2, Is.Not.EqualTo(EquipmentType.Wirecutters), playerClass.ToString());
            }
        }

        [Test]
        public void OnlyTheAssaultMayTakeGrenadesForEquipmentTwiceEvenTheSame()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            {
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, Ask(EquipmentType.SmokeGrenade, EquipmentType.SmokeGrenade, DigTool.Shovel));
                bool assault = playerClass == PlayerClass.Assault;
                Assert.That(kit.equipment1 == EquipmentType.SmokeGrenade, Is.EqualTo(assault), playerClass.ToString());
                Assert.That(kit.equipment2 == EquipmentType.SmokeGrenade, Is.EqualTo(assault), playerClass.ToString());
            }

            LoadoutSelection twice = LoadoutData.Sanitize(PlayerClass.Assault, Ask(EquipmentType.Axe, EquipmentType.Axe, DigTool.Shovel));
            Assert.That(twice.equipment2, Is.Not.EqualTo(EquipmentType.Axe), "only grenades can be taken twice");
        }

        // Frags in slot 2, two of them. What slots 2, 4 and 5 hold when full.
        [TestCase(EquipmentType.FragGrenade, EquipmentType.FragGrenade, 4, 0, 0)]
        [TestCase(EquipmentType.FragGrenade, EquipmentType.Bandages, 3, 0, 0)]
        [TestCase(EquipmentType.Bandages, EquipmentType.FragGrenade, 3, 0, 0)]
        [TestCase(EquipmentType.SmokeGrenade, EquipmentType.SmokeGrenade, 2, 0, 2)]
        [TestCase(EquipmentType.SmokeGrenade, EquipmentType.IncendiaryGrenade, 2, 1, 1)]
        [TestCase(EquipmentType.FragGrenade, EquipmentType.SmokeGrenade, 3, 0, 1)]
        [TestCase(EquipmentType.SmokeGrenade, EquipmentType.FragGrenade, 3, 1, 0)]
        [TestCase(EquipmentType.StickGrenade, EquipmentType.Axe, 2, 1, 0)]
        [TestCase(EquipmentType.Axe, EquipmentType.Bandages, 2, 0, 0)]
        public void GrenadesGoInWithTheirKind(EquipmentType first, EquipmentType second, int slot2, int slot4, int slot5)
        {
            LoadoutSelection kit = LoadoutData.Sanitize(PlayerClass.Assault, Ask(first, second, DigTool.Shovel));
            Assert.That((LoadoutData.MaxGrenades(2, kit, 2), LoadoutData.MaxGrenades(4, kit, 2), LoadoutData.MaxGrenades(5, kit, 2)),
                Is.EqualTo((slot2, slot4, slot5)));
            Assert.That(LoadoutData.GrenadeIn(2, kit), Is.EqualTo(GrenadeType.Frag));
            Assert.That(LoadoutData.GrenadeIn(4, kit) != null, Is.EqualTo(slot4 > 0));
            Assert.That(LoadoutData.GrenadeIn(5, kit) != null, Is.EqualTo(slot5 > 0));
        }

        [Test]
        public void OnlyGrenadesAreCarriedInAnotherSlot()
        {
            LoadoutSelection smokes = Ask(EquipmentType.SmokeGrenade, EquipmentType.SmokeGrenade, DigTool.Shovel);
            Assert.That((LoadoutData.CarriedIn(4, smokes), LoadoutData.CarriedIn(5, smokes)), Is.EqualTo((5, 5)));
            Assert.That(LoadoutData.GrenadeIn(5, smokes), Is.EqualTo(GrenadeType.Smoke));

            LoadoutSelection plain = Ask(EquipmentType.Axe, EquipmentType.FragGrenade, DigTool.Shovel);
            Assert.That((LoadoutData.CarriedIn(4, plain), LoadoutData.CarriedIn(5, plain)), Is.EqualTo((4, 2)));

            foreach (int slot in new[] { -1, 0, 1, 3, 6, 99 })
            {
                Assert.That(LoadoutData.GrenadeIn(slot, smokes), Is.Null, slot.ToString());
            }
        }

        [Test]
        public void AssaultStillPicksItsOwnKit()
        {
            LoadoutSelection kit = LoadoutData.Sanitize(PlayerClass.Assault, Ask(EquipmentType.Axe, EquipmentType.Bandages, DigTool.Shovel));
            Assert.That(kit.equipment1, Is.EqualTo(EquipmentType.Axe));
            Assert.That(kit.equipment2, Is.EqualTo(EquipmentType.Bandages));
        }
    }
}