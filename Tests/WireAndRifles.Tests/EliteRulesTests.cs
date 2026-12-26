using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class EliteRulesTests
    {
        // Our own numbers; Battlefield 1's are in Bf1GunsTests.
        [SetUp] public void Ours() => Bf1Guns.On = false;
        [TearDown] public void Theirs() => Bf1Guns.On = true;

        private static PlayerClass[] Classes => (PlayerClass[])Enum.GetValues(typeof(PlayerClass));

        [Test]
        public void EveryClassHasItsOwn()
        {
            Assert.That(Classes.Select(EliteRules.For), Is.Unique);
            Assert.That(Classes.Select(EliteRules.For), Has.None.EqualTo(EliteKind.None));
            Assert.That(EliteRules.For(PlayerClass.Support), Is.EqualTo(EliteKind.Sentry));
            Assert.That(EliteRules.For(PlayerClass.Officer), Is.EqualTo(EliteKind.Infiltrator));
        }

        [Test]
        public void EachIsWorthTaking()
        {
            foreach (PlayerClass c in Classes)
            {
                EliteKit kit = EliteRules.Get(EliteRules.For(c));
                Assert.That(kit.Name, Is.Not.Empty);
                Assert.That((0.83f - kit.Armour) / 0.15f % 1f, Is.EqualTo(0f).Within(1e-3).Or.EqualTo(1f).Within(1e-3), kit.Name + ": steps of 15");
                Assert.That(kit.Armour, Is.InRange(0.37f, c == PlayerClass.Support ? 0.84f : 0.69f), kit.Name + ": the Sentry has the most");
                Assert.That(kit.Speed, Is.InRange(0.7f, 1.25f), kit.Name);
                Assert.That(kit.Grenades, Is.InRange(1, 3), kit.Name);
            }
        }

        [Test]
        public void NobodyIsWorseArmedThanBefore()
        {
            foreach (Team side in new[] { Team.AlliedPowers, Team.CentralPowers })
            foreach (PlayerClass c in Classes)
            {
                EliteKit kit = EliteRules.Get(EliteRules.For(c));
                // The Raider's is measured against a submachine gun, though a bolt action is what he starts with.
                WeaponProfile before = PlayerClasses.Gun(c, c == PlayerClass.Assault ? WeaponId.Mp18 : PlayerClasses.Get(c).weaponOptions[0]);
                WeaponProfile after = EliteRules.Arm(PlayerClasses.Gun(c, EliteRules.Gun(kit, side) ?? PlayerClasses.Get(c).weaponOptions[0]), kit);

                // The user's rule: better guns, but no more damage, only the Assault's does 50.
                // The flamethrower and the anti-tank rifle are weapons of their own.
                if (kit.GunInterval > 0f)
                {
                    bool raider = c == PlayerClass.Assault;
                    Assert.That(after.damageClose, Is.EqualTo(raider ? 50f : before.damageClose), kit.Name);
                    Assert.That(after.damageMid, raider ? Is.InRange(before.damageMid, 49f) : Is.EqualTo(before.damageMid), kit.Name);
                    Assert.That(after.damageLong, raider ? Is.InRange(before.damageLong, 49f) : Is.EqualTo(before.damageLong), kit.Name);
                    // The Raider and the Surgeon fire no faster than others (the user's wish), but the Raider's still does more in a second.
                    bool tamed = raider || c == PlayerClass.Medic;
                    Assert.That(after.fireInterval, tamed ? Is.InRange(before.fireInterval, before.fireInterval * 1.25f) : Is.InRange(0.075f, before.fireInterval * 0.9f), kit.Name);
                    Assert.That(after.damageClose / after.fireInterval, Is.GreaterThanOrEqualTo(before.damageClose / before.fireInterval * 0.999f), kit.Name);
                    Assert.That(after.clipSize, Is.GreaterThanOrEqualTo(before.clipSize * (tamed ? 1.25f : 2f)), kit.Name);
                    Assert.That(after.reloadTime, Is.LessThan(before.reloadTime), kit.Name);
                }

                Assert.That(EliteRules.WorkSpeed(kit), Is.GreaterThanOrEqualTo(1f), kit.Name);
                Assert.That(EliteRules.CallWait(kit), Is.InRange(0.1f, 1f), kit.Name);
            }
        }

        // A bolt action downs a man with one round and takes six for an elite, three for the Tank Hunter; his own takes one for any of them.
        [Test]
        public void HowManyRoundsTheyTake()
        {
            int Rounds(float damage, DamageType by, EliteKind who) => (int)System.Math.Ceiling(100f / (damage * DamageRules.OnMan(by, who, false)) - 1e-3f);
            Assert.That(Rounds(100f, DamageType.Bullet, EliteKind.Sentry), Is.EqualTo(6));
            Assert.That(Rounds(100f, DamageType.Bullet, EliteKind.TrenchRaider), Is.EqualTo(4));
            Assert.That(Rounds(200f, DamageType.Bullet, EliteKind.TrenchRaider), Is.EqualTo(2), "in the head");
            Assert.That(Rounds(100f, DamageType.Bullet, EliteKind.TankHunter), Is.EqualTo(2));
            Assert.That(Rounds(WeaponProfiles.DamageAt(WeaponProfiles.Get(WeaponId.TankGewehr), 250f), DamageType.HeavyBullet, EliteKind.Sentry), Is.EqualTo(1));
        }

        [Test]
        public void TheSentryHasAStrongerGun()
        {
            EliteKit sentry = EliteRules.Get(EliteKind.Sentry);
            WeaponProfile usual = WeaponProfiles.Get(WeaponId.Mg15), his = EliteRules.Arm(usual, sentry);
            Assert.That(his.damageClose, Is.EqualTo(usual.damageClose));
            Assert.That(his.fireInterval, Is.LessThan(usual.fireInterval));
            Assert.That(his.baseInaccuracyAngle, Is.GreaterThan(usual.baseInaccuracyAngle * 1.5f), "but he does not pick men off with it");
            Assert.That(his.clipSize, Is.EqualTo(usual.clipSize * 2));
            Assert.That(his.deploySetupTime, Is.LessThan(usual.deploySetupTime));
        }

        [Test]
        public void EachSideHasItsOwnOfTheSameKind()
        {
            foreach (EliteKit kit in Classes.Select(c => EliteRules.Get(EliteRules.For(c))).Where(k => k.CentralWeapon != null))
            {
                WeaponId allied = EliteRules.Gun(kit, Team.AlliedPowers).Value, central = EliteRules.Gun(kit, Team.CentralPowers).Value;
                Assert.That(allied, Is.Not.EqualTo(central), kit.Name);
                Assert.That(WeaponProfiles.KindOf(allied), Is.EqualTo(WeaponProfiles.KindOf(central)), kit.Name);
                Assert.That(WeaponProfiles.IsElite(allied), Is.True, kit.Name);
            }

            EliteKit officer = EliteRules.Get(EliteKind.Infiltrator);
            Assert.That(EliteRules.Arm(WeaponProfiles.Get(WeaponId.Mars), officer).fireMode, Is.EqualTo(WeaponFireMode.Automatic));
        }

        [Test]
        public void WithoutAKitAGunIsAsItWas()
        {
            WeaponProfile usual = WeaponProfiles.Get(WeaponId.Pistol), same = EliteRules.Arm(usual, EliteRules.Get(EliteKind.None));
            Assert.That(same, Is.EqualTo(usual));
        }

        // As in Battlefield 1: the Sentry's face plate takes what a headshot adds, nobody else's does.
        [Test]
        public void AHeadshotIsNoneOnTheSentryAlone()
        {
            foreach (PlayerClass c in Classes) Assert.That(EliteRules.HeadMultiplier(EliteRules.For(c), 2f), Is.EqualTo(c == PlayerClass.Support ? 1f : 2f), c.ToString());
            Assert.That(EliteRules.HeadMultiplier(EliteKind.None, 2f), Is.EqualTo(2f));
        }

        // Battlefield 1's gas masks: who is safe from gas with his own off and on, and on whom one is seen.
        [TestCase(EliteKind.None, false, true, false, true)]
        [TestCase(EliteKind.TrenchRaider, false, true, false, true)]
        [TestCase(EliteKind.FieldSurgeon, false, true, false, true)]
        [TestCase(EliteKind.FlameTrooper, true, true, true, true)]
        [TestCase(EliteKind.TankHunter, true, true, false, false)]
        [TestCase(EliteKind.Sentry, false, false, false, false)]
        [TestCase(EliteKind.Infiltrator, false, true, false, true)]
        public void WhoHasAGasMask(EliteKind who, bool safeWithout, bool safeWith, bool seenWithout, bool seenWith)
        {
            Assert.That(EliteRules.Masked(who, false), Is.EqualTo(safeWithout));
            Assert.That(EliteRules.Masked(who, true), Is.EqualTo(safeWith));
            Assert.That(EliteRules.MaskSeen(who, false), Is.EqualTo(seenWithout));
            Assert.That(EliteRules.MaskSeen(who, true), Is.EqualTo(seenWith));
        }

        [Test]
        public void TheCrateComesAndComesAgain()
        {
            Assert.That(EliteRules.Wait(0f, -1f), Is.EqualTo(EliteRules.FirstAfter));
            Assert.That(EliteRules.Wait(EliteRules.FirstAfter + 5f, -1f), Is.Zero);
            Assert.That(EliteRules.Wait(200f, 200f), Is.EqualTo(EliteRules.AgainAfter));
            Assert.That(EliteRules.Wait(200f + EliteRules.AgainAfter, 200f), Is.Zero);
        }

        [Test]
        public void OneAtATimeAndOnlyClose()
        {
            Assert.That(EliteRules.CanTake(true, EliteKind.None, 1f, 0f), Is.True);
            Assert.That(EliteRules.CanTake(false, EliteKind.None, 1f, 0f), Is.False);
            Assert.That(EliteRules.CanTake(true, EliteKind.Sentry, 1f, 0f), Is.False);
            Assert.That(EliteRules.CanTake(true, EliteKind.None, 4f, 0f), Is.False);
            Assert.That(EliteRules.CanTake(true, EliteKind.None, 1f, 10f), Is.False);
            Assert.That(EliteRules.HeldLongEnough(1.4f), Is.True);
            Assert.That(EliteRules.HeldLongEnough(0.5f), Is.False);
        }
    }
}
