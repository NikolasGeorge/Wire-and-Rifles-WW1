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
        public void CratersGoByEachSpotAlone()
        {
            Assert.That(DigRules.LowestHeight(2f, 0f, 0.6f, false), Is.EqualTo(2f));
        }

        [Test]
        public void AManStandsHiddenInAHoleInTheOpen()
        {
            // Eyes 1.6 m up (and 0.08 off the ground): over the edge standing, not crouched.
            float hole = DigRules.Allowed(0f, DigRules.OpenDepth, 50f);
            Assert.That(hole, Is.EqualTo(1.4f).Within(0.0001f));
            Assert.That(1.68f - 0.45f, Is.LessThan(hole), "crouched he is under it");
        }

        [Test]
        public void ATrenchGoesDownToTheSameDepthWhateverTheMapDugOfIt()
        {
            foreach (float dug in new[] { 0.7f, 1f, 1.5f, 2f })
            {
                Assert.That(dug + DigRules.Allowed(dug, DigRules.OpenDepth, 50f), Is.EqualTo(DigRules.TrenchDepth).Within(0.0001f));
            }

            Assert.That(DigRules.Allowed(2.4f, DigRules.OpenDepth, 50f), Is.Zero, "a deep crater is left as it is");
        }

        [Test]
        public void ABlastLeavesEarthAgainstATrenchWall()
        {
            Assert.That(DigRules.CraterAllowed(1.4f, 0f), Is.EqualTo(DigRules.BankUnder).Within(0.0001f));
            Assert.That(DigRules.CraterAllowed(1.4f, DigRules.BankReach), Is.EqualTo(DigRules.CraterDepth).Within(0.0001f));
            Assert.That(DigRules.CraterAllowed(1.4f, float.MaxValue), Is.EqualTo(DigRules.CraterDepth));
            Assert.That(DigRules.CraterAllowed(0.1f, 5f), Is.EqualTo(0.1f).Within(0.0001f));

            // A slope a man can walk up (45 degrees), all the way to the boards.
            for (float off = 0f; off < 3f; off += 0.1f)
            {
                Assert.That(DigRules.CraterAllowed(1.4f, off + 0.1f) - DigRules.CraterAllowed(1.4f, off), Is.InRange(0f, 0.1f));
            }
        }

        [Test]
        public void TheEarthStaysBehindAWallAndRoundItsEnd()
        {
            Assert.That(DigRules.BankAt(0f), Is.EqualTo(DigRules.BankUnder).Within(0.0001f));
            Assert.That(DigRules.BankAt(DigRules.BehindWall(1f, 0f)), Is.EqualTo(DigRules.BankUnder + DigRules.BankSlope).Within(0.0001f));

            // Round the end too, but a trench that turns there is deep enough in 1.5 m.
            Assert.That(DigRules.BankAt(DigRules.BehindWall(0f, 0.3f)), Is.LessThan(0.7f));
            Assert.That(DigRules.BankAt(DigRules.BehindWall(0f, 1.5f)), Is.GreaterThan(DigRules.OpenDepth));
        }

        [Test]
        public void AllDirtCanBeWalkedUp()
        {
            // 45 degrees is 1: the sides of a hole, the earth behind a wall and round its end.
            Assert.That(DigRules.WalkSlope, Is.LessThan(0.9f));
            Assert.That(DigRules.BankSlope * DigRules.BankPastEnd, Is.LessThan(0.9f));

            // A trench by hand: from the rim down to the full depth, with a floor between.
            float reach = 2.2f * DigRules.HandWider;
            Assert.That(DigRules.SideLowest(0f, 0f, DigRules.WalkSlope), Is.Zero);
            Assert.That(DigRules.SideLowest(0f, reach, DigRules.WalkSlope), Is.LessThan(-DigRules.TrenchDepth));
            Assert.That(DigRules.SideLowest(0f, reach - 0.9f, DigRules.WalkSlope), Is.LessThan(-DigRules.OpenDepth + 0.01f), "1.8 m of floor");

            // Holes run into one another, beside a steep bank of the map's own.
            var before = new float[12, 12];
            for (int k = 0; k < 12; k++) for (int i = 9; i < 12; i++) before[k, i] = 3f;
            var after = (float[,])before.Clone();
            for (int k = 2; k < 10; k++) for (int i = 2; i < 9; i++) after[k, i] = -1.4f;
            after[5, 10] = 1f;
            DigRules.Slide(before, after, 0.6f, DigRules.WalkSlope, null);

            for (int k = 0; k < 12; k++)
            {
                for (int i = 0; i < 12; i++)
                {
                    Assert.That(after[k, i], Is.InRange(-1.4001f, before[k, i]), "never more than was dug");
                    if (i > 0 && !(after[k, i] == before[k, i] && after[k, i - 1] == before[k, i - 1])
                        && before[k, i] - before[k, i - 1] < 1f)
                    {
                        Assert.That(System.Math.Abs(after[k, i] - after[k, i - 1]), Is.LessThan(0.6f * DigRules.WalkSlope + 0.001f));
                    }
                }
            }

            Assert.That(after[5, 5], Is.LessThan(-1.2f), "still a hole");

            // A wall keeps the two sides of it apart.
            after = (float[,])before.Clone();
            for (int k = 0; k < 12; k++) for (int i = 0; i < 9; i++) after[k, i] = -1.4f;
            DigRules.Slide(before, after, 0.6f, DigRules.WalkSlope, (k, i, dk, di) => i < 9 != i + di < 9);
            Assert.That(after[5, 8], Is.EqualTo(-1.4f));

            // And filled in again: a heap, no pillar.
            Assert.That(DigRules.HeapHighest(-1.4f, 0f, DigRules.WalkSlope), Is.EqualTo(-1.4f));
            Assert.That(DigRules.HeapHighest(-1.4f, reach, DigRules.WalkSlope), Is.GreaterThan(0f));
        }

        [Test]
        public void TheEarthIsOnTheHighSideOfAWall()
        {
            Assert.That(DigRules.BankSide(-1.4f, 0f), Is.EqualTo(1));
            Assert.That(DigRules.BankSide(0f, -1.4f), Is.EqualTo(-1));
            Assert.That(DigRules.BankSide(0f, 0.3f), Is.Zero, "in the open, on a slope");
            Assert.That(DigRules.BankSide(-1.4f, -1.4f), Is.Zero, "in the middle of a hole");
        }

        [Test]
        public void BesideABuildingAsDeepAsItAlwaysWas()
        {
            Assert.That(DigRules.Allowed(0f, DigRules.OpenDepth, 0f), Is.EqualTo(1f).Within(0.0001f));
            Assert.That(DigRules.Allowed(0f, DigRules.OpenDepth, DigRules.BesideClear), Is.EqualTo(1f).Within(0.0001f));
            Assert.That(DigRules.Allowed(0f, DigRules.OpenDepth, 1.9f), Is.InRange(1.01f, 1.39f));
            Assert.That(DigRules.Allowed(0f, DigRules.OpenDepth, DigRules.BesideFull), Is.EqualTo(1.4f).Within(0.0001f));
        }

        [Test]
        public void ShovelFloorIsLevelAcrossBumps()
        {
            // Scoop over ground that may go down to 0.0, with a 0.3 bump: both do.
            Assert.That(DigRules.LowestHeight(0f, 0f, 0.6f, true), Is.EqualTo(0f));
            Assert.That(DigRules.LowestHeight(0.3f, 0f, 0.6f, true), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void SteepUphillGroundStepsInsteadOfDiggingAPit()
        {
            // 2 m above the scoop's lowest ground: 0.6 m below its own limit.
            Assert.That(DigRules.LowestHeight(2f, 0f, 0.6f, true), Is.EqualTo(1.4f).Within(0.0001f));
        }

        [Test]
        public void DiggingNextToATrenchCarriesItsFloorOn()
        {
            // The front trench's floor, 1 m below ground at 0, may go to -2. The
            // lip next to it, open ground, goes down level with that.
            float floor = -1f - DigRules.Allowed(1f, DigRules.OpenDepth, 50f), lip = -DigRules.Allowed(0f, DigRules.OpenDepth, 50f);
            Assert.That(floor, Is.EqualTo(-2f).Within(0.0001f));
            Assert.That(DigRules.LowestHeight(lip, floor, 0.6f, true), Is.EqualTo(-2f).Within(0.0001f));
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
        public void TheSwordDigsLikeTheShovelAndTakes100()
        {
            foreach (bool fill in new[] { false, true })
            {
                Assert.That(DigRules.ScoopStrength(DigTool.Sword, fill), Is.EqualTo(DigRules.ScoopStrength(DigTool.Shovel, fill)));
            }

            Assert.That(DigRules.SwordDamage, Is.EqualTo(100f));
        }

        [Test]
        public void TrenchWallBaseIsTheDigLimitOnFlatGround()
        {
            Assert.That(DigRules.TrenchWallBase(-0.4f, -0.4f, 0.6f), Is.EqualTo(-0.4f).Within(0.0001f));
        }

        [Test]
        public void TrenchWallBaseFollowsLowerGroundNearby()
        {
            // A scoop that also covers ground 0.3 lower can dig 0.3 deeper here.
            Assert.That(DigRules.TrenchWallBase(-0.4f, -0.7f, 0.6f), Is.EqualTo(-0.7f).Within(0.0001f));
        }

        [Test]
        public void TrenchWallBaseNeverGoesPastTheSlopeAllowance()
        {
            Assert.That(DigRules.TrenchWallBase(-0.4f, -3f, 0.6f), Is.EqualTo(-1f).Within(0.0001f));
        }

        [Test]
        public void ATrenchWallEndsLevelWithTheGround()
        {
            // 2.2 m tall, from the bottom of a trench dug as deep as it goes.
            Assert.That(2.2f - DigRules.TrenchDepth, Is.InRange(0f, 0.4f));
        }

        [Test]
        public void TrenchWallBaseMatchesWhatDiggingCanReach()
        {
            // However the ground is dug next to the wall, it never goes below the base.
            float original = 1f, own = -0.4f, nearby = -0.6f;
            float wallBase = DigRules.TrenchWallBase(own, nearby, 0.6f);
            float lowest = DigRules.LowestHeight(own, nearby, 0.6f, true);
            float current = original;
            for (int i = 0; i < 40; i++) current = DigRules.AfterScoop(current, original, lowest, 0.15f, false);
            Assert.That(current, Is.GreaterThanOrEqualTo(wallBase - 0.0001f));
        }

        [Test]
        public void DugEarthHasSoftEdges()
        {
            // Two trenches with a sharp ridge between them, in ground at 5 m.
            const int size = 28;
            var original = new float[size, size];
            var hard = new float[size, size];
            var allowed = new float[size, size];

            for (int k = 0; k < size; k++)
            {
                for (int i = 0; i < size; i++)
                {
                    original[k, i] = 5f;
                    allowed[k, i] = i < 4 ? 0f : 1.4f;      // a building stands on the left
                    float off = System.Math.Min(System.Math.Abs(i - 10), System.Math.Abs(i - 17)) * 0.625f;
                    hard[k, i] = i < 5 || i > 22 ? 5f : System.Math.Min(5f, 3.6f + System.Math.Max(0f, off - 0.7f) * 0.72f);
                }
            }

            var soft = new float[size, size];
            DigRules.Soften(hard, original, allowed, 0.625f, null, null, soft);
            float Crease(float[,] h, int i) => System.Math.Abs(h[14, i - 1] + h[14, i + 1] - 2f * h[14, i]);
            float sharp = 0f, left = 0f;

            for (int i = 4; i < size - 4; i++)
            {
                sharp = System.Math.Max(sharp, Crease(hard, i));
                left = System.Math.Max(left, Crease(soft, i));
                Assert.That(soft[14, i], Is.InRange(5f - 1.4f - 0.001f, 5f), "no heaps, and no deeper than it may be");
                Assert.That(System.Math.Abs(soft[14, i] - soft[14, i - 1]), Is.LessThan(0.625f * DigRules.WalkSlope + 0.02f), "still walked up");
            }

            Assert.That(left, Is.LessThan(sharp * 0.6f));
            Assert.That(soft[14, 10], Is.LessThan(3.95f), "still a trench");
            Assert.That(soft[14, 2], Is.EqualTo(5f), "nothing moves under a building");
            Assert.That(soft[14, 27], Is.EqualTo(5f));

            // A wall keeps the floor before it and the earth behind it apart.
            DigRules.Soften(hard, original, allowed, 0.625f, (k, i, dk, di) => i < 13 != i + di < 13, null, soft);
            var open = new float[size, size];
            DigRules.Soften(hard, original, allowed, 0.625f, null, null, open);
            Assert.That(System.Math.Abs(soft[14, 13] - open[14, 13]), Is.GreaterThan(0.01f));
        }
    }
}
