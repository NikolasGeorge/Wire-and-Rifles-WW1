using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class ChargeRulesTests
    {
        [Test]
        public void OnlyARunUpKills()
        {
            Assert.That(ChargeRules.Damage(0.1f), Is.EqualTo(ChargeRules.EarlyDamage));
            Assert.That(ChargeRules.EarlyDamage, Is.LessThan(100f), "moderate: nobody goes down from full health");
            Assert.That(ChargeRules.Damage(ChargeRules.FullAfter), Is.EqualTo(ChargeRules.KillDamage));
            Assert.That(BoostRules.Damage(ChargeRules.KillDamage, true), Is.GreaterThan(400f), "morphine does not save him");
        }

        [Test]
        public void HitsCountWhileItLasts()
        {
            Assert.That(ChargeRules.MayHit(0f), Is.True);
            Assert.That(ChargeRules.MayHit(ChargeRules.Seconds), Is.True);
            Assert.That(ChargeRules.MayHit(ChargeRules.Seconds + ChargeRules.Grace + 0.1f), Is.False);
            Assert.That(ChargeRules.MayHit(-1f), Is.False);
        }

        [Test]
        public void TheLastToBeginWins()
        {
            Assert.That(ChargeRules.Loses(10f, true, 10.4f, true), Is.True);
            Assert.That(ChargeRules.Loses(10.4f, true, 10f, true), Is.False);
            Assert.That(ChargeRules.Loses(10f, false, 10.4f, true), Is.False, "the other only stands there");
            Assert.That(ChargeRules.Loses(10f, true, 10.4f, false), Is.False, "from behind");
        }

        [Test]
        public void HeTurnsSlowly()
        {
            Assert.That(ChargeRules.Turn(1f, 0.1f), Is.EqualTo(1f));
            Assert.That(ChargeRules.Turn(90f, 0.1f), Is.EqualTo(ChargeRules.TurnDegreesPerSecond * 0.1f).Within(1e-4f));
            Assert.That(ChargeRules.Turn(-90f, 0.1f), Is.EqualTo(-ChargeRules.TurnDegreesPerSecond * 0.1f).Within(1e-4f));
        }

        [Test]
        public void TheRingRunsOut()
        {
            Assert.That(ChargeRules.Left(0f), Is.EqualTo(1f));
            Assert.That(ChargeRules.Left(ChargeRules.Seconds), Is.EqualTo(0f));
            Assert.That(ChargeRules.Left(99f), Is.EqualTo(0f));
        }

        [Test]
        public void TheBladeGoesInFromWhereItWasLevelled()
        {
            HeldPose run = HeldActionRules.Evaluate(HeldAction.Charge, 0.5f), stab = HeldActionRules.Evaluate(HeldAction.Thrust, 0f);
            Assert.That(HeldActionRules.IsHands(HeldAction.Charge) && HeldActionRules.IsHands(HeldAction.Thrust), Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Charge, 0f).IsRest, Is.True);
            Assert.That(run.level, Is.EqualTo(1f));
            Assert.That(stab.level, Is.EqualTo(run.level));
            Assert.That(stab.z, Is.EqualTo(run.z).Within(1e-4f));
            Assert.That(HeldActionRules.Evaluate(HeldAction.Thrust, 0.3f).z, Is.GreaterThan(run.z + 0.08f));
            Assert.That(HeldActionRules.Evaluate(HeldAction.Thrust, 1f).IsRest, Is.True);
        }
    }
}
