using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class FieldKitRulesTests
    {
        [Test]
        public void RegenStopsDuringSuppressionAndFiveSecondsAfter()
        {
            // A 100-damage round: 0.5 on the level, gone in 0.5 s at 1/s.
            float suppressed = FieldKitRules.SuppressionSeconds(100f, 0.005f, 1f, 1f);
            Assert.That(suppressed, Is.EqualTo(0.5f).Within(1e-4));

            float until = FieldKitRules.RegenPausedUntil(10f, 0f, suppressed);
            Assert.That(until, Is.EqualTo(10f + 0.5f + FieldKitRules.RegenPauseAfterSuppression).Within(1e-4));
            Assert.That(FieldKitRules.RegenRuns(until - 0.1f, until), Is.False);
            Assert.That(FieldKitRules.RegenRuns(until, until), Is.True);
        }

        [Test]
        public void ANewNearMissNeverShortensThePause()
        {
            float until = FieldKitRules.RegenPausedUntil(10f, 0f, 3f);
            Assert.That(FieldKitRules.RegenPausedUntil(11f, until, 0f), Is.EqualTo(until).Within(1e-4));
            Assert.That(FieldKitRules.RegenPausedUntil(20f, until, 0f), Is.GreaterThan(until));
        }

        [Test]
        public void OneShooterCanOnlySuppressSoMuch()
        {
            Assert.That(FieldKitRules.SuppressionSeconds(10000f, 0.005f, 1f, 1f), Is.EqualTo(1f).Within(1e-4));
        }

        [Test]
        public void BandagingYourselfTakesFourTimesAsLongAsAMate()
        {
            Assert.That(FieldKitRules.BandageSeconds(false), Is.EqualTo(4f));
            Assert.That(FieldKitRules.BandageSeconds(true), Is.EqualTo(1f));
            Assert.That(FieldKitRules.BandageHeldLongEnough(3.9f, false), Is.True);
            Assert.That(FieldKitRules.BandageHeldLongEnough(1.2f, false), Is.False);
            Assert.That(FieldKitRules.BandageHeldLongEnough(1.2f, true), Is.True);
            Assert.That(FieldKitRules.BandageHeldLongEnough(-1f, true), Is.False);
        }

        [Test]
        public void KitIsNotSpentForNothing()
        {
            Assert.That(FieldKitRules.CanBandage(true, 2, 60f, 100f), Is.True);
            Assert.That(FieldKitRules.CanBandage(true, 2, 100f, 100f), Is.False);
            Assert.That(FieldKitRules.CanBandage(true, 0, 60f, 100f), Is.False);
            Assert.That(FieldKitRules.CanBandage(false, 2, 60f, 100f), Is.False);

            Assert.That(FieldKitRules.CanUseAmmoPouch(true, 1, 10, 60), Is.True);
            Assert.That(FieldKitRules.CanUseAmmoPouch(true, 1, 60, 60), Is.False);
            Assert.That(FieldKitRules.CanUseAmmoPouch(true, 0, 10, 60), Is.False);
        }

        [Test]
        public void ThePouchHoldsOneClipAndTheLifeHasTwoBandages()
        {
            Assert.That(FieldKitRules.AmmoPouchRounds(5), Is.EqualTo(5));
            Assert.That(FieldKitRules.BandagesPerLife, Is.EqualTo(2));
            Assert.That(FieldKitRules.AmmoPouchCharges, Is.EqualTo(1));
        }

        [Test]
        public void ABandageGivesTenASecondForTenSeconds()
        {
            Assert.That(FieldKitRules.BandageLeft(FieldKitRules.BandageOverTime, 0f), Is.EqualTo(100f).Within(1e-4));
            Assert.That(FieldKitRules.BandageLeft(FieldKitRules.BandageOverTime, 4f), Is.EqualTo(60f).Within(1e-4));
            Assert.That(FieldKitRules.BandageLeft(FieldKitRules.BandageOverTime, 10f), Is.EqualTo(0f).Within(1e-4));
            Assert.That(FieldKitRules.BandageLeft(3f, 60f), Is.EqualTo(0f));
        }

        // The user's rule: two out of the satchel, over the usual number too, but never piled up.
        [TestCase(0, 2, 2)]
        [TestCase(1, 2, 3)]
        [TestCase(2, 2, 4)]
        [TestCase(3, 2, 4)]
        [TestCase(4, 2, 4)]
        [TestCase(6, 2, 6)]
        public void TwoGrenadesAreTakenPastTheLimitOnce(int have, int usual, int after)
        {
            Assert.That(FieldKitRules.GrenadesAfterTaking(have, usual), Is.EqualTo(after));
        }

        [Test]
        public void ThePouchFillsAgainInOneSecondPerRoundOfTheClip()
        {
            Assert.That(FieldKitRules.AmmoPouchRechargeSeconds(5), Is.EqualTo(5f).Within(1e-4));
            Assert.That(FieldKitRules.AmmoPouchRechargeSeconds(30), Is.EqualTo(30f).Within(1e-4));
            Assert.That(FieldKitRules.AmmoPouchRechargeSeconds(0), Is.EqualTo(1f).Within(1e-4));

            float readyAt = 10f + FieldKitRules.AmmoPouchRechargeSeconds(5);
            Assert.That(FieldKitRules.AmmoPouchRecharged(0, 14.9f, readyAt), Is.False);
            Assert.That(FieldKitRules.AmmoPouchRecharged(0, 15f, readyAt), Is.True);
            Assert.That(FieldKitRules.AmmoPouchRecharged(1, 99f, readyAt), Is.False);
        }
    }
}
