using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class DamageRulesTests
    {
        private static T[] All<T>() => (T[])Enum.GetValues(typeof(T));

        [Test]
        public void TheTableKnowsEveryKindOfDamageAndEveryMaterial()
        {
            Assert.That(DamageRules.Materials, Is.EqualTo(All<BuiltOf>().Length));
            Assert.That(DamageRules.Types, Is.EqualTo(All<DamageType>().Length));
            Assert.That(All<BuiltOf>().Select(m => (int)m), Is.EqualTo(Enumerable.Range(0, DamageRules.Materials)), "rows go by number");
            Assert.That(All<DamageType>().Select(t => (int)t), Is.EqualTo(Enumerable.Range(0, DamageRules.Types)));
        }

        [Test]
        public void EveryPieceThatCanBeBuiltIsOfSomething()
        {
            foreach (FortificationType piece in All<FortificationType>())
            {
                Assert.That(() => DamageRules.MadeOf(piece), Throws.Nothing, piece.ToString());
                Assert.That(DamageRules.MadeOf(piece), Is.LessThan(BuiltOf.Man), piece.ToString());
            }
        }

        // The user: weak = 100% more, resistant = 50% less, or neutral; nothing else.
        [Test]
        public void ThereAreThreeAnswers()
        {
            foreach (BuiltOf what in All<BuiltOf>())
            {
                foreach (DamageType by in All<DamageType>())
                {
                    Assert.That(DamageRules.Multiplier(by, what), Is.AnyOf(0.5f, 1f, 2f), by + " on " + what);
                    Assert.That(DamageRules.Of(by, what) == Effect.Armoured, Is.EqualTo(what == BuiltOf.Elite && (by == DamageType.Bullet || DamageRules.IsBlade(by))), by + " on " + what);
                }
            }
        }

        // As agreed with him, row by row: bullets, explosives, axe, shovel, fire.
        [TestCase(BuiltOf.Sandbags, 0.5f, 1f, 2f, 1f, 0.5f)]
        [TestCase(BuiltOf.TrenchWall, 0.5f, 1f, 1f, 1f, 2f)]
        [TestCase(BuiltOf.Wood, 1f, 1f, 2f, 1f, 2f)]
        [TestCase(BuiltOf.Wire, 0.5f, 1f, 2f, 1f, 0.5f)]
        [TestCase(BuiltOf.Iron, 0.5f, 1f, 1f, 1f, 0.5f)]
        public void WhatIsBuilt(BuiltOf what, float bullet, float blast, float axe, float shovel, float fire)
        {
            Assert.That(DamageRules.Multiplier(DamageType.Bullet, what), Is.EqualTo(bullet));
            Assert.That(DamageRules.Multiplier(DamageType.Explosive, what), Is.EqualTo(blast));
            Assert.That(DamageRules.Multiplier(DamageType.Axe, what), Is.EqualTo(axe));
            Assert.That(DamageRules.Multiplier(DamageType.Shovel, what), Is.EqualTo(shovel));
            Assert.That(DamageRules.Multiplier(DamageType.Fire, what), Is.EqualTo(fire));
        }

        [Test]
        public void OnlyTheTankgewehrIsHeavyAndOnlyTheFlamethrowerBurns()
        {
            foreach (WeaponId gun in All<WeaponId>())
            {
                Assert.That(DamageRules.Of(gun), Is.EqualTo(gun == WeaponId.Flamethrower ? DamageType.Fire : gun == WeaponId.TankGewehr ? DamageType.HeavyBullet : DamageType.Bullet), gun.ToString());
            }
        }

        // "Heavy rounds are still ballistic."
        [Test]
        public void AHeavyRoundIsABulletToWhateverIsBuilt()
        {
            foreach (BuiltOf what in All<BuiltOf>().Where(w => w != BuiltOf.Elite))
            {
                Assert.That(DamageRules.Of(DamageType.HeavyBullet, what), Is.EqualTo(DamageRules.Of(DamageType.Bullet, what)), what.ToString());
            }
        }

        // Battlefield 1's: 83% off bullets and off blades from the front, 65% on the Tank Hunter; all the rest goes through.
        [Test]
        public void ElitesHaveArmourAgainstBulletsAndBladesFromTheFront()
        {
            foreach (DamageType by in All<DamageType>())
            foreach (bool behind in new[] { false, true })
            {
                Assert.That(DamageRules.OnMan(by, EliteKind.None, behind), Is.EqualTo(1f), by.ToString());

                foreach (EliteKind elite in All<EliteKind>().Where(e => e != EliteKind.None))
                {
                    bool stopped = by == DamageType.Bullet || !behind && (by == DamageType.Axe || by == DamageType.Shovel);
                    Assert.That(DamageRules.OnMan(by, elite, behind), Is.EqualTo(!stopped ? 1f : 1f - EliteRules.Get(elite).Armour).Within(1e-4f), by + " on " + elite + (behind ? " from behind" : ""));
                }
            }
        }

        [Test]
        public void BehindIsTheHalfAtHisBack()
        {
            Assert.That(DamageRules.IsBehind(0f, 1f, 0.3f, 2f), Is.False);
            Assert.That(DamageRules.IsBehind(0f, 1f, 2f, 0.1f), Is.False, "beside him");
            Assert.That(DamageRules.IsBehind(0f, 1f, 0.3f, -2f), Is.True);
            Assert.That(DamageRules.IsBehind(-1f, 0f, 2f, 0f), Is.True);
        }

        // A bayonet charge kills an elite as it does anybody; so does a shell that hits him, only a Sentry on morphine goes down
        // (575 damage, PlayerNetworkSetup.DirectHitDamage; the user's word).
        [Test]
        public void ChargesAndDirectHitsKill()
        {
            const float dead = 200f; // his health, and what a downed man has

            foreach (EliteKind elite in All<EliteKind>().Where(e => e != EliteKind.None))
            {
                Assert.That(ChargeRules.KillDamage * DamageRules.OnMan(DamageType.Charge, elite, false), Is.GreaterThanOrEqualTo(dead), elite.ToString());
                Assert.That(BoostRules.Damage(575f * DamageRules.OnMan(DamageType.Explosive, elite, false), true), Is.GreaterThanOrEqualTo(dead), elite.ToString());
                Assert.That(DamageRules.OnlyDowns(DamageType.Explosive, elite, true), Is.EqualTo(elite == EliteKind.Sentry), elite.ToString());
                Assert.That(DamageRules.OnlyDowns(DamageType.Explosive, elite, false), Is.False, elite.ToString());
            }
        }

        // For 10 s, a metre from its middle: a ladder (1200) is gone, a trench wall (6000) stands.
        [Test]
        public void AFireGrenadeBurnsALadderButNotATrenchWall()
        {
            float all = DamageRules.GroundFireOnStructures * 10f * (1f - 1f / 4.47f);
            Assert.That(all * DamageRules.Multiplier(DamageType.Fire, BuiltOf.Wood), Is.GreaterThan(1200f));
            Assert.That(all * DamageRules.Multiplier(DamageType.Fire, BuiltOf.TrenchWall), Is.InRange(1000f, 3000f));
        }
    }
}
