using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BuildRulesTests
    {
        // A sheet from its corner: 1.16 wide, 2.2 long.
        private static (float x, float z) Sheet(float atX, float atZ)
        {
            BuildRules.Snap(atX, atZ, 0f, 1.16f, 0f, 2.2f, 0.02f, out float x, out float z);
            return (x, z);
        }

        [Test]
        public void TheNextSheetGoesOnTheSideThatIsLookedAt()
        {
            Assert.That(Sheet(1.6f, 1.1f), Is.EqualTo((1.14f, 0f)));
            Assert.That(Sheet(-0.4f, 1.1f), Is.EqualTo((-1.14f, 0f)));
            Assert.That(Sheet(0.58f, 2.6f).z, Is.EqualTo(2.18f).Within(0.001f));
            Assert.That(Sheet(0.58f, -0.3f).z, Is.EqualTo(-2.18f).Within(0.001f));
        }

        [Test]
        public void OnTheSheetItselfTheNearestSideCounts()
        {
            Assert.That(Sheet(0.1f, 1.1f).x, Is.LessThan(0f), "left half: left, not always right");
            Assert.That(Sheet(1.0f, 1.1f).x, Is.GreaterThan(0f));
            Assert.That(Sheet(0.58f, 2.1f).z, Is.GreaterThan(0f));
            Assert.That(Sheet(0.58f, 0.05f).z, Is.LessThan(0f));
        }

        [Test]
        public void NeighboursTouchAndAreNotOnTopOfEachOther()
        {
            foreach ((float x, float z) at in new[] { (0.58f, 1.1f), (3f, 5f), (-2f, -2f), (0f, 0f) })
            {
                (float x, float z) = Sheet(at.x, at.z);
                Assert.That((x != 0f) != (z != 0f), "beside it, never across the corner or on top");
                BuildRules.SamePlace(false, true, 2, 1.5f, out int most, out float radius, out _);
                Assert.That(most, Is.EqualTo(1));
                Assert.That(System.Math.Abs(x) + System.Math.Abs(z), Is.GreaterThan(radius), "the stack rule lets it stand there");
            }
        }

        [Test]
        public void DistanceIsToTheNearestBitOfAPiece()
        {
            // A trench wall: 3 m long, its pivot at the bottom in the middle.
            float At(float x, float y, float z) => BuildRules.DistanceToBox(x, y, z, -1.52f, 0f, -0.25f, 1.52f, 2.2f, 0.33f);
            Assert.That(At(0f, 1f, 0f), Is.Zero);
            Assert.That(At(2.52f, 1f, 0f), Is.EqualTo(1f).Within(0.001f), "a metre off its end, not two and a half");
            Assert.That(At(0f, 3.2f, 0f), Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void TheNextWallStandsOnTheEndOfTheLast()
        {
            // A wall round 0, its joints at x +/-1.42; he aims about where the next would be.
            Assert.That(BuildRules.JoinEnd(2.6f, 0.4f, 1.42f, 0f, 1f, 0f, 1.42f, out float x, out float z, out _));
            Assert.That(x, Is.EqualTo(2.84f).Within(0.001f));
            Assert.That(z, Is.Zero);

            // The piece turned end for end is the same piece.
            Assert.That(BuildRules.JoinEnd(2.6f, 0.4f, 1.42f, 0f, -1f, 0f, 1.42f, out x, out _, out _));
            Assert.That(x, Is.EqualTo(2.84f).Within(0.001f));
        }

        [Test]
        public void AWallTurnsACornerAtTheJoint()
        {
            // Turned square to the first: from its end straight out to where he aims.
            Assert.That(BuildRules.JoinEnd(1.6f, 1.5f, 1.42f, 0f, 0f, 1f, 1.42f, out float x, out float z, out _));
            Assert.That(x, Is.EqualTo(1.42f).Within(0.001f));
            Assert.That(z, Is.EqualTo(1.42f).Within(0.001f));
        }

        [Test]
        public void HalfAWallSnapsOnlyRightAtTheSpot()
        {
            // The end of the line at 1.52, so a half would stand at 2.29.
            Assert.That(BuildRules.JoinEnd(2.5f, 0.2f, 1.525f, 0f, 1f, 0f, 0.7625f, out float x, out _, out _, BuildRules.HalfSnap));
            Assert.That(x, Is.EqualTo(2.2875f).Within(0.001f));
            Assert.That(BuildRules.JoinEnd(2.9f, 0f, 1.525f, 0f, 1f, 0f, 0.7625f, out _, out _, out _, BuildRules.HalfSnap), Is.False);
            Assert.That(BuildRules.JoinEnd(2.3f, 0.5f, 1.525f, 0f, 1f, 0f, 0.7625f, out _, out _, out _, BuildRules.HalfSnap), Is.False);

            Assert.That(BuildRules.InTheGap(0.3f, 0.1f));
            Assert.That(BuildRules.InTheGap(0f, 0.5f), Is.False, "right behind it");
        }

        [Test]
        public void AWallSetDownElsewhereIsLeftAlone()
        {
            Assert.That(BuildRules.JoinEnd(1f, 4f, 1.42f, 0f, 1f, 0f, 1.42f, out _, out _, out _), Is.False);
        }

        [Test]
        public void OutOfAHoleButNotOutOfADeepTrench()
        {
            Assert.That(BuildRules.Clambers(DigRules.OpenDepth));
            Assert.That(BuildRules.Clambers(DigRules.TrenchDepth), Is.False);

            // From the fire step (0.72) over the top of the wall (2.2).
            Assert.That(BuildRules.Clambers(2.2f - 0.72f));
        }

        [Test]
        public void SandbagsStackAndWireDoesNot()
        {
            BuildRules.SamePlace(false, false, 2, 1.5f, out int bags, out _, out _);
            BuildRules.SamePlace(true, false, 2, 1.5f, out int wire, out _, out _);
            Assert.That(bags, Is.EqualTo(2));
            Assert.That(wire, Is.EqualTo(1));
        }

        [Test]
        public void FireStepsRunIntoEachOtherInACorner()
        {
            Assert.That(BuildRules.SameStep(0.83f, 90f), Is.False, "along the next wall");
            Assert.That(BuildRules.SameStep(0.83f, 45f), Is.False);
            Assert.That(BuildRules.SameStep(0.4f, 0f), "on top of it");
            Assert.That(BuildRules.SameStep(0.4f, 180f), "the same one end for end");
            Assert.That(BuildRules.SameStep(0.4f, -175f));
            Assert.That(BuildRules.SameStep(2.85f, 0f), Is.False, "the next one in line");
        }

        [Test]
        public void DuckboardsDoNotLieOnWire()
        {
            // Boards 1.86 x 3, wire 3.05 x 1.1.
            bool On(float x, float z, float yaw) => BuildRules.Overlap(0f, 0f, 1.52f, 0.55f, 0f, x, z, 0.93f, 1.5f, yaw, 0.15f);
            Assert.That(On(0f, 0f, 0f));
            Assert.That(On(1f, 1.5f, 30f));
            Assert.That(On(0f, 2.1f, 0f), Is.False, "beside it");
            Assert.That(On(0f, 1.55f, 90f), Is.False, "turned along it, there is room sooner");
            Assert.That(On(0f, 1.55f, 0f));
            Assert.That(On(2.4f, 0f, 0f), Is.False);

            // The corner of one square to the side of the other.
            Assert.That(BuildRules.Overlap(0f, 0f, 1f, 1f, 0f, 2.3f, 0f, 1f, 1f, 45f, 0f));
            Assert.That(BuildRules.Overlap(0f, 0f, 1f, 1f, 0f, 1.9f, 1.9f, 1f, 1f, 45f, 0f), Is.False);
        }

        [Test]
        public void AFallenLogLiesAlongTheHole()
        {
            Assert.That(BuildRules.LieSlope(0f, 3f), Is.Zero);
            Assert.That(BuildRules.LieSlope(0.6f, 3f), Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(BuildRules.LieSlope(-9f, 3f), Is.EqualTo(-BuildRules.SteepestLie));
            Assert.That(BuildRules.LieSlope(1f, 0f), Is.Zero, "too narrow to tip");
        }

        [Test]
        public void LongPiecesFeelForTheGroundNearlyToTheirEnds()
        {
            Assert.That(BuildRules.FootingReach(3f), Is.EqualTo(1.2f).Within(0.001f));
            Assert.That(BuildRules.FootingReach(0.1f), Is.GreaterThan(0f));
        }

        [Test]
        public void ForwardClimbsAndBackDescends()
        {
            Assert.That(BuildRules.Climb(1f, 1f, 2.4f), Is.EqualTo(2.4f));
            Assert.That(BuildRules.Climb(-1f, 1f, 2.4f), Is.EqualTo(-2.4f));
            Assert.That(BuildRules.Climb(1f, -1f, 2.4f), Is.EqualTo(-2.4f), "his back to it");
            Assert.That(BuildRules.Climb(0f, 1f, 2.4f), Is.Zero, "he holds on where he is");
        }

        [Test]
        public void NobodyIsCaughtByALadderHeWalksPast()
        {
            Assert.That(BuildRules.TakesHold(0f, 0f, 2.5f, true), Is.False);
            Assert.That(BuildRules.TakesHold(0.4f, 0f, 2.5f, true), Is.False);
            Assert.That(BuildRules.TakesHold(1f, 0f, 2.5f, true), Is.True);
            Assert.That(BuildRules.TakesHold(0.3f, 1f, 2.5f, false), Is.True, "jumping at it");
            Assert.That(BuildRules.TakesHold(1f, 2.5f, 2.5f, true), Is.False, "walking about on what it leads to");
        }

        [Test]
        public void ARoofGoesFromOneSideToTheOther()
        {
            // Two walls that lie side by side: straight across, wherever on the second he aims.
            BuildRules.RoofAcross(2f, 0f, 0f, 1f, 3.4f, 4f, 0f, -1f, out float wayX, out float wayZ, out float x, out float z, out float length);
            Assert.That(wayX, Is.EqualTo(0f).Within(0.001f));
            Assert.That(wayZ, Is.EqualTo(1f).Within(0.001f));
            Assert.That(x, Is.EqualTo(2f).Within(0.001f));
            Assert.That(z, Is.EqualTo(-BuildRules.RoofRest).Within(0.001f));
            Assert.That(length, Is.EqualTo(4f + 2f * BuildRules.RoofRest).Within(0.001f));

            // The same from the other side.
            BuildRules.RoofAcross(2f, 4f, 0f, 1f, 2f, 0f, 0f, 1f, out _, out wayZ, out _, out _, out length);
            Assert.That(wayZ, Is.EqualTo(-1f).Within(0.001f));
            Assert.That(length, Is.EqualTo(4f + 2f * BuildRules.RoofRest).Within(0.001f));

            // At an angle: from spot to spot.
            BuildRules.RoofAcross(0f, 0f, 0f, 1f, 3f, 3f, 1f, 0f, out wayX, out wayZ, out _, out _, out _);
            Assert.That(wayX, Is.EqualTo(wayZ).Within(0.001f));

            // Along the same wall there is nowhere to go.
            BuildRules.RoofAcross(0f, 0f, 0f, 1f, 1.2f, 0f, 0f, 1f, out _, out _, out _, out _, out length);
            Assert.That(BuildRules.RoofFits(length, 0f), Is.False);
        }

        [Test]
        public void ARoofHasItsLimits()
        {
            Assert.That(BuildRules.RoofFits(BuildRules.RoofUsual, 0f));
            Assert.That(BuildRules.RoofFits(BuildRules.RoofLongest, 0f));
            Assert.That(BuildRules.RoofFits(BuildRules.RoofLongest + 0.1f, 0f), Is.False);
            Assert.That(BuildRules.RoofFits(1.2f, 0f), Is.False);
            Assert.That(BuildRules.RoofFits(4f, 1f), "sandbags on one side");
            Assert.That(BuildRules.RoofFits(4f, -2.5f), Is.False);
            Assert.That(BuildRules.RoofFits(float.NaN, 0f), Is.False);
            Assert.That(BuildRules.RoofShare(0f), Is.EqualTo(1f));
            Assert.That(BuildRules.RoofShare(BuildRules.RoofLongest), Is.GreaterThan(1.3f), "a long one costs more");
            Assert.That(BuildRules.RoofGive(180f), Is.EqualTo(BuildRules.RoofGive(0f)), "from the other side it is the same");
            Assert.That(BuildRules.RoofGive(60f), Is.GreaterThan(BuildRules.RoofGive(0f)), "at a bend they lie over each other");
        }

        [Test]
        public void SandbagsAreCountedByTheirHalves()
        {
            const float step = 0.7625f, height = 1.2f;
            (float, float, float)[] Whole(float x, float y) => new[] { (x - step, y, 0f), (x + step, y, 0f) };
            (float, float, float)[] Left(float x, float y) => new[] { (x - step, y, 0f) };
            (float, float, float)[] Right(float x, float y) => new[] { (x + step, y, 0f) };

            Assert.That(BuildRules.Storeys(Whole(0f, 1f), Whole(0f, 0f), height), Is.EqualTo(1), "one under it, not two");
            Assert.That(BuildRules.Storeys(Whole(step, 1f), Whole(0f, 0f), height), Is.EqualTo(1), "half beside it still lies on it");
            Assert.That(BuildRules.Storeys(Whole(4f * step, 0f), Whole(0f, 0f), height), Is.Zero, "the next in line");

            // The gap may be filled, a third storey may not be put on.
            var broken = new System.Collections.Generic.List<(float, float, float)>();
            broken.AddRange(Whole(0f, 0f));
            broken.AddRange(Right(0f, 0.95f));
            Assert.That(BuildRules.Storeys(Left(0f, 0.95f), broken, height), Is.EqualTo(1));
            Assert.That(BuildRules.Storeys(Right(0f, 1.1f), broken, height), Is.EqualTo(2));

            // Nor by laying each half over to the side.
            broken.Clear();
            broken.AddRange(Whole(0f, 0f));
            broken.AddRange(Whole(step, 0.95f));
            Assert.That(BuildRules.Storeys(Whole(0f, 1.9f), broken, 2f), Is.EqualTo(2));
        }

        // The wire is 1.14 m, a jump 0.7 and a step up 0.3; sandbags put against it are 0.96.
        [TestCase(1.14f)]
        [TestCase(0.96f)]
        public void NobodyJumpsOverHighWire(float standingOn)
        {
            Assert.That(BuildRules.WireStopsTo, Is.GreaterThan(standingOn + 0.7f + 0.3f));
        }
    }
}
