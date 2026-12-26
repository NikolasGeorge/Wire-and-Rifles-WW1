using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    // Being pinned, and the credit for pinning.
    public class SuppressionRulesTests
    {
        private const float PerDamage = 0.005f, Decay = 1f;

        // A gun's rounds passing close, one after the other: when the man counts as pinned (-1 = never within 4 s).
        private static float PinnedAfter(float damage, float times, float perMinute)
        {
            var spell = new SuppressionRules.Spell();

            for (int round = 0; round * 60f / perMinute < 4f; round++)
            {
                float now = 10f + round * 60f / perMinute;
                spell.Add(damage * times, now, PerDamage, Decay);
                if (spell.Counts(now)) return now - 10f;
            }

            return -1f;
        }

        [TestCase(WeaponId.Lmg)]
        [TestCase(WeaponId.Mg08)]
        public void AMachineGunPinsWithinASecondAtAnyRange(WeaponId gun)
        {
            WeaponProfile profile = WeaponProfiles.Get(gun);
            Assert.That(PinnedAfter(20f, profile.suppressionMultiplier, 60f / profile.fireInterval), Is.InRange(0.3f, 1f));
        }

        [Test]
        public void SingleShotsAreNoPinning()
        {
            Assert.That(PinnedAfter(100f, 1f, 52f), Is.EqualTo(-1f));  // bolt action
            Assert.That(PinnedAfter(100f, 5f, 50f), Is.EqualTo(-1f));  // scoped
            Assert.That(PinnedAfter(20f, 1f, 550f), Is.EqualTo(-1f));  // submachine gun
        }

        [Test]
        public void TheCreditRunsOut()
        {
            var spell = new SuppressionRules.Spell();
            for (int i = 0; i < 8; i++) spell.Add(60f, 5f + i * 0.125f, PerDamage, Decay);
            Assert.That(spell.Counts(6f + SuppressionRules.AssistSeconds - 0.2f));
            Assert.That(spell.Counts(6f + SuppressionRules.AssistSeconds + 0.2f), Is.False);
            Assert.That(default(SuppressionRules.Spell).Counts(1f), Is.False);
        }

        [TestCase(0f, 1f)]
        [TestCase(1.1f, 0.75f)]
        [TestCase(2.2f, 0.5f)]
        [TestCase(2.3f, 0f)]
        public void RoundHisHeadTheCloserTheMore(float off, float share)
        {
            Assert.That(SuppressionRules.Nearness(off), Is.EqualTo(share).Within(1e-4));
        }

        [TestCase(WeaponId.LeeEnfield, 100f, 42f)]
        [TestCase(WeaponId.Mondragon, 40f, 170f)]
        [TestCase(WeaponId.Mp18, 20f, 550f)]
        public void OneOfThemDoesNotPinHimThreeTogetherDo(WeaponId gun, float damage, float rpm)
        {
            float by = WeaponProfiles.Get(gun).suppressionMultiplier;
            float round = damage * (by > 0f ? by : 1f) * 0.005f * SuppressionRules.Nearness(0.7f);
            Assert.That(MeanOf(1, round, 60f / rpm), Is.LessThan(SuppressionRules.Threshold));
            Assert.That(MeanOf(3, round, 60f / rpm), Is.GreaterThan(SuppressionRules.Threshold));
        }

        // What several men have built up on him, on average over the third second.
        private static float MeanOf(int men, float round, float interval)
        {
            float[] his = new float[men], next = new float[men];
            for (int i = 0; i < men; i++) next[i] = i * 0.31f;
            float sum = 0f;
            int steps = 0;

            for (float t = 0f; t < 3f; t += 1f / 60f)
            {
                float all = 0f;
                foreach (float one in his) all += one;

                for (int i = 0; i < men; i++)
                {
                    if (next[i] > t) continue;
                    float with = SuppressionRules.Added(his[i], all, round);
                    all += with - his[i];
                    his[i] = with;
                    next[i] += interval;
                }

                float left = 0f;

                for (int i = 0; i < men; i++)
                {
                    his[i] = SuppressionRules.WornOff(his[i], all, 1f / 60f);
                    left += his[i];
                }

                Assert.That(left, Is.InRange(0f, 1.0001f));
                if (t >= 2f) { sum += left; steps++; }
            }

            return sum / steps;
        }

        [TestCase(0.3f, 0f)]
        [TestCase(0.54f, 0f)]
        [TestCase(0.77f, 0.5f)]
        [TestCase(1f, 1f)]
        public void NothingUnderFiftyFourPercentThenEvenlyUp(float level, float share)
        {
            Assert.That(SuppressionRules.Share(level), Is.EqualTo(share).Within(1e-4));
            Assert.That(SuppressionRules.On(WeaponId.LeeEnfield, SuppressionRules.Share(level)).MinSpread, Is.EqualTo(0.5f * share).Within(1e-4));
        }

        [Test]
        public void ABoltActionIsNoLongerTrueAndAMachineGunSpreadsTwiceAsMuch()
        {
            Bf1Gun rifle = Bf1Guns.Of(WeaponId.LeeEnfield), gun = Bf1Guns.Of(WeaponId.Lmg);
            SuppressionRules.Penalty onRifle = SuppressionRules.On(WeaponId.LeeEnfield, 1f), onGun = SuppressionRules.On(WeaponId.Mg08, 1f);
            Assert.That(rifle.Spread(1f, 0f, 0f), Is.EqualTo(0f));
            Assert.That(rifle.Spread(1f, 0f, 0f, false, onRifle), Is.EqualTo(0.5f).Within(1e-4));
            Assert.That(gun.Grow(1f, 0f, 0f, true, onGun), Is.EqualTo(2f * gun.Grow(1f, 0f, 0f, true)).Within(1e-4));
            Assert.That(onGun.Aside, Is.EqualTo(1f));
            Assert.That(SuppressionRules.On(WeaponId.Flamethrower, 1f).Up, Is.EqualTo(0f));
        }

        [Test]
        public void HisAimSwaysSlowlyEnoughToHoldAgainst()
        {
            float most = 0f, quickest = 0f, step = 1f / 60f;
            SuppressionRules.Wander(0f, out float up, out float aside);

            for (float t = step; t < 60f; t += step)
            {
                SuppressionRules.Wander(t, out float nextUp, out float nextAside);
                quickest = Math.Max(quickest, Math.Max(Math.Abs(nextUp - up), Math.Abs(nextAside - aside)) / step);
                most = Math.Max(most, Math.Max(Math.Abs(nextUp), Math.Abs(nextAside)));
                (up, aside) = (nextUp, nextAside);
            }

            Assert.That(most, Is.InRange(0.8f, 1f));
            Assert.That(quickest * SuppressionRules.SwayDegrees, Is.LessThan(1.5f)); // degrees a second
        }

        [Test]
        public void MoreWhenPinnedLessFromTheHipAndThroughAScope()
        {
            float aimed = SuppressionRules.Sway(1f, 1f, 0.6f);
            Assert.That(SuppressionRules.Sway(0f, 1f, 0.6f), Is.EqualTo(0f));
            Assert.That(SuppressionRules.Sway(0.5f, 1f, 0.6f), Is.EqualTo(aimed * 0.5f).Within(1e-4));
            Assert.That(SuppressionRules.Sway(1f, 0f, 1f), Is.LessThan(aimed * 0.5f));
            Assert.That(SuppressionRules.Sway(1f, 1f, 0.031f), Is.InRange(0.15f, 0.3f)); // of the 3 degrees a scope shows
        }

        [Test]
        public void TheEdgesGoDarkWithIt()
        {
            Assert.That(SuppressionRules.Edges(0f), Is.EqualTo(0f));
            Assert.That(SuppressionRules.Edges(2f), Is.EqualTo(SuppressionRules.EdgesDark));
            Assert.That(SuppressionRules.Edges(0.3f), Is.GreaterThan(0f)); // long before it does anything to his gun
        }
    }
}
