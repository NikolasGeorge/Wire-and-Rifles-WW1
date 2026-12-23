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
        public void SandbagsStackAndWireDoesNot()
        {
            BuildRules.SamePlace(false, false, 2, 1.5f, out int bags, out _, out _);
            BuildRules.SamePlace(true, false, 2, 1.5f, out int wire, out _, out _);
            Assert.That(bags, Is.EqualTo(2));
            Assert.That(wire, Is.EqualTo(1));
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
    }
}
