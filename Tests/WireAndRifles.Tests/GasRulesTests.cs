using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class GasRulesTests
    {
        // The glasses come on and go only behind shut eyes, and he sees again
        // before he can shoot again.
        [TestCase(true)]
        [TestCase(false)]
        public void TheGlassesChangeWhileHisEyesAreShut(bool on)
        {
            Assert.That(GasRules.MaskAt(0f, on).Glasses, Is.EqualTo(!on));
            Assert.That(GasRules.MaskAt(GasRules.MaskSeconds, on).Glasses, Is.EqualTo(on));
            bool before = !on;
            int changes = 0;

            for (float t = 0f; t <= GasRules.MaskSeconds; t += 0.005f)
            {
                MaskMoment now = GasRules.MaskAt(t, on);
                Assert.That(now.Shut, Is.InRange(0f, 1f));
                if (now.Glasses) Assert.That(now.InHands, Is.False, "not in front of his glasses");

                if (now.Glasses != before)
                {
                    Assert.That(now.Shut, Is.GreaterThan(0.99f));
                    before = now.Glasses;
                    changes++;
                }
            }

            Assert.That(changes, Is.EqualTo(1));
            Assert.That(GasRules.MaskAt(0f, on).Shut + GasRules.MaskAt(GasRules.MaskSeconds, on).Shut, Is.Zero);
            Assert.That(GasRules.MaskAt(0f, on).Hands + GasRules.MaskAt(GasRules.MaskSeconds, on).Hands, Is.Zero);
        }

        [Test]
        public void ItBuildsHangsAndThins()
        {
            Assert.That(GasRules.Thickness(-1f, 0f, 0f), Is.Zero, "not before the first shell");
            Assert.That(GasRules.Thickness(1f, 0f, 0f), Is.InRange(0.05f, 0.2f));
            Assert.That(GasRules.Thickness(11f, 12f, 0f), Is.Zero, "not before it gets there");
            Assert.That(GasRules.Thickness(13f, 12f, 0f), Is.InRange(0.05f, 0.2f));
            Assert.That(GasRules.Thickness(GasRules.BuildSeconds + 1f, 0f, 0f), Is.EqualTo(1f));
            Assert.That(GasRules.Thickness(GasRules.BuildSeconds + GasRules.HoldSeconds - 1f, 0f, 0f), Is.EqualTo(1f));
            Assert.That(GasRules.Thickness(GasRules.Seconds - 1f, 0f, 0f), Is.InRange(0.05f, 0.2f));
            Assert.That(GasRules.Thickness(GasRules.Seconds, 0f, 0f), Is.Zero);
        }

        [Test]
        public void ItThinsPastTheEdge()
        {
            float middle = GasRules.BuildSeconds + 5f;
            Assert.That(GasRules.Thickness(middle, 0f, GasRules.ThinsFrom), Is.EqualTo(1f).Within(0.001f));
            Assert.That(GasRules.Thickness(middle, 0f, (1f + GasRules.ThinsFrom) * 0.5f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(GasRules.Thickness(middle, 0f, 1f), Is.Zero);
        }

        [Test]
        public void AMaskStopsItAndThereIsTimeToPutItOn()
        {
            Assert.That(GasRules.Damage(1f, true, 60f), Is.Zero);
            Assert.That(GasRules.Damage(1f, false, 20f), Is.GreaterThan(100f), "nobody sits it out");

            // Two seconds to see it, and the mask: a scratch.
            float lost = 0f;

            for (float t = 0f; t < 2f + GasRules.MaskSeconds; t += GasRules.TickSeconds)
            {
                lost += GasRules.Damage(GasRules.Thickness(t, 0f, 0f), false, GasRules.TickSeconds);
            }

            Assert.That(lost, Is.LessThan(20f));
        }

        [Test]
        public void AGasGrenadeLastsFifteenSeconds()
        {
            Assert.That(GasRules.Grenade.Seconds, Is.EqualTo(15f).Within(0.001f));
            Assert.That(GasRules.Barrage.Seconds, Is.EqualTo(GasRules.Seconds));
            Assert.That(GasRules.Thickness(GasRules.Grenade.BuildSeconds, 0f, 0f, GasRules.Grenade), Is.EqualTo(1f));
            Assert.That(GasRules.Thickness(12f, 0f, 0f, GasRules.Grenade), Is.EqualTo(1f));
            Assert.That(GasRules.Thickness(15f, 0f, 0f, GasRules.Grenade), Is.Zero);
        }

        [Test]
        public void WhoStaysInAGrenadesGasIsDeadWhoGetsHisMaskOnIsNot()
        {
            float Lost(float seconds)
            {
                float lost = 0f;
                for (float t = GasRules.TickSeconds; t <= seconds; t += GasRules.TickSeconds) lost += GasRules.Damage(GasRules.Thickness(t, 0f, 0f, GasRules.Grenade), false, GasRules.TickSeconds);
                return lost;
            }

            Assert.That(Lost(7f), Is.GreaterThan(100f));
            Assert.That(Lost(1f + GasRules.MaskSeconds), Is.LessThan(50f));
        }

        [Test]
        public void AGasGrenadeSparesHisSideButNotHimselfABarrageNobody()
        {
            Assert.That(GasRules.Harms(true, true, false), Is.False);
            Assert.That(GasRules.Harms(true, true, true) && GasRules.Harms(true, false, false), Is.True);
            Assert.That(GasRules.Harms(false, true, false) && GasRules.Harms(false, false, false), Is.True);
        }

        [Test]
        public void OnlyTheMedicMayTakeIt()
        {
            foreach (PlayerClass playerClass in System.Enum.GetValues(typeof(PlayerClass)))
            {
                LoadoutSelection ask = LoadoutData.GetDefault(playerClass);
                ask.grenade = GrenadeType.Gas;
                LoadoutSelection kit = LoadoutData.Sanitize(playerClass, ask);
                Assert.That(kit.grenade == GrenadeType.Gas, Is.EqualTo(playerClass == PlayerClass.Medic), playerClass.ToString());
            }

            Assert.That(LoadoutData.GetDefault(PlayerClass.Medic).grenade, Is.EqualTo(GrenadeType.Smoke));
        }

        [Test]
        public void SmokeShellsMakeABiggerCloudThanGrenades()
        {
            Assert.That(SmokeRules.RadiusAt(5f), Is.EqualTo(SmokeRules.Radius).Within(0.001f));
            Assert.That(SmokeRules.RadiusAt(5f, SmokeRules.Shell), Is.EqualTo(SmokeRules.Shell.Radius).Within(0.001f));
            Assert.That(SmokeRules.RadiusAt(20f, SmokeRules.Shell), Is.EqualTo(SmokeRules.Shell.Radius).Within(0.001f));
            Assert.That(SmokeRules.RadiusAt(SmokeRules.Shell.Seconds, SmokeRules.Shell), Is.Zero);
        }
    }
}
