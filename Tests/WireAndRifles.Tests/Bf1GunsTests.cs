using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class Bf1GunsTests
    {
        private static readonly PlayerClass[] AllClasses = (PlayerClass[])Enum.GetValues(typeof(PlayerClass));

        [TearDown]
        public void PutBack()
        {
            Bf1Guns.On = true;
            Bf1Guns.ElitesToo = true;
        }

        [Test]
        public void EveryGunAnybodyCarriesHasThem()
        {
            foreach (var gun in AllClasses.SelectMany(c => PlayerClasses.Get(c).weaponOptions).Distinct())
            {
                Assert.That(WeaponProfiles.Get(gun).battlefield, Is.Not.Null, gun.ToString());
            }

            foreach (EliteKind kind in Enum.GetValues(typeof(EliteKind)))
            foreach (var side in new[] { Team.AlliedPowers, Team.CentralPowers })
            {
                if (EliteRules.Gun(EliteRules.Get(kind), side) is WeaponId gun && gun != WeaponId.Flamethrower)
                {
                    Assert.That(EliteRules.Arm(WeaponProfiles.Get(gun), EliteRules.Get(kind)).clipSize, Is.EqualTo(Bf1Guns.Of(gun).Rounds), gun.ToString());
                }
            }

            Assert.That(WeaponProfiles.Get(WeaponId.Flamethrower).battlefield, Is.Null);
        }

        [TestCase(WeaponId.Mp18, 5f, 28f)]
        [TestCase(WeaponId.Mp18, 25.5f, 18.685f)]
        [TestCase(WeaponId.Mp18, 300f, 15f)]
        [TestCase(WeaponId.LeeEnfield, 5f, 100f)]
        [TestCase(WeaponId.BoltAction, 100f, 100f)]
        [TestCase(WeaponId.BoltAction, 101f, 80f)]
        [TestCase(WeaponId.ScopedBoltAction, 200f, 100f)]
        [TestCase(WeaponId.ScopedGewehr, 300f, 80f)]
        [TestCase(WeaponId.Shotgun, 15.5f, 7.5f)]
        public void DamageFallsInStraightLines(WeaponId gun, float metres, float damage)
        {
            Assert.That(WeaponProfiles.DamageAt(WeaponProfiles.Get(gun), metres), Is.EqualTo(damage).Within(0.01f));
        }

        [TestCase(WeaponId.BoltAction, 2f, 1f, 1f, 0.75f)]
        [TestCase(WeaponId.LeeEnfield, 2f, 1f, 1f, 0.75f)]
        [TestCase(WeaponId.ScopedGewehr, 2f, 1f, 1f, 0.75f)]
        [TestCase(WeaponId.Mp18, 2f, 1f, 1f, 0.9f)]
        [TestCase(WeaponId.Mg08, 2f, 1f, 1f, 0.9f)]
        [TestCase(WeaponId.Mondragon, 2f, 1f, 1f, 0.9f)]
        [TestCase(WeaponId.Shotgun, 2.5f, 1f, 1f, 1f)]
        [TestCase(WeaponId.SawnOff, 2.5f, 1f, 1f, 1f)]
        public void EachPartOfTheBodyCountsAsInTheUsersTable(WeaponId gun, float head, float chest, float belly, float limbs)
        {
            Assert.That(WeaponProfiles.HeadTimes(gun, 2f), Is.EqualTo(head));
            Assert.That(WeaponProfiles.PartShare(gun, BodyPart.Chest), Is.EqualTo(chest));
            Assert.That(WeaponProfiles.PartShare(gun, BodyPart.Belly), Is.EqualTo(belly));
            Assert.That(WeaponProfiles.PartShare(gun, BodyPart.Limb), Is.EqualTo(limbs));
            Assert.That(WeaponProfiles.PartShare(gun, BodyPart.None), Is.EqualTo(1f), "a bot's shot at the head");
        }

        [TestCase(WeaponId.Mp18, 0, 32, 2.96f)]
        [TestCase(WeaponId.Mp18, 10, 22, 2.1f)]
        [TestCase(WeaponId.LeeEnfield, 0, 10, 5.4f)]
        [TestCase(WeaponId.LeeEnfield, 5, 5, 3.633f)]
        [TestCase(WeaponId.LeeEnfield, 8, 2, 2.866f)]
        [TestCase(WeaponId.LeeEnfield, 4, 6, 4.533f)]
        [TestCase(WeaponId.BoltAction, 0, 5, 3.467f)]
        [TestCase(WeaponId.BoltAction, 3, 2, 3.167f)]
        [TestCase(WeaponId.Shotgun, 0, 5, 5.87f)]
        [TestCase(WeaponId.C96, 0, 10, 2.7f)]
        [TestCase(WeaponId.C96, 6, 4, 2.3f)]
        [TestCase(WeaponId.SteyrAuto, 0, 16, 4.1f)]
        [TestCase(WeaponId.Mondragon, 0, 10, 3.833f)]
        [TestCase(WeaponId.Mondragon, 3, 7, 4.3f)]
        [TestCase(WeaponId.Mg15, 0, 100, 4.45f)]
        public void ReloadsTakeAsLongAsThere(WeaponId gun, int left, int missing, float seconds)
        {
            Assert.That(Bf1Guns.Of(gun).ReloadSeconds(left, missing, 9f), Is.EqualTo(seconds).Within(0.002f));
        }

        [Test]
        public void SpreadGoesFromTheHipToTheSightsAndGrowsAsHeFires()
        {
            var smg = Bf1Guns.Of(WeaponId.Mp18);
            Assert.That(smg.Spread(0f, 0f, 0f), Is.EqualTo(0.667f).Within(0.001f));
            Assert.That(smg.Spread(0f, 1f, 0f), Is.EqualTo(1.001f).Within(0.001f));
            Assert.That(smg.Spread(1f, 1f, 0f), Is.EqualTo(0.5f).Within(0.001f));
            float grown = smg.Grow(1f, 0f, 0f, true);
            Assert.That(smg.Spread(1f, 0f, grown), Is.EqualTo(0.48f).Within(0.001f), "the first round four times as much");
            Assert.That(smg.Spread(1f, 0f, smg.Grow(1f, 0f, grown, false)), Is.EqualTo(0.525f).Within(0.001f));
            for (int i = 0; i < 40; i++) grown = smg.Grow(1f, 0f, grown, false);
            Assert.That(smg.Spread(1f, 0f, grown), Is.EqualTo(1.2f).Within(0.001f), "and no wider than that");

            var lmg = Bf1Guns.Of(WeaponId.Lmg);
            grown = lmg.Grow(1f, 0f, 0f, true);
            Assert.That(lmg.Spread(1f, 0f, grown), Is.EqualTo(0.72f).Within(0.001f), "a machine gun's first round throws it wide");
            for (int i = 0; i < 5; i++) grown = lmg.Grow(1f, 0f, grown, false);
            Assert.That(lmg.Spread(1f, 0f, grown), Is.EqualTo(0.21f).Within(0.001f), "the next five draw it together again");

            Assert.That(lmg.Spread(1f, 0f, 0f, true), Is.EqualTo(0.21f).Within(0.001f), "set up it is no better than its best");
            Assert.That(lmg.Spread(1f, 0f, 0.51f, true), Is.EqualTo(0.21f).Within(0.001f), "and no first round throws it wide");
            Assert.That(lmg.Spread(0f, 0f, 0f, true), Is.EqualTo(0.666f).Within(0.001f), "from the hip a third of it all");

            var rifle = Bf1Guns.Of(WeaponId.BoltAction);
            Assert.That(rifle.Spread(1f, 0f, rifle.Grow(1f, 0f, 0f, true)), Is.EqualTo(0f));
        }

        [Test]
        public void BuckshotIsSpreadEvenlyWithinItsFan()
        {
            Assert.That(WeaponProfiles.Get(WeaponId.Shotgun).pelletSpreadAngle, Is.EqualTo(3.6f).Within(0.001f));
            Assert.That(WeaponProfiles.Get(WeaponId.SawnOff).pelletSpreadAngle, Is.EqualTo(5.4f).Within(0.001f));
            var parts = new System.Collections.Generic.HashSet<int>();

            for (int pellet = 0; pellet < 12; pellet++)
            {
                Bf1Guns.PelletAt(pellet, 0.5f, 0.5f, out float right, out float up);
                double far = Math.Sqrt(right * right + up * up), turn = (Math.Atan2(up, right) + Math.PI * 2.0) % (Math.PI * 2.0);
                Assert.That(far, Is.LessThanOrEqualTo(1.0));
                parts.Add((int)(turn / (Math.PI / 3.0)) + (far > Math.Sqrt(0.5) ? 6 : 0));
            }

            Assert.That(parts.Count, Is.EqualTo(12), "one in each part");
        }

        [TestCase(WeaponId.Shotgun)]
        [TestCase(WeaponId.HuntingShotgun)]
        [TestCase(WeaponId.SawnOff)]
        public void AllOfAShotInHimKillsOutright(WeaponId id)
        {
            var gun = WeaponProfiles.Get(id);
            Assert.That(gun.damageClose * gun.pelletsPerShot, Is.GreaterThanOrEqualTo(150f), "100 standing and 50 downed");
        }

        // The user: "we want to avoid creating asymmetric gameplay", "the raiders need full auto".
        [Test]
        public void ElitesOfBothSidesShootAlike()
        {
            foreach (EliteKind kind in new[] { EliteKind.TrenchRaider, EliteKind.Sentry, EliteKind.Infiltrator, EliteKind.FieldSurgeon })
            {
                EliteKit kit = EliteRules.Get(kind);
                WeaponProfile allied = WeaponProfiles.Get(kit.Weapon.Value), central = WeaponProfiles.Get(kit.CentralWeapon.Value);
                Assert.That(allied.battlefield, Is.SameAs(central.battlefield), kit.Name);
                Assert.That(allied.fireInterval, Is.EqualTo(central.fireInterval), kit.Name);
                Assert.That(allied.clipSize, Is.EqualTo(central.clipSize), kit.Name);
                Assert.That(allied.fireMode, Is.EqualTo(WeaponFireMode.Automatic), kit.Name);
            }

            Assert.That(WeaponProfiles.HasTwoBarrels(WeaponId.SawnOff) && WeaponProfiles.HasTwoBarrels(WeaponId.HuntingShotgun));
            Assert.That(WeaponProfiles.HasTwoBarrels(WeaponId.Shotgun), Is.False);
            // The second barrel comes a little sooner than another click would; the server lets it.
            Assert.That(WeaponProfiles.Get(WeaponId.SawnOff).fireInterval - FeelRules.BothBarrelsAfter, Is.InRange(0f, 0.06f));
        }

        [Test]
        public void OneSwitchPutsOursBack()
        {
            Bf1Guns.ElitesToo = false;
            Assert.That(WeaponProfiles.Get(WeaponId.Howell).battlefield, Is.Null);
            Assert.That(WeaponProfiles.Get(WeaponId.Mp18).battlefield, Is.Not.Null);
            Bf1Guns.On = false;
            Assert.That(WeaponProfiles.Get(WeaponId.Mp18).battlefield, Is.Null);
            Assert.That(WeaponProfiles.Get(WeaponId.BoltAction).damageClose, Is.EqualTo(100f));
        }
    }
}
