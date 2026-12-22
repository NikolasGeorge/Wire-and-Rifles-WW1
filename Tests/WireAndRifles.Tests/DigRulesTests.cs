using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class DigRulesTests
    {
        [Test]
        public void ShovelScoopsHaveAFlatBottom()
        {
            Assert.That(DigRules.Falloff(0f, true), Is.EqualTo(1f));
            Assert.That(DigRules.Falloff(0.5f, true), Is.EqualTo(1f));
            Assert.That(DigRules.Falloff(0.8f, true), Is.InRange(0.01f, 0.99f));
            Assert.That(DigRules.Falloff(1f, true), Is.EqualTo(0f));
        }

        [Test]
        public void CratersKeepTheBowl()
        {
            Assert.That(DigRules.Falloff(0.5f, false), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(DigRules.Falloff(0.5f, false), Is.LessThan(DigRules.Falloff(0.5f, true)));
        }

        [Test]
        public void CratersDigAFixedDepthBelowEachSpot()
        {
            Assert.That(DigRules.LowestHeight(3f, 1f, 1f, 0.6f, false), Is.EqualTo(2f));
        }

        [Test]
        public void ShovelFloorIsLevelAcrossBumps()
        {
            // Scoop over ground at 1.0 with a 0.3 bump: both dig to 0.0.
            Assert.That(DigRules.LowestHeight(1.0f, 1.0f, 1f, 0.6f, true), Is.EqualTo(0f));
            Assert.That(DigRules.LowestHeight(1.3f, 1.0f, 1f, 0.6f, true), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void SteepUphillGroundStepsInsteadOfDiggingAPit()
        {
            // 2 m above the scoop's lowest ground: at most 1 + 0.6 m down.
            Assert.That(DigRules.LowestHeight(3f, 1f, 1f, 0.6f, true), Is.EqualTo(1.4f).Within(0.0001f));
        }

        [Test]
        public void DiggingNextToATrenchCarriesItsFloorOn()
        {
            // Trench floor at 0.3 (0.7 below ground at 1.0), so its dig floor
            // is -0.7. The lip next to it goes down level with that, as far
            // as the slope allowance lets it: -0.6.
            float lip = DigRules.LowestHeight(1.0f, 0.3f, 1f, 0.6f, true);
            Assert.That(lip, Is.EqualTo(-0.6f).Within(0.0001f));
            Assert.That(DigRules.LowestHeight(0.3f, 0.3f, 1f, 0.6f, true), Is.EqualTo(-0.7f).Within(0.0001f));
        }

        [Test]
        public void DiggingStopsAtTheFloorAndNeverRaisesGround()
        {
            Assert.That(DigRules.AfterScoop(0.1f, 1f, 0f, 0.15f, false), Is.EqualTo(0f));
            Assert.That(DigRules.AfterScoop(0.5f, 1f, 0f, 0.15f, false), Is.EqualTo(0.35f).Within(0.0001f));
            // Already deeper than this scoop's floor (an earlier scoop): stays.
            Assert.That(DigRules.AfterScoop(-0.2f, 1f, 0f, 0.15f, false), Is.EqualTo(-0.2f));
        }

        [Test]
        public void FillingStopsAtTheOriginalSurface()
        {
            Assert.That(DigRules.AfterScoop(0.9f, 1f, 0f, 0.15f, true), Is.EqualTo(1f));
            Assert.That(DigRules.AfterScoop(0.5f, 1f, 0f, 0.15f, true), Is.EqualTo(0.65f).Within(0.0001f));
        }

        [Test]
        public void ThePickaxeDigsFasterAndFillsSlowerThanTheShovel()
        {
            Assert.That(DigRules.ScoopStrength(DigTool.Shovel, false), Is.EqualTo(1f));
            Assert.That(DigRules.ScoopStrength(DigTool.Shovel, true), Is.EqualTo(2f));
            Assert.That(DigRules.ScoopStrength(DigTool.Pickaxe, false), Is.GreaterThan(DigRules.ScoopStrength(DigTool.Shovel, false)));
            Assert.That(DigRules.ScoopStrength(DigTool.Pickaxe, true), Is.EqualTo(0.25f * DigRules.ScoopStrength(DigTool.Shovel, true)));
        }

        [Test]
        public void TrenchWallBaseIsTheDigLimitOnFlatGround()
        {
            Assert.That(DigRules.TrenchWallBase(1f, 1f, 1f, 0.6f), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void TrenchWallBaseFollowsLowerGroundNearby()
        {
            // A scoop that also covers ground 0.3 lower can dig 0.3 deeper here.
            Assert.That(DigRules.TrenchWallBase(1f, 0.7f, 1f, 0.6f), Is.EqualTo(-0.3f).Within(0.0001f));
        }

        [Test]
        public void TrenchWallBaseNeverGoesPastTheSlopeAllowance()
        {
            Assert.That(DigRules.TrenchWallBase(1f, -2f, 1f, 0.6f), Is.EqualTo(-0.6f).Within(0.0001f));
        }

        [Test]
        public void TrenchWallBaseMatchesWhatDiggingCanReach()
        {
            // However the ground is dug next to the wall, it never goes below the base.
            float original = 1f, nearby = 0.8f;
            float wallBase = DigRules.TrenchWallBase(original, nearby, 1f, 0.6f);
            float lowest = DigRules.LowestHeight(original, nearby, 1f, 0.6f, true);
            float current = original;
            for (int i = 0; i < 40; i++) current = DigRules.AfterScoop(current, original, lowest, 0.15f, false);
            Assert.That(current, Is.GreaterThanOrEqualTo(wallBase - 0.0001f));
        }
    }
}
